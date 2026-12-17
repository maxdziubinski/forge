using System.Text;
using System.Text.RegularExpressions;

namespace CryptoToolkit.Core;

public static partial class UtilityService
{
    public static byte[] Xor(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second, bool repeatKey)
    {
        if (second.IsEmpty || (!repeatKey && first.Length != second.Length))
            throw new ArgumentException("Use equal-length byte sequences or enable repetition with a nonempty second input.");
        var output = new byte[first.Length];
        for (var index = 0; index < output.Length; index++)
            output[index] = (byte)(first[index] ^ second[index % second.Length]);
        return output;
    }

    public static string HexView(ReadOnlySpan<byte> data, long start)
    {
        var output = new StringBuilder();
        for (var index = 0; index < data.Length; index += 16)
        {
            var chunk = data.Slice(index, Math.Min(16, data.Length - index));
            output.Append($"{start + index:X10}  ");
            for (var column = 0; column < 16; column++)
            {
                output.Append(column < chunk.Length ? $"{chunk[column]:X2} " : "   ");
                if (column == 7)
                    output.Append(' ');
            }
            output.Append(" |");
            foreach (var value in chunk)
                output.Append(value is >= 32 and <= 126 ? (char)value : '.');
            output.AppendLine("|");
        }
        return output.ToString();
    }

    public static IReadOnlyList<string> DetectHash(string text)
    {
        text = text.Trim();
        if (PasswordRecord().IsMatch(text))
        {
            var prefix = text.Split('$')[1];
            return [prefix.StartsWith('2') ? "bcrypt password record" : $"{prefix} password record"];
        }

        text = ByteText.RemoveWhitespace(text);
        var candidates = new List<string>();
        if (text.Length > 256)
            return candidates;
        if (text.Length > 0 && text.Length % 2 == 0 && text.All(char.IsAsciiHexDigit))
            candidates.AddRange(Candidates(text.Length / 2).Select(name => $"{name} · hexadecimal"));

        var base64 = text.Replace('-', '+').Replace('_', '/');
        if (base64.Length > 0 && base64.Length % 4 != 1)
        {
            var unpadded = base64.TrimEnd('=');
            base64 = unpadded.PadRight((unpadded.Length + 3) / 4 * 4, '=');
            Span<byte> buffer = stackalloc byte[192];
            if (Convert.TryFromBase64String(base64, buffer, out var bytes) &&
                Convert.ToBase64String(buffer[..bytes]) == base64)
            {
                var standard = base64.TrimEnd('=');
                var url = standard.Replace('+', '-').Replace('/', '_');
                var padCount = base64.Length - standard.Length;
                if (text == standard || text == url || text == base64 || text == url + new string('=', padCount))
                {
                    var encoding = text.IndexOfAny(['-', '_']) >= 0 ? "Base64URL" :
                        text.IndexOfAny(['+', '/']) >= 0 ? "Base64" : "Base64 or Base64URL";
                    candidates.AddRange(Candidates(bytes).Select(name => $"{name} · {encoding}"));
                }
            }
        }
        return candidates;
    }

    private static string[] Candidates(int count) => count switch
    {
        4 => ["CRC32 checksum"],
        16 => ["MD5 / MD4 / NTLM or another 128-bit value"],
        20 => ["SHA-1 / RIPEMD-160 or another 160-bit value"],
        28 => ["SHA-224 / SHA3-224 or another 224-bit value"],
        32 => ["SHA-256 / SHA3-256 / BLAKE2s-256 or another 256-bit value"],
        48 => ["SHA-384 / SHA3-384 or another 384-bit value"],
        64 => ["SHA-512 / SHA3-512 / BLAKE2b-512 or another 512-bit value"],
        _ => []
    };

    [GeneratedRegex(@"\A\$(?:2[abxy]\$[0-9]{2}\$[./A-Za-z0-9]{53}|argon2(?:id|i|d)\$v=[0-9]+\$m=[0-9]+,t=[0-9]+,p=[0-9]+\$[A-Za-z0-9+/]+\$[A-Za-z0-9+/]+|pbkdf2-sha256\$i=[0-9]+\$[A-Za-z0-9+/]+\$[A-Za-z0-9+/]+)\z")]
    private static partial Regex PasswordRecord();
}
