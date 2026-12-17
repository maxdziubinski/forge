using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using Forge;

[assembly: System.Runtime.InteropServices.DefaultDllImportSearchPaths(
    System.Runtime.InteropServices.DllImportSearchPath.System32)]

internal static class Program
{
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern int MessageBox(IntPtr owner,string text,string title,uint type);

#if MONITOR
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static int RunMonitor(Launch launch)=>Forge.Monitor.Entry.Run(launch);
#endif
#if SHELL
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static int RunShell(Tool[] tools,Launch launch)=>Forge.Desktop.Start(tools,launch);
#endif

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            var assembly=Assembly.GetExecutingAssembly();
            var tools=assembly.GetManifestResourceNames().Where(n=>n.EndsWith(".json",StringComparison.Ordinal))
                .OrderBy(n=>n).SelectMany(n=>{
                    using var stream=assembly.GetManifestResourceStream(n)!;
                    return JsonSerializer.Deserialize<Tool[]>(stream)!.Select(t=>t with {Module=n.Split('.')[0]});
                }).ToArray();
            var launch=Launch.Parse(args.Where(a=>a!="--reset-theme").ToArray(),tools);
            if(args.Contains("--reset-theme")){
                var path=Path.Combine(Settings.For(launch.Portable).Root,"appearance.json");
                if(File.Exists(path))File.Move(path,path+"."+Guid.NewGuid().ToString("N")+".bak");
            }
#if MONITOR
            if(launch.Module=="Monitor") return RunMonitor(launch);
#endif
#if SHELL
            return RunShell(tools,launch);
#else
            return 2;
#endif
        }
        catch (ArgumentException) { MessageBox(0,"Unknown launch option or tool unavailable in this edition.","Forge",48); return 2; }
        catch (Exception) { MessageBox(0,"Forge could not start. Check that the complete edition was extracted.", "Forge",16); return 1; }
    }
}
