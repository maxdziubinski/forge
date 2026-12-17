using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Forge;

public sealed partial class Suite
{
    void Palette()
    {
        var box=new DockPanel {Margin=new(16)};
        var dialog=new Window {Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Title="Forge commands",Width=Math.Min(610,ActualWidth-50),Height=Math.Min(475,ActualHeight-50),
            Content=box,Background=Background,Foreground=Foreground,FontFamily=FontFamily,FontSize=FontSize,ShowInTaskbar=false};
        var query=Ui.Text("Find a tool or command");
        var items=new ListBox();
        var prompt=Ui.Note("Find a tool or command     ·     Enter to open     ·     Esc to close");
        DockPanel.SetDock(prompt,Dock.Top);box.Children.Add(prompt);
        query.Margin=new(0,0,0,12);
        DockPanel.SetDock(query,Dock.Top);box.Children.Add(query);box.Children.Add(items);
        Action? selected=null;
        void Filter()
        {
            items.Items.Clear();
            void Item(string caption,string icon,string aliases,Action action)
            {
                if(!(caption+" "+aliases).Contains(query.Text.Trim(),StringComparison.OrdinalIgnoreCase))return;
                items.Items.Add(new ListBoxItem {Content=Ui.ButtonContent(caption,icon),Tag=action});
            }
            foreach(var tool in tools)Item($"{tool.Module}   /   {tool.Name}",tool.Icon,tool.Keywords+" "+tool.Id,()=>Open(tool));
            Item("Settings   /   Appearance","eye","style theme colour",Appearance);
            Item("Settings   /   Preferences","tool","startup shortcuts",Options);
            Item("Window   /   Toggle navigation","arrow","sidebar",()=>Collapse(side.IsVisible));
            if(active is {} current)
            {
                Item("Window   /   Pop out tool","swap","new",()=>Spawn("--tool "+current.Id));
                Item("Window   /   Open "+current.Module,"tool","new",()=>Spawn("--"+current.Module.ToLowerInvariant()));
                Item("Tools   /   Toggle favourite","key","pin",ToggleFavourite);
            }
            if(items.Items.Count>0)items.SelectedIndex=0;
        }
        void Pick()
        {
            if(items.SelectedItem is ListBoxItem {Tag:Action click}){selected=click;dialog.Close();}
        }
        query.TextChanged+=(_,_)=>Filter();
        items.MouseDoubleClick+=(_,_)=>Pick();
        dialog.PreviewKeyDown+=(_,e)=>{
            switch(e.Key)
            {
                case Key.Enter:Pick();break;
                case Key.Escape:dialog.Close();break;
                case Key.Down:case Key.Up:
                    if(items.Items.Count>0)
                    {
                        items.SelectedIndex=Math.Clamp(items.SelectedIndex+(e.Key==Key.Down?1:-1),0,items.Items.Count-1);
                        items.ScrollIntoView(items.SelectedItem);
                    }
                    break;
                default:return;
            }
            e.Handled=true;
        };
        dialog.Loaded+=(_,_)=>query.Focus();
        Filter();dialog.ShowDialog();selected?.Invoke();
    }
    void ToggleFavourite()
    {
        if(active==null)return;
        prefs.Favourites=prefs.Favourites.Contains(active.Id)?prefs.Favourites.Except([active.Id]).ToArray():[..prefs.Favourites,active.Id];
        SavePrefs();Navigate();
    }
}
