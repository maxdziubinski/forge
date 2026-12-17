using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Numerics;
using System.Text;
using System.Windows;

namespace Forge.Network;

public sealed class Module:IModule
{
    public FrameworkElement Create(Tool tool,Settings settings)=>tool.Id switch
    {
        "subnet-calculator"=>new Workbench(tool,["Inspect","Split into equal prefixes","IPv4 VLSM by host count"],(op,s,_,_)=>Subnets.Calculate(s,op),
            "Enter address/prefix or IPv4 address/mask. For splitting, add the new prefix on line two. For VLSM, add comma-separated host counts.",
            "192.168.1.42/24",settings:settings),
        "diagnostics"=>new Workbench(tool,["Local adapters","DNS addresses","Reverse DNS","Ping","Trace route"],Diagnostics.Run,
            "Use a single hostname or IP address. Trace stops after 24 hops. No target is saved."),
        "mac-lookup"=>new Workbench(tool,["Find organisation"],(_,text,token,_)=>Diagnostics.LookupMac(text,token),
            "Select an IEEE MA-L (oui.csv) registry on line one. Enter a MAC address on line two. No database is downloaded.",paths:true),
        _=>new Workbench(tool,["Look up service or port"],(_,s,_,_)=>Diagnostics.Services(s.Trim()),"Enter a port or service name. Leave blank for all local entries.", "https")
    };
}

public static class Subnets
{
    public static string Calculate(string text,string operation="Inspect")
    {
        var lines=text.Trim().Split('\n',StringSplitOptions.TrimEntries);
        var parts=lines[0].Split('/');
        if(parts.Length!=2||!IPAddress.TryParse(parts[0],out var ip)||parts[0].Contains('%'))throw new UserError("Enter an address and prefix, for example 2001:db8::1/64.");
        var bytes=ip.GetAddressBytes();
        var bits=bytes.Length*8;
        if(bits==32 && (parts[0].Split('.').Length!=4||parts[0].Split('.').Any(n=>n.Length>1&&n[0]=='0')))throw new FormatException();
        if(!int.TryParse(parts[1],out var prefix))
        {
            if(bits!=32||!IPAddress.TryParse(parts[1],out var m)||m.GetAddressBytes().Length!=4||m.ToString()!=parts[1])throw new FormatException();
            var maskBits=Binary(m.GetAddressBytes());
            if(maskBits.Contains("01"))throw new UserError("A subnet mask must have contiguous leading ones.");
            prefix=maskBits.Count(c=>c=='1');
        }
        if(prefix<0||prefix>bits)throw new UserError("Prefix exceeds the address width.");
        BigInteger number=new(bytes,true,true);
        var count=BigInteger.One<<(bits-prefix);
        var first=number/count*count;
        var last=first+count-1;
        string Address(BigInteger n)
        {
            var b=n.ToByteArray(true,true);
            var output=new byte[bytes.Length];
            b.CopyTo(output,output.Length-b.Length);
            return new IPAddress(output).ToString();
        }
        static string Binary(byte[] input)=>string.Concat(input.Select(b=>Convert.ToString(b,2).PadLeft(8,'0')));
        var reserved=bits==32 && prefix<31?1:0;
        var result=new StringBuilder();
        result.AppendLine($"Network      {Address(first)}/{prefix}");
        result.AppendLine($"Mask         {Address((BigInteger.One<<bits)-count)}");
        if(reserved==1)result.AppendLine("Broadcast    "+Address(last));
        result.AppendLine($"Range        {Address(first+reserved)} – {Address(last-reserved)}");
        result.AppendLine($"Addresses    {count} total, {count-2*reserved} in range");
        result.AppendLine($"Integer      {number}\nHex          {Convert.ToHexString(bytes)}\nNetwork | host\n{Binary(bytes).Insert(prefix," | ")}");
        if(bits==128)result.AppendLine("IPv6 has no broadcast. The range includes all addresses in the prefix.");
        if(operation=="Inspect")return result.ToString();
        if(lines.Length!=2)throw new UserError("Supply a second line with the split prefix or host counts.");
        if(operation.StartsWith("Split"))
        {
            int next=int.Parse(lines[1].TrimStart('/'));
            if(next<prefix||next>bits||next-prefix>10)throw new UserError("Choose a longer prefix producing at most 1,024 subnets.");
            for(var n=first;n<=last;n+=BigInteger.One<<(bits-next))result.AppendLine($"{Address(n)}/{next}");
        }
        else
        {
            if(bits!=32||lines[1].Length>4096)throw new UserError("Use a short list of IPv4 host counts.");
            var cursor=first;
            foreach(var hosts in lines[1].Split(',').Select(uint.Parse).OrderDescending())
            {
                if(hosts==0)throw new FormatException();
                int width=BitOperations.Log2((ulong)hosts+1)+1;
                var size=BigInteger.One<<width;
                if(cursor+size-1>last)throw new UserError("The requested networks do not fit.");
                result.AppendLine($"{Address(cursor)}/{32-width}    {hosts} hosts    {Address(cursor+1)} – {Address(cursor+size-2)}");
                cursor+=size;
            }
        }
        return result.ToString();
    }
}

