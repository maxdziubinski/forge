using System.ComponentModel;
using System.Drawing.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace Forge.Look;

public enum Style { Modern,Fluent,Classic,Retro,Technical,Minimal }
public enum Scheme { System,Light,Dark,OledBlack,MidnightBlue,Nord,Dracula,Gruvbox,SolarisedLight,SolarisedDark,WindowsGrey,HighContrast,Custom }
public enum Navigation { Automatic,Sidebar,Menu,Hidden }
public enum Icons { Automatic,Outline,Pixel,Text }
public enum Density { Normal,Compact,Spacious }
public enum Title { Native,Branded }

public sealed class FontChoices : StringConverter
{
    public override bool GetStandardValuesSupported(ITypeDescriptorContext? context)=>true;
    public override bool GetStandardValuesExclusive(ITypeDescriptorContext? context)=>true;
    public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext? context)
    {
        using var fonts=new InstalledFontCollection();
        var names=new List<string>();
        foreach(var font in fonts.Families){names.Add(font.Name);font.Dispose();}
        return new(names.ToArray());
    }
}

public sealed record Theme
{
    [Browsable(false)] public Style Style {get;set;}
    [Browsable(false)] public Scheme Scheme {get;set;}=Scheme.Dark;
    [Category("Text"),TypeConverter(typeof(FontChoices))] public string Typeface {get;set;}="Segoe UI";
    [Category("Text"),TypeConverter(typeof(FontChoices))] public string Monospace {get;set;}="Consolas";
    [Category("Text")] public int FontSize {get;set;}=14;
    [Category("Layout")] public int ScalePercent {get;set;}=100;
    [Category("Layout")] public Density Density {get;set;}
    [Category("Layout")] public int Spacing {get;set;}=7;
    [Category("Layout")] public int Padding {get;set;}=7;
    [Category("Layout")] public int CornerRadius {get;set;}=8;
    [Category("Layout")] public int BorderWidth {get;set;}=1;
    [Category("Layout")] public int SidebarWidth {get;set;}=236;
    [Category("Layout")] public Navigation Navigation {get;set;}
    [Category("Layout")] public Icons Icons {get;set;}
    [Category("Layout")] public int IconSize {get;set;}=16;
    [Category("Window")] public Title TitleBar {get;set;}
    [Category("Window")] public int OpacityPercent {get;set;}=100;
    [Category("Window")] public int ShadowPercent {get;set;}=15;
    [Category("Window")] public int AnimationMs {get;set;}=80;
    [Category("Colours")] public string Canvas {get;set;}="";
    [Category("Colours")] public string Sidebar {get;set;}="";
    [Category("Colours")] public string Surface {get;set;}="";
    [Category("Colours")] public string Input {get;set;}="";
    [Category("Colours")] public string Text {get;set;}="";
    [Category("Colours")] public string Muted {get;set;}="";
    [Category("Colours")] public string Border {get;set;}="";
    [Category("Colours")] public string Primary {get;set;}="";
    [Category("Colours")] public string Selected {get;set;}="";
    [Category("Colours")] public string Accent {get;set;}="";
    [Category("Colours")] public string Graph {get;set;}="";
    [Category("Colours")] public string Warning {get;set;}="";
    public bool Traditional=>Style is Style.Classic or Style.Retro;
    public bool Dense=>Density==Density.Compact;
    public int Inset=>Math.Clamp(Padding+(Density==Density.Spacious?3:Dense?-2:0),2,15);
    public static Theme Preset(Style style)=>style switch {
        Style.Classic=>new(){Style=style,Scheme=Scheme.Light,CornerRadius=0,Padding=5,Spacing=3,FontSize=13,Density=Density.Compact,AnimationMs=0,ShadowPercent=0},
        Style.Retro=>new(){Style=style,Scheme=Scheme.WindowsGrey,Typeface="Tahoma",CornerRadius=0,Padding=5,Spacing=3,FontSize=12,Density=Density.Compact,Icons=Icons.Pixel,TitleBar=Title.Branded,BorderWidth=2,AnimationMs=0,ShadowPercent=0},
        Style.Technical=>new(){Style=style,Scheme=Scheme.MidnightBlue,Typeface="Consolas",CornerRadius=0,Padding=4,Spacing=2,FontSize=13,Density=Density.Compact,Icons=Icons.Text,AnimationMs=0,ShadowPercent=0},
        Style.Minimal=>new(){Style=style,Scheme=Scheme.Light,Icons=Icons.Text,CornerRadius=2,BorderWidth=0,SidebarWidth=204,ShadowPercent=0,AnimationMs=0},
        Style.Fluent=>new(){Style=style,Scheme=Scheme.System,CornerRadius=4,Padding=6,ShadowPercent=8,Spacing=5,SidebarWidth=218},
        _=>new()
    };

