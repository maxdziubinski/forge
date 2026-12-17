using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Windows;

namespace Forge.Files;

public sealed class Module:IModule
{
    public FrameworkElement Create(Tool t,Settings s)
    {
        if(t.Id=="rename")return new RenameView();
        if(t.Id=="image-tools")return new Workbench(t,["Metadata","PNG copy","JPEG copy"],
            (op,text,stop,_)=>Media.Image(op,text,stop),
            "Enter the image path. Add maximum width in pixels on line two and JPEG quality on line three. Re-encoding discards metadata and can change orientation, colour and transparency.",paths:true);
        if(t.Id=="pdf")return new Workbench(t,["Extract pages","Merge documents","Split pages"],
            Media.Pdf,"Merge takes one path per line. To extract, add comma-separated page numbers on line two. Split produces a new folder. Forms, signatures and navigation may not carry across.",paths:true);
        (string[] ops,string hint) spec=t.Id switch {
            "folder-analysis"=>(["Largest files","Directory sizes","Verified duplicates","Compare two folders","Create SHA-256 manifest","Verify SHA-256 manifest"],"Enter a folder. Compare takes a second folder on line two. To verify, add the manifest path on line two. Reparse points are skipped."),
            "file-inspector"=>(["Signature","Hex view","SHA-256"],"Choose a file. Hex view shows up to 4 KiB from a decimal offset on line two."),
            _=>(["Split","Join"],"Choose a file to split. Optional part size in MiB on line two (default 16). To join, select the .parts folder. Existing outputs are never replaced.")
        };
        return new Workbench(t,spec.ops,FileJobs.Run,spec.hint,paths:true);
    }
}

