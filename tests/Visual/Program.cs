using System;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media.Imaging;
using System.Text.Json;
using Forge;
using Forge.Look;
using Forge.Monitor;
using Forge.Hardware;
using Design=Forge.Look.Style;
using Forms=System.Windows.Forms;

partial class Program
{
    static IEnumerable<T> Descendants<T>(DependencyObject root)
    {
        for(var i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
        {
            var child=VisualTreeHelper.GetChild(root,i);
            if(child is T item)yield return item;
            foreach(var next in Descendants<T>(child))yield return next;
        }
    }

    [STAThread]
    static int Main(string[] args)
    {
        if(args.Contains("--gallery"))return Gallery();
        if(args.Contains("--monitor-appearance"))return MonitorAppearance.Run();
        if(args.Contains("--monitor-overlay"))return MonitorOverlay.Run();
        if(args.Contains("--snapshots"))return SnapshotChecks();
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var dir=Directory.CreateTempSubdirectory();
        var store=new Settings(dir.FullName);
        var output=Directory.CreateDirectory("docs/styles").FullName;
        var catalog=JsonSerializer.Deserialize<Tool[]>(File.ReadAllText("src/CryptoToolkit/tools.json"))!.Select(t=>t with {Module="Crypto"}).ToArray();
        Skin.Apply(new Theme());
        Forms.Application.EnableVisualStyles();
        app.Startup+=async (_,_)=>{
            try
            {
                using var sensor=new Sensors();
                await Task.Delay(1100);
                var history=new History();
                for(int i=0;i<15;i++)
                {
                    history.Add(DateTime.UtcNow,sensor.Read(),1);
                    await Task.Delay(650);
                }
                var readings=sensor.Read().ToArray();
                if(!readings.Any(r=>r.Name=="RAM utilisation"))throw new Exception("RAM unavailable");
                var sample=new Sample(DateTime.UtcNow,readings,"Recorded Windows sample");
                history.Add(sample.Time,readings,1);
                var w=new Suite(catalog,new Launch("Crypto",null,"",true),store){Width=1120,Height=840};
                w.Show();
                await Task.Delay(450);
                var input=Descendants<TextBox>(w).First(t=>AutomationProperties.GetName(t)=="Input");
                input.Text="Forge";
                var button=Descendants<Button>(w).First(b=>AutomationProperties.GetName(b)=="Generate hash");
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(500);
                var expected=Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData("Forge"u8));
                foreach(var style in Enum.GetValues<Design>())
                {
                    var t=Theme.Preset(style);
                    w.PreviewTheme(t);
                    w.UpdateLayout();
                    await Task.Delay(320);
                    if(input.Text!="Forge"||!Descendants<TextBox>(w).Any(box=>box.Text.Equals(expected,StringComparison.OrdinalIgnoreCase)))
                        throw new Exception("Crypto state or vector failed");
                    var root=(FrameworkElement)w.Content;
                    var image=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
                    image.Render(root);
                    var encoder=new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(image));
                    using(var file=File.Create(Path.Combine(output,style+"-Crypto.png")))encoder.Save(file);
                    using var form=new Display(Mode.Dashboard,store,history,_=>{},()=>{},()=>{});
                    form.Apply(t);
                    form.Show();
                    form.RefreshSample(sample,new Options {HistoryMinutes=1});
                    await Task.Delay(170);
                    using var bitmap=new System.Drawing.Bitmap(form.Width,form.Height);
                    form.DrawToBitmap(bitmap,new System.Drawing.Rectangle(0,0,form.Width,form.Height));
                    bitmap.Save(Path.Combine(output,style+"-Monitor.png"),System.Drawing.Imaging.ImageFormat.Png);
                    form.Close();
                    Console.WriteLine(style+" verified");
                }
                foreach(var tool in catalog.Skip(1))
                {
                    w.Open(tool);
                    await Task.Delay(70);
                    if(!w.IsOpen(tool))throw new Exception("Failed "+tool.Id);
                    w.CloseTool(tool);
                }
                w.PreviewTheme(new Theme());
                using(var timer=new Forms.Timer {Interval=650})
                {
                    timer.Tick+=(_,_)=>{
                        var editor=Forms.Application.OpenForms.Cast<Forms.Form>().FirstOrDefault(f=>f.Text.Contains("Appearance"));
                        if(editor==null)return;
                        timer.Stop();
                        using var bitmap=new System.Drawing.Bitmap(editor.Width,editor.Height);
                        editor.DrawToBitmap(bitmap,new System.Drawing.Rectangle(0,0,editor.Width,editor.Height));
                        bitmap.Save(Path.Combine(output,"Appearance.png"),System.Drawing.Imaging.ImageFormat.Png);
                        var combos=editor.Controls.OfType<Forms.FlowLayoutPanel>().SelectMany(p=>p.Controls.OfType<Forms.ComboBox>()).ToArray();
                        combos[1].SelectedIndex=(int)Design.Classic;
                        combos[2].SelectedIndex=(int)Scheme.OledBlack;
                        editor.DialogResult=Forms.DialogResult.Cancel;
                    };
                    timer.Start();
                    Editor.Show(new System.Windows.Interop.WindowInteropHelper(w).Handle,store,"Crypto",t=>w.PreviewTheme(t));
                }
                if(Skin.Current.Style!=Design.Modern)throw new Exception("Cancel failed");
                w.Close();
                var all=catalog.Concat(new[]{"Files","Network","Developer","System","Monitor"}.SelectMany(name=>
                    JsonSerializer.Deserialize<Tool[]>(File.ReadAllText("src/"+name+"/tools.json"))!.Select(t=>t with {Module=name}))).ToArray();
                var suite=new Suite(all,new Launch(null,null,"",true),store);
                suite.Show();
                await Task.Delay(320);
                var home=(FrameworkElement)suite.Content;
                var capture=new RenderTargetBitmap((int)home.ActualWidth,(int)home.ActualHeight,96,96,PixelFormats.Pbgra32);
                capture.Render(home);
                var png=new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(capture));
                using(var file=File.Create(Path.Combine(output,"Suite.png")))png.Save(file);
                foreach(var tool in all.Where(t=>t.Module!="Monitor"))
                {
                    suite.Open(tool);await Task.Delay(65);
                    if(!suite.IsOpen(tool))throw new Exception("Cannot open "+tool.Id);
                    suite.CloseTool(tool);
                }
                suite.Close();
                app.Shutdown(0);
            }
            catch(Exception ex){Console.Error.WriteLine(ex);app.Shutdown(1);}
        };
        try{return app.Run();}finally{dir.Delete(true);}
    }
}
