using Forge.Hardware;
using Forge.Look;
using System.Diagnostics;
using System.Security.Principal;

namespace Forge.Monitor;

public static class Entry
{
    public static int Run(Launch launch)
    {
        var settings=Settings.For(launch.Portable);
        var options=settings.Load<Options>("monitor");
        options.Validate();
        var mode=Enum.TryParse<Mode>(launch.Mode,true,out var parsed)?parsed:options.Startup;
        var id=@"Local\Forge.Monitor.1."+WindowsIdentity.GetCurrent().User!.Value;
        using var mutex=new Mutex(true,id,out var first);
        if(!first)
        {
            for(int i=0;i<40;i++)
            {
                if(EventWaitHandle.TryOpenExisting(id+"."+mode,out var signal))
                {
                    using(signal)signal.Set();
                    return 0;
                }
                Thread.Sleep(50);
            }
            MessageBox.Show("The running monitor did not respond.","Forge Monitor");return 3;
        }
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        using var context=new Session(settings,options,id);
        context.Open(mode);
        Application.Run(context);
        return 0;
    }
}

internal sealed class Session : ApplicationContext
{
    readonly Settings store;
    Theme theme;
    void Appearance()
    {
        var owner=windows.LastOrDefault()?.Handle??0;
        Editor.Show(owner,store,"Monitor",t=>{
            theme=t;
            foreach(var f in windows)f.Apply(t);
            overlay?.Configure(t,Visuals,last);
        });
    }
    readonly Control dispatch=new();
    readonly NotifyIcon tray=new();
    readonly ContextMenuStrip menu=new();
    readonly Icon icon=Icon.ExtractAssociatedIcon(Environment.ProcessPath!)!;
    readonly List<Display> windows=[];
    Overlay? overlay;
    readonly ToolStripMenuItem overlayItem=new("Show overlay");
    readonly List<(RegisteredWaitHandle Callback,EventWaitHandle Signal)> requests=[];
    readonly Dictionary<string,Threshold> limits=[];
    readonly Engine engine;
    readonly History history=new();
    Options prefs;
    Options? preview;
    Options Visuals=>preview??prefs;
    bool keepTray,exiting,cleaned;
    Sample last=new(DateTime.UtcNow,[],"Waiting for Windows counters…");
    int queued;

    public Session(Settings settings,Options options,string id)
    {
        store=settings;prefs=options;theme=Library.Read(store).For("Monitor");
        _=dispatch.Handle;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged+=SystemChanged;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplaysChanged;
        foreach(var mode in Enum.GetValues<Mode>())
        {
            var signal=new EventWaitHandle(false,EventResetMode.AutoReset,id+"."+mode);
            requests.Add((ThreadPool.RegisterWaitForSingleObject(signal,(_,_)=>Post(()=>Open(mode)),null,-1,false),signal));
            if(mode is not (Mode.Tray or Mode.Overlay))menu.Items.Add("Open "+mode,null,(_,_)=>Open(mode));
        }
        overlayItem.Click+=(_,_)=>ToggleOverlay();
        menu.Items.Add(overlayItem);
        menu.Items.Add("Appearance…",null,(_,_)=>Appearance());
        menu.Items.Add("Preferences…",null,(_,_)=>Configure());
        menu.Items.Add("Exit monitor",null,(_,_)=>ExitThread());
        tray.Icon=icon;tray.Text="Forge Monitor";tray.ContextMenuStrip=menu;
        tray.DoubleClick+=(_,_)=>Open(Mode.Dashboard);
        engine=new Engine(prefs,store.Root,s=>{
            if(Interlocked.Exchange(ref queued,1)==0)Post(()=>{Interlocked.Exchange(ref queued,0);Update(s);});
        });
    }

    void SystemChanged(object sender,Microsoft.Win32.UserPreferenceChangedEventArgs args)=>Post(()=>{
        if(exiting)return;
        foreach(var form in windows)form.Apply(theme);
        overlay?.Configure(theme,Visuals,last);
    });
    void DisplaysChanged(object? sender,EventArgs args)=>Post(()=>{if(!exiting)overlay?.Arrange();});

    void Post(Action action)
    {
        try {dispatch.BeginInvoke(action);}
        catch(InvalidOperationException) {}
    }

    void ToggleOverlay()
    {
        if(overlay==null)Open(Mode.Overlay);
        else overlay.Close();
    }

    void UpdateOverlayControls()
    {
        overlayItem.Text=overlay==null?"Show overlay":"Hide overlay";
        foreach(var window in windows)window.IndicateOverlay(overlay!=null);
        tray.Visible=keepTray||overlay!=null;
    }

