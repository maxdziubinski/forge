using System.Windows;
namespace Forge;
public interface IModule
{
    FrameworkElement Create(Tool tool, Settings settings);
}
public interface IWork
{
    bool CancelIfBusy();
}
