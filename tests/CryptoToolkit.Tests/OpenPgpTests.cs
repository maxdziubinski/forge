using System.Diagnostics;
using System.Security.Cryptography;
using CryptoToolkit.Core;
using Org.BouncyCastle.Bcpg.OpenPgp;

namespace CryptoToolkit.Tests;

public class OpenPgpTests
{
    private const string Passphrase = "CryptoToolkit integration test passphrase";
    private static readonly Lazy<OpenPgpKey> First = new(() =>
        OpenPgpService.Generate("CryptoToolkit Test", "crypto-test@example.invalid", 2048, 365, Passphrase.ToCharArray()));
    private static readonly Lazy<OpenPgpKey> Second = new(() =>
        OpenPgpService.Generate("Second Test", "second-test@example.invalid", 2048, 0, "second passphrase".ToCharArray()));

    [Fact]
    public void ArmoredKeysAndMultipleRecipientsRoundTrip()
    {
        var first = Import(Export(First.Value, true));
        var second = Import(Export(Second.Value, true));
        Assert.True(first.HasPrivateKey);
        Assert.False(first.HasUnprotectedPrivateKey);
        Assert.Equal(First.Value.Fingerprint, first.Fingerprint);
        Assert.Contains("crypto-test@example.invalid", first.Identity);
        Assert.NotNull(first.Expiry);
        Assert.Null(second.Expiry);
        var text = RandomNumberGenerator.GetBytes(380_091);
        using var plain = new MemoryStream(text);
        using var cipher = new MemoryStream();
        OpenPgpService.Encrypt(plain, cipher, [Import(Export(first, false)), Import(Export(second, false))], armored: true);
        var encoded = cipher.ToArray();
        Assert.Equal(text, Decrypt(encoded, first, Passphrase));
        Assert.Equal(text, Decrypt(encoded, second, "second passphrase"));
        Assert.Throws<CryptographicException>(() => Decrypt(encoded, first, "wrong"));
    }

    [Fact]
    public void BinaryEncryptedDataRejectsCorruptionAndMissingRecipients()
    {
        using var plain = new MemoryStream("A message to encrypt"u8.ToArray());
        using var output = new MemoryStream();
        OpenPgpService.Encrypt(plain, output, [First.Value], armored: false);
        var encrypted = output.ToArray();
        Assert.Throws<CryptographicException>(() => Decrypt(encrypted, Second.Value, "second passphrase"));
        encrypted[^2] ^= 0x01;
        Assert.ThrowsAny<Exception>(() => Decrypt(encrypted, First.Value, Passphrase));
    }

    [Fact]
    public void AttachedAndDetachedSignaturesDetectChanges()
    {
        byte[] message = "Signed text\nwith Unicode π."u8.ToArray();
        using var detached = new MemoryStream();
        OpenPgpService.Sign(new MemoryStream(message), detached, First.Value, Passphrase.ToCharArray(),
            detached: true, armored: true);
        var detachedBytes = detached.ToArray();
        var publicKey = Import(Export(First.Value, false));
        Assert.True(Assert.Single(OpenPgpService.VerifyDetached(new MemoryStream(message), new MemoryStream(detachedBytes), [publicKey])).Valid);
        Assert.False(Assert.Single(OpenPgpService.VerifyDetached(new MemoryStream("different"u8.ToArray()),
            new MemoryStream(detachedBytes), [publicKey])).Valid);
        Assert.Null(Assert.Single(OpenPgpService.VerifyDetached(new MemoryStream(message), new MemoryStream(detachedBytes), [])).Valid);

        using var attached = new MemoryStream();
        OpenPgpService.Sign(new MemoryStream(message), attached, First.Value, Passphrase.ToCharArray(), detached: false, armored: false);
        using var extracted = new MemoryStream();
        var result = OpenPgpService.VerifyAttached(new MemoryStream(attached.ToArray()), extracted, [publicKey]);
        Assert.True(Assert.Single(result).Valid);
        Assert.Equal(message, extracted.ToArray());
        Assert.Throws<CryptographicException>(() => OpenPgpService.Sign(new MemoryStream(message), Stream.Null,
            First.Value, "wrong passphrase".ToCharArray(), detached: true, armored: false));
    }

