using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Forge.Hardware;

[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("Forge.Tests")]

namespace Forge.Inventory;

public sealed class Module:IModule
{
    public FrameworkElement Create(Tool t,Settings s)
    {
        if(t.Id=="live-metrics")return new Live();
        string[] commands=t.Id=="system-info"?["Windows & uptime","Processors","Graphics","Memory","Board & BIOS","Storage","Storage health","Battery"]:
            ["Processes","Services","Startup commands","Installed software","Environment"];
        return new Workbench(t,commands,(op,_,token,_)=>Inventory.Read(op,token),
            "Some devices and providers require additional privileges. Environment values are masked except for selected Windows defaults.",
            snapshot:true,settings:s);
    }
}

public static class Inventory
{
    internal static string DescribeEnvironment(IEnumerable<string> names,Func<string,string?> read)
    {
        string[] allow=["OS","PROCESSOR_ARCHITECTURE","NUMBER_OF_PROCESSORS","SystemDrive","SystemRoot","windir"];
        return string.Join("\n",names.Order().Select(k=>$"{k} = {(allow.Contains(k)?read(k):"••••")}"));
    }

    public static string Read(string op,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        string Query(string table,string fields,string ns=@"root\cimv2")
        {
            object? locator=null,service=null,records=null;
            try
            {
                locator=Activator.CreateInstance(Type.GetTypeFromProgID("WbemScripting.SWbemLocator",true)!)!;
                service=((dynamic)locator).ConnectServer(".",ns);
                records=((dynamic)service).ExecQuery($"SELECT {fields} FROM {table}");
                var output=new List<string>();
                foreach(dynamic row in (dynamic)records)
                {
                    try
                    {
                        token.ThrowIfCancellationRequested();
                        foreach(var field in fields.Split(','))
                        {
                            dynamic property=row.Properties_.Item(field);
                            try{output.Add($"{field,-27} {property.Value??"Unavailable"}");}
                            finally{Marshal.ReleaseComObject(property);}
                        }
                        output.Add("");
                    }
                    finally{Marshal.ReleaseComObject(row);}
                }
                return output.Count>0?string.Join("\n",output):"No records reported by Windows.";
            }
            catch(COMException){return "Provider unavailable or access denied.";}
            finally
            {
                foreach(var obj in new[]{records,service,locator})
                    if(obj!=null && Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);
            }
        }

        switch(op)
        {
            case "Windows & uptime":return RuntimeInformation.OSDescription+"\n"+RuntimeInformation.OSArchitecture+
                "\nUptime   "+TimeSpan.FromMilliseconds(Environment.TickCount64).ToString(@"d\.hh\:mm\:ss")+"\n"+Query("Win32_OperatingSystem","Caption,BuildNumber,OSArchitecture");
            case "Processors":return Query("Win32_Processor","Name,NumberOfCores,NumberOfLogicalProcessors,MaxClockSpeed");
            case "Graphics":return Query("Win32_VideoController","Name,DriverVersion,VideoProcessor,CurrentHorizontalResolution,CurrentVerticalResolution");
            case "Memory":return Query("Win32_PhysicalMemory","DeviceLocator,Manufacturer,Capacity,ConfiguredClockSpeed,Speed");
            case "Board & BIOS":return Query("Win32_BaseBoard","Manufacturer,Product,Version")+"\n"+Query("Win32_BIOS","Manufacturer,SMBIOSBIOSVersion,ReleaseDate");
            case "Storage":return Query("Win32_DiskDrive","Model,Size,InterfaceType,Status");
            case "Storage health":return "HealthStatus   0 Healthy   1 Warning   2 Unhealthy   5 Unknown\n\n"+Query("MSFT_PhysicalDisk","FriendlyName,HealthStatus,Size",@"root\Microsoft\Windows\Storage");
            case "Battery":return Query("Win32_Battery","Name,EstimatedChargeRemaining,EstimatedRunTime,BatteryStatus");
            case "Services":return Query("Win32_Service","DisplayName,Name,State,StartMode");
            case "Startup commands":return Query("Win32_StartupCommand","Name,Location");
            case "Environment":
                return DescribeEnvironment(Environment.GetEnvironmentVariables().Keys.Cast<string>(),Environment.GetEnvironmentVariable);
            case "Processes":
                var processes=Process.GetProcesses();
                try
                {
                    var lines=new List<string>();
                    foreach(var p in processes)
                    {
                        token.ThrowIfCancellationRequested();
                        try {lines.Add($"{p.ProcessName,-40} {p.Id,7}    {p.WorkingSet64/1048576d,9:N1} MiB");}
                        catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
                    }
                    return "Process                                         PID    Working set\n"+string.Join("\n",lines.Order());
                }
                finally {foreach(var p in processes)p.Dispose();}
            default:
                var software=new SortedSet<string>();
                foreach(var hive in new[]{Registry.CurrentUser,Registry.LocalMachine})
                    foreach(var branch in new[]{@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"})
                    {
                        using var key=hive.OpenSubKey(branch);
                        foreach(var name in key?.GetSubKeyNames()??[])
                        {
                            token.ThrowIfCancellationRequested();
                            using var app=key!.OpenSubKey(name);
                            if(app?.GetValue("DisplayName") is string label)software.Add(label+"   "+app.GetValue("DisplayVersion"));
                        }
                    }
                return string.Join("\n",software);
        }
    }
}

sealed class Live:ScrollViewer
{
    readonly TextBlock text=new(){Margin=new(25),FontFamily=Ui.Mono};
    CancellationTokenSource? stop;
    public Live()
    {
        Content=text;
        Loaded+=async (_,_)=>{
            using var source=new CancellationTokenSource();
            stop=source;
            try
            {
                text.Text="Reading local counters…";
                using var sensors=await Task.Run(()=>new Sensors(),source.Token);
                while(true)
                {
                    await Task.Delay(1000,source.Token);
                    var rows=await Task.Run(sensors.Read,source.Token);
                    source.Token.ThrowIfCancellationRequested();
                    text.Text=string.Join("\n",rows.Where(r=>r.Name.StartsWith("GPU ")||r.Name.StartsWith("RAM ")||r.Name=="CPU utilisation")
                        .Select(r=>$"{r.Name,-60} {r.Format(),15}"));
                }
            }
            catch(OperationCanceledException){}
            catch{ text.Text="Local counters unavailable."; }
            finally {if(stop==source)stop=null;}
        };
        Unloaded+=(_,_)=>stop?.Cancel();
    }
}
