using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Xml;
using System.Xml.Linq;
using Microsoft.VisualBasic.FileIO;

namespace Forge.Developer;

public sealed class Module:IModule
{
    public FrameworkElement Create(Tool t,Settings s)
    {
        if(t.Id=="colour")return Extras.Colour();
        if(t.Id=="qr")return Extras.Qr();
        if(t.Id=="markdown")return Extras.MarkdownView();
        if(t.Id=="cron")return new Workbench(t,["Next occurrences"],(_,text,_,_)=>Extras.Cron(text),
            "Minute, hour, day of month, month, day of week. Calculated in UTC.","0 9 * * MON-FRI");
        (string[] ops,string help,string sample) spec=t.Id switch
        {
            "structured-data"=>(["Format JSON","Minify JSON","Validate JSON","Format XML","Validate XML","CSV to JSON","JSON to CSV","Format YAML","Validate YAML","YAML to JSON","JSON to YAML","Format T-SQL"],"CSV uses a unique header row. JSON to CSV expects a flat array of objects.", ""),
            "regex"=>(["Matches","Ignore case"],"First line is the expression. Put the subject on the following lines.",@"\b\w+\b"+"\nForge utilities"),
            "text-tools"=>(["Statistics","Upper case","Lower case","Title case","Sort lines","Unique lines","Filter lines","Compare lines"],"Filter uses the first line as a literal search. Compare separates documents with a line containing only ---.", ""),
            "convert"=>(["Number bases","Reverse hex bytes","Bytes to units","Unix seconds to UTC","ISO date to Unix seconds","Hex to RGB","RGB to hex","UTF-8 to UTF-16LE hex","UTF-16LE hex to UTF-8"],"Use decimal, 0b binary, 0x hexadecimal, an ISO date with zone, six hex colour digits or three comma-separated RGB values.", ""),
            _=>(["UUID v4","Synthetic CSV","Lorem ipsum"],"Enter a quantity between 1 and 1,000.","1")
        };
        var (ops,help,sample)=spec;
        return new Workbench(t,ops,(op,text,token,_)=>Transform.Run(op,text,token),help,sample,settings:s);
    }
}