    public bool Valid()
    {
        if(!Enum.IsDefined(Style)||!Enum.IsDefined(Scheme)||!Enum.IsDefined(Density)||!Enum.IsDefined(Navigation)||
           !Enum.IsDefined(Icons)||!Enum.IsDefined(TitleBar))return false;
        if(FontSize is <11 or >22 || ScalePercent is <80 or >150 || Spacing is <0 or >16 || Padding is <2 or >14 ||
            CornerRadius is <0 or >18 || BorderWidth is <0 or >3 || SidebarWidth is <185 or >360 ||
            IconSize is <12 or >25 || OpacityPercent is <75 or >100 || ShadowPercent is <0 or >50 ||
            AnimationMs is <0 or >250)return false;
        foreach(var name in new[]{Typeface,Monospace})
            if(string.IsNullOrWhiteSpace(name)||name.Length>80||!name.All(c=>char.IsLetterOrDigit(c)||" ._-()".Contains(c)))return false;
        return new[]{Canvas,Sidebar,Surface,Input,Text,Muted,Border,Primary,Selected,Accent,Graph,Warning}
            .All(c=>c!=null && (c==""||c.Length==6 && c.All(char.IsAsciiHexDigit)));
    }
}

public sealed class Palette
{
    readonly Dictionary<string,Color> values=[];
    public Color this[string key]=>values[key];
    public IEnumerable<string> Keys=>values.Keys;
    public static Color Hex(string hex)=>Color.FromArgb(255,Color.FromArgb(Convert.ToInt32(hex,16)));
    public static double Contrast(Color a,Color b)
    {
        static double C(double c)=>c<=.04045?c/12.92:Math.Pow((c+.055)/1.055,2.4);
        static double L(Color c)=>.05+.2126*C(c.R/255d)+.7152*C(c.G/255d)+.0722*C(c.B/255d);
        return Math.Max(L(a),L(b))/Math.Min(L(a),L(b));
    }
    public Palette(Theme t)
    {
        var scheme=t.Scheme;
        if(scheme==Scheme.System)scheme=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is 0?Scheme.Dark:Scheme.Light;
        if(SystemInformation.HighContrast)scheme=Scheme.HighContrast;
        var colours=(scheme switch {
            Scheme.Light=>"F7F9FC ECF0F6 FFFFFF FFFFFF 172336 506079 9AA8BE 1558B1 DCEAFF",
            Scheme.OledBlack=>"000000 000000 131313 000000 FFFFFF BDBDBD 515151 8BC9FF 16324D",
            Scheme.MidnightBlue=>"091421 101E32 14273D 06101D DEF2FF 98B7D2 375471 56DDDE 153F55",
            Scheme.Nord=>"2E3440 343B49 3B4252 282F3B ECEFF4 C4CEDE 596980 88CFE0 434F65",
            Scheme.Dracula=>"282A36 21222C 343746 191A24 F8F8F2 C7C8E3 606788 BD93F9 44475A",
            Scheme.Gruvbox=>"282828 32302F 3C3836 1D2021 FBf1C7 D5C4A1 77695C FABD2F 504234",
            Scheme.SolarisedLight=>"FDF6E3 EEE8D5 FFFBF0 FFFDF5 25414B 415D62 979A89 0064A1 D3E7E0",
            Scheme.SolarisedDark=>"002B36 073642 0B3C49 00232C E3F2EE A7BFBD 47656B 68C7E5 124958",
            Scheme.WindowsGrey=>"C0C0C0 C0C0C0 C0C0C0 FFFFFF 000000 303030 606060 000080 A5B9DB",
            Scheme.HighContrast=>"000000 000000 000000 000000 FFFFFF FFFFFF FFFFFF FFFF00 003380",
            _=>"15171C 1C1F26 20242C 101217 EDF1FA A9B3C5 434D60 91B6FF 263B59"
        }).Split(' ');
        var keys="Canvas Sidebar Surface Input Text Muted Border Accent Selected".Split(' ');
        for(int i=0;i<keys.Length;i++)values[keys[i]]=Hex(colours[i]);
        if(SystemInformation.HighContrast)
        {
            foreach(var k in new[]{"Canvas","Sidebar","Surface","Input","Selected"})values[k]=SystemColors.Window;
            foreach(var k in new[]{"Text","Muted","Accent","Border"})values[k]=SystemColors.WindowText;
        }
        bool custom=scheme!=Scheme.HighContrast;
        if(custom)foreach(var k in keys)
            if(typeof(Theme).GetProperty(k)!.GetValue(t) is string {Length:6} hex)values[k]=Hex(hex);
        values["Primary"]=custom && t.Primary!=""?Hex(t.Primary):this["Selected"];
        values["Hover"]=this["Selected"];
        values["Disabled"]=this["Muted"];
        bool dark=this["Canvas"].GetBrightness()<.5;
        values["Output"]=Hex(dark?"8FDEB9":"105B39");
        values["Graph"]=custom && t.Graph!=""?Hex(t.Graph):this["Accent"];
        values["Warning"]=custom && t.Warning!=""?Hex(t.Warning):Hex(dark?"FFCF86":"793C00");
        values["Error"]=Hex(dark?"FFAFBA":"A41128");
        foreach(var k in new[]{"Canvas","Sidebar","Input","Primary","Surface","Selected","Hover"})
            if(Contrast(this[k],this["Text"])<4.5)values[k]=this["Text"].GetBrightness()>.5?Color.Black:Color.White;
        foreach(var k in new[]{"Accent","Muted","Disabled","Output","Warning","Error","Graph"})
            if(new[]{"Canvas","Sidebar","Input","Surface","Selected"}.Any(bg=>Contrast(this[k],this[bg])<3))values[k]=this["Text"];
    }
}

