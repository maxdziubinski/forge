using System.Buffers.Binary;
using System.Security.Cryptography;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Parameters;
using PortableChaCha = Org.BouncyCastle.Crypto.Modes.ChaCha20Poly1305;

namespace CryptoToolkit.Core;

public enum CipherKind : byte { Aes128Gcm = 1, Aes256Gcm = 2, ChaCha20Poly1305 = 3 }
public enum KeySource : byte { RawKey, Password }

public sealed record EncryptionMetadata(
    CipherKind Algorithm, KeySource KeySource, int Iterations, long PlaintextLength,
    byte[] Salt, byte[] Nonce, byte[] LastTag);

public static class EncryptionService
{
    private static ReadOnlySpan<byte> Magic => "CTKAEAD1"u8;
    private const int HeaderSize = 52;
    private const int ChunkSize = 1024 * 1024;
    private const int TagSize = 16;
    public const int DefaultIterations = 600_000;

    public static int KeySize(CipherKind kind) => kind switch
    {
        CipherKind.Aes128Gcm => 16,
        CipherKind.Aes256Gcm or CipherKind.ChaCha20Poly1305 => 32,
        _ => throw new FormatException("Unknown encryption algorithm.")
    };

    public static EncryptionMetadata Encrypt(Stream input, Stream output, CipherKind algorithm,
        KeySource keySource, byte[] credential, int iterations = DefaultIterations, CancellationToken cancellation = default)
    {
        var length = input.Length - input.Position;
        var frames = FrameCount(length);
        var header = new byte[HeaderSize];
        Magic.CopyTo(header);
        header[8] = (byte)algorithm;
        header[9] = (byte)keySource;
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(12), keySource == KeySource.Password ? iterations : 0);
        BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(16), length);
        RandomNumberGenerator.Fill(header.AsSpan(24, 16));
        RandomNumberGenerator.Fill(header.AsSpan(40, 12));
        return Transform(input, output, credential, header, frames, decrypt: false, cancellation);
    }

    public static EncryptionMetadata Decrypt(
        Stream input, Stream output, KeySource keySource, byte[] credential, CancellationToken cancellation = default)
    {
        var header = new byte[HeaderSize];
        input.ReadExactly(header);
        var metadata = ReadHeader(header);
        if (metadata.KeySource != keySource)
            throw new CryptographicException($"This data requires a {DescribeKeySource(metadata.KeySource)}.");
        var frames = FrameCount(metadata.PlaintextLength);
        if (input.Length - input.Position != metadata.PlaintextLength + frames * TagSize)
            throw new FormatException("Encrypted data is truncated or contains trailing bytes.");
        return Transform(input, output, credential, header, frames, decrypt: true, cancellation);
    }

    public static string DescribeKeySource(KeySource source) => source == KeySource.Password ? "password" : "raw key";

    private static EncryptionMetadata Transform(Stream input, Stream output, byte[] credential,
        byte[] header, long frames, bool decrypt, CancellationToken cancellation)
    {
        var metadata = ReadHeader(header);
        cancellation.ThrowIfCancellationRequested();
        var key = GetKey(metadata, credential);
        var size = (int)Math.Min(metadata.PlaintextLength, ChunkSize);
        var source = new byte[size];
        var target = new byte[size];
        var tag = new byte[TagSize];
        var useChaCha = metadata.Algorithm == CipherKind.ChaCha20Poly1305;
        var combined = useChaCha ? new byte[size + TagSize] : null;
        Span<byte> aad = stackalloc byte[HeaderSize + 4];
        header.CopyTo(aad);
        Span<byte> nonce = stackalloc byte[12];
        metadata.Nonce.CopyTo(nonce);
        var suffix = BinaryPrimitives.ReadUInt32LittleEndian(nonce[8..]);
        try
        {
            using var aes = useChaCha ? null : new AesGcm(key, TagSize);
            var cha = useChaCha ? new PortableChaCha() : null;
            var chaKey = useChaCha ? new KeyParameter(key) : null;
            if (!decrypt)
                output.Write(header);

            var remaining = metadata.PlaintextLength;
            for (long index = 0; index < frames; index++)
            {
                cancellation.ThrowIfCancellationRequested();
                var count = (int)Math.Min(remaining, ChunkSize);
                var from = source.AsSpan(0, count);
                var to = target.AsSpan(0, count);
                input.ReadExactly(from);
                BinaryPrimitives.WriteUInt32LittleEndian(aad[HeaderSize..], (uint)index);
                BinaryPrimitives.WriteUInt32LittleEndian(nonce[8..], suffix ^ (uint)index);
                cha?.Init(!decrypt, new AeadParameters(chaKey!, TagSize * 8, nonce.ToArray(), aad.ToArray()));
                if (decrypt)
                {
                    input.ReadExactly(tag);
                    if (aes is not null)
                        aes.Decrypt(nonce, from, tag, to, aad);
                    else
                    {
                        var frame = combined.AsSpan(0, count + TagSize);
                        from.CopyTo(frame);
                        tag.CopyTo(frame[count..]);
                        FinishChaCha(cha!, frame, to);
                    }
                    output.Write(to);
                }
                else
                {
                    if (aes is not null)
                        aes.Encrypt(nonce, from, to, tag, aad);
                    else
                    {
                        var frame = combined.AsSpan(0, count + TagSize);
                        FinishChaCha(cha!, from, frame);
                        frame[..count].CopyTo(to);
                        frame[count..].CopyTo(tag);
                    }
                    output.Write(to);
                    output.Write(tag);
                }
                remaining -= count;
            }
            return metadata with { LastTag = tag };
        }
        finally
        {
            ByteText.Clear(key);
            ByteText.Clear(source);
            ByteText.Clear(target);
            ByteText.Clear(combined);
        }
    }

    private static void FinishChaCha(PortableChaCha cipher, ReadOnlySpan<byte> input, Span<byte> output)
    {
        try
        {
            var used = cipher.ProcessBytes(input, output);
            if (used + cipher.DoFinal(output[used..]) != output.Length)
                throw new CryptographicException("Unexpected ChaCha20-Poly1305 frame length.");
        }
        catch (InvalidCipherTextException)
        {
            throw new AuthenticationTagMismatchException();
        }
    }

    private static EncryptionMetadata ReadHeader(byte[] header)
    {
        if (!header.AsSpan(0, 8).SequenceEqual(Magic) || header[10] != 0 || header[11] != 0)
            throw new FormatException("This is not a supported CryptoToolkit encrypted payload.");
        var algorithm = (CipherKind)header[8];
        _ = KeySize(algorithm);
        var keySource = (KeySource)header[9];
        var iterations = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(12));
        var length = BinaryPrimitives.ReadInt64LittleEndian(header.AsSpan(16));
        var valid = keySource switch
        {
            KeySource.RawKey => iterations == 0,
            KeySource.Password => iterations is >= 100_000 and <= 5_000_000,
            _ => false
        };
        if (!valid)
            throw new FormatException("Invalid key derivation metadata. PBKDF2 requires 100,000–5,000,000 iterations.");
        _ = FrameCount(length);
        return new(algorithm, keySource, iterations, length,
            header[24..40], header[40..52], []);
    }

    private static long FrameCount(long length)
    {
        if (length < 0 || length > (1L << 40))
            throw new FormatException("Plaintext exceeds the 1 TiB format limit or has an invalid length.");
        return length == 0 ? 1 : 1 + (length - 1) / ChunkSize;
    }

    private static byte[] GetKey(EncryptionMetadata metadata, byte[] credential)
    {
        var length = KeySize(metadata.Algorithm);
        if (metadata.KeySource == KeySource.RawKey)
        {
            if (credential.Length != length)
                throw new CryptographicException($"This algorithm requires a {length}-byte key.");
            return HKDF.DeriveKey(HashAlgorithmName.SHA256, credential, length, metadata.Salt,
                [.. Magic, (byte)metadata.Algorithm]);
        }
        if (credential.Length == 0)
            throw new ArgumentException("Enter a password.");
        return Rfc2898DeriveBytes.Pbkdf2(credential, metadata.Salt, metadata.Iterations, HashAlgorithmName.SHA256, length);
    }
}
