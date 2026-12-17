using System.Security.Cryptography;
using Org.BouncyCastle.Bcpg;
using Org.BouncyCastle.Bcpg.OpenPgp;
using Org.BouncyCastle.Bcpg.Sig;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Security;

namespace CryptoToolkit.Core;

public sealed record OpenPgpKey(PgpPublicKeyRing PublicRing, PgpSecretKeyRing? SecretRing)
{
    public PgpPublicKey Primary => PublicRing.GetPublicKey();
    public string Fingerprint => Convert.ToHexString(Primary.GetFingerprint());
    public string KeyId => Primary.KeyId.ToString("X16");
    public string Identity => string.Join(", ", Primary.GetUserIds().Select(id => SafeLabel(id)));
    private static string SafeLabel(string id) => new(id.Select(c => char.IsControl(c) ||
        char.GetUnicodeCategory(c) is System.Globalization.UnicodeCategory.Format or
            System.Globalization.UnicodeCategory.LineSeparator or System.Globalization.UnicodeCategory.ParagraphSeparator
        ? ' ' : c).ToArray());
    public bool HasPrivateKey => SecretRing?.GetSecretKeys().Any(key => !key.IsPrivateKeyEmpty) == true;
    public bool HasUnprotectedPrivateKey => SecretRing?.GetSecretKeys().Any(key => !key.IsPrivateKeyEmpty &&
        key.KeyEncryptionAlgorithm == SymmetricKeyAlgorithmTag.Null) == true;
    public DateTime? Expiry => OpenPgpService.Expiry(Primary, Primary);
    public override string ToString() => $"{(Identity.Length == 0 ? "(no user ID)" : Identity)}  ·  {KeyId}"
        + (HasPrivateKey ? "  ·  Private + public" : "  ·  Public");
}

public sealed record SignatureResult(string KeyId, string? Fingerprint, string? Identity, bool? Valid);
public sealed record PgpDecryptionResult(bool HasEmbeddedSignature);

public static class OpenPgpService
{
    private const int MaxCompressionDepth = 8;

    public static OpenPgpKey Generate(string name, string email, int bits, int validityDays, char[] passphrase,
        CancellationToken cancellation = default)
    {
        name = name.Trim();
        email = email.Trim();
        if (name.Length is < 1 or > 160 || name.Any(char.IsControl) || name.Contains('<') || name.Contains('>') ||
            email.Length > 254 || email.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c is '<' or '>') ||
            (email.Length != 0 && (email.Count(c => c == '@') != 1 || email.StartsWith('@') || email.EndsWith('@'))))
            throw new ArgumentException("Enter a name and, optionally, a valid email address.");
        if (passphrase.Length == 0)
            throw new ArgumentException("Choose a passphrase to protect the private key.");
        if (bits is not (2048 or 3072 or 4096) || validityDays is < 0 or > 3650)
            throw new ArgumentException("Use RSA 2048, 3072 or 4096 and 0–3650 validity days.");

        var random = new SecureRandom();
        var generator = new RsaKeyPairGenerator();
        generator.Init(new RsaKeyGenerationParameters(BigInteger.ValueOf(65_537), random, bits, 100));
        var now = DateTime.UtcNow;
        cancellation.ThrowIfCancellationRequested();
        var primary = new PgpKeyPair(PublicKeyAlgorithmTag.RsaGeneral, generator.GenerateKeyPair(), now);
        cancellation.ThrowIfCancellationRequested();
        var encryption = new PgpKeyPair(PublicKeyAlgorithmTag.RsaGeneral, generator.GenerateKeyPair(), now);
        cancellation.ThrowIfCancellationRequested();
        var primaryPackets = new PgpSignatureSubpacketGenerator();
        primaryPackets.SetKeyFlags(false, KeyFlags.CertifyOther | KeyFlags.SignData);
        primaryPackets.SetPreferredHashAlgorithms(false, [(int)HashAlgorithmTag.Sha256, (int)HashAlgorithmTag.Sha512]);
        primaryPackets.SetPreferredSymmetricAlgorithms(false, [(int)SymmetricKeyAlgorithmTag.Aes256,
            (int)SymmetricKeyAlgorithmTag.Aes192, (int)SymmetricKeyAlgorithmTag.Aes128]);
        primaryPackets.SetPreferredCompressionAlgorithms(false, [(int)CompressionAlgorithmTag.ZLib,
            (int)CompressionAlgorithmTag.Zip, (int)CompressionAlgorithmTag.Uncompressed]);
        primaryPackets.SetFeature(false, Features.FEATURE_MODIFICATION_DETECTION);
        var subPackets = new PgpSignatureSubpacketGenerator();
        subPackets.SetKeyFlags(false, KeyFlags.EncryptComms | KeyFlags.EncryptStorage);
        if (validityDays != 0)
        {
            primaryPackets.SetKeyExpirationTime(false, validityDays * 86_400L);
            subPackets.SetKeyExpirationTime(false, validityDays * 86_400L);
        }