    void ExitIfEmpty()
    {
        if(windows.Count==0 && overlay==null && !keepTray && !exiting)ExitThread();
    }

    public void Open(Mode mode)
    {
        if(mode==Mode.Tray){keepTray=tray.Visible=true;return;}
        if(mode==Mode.Overlay)
        {
            if(overlay!=null)return;
            overlay=new Overlay(theme,Visuals,last){Icon=icon};
            overlay.FormClosed+=(_,_)=>{
                overlay=null;
                UpdateOverlayControls();
                ExitIfEmpty();
            };
            overlay.Show();
            UpdateOverlayControls();
            return;
        }
        void Command(Mode target){if(target==Mode.Overlay)ToggleOverlay();else Open(target);}
        var form=new Display(mode,store,history,Command,Configure,Appearance){Icon=icon};
        form.IndicateOverlay(overlay!=null);
        windows.Add(form);
        form.FormClosed+=(_,_)=>{
            windows.Remove(form);
            ExitIfEmpty();
        };
        form.Apply(theme);
        form.RefreshSample(last,Visuals);
        form.Show();
    }

    void RefreshViews()
    {
        foreach(var window in windows)window.RefreshSample(last,Visuals);
        if(!tray.Visible)return;
        var lines=Display.Selected(last.Rows,Visuals).Take(Visuals.TooltipReadings)
            .Select(r=>Display.LabelFor(r,Visuals).Split(" / ").Last()+"  "+r.Format(Visuals.Fahrenheit));
        var text=string.Join("\n",lines);
        tray.Text=text.Length>0?text[..Math.Min(text.Length,127)]:"Forge Monitor · readings unavailable";
    }

    void Update(Sample sample)
    {
        last=sample;
        history.Add(last.Time,last.Rows,prefs.HistoryMinutes);
        RefreshViews();
        overlay?.RefreshSample(sample);
        foreach(var row in last.Rows)
        {
            var limit=row.Unit=="°C"?prefs.TemperatureC:
                row.Name is "CPU utilisation" or "RAM utilisation" || row.Name.EndsWith("Busiest engine")?prefs.UtilisationPercent:0;
            if(limit==0)continue;
            if(!limits.TryGetValue(row.Name,out var state))limits.Add(row.Name,state=new());
            if(state.Trigger(row.Value,limit,last.Time,prefs))
            {
                tray.Visible=true;
                tray.ShowBalloonTip(5000,"Forge Monitor",row.Name+"  "+row.Format(prefs.Fahrenheit),ToolTipIcon.Warning);
            }
        }
    }

