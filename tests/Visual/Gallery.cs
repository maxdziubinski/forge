using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forge;
using Forge.Look;
using Forge.Monitor;
using Forge.Hardware;
using Forms=System.Windows.Forms;
using Design=Forge.Look.Style;

partial class Program
{
    // Use the production views, their commands and an isolated settings store.
    static int Gallery()
    {
        var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
        Forms.Application.EnableVisualStyles();
        var temp=Directory.CreateTempSubdirectory("ForgeGallery-");
        var output=Directory.CreateDirectory("artifacts/gallery").FullName;
        var store=new Settings(temp.FullName);
        string FileFor(string stem)=>Path.Combine(output,stem+".png");
        var catalog=new[]{"Crypto","Developer","Files","Monitor","Network","System"}.SelectMany(m=>
            JsonSerializer.Deserialize<Tool[]>(File.ReadAllText($"src/{(m=="Crypto"?"CryptoToolkit":m)}/tools.json"))!
            .Select(t=>t with {Module=m})).ToArray();
        Skin.Apply(new Theme());
        void CaptureForm(Forms.Form f,string stem)
        {
            using var bitmap=new System.Drawing.Bitmap(f.Width,f.Height);
            f.DrawToBitmap(bitmap,new System.Drawing.Rectangle(0,0,f.Width,f.Height));
            bitmap.Save(FileFor(stem),System.Drawing.Imaging.ImageFormat.Png);
        }
        app.Startup+=async (_,_)=>{
            try
            {
                using var sensor=new Sensors();
                var history=new History();
                var series=Task.Run(async ()=>{
                    var latest=Array.Empty<Reading>();
                    for(int i=0;i<32;i++){
                        await Task.Delay(600);
                        latest=sensor.Read().Where(r=>r.Name.StartsWith("RAM ")||r.Name.StartsWith("CPU ")||
                            r.Name.StartsWith("Disk total ")||r.Name=="Committed memory"||r.Name=="Page file usage").ToArray();
                        history.Add(DateTime.UtcNow,latest,1);
                    }
                    return new Sample(DateTime.UtcNow,latest,"Windows sensors");
                });
                var w=new Suite(catalog,new Launch(null,null,"",true),store){Width=1250,Height=925};
                w.Show();
                async Task Snap(string stem)
                {
                    await Task.Delay(350);
                    w.UpdateLayout();
                    var root=(FrameworkElement)w.Content;
                    const double scale=1.25;
                    var image=new RenderTargetBitmap((int)(root.ActualWidth*scale),(int)(root.ActualHeight*scale),96*scale,96*scale,PixelFormats.Pbgra32);
                    image.Render(root);
                    var png=new PngBitmapEncoder();
                    png.Frames.Add(BitmapFrame.Create(image));
                    using var file=File.Create(FileFor(stem));
                    png.Save(file);
                    Console.WriteLine(stem);
                }
                T Find<T>(string name) where T:FrameworkElement =>
                    Descendants<T>(w).FirstOrDefault(t=>t.IsVisible && AutomationProperties.GetName(t)==name)
                    ??throw new InvalidOperationException("Missing "+name);
                async Task Open(string id){
                    w.Open(catalog.Single(t=>t.Id==id));
                    await Task.Delay(260);
                }
                async Task Run(string id,string text,string action,string stem)
                {
                    await Open(id);
                    Find<TextBox>("Input").Text=text;
                    Find<Button>(action).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await Task.Delay(420);
                    await Snap(stem);
                }
                await Snap("home");
                await Run("structured-data","{\"project\":\"Forge\",\"version\":1,\"modules\":[\"Monitor\",\"Crypto\",\"Network\"],\"portable\":true}","Run","developer");
                await Run("subnet-calculator","192.0.2.42/27","Run","network");
                await Run("hash-generator","The quick brown fox jumps over the lazy dog","Generate hash","hash");
                foreach(var style in new[]{Design.Classic,Design.Retro,Design.Technical}){
                    w.PreviewTheme(Theme.Preset(style));
                    await Snap(style.ToString().ToLowerInvariant());
                }
                w.PreviewTheme(new Theme());
                await Run("encoding","Hello, Forge!","Convert","encoding");
                await Open("pgp");
                Find<ComboBox>("OpenPGP tool").SelectedIndex=1;
                await Task.Delay(180);
                Find<ComboBox>("Key management action").SelectedIndex=1;
                await Task.Delay(180);
                Find<TextBox>("Name").Text="Forge Demo";
                Find<TextBox>("Email").Text="demo@example.invalid";
                await Snap("openpgp");
                foreach(var t in catalog.Where(t=>w.IsOpen(t)).ToArray())w.CloseTool(t);
                var original=Environment.CurrentDirectory;
                try {
                    Environment.CurrentDirectory=temp.FullName;
                    Directory.CreateDirectory("Examples");
                    File.WriteAllText(@"Examples\notes.txt","Forge demonstration");
                    File.Copy(@"Examples\notes.txt",@"Examples\copy.txt");
                    File.WriteAllText(@"Examples\colours.json","[\"gold\",\"navy\"]");
                    await Run("folder-analysis","Examples","Run","files");
                } finally {Environment.CurrentDirectory=original;}
                await Open("system-info");
                await Task.Delay(1600);
                await Snap("system");
                using(var timer=new Forms.Timer{Interval=640}){
                    timer.Tick+=(_,_)=>{
                        var dialog=Forms.Application.OpenForms.Cast<Forms.Form>().FirstOrDefault(f=>f.Text.Contains("Appearance"));
                        if(dialog==null)return;
                        timer.Stop();
                        try {CaptureForm(dialog,"appearance");}finally{dialog.DialogResult=Forms.DialogResult.Cancel;}
                    };
                    timer.Start();
                    Editor.Show(new System.Windows.Interop.WindowInteropHelper(w).Handle,store,"System",t=>w.PreviewTheme(t));
                }
                var sample=await series;
                if(!sample.Rows.Any(r=>r.Name=="CPU utilisation"))throw new Exception("No CPU counter");
                using var full=new Display(Mode.Dashboard,store,history,_=>{},()=>{},()=>{});
                using var small=new Display(Mode.Compact,store,history,_=>{},()=>{},()=>{});
                foreach(var form in new[]{full,small}){
                    form.Apply(new Theme());
                    form.Show();
                    form.RefreshSample(sample,new Options{HistoryMinutes=1,IntervalMs=600,
                        Selected=["CPU utilisation","RAM utilisation","RAM used","RAM available"]});
                }
                small.Height=225;
                await Task.Delay(400);
                foreach(var t in catalog.Where(t=>w.IsOpen(t)).ToArray())w.CloseTool(t);
                await Snap("suite-window");
                CaptureForm(full,"monitor");
                CaptureForm(small,"compact");
                w.Close();
                app.Shutdown(0);
            }catch(Exception ex){Console.Error.WriteLine(ex);app.Shutdown(1);}
        };
        try{return app.Run();}finally{temp.Delete(true);}
    }
}
