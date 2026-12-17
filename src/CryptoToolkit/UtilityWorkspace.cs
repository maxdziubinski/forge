using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using CryptoToolkit.Core;

namespace CryptoToolkit.Desktop;

public partial class CryptoView
{
    private enum Utility { Guid, RandomBytes, Xor, TextBytes, CompareFiles, HexViewer, DetectHash }

    private void BuildUtilities()
    {
        Heading("Utilities", "Generate identifiers and random bytes, inspect files and compare checksums.");
        var section = Ui.Choice("Utility", new[] { (Utility.Guid, "UUID / GUID generator"), (Utility.RandomBytes, "Secure random bytes"),
            (Utility.Xor, "XOR calculator"), (Utility.TextBytes, "Text-to-byte converter"), (Utility.CompareFiles, "File checksum comparison"),
            (Utility.HexViewer, "Hexadecimal viewer"), (Utility.DetectHash, "Likely hash format detection") });
        var panel = new StackPanel();
        Workspace.Children.Add(Ui.Field("Tool", section));
        Workspace.Children.Add(panel);
        void Render()
        {
            panel.Children.Clear();
            switch (Ui.Value<Utility>(section))
            {
                case Utility.Guid: BuildGuid(panel, section); break;
                case Utility.RandomBytes: BuildRandomBytes(panel, section); break;
                case Utility.Xor: BuildXor(panel, section); break;
                case Utility.TextBytes: BuildTextBytes(panel, section); break;
                case Utility.CompareFiles: BuildFileComparison(panel, section); break;
                case Utility.HexViewer: BuildHexViewer(panel, section); break;
                case Utility.DetectHash: BuildHashDetection(panel, section); break;
            }
        }
        section.SelectionChanged += (_, _) => Render();
        Render();
    }

    private void BuildGuid(Panel panel, ComboBox section)
    {
        var form = new StackPanel();
        var count = Ui.Text("Number of identifiers", "1");
        var format = Ui.Choice("GUID format", new[] { ("D", "Hyphenated (D)"), ("N", "Compact (N)"),
            ("B", "Braces (B)"), ("P", "Parentheses (P)") });
        var upper = Ui.Check("Uppercase");
        form.Children.Add(Ui.Columns([Ui.Field("Quantity", count), Ui.Field("Format", format)]));
        form.Children.Add(Ui.Toolbar(upper));
        form.Children.Add(Ui.Note("Generates random version 4 UUIDs."));
        AddUtility(panel, section, form, "Generate UUIDs", () =>
        {
            var length = Ui.Number(count, 1, 1_000);
            var representation = Ui.Value<string>(format);
            var uppercase = Ui.IsChecked(upper);
            return _ =>
            {
                var ids = Enumerable.Range(0, length).Select(_ => Guid.NewGuid().ToString(representation));
                var text = string.Join(Environment.NewLine, ids);
                return new(uppercase ? text.ToUpperInvariant() : text, $"Generated {length:N0} UUID(s).");
            };
        });
    }

    private void BuildRandomBytes(Panel panel, ComboBox section)
    {
        var form = new StackPanel();
        var count = Ui.Text("Byte count", "32");
        var format = Ui.Choice("Random byte output format", OutputFormats);
        form.Children.Add(Ui.Columns([Ui.Field("Byte count", count), Ui.Field("Output format", format)]));
        AddUtility(panel, section, form, "Generate bytes", () =>
        {
            var length = Ui.Number(count, 1, 65_536);
            var representation = Ui.Value<ByteFormat>(format);
            return _ =>
            {
                var data = RandomNumberGenerator.GetBytes(length);
                try { return new(ByteText.Format(data, representation), $"Generated {length:N0} random bytes."); }
                finally { ByteText.Clear(data); }
            };
        });
    }

