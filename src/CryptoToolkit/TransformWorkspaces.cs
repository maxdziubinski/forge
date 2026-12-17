using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using CryptoToolkit.Core;

namespace CryptoToolkit.Desktop;

public partial class CryptoView
{
    private static readonly (HashKind, string)[] Hashes =
        Enum.GetValues<HashKind>().Select(kind => (kind, HashService.Label(kind))).ToArray();

    private void BuildHashing()
    {
        Heading("Hash generator", "Calculate and compare digests for text or files.");
        var form = new StackPanel();
        var algorithm = Ui.Choice("Algorithm", Hashes, 3);
        var inputFormat = Ui.Choice("Input format", InputFormats);
        var outputFormat = Ui.Choice("Output format", OutputFormats);
        form.Children.Add(Ui.Columns([Ui.Field("Algorithm", algorithm), Ui.Field("Input format", inputFormat),
            Ui.Field("Output format", outputFormat)]));

        var source = Source("Input", streamFile: true);
        form.Children.Add(source.View);

        var salt = Ui.Text("Salt", mono: true);
        var saltFormat = Ui.Choice("Salt format", InputFormats);
        var random = Ui.Button("Random salt", "dice");
        random.Click += (_, _) =>
        {
            salt.Text = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
            saltFormat.SelectedIndex = 1;
        };
        form.Children.Add(Ui.Field("Salt (optional, not for password storage)", Ui.WithTrailing(salt, random)));

        var options = Ui.Check("Show hashing options");
        form.Children.Add(Ui.Toolbar(options));
        var optionPanel = new StackPanel();
        Ui.Visible(optionPanel, false);
        options.Checked += (_, _) => Ui.Visible(optionPanel, true);
        options.Unchecked += (_, _) => Ui.Visible(optionPanel, false);
        form.Children.Add(optionPanel);

        var saltPosition = Ui.Choice("Salt placement", new[] { (true, "Prepend"), (false, "Append") });
        var comparison = Ui.Text("Expected digest", mono: true);
        optionPanel.Children.Add(Ui.Columns([Ui.Field("Salt format", saltFormat), Ui.Field("Salt placement", saltPosition)]));
        optionPanel.Children.Add(Ui.Field("Expected digest in output format (optional)", comparison));

        var multiple = Ui.Check("Calculate additional hashes");
        var selected = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        var additional = Hashes.ToDictionary(item => item.Item1, item => Ui.Check(item.Item2));
        foreach (var check in additional.Values)
        {
            check.Margin = new Thickness(0, 0, 14, 0);
            selected.Children.Add(check);
        }
        Ui.Visible(selected, false);
        multiple.Checked += (_, _) => Ui.Visible(selected, true);
        multiple.Unchecked += (_, _) => Ui.Visible(selected, false);
        optionPanel.Children.Add(multiple);
        optionPanel.Children.Add(selected);
        var hmac = Ui.Check("Calculate HMAC");
        var hmacKey = new Ui.PasswordEntry("HMAC secret key", mono: true);
        var keyFormat = Ui.Choice("HMAC key format", InputFormats);
        var keyFields = Ui.Columns([Ui.Field("HMAC secret key", hmacKey.View), Ui.Field("Key format", keyFormat)]);
        Ui.Visible(keyFields, false);
        hmac.Checked += (_, _) => Ui.Visible(keyFields, true);
        hmac.Unchecked += (_, _) => Ui.Visible(keyFields, false);
        optionPanel.Children.Add(hmac);
        optionPanel.Children.Add(keyFields);
        var caption = Ui.Note("", new Thickness(0, 3, 0, 5));
        caption.Foreground = Ui.Brush("Warning");
        void UpdateCaption()
        {
            var kind = Ui.Value<HashKind>(algorithm);
            caption.Text = kind switch
            {
                HashKind.Md5 or HashKind.Sha1 => "Legacy algorithm. Unsuitable for security-sensitive applications.",
                HashKind.Crc32 => "CRC32 is a checksum for detecting accidental corruption.",
                _ => ""
            };
            Ui.Visible(caption, caption.Text.Length != 0);
        }
        algorithm.SelectionChanged += (_, _) => UpdateCaption();
        optionPanel.Children.Add(Ui.Note("MD5 and SHA-1 are legacy algorithms unsuitable for security-sensitive use. CRC32 is a checksum."));
        form.Children.Add(caption);
        UpdateCaption();

        var controls = Actions("Generate hash");
        var result = Result("Digest", "hash.txt", source, height: 105);
        Workspace.Children.Add(form);
        Workspace.Children.Add(controls.View);
        Workspace.Children.Add(result.View);

        controls.Run.Click += async (_, _) =>
        {
            var input = source.Snapshot();
            var kind = Ui.Value<HashKind>(algorithm);
            var algorithmList = new List<HashKind> { kind };
            if (Ui.IsChecked(multiple))
                algorithmList.AddRange(additional.Where(pair => Ui.IsChecked(pair.Value)).Select(pair => pair.Key));
            var parse = Ui.Value<ByteFormat>(inputFormat);
            var format = Ui.Value<ByteFormat>(outputFormat);
            var saltText = salt.Text;
            var saltType = Ui.Value<ByteFormat>(saltFormat);
            var prepend = Ui.Value<bool>(saltPosition);
            var expected = comparison.Text;
            var useHmac = Ui.IsChecked(hmac);
            var credential = useHmac ? hmacKey.Value : "";
            var credentialType = Ui.Value<ByteFormat>(keyFormat);
            hmacKey.Set("");
            result.Text.Clear();
            await Run(controls, form, token =>
            {
                byte[]? saltBytes = null;
                byte[]? secret = null;
                try
                {
                    if (saltText.Length > 0)
                        saltBytes = ByteText.Parse(saltText, saltType);
                    if (useHmac)
                        secret = ByteText.Parse(credential, credentialType);
                    LimitEditorInput(input.Text);
                    var digests = input.Read(parse, stream => HashService.Compute(stream, algorithmList,
                        saltBytes, prepend, secret, token));
                    var lines = digests.Select(pair => digests.Count == 1 ? ByteText.Format(pair.Value, format)
                        : $"{HashService.Label(pair.Key),-18} {ByteText.Format(pair.Value, format)}");
                    var compare = !string.IsNullOrWhiteSpace(expected);
                    var matching = compare ? FindMatches(digests, expected, format) : [];
                    return (Text: string.Join(Environment.NewLine, lines), Compare: compare, Matches: matching);
                }
                finally
                {
                    ByteText.Clear(saltBytes);
                    ByteText.Clear(secret);
                }
            }, data =>
            {
                result.Text.Text = data.Text;
                if (!data.Compare)
                    SetStatus(controls, useHmac ? "HMAC calculated." : "Hash calculated.", "Output");
                else if (data.Matches.Length > 0)
                    SetStatus(controls, $"Match found · {string.Join(", ", data.Matches)}", "Output");
                else
                    SetStatus(controls, "The expected digest did not match.", "Warning");
            });
        };
    }