public sealed class Library
{
    public Theme Global {get;set;}=new();
    public Dictionary<string,Theme> Overrides {get;set;}=[];
    public Dictionary<string,Theme> Saved {get;set;}=[];
    public Theme For(string? module)=>module!=null && Overrides.TryGetValue(module,out var value)?value:Global;
    public static Library Read(Settings store)
    {
        var x=store.Load<Library>("appearance");
        if(x.Global?.Valid()!=true || x.Overrides==null || x.Saved==null ||
           x.Overrides.Concat(x.Saved).Any(p=>!ValidName(p.Key)||p.Value?.Valid()!=true))return new();
        return x;
    }
    public static bool ValidName(string name)=>!string.IsNullOrWhiteSpace(name) && name.Length<=48 && !name.Any(char.IsControl);
    sealed record ExportFile(int Version,Theme Theme);
    static readonly JsonSerializerOptions format=new(){
        UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,MaxDepth=5,AllowDuplicateProperties=false,
        WriteIndented=true,IgnoreReadOnlyProperties=true,Converters={new JsonStringEnumConverter(allowIntegerValues:false)}};
    public static string Export(Theme theme)=>theme.Valid()?JsonSerializer.Serialize(new ExportFile(1,theme),format):throw new InvalidDataException();
    public static Theme Import(string text)
    {
        if(text.Length>16384)throw new InvalidDataException();
        var doc=JsonSerializer.Deserialize<ExportFile>(text,format);
        if(doc is not {Version:1}||doc.Theme?.Valid()!=true)throw new InvalidDataException();
        return doc.Theme;
    }
}
