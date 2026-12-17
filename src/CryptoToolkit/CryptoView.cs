using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Org.BouncyCastle.Bcpg.OpenPgp;

namespace CryptoToolkit.Desktop;

public sealed class Module : Forge.IModule
{
    public FrameworkElement Create(Forge.Tool tool, Forge.Settings settings) =>
        tool.Id == "inspect" ? Inspection.View(tool) : new CryptoView(tool.Id);
}

public partial class CryptoView : DockPanel, Forge.IWork
{
    private readonly StackPanel Workspace = new() { Margin = new(28,20,28,24), MaxWidth = 1100 };
    private readonly TextBlock FooterMessage = Ui.Note("", new Thickness(28,4,28,8));
    private CancellationTokenSource? operation;

    public bool CancelIfBusy()
    {
        operation?.Cancel();
        return operation != null;
    }

    public CryptoView(string id)
    {
        SetDock(FooterMessage, Dock.Bottom);
        Children.Add(FooterMessage);
        Children.Add(new ScrollViewer { Content = Workspace, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        switch (id)
        {
            case "hash-generator": BuildHashing(); break;
            case "encoding": BuildEncoding(); break;
            case "encryption": BuildEncryption(); break;
            case "pgp": BuildPgp(); break;
            case "passwords": BuildPasswords(); break;
            case "utilities": BuildUtilities(); break;
            default: throw new ArgumentException();
        }
    }

    private void Heading(string title, string description)
    {
        Workspace.SetResourceReference(MarginProperty,"PageInset");
        var heading = new TextBlock { Text = title, FontWeight = FontWeights.SemiBold };
        heading.SetResourceReference(TextBlock.FontSizeProperty,"HeadingSize");
        Workspace.Children.Add(heading);
        Workspace.Children.Add(Ui.Note(description, new Thickness(0, 6, 0, 21)));
    }

    private sealed record ActionRow(FrameworkElement View, Button Run, Button Cancel, TextBlock Status);

    private ActionRow Actions(string label)
    {
        var run = Ui.Button(label, "play", "PrimaryButton");
        var cancel = Ui.Button("Cancel", "close");
        cancel.Visibility = Visibility.Collapsed;
        cancel.Click += (_, _) =>
        {
            operation?.Cancel();
            cancel.IsEnabled = false;
        };
        var status = Ui.Note("", new Thickness(13, 0, 0, 0));
        status.Visibility = Visibility.Collapsed;
        status.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        var panel = new DockPanel { Margin = new(0, 4, 0, 14) };
        var buttons = Ui.Columns([run, cancel], expandLast: false);
        DockPanel.SetDock(buttons, Dock.Left);
        panel.Children.Add(buttons);
        panel.Children.Add(status);
        return new(panel, run, cancel, status);
    }

    private void SetStatus(ActionRow row, string message, string color)
    {
        row.Status.Text = message;
        row.Status.Visibility = Visibility.Visible;
        row.Status.Foreground = Ui.Brush(color);
    }

    private async Task Run<T>(ActionRow row, FrameworkElement form, Func<CancellationToken, T> job, Action<T> apply)
    {
        if (operation is not null)
            return;
        using var current = new CancellationTokenSource();
        operation = current;
        form.IsEnabled = false;
        row.Run.IsEnabled = false;
        row.Cancel.IsEnabled = true;
        row.Cancel.Visibility = Visibility.Visible;
        FooterMessage.Text = "";
        SetStatus(row, "Working…", "Accent");
        try
        {
            var result = await Task.Run(() => job(current.Token));
            apply(result);
        }
        catch (OperationCanceledException)
        {
            SetStatus(row, "Operation cancelled.", "Muted");
        }
        catch (Exception ex)
        {
            SetStatus(row, ErrorMessage(ex), "Error");
        }
        finally
        {
            operation = null;
            form.IsEnabled = true;
            row.Run.IsEnabled = true;
            row.Cancel.Visibility = Visibility.Collapsed;
        }
    }

    private void Guard(Action action)
    {
        try { action(); }
        catch (Exception ex) { FooterMessage.Text = ErrorMessage(ex); }
    }

    private static string ErrorMessage(Exception error) => error switch
    {
        AuthenticationTagMismatchException => "Authentication failed. The key or password is incorrect, or the encrypted data was changed.",
        EncoderFallbackException or DecoderFallbackException => "The data contains characters or bytes that are invalid in the selected encoding.",
        EndOfStreamException => "The input ended before all expected data could be read.",
        FormatException or ArgumentException or CryptographicException
            when error.TargetSite?.DeclaringType?.Assembly == typeof(Core.ByteText).Assembly ||
                 error.TargetSite?.DeclaringType?.Assembly == typeof(CryptoView).Assembly => error.Message,
        FormatException or ArgumentException or CryptographicException => "Check the input format, key and algorithm.",
        UnauthorizedAccessException => "Windows denied access to the selected file.",
        IOException => "The selected file could not be read or written. Check that it exists and is not open elsewhere.",
        PgpException => "OpenPGP could not process this data. Check the file, key type, and passphrase.",
        System.Runtime.InteropServices.COMException => "The clipboard is temporarily unavailable.",
        _ => "The operation could not be completed."
    };

    private string? OpenPath(string title = "Select an input file", string filter = "All files|*.*")
    {
        var dialog = new OpenFileDialog { AddToRecent=false, Title = title, Filter = filter, CheckFileExists = true };
        return dialog.ShowDialog(Window.GetWindow(this)) == true ? dialog.FileName : null;
    }

    private sealed record Destination(string Path, bool Overwrite);

    private Destination? SavePath(string proposed, string? source = null, string title = "Save output")
    {
        var dialog = new SaveFileDialog
        {
            Title = title,
            FileName = proposed,
            AddToRecent = false,
            OverwritePrompt = false,
            AddExtension = false,
            Filter = "All files|*.*"
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
            return null;
        if (source is not null && string.Equals(Path.GetFullPath(source), Path.GetFullPath(dialog.FileName), StringComparison.OrdinalIgnoreCase))
        {
            FooterMessage.Text = "Choose an output path different from the input file.";
            return null;
        }
        var existing = File.Exists(dialog.FileName);
        if (existing && !ConfirmReplacement(Path.GetFileName(dialog.FileName)))
            return null;
        return new(dialog.FileName, existing);
    }

    private bool ConfirmReplacement(string filename)
    {
        var panel = new StackPanel { Margin = new Thickness(21) };
        var label = Ui.Label("Replace the existing file?");
        label.FontSize = 19;
        panel.Children.Add(label);
        panel.Children.Add(Ui.Note(filename, new Thickness(0, 3, 0, 15)));
        var cancel = Ui.Button("Keep existing");
        cancel.IsDefault = true;
        cancel.IsCancel = true;
        var replace = Ui.Button("Replace", style: "PrimaryButton");
        replace.MinWidth = 100;
        replace.MinHeight = 34;
        panel.Children.Add(Ui.Toolbar(cancel, replace));
        var modal = new Window
        {
            Owner = Window.GetWindow(this), Title = "Confirm file replacement", FontFamily = Window.GetWindow(this).FontFamily, FontSize = 14,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, WindowStyle = WindowStyle.None,
            Width = 410, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false, Background = Ui.Brush("Canvas"), Foreground = Ui.Brush("Text"),
            Content = new Border { Child = panel, BorderBrush = Ui.Brush("Border"), BorderThickness = new Thickness(1) }
        };
        replace.Click += (_, _) => modal.DialogResult = true;
        modal.Loaded += (_, _) => cancel.Focus();
        return modal.ShowDialog() == true;
    }

    private void ExportText(string value, string filename = "output.txt", string? source = null)
    {
        if (SavePath(filename, source) is not { } destination)
            return;
        var bytes = Core.ByteText.StrictUtf8.GetBytes(value);
        try { Core.SafeFiles.Write(destination.Path, destination.Overwrite, file => file.Write(bytes)); }
        finally { Core.ByteText.Clear(bytes); }
        FooterMessage.Text = "Output saved.";
    }

    private void CopyText(string value)
    {
        Forge.Workbench.Copy(value);
        FooterMessage.Text = "Copied to the clipboard.";
    }
}
