using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Forge.Files;

public record Change(string From,string To,long Size,DateTime Modified);

public sealed class RenamePlan
{
    public string Folder {get;}
    public Change[] Items {get;}
    RenamePlan(string folder,Change[] items){Folder=folder;Items=items;Validate();}

    public static RenamePlan Preview(string folder,string prefix)
    {
        if(prefix.Length is 0 or >48 || prefix.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || prefix.TrimStart()!=prefix)
            throw new UserError("Enter a valid prefix containing 1 to 48 characters.");
        FileJobs.RejectLinks(folder);
        var root=new DirectoryInfo(folder);
        var items=root.EnumerateFiles().Where(f=>(f.Attributes&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint))==0 &&
            !f.Name.StartsWith("Forge-rename-",StringComparison.OrdinalIgnoreCase)).Take(1001)
            .Select(f=>new Change(f.Name,prefix+f.Name,f.Length,f.LastWriteTimeUtc)).ToArray();
        return new(root.FullName,items);
    }

    public static RenamePlan Reverse(string record)
    {
        FileJobs.RejectLinks(record);
        var f=new FileInfo(record);
        if(f.Length>2097152 || !f.Name.StartsWith("Forge-rename-"))throw new FormatException();
        var doc=JsonSerializer.Deserialize<Change[]>(File.ReadAllBytes(f.FullName),new JsonSerializerOptions {
            AllowDuplicateProperties=false,UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
        })??throw new FormatException();
        if(doc.Any(c=>c==null))throw new FormatException();
        return new(f.DirectoryName!,doc.Select(c=>c with {From=c.To,To=c.From}).ToArray());
    }

    void Validate()
    {
        FileJobs.RejectLinks(Folder);
        if(Items.Length is 0 or >1000)throw new UserError("Choose a folder with 1–1,000 visible files.");
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var item in Items)
        {
            foreach(string name in new[]{item.From,item.To})
            {
                if(string.IsNullOrWhiteSpace(name)||name.Trim()!=name||name.EndsWith('.')||name.Length>240||
                   name.Any(c=>char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format)||
                   name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||!seen.Add(name))
                    throw new UserError("Invalid or conflicting names in this batch.");
            }
            if(!Path.GetExtension(item.From).Equals(Path.GetExtension(item.To),StringComparison.OrdinalIgnoreCase))
                throw new UserError("Changing file extensions is not supported.");
            var f=new FileInfo(Path.Combine(Folder,item.From));
            if(!f.Exists||f.Length!=item.Size||f.LastWriteTimeUtc!=item.Modified||
               (f.Attributes&(FileAttributes.System|FileAttributes.Hidden|FileAttributes.ReparsePoint))!=0||
               Path.Exists(Path.Combine(Folder,item.To)))throw new UserError("A source changed or a destination already exists. Nothing was renamed.");
        }
    }

    public string Apply(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Validate();
        var record=Path.Combine(Folder,$"Forge-rename-{Guid.NewGuid():N}.json");
        FileOutput.Publish(record,false,file=>JsonSerializer.Serialize(file,Items));
        var done=new Stack<Change>();
        try
        {
            foreach(var item in Items)
            {
                token.ThrowIfCancellationRequested();
                File.Move(Path.Combine(Folder,item.From),Path.Combine(Folder,item.To),false);
                done.Push(item);
            }
            return record;
        }
        catch
        {
            var failed=false;
            foreach(var item in done)
            {
                try {File.Move(Path.Combine(Folder,item.To),Path.Combine(Folder,item.From),false);}
                catch {failed=true;}
            }
            throw new UserError(failed?"Partial rollback. Inspect the Forge-rename record before continuing.":"Rename stopped. Previous names restored.");
        }
    }
}

internal sealed class RenameView:ScrollViewer,IWork
{
    CancellationTokenSource? pending;
    public bool CancelIfBusy(){pending?.Cancel();return pending!=null;}

    public RenameView()
    {
        var body=new StackPanel {Margin=new(24)};Content=body;
        var prefix=Ui.Text("Prefix");
        var preview=Ui.Text("Proposed changes",mono:true,height:300,output:true);
        var status=Ui.Note("Prefix visible files in one folder. Hidden files, system files, links and subfolders are excluded.");
        var folder=Ui.Button("Preview folder","file");var reverse=Ui.Button("Preview undo","swap");
        var apply=Ui.Button("Apply batch","play","PrimaryButton");
        var cancel=Ui.Button("Cancel","close");
        var buttons=Ui.Toolbar(folder,reverse,apply,cancel);
        body.Children.Add(Ui.Field("File name prefix",prefix));body.Children.Add(buttons);
        body.Children.Add(status);body.Children.Add(Ui.ResizableOutput(preview));
        RenamePlan? plan=null;
        apply.IsEnabled=cancel.IsEnabled=false;
        void Clear(){plan=null;preview.Clear();apply.IsEnabled=false;}
        prefix.TextChanged+=(_,_)=>Clear();
        async Task Run(Func<CancellationToken,string> action)
        {
            if(pending!=null)return;
            using var cts=new CancellationTokenSource();
            pending=cts;prefix.IsEnabled=folder.IsEnabled=reverse.IsEnabled=apply.IsEnabled=false;
            cancel.IsEnabled=true;status.Text="Checking files…";
            try {status.Text=await Task.Run(()=>action(cts.Token));}
            catch(UserError e){status.Text=e.Message;plan=null;}
            catch{status.Text="Cannot complete the operation. Check the folder, record and file permissions.";plan=null;}
            finally
            {
                pending=null;prefix.IsEnabled=folder.IsEnabled=reverse.IsEnabled=true;
                cancel.IsEnabled=false;apply.IsEnabled=plan!=null;
            }
        }
        async Task ShowPlan(Func<RenamePlan> create)
        {
            Clear();
            await Run(token=>{
                var current=create();token.ThrowIfCancellationRequested();plan=current;
                return $"{current.Items.Length} files in {current.Folder}. Check every change before applying.";
            });
            if(plan!=null)preview.Text=string.Join("\n",plan.Items.Select(c=>$"{c.From}  →  {c.To}"));
        }
        folder.Click+=async (_,_)=>{
            var dialog=new OpenFolderDialog { AddToRecent=false };
            var value=prefix.Text;
            if(dialog.ShowDialog(Window.GetWindow(this))==true)await ShowPlan(()=>RenamePlan.Preview(dialog.FolderName,value));
        };
        reverse.Click+=async (_,_)=>{
            var dialog=new OpenFileDialog { AddToRecent=false,Filter="Forge rename records|Forge-rename-*.json"};
            if(dialog.ShowDialog(Window.GetWindow(this))==true)await ShowPlan(()=>RenamePlan.Reverse(dialog.FileName));
        };
        cancel.Click+=(_,_)=>pending?.Cancel();
        apply.Click+=async (_,_)=>{
            if(plan is not {} current || MessageBox.Show(Window.GetWindow(this),
                $"Rename {current.Items.Length} files in {current.Folder} and save a JSON undo record with their names there?",
                "Confirm batch rename",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            plan=null;
            await Run(token=>"Renamed. Undo record saved to "+current.Apply(token));
        };
    }
}
