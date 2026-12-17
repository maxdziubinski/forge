using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Forge;

public sealed class Workbench : ScrollViewer, IWork
{
    readonly StackPanel body = new() { Margin = new(28,20,28,24), MaxWidth = 1100 };
    readonly TextBox input = Ui.Text("Input", mono:true, height:155);
    readonly TextBox output = Ui.Text("Output", mono:true, height:245, output:true);
    readonly TextBlock status = Ui.Note("");
    readonly ComboBox operation;
    readonly Button start = Ui.Button("Run", "play", "PrimaryButton");
    readonly Button cancel = Ui.Button("Cancel","close");
    CancellationTokenSource? pending;

    public static void Copy(string value)
    {
        var data = new DataObject();
        data.SetText(value, TextDataFormat.UnicodeText);
        using var history = new MemoryStream(new byte[4]);
        using var cloud = new MemoryStream(new byte[4]);
        data.SetData("CanIncludeInClipboardHistory", history, false);
        data.SetData("CanUploadToCloudClipboard", cloud, false);
        Clipboard.SetDataObject(data, true);
    }

    public bool CancelIfBusy()
    {
        pending?.Cancel();
        return pending != null;
    }

    public Workbench(Tool tool, string[] commands, Func<string,string,CancellationToken,IProgress<string>,string> execute,
        string hint = "", string sample = "", bool paths = false, bool snapshot = false, Settings? settings = null)
    {
        Content = body;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        body.SetResourceReference(MarginProperty,"PageInset");
        var heading=new TextBlock { Text = tool.Name,FontWeight=FontWeights.SemiBold };
        heading.SetResourceReference(TextBlock.FontSizeProperty,"HeadingSize");
        body.Children.Add(heading);
        body.Children.Add(Ui.Note(tool.Description, new(0,6,0,20)));
        var pref = settings?.Load<Choice>(tool.Id);
        operation = Ui.Choice("Action",commands.Select(c=>(c,c)),Math.Max(0,Array.IndexOf(commands,pref?.Action)));
        operation.SelectionChanged += (_,_) => settings?.Save(tool.Id,new Choice {Action=Ui.Value<string>(operation)});
        body.Children.Add(Ui.Field("Action",operation));
        if (hint != "") body.Children.Add(Ui.Note(hint));
        Button Link(string title, string icon, Action action)
        {
            var b = Ui.Button(title,icon,"QuietButton");
            b.Click += (_,_) => { try { action(); } catch { status.Text="Unable to complete this action. Check permissions and input size."; } };
            return b;
        }
        void Read(string path)
        {
            if (paths) input.Text = path;
            else
            {
                using var file = File.OpenRead(path);
                if (file.Length > 1048576) throw new IOException();
                using var r = new StreamReader(file,new UTF8Encoding(false,true));
                input.Text = r.ReadToEnd();
            }
        }
        input.MaxLength = 1048576;
        input.Text = sample;
        if (!snapshot)
        {
            var actions = Ui.Toolbar(Link("Paste","paste",()=>input.Paste()), Link("Open file","file",()=>{
                var dialog = new OpenFileDialog { AddToRecent=false };
                if (dialog.ShowDialog(Window.GetWindow(this)) == true) Read(dialog.FileName);
            }), Link("Clear","close",()=>{input.Clear(); output.Clear(); status.Text="";}));
            if (paths) actions.Children.Insert(0,Link("Folder","file",()=>{
                var dialog = new OpenFolderDialog { AddToRecent=false };
                if (dialog.ShowDialog(Window.GetWindow(this)) == true) Read(dialog.FolderName);
            }));
            input.AllowDrop = true;
            input.PreviewDragOver += (_,e)=> { if(e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects=DragDropEffects.Copy; e.Handled=true; } };
            input.PreviewDrop += (_,e)=>{
                if(e.Data.GetData(DataFormats.FileDrop) is string[] { Length: >0 } files)
                {
                    e.Handled=true;
                    try { Read(files[0]); } catch { status.Text="Cannot read file. Text imports are limited to 1 MiB."; }
                }
            };
            start.IsEnabledChanged += (_,_) => actions.IsEnabled=start.IsEnabled;
            body.Children.Add(Ui.WithTrailing(Ui.Label("Input"),actions));
            body.Children.Add(input);
        }
        async Task Run()
        {
            if (pending != null) return;
            var command = Ui.Value<string>(operation);
            var text = input.Text;
            using var stop = new CancellationTokenSource();
            pending=stop;
            Ui.Visible(cancel,true);
            input.IsEnabled=operation.IsEnabled=start.IsEnabled=false;
            status.Text="Working…";
            output.Clear();
            var progress = new Progress<string>(s=>{if(pending==stop) status.Text=s;});
            try
            {
                var result = await Task.Run(()=>execute(command,text,stop.Token,progress),stop.Token);
                // A file operation may already have committed before a late Cancel click.
                if (!paths) stop.Token.ThrowIfCancellationRequested();
                if (result.Length>4194304) throw new UserError("Output exceeds 4 Mi characters. Try a smaller input.");
                output.Text=result;
                output.ScrollToHome();
                status.Text=snapshot?$"Snapshot taken at {DateTime.Now:T}   ·   Click Run to update.":"Complete";
            }
            catch(OperationCanceledException) { status.Text="Cancelled"; }
            catch(UserError e) { status.Text=e.Message; }
            catch(UnauthorizedAccessException) { status.Text="Access denied. Choose a readable location."; }
            catch(IOException) { status.Text="File operation failed. Check the path, available space and existing files."; }
            catch(Exception) { status.Text="Unable to process this input. Check the selected action and format."; }
            finally
            {
                pending=null;
                Ui.Visible(cancel,false);
                input.IsEnabled=operation.IsEnabled=start.IsEnabled=true;
            }
        }
        start.Click+=async (_,_)=>await Run();
        if(snapshot)
        {
            // The shell reattaches cached tabs. Only a new workspace takes an initial snapshot.
            async void FirstLoad(object sender,RoutedEventArgs e)
            {
                Loaded-=FirstLoad;
                operation.SelectionChanged+=async (_,_)=>await Run();
                await Run();
            }
            Loaded+=FirstLoad;
        }
        cancel.Click+=(_,_)=>CancelIfBusy();
        Ui.Visible(cancel,false);
        var run=Ui.Toolbar(start,cancel);
        run.Margin=new(0,14,0,5);
        body.Children.Add(run);
        body.Children.Add(status);
        body.Children.Add(Ui.WithTrailing(Ui.Label("Output"),Ui.Toolbar(Link("Copy","copy",()=>Copy(output.Text)), Link("Save as","download",()=>{
            var dialog=new SaveFileDialog { AddToRecent=false, FileName="result.txt", OverwritePrompt=true };
            if (dialog.ShowDialog(Window.GetWindow(this))!=true) return;
            FileOutput.Publish(dialog.FileName,File.Exists(dialog.FileName),f=>f.Write(Encoding.UTF8.GetBytes(output.Text)));
        }))));
        output.IsReadOnly=true;
        body.Children.Add(Ui.ResizableOutput(output,body));
    }

    public sealed class Choice { public string Action {get;set;} = ""; }
}

public sealed class UserError(string message) : Exception(message);
