using System.IO;
using System.Windows;
using System.Windows.Controls;
using CryptoToolkit.Core;

namespace CryptoToolkit.Desktop;

public partial class CryptoView
{
    private const int EditorByteLimit = 1024 * 1024;
    private const int LargeEditorLimit = 8 * EditorByteLimit;

    private sealed record InputData(string? Path, string Text)
    {
        public T Read<T>(ByteFormat format, Func<Stream, T> consume)
        {
            if (Path is not null)
            {
                using var input = SafeFiles.OpenRead(Path);
                return consume(input);
            }
            var bytes = ByteText.Parse(Text, format);
            try
            {
                using var input = new MemoryStream(bytes, writable: false);
                return consume(input);
            }
            finally { ByteText.Clear(bytes); }
        }
    }

    private sealed class SourceEditor
    {
        public required FrameworkElement View { get; init; }
        public required TextBox Text { get; init; }
        public required Action<string?> SelectFile { get; init; }
        public string? FilePath { get; set; }
        public InputData Snapshot() => new(FilePath, Text.Text);

        public void SetText(string value)
        {
            SelectFile(null);
            Text.Text = value;
        }
    }

    private SourceEditor Source(string label, bool streamFile, bool mono = false, int height = 100)
    {
        var text = Ui.Text(label, mono: mono, height: height);
        var fileLabel = Ui.Note("", new Thickness(10, 8, 10, 8));
        fileLabel.TextWrapping = TextWrapping.NoWrap;
        fileLabel.TextTrimming = TextTrimming.CharacterEllipsis;
        var fileChip = new Border
        {
            Background = Ui.Brush("Selected"), CornerRadius = new CornerRadius(7),
            Margin = new Thickness(0, 5, 0, 0), Child = fileLabel, Visibility = Visibility.Collapsed
        };
        var paste = Ui.Button("Paste", "paste", "QuietButton");
        var import = Ui.Button("Open file", "file", "QuietButton");
        import.ToolTip = "Open a file or drop it in this input area";
        var clear = Ui.Button("Clear", "close", "QuietButton");
        var heading = Ui.Label(label);
        heading.VerticalAlignment = VerticalAlignment.Center;
        var toolbar = Ui.Toolbar(paste, import, clear);
        var stack = new StackPanel { Margin = new Thickness(0, 0, 0, 13), AllowDrop = true };
        stack.Children.Add(Ui.WithTrailing(heading, toolbar));
        stack.Children.Add(text);
        stack.Children.Add(fileChip);
        SourceEditor? editor = null;
        editor = new SourceEditor
        {
            Text = text, View = stack,
            SelectFile = path =>
            {
                editor!.FilePath = path;
                Ui.Visible(text, path is null);
                fileLabel.Text = path is null ? "" : $"File   {System.IO.Path.GetFileName(path)}";
                fileLabel.ToolTip = path;
                Ui.Visible(fileChip, path is not null);
                if (path is not null)
                    text.Clear();
            }
        };
        void Load(string path)
        {
            if (streamFile)
                editor.SelectFile(path);
            else
                editor.SetText(ReadSmallText(path));
        }
        paste.Click += (_, _) => Guard(() =>
        {
            if (Clipboard.ContainsText())
                editor.SetText(Clipboard.GetText());
        });
        import.Click += (_, _) => Guard(() =>
        {
            if (OpenPath() is { } path)
                Load(path);
        });
        clear.Click += (_, _) => editor.SetText("");
        EnableDrop(stack, Load);
        return editor;
    }

    private void EnableDrop(UIElement element, Action<string> load)
    {
        element.AllowDrop = true;
        element.PreviewDragOver += (_, args) =>
        {
            args.Effects = args.Data.GetData(DataFormats.FileDrop) is string[] { Length: 1 }
                ? DragDropEffects.Copy : DragDropEffects.None;
            args.Handled = true;
        };
        element.PreviewDrop += (_, args) =>
        {
            if (args.Data.GetData(DataFormats.FileDrop) is string[] { Length: 1 } paths)
                Guard(() => load(paths[0]));
            args.Handled = true;
        };
    }

    private static string ReadSmallText(string path)
    {
        using var input = SafeFiles.OpenRead(path);
        if (input.Length > EditorByteLimit)
            throw new ArgumentException("The text editor accepts UTF-8 files up to 1 MiB.");
        var bytes = new byte[(int)input.Length];
        try
        {
            input.ReadExactly(bytes);
            var span = bytes.AsSpan();
            return ByteText.StrictUtf8.GetString(span.StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }) ? span[3..] : span);
        }
        finally { ByteText.Clear(bytes); }
    }

    private sealed record ResultEditor(FrameworkElement View, TextBox Text);

    private ResultEditor Result(string label = "Output", string filename = "output.txt", SourceEditor? source = null,
        Action<string>? useAsInput = null, double height = 97)
    {
        var output = Ui.Text(label, mono: true, height: height, output: true);
        var copy = Ui.Button("Copy", "copy", "QuietButton");
        var export = Ui.Button("Save", "download", "QuietButton");
        copy.Click += (_, _) => Guard(() => CopyText(output.Text));
        export.Click += (_, _) => Guard(() => ExportText(output.Text, filename, source?.FilePath));
        var toolbar = Ui.Toolbar(copy, export);
        if (useAsInput is not null)
        {
            var transfer = Ui.Button("Use as input", "arrow", "QuietButton");
            transfer.Click += (_, _) => useAsInput(output.Text);
            toolbar.Children.Insert(0, transfer);
        }
        var heading = Ui.Label(label);
        heading.VerticalAlignment = VerticalAlignment.Center;
        var stack = new StackPanel { Margin = new(0, 0, 0, 13) };
        stack.Children.Add(Ui.WithTrailing(heading, toolbar));
        stack.Children.Add(Ui.ResizableOutput(output,Workspace));
        return new(stack, output);
    }

    private static readonly (ByteFormat, string)[] InputFormats =
        [(ByteFormat.Utf8, "UTF-8"), (ByteFormat.Hex, "Hexadecimal"), (ByteFormat.Base64, "Base64")];

    private static readonly (ByteFormat, string)[] OutputFormats =
        [(ByteFormat.Hex, "Lowercase hex"), (ByteFormat.UpperHex, "Uppercase hex"), (ByteFormat.Base64, "Base64")];

    private static void LimitEditorInput(string value, int limit = EditorByteLimit)
    {
        if (value.Length > limit)
            throw new ArgumentException($"Input exceeds the {limit / EditorByteLimit} Mi-character limit for this operation.");
    }

    private static string ReadOutput(MemoryStream stream, ByteFormat format)
    {
        var value = ByteText.Format(stream.GetBuffer().AsSpan(0, (int)stream.Length), format);
        LimitEditorOutput(value);
        return value;
    }

    private static void LimitEditorOutput(string value)
    {
        if (value.Length > LargeEditorLimit)
            throw new ArgumentException("Output exceeds the 8 Mi-character editor limit.");
    }

    private sealed class EditorOutputStream : MemoryStream
    {
        public override void Write(byte[] buffer, int offset, int count)
        {
            CheckSize(count);
            base.Write(buffer, offset, count);
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            CheckSize(buffer.Length);
            base.Write(buffer);
        }

        public override void WriteByte(byte value)
        {
            CheckSize(1);
            base.WriteByte(value);
        }

        private void CheckSize(int count)
        {
            if (Position + count > LargeEditorLimit)
                throw new ArgumentException("Decrypted or converted data exceeds the editor limit. Select a file for larger payloads.");
        }
    }
}