    private static string[] FindMatches(IReadOnlyDictionary<HashKind, byte[]> digests, string expected, ByteFormat format)
    {
        var bytes = ByteText.Parse(expected, format);
        return digests.Where(pair => ByteText.Matches(pair.Value, bytes)).Select(pair => HashService.Label(pair.Key)).ToArray();
    }

    private static readonly (TextCodec, string)[] Codecs =
    [
        (TextCodec.Base64, "Base64"), (TextCodec.Base64Url, "Base64URL"), (TextCodec.Base32, "Base32"), (TextCodec.Base58, "Base58"),
        (TextCodec.Hex, "Hexadecimal"), (TextCodec.Binary, "Binary"), (TextCodec.Url, "URL percent encoding"),
        (TextCodec.Html, "HTML entities"), (TextCodec.Unicode, "Unicode escapes"),
        (TextCodec.Ascii, "ASCII bytes as hex"), (TextCodec.Utf8, "UTF-8 bytes as hex"), (TextCodec.Rot13, "ROT13")
    ];

    private void BuildEncoding()
    {
        Heading("Encoding / decoding", "Convert text between representations and chain transformations.");
        var form = new StackPanel();
        var codec = Ui.Choice("Representation", Codecs);
        var direction = Ui.Choice("Direction", new[] { (false, "Encode"), (true, "Decode") });
        form.Children.Add(Ui.Columns([Ui.Field("Representation", codec), Ui.Field("Direction", direction)]));
        var source = Source("Input", streamFile: false, height: 125);
        form.Children.Add(source.View);
        var whitespace = Ui.Choice("Whitespace", new[] { (WhitespaceMode.Preserve, "Preserve"), (WhitespaceMode.Ignore, "Ignore all whitespace") });
        var invalid = Ui.Choice("Invalid text bytes", new[] { (InvalidInput.Reject, "Reject"), (InvalidInput.Replace, "Replace invalid text") });
        var padding = Ui.Check("Require / add padding", true);
        form.Children.Add(Ui.Columns([Ui.Field("Whitespace", whitespace), Ui.Field("Invalid text bytes", invalid)]));
        form.Children.Add(Ui.Toolbar(padding));
        var description = Ui.Note("", new Thickness(0, 0, 0, 5));
        form.Children.Add(description);
        void Describe()
        {
            var value = Ui.Value<TextCodec>(codec);
            Ui.Visible(padding, value is TextCodec.Base64 or TextCodec.Base64Url or TextCodec.Base32);
            description.Text = value switch
            {
                TextCodec.Url => "Uses percent encoding. A literal + stays + when decoding.",
                TextCodec.Html => "Recognized HTML entities are decoded. Other text is preserved.",
                TextCodec.Unicode => @"Supports \uXXXX and \UXXXXXXXX escapes.",
                _ => "Open or drop a UTF-8 text file to load it into the editor."
            };
        }
        codec.SelectionChanged += (_, _) => Describe();
        Describe();

        var controls = Actions("Convert");
        var result = Result("Output", "converted.txt", useAsInput: source.SetText, height: 120);
        var swap = Ui.Button("Swap input and output", "swap");
        swap.Click += (_, _) =>
        {
            var input = source.Text.Text;
            source.SetText(result.Text.Text);
            result.Text.Text = input;
            direction.SelectedIndex = 1 - direction.SelectedIndex;
        };
        form.Children.Add(Ui.Toolbar(swap));
        Workspace.Children.Add(form);
        Workspace.Children.Add(controls.View);
        Workspace.Children.Add(result.View);

        controls.Run.Click += async (_, _) =>
        {
            var input = source.Text.Text;
            var type = Ui.Value<TextCodec>(codec);
            var decode = Ui.Value<bool>(direction);
            var mode = Ui.Value<WhitespaceMode>(whitespace);
            var policy = Ui.Value<InvalidInput>(invalid);
            var padded = Ui.IsChecked(padding);
            result.Text.Clear();
            await Run(controls, form, token =>
            {
                LimitEditorInput(input, decode ? LargeEditorLimit : EditorByteLimit);
                token.ThrowIfCancellationRequested();
                var converted = EncodingService.ConvertText(input, type, decode, padded, mode, policy);
                LimitEditorOutput(converted);
                return converted;
            }, value =>
            {
                result.Text.Text = value;
                SetStatus(controls, decode ? "Text decoded." : "Text encoded.", "Output");
            });
        };
    }

