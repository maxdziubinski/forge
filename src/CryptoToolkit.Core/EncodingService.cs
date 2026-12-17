using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace CryptoToolkit.Core;

public enum TextCodec { Base64, Base64Url, Base32, Hex, Binary, Url, Html, Unicode, Ascii, Utf8, Rot13, Base58 }
public enum InvalidInput { Reject, Replace }
public enum WhitespaceMode { Preserve, Ignore }

public static partial class EncodingService
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string ConvertText(string input, TextCodec codec, bool decode, bool padding = true,
        WhitespaceMode whitespace = WhitespaceMode.Preserve, InvalidInput invalid = InvalidInput.Reject)
    {
        if (whitespace == WhitespaceMode.Ignore)
            input = ByteText.RemoveWhitespace(input);
        var utf8 = invalid == InvalidInput.Replace ? Encoding.UTF8 : ByteText.StrictUtf8;
        var ascii = invalid == InvalidInput.Replace ? Encoding.ASCII :
            Encoding.GetEncoding("us-ascii", EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

        return codec switch
        {
            TextCodec.Base64 => decode ? utf8.GetString(Decode64(input, false, padding)) :
                ApplyPadding(Convert.ToBase64String(utf8.GetBytes(input)), padding),
            TextCodec.Base64Url => decode ? utf8.GetString(Decode64(input, true, padding)) :
                ApplyPadding(Convert.ToBase64String(utf8.GetBytes(input)).Replace('+', '-').Replace('/', '_'), padding),
            TextCodec.Base58 => Base58(input, decode, utf8),
            TextCodec.Base32 => decode ? utf8.GetString(Decode32(input, padding)) :
                Encode32(utf8.GetBytes(input), padding),
            TextCodec.Hex or TextCodec.Utf8 => decode ? utf8.GetString(Convert.FromHexString(input)) :
                Convert.ToHexStringLower(utf8.GetBytes(input)),
            TextCodec.Binary => decode ? utf8.GetString(DecodeBinary(input)) :
                string.Concat(utf8.GetBytes(input).Select(value => Convert.ToString(value, 2).PadLeft(8, '0'))),
            TextCodec.Url => decode ? DecodeUrl(input, utf8) : Uri.EscapeDataString(utf8.GetString(utf8.GetBytes(input))),
            TextCodec.Html => decode ? WebUtility.HtmlDecode(input) : WebUtility.HtmlEncode(input),
            TextCodec.Unicode => decode ? DecodeUnicode(input, utf8) :
                string.Concat(utf8.GetString(utf8.GetBytes(input)).Select(c => $"\\u{(int)c:X4}")),
            TextCodec.Ascii => decode ? ascii.GetString(Convert.FromHexString(input)) :
                Convert.ToHexStringLower(ascii.GetBytes(input)),
            TextCodec.Rot13 => string.Concat(input.Select(c => c switch
            {
                >= 'a' and <= 'z' => (char)('a' + (c - 'a' + 13) % 26),
                >= 'A' and <= 'Z' => (char)('A' + (c - 'A' + 13) % 26),
                _ => c
            })),
            _ => throw new ArgumentOutOfRangeException(nameof(codec))
        };
    }

    private static string Base58(string text, bool decode, Encoding utf8)
    {
        const string alphabet = "123456789ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz";
        if (text.Length > 4096) throw new ArgumentException("Base58 accepts up to 4096 characters.");
        if (decode)
        {
            System.Numerics.BigInteger number = 0;
            foreach (var c in text)
            {
                var digit = alphabet.IndexOf(c);
                if (digit < 0) throw new FormatException("Invalid Base58 character.");
                number = number * 58 + digit;
            }
            return new string('\0', text.TakeWhile(c => c == '1').Count()) +
                (number.IsZero ? "" : utf8.GetString(number.ToByteArray(true, true)));
        }
        var bytes = utf8.GetBytes(text);
        var value = new System.Numerics.BigInteger(bytes, true, true);
        var result = new Stack<char>();
        while (value > 0)
        {
            value = System.Numerics.BigInteger.DivRem(value, 58, out var digit);
            result.Push(alphabet[(int)digit]);
        }
        return new string('1', bytes.TakeWhile(b => b == 0).Count()) + new string(result.ToArray());
    }

    private static string ApplyPadding(string input, bool padding) => padding ? input : input.TrimEnd('=');

    private static byte[] Decode64(string input, bool url, bool padding)
    {
        var alphabet = url ? "-_" : "+/";
        if (input.Any(c => !char.IsAsciiLetterOrDigit(c) && !alphabet.Contains(c) && c != '='))
            throw new FormatException("The input contains a character outside the selected Base64 alphabet.");
        var standard = url ? input.Replace('-', '+').Replace('_', '/') : input;
        var unpadded = standard.TrimEnd('=');
        var padded = unpadded.PadRight((unpadded.Length + 3) / 4 * 4, '=');
        var bytes = Convert.FromBase64String(padded);
        var canonical = Convert.ToBase64String(bytes);
        if (canonical != padded || (standard != canonical && (padding || standard != unpadded)))
            throw new FormatException("Invalid Base64 padding or nonzero trailing bits.");
        return bytes;
    }

    private static string Encode32(byte[] data, bool padding)
    {
        var result = new StringBuilder();
        var bits = 0;
        var buffer = 0;
        foreach (var value in data)
        {
            buffer = (buffer << 8) | value;
            bits += 8;
            while (bits >= 5)
            {
                bits -= 5;
                result.Append(Base32Alphabet[(buffer >> bits) & 31]);
            }
        }
        if (bits != 0)
            result.Append(Base32Alphabet[(buffer << (5 - bits)) & 31]);
        if (padding)
            result.Append('=', (8 - result.Length % 8) % 8);
        return result.ToString();
    }

    private static byte[] Decode32(string input, bool padding)
    {
        input = input.ToUpperInvariant();
        var unpadded = input.TrimEnd('=');
        var result = new byte[unpadded.Length * 5 / 8];
        var bits = 0;
        var buffer = 0;
        var offset = 0;
        foreach (var c in unpadded)
        {
            var value = Base32Alphabet.IndexOf(c);
            if (value == -1)
                throw new FormatException("The input contains a character outside the Base32 alphabet.");
            buffer = (buffer << 5) | value;
            bits += 5;
            if (bits < 8)
                continue;
            bits -= 8;
            result[offset++] = (byte)(buffer >> bits);
        }
        var canonical = Encode32(result, padding: true);
        if (input != canonical && (padding || input != canonical.TrimEnd('=')))
            throw new FormatException("Invalid Base32 padding, length or trailing bits.");
        return result;
    }

    private static byte[] DecodeBinary(string input)
    {
        if (input.Length % 8 != 0 || input.Any(c => c is not ('0' or '1')))
            throw new FormatException("Binary input must have eight 0 or 1 digits per byte.");
        var bytes = new byte[input.Length / 8];
        for (var i = 0; i < bytes.Length; i++)
            bytes[i] = (byte)Convert.ToInt32(input.Substring(i * 8, 8), 2);
        return bytes;
    }

    private static string DecodeUrl(string input, Encoding utf8)
    {
        using var output = new MemoryStream();
        var offset = 0;
        while (offset < input.Length)
        {
            var percent = input.IndexOf('%', offset);
            if (percent < 0)
            {
                output.Write(utf8.GetBytes(input[offset..]));
                break;
            }
            output.Write(utf8.GetBytes(input[offset..percent]));
            if (percent + 2 >= input.Length || !byte.TryParse(input.AsSpan(percent + 1, 2),
                    NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
                throw new FormatException("URL escapes must contain two hexadecimal digits after %.");
            output.WriteByte(value);
            offset = percent + 3;
        }
        return utf8.GetString(output.GetBuffer(), 0, (int)output.Length);
    }

    private static string DecodeUnicode(string input, Encoding utf8)
    {
        var decoded = UnicodeEscape().Replace(input, match =>
        {
            var value = uint.Parse(match.Value.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            if (match.Value[1] == 'u')
                return ((char)value).ToString();
            if (value > 0x10FFFF || value is >= 0xD800 and <= 0xDFFF)
                throw new FormatException("Invalid Unicode scalar in escape.");
            return char.ConvertFromUtf32((int)value);
        });
        if (MalformedUnicodeEscape().IsMatch(input))
            throw new FormatException("Use \\u followed by four hex digits or \\U followed by eight.");
        return utf8.GetString(utf8.GetBytes(decoded));
    }

    [GeneratedRegex(@"\\(?:u[0-9a-fA-F]{4}|U[0-9a-fA-F]{8})")]
    private static partial Regex UnicodeEscape();

    [GeneratedRegex(@"\\(?:u(?![0-9a-fA-F]{4})|U(?![0-9a-fA-F]{8}))")]
    private static partial Regex MalformedUnicodeEscape();
}
