using System.ComponentModel;
using Forge.Look;

namespace Forge.Monitor;

// Construct only while editing. All controls write to the dialogue's private copy.
internal sealed class MonitorPreferences : Panel
{
    readonly ToolTip tips=new();
    readonly Label help=new() {Dock=DockStyle.Bottom,Height=52,Padding=new(8,6,8,2)};
    readonly Palette palette;
    readonly Options edit;
    public event Action<string>? Preview;

    public MonitorPreferences(Options options,Palette colours)
    {
        edit=options;
        palette=colours;
        Dock=DockStyle.Fill;
        BackColor=palette["Input"];
        ForeColor=palette["Text"];
        help.BackColor=palette["Sidebar"];
        help.Text="Display changes preview live. Save to keep them or Cancel to revert.";
        var viewport=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        var rows=new TableLayoutPanel {Dock=DockStyle.Top,AutoSize=true,ColumnCount=2,GrowStyle=TableLayoutPanelGrowStyle.AddRows};
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,54));
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,46));
        rows.SuspendLayout();
        var properties=TypeDescriptor.GetProperties(edit).Cast<PropertyDescriptor>().Where(p=>p.IsBrowsable);
        foreach(var group in properties.GroupBy(p=>p.Category).OrderBy(g=>g.Key))
        {
            var header=new Button {Text="▾  "+group.Key,AccessibleName=group.Key,FlatStyle=FlatStyle.Flat,
                TextAlign=ContentAlignment.MiddleLeft,Margin=Padding.Empty,Padding=new(4,0,0,0),
                Dock=DockStyle.Fill,Height=28,BackColor=palette["Surface"],ForeColor=palette["Text"]};
            header.FlatAppearance.BorderSize=0;
            header.FlatAppearance.MouseOverBackColor=palette["Selected"];
            rows.Controls.Add(header,0,rows.RowCount++);
            rows.SetColumnSpan(header,2);
            var members=new List<Control>();
            bool expanded=true;
            header.Click+=(_,_)=>{
                expanded=!expanded;
                header.Text=(expanded?"▾  ":"▸  ")+group.Key;
                rows.SuspendLayout();
                foreach(var member in members)member.Visible=expanded;
                rows.ResumeLayout(true);
            };
            foreach(var property in group)
            {
                var editor=EditorFor(property);
                editor.Name=property.Name;
                editor.AccessibleName=group.Key+" "+property.DisplayName;
                editor.Anchor=AnchorStyles.Left|AnchorStyles.Right;
                editor.Margin=new(2,3,7,3);
                var label=new Label {Text=property.DisplayName,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,
                    Dock=DockStyle.Fill,Height=24,Margin=new(9,2,0,2)};
                var message=property.Description;
                if(property.Attributes[typeof(LimitsAttribute)] is LimitsAttribute range)
                    message=$"{range.Min}–{range.Max}. "+message;
                var description=(property.DisplayName+"   "+message).Trim();
                editor.Enter+=(_,_)=>help.Text=description;
                label.Click+=(_,_)=>editor.Select();
                tips.SetToolTip(label,description);
                tips.SetToolTip(editor,description);
                int row=rows.RowCount++;
                rows.Controls.Add(label,0,row);
                rows.Controls.Add(editor,1,row);
                members.Add(label);members.Add(editor);
            }
        }
        rows.ResumeLayout();
        viewport.Controls.Add(rows);
        Controls.Add(viewport);
        Controls.Add(help);
    }

    Control EditorFor(PropertyDescriptor property)
    {
        var current=property.GetValue(edit)!;
        void Change(object value)
        {
            if(Equals(property.GetValue(edit),value))return;
            property.SetValue(edit,value);
            if(property.Category=="Recording" || property.Category=="Sampling" && property.Name!=nameof(Options.HistoryMinutes))return;
            if(property.Name is nameof(Options.Startup) or nameof(Options.ClickThrough))return;
            Preview?.Invoke(property.Category);
        }
        if(property.Attributes[typeof(LimitsAttribute)] is LimitsAttribute range)
        {
            var number=new NumericUpDown {Minimum=range.Min,Maximum=range.Max,Increment=range.Step,
                Value=(int)current,BackColor=palette["Surface"],ForeColor=ForeColor,BorderStyle=BorderStyle.FixedSingle};
            number.ValueChanged+=(_,_)=>Change((int)number.Value);
            number.TextChanged+=(_,_)=>{
                if(int.TryParse(number.Text,out int value) && value>=range.Min && value<=range.Max)Change(value);
            };
            return number;
        }
        if(current is bool enabled)
        {
            var check=new CheckBox {Checked=enabled,Height=20};
            check.CheckedChanged+=(_,_)=>Change(check.Checked);
            return check;
        }
        if(property.Converter.GetStandardValuesSupported())
        {
            var combo=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,
                BackColor=palette["Surface"],ForeColor=ForeColor};
            combo.Items.AddRange(property.Converter.GetStandardValues()!.Cast<object>().ToArray());
            if(!combo.Items.Contains(current))combo.Items.Add(current);
            combo.SelectedItem=current;
            combo.SelectedIndexChanged+=(_,_)=>{if(combo.SelectedItem is {} value)Change(value);};
            return combo;
        }
        var hex=new TextBox {Text=(string)current,MaxLength=6,BackColor=palette["Surface"],ForeColor=ForeColor,Dock=DockStyle.Fill};
        hex.AccessibleName=property.DisplayName;
        hex.TextChanged+=(_,_)=>{
            if(hex.Text.Length==0 || hex.Text.Length==6 && hex.Text.All(char.IsAsciiHexDigit))Change(hex.Text);
        };
        var host=new Panel {Height=hex.PreferredHeight};
        var pick=ColourButton(hex,property.DisplayName,palette);
        pick.Dock=DockStyle.Right;
        host.Controls.Add(hex);host.Controls.Add(pick);
        return host;
    }

    public static Button ColourButton(TextBox hex,string label,Palette colours)
    {
        var pick=new Button {Text="…",AccessibleName="Choose "+label,Width=30,Height=hex.PreferredHeight,
            FlatStyle=FlatStyle.Flat};
        void UpdateColour()
        {
            pick.BackColor=hex.Text.Length==6 && hex.Text.All(char.IsAsciiHexDigit)?Palette.Hex(hex.Text):colours["Selected"];
            pick.ForeColor=Palette.Contrast(pick.BackColor,Color.White)>4.5?Color.White:Color.Black;
        }
        hex.TextChanged+=(_,_)=>UpdateColour();
        UpdateColour();
        pick.Click+=(_,_)=>{
            using var picker=new ColorDialog {Color=pick.BackColor,FullOpen=true};
            if(picker.ShowDialog(pick.FindForm())==DialogResult.OK)
                hex.Text=(picker.Color.ToArgb()&0xffffff).ToString("X6");
        };
        return pick;
    }

    protected override void Dispose(bool disposing)
    {
        if(disposing)tips.Dispose();
        base.Dispose(disposing);
    }
}
