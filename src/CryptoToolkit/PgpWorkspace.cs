using System.Collections.ObjectModel;
using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using CryptoToolkit.Core;

namespace CryptoToolkit.Desktop;

public partial class CryptoView
{
    private readonly ObservableCollection<OpenPgpKey> keyRing = [];

    private enum PgpAction { Encrypt, Decrypt, Sign, DetachedSign, Verify, DetachedVerify }

    private void BuildPgp()
    {
        Heading("OpenPGP", "Encrypt data for recipients, sign documents and manage OpenPGP keys.");
        var section = Ui.Choice("OpenPGP tool", new[] { (false, "Messages and files"), (true, "Key management") });
        var workspace = new StackPanel();
        Workspace.Children.Add(Ui.Field("Tool", section));
        Workspace.Children.Add(workspace);
        void Render()
        {
            workspace.Children.Clear();
            if (Ui.Value<bool>(section))
                BuildKeyManager(workspace, section);
            else
                BuildPgpOperations(workspace, section);
        }
        section.SelectionChanged += (_, _) => Render();
        Render();
    }

    private void BuildKeyManager(Panel panel, ComboBox section)
    {
        var form = new StackPanel();
        var list = KeyList("Session keys", multi: false);
        var info = Ui.Text("Selected key details", height: 93, output: true);
        info.FontSize = 13;
        var details = Ui.Field("Selected key details", Ui.ResizableOutput(info,Workspace));
        var copy = Ui.Button("Copy fingerprint", "copy");
        copy.Click += (_, _) => Guard(() =>
        {
            if (list.SelectedItem is OpenPgpKey key)
                CopyText(key.Fingerprint);
        });
        var publicExport = Ui.Button("Export public", "download");
        var privateExport = Ui.Button("Export private", "download");
        var remove = Ui.Button("Remove from session", "close");
        var keyActions = Ui.Toolbar(copy, publicExport, privateExport, remove);
        void ShowKey()
        {
            var key = list.SelectedItem as OpenPgpKey;
            info.Text = key is null ? "" : DescribeKey(key);
            Ui.Visible(details, key is not null);
            Ui.Visible(keyActions, key is not null);
            privateExport.IsEnabled = key is { HasPrivateKey: true, HasUnprotectedPrivateKey: false };
        }
        list.SelectionChanged += (_, _) => ShowKey();
        ShowKey();
        form.Children.Add(Ui.Field("Session keys", KeyListFrame(list)));
        form.Children.Add(details);
        form.Children.Add(keyActions);
        form.Children.Add(Ui.Note("Keys stay in memory for this session. Private key export requires a passphrase-protected key."));

        var tool = Ui.Choice("Key management action", new[] { (false, "Import OpenPGP keys"), (true, "Generate RSA key pair") });
        form.Children.Add(Ui.Field("Action", tool));
        var import = Source("Armoured key or key file", streamFile: true, mono: true, height: 84);
        form.Children.Add(import.View);
        var generator = new StackPanel();
        var name = Ui.Text("Name");
        var email = Ui.Text("Email");
        generator.Children.Add(Ui.Columns([Ui.Field("Name", name), Ui.Field("Email (optional)", email)]));
        var bits = Ui.Choice("RSA key size", new[] { (2048, "RSA 2048 (legacy)"), (3072, "RSA 3072"), (4096, "RSA 4096") }, 1);
        var expiry = Ui.Text("Validity in days", "730");
        generator.Children.Add(Ui.Columns([Ui.Field("Key size", bits), Ui.Field("Validity in days (0 = no expiry)", expiry)]));
        var passphrase = new Ui.PasswordEntry("Private key passphrase");
        generator.Children.Add(Ui.Field("Private key passphrase", passphrase.View));
        form.Children.Add(generator);

        var controls = Actions("Import keys");
        panel.Children.Add(form);
        panel.Children.Add(controls.View);
        void Render()
        {
            var generate = Ui.Value<bool>(tool);
            Ui.Visible(import.View, !generate);
            Ui.Visible(generator, generate);
            SetActionLabel(controls, generate ? "Generate key pair" : "Import keys");
        }
        tool.SelectionChanged += (_, _) => Render();
        Render();

        controls.Run.Click += async (_, _) =>
        {
            var generate = Ui.Value<bool>(tool);
            var input = import.Snapshot();
            var identity = name.Text;
            var address = email.Text;
            var size = Ui.Value<int>(bits);
            var days = 0;
            if (generate)
            {
                try { days = Ui.Number(expiry, 0, 3650); }
                catch (ArgumentException ex) { SetStatus(controls, ex.Message, "Error"); return; }
            }
            var phrase = passphrase.Value.ToCharArray();
            passphrase.Set("");
            import.SetText("");
            section.IsEnabled = false;
            try
            {
                await Run(controls, form, cancellation =>
                {
                    if (generate)
                        return [OpenPgpService.Generate(identity, address, size, days, phrase, cancellation)];
                    LimitEditorInput(input.Text);
                    return input.Read(ByteFormat.Utf8, stream =>
                    {
                        if (stream.Length > 16L * EditorByteLimit)
                            throw new ArgumentException("OpenPGP key imports are limited to 16 MiB.");
                        return OpenPgpService.Import(stream);
                    });
                }, imported =>
                {
                    foreach (var key in imported)
                        AddKey(key);
                    list.SelectedItem = keyRing.First(key => key.Fingerprint == imported[^1].Fingerprint);
                    SetStatus(controls, generate ? "Key pair generated for this session." :
                        $"{imported.Count} key ring(s) imported.", "Output");
                });
            }
            finally
            {
                Array.Clear(phrase);
                section.IsEnabled = true;
            }
        };

        async Task Export(bool secret)
        {
            if (list.SelectedItem is not OpenPgpKey key)
            {
                SetStatus(controls, "Select a key to export.", "Error");
                return;
            }
            if (secret && (!key.HasPrivateKey || key.HasUnprotectedPrivateKey))
            {
                SetStatus(controls, "Private export requires a passphrase-protected private key.", "Error");
                return;
            }
            var filename = $"{key.KeyId}-{(secret ? "private" : "public")}.asc";
            if (SavePath(filename, title: secret ? "Export passphrase-protected private key" : "Export public key") is not { } destination)
                return;
            section.IsEnabled = false;
            try
            {
                await Run(controls, form, token =>
                {
                    SafeFiles.Write(destination.Path, destination.Overwrite, file => OpenPgpService.Export(key, file, secret), token);
                    return filename;
                }, saved => SetStatus(controls, $"Exported {saved}.", "Output"));
            }
            finally { section.IsEnabled = true; }
        }
        publicExport.Click += async (_, _) => await Export(false);
        privateExport.Click += async (_, _) => await Export(true);
        remove.Click += (_, _) =>
        {
            if (list.SelectedItem is OpenPgpKey key)
            {
                keyRing.Remove(key);
                SetStatus(controls, "Key removed from the session.", "Output");
            }
        };
    }

