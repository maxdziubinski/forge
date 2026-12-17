using System.Security.Cryptography;
using CryptoToolkit.Core;

namespace CryptoToolkit.Tests;

public class EncryptionAndPasswordTests
{
    [Fact]
    public void Rfc4231CaseTwoAndInvalidKeys()
    {
        var message = "what do ya want for nothing?"u8.ToArray();
        var digest = HashService.Compute(new MemoryStream(message), [HashKind.Sha256], hmacKey:"Jefe"u8.ToArray());
        Assert.Equal("5bdcc146bf60754e6a042426089575c75a003f089d2739839dec58b964ec3843",
            Convert.ToHexStringLower(digest[HashKind.Sha256]));
        Assert.Throws<ArgumentException>(()=>HashService.Compute(Stream.Null,[HashKind.Sha256],hmacKey:[]));
        Assert.Throws<CryptographicException>(()=>EncryptionService.Encrypt(new MemoryStream(),Stream.Null,
            CipherKind.Aes256Gcm,KeySource.RawKey,new byte[31]));
        Assert.Throws<ArgumentException>(()=>EncryptionService.Encrypt(new MemoryStream(),Stream.Null,
            CipherKind.Aes256Gcm,KeySource.Password,[]));
    }

    [Fact]
    public void LateFrameFailureNeverPublishesPlaintext()
    {
        var folder=Directory.CreateTempSubdirectory();
        try
        {
            var path=Path.Combine(folder.FullName,"keep.txt");
            File.WriteAllText(path,"original");
            var key=RandomNumberGenerator.GetBytes(32);
            using var cipher=new MemoryStream();
            EncryptionService.Encrypt(new MemoryStream(new byte[1048577]),cipher,CipherKind.Aes256Gcm,KeySource.RawKey,key);
            var damaged=cipher.ToArray();
            damaged[^1]^=1;
            Assert.Throws<AuthenticationTagMismatchException>(()=>SafeFiles.Write(path,true,f=>
                EncryptionService.Decrypt(new MemoryStream(damaged),f,KeySource.RawKey,key)));
            File.SetAttributes(path,FileAttributes.ReadOnly);
            try {Assert.Throws<IOException>(()=>SafeFiles.Write(path,true,s=>s.WriteByte(1)));}
            finally {File.SetAttributes(path,FileAttributes.Normal);}
            Assert.Equal("original",File.ReadAllText(path));
            Assert.Single(folder.GetFiles());
        }
        finally {folder.Delete(true);}
    }

    // Fixtures generated with Node's OpenSSL-backed HKDF and AEAD APIs.
    [Theory]
    [InlineData(CipherKind.Aes128Gcm, "41e39bea973cc11d639ecdb87b2e4e604935f61e09db2481549541f1aa1663e5bd7753f1ac53514afbf374")]
    [InlineData(CipherKind.Aes256Gcm, "1565e7a49676ffe552b9b8c013b19a274ad85c902120bab9f45727afd269f2f4ba160e47a6a99da76e2b24")]
    [InlineData(CipherKind.ChaCha20Poly1305, "91e00cc7d6cf3c4827b50974e063d519eda48af5266ce89da1a59d77a59c45ac63bc0e295ca160d9663575")]
    public void DecryptsIndependentOpenSslFrame(CipherKind cipher, string frame)
    {
        var data = Convert.FromHexString("43544b4145414431" + $"{(int)cipher:X2}" +
            "000000000000001b0000000000000042424242424242424242424242424242565656565656565656565656" + frame);
        var key = Enumerable.Range(0, EncryptionService.KeySize(cipher)).Select(i => (byte)i).ToArray();
        using var input = new MemoryStream(data);
        using var output = new MemoryStream();
        EncryptionService.Decrypt(input, output, KeySource.RawKey, key);
        Assert.Equal("Independent OpenSSL fixture"u8.ToArray(), output.ToArray());
    }

