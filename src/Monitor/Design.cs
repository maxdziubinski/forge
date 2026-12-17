using Forge.Look;
using Forge.Hardware;
using System.Runtime.InteropServices;

[assembly: System.Runtime.InteropServices.DefaultDllImportSearchPaths(
    System.Runtime.InteropServices.DllImportSearchPath.System32)]

namespace Forge.Monitor;

internal sealed partial class Display
{
    readonly FlowLayoutPanel commands=new() {Dock=DockStyle.Top,Height=42,Padding=new(5,3,0,0),WrapContents=false,AutoScroll=true};
    readonly MenuStrip mainMenu=new();
    Theme appearance=new();
    Palette colours=new(new());
    Font? themedFont,themeHeader;
    readonly ContextMenuStrip shortcuts=new();
    readonly Button overlayButton;
    readonly ToolStripMenuItem overlayCommand=new("Overlay");
    readonly ToolStripMenuItem overlayShortcut=new("Overlay");
    public void IndicateOverlay(bool active)
    {
        overlayButton.Text=active?"✓ Overlay":"Overlay";
        overlayCommand.Checked=overlayShortcut.Checked=active;
    }
    Options? lastPrefs;

    // WinForms can retain the original Font when the replacement compares equal.
    // Keep that instance alive through previews, palette changes and preference reloads.
    static Font UpdateFont(ref Font? owned,string family,float size,FontStyle style,Action<Font> assign)
    {
        var previous=owned;
        var next=new Font(family,size,style);
        if(previous!=null && previous.Equals(next))
        {
            next.Dispose();
            return previous;
        }
        assign(next);
        owned=next;
        previous?.Dispose();
        return next;
    }

    public void Apply(Theme t)
    {
        appearance=t;
        colours=new(t);
        BackColor=colours["Canvas"];ForeColor=colours["Text"];
        accent=colours["Accent"];surface=colours["Surface"];muted=colours["Muted"];
        var size=Math.Clamp(t.FontSize*t.ScalePercent*.0075f,8,21);
        var body=UpdateFont(ref themedFont,t.Typeface,size,FontStyle.Regular,f=>Font=f);
        var header=UpdateFont(ref themeHeader,t.Typeface,size+(t.Dense?1:3),FontStyle.Bold,f=>summary.Font=f);
        table.BackColor=surface;table.ForeColor=ForeColor;table.GridLines=t.Traditional;
        table.BorderStyle=t.Traditional?BorderStyle.Fixed3D:BorderStyle.None;
        graph.Height=t.Dense?108:160;
        summary.Height=Math.Max(t.Dense?33:43,header.Height+13);
        status.ForeColor=muted;status.Height=Math.Max(58,body.Height*3+12);
        commands.BackColor=mainMenu.BackColor=shortcuts.BackColor=colours["Sidebar"];
        commands.Height=Math.Max(t.Dense?33:42,body.Height+20);
        mainMenu.ForeColor=shortcuts.ForeColor=ForeColor;
        foreach(Control c in commands.Controls)
        {
            c.ForeColor=c is Button?accent:muted;
            c.BackColor=commands.BackColor;
            if(c is Button button)
            {
                button.FlatStyle=t.Style==Style.Retro?FlatStyle.Standard:FlatStyle.Flat;
                button.FlatAppearance.BorderSize=t.Traditional?1:0;
                button.Margin=new(t.Dense?1:3);
                button.Height=body.Height+9;
            }
        }
        mainMenu.Visible=t.Traditional && mode==Mode.Dashboard;
        if(mode==Mode.Dashboard)Opacity=SystemInformation.HighContrast?1:t.OpacityPercent/100d;
        if(mode==Mode.Compact)Opacity=SystemInformation.HighContrast?1:t.OpacityPercent/100d;
        commands.Visible=!t.Traditional || mode!=Mode.Dashboard;
        foreach(var (_,v) in cells)v.ForeColor=accent;
        lastPrefs=null;
        if(sample!=null)RefreshSample(sample,prefs);
    }