public static class FileJobs
{
    internal static void RejectLinks(string path)
    {
        var current=Path.GetFullPath(path);
        while(current!=null)
        {
            if((File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)
                throw new UserError("Choose a path without links or junctions.");
            current=Path.GetDirectoryName(current);
        }
    }

    static string Digest(Stream f,CancellationToken stop,long limit=long.MaxValue,Stream? copy=null)
    {
        using var sha=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer=new byte[65536];
        while(limit>0)
        {
            stop.ThrowIfCancellationRequested();
            int n=f.Read(buffer,0,(int)Math.Min(limit,buffer.Length));
            if(n==0)break;
            sha.AppendData(buffer,0,n);copy?.Write(buffer,0,n);limit-=n;
        }
        return Convert.ToHexStringLower(sha.GetHashAndReset());
    }
    static string Hash(string path,CancellationToken stop)
    {
        using var f=File.OpenRead(path);
        return Digest(f,stop);
    }
    static bool Same(string left,string right,CancellationToken stop)
    {
        using var a=File.OpenRead(left);using var b=File.OpenRead(right);
        if(a.Length!=b.Length)return false;
        var x=new byte[65536];var y=new byte[65536];
        while(true)
        {
            stop.ThrowIfCancellationRequested();
            int n=a.ReadAtLeast(x,x.Length,false);
            if(n==0)return true;
            b.ReadExactly(y.AsSpan(0,n));
            if(!x.AsSpan(0,n).SequenceEqual(y.AsSpan(0,n)))return false;
        }
    }

    static Dictionary<string,FileInfo> Scan(string path,CancellationToken stop,IProgress<string> progress)
    {
        RejectLinks(path);
        var files=new Dictionary<string,FileInfo>(StringComparer.Ordinal);
        var options=new EnumerationOptions {RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=false,MaxRecursionDepth=128};
        foreach(var f in new DirectoryInfo(path).EnumerateFiles("*",options))
        {
            stop.ThrowIfCancellationRequested();
            if(files.Count>=100000)throw new UserError("Choose a folder with fewer than 100,000 files.");
            files.Add(Path.GetRelativePath(path,f.FullName),f);
            if(files.Count%256==0)progress.Report($"{files.Count:N0} files indexed");
        }
        return files;
    }

    public static string Run(string op,string input,CancellationToken stop,IProgress<string> progress)
    {
        stop.ThrowIfCancellationRequested();
        var args=input.Split('\n',StringSplitOptions.TrimEntries);
        var path=Path.GetFullPath(args[0].Trim('"'));
        if(op=="SHA-256")return Hash(path,stop);
        if(op is "Split" or "Join")return Parts(path,op=="Split",args.ElementAtOrDefault(1),stop,progress);
        if(op is "Signature" or "Hex view")
        {
            using var stream=File.OpenRead(path);
            if(args.Length>1 && op=="Hex view")stream.Position=long.Parse(args[1]);
            long offset=stream.Position;
            var data=new byte[4096];
            int n=stream.ReadAtLeast(data,data.Length,false);
            if(op=="Signature")
            {
                var head=Convert.ToHexString(data,0,Math.Min(16,n));
                var signatures=new Dictionary<string,string>{{"89504E470D0A1A0A","PNG"},{"FFD8FF","JPEG"},{"255044462D","PDF"},{"47494638","GIF"},{"504B0304","ZIP container"},{"377ABCAF271C","7-Zip"},{"4D5A","MZ executable"},{"1F8B","gzip"},{"424D","BMP"}};
                return (signatures.FirstOrDefault(p=>head.StartsWith(p.Key)).Value??"Unknown signature")+"\n"+head;
            }
            var result=new StringBuilder();
            for(int i=0;i<n;i+=16)
                result.AppendLine($"{offset+i:X12}   {string.Join(" ",data.Skip(i).Take(Math.Min(16,n-i)).Select(b=>b.ToString("X2"))),-47}   {string.Concat(data.Skip(i).Take(Math.Min(16,n-i)).Select(b=>b is >=32 and <127?(char)b:'.'))}");
            return result.ToString();
        }
        var files=Scan(path,stop,progress);
        if(op=="Largest files")return string.Join("\n",files.OrderByDescending(p=>p.Value.Length).Take(200).Select(p=>$"{p.Value.Length,16:N0} B   {p.Key}"));
        if(op=="Directory sizes")
        {
            var groups=files.GroupBy(p=>p.Key.Contains('\\')?p.Key.Split('\\')[0]:".").Select(g=>(g.Key,Bytes:g.Sum(p=>p.Value.Length))).OrderByDescending(g=>g.Bytes).ToArray();
            var total=groups.Sum(g=>g.Bytes);
            return string.Join("\n",groups.Take(1000).Select(g=>$"{g.Bytes,16:N0} B   {new string('█',(int)Math.Ceiling(g.Bytes*30d/Math.Max(total,1))),-30} {g.Key}"));
        }
        var output=new StringBuilder();
        int index=0;
        string FileHash(FileInfo file)
        {
            if(index++%10==0)progress.Report($"Hashing {index:N0} of {files.Count:N0}");
            return Hash(file.FullName,stop);
        }
        if(op=="Verified duplicates")
        {
            foreach(var size in files.Values.GroupBy(f=>f.Length).Where(g=>g.Count()>1))
                foreach(var group in size.GroupBy(FileHash).Where(g=>g.Count()>1))
                {
                    var first=group.First().FullName;
                    var matches=group.Skip(1).Where(f=>Same(first,f.FullName,stop)).ToArray();
                    if(matches.Length==0)continue;
                    output.AppendLine($"{size.Key:N0} bytes each").AppendLine(first);
                    foreach(var f in matches)output.AppendLine(f.FullName);
                    output.AppendLine();
                }
            return output.Length==0?"No verified duplicates.":output.ToString();
        }
        if(op=="Compare two folders")
        {
            var other=Scan(args[1],stop,progress);
            foreach(var name in files.Keys.Union(other.Keys))
            {
                stop.ThrowIfCancellationRequested();
                if(!files.TryGetValue(name,out var a))output.AppendLine("+ "+name);
                else if(!other.TryGetValue(name,out var b))output.AppendLine("− "+name);
                else if(!Same(a.FullName,b.FullName,stop))output.AppendLine("≠ "+name);
            }
            return output.Length==0?"File names and contents match.":output.ToString();
        }
        if(op=="Create SHA-256 manifest")
        {
            foreach(var pair in files.OrderBy(p=>p.Key,StringComparer.Ordinal))
            {
                output.AppendLine(FileHash(pair.Value)+"  "+pair.Key);
                if(output.Length>4194304)throw new UserError("Manifest too large. Choose a smaller folder.");
            }
            return output.ToString();
        }
        if(new FileInfo(args[1]).Length>8388608)throw new FormatException();
        var seen=new HashSet<string>();
        foreach(var line in File.ReadLines(args[1]))
        {
            if(line.Length<67 || line[64..66]!="  "||!seen.Add(line[66..]))throw new FormatException();
            if(!files.TryGetValue(line[66..],out var file)||!FileHash(file).Equals(line[..64],StringComparison.OrdinalIgnoreCase))
                output.AppendLine("Missing or changed   "+line[66..]);
        }
        if(seen.Count==0)throw new FormatException();
        return output.Length==0?$"Verified {seen.Count} entries. Extra files are ignored.":output.ToString();
    }

    static string Parts(string path,bool split,string? arg,CancellationToken stop,IProgress<string> progress)
    {
        path=Path.TrimEndingDirectorySeparator(path);
        RejectLinks(path);
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        if(split)
        {
            int size=arg==null?16:int.Parse(arg);
            if(size is <1 or >1024)throw new UserError("Use 1–1,024 MiB parts.");
            using var source=File.OpenRead(path);
            long bytes=size*1048576L;
            if(source.Length/bytes>=100000)throw new UserError("Use larger parts.");
            var dest=path+".parts";
            if(Directory.Exists(dest))throw new UserError("Parts folder already exists.");
            Directory.CreateDirectory(temp);
            var created=new List<string>();
            try
            {
                var hashes=new List<string>();
                do
                {
                    stop.ThrowIfCancellationRequested();
                    var part=Path.Combine(temp,$"{hashes.Count:D6}.bin");
                    using var stream=new FileStream(part,FileMode.CreateNew);
                    created.Add(part);
                    hashes.Add(Digest(source,stop,bytes,stream));
                    progress.Report($"Part {hashes.Count} written");
                }while(source.Position<source.Length);
                var list=Path.Combine(temp,"checksums.txt");
                using(var stream=new FileStream(list,FileMode.CreateNew))
                {
                    created.Add(list);
                    stream.Write(Encoding.ASCII.GetBytes(string.Join("\n",hashes)));
                }
                stop.ThrowIfCancellationRequested();
                Directory.Move(temp,dest);
                return "Created "+dest;
            }
            catch
            {
                foreach(var f in created)File.Delete(f);
                Directory.Delete(temp,false);throw;
            }
        }
        var manifest=Path.Combine(path,"checksums.txt");
        RejectLinks(manifest);
        if(new FileInfo(manifest).Length is 0 or >6500000)throw new FormatException();
        var output=path+".joined";
        bool own=false;
        try
        {
            using(var stream=new FileStream(temp,FileMode.CreateNew))
            {
                own=true;
                int i=0;
                foreach(var line in File.ReadLines(manifest))
                {
                    if(line.Length!=64)throw new FormatException();
                    var partPath=Path.Combine(path,$"{i++:D6}.bin");
                    RejectLinks(partPath);
                    using var part=File.OpenRead(partPath);
                    if(part.Length>1073741824L)throw new FormatException();
                    if(Digest(part,stop,copy:stream)!=line)throw new UserError("A part failed checksum verification.");
                    progress.Report($"Verified {i} parts");
                }
                if(i==0 || Directory.EnumerateFiles(path,"*.bin").Count(p=>
                    Path.GetFileNameWithoutExtension(p) is { Length:6 } name && name.All(char.IsAsciiDigit))!=i)
                    throw new FormatException("Part list and numbered files disagree.");
            }
            stop.ThrowIfCancellationRequested();
            File.Move(temp,output,false);own=false;
            return "Created "+output;
        }
        finally{if(own)File.Delete(temp);}
    }
}