public static class Diagnostics
{
    public static string LookupMac(string text,CancellationToken stop)
    {
        if(text.Trim().Split('\n',StringSplitOptions.TrimEntries) is not [var file,var mac])throw new UserError("Enter the registry path followed by a MAC address.");
        mac=mac.Replace("-","").Replace(":","").Replace(".","");
        if(mac.Length!=12 || !mac.All(char.IsAsciiHexDigit))throw new UserError("Use a 48-bit MAC address.");
        if((Convert.ToByte(mac[..2],16)&3)!=0)return "Local or multicast address. Manufacturer attribution is unreliable.";
        using var input=File.OpenRead(file);
        if(input.Length>33554432)throw new UserError("Registry exceeds 32 MiB.");
        using var csv=new Microsoft.VisualBasic.FileIO.TextFieldParser(input);
        csv.SetDelimiters(",");
        csv.HasFieldsEnclosedInQuotes=true;
        while(!csv.EndOfData)
        {
            stop.ThrowIfCancellationRequested();
            if(csv.ReadFields() is {Length:>=3} row && row[1].Equals(mac[..6],StringComparison.OrdinalIgnoreCase))return row[2];
        }
        return "No MA-L assignment found.";
    }
    public static string Services(string term)
    {
        var entries=File.ReadLines(Path.Combine(Environment.SystemDirectory,"drivers","etc","services"))
            .Select(l=>l.Split('#')[0].Trim()).Where(l=>l.Length>0)
            .Where(l=>int.TryParse(term,out var port)?l.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Skip(1).FirstOrDefault()?.StartsWith(port+"/")==true:l.Contains(term,StringComparison.OrdinalIgnoreCase));
        var result=string.Join("\n",entries);
        return result.Length==0?"No local entry found.":result;
    }
    public static string Run(string op,string input,CancellationToken token,IProgress<string> progress)
    {
        if(op=="Local adapters")return string.Join("\n\n",NetworkInterface.GetAllNetworkInterfaces().Select(n=>
            $"{n.Name}   {n.OperationalStatus}\n{n.Description}\n{string.Join("\n",n.GetIPProperties().UnicastAddresses.Select(a=>$"{a.Address}/{a.PrefixLength}"))}"));
        var host=input.Trim();
        if(host.Length>253||Uri.CheckHostName(host)==UriHostNameType.Unknown)throw new UserError("Enter a single valid host or IP address.");
        if(op=="Reverse DNS")return Dns.GetHostEntryAsync(IPAddress.Parse(host)).WaitAsync(TimeSpan.FromSeconds(8),token).GetAwaiter().GetResult().HostName;
        var addresses=Dns.GetHostAddressesAsync(host,token).WaitAsync(TimeSpan.FromSeconds(8),token).GetAwaiter().GetResult();
        if(op=="DNS addresses")return string.Join("\n",addresses.Select(a=>a.ToString()));
        using var ping=new Ping();
        var result=new StringBuilder();
        for(int hop=1;hop<=(op=="Ping"?1:24);hop++)
        {
            token.ThrowIfCancellationRequested();
            var reply=ping.SendPingAsync(addresses[0],TimeSpan.FromSeconds(2),new byte[32],new PingOptions(op=="Ping"?64:hop,false),token).GetAwaiter().GetResult();
            result.AppendLine($"{hop,2}   {reply.Address}   {reply.Status}   {(reply.Status==IPStatus.Success?reply.RoundtripTime+" ms":"")}");
            progress.Report($"Hop {hop}");
            if(reply.Status==IPStatus.Success)break;
        }
        return result.ToString();
    }
}