    private void BuildXor(Panel panel, ComboBox section)
    {
        var form = new StackPanel();
        var first = Source("First input", streamFile: false, mono: true, height: 77);
        var second = Source("Second input", streamFile: false, mono: true, height: 77);
        var firstFormat = Ui.Choice("First input format", InputFormats);
        var secondFormat = Ui.Choice("Second input format", InputFormats);
        var outputFormat = Ui.Choice("XOR output format", OutputFormats);
        var repeat = Ui.Check("Repeat the second sequence");
        form.Children.Add(Ui.Columns([Ui.Field("First input format", firstFormat), Ui.Field("Second input format", secondFormat),
            Ui.Field("Output format", outputFormat)]));
        form.Children.Add(first.View);
        form.Children.Add(second.View);
        form.Children.Add(Ui.Toolbar(repeat));
        AddUtility(panel, section, form, "Calculate XOR", () =>
        {
            var a = first.Text.Text;
            var b = second.Text.Text;
            var aType = Ui.Value<ByteFormat>(firstFormat);
            var bType = Ui.Value<ByteFormat>(secondFormat);
            var format = Ui.Value<ByteFormat>(outputFormat);
            var repeating = Ui.IsChecked(repeat);
            return _ =>
            {
                LimitEditorInput(a);
                LimitEditorInput(b);
                byte[]? left = null, right = null, result = null;
                try
                {
                    left = ByteText.Parse(a, aType);
                    right = ByteText.Parse(b, bType);
                    result = UtilityService.Xor(left, right, repeating);
                    return new(ByteText.Format(result, format), $"{result.Length:N0} output bytes.");
                }
                finally { ByteText.Clear(left); ByteText.Clear(right); ByteText.Clear(result); }
            };
        });
    }

    private void BuildTextBytes(Panel panel, ComboBox section)
    {
        var form = new StackPanel();
        var input = Source("Text", streamFile: false);
        var format = Ui.Choice("Byte representation", new[] { (TextCodec.Hex, "Hexadecimal"), (TextCodec.Base64, "Base64"),
            (TextCodec.Binary, "Binary"), (TextCodec.Ascii, "ASCII bytes as hex") });
        form.Children.Add(Ui.Field("Representation", format));
        form.Children.Add(input.View);
        AddUtility(panel, section, form, "Convert to bytes", () =>
        {
            var text = input.Text.Text;
            var encoding = Ui.Value<TextCodec>(format);
            return _ =>
            {
                LimitEditorInput(text);
                var value = EncodingService.ConvertText(text, encoding, decode: false);
                LimitEditorOutput(value);
                return new(value, $"{ByteText.StrictUtf8.GetByteCount(text):N0} input bytes.");
            };
        });
    }

    private void BuildFileComparison(Panel panel, ComboBox section)
    {
        var form = new StackPanel();
        var first = FilePicker("First file");
        var second = FilePicker("Second file");
        var algorithm = Ui.Choice("Checksum algorithm", Hashes, 3);
        form.Children.Add(Ui.Field("Algorithm", algorithm));
        form.Children.Add(first.View);
        form.Children.Add(second.View);
        form.Children.Add(Ui.Note("MD5 and SHA-1 are legacy algorithms. CRC32 checks for accidental corruption."));
        AddUtility(panel, section, form, "Compare files", () =>
        {
            var a = first.Value() ?? throw new ArgumentException("Select the first file.");
            var b = second.Value() ?? throw new ArgumentException("Select the second file.");
            var kind = Ui.Value<HashKind>(algorithm);
            return token =>
            {
                using var left = SafeFiles.OpenRead(a);
                using var right = SafeFiles.OpenRead(b);
                var firstDigest = HashService.Compute(left, [kind], cancellation: token)[kind];
                var secondDigest = HashService.Compute(right, [kind], cancellation: token)[kind];
                var match = ByteText.Matches(firstDigest, secondDigest);
                return new($"{HashService.Label(kind)}{Environment.NewLine}First   {Convert.ToHexStringLower(firstDigest)}" +
                    $"{Environment.NewLine}Second  {Convert.ToHexStringLower(secondDigest)}",
                    match ? "The selected digests match." : "The selected digests differ.", !match);
            };
        });
    }

