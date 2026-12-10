using UASwitcher.Core;
using UASwitcher.UI;

namespace UASwitcher;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => LogFatal("UI_THREAD", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => LogFatal("UNHANDLED", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            e.SetObserved();
            LogFatal("TASK", e.Exception);
        };

        ApplicationConfiguration.Initialize();
        using var mutex = new Mutex(true, "UASwitcher.Desktop.Singleton", out bool created);
        if (!created)
        {
            MessageBox.Show(
                "UASwitcher вже запущено. Перевірте іконку в треї біля годинника Windows (справа внизу).",
                "UASwitcher",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }
        var paths = AppPaths.Create();
        using var brain = new BrainStore(paths.BrainDatabase);
        Application.Run(new TrayApplicationContext(paths, brain));
    }

    private static void LogFatal(string source, Exception? ex)
    {
        if (ex is null) return;
        try
        {
            HookDiagnostics.Record("FATAL_" + source, ex.GetType().Name + ": " + ex.Message);
            var paths = AppPaths.Create();
            var logPath = Path.Combine(paths.Root, "crash.log");
            File.AppendAllText(logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{source}] {ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
        }
    }
}
