using System.ComponentModel;
using System.Runtime.InteropServices;
using Forge.Hardware;
using Forge.Look;

namespace Forge.Monitor;

public sealed class DisplayChoices : StringConverter
{
    public override bool GetStandardValuesSupported(ITypeDescriptorContext? context)=>true;
    public override bool GetStandardValuesExclusive(ITypeDescriptorContext? context)=>true;
    public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext? context)=>
        new(Screen.AllScreens.Select(s=>s.DeviceName).Prepend("Primary").ToArray());
}

// One non-activating, click-through surface. Sampling stays in the Monitor session.
internal sealed class Overlay : Form
{
    const int Layered=0x80000, Transparent=0x20, NoActivate=0x08000000, ToolWindow=0x80;
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(nint hwnd,uint key,byte alpha,uint flags);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint hwnd,nint after,int x,int y,int cx,int cy,uint flags);

    Options prefs;
    Theme theme;
    Palette palette;
    Reading[] readings=[];
    Font? labelFont,valueFont;
    int rowHeight,columnWidth,rowsPerColumn,gap,columns;
    nint foreground;

    public Overlay(Theme initial,Options options,Sample sample)
    {
        prefs=options;
        theme=initial;
        palette=new(initial);
        readings=Display.Selected(sample.Rows,prefs).ToArray();
        BackColor=palette["Canvas"];
        Text="Forge Monitor · Overlay";
        StartPosition=FormStartPosition.Manual;
        FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;
        DoubleBuffered=true;
        AutoScaleMode=AutoScaleMode.None;
        Shown+=(_,_)=>Arrange();
        DpiChanged+=(_,_)=>BeginInvoke(()=>{if(!IsDisposed)Arrange();});
        Arrange();
    }
    protected override bool ShowWithoutActivation=>true;
    protected override CreateParams CreateParams
    {
        get
        {
            var p=base.CreateParams;
            p.ExStyle|=Layered|Transparent|NoActivate|ToolWindow;
            return p;
        }
    }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        PinWithoutFocus();
        SetOpacity();
    }
    // Form.TopMost can activate a new form during handle creation.
    void PinWithoutFocus()=>SetWindowPos(Handle,-1,0,0,0,0,0x13); // NOSIZE | NOMOVE | NOACTIVATE
    void SetOpacity()
    {
        var percent=SystemInformation.HighContrast?100:prefs.OverlayOpacityPercent;
        if(IsHandleCreated)SetLayeredWindowAttributes(Handle,0,(byte)((percent*255+50)/100),2);
    }

    public void Configure(Theme next,Options options,Sample sample)
    {
        theme=next;
        prefs=options;
        palette=new(next);
        BackColor=palette["Canvas"];
        SetOpacity();
        readings=Display.Selected(sample.Rows,prefs).ToArray();
        Arrange();
    }

    public void RefreshSample(Sample sample)
    {
        var previous=readings.Length;
        readings=Display.Selected(sample.Rows,prefs).ToArray();
        if(previous!=readings.Length)Arrange();
        else Invalidate();
        // Reassert the topmost position once on foreground changes, without taking focus.
        var active=GetForegroundWindow();
        if(active!=foreground && IsHandleCreated)
        {
            foreground=active;
            PinWithoutFocus();
        }
    }

    internal static Rectangle Place(Rectangle screen,Size size,Options options)
    {
        int w=Math.Min(screen.Width,size.Width),h=Math.Min(screen.Height,size.Height);
        int x=Math.Clamp(options.OverlayX,0,screen.Width-w);
        int y=Math.Clamp(options.OverlayY,0,screen.Height-h);
        bool right=options.OverlayCorner is OverlayCorner.TopRight or OverlayCorner.BottomRight;
        bool bottom=options.OverlayCorner is OverlayCorner.BottomLeft or OverlayCorner.BottomRight;
        return new(right?screen.Right-x-w:screen.Left+x,bottom?screen.Bottom-y-h:screen.Top+y,w,h);
    }

    public void Arrange()
    {
        var screen=Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==prefs.OverlayDisplay)??Screen.PrimaryScreen;
        if(screen==null)return;
        var area=screen.Bounds;
        float scale=prefs.OverlayScalePercent/100f*DeviceDpi/96f;
        float textScale=theme.ScalePercent/100f*scale;
        labelFont?.Dispose();
        valueFont?.Dispose();
        labelFont=new Font(theme.Typeface,Math.Max(9,theme.FontSize*textScale),FontStyle.Regular,GraphicsUnit.Pixel);
        valueFont=new Font(theme.Style==Style.Technical?theme.Monospace:theme.Typeface,
            Math.Max(10,prefs.FontPoints*4f/3*textScale),FontStyle.Bold,GraphicsUnit.Pixel);
        gap=Math.Max(2,(int)Math.Round(3*scale));
        rowHeight=Math.Max(labelFont.Height,valueFont.Height)+4*gap;
        int count=Math.Max(readings.Length,1);
        rowsPerColumn=Math.Clamp((area.Height-gap)/(rowHeight+2*gap),1,count);
        columns=Math.Min((count+rowsPerColumn-1)/rowsPerColumn,Math.Max(1,area.Width/(int)(180*scale)));
        columnWidth=Math.Min(area.Width/columns,Math.Max(180,(int)Math.Round(prefs.OverlayWidth*scale)));
        Bounds=Place(area,new Size(columns*columnWidth,rowsPerColumn*(rowHeight+2*gap)),prefs);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if(labelFont==null||valueFont==null)return;
        var g=e.Graphics;
        using var background=new SolidBrush(prefs.TextOnly?BackColor:palette["Surface"]);
        const TextFormatFlags flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|
            TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding;
        int slots=rowsPerColumn*columns;
        for(int i=0;i<Math.Min(slots,Math.Max(1,readings.Length));i++)
        {
            var row=new Rectangle(i/rowsPerColumn*columnWidth+gap,i%rowsPerColumn*(rowHeight+2*gap)+gap,
                columnWidth-2*gap,rowHeight);
            g.FillRectangle(background,row);
            row.Inflate(-3*gap,0);
            if(readings.Length==0 || (i==slots-1 && readings.Length>slots))
            {
                string note=readings.Length==0?"No readings yet":$"+ {readings.Length-i} more · reduce overlay size";
                TextRenderer.DrawText(g,note,labelFont,row,palette["Text"],flags);
                continue;
            }
            var r=readings[i];
            var value=Display.Format(r,prefs);
            int width=TextRenderer.MeasureText(g,value,valueFont,Size.Empty,flags).Width+gap;
            TextRenderer.DrawText(g,value,valueFont,row,Display.Colour(r,prefs,palette),flags|TextFormatFlags.Right);
            row.Width-=width+gap;
            if(row.Width>0)TextRenderer.DrawText(g,Display.CompactLabel(r,prefs),labelFont,row,palette["Text"],flags);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if(disposing){labelFont?.Dispose();valueFont?.Dispose();}
        base.Dispose(disposing);
    }
}
