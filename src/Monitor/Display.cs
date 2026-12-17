using Forge.Hardware;
using Microsoft.Win32;

namespace Forge.Monitor;

internal sealed partial class Display : Form
{
    readonly Mode mode;
    readonly History history;
    readonly Panel graph=new Chart();
    readonly ListView table=new SensorList();
    readonly Label status=new();
    readonly Label summary=new();
    readonly FlowLayoutPanel cards=new() {Dock=DockStyle.Fill,AutoScroll=true};
    readonly List<(Label Title,Label Value)> cells=[];
    readonly Dictionary<string,ListViewItem> items=[];
    readonly string cpu=(string?)Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString","")??"";
    Reading[] rows=[];
    Options prefs=new();
    Sample? sample;
    Color accent=Color.FromArgb(95,220,191);
    Color muted=Color.FromArgb(168,182,204);
    Color surface=Color.FromArgb(30,36,47);
    Font? numberFont;
    readonly Font small=new("Segoe UI",9);
    readonly Font headline=new("Segoe UI Semibold",13);

    sealed class Chart:Panel {public Chart(){DoubleBuffered=true;ResizeRedraw=true;}}
    sealed class SensorList:ListView {public SensorList(){DoubleBuffered=true;}}
    public sealed class BoundsData {public int X{get;set;} public int Y{get;set;} public int W{get;set;} public int H{get;set;}}

    public Display(Mode view,Settings store,History data,Action<Mode> open,Action configure,Action customise)
    {
        mode=view; history=data;
        var full=mode==Mode.Dashboard;
        Text="Forge Monitor"+(full?"":" · "+mode);
        BackColor=Color.FromArgb(19,23,31); ForeColor=Color.FromArgb(237,241,250);
        Font=small;
        MinimumSize=full?new(690,510):new(285,130);
        Size=full?new(945,760):new(398,333);
        StartPosition=FormStartPosition.CenterScreen;
        var key="monitor-"+mode;
        var saved=store.Load<BoundsData>(key);
        if(saved.W>=MinimumSize.Width && saved.H>=MinimumSize.Height && Screen.AllScreens.Any(s=>s.WorkingArea.Contains(saved.X+40,saved.Y+18)))
        {
            StartPosition=FormStartPosition.Manual;
            Bounds=new(saved.X,saved.Y,Math.Min(6000,saved.W),Math.Min(4000,saved.H));
        }
        FormClosing+=(_,_)=>{
            var b=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
            store.Save(key,new BoundsData {X=b.X,Y=b.Y,W=b.Width,H=b.Height});
        };
        TopMost=mode==Mode.Widget;
        if(full)
        {
            table.Dock=DockStyle.Fill;table.View=View.Details;table.FullRowSelect=true;
            table.MultiSelect=false;table.HideSelection=false;table.BorderStyle=BorderStyle.None;
            table.OwnerDraw=true;
            table.DrawColumnHeader+=(_,e)=>{
                using var fill=new SolidBrush(colours["Sidebar"]);
                e.Graphics.FillRectangle(fill,e.Bounds);
                var bounds=Rectangle.Inflate(e.Bounds,-6,0);
                TextRenderer.DrawText(e.Graphics,e.Header?.Text,Font,bounds,ForeColor,
                    TextFormatFlags.VerticalCenter | (e.ColumnIndex==0?TextFormatFlags.Left:TextFormatFlags.Right));
            };
            table.DrawSubItem+=(_,e)=>e.DrawDefault=true;
            table.HeaderStyle=ColumnHeaderStyle.Nonclickable;table.BackColor=surface;table.ForeColor=ForeColor;
            table.Columns.Add("Sensor",420);table.Columns.Add("Current",135,HorizontalAlignment.Right);
            foreach(var title in new[]{"Min","Average","Max"})table.Columns.Add(title,110,HorizontalAlignment.Right);
            table.Resize+=(_,_)=>table.Columns[0].Width=Math.Max(275,table.ClientSize.Width-492);
            table.SelectedIndexChanged+=(_,_)=>ShowSeries();
            Controls.Add(table);
            graph.Dock=DockStyle.Top;graph.Height=155;
            graph.Paint+=DrawGraph;Controls.Add(graph);
            summary.Height=40;summary.Dock=DockStyle.Top;summary.Font=headline;summary.Padding=new(14,6,0,0);
            Controls.Add(summary);
            status.Height=50;status.Dock=DockStyle.Bottom;status.ForeColor=muted;status.Padding=new(12,5,8,0);
            Controls.Add(status);
        }
        else
        {
            Controls.Add(cards);cards.Resize+=(_,_)=>SizeCells();
        }
        
        Button Command(string text,Action action)
        {
            var b=new Button {Text=text,FlatStyle=FlatStyle.Flat,AutoSize=true,ForeColor=accent,BackColor=surface,Height=29,Width=50};
            b.FlatAppearance.BorderSize=0;
            b.Click+=(_,_)=>action();commands.Controls.Add(b);
            return b;
        }
        Command("Settings",configure);
        Command(full?"Appearance":"Style",customise);
        if(full)
        {
            Command("Compact",()=>open(Mode.Compact));Command("Widget",()=>open(Mode.Widget));
            overlayButton=Command("Overlay",()=>open(Mode.Overlay));
            Command("Tray",()=>{open(Mode.Tray);Close();});
            var label=new Label {Text=cpu.Trim(),AutoSize=true,ForeColor=muted,Margin=new(15,9,0,0)};
            commands.Controls.Add(label);
        }
        else
        {
            Command("Dashboard",()=>open(Mode.Dashboard));
            overlayButton=Command("Overlay",()=>open(Mode.Overlay));
            Command("Tray",()=>{open(Mode.Tray);Close();});
        }
        Controls.Add(commands);
        BindMenu(open,configure,customise);
        Resize+=(_,_)=>{if(WindowState!=FormWindowState.Minimized && sample!=null)RefreshSample(sample,prefs);};
    }

