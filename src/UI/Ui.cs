using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using ShapePath = System.Windows.Shapes.Path;

namespace Forge;

public static class Ui
{
    private static readonly Dictionary<string, string> Icons = new()
    {
        ["pulse"] = "M2,12 H7 L10,3 L14,21 L17,12 H22",
        ["network"] = "M2,3 H10 V9 H2 Z M14,15 H22 V21 H14 Z M6,9 V18 H14",
        ["hash"] = "M4,9 H20 M4,15 H20 M10,3 L8,21 M16,3 L14,21",
        ["code"] = "M8,6 L2,12 L8,18 M16,6 L22,12 L16,18 M14,4 L10,20",
        ["lock"] = "M5,10 H19 Q21,10 21,12 V20 Q21,22 19,22 H5 Q3,22 3,20 V12 Q3,10 5,10 M7,10 V7 A5,5 0 0 1 17,7 V10 M12,14 V17",
        ["key"] = "M21,7 A5,5 0 0 1 14,12 L7,19 H3 V15 L10,8 A5,5 0 1 1 21,7 M3,15 H7 V19",
        ["fingerprint"] = "M4,13 V10 A8,8 0 0 1 20,10 V12 M7,17 Q8,15 8,10 A4,4 0 0 1 16,10 Q16,18 13,22 M4,17 L3,19 M12,10 Q12,17 9,21 M20,16 Q20,18 19,20",
        ["tool"] = "M14,6 L17,3 A6,6 0 0 0 10,11 L3,18 A2,2 0 0 0 6,21 L13,14 A6,6 0 0 0 21,7 L18,10 Z",
        ["play"] = "M8,5 L19,12 L8,19 Z",
        ["close"] = "M6,6 L18,18 M18,6 L6,18",
        ["copy"] = "M9,8 H20 Q22,8 22,10 V20 Q22,22 20,22 H9 Q7,22 7,20 V10 Q7,8 9,8 M3,16 V4 Q3,2 5,2 H17",
        ["paste"] = "M8,5 H5 Q3,5 3,7 V20 Q3,22 5,22 H19 Q21,22 21,20 V7 Q21,5 19,5 H16 M8,3 H16 V7 H8 Z",
        ["file"] = "M13,2 H6 Q4,2 4,4 V20 Q4,22 6,22 H18 Q20,22 20,20 V9 Z M13,2 V9 H20",
        ["download"] = "M12,3 V15 M7,11 L12,16 L17,11 M4,17 V21 H20 V17",
        ["swap"] = "M3,7 H20 M16,3 L20,7 L16,11 M21,17 H4 M8,13 L4,17 L8,21",
        ["arrow"] = "M12,21 V4 M6,10 L12,4 L18,10",
        ["dice"] = "M5,3 H19 Q21,3 21,5 V19 Q21,21 19,21 H5 Q3,21 3,19 V5 Q3,3 5,3 M7,7 H7.1 M17,17 H17.1 M12,12 H12.1",
        ["eye"] = "M2,12 Q6,5 12,5 Q18,5 22,12 Q18,19 12,19 Q6,19 2,12 Z M15,12 A3,3 0 1 1 9,12 A3,3 0 1 1 15,12",
    };

    public static Brush Brush(string key) => (Brush)Application.Current.FindResource(key);
    public static FontFamily Mono => (FontFamily)Application.Current.FindResource("Mono");