    private void AddKey(OpenPgpKey key)
    {
        for (var i = 0; i < keyRing.Count; i++)
        {
            var existing = keyRing[i];
            if (existing.Fingerprint != key.Fingerprint)
                continue;
            var merged = Org.BouncyCastle.Bcpg.OpenPgp.PgpPublicKeyRing.Join(existing.PublicRing, key.PublicRing);
            var secret = key.SecretRing ?? existing.SecretRing;
            if (secret is not null)
                secret = Org.BouncyCastle.Bcpg.OpenPgp.PgpSecretKeyRing.ReplacePublicKeys(secret, merged);
            keyRing[i] = new(merged, secret);
            return;
        }
        keyRing.Add(key);
    }

    private ListBox KeyList(string name, bool multi)
    {
        var list = new ListBox
        {
            ItemsSource = keyRing, Height = 92,
            SelectionMode = multi ? SelectionMode.Multiple : SelectionMode.Single
        };
        AutomationProperties.SetName(list, name);
        return list;
    }

    private static Grid KeyListFrame(ListBox list)
    {
        var frame = new Grid();
        var empty = Ui.Note("No keys in this session.", new Thickness(0));
        empty.HorizontalAlignment = HorizontalAlignment.Center;
        empty.VerticalAlignment = VerticalAlignment.Center;
        empty.IsHitTestVisible = false;
        var style = new Style(typeof(TextBlock), empty.Style);
        var hasItems = new DataTrigger { Binding = new Binding(nameof(ListBox.HasItems)) { Source = list }, Value = true };
        hasItems.Setters.Add(new Setter(VisibilityProperty, Visibility.Collapsed));
        style.Triggers.Add(hasItems);
        empty.Style = style;
        frame.Children.Add(list);
        frame.Children.Add(empty);
        return frame;
    }

