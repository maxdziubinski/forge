using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using Forge.Hardware;

namespace Forge.Monitor;

public enum Mode { Dashboard,Compact,Widget,Tray,Overlay }
public enum OverlayCorner { TopRight,TopLeft,BottomRight,BottomLeft }

[AttributeUsage(AttributeTargets.Property)]
internal sealed class LimitsAttribute(int min,int max,int step=1) : Attribute
{
    public int Min=>min;
    public int Max=>max;
    public int Step=>step;
}

public sealed class Options
{
    [Category("Sampling"),DisplayName("Interval (ms)"),Limits(500,60000,100)] public int IntervalMs {get;set;}=1000;
    [Category("Sampling"),DisplayName("History (minutes)"),Limits(1,60)] public int HistoryMinutes {get;set;}=5;
    [Category("Sampling"),DisplayName("LibreHardwareMonitor"),Description("Read sensors from a running LibreHardwareMonitor WMI provider. No driver is installed.")]
    public bool ReadLibreHardwareMonitor {get;set;}
    [Category("Appearance")] public Mode Startup {get;set;}
    [Category("Appearance")] public bool Fahrenheit {get;set;}
    [Category("Appearance"),DisplayName("Font size (pt)"),Limits(8,24)] public int FontPoints {get;set;}=11;
    [Category("Widget"),DisplayName("Opacity (%)"),Limits(25,100)] public int WidgetOpacityPercent {get;set;}=90;
    [Category("Widget"),DisplayName("Columns"),Limits(1,4)] public int WidgetColumns {get;set;}=1;
    [Category("Graph"),DisplayName("Line colour"),Description("Six hexadecimal digits, e.g. 51DBB7. Clear to use the theme.")]
    public string GraphColour {get;set;}="";
    [Category("Graph"),DisplayName("Background"),Description("Clear to use the theme.")] public string GraphBackground {get;set;}="";
    [Category("Graph"),DisplayName("Line width"),Limits(1,6)] public int LineWidth {get;set;}=2;
    [Category("Graph")] public bool Fill {get;set;}
    [Category("Graph")] public bool Grid {get;set;}=true;
    [Category("Appearance"),Limits(0,5)] public int Precision {get;set;}=1;
    [Category("Appearance"),DisplayName("Text only"),Description("Right-click for settings.")] public bool TextOnly {get;set;}
    [Category("Widget")] public bool Borderless {get;set;}
    [Category("Widget")] public bool Transparent {get;set;}
    [Category("Widget"),DisplayName("Always on top")] public bool Topmost {get;set;}=true;
    [Category("Overlay"),DisplayName("Display"),TypeConverter(typeof(DisplayChoices))]
    public string OverlayDisplay {get;set;}="Primary";
    [Category("Overlay"),DisplayName("Corner")]
    public OverlayCorner OverlayCorner {get;set;}=OverlayCorner.TopRight;
    [Category("Overlay"),DisplayName("Horizontal inset"),Limits(0,32768),Description("Pixels from the chosen side of the display.")]
    public int OverlayX {get;set;}=16;
    [Category("Overlay"),DisplayName("Vertical inset"),Limits(0,32768),Description("Pixels from the top or bottom of the display.")]
    public int OverlayY {get;set;}=16;
    [Category("Overlay"),DisplayName("Opacity (%)"),Limits(20,100),Description("High contrast always uses full opacity.")]
    public int OverlayOpacityPercent {get;set;}=90;
    [Category("Overlay"),DisplayName("Width"),Limits(180,1200),Description("Column width at 100% scale.")]
    public int OverlayWidth {get;set;}=358;
    [Category("Overlay"),DisplayName("Size (%)"),Limits(60,200),Description("Scales the text, rows and width together.")]
    public int OverlayScalePercent {get;set;}=100;
    [Category("Widget"),DisplayName("Click-through"),Description("Use Ctrl+Alt+F10 to recover mouse input. Resets when the monitor restarts."),System.Text.Json.Serialization.JsonIgnore] public bool ClickThrough {get;set;}
    [Browsable(false)] public Dictionary<string,string> Labels {get;set;}=[];
    [Browsable(false)] public Dictionary<string,string> Colours {get;set;}=[];
    [Category("Tray"),DisplayName("Tooltip readings"),Limits(1,5)] public int TooltipReadings {get;set;}=3;
    [Category("Recording"),DisplayName("Record CSV"),Description("Record to the MonitorLogs folder under Forge settings. Rotates daily or at 8 MiB.")]
    public bool Csv {get;set;}
    [Category("Recording"),DisplayName("Interval (seconds)"),Limits(1,3600)] public int LogSeconds {get;set;}=5;
    [Category("Alerts"),DisplayName("Temperature (°C)"),Limits(0,150),Description("Zero disables temperature alerts. Always in Celsius.")]
    public int TemperatureC {get;set;}
    [Category("Alerts"),DisplayName("Utilisation (%)"),Limits(0,100),Description("Zero disables CPU, RAM and GPU utilisation alerts.")]
    public int UtilisationPercent {get;set;}
    [Category("Alerts"),DisplayName("Cooldown (seconds)"),Limits(10,86400)] public int CooldownSeconds {get;set;}=120;
    [Category("Alerts"),Limits(1,20)] public int Hysteresis {get;set;}=3;
    [Browsable(false)] public string[] Selected {get;set;}=[];
    internal Options Copy()
    {
        var copy=(Options)MemberwiseClone();
        copy.Labels=new(Labels);
        copy.Colours=new(Colours);
        copy.Selected=[..Selected];
        return copy;
    }
    public void Validate()
    {
        foreach(PropertyDescriptor property in TypeDescriptor.GetProperties(this))
            if(property.Attributes[typeof(LimitsAttribute)] is LimitsAttribute limits)
                property.SetValue(this,Math.Clamp((int)property.GetValue(this)!,limits.Min,limits.Max));
        if(!Enum.IsDefined(OverlayCorner))OverlayCorner=OverlayCorner.TopRight;
        if(string.IsNullOrWhiteSpace(OverlayDisplay)||OverlayDisplay.Length>128)OverlayDisplay="Primary";
        static bool Hex(string? colour)=>colour?.Length==6 && colour.All(char.IsAsciiHexDigit);
        if(!Hex(GraphColour))GraphColour="";
        if(!Hex(GraphBackground))GraphBackground="";
        Labels=(Labels??[]).Where(p=>p.Value is {Length:>0 and <=64}).ToDictionary();
        Colours=(Colours??[]).Where(p=>Hex(p.Value)).ToDictionary();
        if(!Enum.IsDefined(Startup))Startup=Mode.Dashboard;
        Selected=(Selected??[]).Where(n=>!string.IsNullOrEmpty(n)).Distinct().Take(256).ToArray();
    }
}

