namespace UASwitcher.Core;
public enum UiLanguage { Ukrainian, English }
public static class Localization
{
    public static UiLanguage Current { get; set; } = UiLanguage.Ukrainian;
    public static string Get(string key) => (Current, key) switch
    {
        (UiLanguage.Ukrainian, "settings") => "Налаштування",
        (UiLanguage.Ukrainian, "pause") => "Пауза",
        (UiLanguage.Ukrainian, "resume") => "Продовжити",
        (UiLanguage.Ukrainian, "language") => "Мова програми",
        (UiLanguage.Ukrainian, "exit") => "Вихід",
        (UiLanguage.English, "settings") => "Settings",
        (UiLanguage.English, "pause") => "Pause",
        (UiLanguage.English, "resume") => "Resume",
        (UiLanguage.English, "language") => "Application language",
        (UiLanguage.English, "exit") => "Exit",
        _ => key
    };
}