    private static string DescribeKey(OpenPgpKey key)
    {
        var lines = new List<string>
        {
            $"Claimed ID   {key.Identity}",
            $"Fingerprint  {key.Fingerprint}",
            $"Key ID       {key.KeyId}",
            $"Expires      {(key.Expiry is { } date ? $"{date:yyyy-MM-dd} UTC" : "No expiry")}"
        };
        foreach (var subkey in key.PublicRing.GetPublicKeys().Where(item => !item.IsMasterKey))
        {
            var expiry = OpenPgpService.Expiry(subkey, key.Primary);
            lines.Add($"Subkey       {subkey.KeyId:X16} · {Convert.ToHexString(subkey.GetFingerprint())}" +
                $" · {(expiry is { } end ? $"{end:yyyy-MM-dd} UTC" : "No expiry")}");
        }
        return string.Join(Environment.NewLine, lines);
    }

    private void BuildPgpOperations(Panel panel, ComboBox section)
    {
        var form = new StackPanel();
        var action = Ui.Choice("OpenPGP operation", new[]
        {
            (PgpAction.Encrypt, "Encrypt for recipients"), (PgpAction.Decrypt, "Decrypt"),
            (PgpAction.Sign, "Sign as an attached message"), (PgpAction.DetachedSign, "Create a detached signature"),
            (PgpAction.Verify, "Verify an attached message"), (PgpAction.DetachedVerify, "Verify a detached signature")
        });
        form.Children.Add(Ui.Field("Operation", action));
        var input = Source("Message or file", streamFile: true, mono: true, height: 90);
        form.Children.Add(input.View);
        var signature = Source("Detached signature text or file", streamFile: true, mono: true, height: 70);
        form.Children.Add(signature.View);
        var keyLabel = Ui.Label("Recipient keys");
        var list = KeyList("OpenPGP recipient or signing keys", multi: true);
        var keyPanel = new StackPanel { Margin = new(0, 0, 0, 13) };
        keyPanel.Children.Add(keyLabel);
        keyPanel.Children.Add(KeyListFrame(list));
        form.Children.Add(keyPanel);
        var password = new Ui.PasswordEntry("Private key passphrase");
        var passField = Ui.Field("Private key passphrase", password.View);
        form.Children.Add(passField);
        var armored = Ui.Check("ASCII-armour file output", true);
        form.Children.Add(Ui.Toolbar(armored));
        var help = Ui.Note("");
        form.Children.Add(help);
        var controls = Actions("Encrypt");
        var result = Result("Output", "openpgp.txt", input, height: 115);
        panel.Children.Add(form);
        panel.Children.Add(controls.View);
        panel.Children.Add(result.View);

        void Render()
        {
            var kind = Ui.Value<PgpAction>(action);
            var signing = kind is PgpAction.Sign or PgpAction.DetachedSign;
            Ui.Visible(signature.View, kind == PgpAction.DetachedVerify);
            Ui.Visible(passField, signing || kind == PgpAction.Decrypt);
            Ui.Visible(keyPanel, signing || kind == PgpAction.Encrypt);
            Ui.Visible(armored, signing || kind == PgpAction.Encrypt);
            list.SelectionMode = signing ? SelectionMode.Single : SelectionMode.Multiple;
            keyLabel.Text = signing ? "Private signing key" : "Recipient keys";
            var label = kind switch
            {
                PgpAction.Encrypt => "Encrypt",
                PgpAction.Decrypt => "Decrypt",
                PgpAction.Sign or PgpAction.DetachedSign => "Sign",
                _ => "Verify"
            };
            SetActionLabel(controls, label);
            help.Text = kind switch
            {
                PgpAction.Encrypt => "Import or generate keys in Key management. Check each fingerprint independently. Click each recipient to toggle selection.",
                PgpAction.Decrypt => "Decryption checks message integrity. If present, embedded signatures require separate verification.",
                PgpAction.Verify => "Verifies attached OpenPGP messages. Signer details appear with the result.",
                PgpAction.DetachedVerify => "Use the original bytes and their detached signature. Import the signer’s public key first.",
                _ => "Select the private signing key and enter its passphrase."
            };
        }
        action.SelectionChanged += (_, _) => Render();
        Render();

        controls.Run.Click += async (_, _) =>
        {
            var kind = Ui.Value<PgpAction>(action);
            var source = input.Snapshot();
            var detached = signature.Snapshot();
            var selected = list.SelectedItems.Cast<OpenPgpKey>().ToArray();
            var all = keyRing.ToArray();
            var useArmor = source.Path is null || Ui.IsChecked(armored);
            Destination? destination = null;
            if (source.Path is not null && kind != PgpAction.DetachedVerify)
            {
                var name = Path.GetFileName(source.Path);
                var suffix = kind switch
                {
                    PgpAction.Decrypt => ".decrypted",
                    PgpAction.Verify => ".verified",
                    PgpAction.DetachedSign => useArmor ? ".asc" : ".sig",
                    _ => useArmor ? ".asc" : ".pgp"
                };
                destination = SavePath(name + suffix, source.Path);
                if (destination is null)
                    return;
            }
            var phrase = password.Value.ToCharArray();
            password.Set("");
            result.Text.Clear();
            section.IsEnabled = false;
            try
            {
                await Run(controls, form, token => RunPgpOperation(kind, source, detached, destination,
                    selected, all, phrase, useArmor, token), data =>
                {
                    result.Text.Text = data.Output;
                    SetStatus(controls, data.Status, data.Warning ? "Warning" : "Output");
                });
            }
            finally
            {
                Array.Clear(phrase);
                section.IsEnabled = true;
            }
        };
    }

