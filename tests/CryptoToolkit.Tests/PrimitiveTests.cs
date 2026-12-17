using System.Security.Cryptography;
using System.Text;
using CryptoToolkit.Core;

namespace CryptoToolkit.Tests;

public class PrimitiveTests
{
    [Theory]
    [InlineData(HashKind.Blake3, "", "af1349b9f5f9a1a6a0404dea36dcc9499bcb25c9adc112b7cc9a93cae41f3262")]
    [InlineData(HashKind.Md5, "abc", "900150983cd24fb0d6963f7d28e17f72")]
    [InlineData(HashKind.Sha1, "abc", "a9993e364706816aba3e25717850c26c9cd0d89d")]
    [InlineData(HashKind.Sha224, "abc", "23097d223405d8228642a477bda255b32aadbce4bda0b3f7e36c9da7")]
    [InlineData(HashKind.Sha256, "abc", "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad")]
    [InlineData(HashKind.Sha384, "abc", "cb00753f45a35e8bb5a03d699ac65007272c32ab0eded1631a8b605a43ff5bed8086072ba1e7cc2358baeca134c825a7")]
    [InlineData(HashKind.Sha512, "abc", "ddaf35a193617abacc417349ae20413112e6fa4e89a97ea20a9eeee64b55d39a2192992a274fc1a836ba3c23a3feebbd454d4423643ce80e2a9ac94fa54ca49f")]
    [InlineData(HashKind.Sha3_224, "abc", "e642824c3f8cf24ad09234ee7d3c766fc9a3a5168d0c94ad73b46fdf")]
    [InlineData(HashKind.Sha3_256, "abc", "3a985da74fe225b2045c172d6bd390bd855f086e3e9d525b46bfe24511431532")]
    [InlineData(HashKind.Sha3_384, "abc", "ec01498288516fc926459f58e2c6ad8df9b473cb0fc08c2596da7cf0e49be4b298d88cea927ac7f539f1edf228376d25")]
    [InlineData(HashKind.Sha3_512, "abc", "b751850b1a57168a5693cd924b6b096e08f621827444f70d884f5d0240d2712e10e116e9192af3c91a7ec57647e3934057340b4cf408d5a56592f8274eec53f0")]
    [InlineData(HashKind.Blake2s256, "abc", "508c5e8c327c14e2e1a72ba34eeb452f37458b209ed63a294d999b4c86675982")]
    [InlineData(HashKind.Blake2b512, "abc", "ba80a53f981c4d0d6a2797b69f12f6e94c212f14685ac4b74b12bb6fdbffa2d17d87c5392aab792dc252d5de4533cc9518d38aa8dbf1925ab92386edd4009923")]
    [InlineData(HashKind.Crc32, "123456789", "cbf43926")]
    public void PublishedDigestVectors(HashKind kind, string message, string expected)
    {
        using var input = new MemoryStream(Encoding.ASCII.GetBytes(message));
        Assert.Equal(expected, Convert.ToHexStringLower(HashService.Compute(input, [kind])[kind]));
    }

    [Fact]
    public void Rfc4231HmacVector()
    {
        using var input = new MemoryStream("Hi There"u8.ToArray());
        var key = Enumerable.Repeat((byte)0x0b, 20).ToArray();
        var result = HashService.Compute(input, [HashKind.Sha256, HashKind.Sha512], hmacKey: key);
        Assert.Equal("b0344c61d8db38535ca8afceaf0bf12b881dc200c9833da726e9376c2e32cff7",
            Convert.ToHexStringLower(result[HashKind.Sha256]));
        Assert.Equal("87aa7cdea5ef619d4ff0b4241a1d6cb02379f4e2ce4ec2787ad0b30545e17cde" +
            "daa833b7d6b8a702038b274eaea3f4e4be9d914eeb61f1702e696c203a126854",
            Convert.ToHexStringLower(result[HashKind.Sha512]));
    }

    [Theory]
    [InlineData(true, "salt data")]
    [InlineData(false, "data salt")]
    public void SaltOrderAndMultipleDigests(bool prepend, string expectedBytes)
    {
        using var stream = new MemoryStream("data"u8.ToArray());
        var salt = prepend ? "salt "u8.ToArray() : " salt"u8.ToArray();
        var results = HashService.Compute(stream, [HashKind.Sha256, HashKind.Sha512], salt, prepend);
        Assert.Equal(SHA256.HashData(Encoding.ASCII.GetBytes(expectedBytes)), results[HashKind.Sha256]);
        Assert.Equal(SHA512.HashData(Encoding.ASCII.GetBytes(expectedBytes)), results[HashKind.Sha512]);
        Assert.Throws<ArgumentException>(() => HashService.Compute(stream, [HashKind.Crc32], hmacKey: salt));
    }

