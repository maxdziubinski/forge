using System.Text.Json;
using System.Xml.Linq;
using Forge.Network;
using Forge.Look;
using Forge.Monitor;
using Forge.Developer;
using Forge.Files;
using Forge.Hardware;
using Forge.Inventory;

namespace Forge.Tests;

public class NetworkTests
{
    [Theory]
    [InlineData("192.168.2.5/24","192.168.2.255")]
    [InlineData("192.168.2.5/255.255.255.0","192.168.2.0/24")]
    [InlineData("10.1.2.3/31","2 total, 2 in range")]
    [InlineData("10.1.2.3/32","1 total, 1 in range")]
    [InlineData("10.1.2.3/0","4294967296 total")]
    [InlineData("2001:db8::a/64","2001:db8::/64")]
    [InlineData("2001:db8::1/128","1 total, 1 in range")]
    [InlineData("::/0","340282366920938463463374607431768211456 total")]
    public void Cidr(string input,string expected)=>Assert.Contains(expected,Subnets.Calculate(input));
    [Fact]
    public void StandaloneDashboardShortcut()
    {
        var tools = new[] { new Forge.Tool("monitor", "Hardware monitor", "chart", "", "", "Monitor") };
        Assert.Equal("dashboard", Forge.Launch.Parse(["--dashboard"],tools).Mode);
        Assert.Throws<ArgumentException>(() => Forge.Launch.Parse(["--dashboard"], [tools[0] with { Module="Crypto" }]));
    }

    [Fact] public void Plans()
    {
        Assert.Contains("10.0.0.128/26",Subnets.Calculate("10.0.0.1/24\n50,120","VLSM"));
        Assert.Contains("2001:db8:0:0:8000::/65",Subnets.Calculate("2001:db8::/64\n65","Split"));
        Assert.Throws<UserError>(()=>Subnets.Calculate("10.0.0.1/255.0.255.0"));
        Assert.Throws<UserError>(()=>Subnets.Calculate("10.0.0.1/30\n100","VLSM"));
    }
}

public class DeveloperTests
{
    [Fact] public void RejectUnsafeInput()
    {
        Assert.ThrowsAny<JsonException>(()=>Transform.Run("Validate JSON","{oops}"));
        Assert.ThrowsAny<JsonException>(()=>Transform.Run("Validate JSON","{\"a\":1,\"a\":2}"));
        Assert.ThrowsAny<System.Xml.XmlException>(()=>Transform.Run("Validate XML","<!DOCTYPE a><a/>"));
        Assert.Equal("{}",Transform.Run("Minify JSON","{ }"));
        Assert.Equal("abc",Transform.Run("Unique lines","abc\nabc"));
        var json=Transform.Run("CSV to JSON","a,b\n\"x,y\",λ");
        Assert.Contains("\"x,y\",\"λ\"",Transform.Run("JSON to CSV",json));
        Assert.Contains("Length 1",Transform.Run("Matches","\\d\na3"));
    }
    [Fact] public void Inspection()
    {
        Assert.Contains("UNVERIFIED",CryptoToolkit.Desktop.Inspection.Decode(true,"e30.e30."));
        Assert.Throws<UserError>(()=>CryptoToolkit.Desktop.Inspection.Decode(true,"x"));
    }
}

public class FileTests
{
    [Fact] public void SyntheticFiles()
    {
        var temp=Directory.CreateTempSubdirectory();
        try
        {
            var a=Path.Combine(temp.FullName,"data.bin");
            var b=a+".copy";
            File.WriteAllBytes(a,new byte[3145729]);File.Copy(a,b);
            var progress=new Progress<string>();
            string Run(string op,string path)=>FileJobs.Run(op,path,default,progress);
            Assert.Contains(b,Run("Verified duplicates",temp.FullName));
            Assert.Contains("Created",Run("Split",a+"\n1"));
            Assert.Throws<UserError>(()=>Run("Split",a));
            Run("Join",a+".parts");
            Assert.Equal(Run("SHA-256",a),Run("SHA-256",a+".parts.joined"));
            Assert.Throws<IOException>(()=>Run("Join",a+".parts"));
            File.WriteAllText(Path.Combine(a+".parts","000001.bin"),"damaged");
            Assert.Throws<UserError>(()=>Run("Join",a+".parts"));
            Assert.Throws<OperationCanceledException>(()=>FileJobs.Run("Split",a,new(true),progress));
            Assert.Equal(3145729,new FileInfo(a).Length);
        }
        finally {temp.Delete(true);}
    }
}

