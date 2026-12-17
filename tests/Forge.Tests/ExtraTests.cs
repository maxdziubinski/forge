using Forge.Files;
using Forge.Developer;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Writer;

namespace Forge.Tests;

public class ExtraTests
{
    [Fact] public void FailedPublicationPreservesFiles()
    {
        var dir=Directory.CreateTempSubdirectory();
        try
        {
            var original=Path.Combine(dir.FullName,"original.txt");
            File.WriteAllText(original,"keep");
            Assert.Throws<IOException>(()=>FileOutput.Publish(original,true,s=>{
                s.WriteByte(42);
                throw new IOException();
            }));
            Assert.Throws<IOException>(()=>FileOutput.Publish(original,false,s=>s.WriteByte(42)));
            Assert.Equal("keep",File.ReadAllText(original));
            Assert.Single(dir.GetFiles());
            Assert.Throws<OperationCanceledException>(()=>Media.Image("PNG copy",original,new(true)));
            Assert.ThrowsAny<Exception>(()=>Media.Image("JPEG copy",original,default));
            Assert.ThrowsAny<Exception>(()=>Media.Pdf("Split pages",original,default,new Progress<string>()));
            Assert.Empty(dir.GetDirectories());
            Assert.Single(dir.GetFiles());
        }
        finally {dir.Delete(true);}
    }

    sealed class CancelAfterFirst(CancellationTokenSource source):IProgress<string>
    {
        public void Report(string _) => source.Cancel();
    }

    [Fact] public void InterruptedSplitAndTruncatedPartList()
    {
        var dir=Directory.CreateTempSubdirectory();
        try
        {
            var path=Path.Combine(dir.FullName,"input");
            File.WriteAllBytes(path,new byte[1048580]);
            using var source=new CancellationTokenSource();
            Assert.Throws<OperationCanceledException>(()=>FileJobs.Run("Split",path+"\n1",source.Token,new CancelAfterFirst(source)));
            Assert.Empty(dir.GetDirectories());
            FileJobs.Run("Split",path+"\n1",default,new Progress<string>());
            var list=Path.Combine(path+".parts","checksums.txt");
            File.WriteAllText(list,File.ReadAllLines(list)[0]);
            Assert.Throws<FormatException>(()=>FileJobs.Run("Join",path+".parts",default,new Progress<string>()));
            Assert.False(File.Exists(path+".parts.joined"));
            Assert.Single(dir.GetFiles());
        }
        finally {dir.Delete(true);}
    }

    [Fact] public void RenameRevalidatesBeforeCommitting()
    {
        var dir=Directory.CreateTempSubdirectory();
        try
        {
            var path=Path.Combine(dir.FullName,"original.txt");
            File.WriteAllText(path,"keep");
            var plan=RenamePlan.Preview(dir.FullName,"copy-");
            File.WriteAllText(Path.Combine(dir.FullName,"copy-original.txt"),"other");
            Assert.Throws<UserError>(()=>plan.Apply(default));
            Assert.Equal("keep",File.ReadAllText(path));
            Assert.Equal(2,dir.GetFiles().Length);
            var record=Path.Combine(dir.FullName,"Forge-rename-test.json");
            File.WriteAllText(record,"[null]");
            Assert.Throws<FormatException>(()=>RenamePlan.Reverse(record));
        }
        finally {dir.Delete(true);}
    }

