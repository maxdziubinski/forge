using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace Forge;

public sealed class Preferences
{
    public string Theme {get;set;}="System";
    public string[] Favourites {get;set;}=[];
    public string[] Recent {get;set;}=[];
    public string Shortcut {get;set;}="K";
}

public sealed class Layout
{
    public double Width {get;set;}=1130;
    public double Height {get;set;}=845;
    public double? X {get;set;}
    public double? Y {get;set;}
    public bool Collapsed {get;set;}
    public string First {get;set;}="";
}

public static class Desktop
{
    public static int Start(Tool[] tools, Launch launch)
    {
        var app=new Application {ShutdownMode=ShutdownMode.OnLastWindowClose};
        var store=Settings.For(launch.Portable);
        Skin.Apply(Look.Library.Read(store).For(launch.Module));
        return app.Run(new Suite(tools,launch,store));
    }


}

public sealed partial class Suite : Window
{
    readonly Tool[] tools;
    readonly Launch launch;
    readonly Settings store;
    readonly Preferences prefs;
    readonly Layout layout;
    readonly string key;
    readonly StackPanel nav=new(), tabs=new() {Orientation=Orientation.Horizontal};
    readonly ContentControl panel=new();
    readonly TextBox search=Ui.Text("Search tools");
    readonly DockPanel side=new() { Width=236,Background=Ui.Brush("Sidebar") };
    readonly TextBlock info=Ui.Note("",new(14,4,8,5));
    readonly Dictionary<Tool,FrameworkElement> opened=[];
    readonly ScrollViewer strip=new() {HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
    Tool? active;
    bool retryClose;

    public Suite(Tool[] catalog,Launch request,Settings settings)
    {
        launch=request;
        tools=catalog.Where(t=>request.Module==null || t.Module==request.Module).ToArray();
        store=settings;
        prefs=store.Load<Preferences>("shared",v=>new Preferences { Theme=v.GetProperty("Theme").GetString()??"System" });
        prefs.Favourites??=[];
        prefs.Recent??=[];
        key="window-"+(request.Module??"Full")+(request.Tool!=null?"-tool":"");
        layout=store.Load<Layout>(key);
        Title=request.Module==null?"Forge":"Forge "+request.Module;
        Width=Math.Clamp(layout.Width,755,Math.Max(755,SystemParameters.WorkArea.Width));
        Height=Math.Clamp(layout.Height,520,Math.Max(520,SystemParameters.WorkArea.Height));
        MinWidth=755; MinHeight=520;
        if(layout.X is double x && layout.Y is double y && SystemParameters.WorkArea.Contains(new Point(x+80,y+18)))
        { Left=x; Top=y; }
        else WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Background=Ui.Brush("Canvas"); Foreground=Ui.Brush("Text");
        FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI"); FontSize=14; UseLayoutRounding=true;
        
        Content=new ScrollViewer {Content=root,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        
        static void Put(DockPanel p,UIElement child,Dock dock)
        { DockPanel.SetDock(child,dock); p.Children.Add(child); }
        Put(root,commandArea,Dock.Top);
        Button Btn(string name,string help,Action click)
        {
            var b=Ui.Button(name,style:"QuietButton");
            b.Margin=new(3,5,3,5); b.ToolTip=help;
            b.Click+=(_,_)=>click();
            return b;
        }
        Put(bar,Btn("☰","Toggle sidebar  •  Ctrl+B",()=>Collapse(side.IsVisible)),Dock.Left);
        Put(bar,new TextBlock {Text=Title,FontSize=17,FontWeight=FontWeights.SemiBold,Margin=new(4,10,24,9)},Dock.Left);
        Put(bar,Btn("Appearance","Settings / Appearance",Appearance),Dock.Right);
        Put(bar,Btn("Preferences","Theme, shortcut and startup",Options),Dock.Right);
        Put(bar,Btn("New window","Open the current module separately",()=>{
            if(active!=null) Spawn("--"+active.Module.ToLowerInvariant());else Palette();
        }),Dock.Right);
        Put(bar,Btn("Pop out","Open this tool in a fresh window",()=>{if(active!=null) Spawn("--tool "+active.Id);}),Dock.Right);
        Put(bar,Btn("☆ Favourite","Add or remove the current tool",ToggleFavourite),Dock.Right);
        Put(root,new Border {Background=Ui.Brush("Sidebar"),Child=info},Dock.Bottom);
        Put(root,side,Dock.Left);
        var searchHeader=Ui.Note("SEARCH    /    CTRL + K",new(18,17,8,7));
        searchHeader.FontSize=11; searchHeader.FontWeight=FontWeights.SemiBold;
        Put(side,searchHeader,Dock.Top);
        search.Margin=new(12,0,12,10);
        search.TextChanged+=(_,_)=>Navigate();
        Put(side,search,Dock.Top);
        nav.Margin=new(10,0,10,10);
        side.Children.Add(new ScrollViewer { Content=nav,VerticalScrollBarVisibility=ScrollBarVisibility.Auto });
        strip.Content=tabs;
        stripBorder.Child=strip;stripBorder.BorderBrush=Ui.Brush("Border");Put(root,stripBorder,Dock.Top);
        root.Children.Add(panel);
        Collapse(request.Tool!=null || layout.Collapsed);
        ((ScrollViewer)Content).SizeChanged+=(_,_)=>FitWidth();
        Setup();
        PreviewKeyDown+=(_,e)=>{
            if(e.Key==Key.Escape && search.IsKeyboardFocusWithin){ search.Clear(); return; }
            if(e.Key==Key.Enter && search.IsKeyboardFocusWithin && Matches().FirstOrDefault() is {} first) {Open(first);e.Handled=true;return;}
            if(Keyboard.Modifiers!=ModifierKeys.Control) return;
            if(e.Key==Key.K || e.Key.ToString()==prefs.Shortcut)
            { Palette(); }
            else if(e.Key==Key.B) Collapse(side.IsVisible);
            else if(e.Key==Key.W && active!=null) CloseTool(active);
            else if(e.Key==Key.Tab && opened.Count>0) Open(opened.Keys.ElementAt((opened.Keys.ToList().IndexOf(active!)+1)%opened.Count));
            else return;
            e.Handled=true;
        };
        CommandManager.AddPreviewExecutedHandler(this,(_,e)=>{
            if((e.Command==ApplicationCommands.Copy || e.Command==ApplicationCommands.Cut) &&
                e.OriginalSource is TextBox {SelectionLength:>0} box)
            {
                e.Handled=true;
                try { Workbench.Copy(box.SelectedText); if(e.Command==ApplicationCommands.Cut && !box.IsReadOnly) box.SelectedText=""; }
                catch { info.Text="Clipboard unavailable."; }
            }
        });
        Closing+=async (_,e)=>{
            if(opened.Values.OfType<IWork>().Count(w=>w.CancelIfBusy())>0)
            {
                e.Cancel=true;
                if(retryClose)return;
                retryClose=true; IsEnabled=false; info.Text="Cancelling…";
                while(opened.Values.OfType<IWork>().Any(w=>w.CancelIfBusy())) await Task.Delay(100);
                Close(); return;
            }
            var bounds=RestoreBounds;
            layout.Width=bounds.Width;layout.Height=bounds.Height;layout.X=bounds.Left;layout.Y=bounds.Top;
            store.Save(key,layout);
        };
        Navigate();
        var initial=tools.FirstOrDefault(t=>t.Id==(request.Tool??layout.First));
        if(initial!=null || request.Module!=null) Open(initial??tools[0]);
        else Home();
    }

    void Collapse(bool hide) {layout.Collapsed=hide;Ui.Visible(side,!hide);}
    void SavePrefs() {if(!store.Save("shared",prefs))info.Text="Preferences could not be saved. Check settings version and folder permissions.";}
    void Spawn(string args)
    {
        try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!,args+(launch.Portable?" --portable":"")) {UseShellExecute=false}); }
        catch {info.Text="Could not launch this edition.";}
    }

    IEnumerable<Tool> Matches()=>tools.Where(t=>$"{t.Name} {t.Id} {t.Module} {t.Keywords} {t.Description}".Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase));

    void Navigate()
    {
        nav.Children.Clear();
        void Group(string name,IEnumerable<Tool> items)
        {
            if(!items.Any())return;
            var h=Ui.Note(name.ToUpperInvariant(),new(10,13,0,6));
            h.FontSize=11; h.FontWeight=FontWeights.SemiBold;
            nav.Children.Add(h);
            foreach(var t in items)
            {
                var b=new RadioButton { Style=(Style)FindResource("Navigation"),Content=Ui.ButtonContent(t.Name,t.Icon,16),
                    IsChecked=t==active, ToolTip=t.Description };
                b.Click+=(_,_)=>Open(t);
                nav.Children.Add(b);
            }
        }
        var matches=Matches().ToArray();
        if(search.Text.Length==0) Group("Favourites",matches.Where(t=>prefs.Favourites.Contains(t.Id)));
        foreach(var g in matches.GroupBy(t=>t.Module)) Group(g.Key,g);
        if(matches.Length==0)nav.Children.Add(Ui.Note("No matching tools.",new(10)));
    }

    void Home()
    {
        Paint(library.For(launch.Module));
        var home=new StackPanel{Margin=new(32,28,32,20),MaxWidth=920};
        home.Children.Add(new TextBlock{Text="Tools",FontSize=30,FontWeight=FontWeights.SemiBold});
        home.Children.Add(Ui.Note("Ctrl+K opens the command palette. Closing a tab clears its workspace.",new(0,6,0,22)));
        void Row(string name,IEnumerable<Tool> choices)
        {
            var list=choices.ToArray();
            if(list.Length==0)return;
            home.Children.Add(Ui.Label(name));
            var row=new WrapPanel {Margin=new(0,0,0,9)};
            foreach(var t in list)
            {
                var b=Ui.Button(t.Name,t.Icon); b.ToolTip=t.Description;
                b.Margin=new(0,0,8,7);
                b.Click+=(_,_)=>Open(t); row.Children.Add(b);
            }
            home.Children.Add(row);
        }
        Row("Recent",prefs.Recent.Select(id=>tools.FirstOrDefault(t=>t.Id==id)).OfType<Tool>());
        foreach(var g in tools.GroupBy(t=>t.Module).OrderBy(g=>g.Key=="Monitor"?0:1)) Row(g.Key,g);
        panel.Content=new ScrollViewer{Content=home,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        info.Text=$"{tools.Length} tools     ·     Forge {Assembly.GetExecutingAssembly().GetName().Version!.ToString(3)}";
    }

    public void Open(Tool tool)
    {
        if(tool.Module=="Monitor") {Spawn("--monitor --dashboard");Navigate();return;}
        if(!opened.TryGetValue(tool,out var view))
        {
            try
            {
                var type=Assembly.Load("Forge."+tool.Module).GetTypes().Single(t=>typeof(IModule).IsAssignableFrom(t)&&!t.IsAbstract);
                view=((IModule)Activator.CreateInstance(type)!).Create(tool,store);
                opened.Add(tool,view);
            }
            catch { info.Text="Tool could not load. Check the edition files.";Navigate();return; }
        }
        Paint(library.For(tool.Module));
        panel.Content=view;active=tool;EnterView();
        info.Text=tool.Module+"     /     "+tool.Description;
        prefs.Recent=[tool.Id,..prefs.Recent.Where(s=>s!=tool.Id).Take(4)];
        SavePrefs();
        RefreshTabs();Navigate();
    }

    public void CloseTool(Tool tool)
    {
        if(opened[tool] is IWork work && work.CancelIfBusy()) {info.Text="Cancelling… Close the tab again when finished.";return;}
        if(opened.Remove(tool,out var view) && view is IDisposable d)d.Dispose();
        if(active==tool)
        {
            active=null;
            if(opened.Keys.LastOrDefault() is {} next) {Open(next);return;}
            Home();
        }
        RefreshTabs();Navigate();
    }

    void RefreshTabs()
    {
        tabs.Children.Clear();
        foreach(var t in opened.Keys)
        {
            var row=new StackPanel{Orientation=Orientation.Horizontal,Background=Ui.Brush(t==active?"Selected":"Canvas")};
            var b=Ui.Button(t.Name,style:"QuietButton");
            b.Foreground=Ui.Brush(t==active?"Accent":"Muted");
            b.Click+=(_,_)=>Open(t);
            var close=Ui.Button("×",style:"QuietButton");
            close.ToolTip="Close "+t.Name+"  •  Ctrl+W";
            close.Padding=new(7,0,10,0);close.Click+=(_,_)=>CloseTool(t);
            row.Children.Add(b);row.Children.Add(close);if(Skin.Current.Traditional)
            {
                b.Padding=new(9,2,6,2);
                tabs.Children.Add(new Border {Child=row,BorderBrush=Ui.Brush("Border"),BorderThickness=new(1,1,1,t==active?0:1),Margin=new(0,t==active?0:2,2,0)});
            }
            else tabs.Children.Add(row);
            if(t==active) Dispatcher.InvokeAsync(()=>row.BringIntoView());
        }
    }

    void Options()
    {
        var box=new StackPanel {Margin=new(22)};
        var dialog=new Window {Owner=this,Title="Forge preferences",Width=390,Background=Background,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=box,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize};
        ComboBox Field(string name,(string,string)[] values,string value)
        {
            var c=Ui.Choice(name,values,Math.Max(0,Array.FindIndex(values,p=>p.Item1==value)));
            box.Children.Add(Ui.Field(name,c));return c;
        }
        var appearance=Ui.Button("Appearance…");appearance.Margin=new(0,0,0,14);
        appearance.Click+=(_,_)=>{dialog.Close();Appearance();};box.Children.Add(appearance);
        var shortcut=Field("Search shortcut",[("K","Ctrl+K"),("J","Ctrl+J"),("Q","Ctrl+Q")],prefs.Shortcut);
        var first=Field("Start with",[("","Default"),..tools.Where(t=>t.Module!="Monitor").Select(t=>(t.Id,t.Name))],layout.First);
        var clear=Ui.Check("Clear recent tools");
        box.Children.Add(clear);
        var save=Ui.Button("Save",style:"PrimaryButton");save.Margin=new(0,12,0,0);
        save.Click+=(_,_)=>{
            prefs.Shortcut=Ui.Value<string>(shortcut);
            layout.First=Ui.Value<string>(first);
            if(clear.IsChecked==true)prefs.Recent=[];
            SavePrefs();store.Save(key,layout);dialog.Close();if(active==null)Home();
        };
        box.Children.Add(save);dialog.ShowDialog();
    }
}