    internal static IEnumerable<Reading> Selected(Reading[] values,Options p)
    {
        if(p.Selected.Length==0)return values.Where(r=>r.Name is "CPU utilisation" or "RAM utilisation" or "Disk total read" or "Disk total write" ||
            (r.Name.StartsWith("GPU 0 ") && (r.Name.EndsWith("Temperature")||r.Name.EndsWith("Busiest engine"))));
        return p.Selected.Select(n=>values.FirstOrDefault(r=>r.Name==n)).OfType<Reading>();
    }

    void SizeCells()
    {
        foreach(Control c in cards.Controls)c.Width=Math.Max(115,(cards.ClientSize.Width-18)/(mode==Mode.Widget?Math.Min(prefs.WidgetColumns,Math.Max(1,cards.ClientSize.Width/145)):1)-6);
    }

    public void RefreshSample(Sample current,Options options)
    {
        sample=current;prefs=options;
        if(WindowState==FormWindowState.Minimized)return;
        rows=current.Rows;
        ConfigureMode();
        if(mode!=Mode.Dashboard)
        {
            if(mode==Mode.Widget)Opacity=SystemInformation.HighContrast?1:prefs.WidgetOpacityPercent/100d;
            var selected=Selected(rows,prefs).ToArray();
            var count=Math.Max(1,selected.Length);
            if(count!=cells.Count)
            {
                cards.SuspendLayout();
                while(cards.Controls.Count>0)cards.Controls[0].Dispose();
                cells.Clear();
                for(int i=0;i<count;i++)
                {
                    var card=new Panel {BackColor=prefs.TextOnly?BackColor:surface,Padding=new(8,0,8,0)};
                    var name=new Label {Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
                    var value=new Label {Dock=DockStyle.Right,ForeColor=accent,Font=numberFont,TextAlign=ContentAlignment.MiddleRight};
                    card.Controls.Add(name);card.Controls.Add(value);
                    cards.Controls.Add(card);cells.Add((name,value));
                }
                SizeCells();cards.ResumeLayout();
            }
            for(int i=0;i<count;i++)
            {
                var (title,value)=cells[i];
                bool stack=mode==Mode.Widget && prefs.WidgetColumns>1;
                value.Parent!.Height=Math.Max(30,numberFont!.Height+10)+(stack?20:0);
                value.Dock=stack?DockStyle.Bottom:DockStyle.Right;
                if(stack)value.Height=numberFont!.Height+4;
                else value.Width=Math.Min(210,numberFont!.Height*5);
                title.Text=selected.Length==0?"No readings yet":CompactLabel(selected[i],prefs);
                value.Text=selected.Length==0?"":Format(selected[i]);
                if(selected.Length>0)value.ForeColor=Colour(selected[i]);
            }
            return;
        }

        table.BeginUpdate();
        foreach(var key in items.Keys.Except(rows.Select(r=>r.Name)).ToArray()){items[key].Remove();items.Remove(key);}
        foreach(var r in rows)
        {
            if(!items.TryGetValue(r.Name,out var item))
            {
                item=new ListViewItem(new[]{r.Name,"","","",""}) {UseItemStyleForSubItems=false};
                item.SubItems[1].ForeColor=accent;
                items.Add(r.Name,item);table.Items.Add(item);
            }
            var series=Series(r.Name);
            item.Tag=r.Name;
            item.Text=LabelFor(r,prefs);item.SubItems[1].ForeColor=Colour(r);
            item.SubItems[1].Text=Format(r);
            if(r.IsCapacity||series.Count==0)continue;
            var stats=new[]{series.Min(x=>x.Value),series.Average(x=>x.Value),series.Max(x=>x.Value)};
            for(int i=0;i<3;i++)item.SubItems[i+2].Text=(r with {Value=stats[i]}).Convert(prefs.Fahrenheit).ToString("F"+prefs.Precision);
        }
        if(table.SelectedItems.Count==0 && table.Items.Count>0)table.Items[0].Selected=true;
        table.EndUpdate();
        status.Text=$"{current.Status}    ·    {rows.Length} sensors    ·    {prefs.IntervalMs} ms    ·    {prefs.HistoryMinutes} min history\nOnly reported readings appear. CPU temperatures and board sensors may require an external provider or additional privileges.";
        ShowSeries();
    }

    Reading? Current=>table.SelectedItems.Count==1?rows.FirstOrDefault(r=>r.Name==table.SelectedItems[0].Tag as string):rows.FirstOrDefault();
    void ShowSeries()
    {
        var reading=Current;
        summary.Text=reading is {} r?LabelFor(r,prefs)+"      "+Format(r):"Waiting for readings…";
        graph.Visible=reading is {IsCapacity:false};
        if(graph.Visible)graph.Invalidate();
    }

    // A shorter preview interval must not discard history needed after Cancel.
    IReadOnlyCollection<(DateTime Time,double Value)> Series(string name)
    {
        var series=history.Get(name);
        var start=sample!.Time.AddMinutes(-prefs.HistoryMinutes);
        if(series.Count==0 || series.First().Time>=start)return series;
        return series.Where(p=>p.Time>=start).ToArray();
    }

    void DrawGraph(object? sender,PaintEventArgs e)
    {
        if(Current is not {IsCapacity:false} r || !Visible || WindowState==FormWindowState.Minimized)return;
        var series=Series(r.Name);
        if(series.Count==0)return;
        var width=graph.Width-85;var height=graph.Height-39;
        double min=r.Unit=="%"?0:series.Min(p=>p.Value);
        double max=Math.Max(min+1,r.Unit=="%"?100:series.Max(p=>p.Value));
        using var guide=new Pen(colours["Border"]);
        using var pen=new Pen(prefs.Colours.ContainsKey(r.Name)?Colour(r):prefs.GraphColour==""?colours["Graph"]:Forge.Look.Palette.Hex(prefs.GraphColour),prefs.LineWidth);
        using var brush=new SolidBrush(muted);
        var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        for(int i=0;i<=4;i++)
        {
            var y=10+i*height/4;
            if(prefs.Grid)g.DrawLine(guide,62,y,width+62,y);
            var number=(r with {Value=max-i*(max-min)/4}).Convert(prefs.Fahrenheit);
            g.DrawString(number.ToString("0.##"),small,brush,8,y-7);
        }
        g.DrawString($"−{prefs.HistoryMinutes} min",small,brush,60,height+13);
        g.DrawString("Now",small,brush,width+33,height+13);
        PointF? previous=null;
        DateTime? last=null;
        foreach(var p in series)
        {
            var x=62+width*(1-(sample!.Time-p.Time).TotalMinutes/prefs.HistoryMinutes);
            var point=new PointF((float)x,(float)(10+height*(max-p.Value)/(max-min)));
            if(previous.HasValue && (p.Time-last!.Value).TotalMilliseconds<prefs.IntervalMs*2.5){
                if(prefs.Fill)
                {
                    using var fill=new SolidBrush(Color.FromArgb(65,pen.Color));
                    g.FillPolygon(fill,new PointF[]{previous.Value,point,new(point.X,height+10),new(previous.Value.X,height+10)});
                }
                g.DrawLine(pen,previous.Value,point);
            }
            previous=point;last=p.Time;
        }
        if(previous is {} end)g.DrawEllipse(pen,end.X-2,end.Y-2,4,4);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if(disposing)
        {
            themedFont?.Dispose();themeHeader?.Dispose();shortcuts.Dispose();
            numberFont?.Dispose();small.Dispose();headline.Dispose();
            graph.Dispose();table.Dispose();cards.Dispose();status.Dispose();summary.Dispose();
        }
    }
}