    void Configure()
    {
        if(preview!=null)return;
        var edit=prefs.Copy();
        using var dialog=new Form {Text="Monitor preferences",Size=new(840,690),MinimumSize=new(735,480),StartPosition=FormStartPosition.CenterScreen,Icon=icon};
        var palette=new Palette(theme);
        var grid=new MonitorPreferences(edit,palette);
        var list=new CheckedListBox {Dock=DockStyle.Fill,CheckOnClick=true,HorizontalScrollbar=true};
        var selected=SelectedNames();
        string[] SelectedNames()=>prefs.Selected.Length>0?prefs.Selected:Display.Selected(last.Rows,prefs).Select(r=>r.Name).ToArray();
        foreach(var name in selected.Concat(last.Rows.Select(r=>r.Name)).Distinct())list.Items.Add(name,selected.Contains(name));
        Overlay? temporary=null;
        void Preview(string category)
        {
            if(exiting || preview==null)return;
            // Displays cache their options by reference. Give each edit a fresh view
            // while the sampler, recorder and alert engine keep the saved settings.
            preview=edit.Copy();
            preview.ClickThrough=prefs.ClickThrough;
            preview.IntervalMs=prefs.IntervalMs;
            preview.Selected=list.CheckedItems.Cast<string>().ToArray();
            if(category=="Overlay" && overlay==null)
            {
                Open(Mode.Overlay);
                temporary=overlay;
            }
            else overlay?.Configure(theme,preview,last);
            if(category!="Overlay")RefreshViews();
        }
        grid.Preview+=Preview;
        // ItemCheck fires before CheckedItems reflects the user's click.
        list.ItemCheck+=(_,_)=>dialog.BeginInvoke(()=>{if(!dialog.IsDisposed)Preview("Sensors");});
        var buttons=new FlowLayoutPanel {Dock=DockStyle.Bottom,Height=44};
        foreach(var direction in new[]{-1,1})
        {
            var b=new Button {Text=direction<0?"Move up":"Move down",AutoSize=true};
            b.Click+=(_,_)=>{
                int i=list.SelectedIndex,j=i+direction;
                if(i<0||j<0||j>=list.Items.Count)return;
                var item=list.Items[i];var check=list.GetItemChecked(i);
                list.Items.RemoveAt(i);list.Items.Insert(j,item);list.SetItemChecked(j,check);list.SelectedIndex=j;
                Preview("Sensors");
            };
            buttons.Controls.Add(b);
        }
        var cancel=new Button {Text="Cancel",DialogResult=DialogResult.Cancel};
        dialog.CancelButton=cancel;
        buttons.Controls.AddRange([new Button {Text="Save",DialogResult=DialogResult.OK},cancel]);
        var edits=new FlowLayoutPanel {Dock=DockStyle.Bottom,Height=70};
        var alias=new TextBox {PlaceholderText="Display label",MaxLength=64,Width=190};
        var colour=new TextBox {PlaceholderText="Hex colour",MaxLength=6,Width=90};
        var set=new Button {Text="Reset label and colour",AutoSize=true};
        edits.Controls.AddRange([alias,colour,MonitorPreferences.ColourButton(colour,"sensor colour",palette),set]);
        bool loading=false;
        list.SelectedIndexChanged+=(_,_)=>{
            loading=true;
            var sensor=list.SelectedItem as string;
            alias.Enabled=colour.Enabled=set.Enabled=sensor!=null;
            alias.Text=sensor==null?"":edit.Labels.GetValueOrDefault(sensor);
            colour.Text=sensor==null?"":edit.Colours.GetValueOrDefault(sensor);
            loading=false;
        };
        alias.TextChanged+=(_,_)=>{
            if(loading || list.SelectedItem is not string sensor)return;
            if(alias.Text.Length==0)edit.Labels.Remove(sensor);else edit.Labels[sensor]=alias.Text;
            Preview("Sensors");
        };
        colour.TextChanged+=(_,_)=>{
            if(loading || list.SelectedItem is not string sensor)return;
            if(colour.Text.Length==0)edit.Colours.Remove(sensor);
            else if(colour.Text.Length==6 && colour.Text.All(char.IsAsciiHexDigit))edit.Colours[sensor]=colour.Text;
            else return;
            Preview("Sensors");
        };
        set.Click+=(_,_)=>{alias.Clear();colour.Clear();};
        if(list.Items.Count>0)list.SelectedIndex=0;
        var split=new SplitContainer {Dock=DockStyle.Fill,Size=new(824,540),SplitterDistance=385,Panel1MinSize=300,Panel2MinSize=370};
        split.Panel1.Controls.Add(grid);split.Panel2.Controls.Add(list);split.Panel2.Controls.Add(edits);split.Panel2.Controls.Add(buttons);
        list.BackColor=alias.BackColor=colour.BackColor=palette["Input"];
        list.ForeColor=alias.ForeColor=colour.ForeColor=palette["Text"];
        dialog.BackColor=palette["Sidebar"];
        dialog.ForeColor=palette["Text"];
        foreach(var b in buttons.Controls.OfType<Button>().Append(set)){b.BackColor=palette["Surface"];b.ForeColor=palette["Text"];}
        dialog.Controls.Add(split);
        dialog.Controls.Add(new Label {Text="    Choose sensors in order for compact, overlay, widget and tray. Clear the selection to restore defaults.",Dock=DockStyle.Top,Height=36,TextAlign=ContentAlignment.MiddleLeft});
        preview=prefs;
        try
        {
            if(dialog.ShowDialog()!=DialogResult.OK || exiting)return;
            edit.Selected=list.CheckedItems.Cast<string>().ToArray();
            edit.Validate();prefs=edit;limits.Clear();
            if(!store.Save("monitor",prefs))MessageBox.Show("Settings could not be saved. Changes apply to this session only.");
            engine.Configure(prefs);
        }
        finally
        {
            preview=null;
            if(temporary!=null && temporary==overlay)temporary.Close();
            if(!exiting)
            {
                RefreshViews();
                overlay?.Configure(theme,prefs,last);
            }
        }
    }

    protected override void ExitThreadCore()
    {
        exiting=true;
        overlay?.Close();
        foreach(var window in windows.ToArray())window.Close();
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if(disposing && !cleaned)
        {
            cleaned=true;
            Microsoft.Win32.SystemEvents.UserPreferenceChanged-=SystemChanged;
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplaysChanged;
            overlay?.Dispose();
            foreach(var (callback,signal) in requests){callback.Unregister(null);signal.Dispose();}
            engine.Dispose();tray.Dispose();menu.Dispose();icon.Dispose();dispatch.Dispose();
        }
        base.Dispose(disposing);
    }
}
