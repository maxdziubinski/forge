namespace Forge.Look;

public static class Editor
{
    sealed class Owner(nint handle) : IWin32Window {public nint Handle=>handle;}

    public static void Show(nint handle,Settings store,string? module,Action<Theme> apply)
    {
        var lib=Library.Read(store);
        var initial=lib.For(module) with {};
        bool local=module!=null && lib.Overrides.ContainsKey(module);
        var value=initial with {};
        using var window=new Form {Text="Settings  /  Appearance",MinimumSize=new(720,620),Size=new(815,735),
            StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,AutoScaleMode=AutoScaleMode.Dpi};
        var header=new FlowLayoutPanel {Dock=DockStyle.Top,Height=85,Padding=new(10),AutoScroll=true};
        var controls=new FlowLayoutPanel {Dock=DockStyle.Bottom,Height=57,Padding=new(10),AutoScroll=true};
        var grid=new PropertyGrid {Dock=DockStyle.Fill,ToolbarVisible=false,HelpVisible=true};
        var preview=new Panel {Dock=DockStyle.Top,Height=80};
        var note=new Label {Dock=DockStyle.Top,Height=30,Text="   Advanced   ·   Colours use six hex digits. Blank inherits the scheme. Select a property to reset it."};
        var choicesBar=new FlowLayoutPanel {Dock=DockStyle.Top,Padding=new(10,4,5,4),Height=86,AutoScroll=true,WrapContents=false};
        window.Controls.AddRange([grid,note,preview,header,choicesBar,controls]);
        ComboBox Combo(IEnumerable<string> choices,int width)
        {
            var c=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Width=width};
            c.Items.AddRange(choices.Cast<object>().ToArray()); header.Controls.Add(c);return c;
        }
        var scope=Combo(module==null?["Global"]:["Global","Override "+module],165);
        var style=Combo(Enum.GetNames<Style>(),130);
        var scheme=Combo(Enum.GetNames<Scheme>(),160);
        var saved=Combo(lib.Saved.Keys,175);
        saved.AccessibleName="Saved themes";
        saved.Enabled=lib.Saved.Count!=0;
        style.AccessibleName="Interface style";scheme.AccessibleName="Colour scheme";scope.AccessibleName="Theme scope";
        foreach(var design in Enum.GetValues<Style>())
        {
            var preset=Theme.Preset(design);
            var palette=new Palette(preset);
            var tile=new Button {Text=design.ToString(),Size=new(119,68),FlatStyle=FlatStyle.Flat,BackColor=palette["Canvas"],ForeColor=palette["Text"],TextAlign=ContentAlignment.BottomCenter};
            tile.FlatAppearance.BorderColor=palette["Border"];
            tile.Paint+=(_,e)=>{
                using var surface=new SolidBrush(palette["Surface"]);
                using var detail=new SolidBrush(palette["Muted"]);
                using var accent=new SolidBrush(palette["Accent"]);
                using var edge=new Pen(palette["Border"]);
                var g=e.Graphics;
                g.ScaleTransform(tile.ClientSize.Width/119f,tile.ClientSize.Height/68f);
                g.FillRectangle(surface,9,6,101,38);
                if(preset.Traditional)
                {
                    g.FillRectangle(accent,9,6,101,6);
                    for(int x=13;x<99;x+=20)g.FillRectangle(detail,x,15,13,2);
                    g.DrawRectangle(edge,12,21,94,18);
                    if(design==Style.Retro)ControlPaint.DrawBorder3D(g,new(70,24,33,13),Border3DStyle.Raised);
                }
                else
                {
                    var margin=design==Style.Minimal?14:43;
                    if(design!=Style.Minimal)
                    {
                        g.FillRectangle(accent,12,10,24,5);
                        for(int y=20;y<40;y+=7)g.FillRectangle(detail,12,y,20,2);
                    }
                    for(int y=11;y<32;y+=preset.Dense?5:9)g.FillRectangle(detail,margin,y,103-margin,2);
                    g.FillRectangle(accent,margin,34,26,6);
                }
            };
            tile.Click+=(_,_)=>{value=Theme.Preset(design);style.SelectedIndex=(int)design;Sync();};
            choicesBar.Controls.Add(tile);
        }
        var name=new TextBox {Width=160,PlaceholderText="Custom theme name",MaxLength=48};
        header.Controls.Add(name);
        bool loading=false;
        void Sync()
        {
            loading=true;
            scope.SelectedIndex=local?1:0;
            style.SelectedIndex=(int)value.Style;
            scheme.SelectedIndex=(int)value.Scheme;
            grid.SelectedObject=value;
            grid.Refresh();
            var p=new Palette(value);
            preview.BackColor=p["Canvas"];
            preview.Invalidate();
            foreach(Control c in new Control[]{window,header,controls,note,grid,choicesBar}){c.BackColor=p["Sidebar"];c.ForeColor=p["Text"];}
            grid.ViewBackColor=p["Input"];grid.ViewForeColor=p["Text"];grid.CategoryForeColor=p["Accent"];
            grid.LineColor=p["Sidebar"];grid.HelpBackColor=p["Sidebar"];grid.HelpForeColor=p["Text"];
            foreach(Control c in header.Controls.Cast<Control>().Concat(controls.Controls.Cast<Control>()))
            {c.BackColor=p["Surface"];c.ForeColor=p["Text"];if(c is Button b)b.FlatStyle=FlatStyle.Flat;}
            apply(value with {});
            loading=false;
        }
        preview.Paint+=(_,e)=>{
            var p=new Palette(value);
            using var font=new Font(value.Typeface,Math.Min(13,value.FontSize*.75f));
            using var mono=new Font(value.Monospace,10);
            using var surface=new SolidBrush(p["Surface"]);
            using var button=new SolidBrush(p["Primary"]);
            using var border=new Pen(p["Border"],Math.Max(1,value.BorderWidth));
            using var text=new SolidBrush(p["Text"]);
            using var graph=new Pen(p["Graph"],2);
            var g=e.Graphics;int w=preview.Width-32;g.ScaleTransform(1,.87f);
            g.FillRectangle(surface,16,6,w,78);
            g.DrawRectangle(border,16,6,w,78);
            g.DrawString(value.Style+"   /   "+value.Scheme,font,text,30,14);
            g.DrawString("SHA-256   8f43  ae62",mono,text,30,50);
            g.DrawLines(graph,new Point[]{new(300,55),new(335,37),new(359,62),new(398,22),new(445,51)});
            var rect=new Rectangle(w-136,24,130,39);
            g.FillRectangle(button,rect);
            if(value.Style==Style.Retro)ControlPaint.DrawBorder3D(g,rect,Border3DStyle.Raised);
            else g.DrawRectangle(border,rect);
            g.DrawString("Generate",font,text,w-119,32);
        };
        scope.SelectedIndexChanged+=(_,_)=>{if(!loading){local=scope.SelectedIndex==1;value=(local?lib.For(module):lib.Global) with {};Sync();}};
        style.SelectedIndexChanged+=(_,_)=>{if(!loading){value=Theme.Preset((Style)style.SelectedIndex);Sync();}};
        scheme.SelectedIndexChanged+=(_,_)=>{if(!loading){value.Scheme=(Scheme)scheme.SelectedIndex;Sync();}};
        saved.SelectedIndexChanged+=(_,_)=>{
            if(!loading && saved.SelectedItem is string s){name.Text=s;value=lib.Saved[s] with {};Sync();}
        };
        grid.PropertyValueChanged+=(_,e)=>{
            if(!value.Valid())
            {
                e.ChangedItem?.PropertyDescriptor?.SetValue(value,e.OldValue);
                MessageBox.Show(window,"Invalid value or outside the safe range. The previous value was restored.");
            }
            Sync();
        };
        Button Add(FlowLayoutPanel panel,string title,Action action)
        {
            var b=new Button {Text=title,AutoSize=true,Height=29};
            panel.Controls.Add(b);
            b.Click+=(_,_)=>{try{action();}catch{MessageBox.Show(window,"Check the theme name, file format and folder permissions.","Appearance");}};
            return b;
        }
        void Save(bool rename)
        {
            string title=name.Text.Trim();
            if(!Library.ValidName(title)||lib.Saved.ContainsKey(title)||lib.Saved.Count>=64)throw new InvalidDataException();
            if(rename && saved.SelectedItem is string old){lib.Saved.Remove(old);saved.Items.Remove(old);}
            lib.Saved[title]=value with {};saved.Enabled=true;saved.Items.Add(title);saved.SelectedItem=title;
        }
        Add(header,"Save copy",()=>Save(false));
        Add(header,"Rename",()=>Save(true));
        Add(header,"Import…",()=>{
            using var file=new OpenFileDialog { AddToRecent=false,Filter="Forge themes|*.json"};
            if(file.ShowDialog(window)!=DialogResult.OK)return;
            using var stream=File.OpenRead(file.FileName);
            if(stream.Length>16384)throw new InvalidDataException();
            using var reader=new StreamReader(stream);
            value=Library.Import(reader.ReadToEnd());Sync();
        });
        Add(header,"Export…",()=>{
            using var file=new SaveFileDialog { AddToRecent=false,Filter="Forge themes|*.json",FileName="Forge-theme.json",OverwritePrompt=true};
            if(file.ShowDialog(window)==DialogResult.OK)FileOutput.Publish(file.FileName,File.Exists(file.FileName),s=>s.Write(System.Text.Encoding.UTF8.GetBytes(Library.Export(value))));
        });
        Add(controls,"Reset property",()=>{
            var prop=grid.SelectedGridItem?.PropertyDescriptor;
            if(prop!=null){prop.SetValue(value,prop.GetValue(Theme.Preset(value.Style)));Sync();}
        });
        Add(controls,"Reset style",()=>{value=Theme.Preset(value.Style);Sync();});
        if(module!=null)Add(controls,"Use global",()=>{
            lib.Overrides.Remove(module);local=false;value=lib.Global with {};Sync();
        });
        Add(controls,"Factory defaults",()=>{
            if(MessageBox.Show(window,"Restore defaults and clear all saved themes and overrides on Apply?","Appearance",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
            lib=new();value=new();saved.Items.Clear();saved.Enabled=false;local=false;Sync();
        });
        Add(controls,"Apply",()=>{
            if(!value.Valid())throw new InvalidDataException();
            if(local && module!=null)lib.Overrides[module]=value;else lib.Global=value;
            if(!store.Save("appearance",lib))throw new IOException();
            window.DialogResult=DialogResult.OK;
        });
        window.CancelButton=Add(controls,"Cancel",()=>window.DialogResult=DialogResult.Cancel);
        Sync();
        var result=window.ShowDialog(new Owner(handle));
        apply(result==DialogResult.OK?lib.For(module):initial);
    }
}
