using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;

namespace CryptoToolkit.Core;

public enum PasswordAlgorithm { Argon2id, Bcrypt, Pbkdf2 }

public sealed record PasswordParameters(int Iterations = 3, int MemoryKiB = 65_536, int Parallelism = 1,
    int OutputBytes = 32, int BcryptCost = 12, int Pbkdf2Iterations = 600_000);

public sealed record GeneratedSecret(string Text, double EntropyBits, int AlphabetSize);

public static partial class PasswordService
{
    public const string Uppercase = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    public const string Lowercase = "abcdefghijklmnopqrstuvwxyz";
    public const string Numbers = "0123456789";
    public const string Symbols = "!@#$%^&*()-_=+[]{};:,.?/|~";

    private static readonly Lazy<string[]> Words = new(LoadWords);

    public static GeneratedSecret Generate(int length, string alphabet)
    {
        if (length is < 1 or > 4096)
            throw new ArgumentException("Password length must be between 1 and 4096.");
        _ = ByteText.StrictUtf8.GetByteCount(alphabet);
        var pool = alphabet.EnumerateRunes().Distinct().ToArray();
        if (pool.Length < 2)
            throw new ArgumentException("Select at least two distinct characters.");
        var password = new StringBuilder();
        for (var i = 0; i < length; i++)
            password.Append(pool[RandomNumberGenerator.GetInt32(pool.Length)].ToString());
        return new(password.ToString(), length * Math.Log2(pool.Length), pool.Length);
    }

    public static GeneratedSecret GeneratePassphrase(int count, string separator)
    {
        if (count is < 2 or > 64)
            throw new ArgumentException("Choose between 2 and 64 words.");
        if (separator.Length > 32 || separator.Any(char.IsLetter))
            throw new ArgumentException("Use a separator of 0–32 non-letter characters.");
        var pool = Words.Value;
        var words = Enumerable.Range(0, count).Select(_ => pool[RandomNumberGenerator.GetInt32(pool.Length)]);
        return new(string.Join(separator, words), count * Math.Log2(pool.Length), pool.Length);
    }

    public static string Hash(byte[] password, PasswordAlgorithm algorithm, PasswordParameters parameters)
    {
        CheckPassword(password);
        if (!Enum.IsDefined(algorithm)) throw new ArgumentOutOfRangeException(nameof(algorithm));
        var salt = RandomNumberGenerator.GetBytes(16);
        if (algorithm == PasswordAlgorithm.Bcrypt)
        {
            ValidateBcrypt(password, parameters.BcryptCost);
            var chars = ByteText.StrictUtf8.GetChars(password);
            try { return OpenBsdBCrypt.Generate("2b", chars, salt, parameters.BcryptCost); }
            finally { Array.Clear(chars); }
        }
        var derived = Derive(password, salt, algorithm, parameters);
        try
        {
            var prefix = algorithm == PasswordAlgorithm.Argon2id
                ? FormattableString.Invariant($"$argon2id$v=19$m={parameters.MemoryKiB},t={parameters.Iterations},p={parameters.Parallelism}")
                : FormattableString.Invariant($"$pbkdf2-sha256$i={parameters.Pbkdf2Iterations}");
            return $"{prefix}${UnpaddedBase64(salt)}${UnpaddedBase64(derived)}";
        }
        finally
        {
            ByteText.Clear(derived);
        }
    }

    public static bool Verify(byte[] password, string encoded)
    {
        CheckPassword(password);
        if (encoded.Length > 512)
            throw new FormatException("Password hash exceeds the supported record length.");
        if (BcryptRecord().IsMatch(encoded))
        {
            ValidateBcrypt(password, ParseNumber(encoded.Substring(4, 2)));
            var chars = ByteText.StrictUtf8.GetChars(password);
            try { return OpenBsdBCrypt.CheckPassword(encoded, chars); }
            finally { Array.Clear(chars); }
        }
        var argon = ArgonRecord().Match(encoded);
        var pbkdf = PbkdfRecord().Match(encoded);
        if (!argon.Success && !pbkdf.Success)
            throw new FormatException("Use an Argon2id v19, bcrypt, or CryptoToolkit PBKDF2-SHA256 hash.");

        var match = argon.Success ? argon : pbkdf;
        var salt = DecodeBase64(match.Groups["salt"].Value);
        var expected = DecodeBase64(match.Groups["digest"].Value);
        var parameters = argon.Success
            ? new PasswordParameters(ParseNumber(match.Groups["t"].Value), ParseNumber(match.Groups["m"].Value),
                ParseNumber(match.Groups["p"].Value), expected.Length)
            : new PasswordParameters(OutputBytes: expected.Length, Pbkdf2Iterations: ParseNumber(match.Groups["i"].Value));
        var derived = Derive(password, salt, argon.Success ? PasswordAlgorithm.Argon2id : PasswordAlgorithm.Pbkdf2, parameters);
        try
        {
            return ByteText.Matches(expected, derived);
        }
        finally
        {
            ByteText.Clear(expected);
            ByteText.Clear(derived);
        }
    }

