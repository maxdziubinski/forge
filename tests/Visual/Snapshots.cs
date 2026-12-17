using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forge;
using Forge.Look;

partial class Program
{
    static int SnapshotChecks()
    {
        var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
        Skin.Apply(new Theme());
        var dir=Directory.CreateTempSubdirectory();
        var store=new Settings(dir.FullName);
        app.Startup+=async (_,_)=>{
            try
            {
                var tools=new[]{"System","CryptoToolkit","Developer"}.SelectMany(m=>
                    JsonSerializer.Deserialize<Tool[]>(File.ReadAllText($"src/{m}/tools.json"))!
                        .Select(t=>t with {Module=m=="CryptoToolkit"?"Crypto":m})).ToArray();
                Tool Find(string id)=>tools.Single(t=>t.Id==id);
                var suite=new Suite(tools,new Launch(null,null,"",true),store){Width=1570,Height=900};
                suite.Show();
                T Named<T>(string name) where T:UIElement=>Descendants<T>(suite).Single(t=>AutomationProperties.GetName(t)==name);
                async Task WaitForSnapshot()
                {
                    for(int i=0;i<400;i++)
                    {
                        await Task.Delay(50);
                        if(Named<Button>("Run").IsEnabled && Named<TextBox>("Output").Text.Length>0 &&
                            Descendants<TextBlock>(suite).Any(t=>t.Text.StartsWith("Snapshot taken")))return;
                    }
                    throw new Exception("Snapshot did not complete");
                }
                foreach(string id in new[]{"system-info","task-viewer"})
                {
                    suite.Open(Find(id));
                    await WaitForSnapshot();
                    var actions=Named<ComboBox>("Action");
                    var output=Named<TextBox>("Output");
                    var grip=Named<Thumb>("Resize Output");
                    void Drag(double dx,double dy)
                    {
                        grip.RaiseEvent(new DragDeltaEventArgs(dx,dy){RoutedEvent=Thumb.DragDeltaEvent});
                        suite.UpdateLayout();
                    }
                    var initial=output.RenderSize;
                    if(initial.Width<600 || !grip.IsHitTestVisible || grip.InputHitTest(new Point(6,6))==null)
                        throw new Exception("Output grip layout");
                    Drag(56,80);
                    if(output.ActualHeight<=initial.Height || output.ActualWidth<=initial.Width)
                        throw new Exception($"Could not grow output {initial} to {output.RenderSize}");
                    Drag(-240,-150);
                    if(output.ActualHeight>=initial.Height || output.ActualWidth>=initial.Width)
                        throw new Exception($"Could not shrink output {initial} to {output.RenderSize}");
                    if(id=="system-info")
                    {
                        suite.Width=1090;
                        await Task.Delay(200);
                        if(output.ActualWidth>suite.Width-220)throw new Exception("Narrow window clipping");
                        var root=(FrameworkElement)suite.Content;
                        var image=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
                        image.Render(root);
                        var encoder=new PngBitmapEncoder();
                        encoder.Frames.Add(BitmapFrame.Create(image));
                        Directory.CreateDirectory("artifacts/test-results");
                        using var file=File.Create("artifacts/test-results/snapshot-check.png");
                        encoder.Save(file);
                        suite.Width=1570;
                    }
                    int changes=0;
                    output.TextChanged+=(_,_)=>changes++;
                    suite.Open(Find("hash-generator"));
                    await Task.Delay(200);
                    if(Named<TextBox>("Digest").Text.Length!=0 || !Named<Thumb>("Resize Digest").IsVisible)
                        throw new Exception("Hashing must remain manual with a resizable digest");
                    suite.Open(Find(id));
                    await Task.Delay(1200);
                    if(changes!=0 || !output.IsVisible)throw new Exception("Snapshot refreshed on its own");
                    Named<Button>("Run").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await WaitForSnapshot();
                    if(changes==0)throw new Exception("Manual refresh failed");
                    for(int i=1;i<actions.Items.Count;i++)
                    {
                        changes=0;
                        actions.SelectedIndex=i;
                        await WaitForSnapshot();
                        if(changes==0)throw new Exception("No snapshot after selecting action");
                    }
                    suite.CloseTool(Find(id));
                    suite.Open(Find(id));
                    await WaitForSnapshot();
                    if(Named<ComboBox>("Action").SelectedIndex!=actions.Items.Count-1)throw new Exception("Lost last action");
                    Console.WriteLine($"{id} passed for {actions.Items.Count} actions");
                }
                suite.Open(Find("generate"));
                await Task.Delay(250);
                if(Named<TextBox>("Output").Text.Length!=0)throw new Exception("Input-driven tool ran automatically");
                const string marker="synthetic-input-do-not-persist-9246";
                Named<TextBox>("Input").Text=marker;
                suite.Open(Find("passwords"));
                await Task.Delay(250);
                var generate=Named<Button>("Generate password");
                generate.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(500);
                var secret=Named<PasswordBox>("Generated password");
                if(!secret.IsVisible || secret.Password.Length!=24 ||
                    Named<TextBox>("Generated password").IsVisible)throw new Exception("Expected a concealed generated password");
                var generated=secret.Password;
                suite.Close();
                foreach(var file in dir.GetFiles())
                {
                    var saved=File.ReadAllText(file.FullName);
                    if(saved.Contains(marker)||saved.Contains(generated))throw new Exception("A tool input or password was persisted");
                }
                Console.WriteLine("Snapshot, manual refresh, tab retention and resizing passed.");
                app.Shutdown(0);
            }
            catch(Exception e){Console.Error.WriteLine(e);app.Shutdown(1);}
        };
        try{return app.Run();}finally{dir.Delete(true);}
    }
}
