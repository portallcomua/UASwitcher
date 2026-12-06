using UASwitcher.Core;
using UASwitcher.UI;
namespace UASwitcher;
internal static class Program
{
    [STAThread] private static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var mutex = new Mutex(true, "UASwitcher.Desktop.Singleton", out bool created);
        if (!created) return;
        var paths = AppPaths.Create();
        using var brain = new BrainStore(paths.BrainDatabase);
        Application.Run(new TrayApplicationContext(paths, brain));
    }
}