    [Theory]
    [InlineData(CipherKind.Aes128Gcm, KeySource.RawKey, 0)]
    [InlineData(CipherKind.Aes256Gcm, KeySource.RawKey, 1)]
    [InlineData(CipherKind.ChaCha20Poly1305, KeySource.RawKey, 2_109_473)]
    [InlineData(CipherKind.Aes128Gcm, KeySource.Password, 1_048_576)]
    [InlineData(CipherKind.Aes256Gcm, KeySource.Password, 1_048_577)]
    [InlineData(CipherKind.ChaCha20Poly1305, KeySource.Password, 1)]
    public void RoundTripAcrossChunkBoundaries(CipherKind kind, KeySource source, int length)
    {
        var data = RandomNumberGenerator.GetBytes(length);
        var credential = Credential(kind, source);
        using var input = new MemoryStream(data);
        using var ciphertext = new MemoryStream();
        var encrypted = EncryptionService.Encrypt(input, ciphertext, kind, source, credential, 100_000);
        ciphertext.Position = 0;
        using var decrypted = new MemoryStream();
        var metadata = EncryptionService.Decrypt(ciphertext, decrypted, source, credential);
        Assert.Equal(data, decrypted.ToArray());
        Assert.Equal(kind, metadata.Algorithm);
        Assert.Equal(length, metadata.PlaintextLength);
        Assert.Equal(encrypted.LastTag, metadata.LastTag);
        Assert.Equal(encrypted.Salt, metadata.Salt);
        Assert.Equal(encrypted.Nonce, metadata.Nonce);
    }

    [Theory]
    [InlineData(KeySource.RawKey)]
    [InlineData(KeySource.Password)]
    public void WrongCredentialsAndTamperedFramesFail(KeySource source)
    {
        var algorithm = CipherKind.Aes256Gcm;
        var credential = Credential(algorithm, source);
        var bytes = Encrypt(new byte[1_048_580], source, credential);
        var wrong = (byte[])credential.Clone();
        wrong[0] ^= 1;
        Assert.Throws<AuthenticationTagMismatchException>(() => Decrypt(bytes, source, wrong));
        Assert.Throws<CryptographicException>(() => Decrypt(bytes, source == KeySource.RawKey ? KeySource.Password : KeySource.RawKey, credential));
        foreach (var offset in new[] { 41, 53, 1_048_700 - 80, bytes.Length - 1 })
        {
            var damaged = (byte[])bytes.Clone();
            damaged[offset] ^= 1;
            Assert.Throws<AuthenticationTagMismatchException>(() => Decrypt(damaged, source, credential));
        }
        Assert.Throws<FormatException>(() => Decrypt(bytes[..^1], source, credential));
        Assert.Throws<FormatException>(() => Decrypt([.. bytes, 0], source, credential));
        Assert.Throws<EndOfStreamException>(() => Decrypt(bytes[..10], source, credential));
    }

    [Fact]
    public void EncryptionsUseDifferentSaltNonceAndCiphertext()
    {
        byte[] key = new byte[32];
        var first = Encrypt([42], KeySource.RawKey, key);
        var second = Encrypt([42], KeySource.RawKey, key);
        Assert.NotEqual(first[24..40], second[24..40]);
        Assert.NotEqual(first[40..52], second[40..52]);
        Assert.NotEqual(first[52..], second[52..]);
    }

