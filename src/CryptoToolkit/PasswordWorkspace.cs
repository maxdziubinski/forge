using System.Windows;
using System.Windows.Controls;
using CryptoToolkit.Core;

namespace CryptoToolkit.Desktop;

public partial class CryptoView
{
    private enum PasswordTool { Generate, Passphrase, Hash }

    private void BuildPasswords()
    {
        Heading("Password tools", "Generate random secrets, derive password hashes and verify existing records.");
        var section = Ui.Choice("Password tool", new[]
        {
            (PasswordTool.Generate, "Random password"),
            (PasswordTool.Passphrase, "Random passphrase"),
            (PasswordTool.Hash, "Hash or verify a password")
        });
        var panel = new StackPanel();
        Workspace.Children.Add(Ui.Field("Tool", section));
        Workspace.Children.Add(panel);
        void Render()
        {
            panel.Children.Clear();
            if (Ui.Value<PasswordTool>(section) == PasswordTool.Hash)
                BuildPasswordHash(panel, section);
            else
                BuildPasswordGenerator(panel, Ui.Value<PasswordTool>(section) == PasswordTool.Passphrase, section);
        }
        section.SelectionChanged += (_, _) => Render();
        Render();
    }

    private void BuildPasswordGenerator(Panel panel, bool passphrase, ComboBox section)
    {
        var form = new StackPanel();
        var length = Ui.Text(passphrase ? "Word count" : "Password length", passphrase ? "6" : "24");
        var separator = Ui.Text("Word separator", "-");
        var upper = Ui.Check("Uppercase", true);
        var lower = Ui.Check("Lowercase", true);
        var numeric = Ui.Check("Numbers", true);
        var specials = Ui.Check("Special characters", true);
        var custom = Ui.Check("Use a custom character set");
        var alphabet = Ui.Text("Custom character set", mono: true);
        var types = Ui.Toolbar(upper, lower, numeric, specials);
        var customField = Ui.Field("Custom character set", alphabet);
        Ui.Visible(customField, false);
        custom.Checked += (_, _) => { Ui.Visible(customField, true); types.IsEnabled = false; };
        custom.Unchecked += (_, _) => { Ui.Visible(customField, false); types.IsEnabled = true; };
        if (passphrase)
        {
            form.Children.Add(Ui.Columns([Ui.Field("Word count", length), Ui.Field("Word separator", separator)]));
            form.Children.Add(Ui.Note("Words are drawn independently with replacement from the 7,776-word EFF list."));
        }
        else
        {
            form.Children.Add(Ui.Field("Length", length));
            form.Children.Add(Ui.Field("Allowed characters", types));
            form.Children.Add(custom);
            form.Children.Add(customField);
            form.Children.Add(Ui.Note("Each character is drawn independently and uniformly from the distinct allowed characters."));
        }

        var controls = Actions(passphrase ? "Generate passphrase" : "Generate password");
        var result = new Ui.PasswordEntry(passphrase ? "Generated passphrase" : "Generated password", mono:true);
        var copy = Ui.Button("Copy", "copy");
        var save = Ui.Button("Save plaintext", "download");
        var clear = Ui.Button("Clear", "close");
        copy.Click += (_, _) => Guard(() => { if (result.Value.Length > 0) CopyText(result.Value); });
        save.Click += (_, _) => Guard(() => { if (result.Value.Length > 0) ExportText(result.Value, "secret.txt"); });
        clear.Click += (_, _) => result.Set("");
        panel.Children.Add(form);
        panel.Children.Add(controls.View);
        panel.Children.Add(Ui.Field(passphrase ? "Generated passphrase" : "Generated password", result.View));
        panel.Children.Add(Ui.Toolbar(copy, save, clear));
        controls.Run.Click += async (_, _) =>
        {
            int count;
            try { count = Ui.Number(length, passphrase ? 2 : 1, passphrase ? 64 : 4096); }
            catch (ArgumentException ex) { SetStatus(controls, ex.Message, "Error"); return; }
            var delimiter = separator.Text;
            var pool = Ui.IsChecked(custom) ? alphabet.Text : string.Concat(
                Ui.IsChecked(upper) ? PasswordService.Uppercase : "", Ui.IsChecked(lower) ? PasswordService.Lowercase : "",
                Ui.IsChecked(numeric) ? PasswordService.Numbers : "", Ui.IsChecked(specials) ? PasswordService.Symbols : "");
            result.Set("");
            section.IsEnabled = false;
            try
            {
                await Run(controls, form, _ => passphrase ? PasswordService.GeneratePassphrase(count, delimiter) :
                    PasswordService.Generate(count, pool), generated =>
                {
                    result.Set(generated.Text);
                    SetStatus(controls, $"Estimated entropy: {generated.EntropyBits:F1} bits · {count} independent choices " +
                        $"from {generated.AlphabetSize:N0} {(passphrase ? "words" : "characters")}.", "Output");
                });
            }
            finally { section.IsEnabled = true; }
        };
    }