    [Theory]
    [InlineData(TextCodec.Base58)]
    [InlineData(TextCodec.Base64)]
    [InlineData(TextCodec.Base64Url)]
    [InlineData(TextCodec.Base32)]
    [InlineData(TextCodec.Hex)]
    [InlineData(TextCodec.Binary)]
    [InlineData(TextCodec.Url)]
    [InlineData(TextCodec.Html)]
    [InlineData(TextCodec.Unicode)]
    [InlineData(TextCodec.Ascii)]
    [InlineData(TextCodec.Utf8)]
    [InlineData(TextCodec.Rot13)]
    public void CodecRoundTrips(TextCodec codec)
    {
        var value = codec == TextCodec.Ascii ? "AZ & +\0" : "AZ az\r\n λ É <+> & 🚀";
        foreach (var padding in new[] { true, false })
        {
            var encoded = EncodingService.ConvertText(value, codec, decode: false, padding);
            Assert.Equal(value, EncodingService.ConvertText(encoded, codec, decode: true, padding));
        }
    }

    [Theory]
    [InlineData("f", "MY======")]
    [InlineData("fo", "MZXQ====")]
    [InlineData("foo", "MZXW6===")]
    [InlineData("foob", "MZXW6YQ=")]
    [InlineData("fooba", "MZXW6YTB")]
    [InlineData("foobar", "MZXW6YTBOI======")]
    public void Rfc4648Base32Vectors(string text, string encoded)
    {
        Assert.Equal(encoded, EncodingService.ConvertText(text, TextCodec.Base32, false));
        Assert.Equal(text, EncodingService.ConvertText(encoded, TextCodec.Base32, true));
    }

    [Theory]
    [InlineData(TextCodec.Base32, "MZ======")]
    [InlineData(TextCodec.Base32, "M=======")]
    [InlineData(TextCodec.Base64, "YQ")]
    [InlineData(TextCodec.Base64Url, "YQ===")]
    [InlineData(TextCodec.Base64, "YR==")]
    [InlineData(TextCodec.Base64, " YQ==")]
    [InlineData(TextCodec.Hex, "0g")]
    [InlineData(TextCodec.Binary, "0101")]
    [InlineData(TextCodec.Url, "%x1")]
    [InlineData(TextCodec.Unicode, "\\uZZZZ")]
    [InlineData(TextCodec.Unicode, "\\U00110000")]
    public void InvalidSymbolOrNonCanonicalEncodingIsRejected(TextCodec codec, string input) =>
        Assert.Throws<FormatException>(() => EncodingService.ConvertText(input, codec, true));

    [Fact]
    public void WhitespaceAndInvalidUtf8AreConfigurable()
    {
        Assert.Equal("a", EncodingService.ConvertText(" YQ==\n", TextCodec.Base64, true, whitespace: WhitespaceMode.Ignore));
        Assert.Throws<DecoderFallbackException>(() => EncodingService.ConvertText("/w==", TextCodec.Base64, true));
        Assert.Equal("�", EncodingService.ConvertText("/w==", TextCodec.Base64, true, invalid: InvalidInput.Replace));
        Assert.Throws<EncoderFallbackException>(() => EncodingService.ConvertText("λ", TextCodec.Ascii, false));
        Assert.Equal("3f", EncodingService.ConvertText("λ", TextCodec.Ascii, false, invalid: InvalidInput.Replace));
    }

    [Fact]
    public void UtilityOperationsProduceExpectedByteRepresentations()
    {
        Assert.Equal(new byte[] { 0xFF, 0x0F }, UtilityService.Xor(new byte[] { 0, 0xF0 }, new byte[] { 0xFF }, true));
        Assert.Throws<ArgumentException>(() => UtilityService.Xor("a"u8, "ab"u8, false));
        Assert.Contains("|A.|", UtilityService.HexView(new byte[] { 65, 0 }, 32));
        Assert.StartsWith("0000000020", UtilityService.HexView([65], 32));
        Assert.Contains(UtilityService.DetectHash(new string('a', 64)), item => item.Contains("SHA-256"));
        Assert.Empty(UtilityService.DetectHash("$2b$broken"));
    }
}
