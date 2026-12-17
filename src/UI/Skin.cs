using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Forge.Look;
using ShapePath=System.Windows.Shapes.Path;

namespace Forge;

public static class Skin
{
    public static Theme Current {get;private set;}=new();
    static readonly Dictionary<string,Colour> brushes=[];
    sealed class Colour : System.ComponentModel.INotifyPropertyChanged
    {
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        public Color Value {get; private set;}
        public SolidColorBrush Brush {get;}=new();
        public Colour()=>System.Windows.Data.BindingOperations.SetBinding(Brush,SolidColorBrush.ColorProperty,
            new System.Windows.Data.Binding(nameof(Value)){Source=this,Mode=System.Windows.Data.BindingMode.OneWay});
        public void Change(Color value)
        {
            Value=value;
            PropertyChanged?.Invoke(this,new(nameof(Value)));
        }
    }
    public static void Apply(Theme t)
    {
        Current=t;
        var p=new Palette(t);
        var resources=Application.Current.Resources;
        if(brushes.Count==0)
        {
            resources=new ResourceDictionary {Source=new Uri("pack://application:,,,/Forge.UI;component/Theme.xaml")};
            Application.Current.Resources=resources;
        }
        foreach(var key in p.Keys)
        {
            var c=p[key];
            if(!brushes.TryGetValue(key,out var b))brushes.Add(key,b=new Colour());
            b.Change(Color.FromRgb(c.R,c.G,c.B));
            resources[key]=b.Brush;
        }
        resources["Mono"]=new FontFamily(t.Monospace);
        resources["Radius"]=new CornerRadius(t.CornerRadius);
        resources["Line"]=new Thickness(t.BorderWidth);
        resources["FieldLine"]=new Thickness(Math.Max(1,t.BorderWidth));
        resources["Pad"]=new Thickness(t.Inset*1.65,t.Inset,t.Inset*1.65,t.Inset);
        resources["CompactPad"]=new Thickness(t.Inset+2,Math.Max(1,t.Inset-3),t.Inset+2,Math.Max(1,t.Inset-3));
        resources["FieldGap"]=new Thickness(0,0,0,t.Spacing);
        resources["ControlHeight"]=(double)(t.FontSize+2*t.Inset+8);
        resources["SmallHeight"]=(double)(t.FontSize+t.Inset+6);
        resources["HeadingSize"]=(double)(t.FontSize+(t.Dense?5:15));
        resources["PageInset"]=new Thickness(t.Dense?12:28,t.Dense?9:22,t.Dense?12:28,14);
        resources["IconDimension"]=(double)t.IconSize;
        resources["IconVisibility"]=t.Icons==Icons.Text?Visibility.Collapsed:Visibility.Visible;
        resources["IconAliasing"]=t.Icons==Icons.Pixel?EdgeMode.Aliased:EdgeMode.Unspecified;
        resources["IconWeight"]=t.Icons==Icons.Pixel?2d:1.4d;
        resources["Bevel"]=t.Style==Look.Style.Retro;
        resources["Shading"]=t.Style==Look.Style.Retro?new Thickness(2,2,0,0):new Thickness(0);
        resources["Shadow"]=new DropShadowEffect {Color=Colors.Black,BlurRadius=7,ShadowDepth=2,Opacity=t.ShadowPercent/100d};
    }

    public static void Icon(ShapePath path)
    {
        path.SetResourceReference(FrameworkElement.WidthProperty,"IconDimension");
        path.SetResourceReference(FrameworkElement.HeightProperty,"IconDimension");
        path.SetResourceReference(UIElement.VisibilityProperty,"IconVisibility");
        path.SetResourceReference(RenderOptions.EdgeModeProperty,"IconAliasing");
        path.SetResourceReference(System.Windows.Shapes.Shape.StrokeThicknessProperty,"IconWeight");
    }
}
