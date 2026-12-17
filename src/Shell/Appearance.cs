using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Forge.Look;
using Design=Forge.Look.Style;

namespace Forge;

public sealed partial class Suite
{
    readonly DockPanel bar=new() {LastChildFill=false};
    readonly StackPanel commandArea=new();
    readonly StackPanel menuRow=new() {Orientation=Orientation.Horizontal};
    readonly DockPanel caption=new();
    readonly DockPanel root=new();
    readonly Border stripBorder=new();
    Library library=new();
    Theme? applied;
    bool customChrome;

    internal bool IsOpen(Tool tool)=>opened.ContainsKey(tool);
    internal void PreviewTheme(Theme t)=>Paint(t,true);
    void Setup()
    {
        library=Library.Read(store);
        commandArea.Children.Add(caption);
        commandArea.Children.Add(menuRow);
        commandArea.Children.Add(bar);
        void Menu(string label,params (string Label,Action Do)[] actions)
        {
            var b=Ui.Button(label,style:"QuietButton");
            b.Click+=(_,_)=>{
                var menu=new ContextMenu {PlacementTarget=b,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,Background=Ui.Brush("Surface"),Foreground=Ui.Brush("Text")};
                foreach(var (text,action) in actions)
                {
                    var item=new MenuItem {Header=text,Background=Ui.Brush("Surface"),Foreground=Ui.Brush("Text")};
                    item.Click+=(_,_)=>action();menu.Items.Add(item);
                }
                menu.IsOpen=true;
            };
            menuRow.Children.Add(b);
        }
        Menu("File",("Open module window",()=>{if(active!=null)Spawn("--"+active.Module.ToLowerInvariant());}),
            ("Close tab     Ctrl+W",()=>{if(active!=null)CloseTool(active);}),("Exit",Close));
        Menu("Edit",("Find a tool     Ctrl+K",Palette),("Preferences",Options));
        Menu("View",("Toggle sidebar     Ctrl+B",()=>Collapse(side.IsVisible)),("Appearance…",Appearance));
        Menu("Tools",tools.Select(t=>(t.Name,(Action)(()=>Open(t)))).ToArray());
        Menu("Help",("About Forge",()=>MessageBox.Show(this,"Forge   •   "+typeof(Suite).Assembly.GetName().Version!.ToString(3)+"\nCtrl+K   Find a tool\nCtrl+W   Close tab\nCtrl+Tab   Next tab\nCtrl+B   Sidebar","Forge")));
        void CaptionButton(string text,Action action)
        {
            var button=Ui.Button(text);button.Width=38;button.Padding=new(2);
            button.Click+=(_,_)=>action();
            DockPanel.SetDock(button,Dock.Right);caption.Children.Add(button);
        }
        CaptionButton("×",Close);
        CaptionButton("□",()=>WindowState=WindowState==WindowState.Normal?WindowState.Maximized:WindowState.Normal);
        CaptionButton("−",()=>WindowState=WindowState.Minimized);
        var title=new TextBlock {Text=Title,Margin=new(8,3,6,3),FontWeight=FontWeights.Bold,VerticalAlignment=VerticalAlignment.Center,Foreground=Brushes.White};
        caption.Children.Add(title);
        caption.MouseLeftButtonDown+=(_,e)=>{if(e.LeftButton==MouseButtonState.Pressed && e.OriginalSource is not Button)DragMove();};
        Microsoft.Win32.SystemEvents.UserPreferenceChanged+=SystemChanged;
        Closed+=(_,_)=>Microsoft.Win32.SystemEvents.UserPreferenceChanged-=SystemChanged;
        Paint(library.For(launch.Module));
    }

    void SystemChanged(object sender,Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        Dispatcher.InvokeAsync(()=>{if(applied!=null)Paint(applied,true);});
    }

    void FocusSearch(){Collapse(false);search.Focus();search.SelectAll();}
    void Appearance()
    {
        Editor.Show(new WindowInteropHelper(this).Handle,store,active?.Module??launch.Module,t=>Paint(t,true));
        library=Library.Read(store);
        Paint(library.For(active?.Module??launch.Module),true);
    }

    void FitWidth()
    {
        var viewport=(ScrollViewer)Content;
        if(applied==null || viewport.ActualWidth<=0)return;
        var width=Math.Floor(viewport.ActualWidth*100d/applied.ScalePercent);
        root.Width=Math.Max(root.MinWidth,width);
    }
    void Paint(Theme t,bool force=false)
    {
        if(!force && applied==t)return;
        applied=t;
        Skin.Apply(t);
        FontSize=t.FontSize;FontFamily=new FontFamily(t.Typeface);
        root.Background=Background=Ui.Brush("Canvas");Foreground=Ui.Brush("Text");
        bar.Background=side.Background=menuRow.Background=Ui.Brush("Sidebar");
        side.Width=Math.Max(t.SidebarWidth,t.FontSize*15);
        root.MinWidth=Math.Max(755,(t.FontSize*51)+(t.Inset*8));
        bool menu=t.Navigation==Navigation.Menu || (t.Navigation==Navigation.Automatic && t.Traditional);
        Ui.Visible(menuRow,menu);
        bool minimal=t.Style==Design.Minimal;
        Ui.Visible(bar,!menu && !minimal);
        if(minimal){Ui.Visible(menuRow,true);menuRow.Background=Background;}
        Ui.Visible(side,!(layout.Collapsed||menu||t.Navigation==Navigation.Hidden));
        root.LayoutTransform=new ScaleTransform(t.ScalePercent/100d,t.ScalePercent/100d);
        FitWidth();
        Opacity=SystemParameters.HighContrast?1:t.OpacityPercent/100d;
        var branded=t.TitleBar==Look.Title.Branded && !SystemParameters.HighContrast;
        if(customChrome!=branded)
        {
            WindowStyle=branded?WindowStyle.None:WindowStyle.SingleBorderWindow;
            ResizeMode=branded?ResizeMode.CanResizeWithGrip:ResizeMode.CanResize;
            customChrome=branded;
        }
        Ui.Visible(caption,branded);
        caption.Background=t.Style==Design.Retro?new SolidColorBrush(Color.FromRgb(0,0,128)):new SolidColorBrush(Color.FromRgb(32,57,88));
        stripBorder.Background=Ui.Brush(t.Traditional?"Surface":"Canvas");
        stripBorder.BorderThickness=new Thickness(0,t.BorderWidth,0,t.BorderWidth);
        stripBorder.Padding=new Thickness(t.Traditional?5:0,t.Traditional?3:0,0,0);
        if(t.Style==Design.Fluent)
        {
            side.Margin=new(7);panel.Margin=new(12,8,12,5);panel.Background=Ui.Brush("Surface");
        }
        else{side.Margin=new(0);panel.Margin=new(0);panel.Background=Background;}
        if(t.Style==Design.Technical)info.FontFamily=Ui.Mono;
        else info.FontFamily=FontFamily;
        RefreshTabs();Navigate();
    }
    void EnterView()
    {
        if(applied is {AnimationMs:>0} t && SystemParameters.ClientAreaAnimation)
            panel.BeginAnimation(OpacityProperty,new DoubleAnimation(.84,1,TimeSpan.FromMilliseconds(t.AnimationMs)));
    }
}