    [Fact] public void SettingsAndCsvBoundaries()
    {
        var dir=Directory.CreateTempSubdirectory();
        try
        {
            var settings=new Settings(dir.FullName);
            Assert.Empty(settings.Load<Preferences>("shared").Recent);
            Assert.True(settings.Save("shared",new Preferences{Recent=["pgp","passwords"]}));
            Assert.True(settings.Save("shared",new Preferences()));
            foreach(var file in dir.GetFiles())
            {
                using var doc=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(file.FullName));
                Assert.All(doc.RootElement.GetProperty("Value").EnumerateObject(),p=>
                    Assert.Contains(p.Name,new[]{"Theme","Shortcut","Recent","Favourites"}));
            }
            var bad=Path.Combine(dir.FullName,"shared.json");
            File.WriteAllText(bad,"{\"Version\":1,\"Version\":2,\"Value\":{}}");
            Assert.False(settings.Save("shared",new Preferences()));
            Assert.ThrowsAny<Exception>(()=>Look.Library.Import("{\"Version\":1,\"Version\":1,\"Theme\":{}}"));
            Assert.Throws<UserError>(()=>Transform.Run("JSON to CSV","[{\"x\":{}}]"));
            new Monitor.Recorder(dir.FullName).Write(DateTime.UtcNow,[new(" =label\"one\nnext",42,"V")],1);
            var lines=File.ReadAllLines(Assert.Single(dir.GetFiles("*.csv")).FullName);
            Assert.Equal(2,lines.Length);
            Assert.Contains("\"' =label\"\"one next\"",lines[1]);
        }
        finally {dir.Delete(true);}
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task MissingSensorsAndPermissionsAreNonfatal(int kind)
    {
        var result=new TaskCompletionSource<Monitor.Sample>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var engine=new Monitor.Engine(new Monitor.Options(),Path.GetTempPath(),s=>result.TrySetResult(s),
            ()=>kind switch {0=>[],1=>throw new UnauthorizedAccessException(),_=>throw new DllNotFoundException()});
        var sample=await result.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Empty(sample.Rows);
        Assert.Contains("unavailable",sample.Status);
    }

    [Fact] public void YamlWithoutArbitraryTypes()
    {
        Assert.Contains("\"answer\": 42",Extras.Yaml("YAML to JSON","answer: 42"));
        Assert.Contains("42",Extras.Yaml("JSON to YAML","{\"answer\":42}"));
        Assert.Throws<UserError>(()=>Extras.Yaml("Validate YAML","foo: &k [1, 2]\nbar: *k"));
        Assert.Throws<UserError>(()=>Extras.Yaml("Validate YAML","x: !tag value"));
        Assert.Contains("SELECT",Transform.Run("Format T-SQL","select 1 as test"));
        Assert.Equal(10,Extras.Cron("0 9 * * MON-FRI").Split('\n').Length);
    }
    [Fact] public void BarcodeAndImage()
    {
        var dir=Directory.CreateTempSubdirectory();
        try
        {
            var qr=Extras.EncodeQr("Forge λ");
            Assert.Equal("Forge λ",Extras.DecodeQr(qr));
            var file=Path.Combine(dir.FullName,"image.png");
            var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(qr));
            using(var output=File.Create(file))encoder.Save(output);
            Media.Image("PNG copy",file+"\n240",default);
            Assert.Contains("240 × 240",Media.Image("Metadata",file+".copy.png",default));
            Assert.Throws<UserError>(()=>Media.Image("PNG copy",file,default));
        }
        finally{dir.Delete(true);}
    }
    [Fact] public void ReversiblePrefixAndOfflineLookup()
    {
        var dir=Directory.CreateTempSubdirectory();
        try
        {
            var csv=Path.Combine(dir.FullName,"oui.csv");
            File.WriteAllText(csv,"MA-L,001122,Example\n");
            Assert.Equal("Example",Network.Diagnostics.LookupMac(csv+"\n00:11:22:33:44:55",default));
            var plan=RenamePlan.Preview(dir.FullName,"demo-");
            Assert.Throws<OperationCanceledException>(()=>plan.Apply(new(true)));
            var record=plan.Apply(default);
            Assert.False(File.Exists(csv));
            RenamePlan.Reverse(record).Apply(default);
            Assert.True(File.Exists(csv));
            Assert.Throws<UserError>(()=>RenamePlan.Preview(dir.FullName,"..\\"));
        }
        finally{dir.Delete(true);}
    }

    [Fact] public void PdfRoundTrip()
    {
        var dir=Directory.CreateTempSubdirectory();
        try
        {
            var file=Path.Combine(dir.FullName,"input.pdf");
            var builder=new PdfDocumentBuilder();
            builder.AddPage(210,297);builder.AddPage(300,600);
            File.WriteAllBytes(file,builder.Build());
            var progress=new Progress<string>();
            Media.Pdf("Extract pages",file+"\n2",default,progress);
            Media.Pdf("Split pages",file,default,progress);
            Media.Pdf("Merge documents",file+"\n"+file+".extracted.pdf",default,progress);
            using var merged=PdfDocument.Open(file+".merged.pdf");
            Assert.Equal(3,merged.NumberOfPages);
            Assert.Equal(2,Directory.GetFiles(file+".pages").Length);
            Assert.Throws<UserError>(()=>Media.Pdf("Extract pages",file+"\n3",default,progress));
        }
        finally{dir.Delete(true);}
    }
}
