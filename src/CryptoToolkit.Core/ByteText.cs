using System.Security.Cryptography;
using System.Text;

namespace CryptoToolkit.Core;

public enum ByteFormat { Utf8, Hex, UpperHex, Base64 }

public static class ByteText
{
    public static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static byte[] Parse(string value, ByteFormat format) => format switch
    {
        ByteFormat.Utf8 => StrictUtf8.GetBytes(value),
        ByteFormat.Hex or ByteFormat.UpperHex => Convert.FromHexString(RemoveWhitespace(value)),
        ByteFormat.Base64 => Convert.FromBase64String(RemoveWhitespace(value)),
        _ => throw new ArgumentOutOfRangeException(nameof(format))
    };

    public static string Format(ReadOnlySpan<byte> value, ByteFormat format) => format switch
    {
        ByteFormat.Utf8 => StrictUtf8.GetString(value),
        ByteFormat.Hex => Convert.ToHexStringLower(value),
        ByteFormat.UpperHex => Convert.ToHexString(value),
        ByteFormat.Base64 => Convert.ToBase64String(value),
        _ => throw new ArgumentOutOfRangeException(nameof(format))
    };

    public static string RemoveWhitespace(string value) => string.Concat(value.Where(c => !char.IsWhiteSpace(c)));

    public static bool Matches(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual) =>
        CryptographicOperations.FixedTimeEquals(expected, actual);

    public static void Clear(byte[]? value)
    {
        if (value is not null)
            CryptographicOperations.ZeroMemory(value);
    }
}