    void BindMenu(Action<Mode> open,Action configure,Action customise)
    {
        ToolStripMenuItem Group(string name,params (string,Action)[] links)
        {
            var group=new ToolStripMenuItem(name);
            foreach(var (text,action) in links)group.DropDownItems.Add(text,null,(_,_)=>action());
            mainMenu.Items.Add(group);
            return group;
        }
        Group("File",("Settings…",configure),("Close",Close));
        var view=Group("View",("Appearance…",customise),("Compact",()=>open(Mode.Compact)),("Widget",()=>open(Mode.Widget)),("Tray",()=>{open(Mode.Tray);Close();}));
        overlayCommand.Click+=(_,_)=>open(Mode.Overlay);
        overlayShortcut.Click+=(_,_)=>open(Mode.Overlay);
        view.DropDownItems.Insert(3,overlayCommand);
        Group("Help",("Sensor availability",()=>MessageBox.Show("Missing readings are unreported by Windows or require an external provider. Enable LibreHardwareMonitor in Settings only if it is already running.")));
        Controls.Add(mainMenu);
        shortcuts.Items.Add("Settings…",null,(_,_)=>configure());
        shortcuts.Items.Add("Appearance…",null,(_,_)=>customise());
        shortcuts.Items.Add("Dashboard",null,(_,_)=>open(Mode.Dashboard));
        shortcuts.Items.Add(overlayShortcut);
        shortcuts.Items.Add("Close",null,(_,_)=>Close());
        ContextMenuStrip=shortcuts;
        KeyPreview=true;
        KeyDown+=(_,e)=>{if(e.Control && e.KeyCode==Keys.P)customise();};
    }

    public static string LabelFor(Reading r,Options o)=>o.Labels.GetValueOrDefault(r.Name)??r.Name;
    internal static string CompactLabel(Reading r,Options options)
    {
        if(options.Labels.TryGetValue(r.Name,out var label))return label;
        var name=r.Name.Replace(" / "," · ");
        return name.StartsWith("GPU ") && name.Contains(" · ")?name.Split(" · ")[0]+" "+name.Split(" · ").Last():name;
    }
    string Format(Reading r)=>Format(r,prefs);
    internal static string Format(Reading r,Options prefs)=>r.Convert(prefs.Fahrenheit).ToString("F"+prefs.Precision)+" "+(prefs.Fahrenheit&&r.Unit=="°C"?"°F":r.Unit);

    Color Colour(Reading r)=>Colour(r,prefs,colours);
    internal static Color Colour(Reading r,Options prefs,Palette colours)
    {
        if(r.Unit=="°C" && prefs.TemperatureC>0 && r.Value>=prefs.TemperatureC ||
            r.Unit=="%" && prefs.UtilisationPercent>0 && r.Value>=prefs.UtilisationPercent)return colours["Warning"];
        return prefs.Colours.TryGetValue(r.Name,out var colour) && !SystemInformation.HighContrast?Palette.Hex(colour):colours["Accent"];
    }

    void ConfigureMode()
    {
        if(lastPrefs==prefs)return;
        lastPrefs=prefs;
        graph.BackColor=prefs.GraphBackground==""?BackColor:Palette.Hex(prefs.GraphBackground);
        if(mode!=Mode.Dashboard)
        {
            commands.Visible=!prefs.TextOnly;
            cards.BackColor=BackColor;
            foreach(Control c in cards.Controls)c.BackColor=prefs.TextOnly?BackColor:surface;
            TopMost=mode==Mode.Widget?prefs.Topmost:false;
            if(mode==Mode.Widget)
            {
                FormBorderStyle=prefs.Borderless?FormBorderStyle.None:FormBorderStyle.Sizable;
                TransparencyKey=prefs.Transparent && !SystemInformation.HighContrast?BackColor:Color.Empty;
                SetClickThrough(prefs.ClickThrough);
            }
            SizeCells();
            UpdateFont(ref numberFont,appearance.Style==Style.Technical?appearance.Monospace:appearance.Typeface,
                Math.Clamp(prefs.FontPoints*appearance.ScalePercent/100f,8,26),FontStyle.Bold,
                font=>{foreach(var pair in cells)pair.Value.Font=font;});
        }
    }

    [DllImport("user32.dll")]static extern int GetWindowLongW(nint h,int index);
    [DllImport("user32.dll")]static extern int SetWindowLongW(nint h,int index,int value);
    [DllImport("user32.dll")]static extern bool RegisterHotKey(nint h,int id,uint modifiers,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(nint h,int id);
    bool passing;
    void SetClickThrough(bool enabled)
    {
        if(enabled==passing)return;
        if(enabled && !RegisterHotKey(Handle,972,3,(uint)Keys.F10))
        {
            MessageBox.Show("Ctrl+Alt+F10 is unavailable. Click-through remains off.");return;
        }
        if(!enabled)UnregisterHotKey(Handle,972);
        var bits=GetWindowLongW(Handle,-20);
        SetWindowLongW(Handle,-20,enabled?bits|0x80020:bits&~0x20);
        passing=enabled;
    }
    protected override void WndProc(ref Message m)
    {
        if(m.Msg==0x312 && m.WParam==972){SetClickThrough(false);Activate();}
        base.WndProc(ref m);
    }
}
