using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Forge;
using Forge.Look;
using Forge.Monitor;

internal static class MonitorAppearance
{
    public static int Run()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        var errors=new List<Exception>();
        Application.ThreadException+=(_,e)=>errors.Add(e.Exception);
        var temp=Directory.CreateTempSubdirectory();
        try
        {
            var store=new Settings(temp.FullName);
            var sample=new Sample(DateTime.UtcNow,[new("CPU utilisation",25,"%"),new("RAM utilisation",40,"%")],"Test");
            var history=new History();
            history.Add(sample.Time,sample.Rows,5);
            var views=new List<Display>();
            Theme current=new();
            void Preview(Theme t)
            {
                current=t;
                foreach(var view in views)view.Apply(t);
            }
            void Edit()=>Editor.Show(views[0].Handle,store,"Monitor",Preview);
            void Check(string step)
            {
                foreach(var view in views)view.Refresh();
                if(errors.Count>0)throw new AggregateException(step,errors);
                foreach(var view in views)
                    foreach(var control in Children(view).Prepend(view))
                        _=control.Font.Height; // Also check hidden controls before they become visible.
            }
            foreach(var mode in new[]{Mode.Dashboard,Mode.Compact,Mode.Widget})
            {
                var view=new Display(mode,store,history,_=>{},()=>{},Edit);
                views.Add(view);
                view.Apply(current);
                view.RefreshSample(sample,new Options{Topmost=false});
                view.Show();
            }
            Check("Initial render");
            foreach(var apply in new[]{false,true,false})
            {
                var before=Library.Read(store).For("Monitor");
                using var timer=new Timer{Interval=90};
                bool opened=false;
                timer.Tick+=(_,_)=>{
                    var editor=Application.OpenForms.Cast<Form>().SingleOrDefault(f=>f.Text.Contains("Appearance"));
                    if(editor==null)return;
                    timer.Stop();
                    opened=true;
                    try
                    {
                        Check("Opening Appearance");
                        var controls=Children(editor).ToArray();
                        ComboBox Combo(string name)=>controls.OfType<ComboBox>().Single(c=>c.AccessibleName==name);
                        Combo("Theme scope").SelectedIndex=1;
                        foreach(var style in Enum.GetValues<Style>())
                        {
                            controls.OfType<Button>().Single(b=>b.Text==style.ToString()).PerformClick();
                            Check(style.ToString());
                            Combo("Colour scheme").SelectedIndex=(int)Scheme.OledBlack;
                            Check(style+" palette change");
                        }
                        controls.OfType<Button>().Single(b=>b.Text==(apply?"Apply":"Cancel")).PerformClick();
                    }
                    catch(Exception ex){errors.Add(ex);editor.Close();}
                };
                timer.Start();
                Children(views[0]).OfType<Button>().Single(b=>b.Text=="Appearance").PerformClick();
                if(!opened)throw new Exception("Appearance did not open");
                Check(apply?"Apply":"Cancel");
                var expected=apply?Theme.Preset(Style.Minimal) with {Scheme=Scheme.OledBlack}:before;
                if(current!=expected || Library.Read(store).For("Monitor")!=expected)
                    throw new Exception("Incorrect preview or stored theme");
            }
            foreach(var scale in new[]{80,150,100})
            {
                Preview(current with {ScalePercent=scale});
                Preview(current with {});
                foreach(var view in views)view.RefreshSample(sample,new Options {Topmost=false,TextOnly=true});
                Check("Scale and preference change");
            }
            foreach(var view in views)view.Close();
            if(errors.Count>0)throw new AggregateException("Shutdown",errors);
            Console.WriteLine("Monitor live appearance checks passed.");
            return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(errors.FirstOrDefault()??ex);return 1;}
        finally
        {
            foreach(var f in Application.OpenForms.Cast<Form>().ToArray())f.Dispose();
            temp.Delete(true);
        }
    }

    static IEnumerable<Control> Children(Control parent)=>
        parent.Controls.Cast<Control>().SelectMany(c=>Children(c).Prepend(c));
}
