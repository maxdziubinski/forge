using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Forge;
using Forge.Look;
using Forge.Monitor;
using Forge.Hardware;

internal static class MonitorOverlay
{
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint hwnd,nint after,int x,int y,int width,int height,uint flags);
    [DllImport("user32.dll")] static extern int GetWindowLongW(nint hwnd,int index);
    [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(nint hwnd,out uint key,out byte alpha,out uint flags);
    static IEnumerable<Control> Children(Control parent)=>
        parent.Controls.Cast<Control>().SelectMany(c=>Children(c).Prepend(c));
    static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Pump(int ms)
    {
        var end=Environment.TickCount64+ms;
        do {Application.DoEvents();System.Threading.Thread.Sleep(10);}while(Environment.TickCount64<end);
    }
    static void Capture(Form form,string name)
    {
        using var bitmap=new Bitmap(form.Width,form.Height);
        form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.Size));
        bitmap.Save(Path.Combine("artifacts","test-results",name+".png"),System.Drawing.Imaging.ImageFormat.Png);
    }

    public static int Run()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        var temp=Directory.CreateTempSubdirectory();
        try
        {
            Directory.CreateDirectory("artifacts/test-results");
            var store=new Settings(temp.FullName);
            var area=new Rectangle(-1920,-200,1920,1080);
            foreach(var corner in Enum.GetValues<OverlayCorner>())
            {
                var o=new Options {OverlayCorner=corner,OverlayX=37,OverlayY=24};
                var rect=Overlay.Place(area,new Size(310,150),o);
                Require(area.Contains(rect) && (rect.Left==-1883 || rect.Right==-37) &&
                    (rect.Top==-176 || rect.Bottom==856),"Corner position");
                Require(Overlay.Place(area,new Size(2500,3000),o)==area,"Oversize clamp");
            }
            using var sensors=new Sensors();
            Pump(1100);
            var available=sensors.Read();
            var ordered=new[]{"CPU utilisation",available.FirstOrDefault(r=>r.Name.StartsWith("GPU 0 ") && r.Name.EndsWith("/ Temperature"))?.Name,
                "RAM used",available.FirstOrDefault(r=>r.Name.StartsWith("GPU 0 ") && r.Name.EndsWith("/ Dedicated usage"))?.Name};
            var options=new Options { Selected=ordered.OfType<string>().ToArray() };
            using var session=new Session(store,options,"Forge.Test."+Guid.NewGuid());
            session.Open(Mode.Dashboard);
            Pump(1800);
            var dashboard=Application.OpenForms.OfType<Display>().Single();
            var table=Children(dashboard).OfType<ListView>().Single();
            var chart=dashboard.Controls.OfType<Panel>().Single(p=>p.Dock==DockStyle.Top && p is not FlowLayoutPanel);
            void Select(string name)
            {
                var row=table.Items.Cast<ListViewItem>().Single(i=>i.Text==name);
                row.Selected=true;row.EnsureVisible();Pump(100);
            }
            string capacity=table.Items.Cast<ListViewItem>().FirstOrDefault(i=>i.Text.EndsWith(@"\ capacity"))?.Text??"RAM total";
            Select(capacity);
            Require(!chart.Visible && table.SelectedItems[0].SubItems[2].Text=="","Capacity graph or history still shown");
            Capture(dashboard,"capacity");
            Select("RAM used");
            Require(chart.Visible,"Usage chart not restored");
            var toggle=Children(dashboard).OfType<Button>().Single(b=>b.Text=="Overlay");
            toggle.PerformClick();
            var afterShow=GetForegroundWindow();
            Pump(150);
            session.Open(Mode.Overlay);
            var overlay=Application.OpenForms.OfType<Overlay>().Single();
            Require(afterShow!=overlay.Handle && GetForegroundWindow()!=overlay.Handle && !overlay.ContainsFocus,"Overlay stole focus");
            Require(!overlay.ShowInTaskbar && (GetWindowLongW(overlay.Handle,-20)&0x8080028)==0x8080028,
                "Missing layered, click-through or no-activate style");
            Capture(overlay,"overlay");
            session.Open(Mode.Compact);
            var compact=Application.OpenForms.OfType<Display>().Single(w=>w.Text.EndsWith("Compact"));
            Capture(compact,"compact");
            var expected=Display.Selected(available.ToArray(),options).Select(r=>Display.CompactLabel(r,options)).ToArray();
            var actual=Children(compact).OfType<Label>().Where(l=>l.Dock==DockStyle.Fill).Select(l=>l.Text);
            Require(actual.SequenceEqual(expected),"Compact selection mismatch");
            compact.Close();
            var initial=overlay.Size;
            Exception? error=null;
            using var timer=new Timer {Interval=250};
            timer.Tick+=(_,_)=>{
                timer.Stop();
                var dialog=Application.OpenForms.Cast<Form>().Single(f=>f.Text=="Monitor preferences");
                try
                {
                    var grid=Children(dialog).OfType<MonitorPreferences>().Single();
                    var editors=Children(grid).ToArray();
                    var numbers=editors.OfType<NumericUpDown>().ToDictionary(n=>n.Name);
                    foreach(var property in typeof(Options).GetProperties().Where(p=>p.PropertyType==typeof(int)))
                    {
                        var number=numbers[property.Name];
                        var value=number.Value;
                        number.Value=number.Minimum;
                        number.DownButton();
                        Require(number.Value==number.Minimum,"Minimum "+property.Name);
                        number.UpButton();
                        Require(number.Value==number.Minimum+number.Increment,"Step "+property.Name);
                        number.Value=number.Maximum;
                        number.UpButton();
                        Require(number.Value==number.Maximum,"Maximum "+property.Name);
                        number.Value=value;
                    }
                    var category=editors.OfType<Button>().Single(b=>b.AccessibleName=="Overlay");
                    Require(Palette.Contrast(category.ForeColor,category.BackColor)>=4.5,"Category contrast");
                    category.PerformClick();
                    Require(!numbers["OverlayScalePercent"].Visible,"Collapse failed");
                    category.PerformClick();
                    numbers["OverlayScalePercent"].Focus();
                    dialog.Update();
                    Capture(dialog,"preferences");
                    editors.OfType<ComboBox>().Single(c=>c.Name=="OverlayCorner").SelectedItem=OverlayCorner.BottomLeft;
                    numbers["OverlayOpacityPercent"].Value=66;
                    numbers["OverlayOpacityPercent"].DownButton();
                    numbers["OverlayScalePercent"].Value=124;
                    numbers["OverlayScalePercent"].UpButton();
                    numbers["OverlayX"].Value=75;numbers["OverlayY"].Value=80;
                    Require(overlay.Left==Screen.PrimaryScreen!.Bounds.Left+75 && overlay.Width>initial.Width,"Live size and position");
                    Require(GetLayeredWindowAttributes(overlay.Handle,out _,out var liveAlpha,out _) &&
                        liveAlpha==(SystemInformation.HighContrast?255:166),"Live opacity");
                    Require(!File.Exists(Path.Combine(temp.FullName,"monitor.json")),"Preview wrote settings");
                    Children(dialog).OfType<Button>().Single(b=>b.Text=="Save").PerformClick();
                }
                catch(Exception e){error=e;dialog.Close();}
            };
            timer.Start();
            Children(dashboard).OfType<Button>().Single(b=>b.Text=="Settings").PerformClick();
            if(error!=null)throw error;
            Pump(200);
            Require(!overlay.ContainsFocus,"Overlay took focus after preferences");
            var screen=Screen.PrimaryScreen!.Bounds;
            Require(overlay.Left==screen.Left+75 && overlay.Bottom==screen.Bottom-80 && overlay.Width>initial.Width,"Overlay size or position");
            Require(GetLayeredWindowAttributes(overlay.Handle,out _,out var alpha,out _)&&alpha==(SystemInformation.HighContrast?255:166),"Overlay opacity");
            Require(store.Load<Options>("monitor").Selected.SequenceEqual(options.Selected),"Lost compact order");
            var savedBounds=overlay.Bounds;
            using var cancelTimer=new Timer {Interval=100};
            cancelTimer.Tick+=(_,_)=>{
                cancelTimer.Stop();
                var dialog=Application.OpenForms.Cast<Form>().Single(f=>f.Text=="Monitor preferences");
                try
                {
                    var controls=Children(dialog).ToArray();
                    controls.OfType<NumericUpDown>().Single(n=>n.Name=="OverlayWidth").Value=260;
                    controls.OfType<NumericUpDown>().Single(n=>n.Name=="OverlayOpacityPercent").Value=35;
                    controls.OfType<TextBox>().Single(t=>t.PlaceholderText=="Display label").Text="Preview only";
                    Require(overlay.Width<savedBounds.Width && table.Items.Cast<ListViewItem>().Any(i=>i.Text=="Preview only"),"Live preview");
                    controls.OfType<Button>().Single(b=>b.Text=="Cancel").PerformClick();
                }
                catch(Exception e){error=e;dialog.Close();}
            };
            cancelTimer.Start();
            Children(dashboard).OfType<Button>().Single(b=>b.Text=="Settings").PerformClick();
            if(error!=null)throw error;
            Require(overlay.Bounds==savedBounds && GetLayeredWindowAttributes(overlay.Handle,out _,out var restored,out _) && restored==alpha &&
                !table.Items.Cast<ListViewItem>().Any(i=>i.Text=="Preview only") && store.Load<Options>("monitor").OverlayOpacityPercent==65,
                "Cancel did not restore preferences");
            using(var behind=new Form {StartPosition=FormStartPosition.Manual,FormBorderStyle=FormBorderStyle.None,Bounds=screen,
                Text="Forge borderless overlay test",ShowInTaskbar=false})
            {
                behind.Show();
                // Other desktop apps may be above a non-foreground test process.
                // Place only our test surface immediately behind our overlay.
                Require(SetWindowPos(behind.Handle,overlay.Handle,0,0,0,0,0x13),"Could not stack test windows");
                Pump(250);
                void CheckInput()
                {
                    var point=new Point(overlay.Left+30,overlay.Top+15);
                    var hit=WindowFromPoint(point);
                    Require(hit==behind.Handle,$"Hit test at {point} reached {hit}, expected window {behind.Handle} {behind.Bounds}, overlay {overlay.Handle} {overlay.Bounds}");
                }
                CheckInput();
                Require((GetWindowLongW(overlay.Handle,-20)&8)!=0,"Overlay lost topmost status");
                var opaque=new Options {OverlayOpacityPercent=100,OverlayCorner=OverlayCorner.BottomLeft,
                    OverlayX=75,OverlayY=80,OverlayDisplay="Disconnected",Selected=options.Selected};
                foreach(var style in Enum.GetValues<Style>())
                {
                    overlay.Configure(Theme.Preset(style),opaque,new Sample(DateTime.UtcNow,available.ToArray(),"Test"));
                    overlay.Refresh();
                    CheckInput();
                    Require(!overlay.ContainsFocus,"Theme change stole focus");
                }
            }
            toggle.PerformClick();
            Require(overlay.IsDisposed,"Overlay toggle did not close");
            session.Open(Mode.Overlay);
            dashboard.Close();
            Pump(180);
            var remaining=Application.OpenForms.OfType<Overlay>().Single();
            Require(remaining.Visible,"Overlay closed with dashboard");
            remaining.Close();
            Console.WriteLine("Capacity, settings, overlay placement, click-through, focus and lifecycle passed.");
            return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        finally
        {
            foreach(var f in Application.OpenForms.Cast<Form>().ToArray())f.Dispose();
            temp.Delete(true);
        }
    }
}