        var keyRing = new PgpKeyRingGenerator(PgpSignature.PositiveCertification, primary,
            email.Length == 0 ? name : $"{name} <{email}>", SymmetricKeyAlgorithmTag.Aes256,
            HashAlgorithmTag.Sha256, true, passphrase, true, primaryPackets.Generate(), null, random);
        keyRing.AddSubKey(encryption, subPackets.Generate(), null, HashAlgorithmTag.Sha256);
        return new(keyRing.GeneratePublicKeyRing(), keyRing.GenerateSecretKeyRing());
    }

    public static IReadOnlyList<OpenPgpKey> Import(Stream input)
    {
        using var decoded = PgpUtilities.GetDecoderStream(input);
        var packets = new PgpObjectFactory(decoded);
        var keys = new List<OpenPgpKey>();
        while (packets.NextPgpObject() is { } packet)
        {
            switch (packet)
            {
                case PgpPublicKeyRing publicRing:
                    keys.Add(new(publicRing, null));
                    break;
                case PgpSecretKeyRing secretRing:
                    using (var buffer = new MemoryStream())
                    {
                        foreach (var key in secretRing.GetPublicKeys())
                            key.Encode(buffer);
                        buffer.Position = 0;
                        keys.Add(new(new PgpPublicKeyRing(buffer), secretRing));
                    }
                    break;
                default:
                    throw new FormatException("The input contains data other than OpenPGP keys.");
            }
        }
        if (keys.Count == 0)
            throw new FormatException("No OpenPGP keys were found.");
        return keys;
    }

    public static void Export(OpenPgpKey key, Stream output, bool includePrivate)
    {
        if (includePrivate && !key.HasPrivateKey)
            throw new ArgumentException("The selected key has no private material.");
        if (includePrivate && key.HasUnprotectedPrivateKey)
            throw new ArgumentException("Protect this imported private key with a passphrase in your OpenPGP client before exporting it.");
        using var armor = new ArmoredOutputStream(output);
        if (includePrivate)
            key.SecretRing!.Encode(armor);
        else
            key.PublicRing.Encode(armor);
    }

    public static void Encrypt(Stream input, Stream output, IEnumerable<OpenPgpKey> recipients, bool armored,
        CancellationToken cancellation = default)
    {
        var keys = recipients.DistinctBy(key => key.Fingerprint).Select(EncryptionKey).ToArray();
        if (keys.Length == 0)
            throw new ArgumentException("Select at least one recipient in the key list.");
        using var armor = armored ? new ArmoredOutputStream(output) : null;
        var generator = new PgpEncryptedDataGenerator(SymmetricKeyAlgorithmTag.Aes256, true, new SecureRandom());
        foreach (var key in keys)
            generator.AddMethod(key);
        using var encrypted = generator.Open((Stream?)armor ?? output, new byte[SafeFiles.BufferSize]);
        using var literal = OpenLiteral(encrypted);
        SafeFiles.Copy(input, literal, cancellation);
    }

    public static PgpDecryptionResult Decrypt(Stream input, Stream output, IEnumerable<OpenPgpKey> keys, char[] passphrase,
        CancellationToken cancellation = default)
    {
        using var decoded = PgpUtilities.GetDecoderStream(input);
        var encryptedPackets = new PgpObjectFactory(decoded);
        if (Next(encryptedPackets) is not PgpEncryptedDataList encrypted)
            throw new FormatException("No OpenPGP encrypted message was found.");
        var privateKeys = keys.Where(key => key.HasPrivateKey).SelectMany(key => key.SecretRing!.GetSecretKeys())
            .Where(key => !key.IsPrivateKeyEmpty).ToLookup(key => key.KeyId);
        var found = false;
        foreach (var packet in encrypted.GetEncryptedDataObjects().OfType<PgpPublicKeyEncryptedData>())
        {
            foreach (var key in packet.KeyId == 0 ? privateKeys.SelectMany(group => group) : privateKeys[packet.KeyId])
            {
                cancellation.ThrowIfCancellationRequested();
                found = true;
                PgpPrivateKey? privateKey;
                try { privateKey = key.ExtractPrivateKeyUtf8(passphrase); }
                catch (PgpException) { continue; }
                if (privateKey is null)
                    continue;
                // Check recipient wrapping before opening the shared encrypted payload stream.
                try { _ = packet.GetSymmetricAlgorithm(privateKey); }
                catch (PgpException) { continue; }
                if (!packet.IsIntegrityProtected())
                    throw new CryptographicException("This OpenPGP message lacks integrity protection.");

                using var stream = packet.GetDataStream(privateKey);
                var content = Unwrap(stream, out var first);
                var signed = first is PgpOnePassSignatureList;
                if (signed)
                    first = Next(content);
                if (first is not PgpLiteralData literal)
                    throw new FormatException("The OpenPGP message does not contain supported literal data.");
                SafeFiles.Copy(literal.GetInputStream(), output, cancellation);
                if (signed && Next(content) is not PgpSignatureList)
                    throw new FormatException("The embedded signature packets are incomplete.");
                if (Next(content) is not null)
                    throw new FormatException("Unexpected data after the OpenPGP message.");
                SafeFiles.Copy(stream, Stream.Null, cancellation);
                if (!packet.Verify())
                    throw new CryptographicException("OpenPGP message integrity verification failed.");
                if (Next(encryptedPackets) is not null)
                    throw new FormatException("Unexpected data after the encrypted message.");
                return new(signed);
            }
        }
        throw new CryptographicException(found ? "The passphrase or recipient key could not unlock the message." :
            "Import the private key for one of this message’s recipients.");
    }

    public static void Sign(Stream input, Stream output, OpenPgpKey key, char[] passphrase, bool detached, bool armored,
        CancellationToken cancellation = default)
    {
        var signing = SigningKey(key);
        PgpPrivateKey privateKey;
        try { privateKey = signing.ExtractPrivateKeyUtf8(passphrase); }
        catch (PgpException) { throw new CryptographicException("The passphrase could not unlock the signing key."); }
        var generator = new PgpSignatureGenerator(signing.PublicKey.Algorithm, HashAlgorithmTag.Sha256);
        generator.InitSign(PgpSignature.BinaryDocument, privateKey);
        using var armor = armored ? new ArmoredOutputStream(output) : null;
        var destination = (Stream?)armor ?? output;
        if (detached)
            SafeFiles.ReadBlocks(input, (data, count) => generator.Update(data, 0, count), cancellation);
        else
        {
            generator.GenerateOnePassVersion(false).Encode(destination);
            using var literal = OpenLiteral(destination);
            SafeFiles.ReadBlocks(input, (data, count) =>
            {
                generator.Update(data, 0, count);
                literal.Write(data, 0, count);
            }, cancellation);
        }
        generator.Generate().Encode(destination);
    }

    public static IReadOnlyList<SignatureResult> VerifyDetached(Stream input, Stream signatureStream,
        IEnumerable<OpenPgpKey> keys, CancellationToken cancellation = default)
    {
        using var decoded = PgpUtilities.GetDecoderStream(signatureStream);
        var packets = Unwrap(decoded, out var first);
        if (first is not PgpSignatureList signatures || signatures.Count == 0 || Next(packets) is not null)
            throw new FormatException("The supplied data is not a detached OpenPGP signature.");
        var items = Enumerable.Range(0, signatures.Count).Select(i => signatures[i]).ToArray();
        foreach (var item in items)
            CheckDocument(item.SignatureType, item.HashAlgorithm);
        var signers = items.Select(signature => FindKey(keys, signature.KeyId)).ToArray();
        for (var i = 0; i < items.Length; i++)
            if (signers[i] is { } signer)
                items[i].InitVerify(signer.Key);
        SafeFiles.ReadBlocks(input, (data, count) =>
        {
            for (var i = 0; i < items.Length; i++)
                if (signers[i] is not null)
                    items[i].Update(data, 0, count);
        }, cancellation);
        return items.Select((signature, i) => Result(signature.KeyId, signers[i],
            () => signature.Verify())).ToArray();
    }

    public static IReadOnlyList<SignatureResult> VerifyAttached(Stream input, Stream output, IEnumerable<OpenPgpKey> keys,
        CancellationToken cancellation = default)
    {
        using var decoded = PgpUtilities.GetDecoderStream(input);
        var packets = Unwrap(decoded, out var first);
        if (first is not PgpOnePassSignatureList firstSignatures || firstSignatures.Count == 0 ||
            Next(packets) is not PgpLiteralData literal)
            throw new FormatException("The input is not a supported OpenPGP signed message.");
        var items = Enumerable.Range(0, firstSignatures.Count).Select(i => firstSignatures[i]).ToArray();
        foreach (var item in items)
            CheckDocument(item.SignatureType, item.HashAlgorithm);
        var signers = items.Select(signature => FindKey(keys, signature.KeyId)).ToArray();
        for (var i = 0; i < items.Length; i++)
            if (signers[i] is { } signer)
                items[i].InitVerify(signer.Key);
        SafeFiles.ReadBlocks(literal.GetInputStream(), (data, count) =>
        {
            for (var i = 0; i < items.Length; i++)
                if (signers[i] is not null)
                    items[i].Update(data, 0, count);
            output.Write(data, 0, count);
        }, cancellation);
        if (Next(packets) is not PgpSignatureList endings || endings.Count != items.Length || Next(packets) is not null)
            throw new FormatException("The signed OpenPGP message has incomplete or unexpected signature packets.");
        return items.Select((signature, i) =>
        {
            var ending = endings[items.Length - 1 - i];
            return Result(signature.KeyId, signers[i], () => ending.KeyId == signature.KeyId &&
                ending.HashAlgorithm == signature.HashAlgorithm && ending.KeyAlgorithm == signature.KeyAlgorithm &&
                ending.SignatureType == signature.SignatureType && signature.Verify(ending));
        }).ToArray();
    }

    private static void CheckDocument(int type, HashAlgorithmTag hash)
    {
        if (type is not (PgpSignature.BinaryDocument or PgpSignature.CanonicalTextDocument))
            throw new FormatException("Expected an OpenPGP document signature.");
        if (hash is HashAlgorithmTag.MD5 or HashAlgorithmTag.Sha1 or HashAlgorithmTag.RipeMD160)
            throw new FormatException("This legacy signature hash is unsuitable for document verification.");
    }

    public static DateTime? Expiry(PgpPublicKey key, PgpPublicKey primary)
    {
        var seconds = key.GetValidSeconds(primary);
        if (seconds == 0)
            return null;
        var maximum = (long)(DateTime.MaxValue - key.CreationTime).TotalSeconds - 1;
        return key.CreationTime.AddSeconds(Math.Min(maximum, seconds));
    }

    private static PgpPublicKey EncryptionKey(OpenPgpKey ring)
    {
        if (!Usable(ring.Primary, ring.Primary))
            throw new ArgumentException($"Recipient {ring.KeyId} is expired or revoked.");
        return ring.PublicRing.GetPublicKeys().Where(key => key.IsEncryptionKey && Usable(key, ring.Primary) &&
                HasUsage(key, ring.Primary, KeyFlags.EncryptComms | KeyFlags.EncryptStorage))
            .OrderBy(key => key.IsMasterKey).ThenByDescending(key => key.CreationTime).FirstOrDefault()
            ?? throw new ArgumentException($"Key {ring.KeyId} has no usable encryption key.");
    }

    private static PgpSecretKey SigningKey(OpenPgpKey ring)
    {
        if (!Usable(ring.Primary, ring.Primary))
            throw new ArgumentException("The selected signing key is expired or revoked.");
        return ring.SecretRing?.GetSecretKeys().Where(key => !key.IsPrivateKeyEmpty && key.IsSigningKey &&
                Usable(key.PublicKey, ring.Primary) && HasUsage(key.PublicKey, ring.Primary, KeyFlags.SignData))
            .OrderByDescending(key => key.PublicKey.IsMasterKey).FirstOrDefault()
            ?? throw new ArgumentException("The selected key has no usable private signing key.");
    }

    private static bool Usable(PgpPublicKey key, PgpPublicKey primary) =>
        !key.HasRevocation() && key.CreationTime <= DateTime.UtcNow &&
        (Expiry(key, primary) is not { } expiry || expiry > DateTime.UtcNow);

    private static bool HasUsage(PgpPublicKey key, PgpPublicKey primary, int flags)
    {
        var signatures = key.IsMasterKey ? key.GetUserIds().SelectMany(id =>
            (key.GetSignaturesForId(id) ?? []).Where(sig => sig.KeyId == primary.KeyId && VerifyBinding(sig, primary, key, id)))
            : key.GetSignaturesOfType(PgpSignature.SubkeyBinding)
                .Where(sig => sig.KeyId == primary.KeyId && VerifyBinding(sig, primary, key, null));
        var certification = signatures.OrderByDescending(sig => sig.CreationTime).FirstOrDefault();
        if (certification is null)
            return false;
        var usage = certification.GetHashedSubPackets()?.GetKeyFlags() ?? 0;
        if (usage != 0 && (usage & flags) == 0)
            return false;
        if (key.IsMasterKey || (flags & KeyFlags.SignData) == 0)
            return true;

        // RFC 9580 §5.2.1.8 requires the signing subkey to certify the pair too.
        foreach (var packets in new[] { certification.GetHashedSubPackets(), certification.GetUnhashedSubPackets() })
        {
            var embedded = packets?.GetEmbeddedSignatures();
            for (var i = 0; embedded is not null && i < embedded.Count; i++)
            {
                var back = embedded[i];
                if (back.SignatureType != PgpSignature.PrimaryKeyBinding)
                    continue;
                try
                {
                    back.InitVerify(key);
                    if (back.VerifyCertification(primary, key))
                        return true;
                }
                catch (PgpException) { }
            }
        }
        return false;
    }

    private static bool VerifyBinding(PgpSignature sig, PgpPublicKey primary, PgpPublicKey key, string? identity)
    {
        try
        {
            sig.InitVerify(primary);
            return identity is null ? sig.VerifyCertification(primary, key) : sig.VerifyCertification(identity, primary);
        }
        catch (PgpException) { return false; }
    }

    private static Stream OpenLiteral(Stream output) => new PgpLiteralDataGenerator().Open(output,
        PgpLiteralData.Binary, string.Empty, DateTime.UnixEpoch, new byte[SafeFiles.BufferSize]);

    private static PgpObject? Next(PgpObjectFactory factory)
    {
        var packet = factory.NextPgpObject();
        while (packet is PgpMarker)
            packet = factory.NextPgpObject();
        return packet;
    }

    private static PgpObjectFactory Unwrap(Stream stream, out PgpObject? first)
    {
        var factory = new PgpObjectFactory(stream);
        first = Next(factory);
        for (var depth = 0; first is PgpCompressedData compressed; depth++)
        {
            if (depth == MaxCompressionDepth)
                throw new FormatException("The OpenPGP message nests too many compression layers.");
            factory = new PgpObjectFactory(compressed.GetDataStream());
            first = Next(factory);
        }
        return factory;
    }

    private static (OpenPgpKey Owner, PgpPublicKey Key)? FindKey(IEnumerable<OpenPgpKey> keys, long id)
    {
        var matches = keys.Select(ring => (Owner: ring, Key: ring.PublicRing.GetPublicKey(id)))
            .Where(entry => entry.Key is not null &&
                (entry.Key.IsMasterKey || HasUsage(entry.Key, entry.Owner.Primary, KeyFlags.SignData)))
            .DistinctBy(entry => Convert.ToHexString(entry.Key.GetFingerprint())).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    private static SignatureResult Result(long id, (OpenPgpKey Owner, PgpPublicKey Key)? signer, Func<bool> verify) =>
        new(id.ToString("X16"), signer?.Owner.Fingerprint, signer?.Owner.Identity, signer is null ? null : verify());
}