    [Fact]
    public void MalformedImportAndSignatureAreRejected()
    {
        var bad = "This is not a key or signature"u8.ToArray();
        var importError = Record.Exception(() => OpenPgpService.Import(new MemoryStream(bad)));
        Assert.True(importError is IOException or FormatException or PgpException, importError?.ToString());
        var signatureError = Record.Exception(() =>
            OpenPgpService.VerifyDetached(new MemoryStream(bad), new MemoryStream(bad), []));
        Assert.True(signatureError is IOException or FormatException or PgpException, signatureError?.ToString());
    }

    [GnuPgFact]
    public async Task GeneratedKeysEncryptionAndSignaturesInteroperateWithGnuPg()
    {
        var directory = Directory.CreateTempSubdirectory("ctk-gnupg-");
        var home = directory.CreateSubdirectory("home");
        try
        {
            var message = "OpenPGP interoperability test\nUTF-8: \u03bb"u8.ToArray();
            File.WriteAllBytes(Path.Combine(directory.FullName, "message.txt"), message);
            File.WriteAllBytes(Path.Combine(directory.FullName, "ctk-private.asc"), Export(First.Value, true));
            File.WriteAllBytes(Path.Combine(directory.FullName, "ctk-public.asc"), Export(First.Value, false));
            await Gpg(directory, home, "--import", "ctk-public.asc", "ctk-private.asc");

            var gpgKeyName = "GnuPG Test <gnupg-test@example.invalid>";
            await Gpg(directory, home, "--passphrase", Passphrase, "--quick-generate-key", gpgKeyName, "ed25519", "sign", "1d");
            var fingerprint = await Gpg(directory, home, "--with-colons", "--list-keys", gpgKeyName);
            var id = fingerprint.Split('\n').First(line => line.StartsWith("fpr:", StringComparison.Ordinal)).Split(':')[9];
            await Gpg(directory, home, "--passphrase", Passphrase, "--quick-add-key", id, "cv25519", "encr", "1d");
            await Gpg(directory, home, "--passphrase", Passphrase, "--quick-add-key", id, "ed25519", "sign", "1d");
            await Gpg(directory, home, "--armor", "--output", "gpg-public.asc", "--export", id);
            await Gpg(directory, home, "--passphrase", Passphrase, "--armor", "--output", "gpg-private.asc",
                "--export-secret-keys", id);
            var externalPublic = Import(File.ReadAllBytes(Path.Combine(directory.FullName, "gpg-public.asc")));
            var externalPrivate = Import(File.ReadAllBytes(Path.Combine(directory.FullName, "gpg-private.asc")));
            Assert.Equal(id, externalPublic.Fingerprint);
            var signer = externalPublic.PublicRing.GetPublicKeys().Single(k => !k.IsMasterKey && !k.IsEncryptionKey);
            var signingId = signer.KeyId.ToString("X16") + "!";

            using (var cipher = new MemoryStream())
            {
                OpenPgpService.Encrypt(new MemoryStream(message), cipher, [externalPublic, First.Value], armored: true);
                File.WriteAllBytes(Path.Combine(directory.FullName, "ctk-encrypted.asc"), cipher.ToArray());
                Assert.Equal(message, Decrypt(cipher.ToArray(), externalPrivate, Passphrase));
            }
            await Gpg(directory, home, "--passphrase", Passphrase, "--output", "gpg-decrypted.txt", "--decrypt", "ctk-encrypted.asc");
            Assert.Equal(message, File.ReadAllBytes(Path.Combine(directory.FullName, "gpg-decrypted.txt")));
            await Gpg(directory, home, "--trust-model", "always", "--recipient", First.Value.Fingerprint,
                "--output", "gpg-encrypted.pgp", "--encrypt", "message.txt");
            Assert.Equal(message, Decrypt(File.ReadAllBytes(Path.Combine(directory.FullName, "gpg-encrypted.pgp")), First.Value, Passphrase));

            using (var signature = new MemoryStream())
            {
                OpenPgpService.Sign(new MemoryStream(message), signature, First.Value, Passphrase.ToCharArray(),
                    detached: true, armored: true);
                File.WriteAllBytes(Path.Combine(directory.FullName, "ctk-signed.asc"), signature.ToArray());
            }
            await Gpg(directory, home, "--verify", "ctk-signed.asc", "message.txt");
            await Gpg(directory, home, "--passphrase", Passphrase, "--local-user", signingId,
                "--output", "gpg-detached.sig", "--detach-sign", "message.txt");
            using (var detached = File.OpenRead(Path.Combine(directory.FullName, "gpg-detached.sig")))
                Assert.True(Assert.Single(OpenPgpService.VerifyDetached(new MemoryStream(message), detached, [externalPublic])).Valid);

            var binding = Assert.Single(signer.GetSignaturesOfType(PgpSignature.SubkeyBinding));
            var unbound = PgpPublicKey.RemoveCertification(signer, binding);
            var incomplete = new OpenPgpKey(PgpPublicKeyRing.InsertPublicKey(externalPublic.PublicRing, unbound), null);
            using (var detached = File.OpenRead(Path.Combine(directory.FullName, "gpg-detached.sig")))
                Assert.Null(Assert.Single(OpenPgpService.VerifyDetached(new MemoryStream(message), detached, [incomplete])).Valid);

            await Gpg(directory, home, "--passphrase", Passphrase, "--local-user", signingId,
                "--output", "gpg-attached.pgp", "--sign", "message.txt");
            using var attached = File.OpenRead(Path.Combine(directory.FullName, "gpg-attached.pgp"));
            using var recovered = new MemoryStream();
            Assert.True(Assert.Single(OpenPgpService.VerifyAttached(attached, recovered, [externalPublic])).Valid);
            Assert.Equal(message, recovered.ToArray());
        }
        finally
        {
            var path = Path.Combine(Path.GetDirectoryName(GnuPgFactAttribute.Executable)!, OperatingSystem.IsWindows() ? "gpgconf.exe" : "gpgconf");
            if (File.Exists(path))
                await RunProcess(path, directory.FullName, ["--homedir", home.Name, "--kill", "all"], enforceSuccess: false);
            directory.Delete(recursive: true);
        }
    }