    private void BuildPasswordHash(Panel panel, ComboBox section)
    {
        var form = new StackPanel();
        var action = Ui.Choice("Password hashing operation", new[] { (false, "Hash password"), (true, "Verify existing record") });
        var algorithm = Ui.Choice("Password algorithm", new[] { (PasswordAlgorithm.Argon2id, "Argon2id"),
            (PasswordAlgorithm.Bcrypt, "bcrypt"), (PasswordAlgorithm.Pbkdf2, "PBKDF2-SHA256") });
        var algorithmField = Ui.Field("Algorithm", algorithm);
        form.Children.Add(Ui.Columns([Ui.Field("Operation", action), algorithmField]));
        var password = new Ui.PasswordEntry("Password");
        form.Children.Add(Ui.Field("Password", password.View));
        var record = Source("Encoded password record", streamFile: false, mono: true, height: 75);
        form.Children.Add(record.View);
        var memory = Ui.Text("Memory in KiB", "65536");
        var iterations = Ui.Text("Argon2id passes", "3");
        var lanes = Ui.Text("Parallel lanes", "1");
        var argon = Ui.Columns([Ui.Field("Memory (KiB)", memory), Ui.Field("Passes", iterations),
            Ui.Field("Parallel lanes", lanes)]);
        form.Children.Add(argon);
        var cost = Ui.Text("bcrypt cost", "12");
        var bcrypt = Ui.Field("bcrypt cost", cost);
        form.Children.Add(bcrypt);
        var rounds = Ui.Text("PBKDF2 iterations", "600000");
        var pbkdf = Ui.Field("PBKDF2 iterations", rounds);
        form.Children.Add(pbkdf);
        var bytes = Ui.Text("Output length in bytes", "32");
        var bytesField = Ui.Field("Output length (bytes)", bytes);
        form.Children.Add(bytesField);
        var note = Ui.Note("");
        form.Children.Add(note);
        var controls = Actions("Hash password");
        var output = Result("Password record", "password-hash.txt", useAsInput: value =>
        {
            record.SetText(value);
            action.SelectedIndex = 1;
        });
        panel.Children.Add(form);
        panel.Children.Add(controls.View);
        panel.Children.Add(output.View);
        void Render()
        {
            var verify = Ui.Value<bool>(action);
            var kind = Ui.Value<PasswordAlgorithm>(algorithm);
            Ui.Visible(algorithmField, !verify);
            Ui.Visible(argon, !verify && kind == PasswordAlgorithm.Argon2id);
            Ui.Visible(bcrypt, !verify && kind == PasswordAlgorithm.Bcrypt);
            Ui.Visible(pbkdf, !verify && kind == PasswordAlgorithm.Pbkdf2);
            Ui.Visible(bytesField, !verify && kind != PasswordAlgorithm.Bcrypt);
            Ui.Visible(record.View, verify);
            Ui.Visible(output.View, !verify);
            SetActionLabel(controls, verify ? "Verify password" : "Hash password");
            note.Text = verify ? "Algorithm and parameters are read from the encoded record." : kind == PasswordAlgorithm.Bcrypt ?
                "bcrypt is for compatibility. Use cost 10 or more and at most 72 UTF-8 bytes." :
                "Fresh salt per record. Use Argon2id with at least 19 MiB and 2 passes, or PBKDF2 with at least 600,000 rounds.";
        }
        action.SelectionChanged += (_, _) => Render();
        algorithm.SelectionChanged += (_, _) => Render();
        Render();
        controls.Run.Click += async (_, _) =>
        {
            var verify = Ui.Value<bool>(action);
            var kind = Ui.Value<PasswordAlgorithm>(algorithm);
            var options = new PasswordParameters();
            if (!verify)
            {
                try
                {
                    options = kind switch
                    {
                        PasswordAlgorithm.Argon2id => new(Ui.Number(iterations, 2, 12), Ui.Number(memory, 19_456, 262_144),
                            Ui.Number(lanes, 1, 16), Ui.Number(bytes, 16, 64)),
                        PasswordAlgorithm.Bcrypt => new(BcryptCost: Ui.Number(cost, 10, 16)),
                        _ => new(OutputBytes: Ui.Number(bytes, 16, 64), Pbkdf2Iterations: Ui.Number(rounds, 600_000, 5_000_000))
                    };
                }
                catch (ArgumentException ex) { SetStatus(controls, ex.Message, "Error"); return; }
            }
            var value = password.Value;
            password.Set("");
            var encoded = record.Text.Text.Trim();
            output.Text.Clear();
            section.IsEnabled = false;
            try
            {
                await Run(controls, form, token =>
                {
                    token.ThrowIfCancellationRequested();
                    var secret = ByteText.Parse(value, ByteFormat.Utf8);
                    try
                    {
                        var result = verify ? (Text: "", Match: PasswordService.Verify(secret, encoded)) :
                            (Text: PasswordService.Hash(secret, kind, options), Match: true);
                        token.ThrowIfCancellationRequested();
                        return result;
                    }
                    finally { ByteText.Clear(secret); }
                }, result =>
                {
                    output.Text.Text = result.Text;
                    SetStatus(controls, verify ? result.Match ? "Password matches." : "Password does not match." :
                        "Password record generated.", result.Match ? "Output" : "Warning");
                });
            }
            finally { section.IsEnabled = true; }
        };
    }
}