public class MonitorTests
{
    static bool Live=>Environment.GetEnvironmentVariable("FORGE_TEST_LIVE_INVENTORY")=="1";
    static List<Reading> Fixture()=>[new("RAM utilisation",50,"%"),new("RAM total",8,"GiB"){IsCapacity=true},
        new("Test capacity",2,"GiB"){IsCapacity=true},new("Test used",40,"%")];

    [Fact] public void CapacitiesAreNotTimeSeries()
    {
        var history=new History();
        history.Add(DateTime.UtcNow,[new("Volume capacity",200,"GiB"){IsCapacity=true},new("Volume used",41,"%")],5);
        Assert.Empty(history.Get("Volume capacity"));
        Assert.Single(history.Get("Volume used"));
        using var sensors=Live?new Sensors():null;
        var readings=sensors?.Read()??Fixture();
        Assert.Contains(readings,r=>r.Name=="RAM total" && r.IsCapacity);
        Assert.All(readings.Where(r=>r.Name.EndsWith(" capacity")),r=>Assert.True(r.IsCapacity));
        Assert.All(readings.Where(r=>r.Name.EndsWith(" used")),r=>Assert.False(r.IsCapacity));
    }
    [Fact] public void OverlayPreferences()
    {
        var options=new Options {OverlayWidth=-1,OverlayOpacityPercent=500,OverlayX=-30,OverlayY=int.MaxValue,
            OverlayCorner=(OverlayCorner)99,OverlayScalePercent=1,OverlayDisplay=""};
        options.Validate();
        Assert.Equal((180,100,0,32768,OverlayCorner.TopRight,60,"Primary"),
            (options.OverlayWidth,options.OverlayOpacityPercent,options.OverlayX,options.OverlayY,
             options.OverlayCorner,options.OverlayScalePercent,options.OverlayDisplay));
        Assert.Equal(3,(int)Mode.Tray);
    }
    [Fact] public void BoundedHistory()
    {
        var history=new History();var now=DateTime.UtcNow;
        for(int i=0;i<7500;i++)history.Add(now.AddMilliseconds(i),[new("Synthetic",i,"%")],60);
        Assert.Equal(7200,history.Get("Synthetic").Count);
        history.Add(now.AddHours(2),[],1);
        Assert.Empty(history.Get("Synthetic"));
    }
    [Fact] public void Hysteresis()
    {
        var state=new Threshold();var options=new Options();var now=DateTime.UtcNow;
        Assert.True(state.Trigger(80,80,now,options));
        Assert.False(state.Trigger(79,80,now.AddSeconds(1),options));
        Assert.False(state.Trigger(75,80,now.AddSeconds(2),options));
        Assert.False(state.Trigger(90,80,now.AddSeconds(3),options));
        Assert.True(state.Trigger(82,80,now.AddSeconds(125),options));
    }
    [Fact] public async Task ReopenAndStop()
    {
        for(int i=0;i<2;i++)
        {
            var received=new TaskCompletionSource<Sample>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var engine=new Engine(new Options(),Path.GetTempPath(),s=>received.TrySetResult(s),Live?null:Fixture);
            var sample=await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Contains(sample.Rows,r=>r.Name=="RAM utilisation"&&r.Value is >=0 and <=100);
            Assert.All(sample.Rows,r=>Assert.True(double.IsFinite(r.Value)));
        }
    }
    [Fact] public void ReadOnlySystem()
    {
        if(Live)
        {
            Assert.Contains("Uptime",Forge.Inventory.Inventory.Read("Windows & uptime",default));
            Assert.Contains("••••",Forge.Inventory.Inventory.Read("Environment",default));
        }
        var sample=Forge.Inventory.Inventory.DescribeEnvironment(["OS","TEST_TOKEN"],k=>k=="OS"?"Test":throw new Exception());
        Assert.Contains("TEST_TOKEN = ••••",sample);
        Assert.Contains("OS = Test",sample);
        Assert.Throws<OperationCanceledException>(()=>Forge.Inventory.Inventory.Read("Services",new(true)));
    }
}