public sealed class History
{
    readonly Dictionary<string,Queue<(DateTime Time,double Value)>> points=[];
    public void Add(DateTime time,IEnumerable<Reading> rows,int minutes)
    {
        foreach(var q in points.Values)
            while(q.TryPeek(out var p) && p.Time<time.AddMinutes(-minutes))q.Dequeue();
        foreach(var key in points.Where(p=>p.Value.Count==0).Select(p=>p.Key).ToArray())points.Remove(key);
        foreach(var r in rows)
        {
            if(r.IsCapacity)continue;
            if(!points.TryGetValue(r.Name,out var q))
            {
                if(points.Count>=512)continue;
                points.Add(r.Name,q=[]);
            }
            if(q.Count>=7200)q.Dequeue();
            q.Enqueue((time,r.Value));
        }
    }
    public IReadOnlyCollection<(DateTime Time,double Value)> Get(string name)=>points.TryGetValue(name,out var q)?q:[];
}

public sealed class Threshold
{
    DateTime next;
    bool high;
    public bool Trigger(double value,int limit,DateTime time,Options options)
    {
        if(limit<=0 || value<=limit-options.Hysteresis)high=false;
        if(limit<=0||high||value<limit||time<next)return false;
        high=true;next=time.AddSeconds(options.CooldownSeconds);return true;
    }
}