    private static async Task<string> Gpg(DirectoryInfo directory, DirectoryInfo home, params string[] args) =>
        await RunProcess(GnuPgFactAttribute.Executable, directory.FullName,
            ["--no-options", "--homedir", home.Name, "--batch", "--yes", "--no-tty", "--pinentry-mode", "loopback",
                "--no-auto-key-retrieve", "--auto-key-locate", "clear", .. args]);

    private static async Task<string> RunProcess(string executable, string directory, string[] arguments, bool enforceSuccess = true)
    {
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = directory, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var arg in arguments)
            start.ArgumentList.Add(arg);
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(75));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }
        var errorText = await errors;
        if (enforceSuccess)
            Assert.True(process.ExitCode == 0, $"GnuPG exited {process.ExitCode}. {errorText}");
        return await output;
    }

    private static OpenPgpKey Import(byte[] data) => Assert.Single(OpenPgpService.Import(new MemoryStream(data)));

    private static byte[] Export(OpenPgpKey key, bool privateKey)
    {
        using var output = new MemoryStream();
        OpenPgpService.Export(key, output, privateKey);
        return output.ToArray();
    }

    private static byte[] Decrypt(byte[] data, OpenPgpKey key, string passphrase)
    {
        using var output = new MemoryStream();
        OpenPgpService.Decrypt(new MemoryStream(data), output, [key], passphrase.ToCharArray());
        return output.ToArray();
    }
}

public sealed class GnuPgFactAttribute : FactAttribute
{
    public static string Executable { get; } = FindExecutable() ?? "";

    public GnuPgFactAttribute()
    {
        if (Executable.Length == 0)
            Skip = "GnuPG is unavailable. Set CRYPTOTOOLKIT_GPG to a local gpg executable.";
    }

    private static string? FindExecutable()
    {
        var configured = Environment.GetEnvironmentVariable("CRYPTOTOOLKIT_GPG");
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
            return Path.GetFullPath(configured);
        var windows = OperatingSystem.IsWindows();
        var name = windows ? "gpg.exe" : "gpg";
        var path = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator);
        foreach (var folder in path)
        {
            var candidate = Path.Combine(folder.Trim('"'), name);
            if (File.Exists(candidate))
                return Path.GetFullPath(candidate);
        }
        if (!windows)
            return null;
        var git = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Git", "usr", "bin", name);
        return File.Exists(git) ? git : null;
    }
}
