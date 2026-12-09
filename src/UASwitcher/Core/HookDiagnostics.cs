using System.Security.Principal;
using System.Text;

namespace UASwitcher.Core;

public static class HookDiagnostics
{
    private const int MaxEntries = 35;
    private static readonly object Sync = new();
    private static readonly Queue<string> Entries = new();

    public static bool HookInstalled { get; set; }
    public static string HookError { get; set; } = "";
    public static int UkDictionaryCount { get; set; }
    public static int EnDictionaryCount { get; set; }
    public static bool NgramModelLoaded { get; set; }

    public static bool IsElevated
    {
        get
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }
    }

    public static void Record(string category, string detail)
    {
        try
        {
            var line = $"{DateTime.Now:HH:mm:ss.fff} [{category}] {detail}";
            lock (Sync)
            {
                if (Entries.Count >= MaxEntries)
                    Entries.Dequeue();
                Entries.Enqueue(line);
            }
        }
        catch
        {
        }
    }

    public static string BuildReport(bool autoCorrectionEnabled, bool paused, string installedLayouts)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Версія / Version: 2.1.1");
        sb.AppendLine($"Hook встановлено / Hook installed: {(HookInstalled ? "ТАК (OK)" : "НІ — " + HookError)}");
        sb.AppendLine($"Автовиправлення / Auto-correction: {(autoCorrectionEnabled ? "Увімкнено" : "Вимкнено")} | Пауза: {(paused ? "Так" : "Ні")}");
        sb.AppendLine($"Права адміністратора / Elevated: {(IsElevated ? "Так" : "Ні (звичайний режим)")}");
        sb.AppendLine($"Словники / Dictionaries: UK={UkDictionaryCount:N0}, EN={EnDictionaryCount:N0}, Character-LM={(NgramModelLoaded ? "OK" : "Fallback")}");
        sb.AppendLine($"Розкладки Windows / Installed HKLs: {installedLayouts}");
        sb.AppendLine("--- Останні події / Recent events ---");
        lock (Sync)
        {
            if (Entries.Count == 0)
            {
                sb.AppendLine("(поки немає подій — спробуйте щось надрукувати у будь-якому вікні)");
            }
            else
            {
                foreach (var item in Entries)
                    sb.AppendLine(item);
            }
        }
        return sb.ToString();
    }
}
