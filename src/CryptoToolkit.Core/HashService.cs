using System.Buffers.Binary;
using System.IO.Hashing;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Macs;
using Org.BouncyCastle.Crypto.Parameters;

namespace CryptoToolkit.Core;

public enum HashKind
{
    Md5, Sha1, Sha224, Sha256, Sha384, Sha512, Sha3_224, Sha3_256, Sha3_384, Sha3_512, Blake2b512,
    Blake2s256, Crc32, Blake3
}

public static class HashService
{
    public static string Label(HashKind kind) => kind switch
    {
        HashKind.Blake3 => "BLAKE3-256",
        HashKind.Md5 => "MD5 (legacy)",
        HashKind.Sha1 => "SHA-1 (legacy)",
        HashKind.Crc32 => "CRC32 (checksum)",
        HashKind.Blake2b512 => "BLAKE2b-512",
        HashKind.Blake2s256 => "BLAKE2s-256",
        _ when kind.ToString().Contains('_') => kind.ToString().Replace("Sha3_", "SHA3-"),
        _ => kind.ToString().Replace("Sha", "SHA-")
    };

    public static IReadOnlyDictionary<HashKind, byte[]> Compute(
        Stream input, IEnumerable<HashKind> kinds, byte[]? salt = null, bool prepend = true,
        byte[]? hmacKey = null, CancellationToken cancellation = default)
    {
        if (hmacKey is { Length: 0 })
            throw new ArgumentException("Enter a nonempty HMAC key.");
        var selected = kinds.Distinct().ToArray();
        if (selected.Length == 0)
            throw new ArgumentException("Select at least one algorithm.");
        if (hmacKey is not null && selected.Any(k => k is HashKind.Crc32 or HashKind.Blake3))
            throw new ArgumentException("HMAC is unavailable for CRC32 and BLAKE3.");

        var accumulators = selected.ToDictionary(kind => kind, kind => Create(kind, hmacKey));
        void Update(byte[] buffer, int count)
        {
            foreach (var accumulator in accumulators.Values)
                accumulator.Update(buffer, count);
        }

        if (prepend && salt is not null)
            Update(salt, salt.Length);
        SafeFiles.ReadBlocks(input, Update, cancellation);
        if (!prepend && salt is not null)
            Update(salt, salt.Length);
        return accumulators.ToDictionary(pair => pair.Key, pair => pair.Value.Finish());
    }

    private static Accumulator Create(HashKind kind, byte[]? hmacKey)
    {
        if (kind == HashKind.Crc32)
        {
            var crc = new Crc32();
            return new((data, count) => crc.Append(data.AsSpan(0, count)), () =>
            {
                var result = new byte[4];
                BinaryPrimitives.WriteUInt32BigEndian(result, crc.GetCurrentHashAsUInt32());
                return result;
            });
        }

        IDigest digest = kind switch
        {
            HashKind.Blake3 => new Blake3Digest(),
            HashKind.Md5 => new MD5Digest(),
            HashKind.Sha1 => new Sha1Digest(),
            HashKind.Sha224 => new Sha224Digest(),
            HashKind.Sha256 => new Sha256Digest(),
            HashKind.Sha384 => new Sha384Digest(),
            HashKind.Sha512 => new Sha512Digest(),
            HashKind.Sha3_224 => new Sha3Digest(224),
            HashKind.Sha3_256 => new Sha3Digest(256),
            HashKind.Sha3_384 => new Sha3Digest(384),
            HashKind.Sha3_512 => new Sha3Digest(512),
            HashKind.Blake2b512 => new Blake2bDigest(512),
            HashKind.Blake2s256 => new Blake2sDigest(256),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        if (hmacKey is null)
            return new((data, count) => digest.BlockUpdate(data, 0, count), () =>
            {
                var result = new byte[digest.GetDigestSize()];
                digest.DoFinal(result, 0);
                return result;
            });

        var mac = new HMac(digest);
        mac.Init(new KeyParameter(hmacKey));
        return new((data, count) => mac.BlockUpdate(data, 0, count), () =>
        {
            var result = new byte[mac.GetMacSize()];
            mac.DoFinal(result, 0);
            return result;
        });
    }

    private sealed record Accumulator(Action<byte[], int> Update, Func<byte[]> Finish);
}