public static class Transform
{
    static readonly JsonSerializerOptions pretty=new(){WriteIndented=true};
    static JsonDocument Parse(string text)=>JsonDocument.Parse(text,new JsonDocumentOptions {MaxDepth=32,AllowDuplicateProperties=false});
    public static string Run(string op,string text,CancellationToken token=default)
    {
        token.ThrowIfCancellationRequested();
        if(text.Length>1048576)throw new UserError("Use at most 1 Mi characters.");
        if(op=="Format T-SQL")
        {
            if(text.Length>32768||text.Count(c=>c=='(')>128)throw new UserError("Use a small query up to 32 Ki characters and 128 parentheses.");
            var parser=new Microsoft.SqlServer.TransactSql.ScriptDom.TSql160Parser(true);
            var script=parser.Parse(new StringReader(text),out var errors);
            if(errors.Count>0)throw new UserError($"Invalid T-SQL near line {errors[0].Line}, column {errors[0].Column}.");
            new Microsoft.SqlServer.TransactSql.ScriptDom.Sql160ScriptGenerator().GenerateScript(script,out string formatted);
            return formatted;
        }
        if(op.Contains("YAML"))return Extras.Yaml(op,text);
        if(op.StartsWith("Format JSON")||op is "Validate JSON" or "Minify JSON")
        {
            using var doc=Parse(text);
            return op=="Validate JSON"?"Valid JSON":JsonSerializer.Serialize(doc.RootElement,op=="Minify JSON"?null:pretty);
        }
        if(op is "Format XML" or "Validate XML")
        {
            using var r=XmlReader.Create(new StringReader(text),new XmlReaderSettings {DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=1048576});
            while(r.Read())if(r.Depth>64)throw new UserError("XML nesting exceeds 64 levels.");
            if(op=="Validate XML")return "Well-formed XML";
            using var reader=XmlReader.Create(new StringReader(text),new XmlReaderSettings {DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null});
            return XDocument.Load(reader,LoadOptions.PreserveWhitespace).ToString();
        }
        if(op=="CSV to JSON")
        {
            using var parser=new TextFieldParser(new StringReader(text)){HasFieldsEnclosedInQuotes=true,TrimWhiteSpace=false};
            parser.SetDelimiters(",");
            var headers=parser.ReadFields()??throw new FormatException();
            if(headers.Length>256||headers.Distinct().Count()!=headers.Length||headers.Any(string.IsNullOrWhiteSpace))throw new FormatException();
            var rows=new List<Dictionary<string,string>>();
            long size=0;
            while(!parser.EndOfData)
            {
                token.ThrowIfCancellationRequested();
                var fields=parser.ReadFields()!;
                size+=headers.Sum(h=>h.Length+6);
                if(size>2000000||fields.Length!=headers.Length)throw new FormatException();
                rows.Add(headers.Zip(fields).ToDictionary(t=>t.First,t=>t.Second));
            }
            return JsonSerializer.Serialize(rows,pretty);
        }
        if(op=="JSON to CSV")
        {
            using var doc=Parse(text);
            var a=doc.RootElement.EnumerateArray().ToArray();
            if(a.Length==0)throw new UserError("Supply at least one row.");
            var headers=a.First().EnumerateObject().Select(p=>p.Name).ToArray();
            if(headers.Length is 0 or >256 || headers.Any(string.IsNullOrWhiteSpace))throw new FormatException();
            static string Quote(string s)
            {
                if(s.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@')s="'"+s;
                return "\""+s.Replace("\"","\"\"")+"\"";
            }
            var csv=new StringBuilder(string.Join(",",headers.Select(Quote)));
            foreach(var row in a)
            {
                token.ThrowIfCancellationRequested();
                if(row.EnumerateObject().Count()!=headers.Length ||
                    row.EnumerateObject().Any(p=>p.Value.ValueKind is JsonValueKind.Array or JsonValueKind.Object))
                    throw new UserError("Supply flat rows with matching columns.");
                csv.AppendLine().AppendJoin(",",headers.Select(h=>Quote(row.GetProperty(h).ToString())));
            }
            return csv.ToString();
        }
        var lines=text.ReplaceLineEndings("\n").Split('\n');
        var input=text.Trim();
        switch(op)
        {
            case "Matches":case "Ignore case":
                if(lines.Length<2||lines[0].Length>2048||text.Length>131072)throw new UserError("Enter a pattern of up to 2,048 characters and a subject on the next line. Limit 128 Ki characters.");
                try
                {
                    var regex=new Regex(lines[0],op=="Ignore case"?RegexOptions.IgnoreCase:RegexOptions.None,TimeSpan.FromMilliseconds(200));
                    var matches=new StringBuilder();
                    var watch=System.Diagnostics.Stopwatch.StartNew();
                    foreach(Match m in regex.Matches(string.Join("\n",lines.Skip(1))))
                    {
                        token.ThrowIfCancellationRequested();
                        if(watch.ElapsedMilliseconds>1500||matches.Length>262144)throw new UserError("Match budget exceeded.");
                        matches.AppendLine($"Index {m.Index}    Length {m.Length}    {m.Value}");
                    }
                    return matches.Length==0?"No match":matches.ToString();
                }
                catch(RegexMatchTimeoutException){throw new UserError("Expression timed out after 200 ms.");}
            case "Statistics":
                var runes=text.EnumerateRunes().ToArray();
                return $"Unicode scalars   {runes.Length}\nUTF-16 units      {text.Length}\nUTF-8 bytes       {Encoding.UTF8.GetByteCount(text)}\nWords             {text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Length}\n\n"+
                    string.Join("\n",runes.GroupBy(c=>c).OrderByDescending(g=>g.Count()).Take(1000).Select(g=>$"U+{g.Key.Value:X4}  {g.Key}   {g.Count()}"));
            case "Upper case":return text.ToUpperInvariant();
            case "Lower case":return text.ToLowerInvariant();
            case "Title case":return CultureInfo.GetCultureInfo("en-AU").TextInfo.ToTitleCase(text.ToLowerInvariant());
            case "Sort lines":return string.Join("\n",lines.Order(StringComparer.Ordinal));
            case "Unique lines":return string.Join("\n",lines.Distinct());
            case "Filter lines":return string.Join("\n",lines.Skip(1).Where(l=>l.Contains(lines[0],StringComparison.OrdinalIgnoreCase)));
            case "Compare lines":
                int split=Array.IndexOf(lines,"---");
                if(split<0)throw new UserError("Separate the texts with --- on its own line.");
                var left=lines[..split];var right=lines[(split+1)..];
                var diff=new StringBuilder();
                for(int i=0;i<Math.Max(left.Length,right.Length);i++)
                    if(left.ElementAtOrDefault(i)!=right.ElementAtOrDefault(i))
                        diff.AppendLine($"Line {i+1}\n− {left.ElementAtOrDefault(i)}\n+ {right.ElementAtOrDefault(i)}");
                return diff.Length==0?"Identical":diff.ToString();
            case "Number bases":
                var n=input.StartsWith("0x")?Convert.ToUInt64(input[2..],16):input.StartsWith("0b")?Convert.ToUInt64(input[2..],2):ulong.Parse(input);
                return $"Decimal  {n}\nHex      {n:X}\nBinary   {n:B}\nOctal    {Convert.ToString((long)n,8)}";
            case "Reverse hex bytes":return Convert.ToHexString(Convert.FromHexString(input.Replace(" ","")).Reverse().ToArray());
            case "Bytes to units":
                var bytes=ulong.Parse(input);
                return string.Join("\n",new[]{"B","KiB","MiB","GiB","TiB","PiB"}.Select((u,i)=>$"{bytes/Math.Pow(1024,i):G12} {u}"));
            case "Unix seconds to UTC":return DateTimeOffset.FromUnixTimeSeconds(long.Parse(input)).ToString("O");
            case "ISO date to Unix seconds":return DateTimeOffset.Parse(input,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal).ToUnixTimeSeconds().ToString();
            case "Hex to RGB":
                var rgb=Convert.FromHexString(input.TrimStart('#'));
                if(rgb.Length!=3)throw new FormatException();return string.Join(", ",rgb);
            case "RGB to hex":
                var b=input.Split(',').Select(byte.Parse).ToArray();
                if(b.Length!=3)throw new FormatException();return "#"+Convert.ToHexString(b);
            case "UTF-8 to UTF-16LE hex":return Convert.ToHexString(Encoding.Unicode.GetBytes(text));
            case "UTF-16LE hex to UTF-8":return new UnicodeEncoding(false,false,true).GetString(Convert.FromHexString(input));
            default:
                if(!int.TryParse(input,out var count)||count<1||count>1000)throw new UserError("Use a quantity between 1 and 1,000.");
                return (op=="Synthetic CSV"?"id,name,email\n":"")+string.Join("\n",Enumerable.Range(1,count).Select(i=>op switch {
                    "UUID v4"=>Guid.NewGuid().ToString(),"Synthetic CSV"=>$"{i},Test user {i},user{i}@example.invalid",
                    "Lorem ipsum"=>"Lorem ipsum dolor sit amet, consectetur adipiscing elit. Sed do eiusmod tempor incididunt ut labore et dolore magna aliqua.",
                    _=>throw new ArgumentException()}));
        }
    }
}
