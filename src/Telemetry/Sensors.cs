using System.Runtime.InteropServices;

[assembly: System.Runtime.InteropServices.DefaultDllImportSearchPaths(
    System.Runtime.InteropServices.DllImportSearchPath.System32)]

namespace Forge.Hardware;

public record Reading(string Name,double Value,string Unit)
{
    public bool IsCapacity {get;init;}
    public double Convert(bool fahrenheit)=>Unit=="°C" && fahrenheit?Value*1.8+32:Value;
    public string Format(bool fahrenheit=false)=>$"{Convert(fahrenheit):0.##} {(Unit=="°C" && fahrenheit?"°F":Unit)}";
}

public sealed class Sensors : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct Memory
    {
        public uint Size,Load;
        public ulong Total,Available,PageTotal,PageAvailable,Virtual,VirtualAvailable,Extended;
    }
    [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx(ref Memory data);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern int PdhOpenQuery(string? source,nint data,out nint handle);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern int PdhAddEnglishCounter(nint query,string path,nint data,out nint counter);
    [DllImport("pdh.dll")] static extern int PdhCollectQueryData(nint query);
    [DllImport("pdh.dll")] static extern int PdhCloseQuery(nint query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern int PdhGetFormattedCounterArray(nint counter,uint format,ref uint bytes,out uint count,nint buffer);
    [StructLayout(LayoutKind.Sequential)]
    struct Item {public nint Name;public uint Status;public double Value;}
    nint query;
    readonly Dictionary<string,nint> counters=[];
    readonly GraphicsAdapters? graphics;
    nint scratch;
    uint capacity;
    readonly DriveInfo[] disks=DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed).ToArray();

    public Sensors()
    {
        try { graphics=new GraphicsAdapters(); }
        catch(Exception e) when(e is DllNotFoundException or EntryPointNotFoundException or UnauthorizedAccessException) { }
        if(PdhOpenQuery(null,0,out query)!=0)return;
        void Add(string id,string path)
        {
            if(PdhAddEnglishCounter(query,path,0,out var handle)==0) counters.Add(id,handle);
        }
        Add("cpu",@"\Processor Information(*)\% Processor Time");
        Add("clock",@"\Processor Information(*)\Processor Frequency");
        Add("page",@"\Paging File(*)\% Usage");
        Add("commit",@"\Memory\Committed Bytes");
        Add("read",@"\PhysicalDisk(*)\Disk Read Bytes/sec");
        Add("write",@"\PhysicalDisk(*)\Disk Write Bytes/sec");
        Add("gpu",@"\GPU Engine(*)\Utilization Percentage");
        Add("vram",@"\GPU Adapter Memory(*)\Dedicated Usage");
        PdhCollectQueryData(query);
        firstTick=Environment.TickCount64;
    }
    readonly long firstTick;

    unsafe List<(string Instance,double Value)> Values(string id)
    {
        List<(string,double)> values=[];
        if(!counters.TryGetValue(id,out var counter))return values;
        uint bytes=0;
        const uint format=0x200;
        PdhGetFormattedCounterArray(counter,format,ref bytes,out _,0);
        if(bytes==0 || bytes>8388608)return values;
        if(capacity<bytes)
        {
            var size=bytes+8192;
            scratch=scratch==0?Marshal.AllocHGlobal((int)size):Marshal.ReAllocHGlobal(scratch,(nint)size);
            capacity=size;
        }
        bytes=capacity;
        {
            if(PdhGetFormattedCounterArray(counter,format,ref bytes,out var count,scratch)!=0)return values;
            if(bytes>capacity || count>bytes/sizeof(Item))return values;
            for(var i=0;i<count;i++)
            {
                var item=((Item*)scratch)[i];
                if(item.Status>1 || !double.IsFinite(item.Value) || item.Value<0)continue;
                var remaining=(byte*)scratch+bytes-(byte*)item.Name;
                if(remaining<=0||remaining>bytes)continue;
                var buffer=new ReadOnlySpan<char>((char*)item.Name,(int)(remaining/2));
                int end=buffer.IndexOf('\0');
                if(end<0)continue;
                var path=buffer[..end];
                if(id=="gpu" && item.Value==0)
                {
                    var start=path.IndexOf("luid_",StringComparison.OrdinalIgnoreCase);
                    if(start<0 || path.Length<start+26)continue;
                    var device=path.Slice(start,26);
                    var found=false;
                    foreach(var pair in values)
                        if(pair.Item1.AsSpan().Contains(device,StringComparison.OrdinalIgnoreCase)){found=true;break;}
                    if(found)continue;
                }
                values.Add((path.ToString(),item.Value));
            }
        }
        
        return values;
    }

    public List<Reading> Read()
    {
        List<Reading> rows=[];
        const double gib=1073741824;
        Memory mem=new(){Size=(uint)Marshal.SizeOf<Memory>()};
        if(GlobalMemoryStatusEx(ref mem) && mem.Total>0)
        {
            rows.Add(new("RAM utilisation",100d*(mem.Total-mem.Available)/mem.Total,"%"));
            rows.Add(new("RAM used",(mem.Total-mem.Available)/gib,"GiB"));
            rows.Add(new("RAM available",mem.Available/gib,"GiB"));
            rows.Add(new("RAM total",mem.Total/gib,"GiB"){IsCapacity=true});
        }
        if(query!=0 && Environment.TickCount64-firstTick>=300 && PdhCollectQueryData(query)==0)
        {
            foreach(var (instance,v) in Values("cpu"))
                if(instance=="_Total")rows.Insert(0,new("CPU utilisation",v,"%"));
                else if(!instance.Contains("_Total"))rows.Add(new("CPU thread "+instance,v,"%"));
            foreach(var (instance,v) in Values("clock"))
                if(!instance.Contains("_Total") && v>0)rows.Add(new("CPU reported clock "+instance,v,"MHz"));
            foreach(var (instance,v) in Values("page"))
                if(instance=="_Total")rows.Add(new("Page file usage",v,"%"));
            foreach(var (_,v) in Values("commit"))rows.Add(new("Committed memory",v/gib,"GiB"));
            foreach(var id in new[]{"read","write"})
                foreach(var (instance,v) in Values(id))
                    rows.Add(new("Disk "+(instance=="_Total"?"total":instance)+" "+id,v/1048576,"MiB/s"));
            graphics?.Sample(rows,Values("gpu"),Values("vram"));
        }
        foreach(var d in disks)
            try
            {
                var total=d.TotalSize;
                if(total<=0)continue;
                rows.Add(new(d.Name+" capacity",total/gib,"GiB"){IsCapacity=true});
                rows.Add(new(d.Name+" used",100d*(total-d.TotalFreeSpace)/total,"%"));
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException) {}
        return rows;
    }

    public void Dispose()
    {
        if(query!=0)PdhCloseQuery(query);
        query=0;graphics?.Dispose();
        Marshal.FreeHGlobal(scratch);scratch=0;capacity=0;
    }
}