    [Fact]
    public void FailedAndCancelledOutputDoesNotReplaceDestination()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            var file = Path.Combine(folder.FullName, "original");
            File.WriteAllText(file, "original");
            var key = new byte[32];
            var data = Encrypt(new byte[1_048_600], KeySource.RawKey, key);
            data[^1] ^= 1;
            Assert.Throws<AuthenticationTagMismatchException>(() =>
                SafeFiles.Write(file, true, output => EncryptionService.Decrypt(new MemoryStream(data), output, KeySource.RawKey, key)));
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();
            Assert.Throws<OperationCanceledException>(() => SafeFiles.Write(file, true, output => output.WriteByte(1), cancelled.Token));
            Assert.Throws<IOException>(() => SafeFiles.Write(file, false, output => output.WriteByte(2)));
            Assert.Equal("original", File.ReadAllText(file));
            Assert.Single(folder.EnumerateFiles());
        }
        finally { folder.Delete(recursive: true); }
    }

    [Theory]
    [InlineData(PasswordAlgorithm.Argon2id)]
    [InlineData(PasswordAlgorithm.Bcrypt)]
    [InlineData(PasswordAlgorithm.Pbkdf2)]
    public void PasswordRecordsVerifyAndUseFreshSalts(PasswordAlgorithm algorithm)
    {
        var password = "correct π password"u8.ToArray();
        var options = new PasswordParameters(MemoryKiB: 1024, BcryptCost: 4, Pbkdf2Iterations: 1000);
        var first = PasswordService.Hash(password, algorithm, options);
        var second = PasswordService.Hash(password, algorithm, options);
        Assert.NotEqual(first, second);
        Assert.True(PasswordService.Verify(password, first));
        Assert.False(PasswordService.Verify("incorrect password"u8.ToArray(), first));
    }

    [Fact]
    public void PublishedPbkdf2Sha256VectorVerifies()
    {
        var salt = Convert.ToBase64String("saltSALTsaltSALTsaltSALTsaltSALTsalt"u8).TrimEnd('=');
        var derived = Convert.FromHexString("348c89dbcbd32b2f32d814b8116e84cf2b17347ebc1800181c4e2a1fb8dd53e1c635518c7dac47e9");
        var record = $"$pbkdf2-sha256$i=4096${salt}${Convert.ToBase64String(derived).TrimEnd('=')}";
        Assert.True(PasswordService.Verify("passwordPASSWORDpassword"u8.ToArray(), record));
    }

    [Fact]
    public void RejectsMalformedOrExcessivePasswordParameters()
    {
        var password = "password"u8.ToArray();
        Assert.Throws<FormatException>(() => PasswordService.Verify(password, "$argon2id$v=16$invalid"));
        Assert.Throws<ArgumentException>(() => PasswordService.Verify(password,
            "$2b$31$....................................................."));
        Assert.Throws<ArgumentException>(() => PasswordService.Hash(new byte[73], PasswordAlgorithm.Bcrypt, new()));
        Assert.Throws<ArgumentException>(() => PasswordService.Hash("hello\0"u8.ToArray(), PasswordAlgorithm.Bcrypt, new()));
        Assert.Throws<ArgumentException>(() => PasswordService.Hash(password, PasswordAlgorithm.Argon2id, new(MemoryKiB: 300_000)));
    }

    [Fact]
    public void EntropyUsesTheSizeOfTheDeduplicatedAlphabetAndWordList()
    {
        var password = PasswordService.Generate(40, "aaaaab");
        Assert.Equal(40, password.EntropyBits);
        Assert.All(password.Text, character => Assert.Contains(character, "ab"));
        var phrase = PasswordService.GeneratePassphrase(6, "-");
        Assert.Equal(6, phrase.Text.Split('-').Length);
        Assert.Equal(7776, phrase.AlphabetSize);
        Assert.Equal(6 * Math.Log2(7776), phrase.EntropyBits);
    }

    private static byte[] Credential(CipherKind kind, KeySource source) => source == KeySource.RawKey
        ? RandomNumberGenerator.GetBytes(EncryptionService.KeySize(kind)) : "test password \u03C0"u8.ToArray();

    private static byte[] Encrypt(byte[] plain, KeySource source, byte[] credential)
    {
        using var input = new MemoryStream(plain);
        using var output = new MemoryStream();
        EncryptionService.Encrypt(input, output, CipherKind.Aes256Gcm, source, credential, 100_000);
        return output.ToArray();
    }

    private static void Decrypt(byte[] cipher, KeySource source, byte[] credential)
    {
        using var input = new MemoryStream(cipher);
        using var output = new MemoryStream();
        EncryptionService.Decrypt(input, output, source, credential);
    }
}
