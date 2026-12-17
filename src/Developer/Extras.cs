using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Cronos;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Microsoft.Win32;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.RepresentationModel;
using ZXing;
using FormatException=System.FormatException;

namespace Forge.Developer;

public static class Extras
{
    public static FrameworkElement Colour()
    {
        var panel=new StackPanel {Margin=new(25)};
        var swatch=new Border {Height=120,Margin=new(0,0,0,12)};
        var output=Ui.Text("Colour values",height:90,mono:true,output:true);
        var channels=new[]{new Slider(),new Slider(),new Slider()};
        void Update()
        {
            var rgb=channels.Select(c=>(byte)c.Value).ToArray();
            swatch.Background=new SolidColorBrush(Color.FromRgb(rgb[0],rgb[1],rgb[2]));
            output.Text="#"+Convert.ToHexString(rgb)+"\nrgb("+string.Join(", ",rgb)+")";
        }
        panel.Children.Add(Ui.Label("Colour picker"));
        panel.Children.Add(swatch);
        foreach(var (slider,index) in channels.Select((s,i)=>(s,i)))
        {
            slider.Maximum=255;slider.TickFrequency=1;slider.IsSnapToTickEnabled=true;
            slider.Value=new[]{130,170,255}[index];
            slider.ValueChanged+=(_,_)=>Update();
            panel.Children.Add(Ui.Field(new[]{"Red","Green","Blue"}[index],slider));
        }
        panel.Children.Add(Ui.ResizableOutput(output));Update();
        return new ScrollViewer {Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    }

    public static string Cron(string expression)
    {
        if(expression.Length>256)throw new FormatException();
        var schedule=CronExpression.Parse(expression.Trim());
        var cursor=DateTime.UtcNow;
        var result=new List<string>();
        while(result.Count<10 && schedule.GetNextOccurrence(cursor) is {} next)
        {
            result.Add(next.ToString("ddd, dd MMM yyyy   HH:mm:ss 'UTC'"));
            cursor=next;
        }
        return result.Count==0?"No upcoming occurrence.":string.Join("\n",result);
    }

    public static string Yaml(string op,string text)
    {
        if(text.Length>262144)throw new UserError("YAML operations accept up to 256 Ki characters.");
        var parser=new Parser(new StringReader(text));
        int events=0,depth=0;
        while(parser.MoveNext())
        {
            if(++events>30000 || parser.Current is AnchorAlias || parser.Current is NodeEvent node && (!node.Tag.IsEmpty || !node.Anchor.IsEmpty))
                throw new UserError("Use a small document without tags, aliases or anchors.");
            if(parser.Current is MappingStart or SequenceStart)depth++;
            if(parser.Current is MappingEnd or SequenceEnd)depth--;
            if(depth>32)throw new UserError("YAML nesting exceeds 32 levels.");
        }
        if(op=="JSON to YAML")
        {
            using var json=JsonDocument.Parse(text,new JsonDocumentOptions {MaxDepth=32,AllowDuplicateProperties=false});
        }
        var yaml=new YamlStream();
        yaml.Load(new StringReader(text));
        if(yaml.Documents.Count!=1)throw new UserError("Expected one document.");
        if(op=="Validate YAML")return "Valid YAML";
        static object? Value(YamlNode n)=>n switch {
            YamlMappingNode map=>map.Children.ToDictionary(p=>((YamlScalarNode)p.Key).Value??"",p=>Value(p.Value)),
            YamlSequenceNode seq=>seq.Children.Select(Value).ToArray(),
            YamlScalarNode s when s.Style==ScalarStyle.Plain && (s.Value is "true" or "false")=>s.Value=="true",
            YamlScalarNode s when s.Style==ScalarStyle.Plain && (s.Value is "~" or "null" or "")=>null,
            YamlScalarNode s when s.Style==ScalarStyle.Plain && decimal.TryParse(s.Value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var d)=>d,
            YamlScalarNode s=>s.Value,_=>throw new FormatException()
        };
        if(op=="YAML to JSON")return JsonSerializer.Serialize(Value(yaml.Documents[0].RootNode),new JsonSerializerOptions {WriteIndented=true});
        static void Blocks(YamlNode n)
        {
            if(n is YamlMappingNode map){map.Style=MappingStyle.Block;foreach(var child in map.Children.Values)Blocks(child);}
            if(n is YamlSequenceNode seq){seq.Style=SequenceStyle.Block;foreach(var child in seq.Children)Blocks(child);}
        }
        Blocks(yaml.Documents[0].RootNode);
        using var output=new StringWriter();
        yaml.Save(output,false);
        return output.ToString();
    }

    public static BitmapSource EncodeQr(string text)
    {
        if(text.Length is 0 or >1500)throw new FormatException();
        var bits=new ZXing.QrCode.QRCodeWriter().encode(text,BarcodeFormat.QR_CODE,480,480,
            new Dictionary<EncodeHintType,object>{{EncodeHintType.CHARACTER_SET,"UTF-8"}});
        var pixels=new byte[bits.Width*bits.Height];
        for(int y=0;y<bits.Height;y++)for(int x=0;x<bits.Width;x++)pixels[y*bits.Width+x]=bits[x,y]?(byte)0:(byte)255;
        var bitmap=BitmapSource.Create(bits.Width,bits.Height,96,96,PixelFormats.Gray8,null,pixels,bits.Width);
        bitmap.Freeze();return bitmap;
    }
    public static string DecodeQr(BitmapSource image)
    {
        if((long)image.PixelHeight*image.PixelWidth>16000000)throw new FormatException();
        var converted=new FormatConvertedBitmap(image,PixelFormats.Bgr24,null,0);
        var pixels=new byte[converted.PixelWidth*converted.PixelHeight*3];
        converted.CopyPixels(pixels,converted.PixelWidth*3,0);
        var reader=new BarcodeReaderGeneric();
        reader.Options.PossibleFormats=[BarcodeFormat.QR_CODE];
        return reader.Decode(pixels,converted.PixelWidth,converted.PixelHeight,RGBLuminanceSource.BitmapFormat.BGR24)?.Text??throw new FormatException();
    }

    public static FrameworkElement Qr()
    {
        var body=new StackPanel{Margin=new(24)};
        var input=Ui.Text("QR text",height:100);input.MaxLength=1500;
        var status=Ui.Note("Decoded content is untrusted. Links stay inactive.");
        var image=new Image {Height=360,HorizontalAlignment=HorizontalAlignment.Left};
        var generate=Ui.Button("Generate","code","PrimaryButton");
        var read=Ui.Button("Read image","file");
        var save=Ui.Button("Save PNG","download");
        var copy=Ui.Button("Copy text","copy");
        body.Children.Add(Ui.Field("QR text",input));body.Children.Add(Ui.Toolbar(generate,read,save,copy));body.Children.Add(status);body.Children.Add(image);
        async Task Process(Func<(BitmapSource,string)> job)
        {
            body.IsEnabled=false;
            image.Source=null;
            try{var (bitmap,text)=await Task.Run(job);input.Text=text;image.Source=bitmap;status.Text="Complete. Links stay inactive.";}
            catch{status.Text="Could not process this payload. Use a smaller input or a valid QR image.";}
            finally{body.IsEnabled=true;}
        }
        generate.Click+=async (_,_)=>{var value=input.Text;await Process(()=>(EncodeQr(value),value));};
        input.TextChanged+=(_,_)=>image.Source=null;
        read.Click+=async (_,_)=>{
            var file=new OpenFileDialog { AddToRecent=false,Filter="Images|*.png;*.jpg;*.jpeg;*.bmp"};
            if(file.ShowDialog()!=true)return;
            await Process(()=>{
                using var stream=File.OpenRead(file.FileName);
                if(stream.Length>16777216)throw new FormatException();
                var frame=BitmapFrame.Create(stream,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None);
                string data=DecodeQr(frame);
                return (EncodeQr(data),data);
            });
        };
        copy.Click+=(_,_)=>{try{Workbench.Copy(input.Text);}catch{status.Text="Clipboard unavailable.";}};
        save.Click+=(_,_)=>{
            if(image.Source is not BitmapSource bitmap){status.Text="Generate a QR code first.";return;}
            var file=new SaveFileDialog { AddToRecent=false,FileName="code.png",Filter="PNG|*.png"};
            if(file.ShowDialog()!=true)return;
            try
            {
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
                FileOutput.Publish(file.FileName,false,encoder.Save);
                status.Text="Saved.";
            }
            catch{status.Text="Select a new writable file name.";}
        };
        return new ScrollViewer {Content=body};
    }

    public static FrameworkElement MarkdownView()
    {
        var body=new StackPanel {Margin=new(24)};
        var input=Ui.Text("Markdown",height:210,mono:true);input.MaxLength=65536;
        body.Children.Add(Ui.Field("Markdown",input));
        var run=Ui.Button("Preview","eye","PrimaryButton");
        var preview=new StackPanel {Margin=new(0,18,0,0)};
        body.Children.Add(run);body.Children.Add(preview);
        run.Click+=async (_,_)=>{
            preview.Children.Clear();
            run.IsEnabled=false;
            var raw=input.Text;
            try
            {
                var doc=await Task.Run(()=>Markdown.Parse(raw,new MarkdownPipelineBuilder().DisableHtml().Build()));
                int count=0;
                foreach(var block in doc.Descendants<LeafBlock>())
                {
                    if(++count>500)throw new FormatException();
                    var label=new TextBlock {Margin=new(0,3,0,7)};
                    if(block is HeadingBlock h){label.FontWeight=FontWeights.Bold;label.FontSize=30-h.Level*2;}
                    if(block is CodeBlock)label.FontFamily=Ui.Mono;
                    if(block.Parent is ListItemBlock)label.Inlines.Add("•  ");
                    void Add(ContainerInline list,int depth=0,bool bold=false,bool italic=false)
                    {
                        if(depth>20)throw new FormatException();
                        foreach(var node in list)
                        {
                            if(node is ContainerInline inner)
                                Add(inner,depth+1,bold||node is EmphasisInline{DelimiterCount:2},italic||node is EmphasisInline{DelimiterCount:1});
                            else
                            {
                                var inline=new System.Windows.Documents.Run(node switch {
                                    LiteralInline l=>l.Content.ToString(),LineBreakInline=>"\n",CodeInline c=>c.Content,_=>node.ToString()});
                                if(bold)inline.FontWeight=FontWeights.Bold;
                                if(italic)inline.FontStyle=FontStyles.Italic;
                                if(node is CodeInline)inline.FontFamily=Ui.Mono;
                                label.Inlines.Add(inline);
                            }
                        }
                    }
                    if(block.Inline!=null)Add(block.Inline);else label.Text=block.Lines.ToString();
                    preview.Children.Add(label);
                }
            }
            catch{preview.Children.Clear();preview.Children.Add(Ui.Note("Preview limited to 500 blocks and 20 inline levels."));}
            finally{run.IsEnabled=true;}
        };
        return new ScrollViewer {Content=body};
    }
}