    private static byte[] Derive(byte[] password, byte[] salt, PasswordAlgorithm algorithm, PasswordParameters options)
    {
        if (salt.Length is < 8 or > 64 || options.OutputBytes is < 16 or > 64)
            throw new FormatException("Use an 8–64 byte salt and a 16–64 byte derived output.");

        if (algorithm == PasswordAlgorithm.Pbkdf2)
        {
            if (options.Pbkdf2Iterations is < 1 or > 5_000_000)
                throw new ArgumentException("Choose 1–5,000,000 PBKDF2 iterations.");
            return Rfc2898DeriveBytes.Pbkdf2(password, salt, options.Pbkdf2Iterations, HashAlgorithmName.SHA256,
                options.OutputBytes);
        }
        if (options.Iterations is < 1 or > 12 || options.Parallelism is < 1 or > 16 ||
            options.MemoryKiB < 8 * options.Parallelism || options.MemoryKiB > 262_144)
            throw new ArgumentException("Argon2id allows 1–12 passes, 1–16 lanes, and 8 KiB per lane up to 262,144 KiB.");

        var settings = new Argon2Parameters.Builder(Argon2Parameters.Argon2id)
            .WithVersion(Argon2Parameters.Version13).WithSalt(salt).WithIterations(options.Iterations)
            .WithMemoryAsKB(options.MemoryKiB).WithParallelism(options.Parallelism).Build();
        var generator = new Argon2BytesGenerator();
        generator.Init(settings);
        var result = new byte[options.OutputBytes];
        generator.GenerateBytes(password, result);
        return result;
    }

    private static void CheckPassword(byte[] password)
    {
        if (password.Length is < 1 or > 16_384)
            throw new ArgumentException("Password must contain 1–16,384 UTF-8 bytes.");
    }

    private static void ValidateBcrypt(byte[] password, int cost)
    {
        if (cost is < 4 or > 16)
            throw new ArgumentException("Choose a bcrypt cost between 4 and 16.");
        if (password.Length > 72 || password.Contains((byte)0))
            throw new ArgumentException("bcrypt accepts up to 72 UTF-8 bytes and no NUL bytes.");
    }

    private static int ParseNumber(string value) => int.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture);
    private static string UnpaddedBase64(byte[] value) => Convert.ToBase64String(value).TrimEnd('=');
    private static byte[] DecodeBase64(string value)
    {
        var bytes = Convert.FromBase64String(value.PadRight((value.Length + 3) / 4 * 4, '='));
        if (UnpaddedBase64(bytes) != value)
            throw new FormatException("The password hash contains malformed Base64.");
        return bytes;
    }

    private static string[] LoadWords()
    {
        using var stream = typeof(PasswordService).Assembly.GetManifestResourceStream("CryptoToolkit.EffWordList")!;
        using var reader = new StreamReader(stream);
        var words = reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split('\t')[1]).ToArray();
        if (words.Length != 7776 || words.Distinct(StringComparer.Ordinal).Count() != words.Length)
            throw new InvalidOperationException("The embedded passphrase word list is invalid.");
        return words;
    }

    [GeneratedRegex(@"\A\$2[abxy]\$[0-9]{2}\$[./A-Za-z0-9]{53}\z")]
    private static partial Regex BcryptRecord();
    [GeneratedRegex(@"\A\$argon2id\$v=19\$m=(?<m>[0-9]{1,6}),t=(?<t>[0-9]{1,2}),p=(?<p>[0-9]{1,2})\$(?<salt>[A-Za-z0-9+/]+)\$(?<digest>[A-Za-z0-9+/]+)\z")]
    private static partial Regex ArgonRecord();
    [GeneratedRegex(@"\A\$pbkdf2-sha256\$i=(?<i>[0-9]{1,7})\$(?<salt>[A-Za-z0-9+/]+)\$(?<digest>[A-Za-z0-9+/]+)\z")]
    private static partial Regex PbkdfRecord();
}