    private void BuildEncryption()
    {
        Heading("Symmetric encryption", "Encrypt or decrypt text and files with authenticated encryption.");
        var form = new StackPanel();
        var direction = Ui.Choice("Operation", new[] { (false, "Encrypt"), (true, "Decrypt") });
        var algorithm = Ui.Choice("Algorithm", new[] { (CipherKind.Aes128Gcm, "AES-128-GCM"),
            (CipherKind.Aes256Gcm, "AES-256-GCM"), (CipherKind.ChaCha20Poly1305, "ChaCha20-Poly1305") }, 1);
        var algorithmField = Ui.Field("Algorithm", algorithm);
        form.Children.Add(Ui.Columns([Ui.Field("Operation", direction), algorithmField]));
        var source = Source("Text or file", streamFile: true, mono: true);
        form.Children.Add(source.View);
        var mode = Ui.Choice("Key source", new[] { (KeySource.Password, "Password"), (KeySource.RawKey, "Raw encryption key") });
        var outputFormat = Ui.Choice("Encrypted text format", new[] { (ByteFormat.Base64, "Base64"), (ByteFormat.Hex, "Hexadecimal") });
        form.Children.Add(Ui.Columns([Ui.Field("Key source", mode), Ui.Field("Encrypted text format", outputFormat)]));

        var password = new Ui.PasswordEntry("Password");
        var passwordField = Ui.Field("Password", password.View);
        var iterations = Ui.Text("PBKDF2 iterations", EncryptionService.DefaultIterations.ToString());
        var iterationField = Ui.Field("PBKDF2-SHA256 iterations", iterations);
        form.Children.Add(Ui.Columns([passwordField, iterationField]));
        var raw = new Ui.PasswordEntry("Raw encryption key", mono: true);
        var rawFormat = Ui.Choice("Raw key format", new[] { (ByteFormat.Hex, "Hexadecimal"), (ByteFormat.Base64, "Base64") });
        var generate = Ui.Button("Generate key", "dice");
        var copyKey = Ui.Button("Copy key", "copy");
        var clearKey = Ui.Button("Clear key", "close");
        clearKey.Click += (_, _) => raw.Set("");
        var rawButtons = Ui.Toolbar(generate, copyKey, clearKey);
        var rawFields = new StackPanel();
        rawFields.Children.Add(Ui.Columns([Ui.Field("Raw encryption key", raw.View), Ui.Field("Raw key format", rawFormat)]));
        rawFields.Children.Add(rawButtons);
        form.Children.Add(rawFields);
        generate.Click += (_, _) =>
        {
            var key = RandomNumberGenerator.GetBytes(EncryptionService.KeySize(Ui.Value<CipherKind>(algorithm)));
            try { raw.Set(ByteText.Format(key, Ui.Value<ByteFormat>(rawFormat)), reveal: false); }
            finally { ByteText.Clear(key); }
        };
        copyKey.Click += (_, _) => Guard(() => CopyText(raw.Value));
        var note = Ui.Note("", new Thickness(0, 3, 0, 8));
        form.Children.Add(note);

        var controls = Actions("Encrypt");
        var result = Result("Output", "encryption-output.txt", source, useAsInput: value =>
        {
            source.SetText(value);
            direction.SelectedIndex = 1 - direction.SelectedIndex;
        }, height: 105);
        var metadata = Result("Encryption metadata", "encryption-metadata.txt", source, height: 145);
        Ui.Visible(metadata.View, false);
        Workspace.Children.Add(form);
        Workspace.Children.Add(controls.View);
        Workspace.Children.Add(result.View);
        Workspace.Children.Add(metadata.View);

        void UpdateMode()
        {
            var decrypt = Ui.Value<bool>(direction);
            var passwordMode = Ui.Value<KeySource>(mode) == KeySource.Password;
            Ui.Visible(rawFields, !passwordMode);
            Ui.Visible(generate, !decrypt);
            Ui.Visible(passwordField, passwordMode);
            Ui.Visible(iterationField, passwordMode && !decrypt);
            algorithm.IsEnabled = !decrypt;
            Ui.Visible(algorithmField, !decrypt);
            controls.Run.Content = Ui.ButtonContent(decrypt ? "Decrypt" : "Encrypt", "play");
            System.Windows.Automation.AutomationProperties.SetName(controls.Run, decrypt ? "Decrypt" : "Encrypt");
            note.Text = decrypt
                ? "The encrypted payload provides the cipher, salt, nonce and iteration count. Text output must be UTF-8."
                : "Fresh salt and nonce per payload. Use at least 600,000 rounds with a password. Back up a raw key separately.";
        }
        direction.SelectionChanged += (_, _) => UpdateMode();
        mode.SelectionChanged += (_, _) => UpdateMode();
        UpdateMode();

        controls.Run.Click += async (_, _) =>
        {
            var decrypt = Ui.Value<bool>(direction);
            var cipher = Ui.Value<CipherKind>(algorithm);
            var input = source.Snapshot();
            var keySource = Ui.Value<KeySource>(mode);
            var keyFormat = Ui.Value<ByteFormat>(rawFormat);
            var representation = Ui.Value<ByteFormat>(outputFormat);
            var credential = keySource == KeySource.Password ? password.Value : raw.Value;
            var rounds = EncryptionService.DefaultIterations;
            if (!decrypt && keySource == KeySource.Password)
            {
                try { rounds = Ui.Number(iterations, EncryptionService.DefaultIterations, 5_000_000); }
                catch (ArgumentException ex) { SetStatus(controls, ex.Message, "Error"); return; }
            }
            Destination? destination = null;
            if (input.Path is not null)
            {
                var fileName = Path.GetFileName(input.Path);
                var filename = decrypt ? (fileName.EndsWith(".ctk", StringComparison.OrdinalIgnoreCase) ? fileName[..^4] :
                    fileName + ".decrypted") : fileName + ".ctk";
                destination = SavePath(filename, input.Path);
                if (destination is null)
                    return;
            }
            result.Text.Clear();
            password.Set("");
            metadata.Text.Clear();
            Ui.Visible(metadata.View, false);
            Ui.Visible(result.View, destination is null);
            await Run(controls, form, token =>
            {
                LimitEditorInput(input.Text, decrypt ? LargeEditorLimit : EditorByteLimit);
                var secret = ByteText.Parse(credential, keySource == KeySource.Password ? ByteFormat.Utf8 : keyFormat);
                try
                {
                    return input.Read(decrypt ? representation : ByteFormat.Utf8, stream =>
                    {
                        EncryptionMetadata Process(Stream output) => decrypt
                            ? EncryptionService.Decrypt(stream, output, keySource, secret, token)
                            : EncryptionService.Encrypt(stream, output, cipher, keySource, secret, rounds, token);
                        if (destination is not null)
                        {
                            EncryptionMetadata? details = null;
                            SafeFiles.Write(destination.Path, destination.Overwrite, file => details = Process(file), token);
                            return (Text: "", Metadata: details!);
                        }
                        using var output = new EditorOutputStream();
                        try
                        {
                            var details = Process(output);
                            token.ThrowIfCancellationRequested();
                            return (Text: ReadOutput(output, decrypt ? ByteFormat.Utf8 : representation), Metadata: details);
                        }
                        finally { ByteText.Clear(output.GetBuffer()); }
                    });
                }
                finally { ByteText.Clear(secret); }
            }, data =>
            {
                result.Text.Text = data.Text;
                var details = data.Metadata;
                metadata.Text.Text = string.Join(Environment.NewLine,
                    $"Algorithm   {CipherLabel(details.Algorithm)}",
                    $"Derivation  {(details.KeySource == KeySource.Password ? $"PBKDF2-SHA256 ({details.Iterations:N0} iterations)" : "HKDF-SHA256")}",
                    $"Salt        {ByteText.Format(details.Salt, representation)}",
                    $"Base nonce  {ByteText.Format(details.Nonce, representation)}",
                    $"Final tag   {ByteText.Format(details.LastTag, representation)}",
                    $"Plaintext   {details.PlaintextLength:N0} bytes");
                Ui.Visible(metadata.View, true);
                SetStatus(controls, destination is null ? decrypt ? "Text decrypted." : "Text encrypted." :
                    $"Saved {Path.GetFileName(destination.Path)}.", "Output");
            });
        };
    }

    private static string CipherLabel(CipherKind cipher) => cipher switch
    {
        CipherKind.Aes128Gcm => "AES-128-GCM",
        CipherKind.Aes256Gcm => "AES-256-GCM",
        _ => "ChaCha20-Poly1305"
    };
}