    public static StackPanel ButtonContent(string label, string icon = "", double size = 14)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (Icons.TryGetValue(icon, out var path))
        {
            var vector = new ShapePath
            {
                Data = Geometry.Parse(path), Width = size, Height = size, Stretch = Stretch.Uniform, StrokeThickness = 1.35,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                Margin = new(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center
            };
            vector.SetBinding(ShapePath.StrokeProperty, new Binding("Foreground")
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Control), 1)
            });
            Skin.Icon(vector);
            panel.Children.Add(vector);
        }
        var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.NoWrap };
        text.SetBinding(TextBlock.ForegroundProperty, new Binding("Foreground")
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Control), 1)
        });
        panel.Children.Add(text);
        return panel;
    }

    public static Button Button(string label, string icon = "", string? style = null)
    {
        var button = new Button { Content = ButtonContent(label, icon) };
        if (style is not null)
            button.Style = (Style)Application.Current.FindResource(style);
        AutomationProperties.SetName(button, label);
        return button;
    }

    public static TextBlock Label(string value) => new()
    {
        Text = value, Style = (Style)Application.Current.FindResource("FieldLabel")
    };

    public static TextBlock Note(string value, Thickness? margin = null) => new()
    {
        Text = value, Style = (Style)Application.Current.FindResource("SecondaryText"),
        Margin = margin ?? new Thickness(0, 0, 0, 12), FontSize = 13
    };

    public static TextBox Text(string name, string value = "", bool mono = false, double height = 0, bool output = false)
    {
        var box = new TextBox { Text = value, IsUndoEnabled = false };
        AutomationProperties.SetName(box, name);
        if (output)
            box.Style = (Style)Application.Current.FindResource("OutputBox");
        if (mono)
            box.SetResourceReference(Control.FontFamilyProperty,"Mono");
        if (height > 0)
        {
            box.Height = height;
            box.AcceptsReturn = true;
            box.TextWrapping = TextWrapping.Wrap;
            box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            box.VerticalContentAlignment = VerticalAlignment.Top;
        }
        else
        {
            box.MaxLines = 1;
        }
        return box;
    }

    public static FrameworkElement ResizableOutput(TextBox box, StackPanel? page=null)
    {
        var height=box.Height;
        var originalLimit=page?.MaxWidth??double.PositiveInfinity;
        var host=new Grid();
        var frame=new Grid();
        host.Children.Add(frame);
        frame.Children.Add(box);
        var grip=new Thumb {
            Style=(Style)Application.Current.FindResource("OutputGrip"),
            Focusable=true,ToolTip="Drag or use arrow keys to resize. Double-click to reset."
        };
        AutomationProperties.SetName(grip,"Resize "+AutomationProperties.GetName(box));
        frame.Children.Add(grip);
        frame.SetBinding(FrameworkElement.MaxWidthProperty,new Binding("ActualWidth"){Source=host});

        void Resize(double dx,double dy)
        {
            if(dy!=0)box.Height=Math.Clamp(box.ActualHeight+dy,Math.Max(68,box.MinHeight+18),4096);
            if(dx==0)return;
            double width=Math.Max(160,frame.ActualWidth+dx);
            if(page!=null && page.Parent is ScrollViewer viewport)
            {
                // A centred page grows on both sides when the grip reaches its edge.
                double limit=Math.Max(160,viewport.ViewportWidth-page.Margin.Left-page.Margin.Right);
                if(dx>0 && width>page.ActualWidth && page.ActualWidth<limit)
                    width=Math.Min(limit,width+dx);
                page.MaxWidth=Math.Max(originalLimit,Math.Min(width,limit));
                width=Math.Min(width,limit);
            }
            else width=Math.Min(width,host.ActualWidth);
            frame.HorizontalAlignment=HorizontalAlignment.Left;
            frame.Width=width;
        }
        void Reset()
        {
            box.Height=height;
            frame.Width=double.NaN;
            frame.HorizontalAlignment=HorizontalAlignment.Stretch;
            if(page!=null)page.MaxWidth=originalLimit;
        }
        grip.DragDelta+=(_,e)=>Resize(e.HorizontalChange,e.VerticalChange);
        grip.PreviewMouseLeftButtonDown+=(_,e)=>{if(e.ClickCount==2){Reset();e.Handled=true;}};
        grip.KeyDown+=(_,e)=>{
            switch(e.Key)
            {
                case Key.Left:Resize(-16,0);break;
                case Key.Right:Resize(16,0);break;
                case Key.Up:Resize(0,-16);break;
                case Key.Down:Resize(0,16);break;
                case Key.Home:Reset();break;
                default:return;
            }
            e.Handled=true;
        };
        return host;
    }

    public static ComboBox Choice<T>(string name, IEnumerable<(T Value, string Label)> options, int selected = 0)
    {
        var box = new ComboBox();
        AutomationProperties.SetName(box, name);
        foreach (var (value, label) in options)
            box.Items.Add(new ComboBoxItem { Content = label, Tag = value });
        box.SelectedIndex = selected;
        return box;
    }

    public static T Value<T>(ComboBox box) => (T)((ComboBoxItem)box.SelectedItem).Tag;
    public static bool IsChecked(CheckBox value) => value.IsChecked == true;
    public static CheckBox Check(string label, bool value = false) => new() { Content = label, IsChecked = value };

    public static int Number(TextBox box, int minimum, int maximum)
    {
        if (!int.TryParse(box.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ||
            value < minimum || value > maximum)
            throw new ArgumentException($"{AutomationProperties.GetName(box)} must be between {minimum:N0} and {maximum:N0}.");
        return value;
    }

    public static StackPanel Field(string label, UIElement control, double bottom = 13)
    {
        var field = new StackPanel { Margin = new(0, 0, 0, bottom) };
        field.Children.Add(Label(label));
        field.Children.Add(control);
        return field;
    }

    public static Grid Columns(IReadOnlyList<FrameworkElement> items, bool expandLast = true)
    {
        var grid = new Grid();
        for (var i = 0; i < items.Count; i++)
        {
            var width = expandLast ? new GridLength(1, GridUnitType.Star) : GridLength.Auto;
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            var wrapper = new Border { Child = items[i], Margin = new(i == 0 ? 0 : 9, 0, 0, 0) };
            Grid.SetColumn(wrapper, i);
            grid.Children.Add(wrapper);
        }
        return grid;
    }

    public static Grid WithTrailing(FrameworkElement main, FrameworkElement trailing)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(main);
        Grid.SetColumn(trailing, 1);
        trailing.Margin = new Thickness(8, 0, 0, 0);
        grid.Children.Add(trailing);
        return grid;
    }

    public static WrapPanel Toolbar(params FrameworkElement[] items)
    {
        var toolbar = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var item in items)
        {
            item.Margin = new(0, 0, 6, 5);
            toolbar.Children.Add(item);
        }
        return toolbar;
    }

    public static void Visible(UIElement element, bool visible) => element.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

    public sealed class PasswordEntry
    {
        private readonly PasswordBox masked = new() { MaxLength = 16_384 };
        private readonly TextBox clear;
        private readonly Button toggle = Button("Show", "eye");
        private bool shown;
        public FrameworkElement View { get; }
        public string Value => shown ? clear.Text : masked.Password;

        public PasswordEntry(string name, bool mono = false)
        {
            var stack = new Grid();
            clear = Text(name, mono: mono);
            clear.MaxLength = 16_384;
            AutomationProperties.SetName(masked, name);
            stack.Children.Add(masked);
            stack.Children.Add(clear);
            Visible(clear, false);
            View = WithTrailing(stack, toggle);
            toggle.Click += (_, _) =>
            {
                shown = !shown;
                if (shown)
                {
                    clear.Text = masked.Password;
                    masked.Clear();
                }
                else
                {
                    masked.Password = clear.Text;
                    clear.Clear();
                }
                Visible(clear, shown);
                Visible(masked, !shown);
                var title = shown ? "Hide" : "Show";
                toggle.Content = ButtonContent(title, "eye");
                AutomationProperties.SetName(toggle, title);
                if (shown) clear.Focus();
                else masked.Focus();
            };
        }

        public void Set(string value, bool reveal = false)
        {
            if (shown) clear.Text = value;
            else masked.Password = value;
            if (reveal != shown)
                toggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        }
    }
}
