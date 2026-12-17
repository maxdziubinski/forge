using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Writer;

namespace Forge.Files;

public static class Media
{
    static string Publish(string destination,Action<Stream> write,CancellationToken stop)
    {
        if(File.Exists(destination))throw new UserError("The output already exists. Keep it or choose another input location.");
        var temp=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
        bool owned=false;
        try
        {
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))
            {
                owned=true;
                write(file);
            }
            stop.ThrowIfCancellationRequested();
            File.Move(temp,destination,false);owned=false;
            return "Created "+destination;
        }
        finally{if(owned)File.Delete(temp);}
    }

    public static string Image(string op,string input,CancellationToken stop)
    {
        stop.ThrowIfCancellationRequested();
        var args=input.Trim().Split('\n',StringSplitOptions.TrimEntries);
        var path=Path.GetFullPath(args[0].Trim('"'));
        FileJobs.RejectLinks(path);
        using var file=File.OpenRead(path);
        if(file.Length>67108864)throw new UserError("Use an image below 64 MiB.");
        var decoder=BitmapDecoder.Create(file,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None);
        var frame=decoder.Frames[0];
        var width=frame.PixelWidth;var height=frame.PixelHeight;
        if((long)width*height>32000000)throw new UserError("Image exceeds 32 megapixels.");
        if(op=="Metadata")
        {
            var lines=$"Dimensions     {width} × {height}\nFormat         {frame.Format}\nFrames         {decoder.Frames.Count}\nResolution     {frame.DpiX:F1} × {frame.DpiY:F1} dpi";
            if(frame.Metadata is BitmapMetadata metadata)
            {
                foreach(var field in new[]{"Title","CameraManufacturer","CameraModel","DateTaken","ApplicationName","Copyright","Comment"})
                    try
                    {
                        if(typeof(BitmapMetadata).GetProperty(field)?.GetValue(metadata) is string {Length:>0} value)
                            lines+=$"\n{field,-20} {value}";
                    }
                    catch(System.Reflection.TargetInvocationException){}
            }
            return lines;
        }
        if(decoder.Frames.Count!=1)throw new UserError("Only single-frame images can be re-encoded.");
        int max=args.Length>1?int.Parse(args[1]):width;
        int quality=args.Length>2?int.Parse(args[2]):90;
        if(max<1||quality is <1 or >100)throw new FormatException();
        bool jpeg=op=="JPEG copy";
        var format=jpeg?PixelFormats.Bgr24:PixelFormats.Bgra32;
        BitmapSource bitmap=new FormatConvertedBitmap(frame,format,null,0);
        if(max<width)bitmap=new TransformedBitmap(bitmap,new ScaleTransform((double)max/width,(double)max/width));
        if(bitmap.Format!=format)bitmap=new FormatConvertedBitmap(bitmap,format,null,0);
        var stride=checked(bitmap.PixelWidth*(format.BitsPerPixel/8));
        var pixels=new byte[checked(stride*bitmap.PixelHeight)];
        bitmap.CopyPixels(pixels,stride,0);
        stop.ThrowIfCancellationRequested();
        var clean=BitmapSource.Create(bitmap.PixelWidth,bitmap.PixelHeight,96,96,format,null,pixels,stride);
        BitmapEncoder encoder=jpeg?new JpegBitmapEncoder {QualityLevel=quality}:new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(clean));
        return Publish(path+(jpeg?".copy.jpg":".copy.png"),encoder.Save,stop);
    }

    public static string Pdf(string op,string input,CancellationToken stop,IProgress<string> progress)
    {
        stop.ThrowIfCancellationRequested();
        var args=input.Trim().Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
        if(args.Length is <1 or >32)throw new UserError("Choose up to 32 PDFs.");
        bool split=op=="Split pages",extract=op=="Extract pages";
        if(extract && args.Length!=2 || split && args.Length!=1)throw new FormatException();
        var paths=args.Take(split||extract?1:args.Length).Select(p=>Path.GetFullPath(p.Trim('"'))).ToArray();
        foreach(var path in paths)FileJobs.RejectLinks(path);
        if(paths.Sum(p=>new FileInfo(p).Length)>67108864)throw new UserError("Limit the combined input to 64 MiB.");
        var destination=paths[0]+(split?".pages":extract?".extracted.pdf":".merged.pdf");
        var temp=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
        List<string> created=[];
        List<PdfDocument> docs=[];
        try
        {
            var builder=new PdfDocumentBuilder();
            if(split)Directory.CreateDirectory(temp);
            int total=0;
            foreach(var path in paths)
            {
                stop.ThrowIfCancellationRequested();
                var doc=PdfDocument.Open(path);
                docs.Add(doc);
                if(doc.NumberOfPages is <1 or >500)throw new UserError("Use a document with 1–500 pages.");
                var pages=extract?args[1].Split(',').Select(int.Parse).ToArray():Enumerable.Range(1,doc.NumberOfPages).ToArray();
                if(total+pages.Length>500||pages.Any(i=>i<1||i>doc.NumberOfPages))throw new UserError("Check page numbers and the 500-page output limit.");
                foreach(int page in pages)
                {
                    stop.ThrowIfCancellationRequested();
                    progress.Report($"Processing page {++total}");
                    if(split)builder=new PdfDocumentBuilder();
                    builder.AddPage(doc,page);
                    if(split)
                    {
                        var file=Path.Combine(temp,$"{page:D4}.pdf");
                        using var stream=new FileStream(file,FileMode.CreateNew);
                        created.Add(file);
                        stream.Write(builder.Build());
                    }
                }
            }
            stop.ThrowIfCancellationRequested();
            if(!split)return Publish(destination,stream=>stream.Write(builder.Build()),stop);
            Directory.Move(temp,destination);
            return "Created "+destination;
        }
        finally
        {
            foreach(var doc in docs)doc.Dispose();
            if(split && Directory.Exists(temp))
            {
                foreach(var file in created)File.Delete(file);
                Directory.Delete(temp,false);
            }
        }
    }
}