public sealed class Recorder(string root)
{
    string? path;
    DateTime date,next;
    public void Write(DateTime utc,IEnumerable<Reading> rows,int seconds)
    {
        if(utc<next)return;
        next=utc.AddSeconds(seconds);
        Directory.CreateDirectory(root);
        if(path==null||date!=utc.Date||!File.Exists(path)||new FileInfo(path).Length>=8388608)
        {
            date=utc.Date;
            path=Path.Combine(root,$"sensors-{utc:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.csv");
            using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write);
            using var header=new StreamWriter(stream);
            header.WriteLine("TimeUTC,Sensor,Value,Unit");
        }
        using var writer=new StreamWriter(path,true);
        foreach(var r in rows)
        {
            static string Field(string value)
            {
                var plain=value.Replace('\r',' ').Replace('\n',' ').Replace('\t',' ');
                if(plain.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@')plain="'"+plain;
                return "\""+plain.Replace("\"","\"\"")+"\"";
            }
            writer.WriteLine(FormattableString.Invariant($"{utc:O},{Field(r.Name)},{r.Value:R},{Field(r.Unit)}"));
        }
    }
}

internal static class ExternalSensors
{
    public static bool Append(List<Reading> rows)
    {
        // Only connect to a local, already registered provider.
        object? locator=null,service=null,result=null;
        try
        {
            locator=Activator.CreateInstance(Type.GetTypeFromProgID("WbemScripting.SWbemLocator",true)!)!;
            service=((dynamic)locator).ConnectServer(".",@"root\LibreHardwareMonitor");
            result=((dynamic)service).ExecQuery("SELECT Name, Identifier, SensorType, Value FROM Sensor");
            var count=rows.Count;
            foreach(dynamic item in (dynamic)result)
            {
                try
                {
                    string unit=(string)item.SensorType switch {
                        "Temperature"=>"°C","Voltage"=>"V","Clock"=>"MHz","Power"=>"W","Fan"=>"RPM","Load"=>"%",_=>""};
                    if(unit!="" && item.Value is not null)
                    {
                        double value=Convert.ToDouble(item.Value,CultureInfo.InvariantCulture);
                        if(double.IsFinite(value))rows.Add(new($"LHM · {item.Name} ({item.Identifier})",value,unit));
                    }
                    if(rows.Count>=512)break;
                }
                finally {Marshal.ReleaseComObject(item);}
            }
            return rows.Count>count;
        }
        catch {return false;}
        finally
        {
            foreach(var obj in new[]{result,service,locator})if(obj!=null && Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);
        }
    }
}

public sealed record Sample(DateTime Time,Reading[] Rows,string Status);

public sealed class Engine : IDisposable
{
    readonly CancellationTokenSource stop=new();
    readonly Task worker;
    readonly AutoResetEvent changed=new(false);
    volatile Options options;
    public void Configure(Options value){options=value;changed.Set();}
    public Engine(Options preferences,string folder,Action<Sample> publish)
        :this(preferences,folder,publish,null) { }

    internal Engine(Options preferences,string folder,Action<Sample> publish,Func<List<Reading>>? sample)
    {
        options=preferences;
        worker=Task.Factory.StartNew(()=>
        {
            var log=new Recorder(Path.Combine(folder,"MonitorLogs"));
            using var sensors=OpenSensors(sample);
            static Sensors? OpenSensors(Func<List<Reading>>? source)
            {
                if(source!=null)return null;
                try {return new Sensors();}
                catch(Exception e) when(e is UnauthorizedAccessException or DllNotFoundException or EntryPointNotFoundException or IOException)
                {return null;}
            }
            if(stop.Token.WaitHandle.WaitOne(350))return;
            WaitHandle[] signals=[stop.Token.WaitHandle,changed];
            while(!stop.IsCancellationRequested)
            {
                var start=Environment.TickCount64;
                var p=options;
                var now=DateTime.UtcNow;
                string status="Windows sensors";
                List<Reading> rows=[];
                try
                {
                    rows=sample?.Invoke()??sensors?.Read()??[];
                    if(rows.Count==0)status="Windows counters unavailable";
                    if(p.ReadLibreHardwareMonitor)status+=ExternalSensors.Append(rows)?" + LibreHardwareMonitor":" · LHM unavailable or access denied";
                    if(p.Csv)
                    {
                        try {log.Write(now,rows,p.LogSeconds);status+=" · Recording CSV";}
                        catch {status+=" · Cannot write CSV";}
                    }
                }
                catch {status="Some counters are unavailable or access was denied.";}
                publish(new(now,rows.ToArray(),status));
                if(WaitHandle.WaitAny(signals,(int)Math.Clamp(p.IntervalMs-(Environment.TickCount64-start),100,60000))==0)break;
            }
        },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
    }

    public void Dispose()
    {
        stop.Cancel();
        if(worker.Wait(2000)){stop.Dispose();changed.Dispose();}
    }
}
