using System.Runtime.InteropServices;

namespace Forge.Hardware;

// Windows SDK dxgi.h and d3dkmthk.h. No control, power or clock setters.
internal sealed unsafe class GraphicsAdapters : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct Description
    {
        public fixed char Name[128];
        public uint Vendor, Device, Subsystem, Revision;
        public nuint Dedicated, System, Shared;
        public long Luid;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Adapter { public long Luid; public uint Handle; }
    [StructLayout(LayoutKind.Sequential)]
    struct Query { public uint Handle,Kind; public void* Data; public uint Size; }
    [StructLayout(LayoutKind.Sequential)]
    struct AdapterData
    {
        public uint Index;
        public ulong Frequency,Max,Overclock,Bandwidth,Pcie;
        public uint Fan,Power,Temperature;
        public byte State;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct NodeData
    {
        public uint Node,Index;
        public ulong Frequency,Max,Overclock;
        public uint Voltage,MaxVoltage,VoltageOC;
        public ulong Latency;
    }
    [DllImport("dxgi.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern int CreateDXGIFactory(in Guid id,out nint factory);
    [DllImport("gdi32.dll")] static extern int D3DKMTOpenAdapterFromLuid(ref Adapter adapter);
    [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(in uint handle);
    [DllImport("gdi32.dll")] static extern int D3DKMTQueryAdapterInfo(in Query query);
    readonly List<(string Title,string Id,double Capacity,uint Handle)> devices=[];

    public GraphicsAdapters()
    {
        Guid guid=new("7b7166ec-21c7-44ae-b21a-c9ae321ae369");
        if(CreateDXGIFactory(guid,out var factory)!=0) return;
        try
        {
            // IDXGIFactory::EnumAdapters and IDXGIAdapter::GetDesc follow IDXGIObject.
            var enumerate=(delegate* unmanaged[Stdcall]<nint,uint,nint*,int>)(*(nint**)factory)[7];
            for(uint i=0;i<32;i++)
            {
                nint ptr=0;
                if(enumerate(factory,i,&ptr)!=0)break;
                try
                {
                    var describe=(delegate* unmanaged[Stdcall]<nint,Description*,int>)(*(nint**)ptr)[8];
                    Description desc=default;
                    if(describe(ptr,&desc)!=0 || desc.Vendor==0x1414)continue;
                    var adapter=new Adapter { Luid=desc.Luid };
                    if(D3DKMTOpenAdapterFromLuid(ref adapter)!=0)adapter.Handle=0;
                    var luid=$"luid_0x{(uint)(desc.Luid>>32):x8}_0x{(uint)desc.Luid:x8}";
                    desc.Name[127]='\0';
                    devices.Add(($"GPU {i} · {new string(desc.Name)}",luid,desc.Dedicated/1073741824d,adapter.Handle));
                }
                finally {Marshal.Release(ptr);}
            }
        }
        finally {Marshal.Release(factory);}
    }

    public void Sample(List<Reading> rows,List<(string Instance,double Value)> engines,List<(string Instance,double Value)> memory)
    {
        foreach(var (title,id,capacity,handle) in devices)
        {
            void Add(string label,double value,string unit)=>rows.Add(new(title+" / "+label,value,unit));
            var loads=engines.Where(p=>p.Instance.Contains(id,StringComparison.OrdinalIgnoreCase))
                .GroupBy(p=>p.Instance[p.Instance.IndexOf("luid_",StringComparison.OrdinalIgnoreCase)..])
                .Select(g=>g.Sum(p=>p.Value)).ToArray();
            if(loads.Length>0)Add("Busiest engine",Math.Min(100,loads.Max()),"%");
            if(capacity>0)rows.Add(new(title+" / Dedicated capacity",capacity,"GiB"){IsCapacity=true});
            foreach(var mem in memory.Where(p=>p.Instance.Contains(id,StringComparison.OrdinalIgnoreCase)).Take(1))
            {
                var used=mem.Value/1073741824d;
                Add("Dedicated usage",used,"GiB");
                if(capacity>=used && capacity>0)Add("Dedicated remaining",capacity-used,"GiB");
            }
            if(handle==0)continue;
            AdapterData a=default;
            if(D3DKMTQueryAdapterInfo(new Query {Handle=handle,Kind=62,Data=&a,Size=(uint)sizeof(AdapterData)})==0)
            {
                if(a.Temperature is >0 and <1600)Add("Temperature",a.Temperature/10d,"°C");
                if(a.Fan is >0 and <30000)Add("Fan",a.Fan,"RPM");
                if(a.Frequency is >0 and <50000000000)Add("Memory clock",a.Frequency/1e6,"MHz");
                if(a.Power is >0 and <5000)Add("Relative power",a.Power/10d,"%");
            }
            NodeData n=default;
            if(D3DKMTQueryAdapterInfo(new Query {Handle=handle,Kind=61,Data=&n,Size=(uint)sizeof(NodeData)})==0)
            {
                if(n.Frequency is >0 and <10000000000)Add("Engine 0 clock",n.Frequency/1e6,"MHz");
                if(n.Voltage is >0 and <3000)Add("Engine 0 voltage",n.Voltage,"mV");
            }
        }
    }

    public void Dispose()
    {
        foreach(var d in devices)if(d.Handle!=0)D3DKMTCloseAdapter(d.Handle);
        devices.Clear();
    }
}