    private void BuildHexViewer(Panel panel, ComboBox section)
    {
        var form = new StackPanel();
        var input = Source("Input or file", streamFile: true, mono: true, height: 76);
        var format = Ui.Choice("Input format", InputFormats, 1);
        var offset = Ui.Text("Start offset", "0");
        var limit = Ui.Text("Bytes to display", "512");
        form.Children.Add(Ui.Columns([Ui.Field("Text input format", format), Ui.Field("Start offset (decimal)", offset),
            Ui.Field("Bytes to display", limit)]));
        form.Children.Add(input.View);
        form.Children.Add(Ui.Note("Open or drop a file to inspect a byte range without loading the entire file."));
        AddUtility(panel, section, form, "View bytes", () =>
        {
            var source = input.Snapshot();
            var type = Ui.Value<ByteFormat>(format);
            if (!long.TryParse(offset.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var start) || start < 0)
                throw new ArgumentException("Enter a non-negative decimal offset.");
            var count = Ui.Number(limit, 1, 16_384);
            return token =>
            {
                LimitEditorInput(source.Text);
                return source.Read(type, stream =>
                {
                    if (start > stream.Length)
                        throw new ArgumentException("The offset is beyond the end of the input.");
                    stream.Position = start;
                    var data = new byte[(int)Math.Min(stream.Length - start, count)];
                    try
                    {
                        token.ThrowIfCancellationRequested();
                        stream.ReadExactly(data);
                        return new UtilityOutput(UtilityService.HexView(data, start),
                            $"Showing {data.Length:N0} bytes at offset {start:N0} of {stream.Length:N0} bytes.");
                    }
                    finally { ByteText.Clear(data); }
                });
            };
        }, outputHeight: 238);
    }

    private void BuildHashDetection(Panel panel, ComboBox section)
    {
        var form = new StackPanel();
        var input = Source("Hash or password record", streamFile: false, mono: true, height: 78);
        form.Children.Add(input.View);
        form.Children.Add(Ui.Note("Detection is based on length and structure. Multiple algorithms can produce identical-looking values."));
        AddUtility(panel, section, form, "Detect likely formats", () =>
        {
            var value = input.Text.Text;
            return _ =>
            {
                LimitEditorInput(value);
                var matches = UtilityService.DetectHash(value);
                return new(string.Join(Environment.NewLine, matches), matches.Count == 0 ? "No likely format found." :
                    $"{matches.Count} plausible format(s). Detection is not definitive.", matches.Count == 0);
            };
        });
    }

    private sealed record UtilityOutput(string Text, string Status, bool Warning = false);

    private void AddUtility(Panel panel, ComboBox section, FrameworkElement form, string button,
        Func<Func<CancellationToken, UtilityOutput>> capture, double outputHeight = 115)
    {
        var actions = Actions(button);
        var output = Result("Output", "utility-output.txt", height: outputHeight);
        panel.Children.Add(form);
        panel.Children.Add(actions.View);
        panel.Children.Add(output.View);
        actions.Run.Click += async (_, _) =>
        {
            Func<CancellationToken, UtilityOutput> job;
            try { job = capture(); }
            catch (Exception ex) { SetStatus(actions, ErrorMessage(ex), "Error"); return; }
            output.Text.Clear();
            section.IsEnabled = false;
            try
            {
                await Run(actions, form, job, result =>
                {
                    output.Text.Text = result.Text;
                    SetStatus(actions, result.Status, result.Warning ? "Warning" : "Output");
                });
            }
            finally { section.IsEnabled = true; }
        };
    }

    private (FrameworkElement View, Func<string?> Value) FilePicker(string label)
    {
        string? path = null;
        var field = Ui.Text(label, "Drop a file or select Browse", output: true);
        var browse = Ui.Button("Browse", "file");
        var layout = Ui.Field(label, Ui.WithTrailing(field, browse));
        void Select(string selected)
        {
            path = selected;
            field.Text = selected;
        }
        browse.Click += (_, _) => Guard(() =>
        {
            if (OpenPath(label) is { } file)
                Select(file);
        });
        EnableDrop(layout, Select);
        return (layout, () => path);
    }
}