public class ArchitectureTests
{
    static string Root=>Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
    [Fact] public void GraphAndCatalogue()
    {
        var src=Path.Combine(Root,"src");
        var tools=new List<Tool>();
        foreach(var folder in Directory.GetDirectories(src))
        {
            var name=Path.GetFileName(folder);
            if(name=="Host")continue;
            var project=XDocument.Load(Path.Combine(folder,name+".csproj"));
            string[] allowed=name switch {
                "Core" or "CryptoToolkit.Core" or "Telemetry"=>[],
                "Appearance"=>["Core"],"UI"=>["Appearance"],"Monitor"=>["Appearance","Telemetry"],
                "CryptoToolkit"=>["UI","CryptoToolkit.Core"],"System"=>["UI","Telemetry"],_=>["UI"]};
            foreach(var edge in project.Descendants("ProjectReference"))
                Assert.Contains(Path.GetFileNameWithoutExtension(edge.Attribute("Include")!.Value),allowed);
            string[] packages=name switch {
                "Developer"=>["Markdig","YamlDotNet","ZXing.Net","Cronos","Microsoft.SqlServer.TransactSql.ScriptDom"], "Files"=>["PdfPig"],
                "CryptoToolkit.Core"=>["BouncyCastle.Cryptography","System.IO.Hashing"], _=>[]};
            foreach(var package in project.Descendants("PackageReference"))
                Assert.Contains(package.Attribute("Include")!.Value,packages);
            var path=Path.Combine(folder,"tools.json");
            if(!File.Exists(path))continue;
            tools.AddRange(JsonSerializer.Deserialize<Tool[]>(File.ReadAllText(path))!.Select(t=>t with {Module=name=="CryptoToolkit"?"Crypto":name}));
        }
        Assert.Equal(6,tools.Select(t=>t.Module).Distinct().Count());
        Assert.Equal(tools.Count,tools.Select(t=>t.Id).Distinct().Count());
        var catalog=tools.ToArray();
        foreach(var t in catalog)
        {
            Assert.Equal(t.Module,Launch.Parse(["--tool",t.Id],catalog).Module);
            Assert.Equal(t.Module,Launch.Parse(["--"+t.Module.ToLowerInvariant()],catalog).Module);
        }
        Assert.Throws<ArgumentException>(()=>Launch.Parse(["--network"],catalog.Where(t=>t.Module=="Crypto").ToArray()));
        Assert.Throws<ArgumentException>(()=>Launch.Parse(["--tool","missing"],catalog));
        Assert.Equal("tray",Launch.Parse(["--monitor","--tray"],catalog).Mode);
        Assert.Equal("compact",Launch.Parse(["--monitor","--compact"],catalog).Mode);
        Assert.Equal("overlay",Launch.Parse(["--monitor","--overlay"],catalog).Mode);
        Assert.Equal("overlay",Launch.Parse(["--overlay"],catalog.Where(t=>t.Module=="Monitor").ToArray()).Mode);
        Assert.Throws<ArgumentException>(()=>Launch.Parse(["--crypto","--overlay"],catalog));
    }

    [Fact] public void SettingsIsolation()
    {
        var dir=Directory.CreateTempSubdirectory();
        try
        {
            var settings=new Settings(dir.FullName);
            Assert.True(settings.Save("monitor",new Options {IntervalMs=1300}));
            Assert.True(settings.Save("appearance",new Library {Overrides={{"Crypto",Theme.Preset(Style.Technical)}}}));
            Assert.Equal(Style.Technical,Library.Read(settings).For("Crypto").Style);
            Assert.Equal(Style.Modern,Library.Read(settings).For("Monitor").Style);
            File.WriteAllText(Path.Combine(dir.FullName,"appearance.json"),"{\"Version\":99}");
            Assert.False(settings.Save("appearance",new Library()));
            Assert.Equal(1300,settings.Load<Options>("monitor").IntervalMs);
            File.WriteAllText(Path.Combine(dir.FullName,"appearance.json"),"{");
            Assert.Equal(Style.Modern,Library.Read(settings).Global.Style);
        }
        finally{dir.Delete(true);}
    }
    [Fact] public void ThemeValidation()
    {
        foreach(var style in Enum.GetValues<Style>())
            foreach(var scheme in Enum.GetValues<Scheme>())
            {
                var theme=Theme.Preset(style) with {Scheme=scheme};
                Assert.Equal(theme,Library.Import(Library.Export(theme)));
                var p=new Palette(theme);
                Assert.True(Palette.Contrast(p["Text"],p["Canvas"])>=4.5);
            }
        foreach(var invalid in new[]{"{\"Version\":2,\"Theme\":{}}","{\"Version\":1,\"Theme\":{\"FontSize\":500}}",
            "{\"Version\":1,\"Theme\":{\"Text\":\"file://bad\"}}","{\"Version\":1,\"Theme\":{\"$type\":\"Bad\"}}"})
            Assert.ThrowsAny<Exception>(()=>Library.Import(invalid));
    }
}