    private sealed record PgpOutput(string Output, string Status, bool Warning = false);

    private static PgpOutput RunPgpOperation(PgpAction kind, InputData input, InputData signature, Destination? destination,
        OpenPgpKey[] selected, OpenPgpKey[] all, char[] phrase, bool armored, CancellationToken token)
    {
        LimitEditorInput(input.Text, kind is PgpAction.Decrypt or PgpAction.Verify ? LargeEditorLimit : EditorByteLimit);
        LimitEditorInput(signature.Text);
        return input.Read(ByteFormat.Utf8, stream =>
        {
            if (kind == PgpAction.DetachedVerify)
            {
                var detached = signature.Read(ByteFormat.Utf8, sig => OpenPgpService.VerifyDetached(stream, sig, all, token));
                return new PgpOutput(DescribeSignatures(detached), SignatureStatus(detached), detached.Any(item => item.Valid != true));
            }
            IReadOnlyList<SignatureResult>? signatures = null;
            var embedded = false;
            void Transform(Stream output)
            {
                switch (kind)
                {
                    case PgpAction.Encrypt:
                        OpenPgpService.Encrypt(stream, output, selected, armored, token);
                        break;
                    case PgpAction.Decrypt:
                        embedded = OpenPgpService.Decrypt(stream, output, all, phrase, token).HasEmbeddedSignature;
                        break;
                    case PgpAction.Sign or PgpAction.DetachedSign:
                        if (selected.Length != 1)
                            throw new ArgumentException("Select one private signing key.");
                        OpenPgpService.Sign(stream, output, selected[0], phrase, kind == PgpAction.DetachedSign, armored, token);
                        break;
                    case PgpAction.Verify:
                        signatures = OpenPgpService.VerifyAttached(stream, output, all, token);
                        if (destination is not null && signatures.Any(item => item.Valid != true))
                            throw new CryptographicException(SignatureStatus(signatures));
                        break;
                }
            }

            var text = "";
            if (destination is not null)
                SafeFiles.Write(destination.Path, destination.Overwrite, Transform, token);
            else
            {
                using var output = new EditorOutputStream();
                try
                {
                    Transform(output);
                    if (signatures is null || signatures.All(item => item.Valid == true))
                        text = ReadOutput(output, ByteFormat.Utf8);
                }
                finally { ByteText.Clear(output.GetBuffer()); }
            }
            if (signatures is not null)
            {
                var verification = DescribeSignatures(signatures);
                return new PgpOutput(text.Length != 0 ? $"{verification}{Environment.NewLine}{Environment.NewLine}{text}" : verification,
                    SignatureStatus(signatures), signatures.Any(item => item.Valid != true));
            }
            var status = destination is not null ? $"Saved {Path.GetFileName(destination.Path)}." : "OpenPGP operation complete.";
            if (embedded)
                status += " Embedded signatures were not verified.";
            return new PgpOutput(text, status, embedded);
        });
    }

    private static string SignatureStatus(IEnumerable<SignatureResult> signatures) => signatures.Any(item => item.Valid == false)
        ? "Signature verification failed." : signatures.Any(item => item.Valid is null)
            ? "Verification incomplete. Check the signing key and its binding." : "Signature matches the imported key. Check its fingerprint independently. Identity and current key status are unverified.";

    private static string DescribeSignatures(IEnumerable<SignatureResult> signatures) => string.Join(Environment.NewLine,
        signatures.Select(item => $"{(item.Valid == true ? "VALID" : item.Valid == false ? "INVALID" : "UNKNOWN OR UNSUITABLE KEY")} · " +
            $"{item.KeyId}{(item.Fingerprint is null ? "" : $" · {item.Fingerprint} · {item.Identity}")}"));

    private static void SetActionLabel(ActionRow controls, string title)
    {
        controls.Run.Content = Ui.ButtonContent(title, "play");
        AutomationProperties.SetName(controls.Run, title);
    }
}
