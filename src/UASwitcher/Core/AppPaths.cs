namespace UASwitcher.Core;
public sealed record AppPaths(string Root, string BrainDatabase, string SettingsFile)
{
    public static AppPaths Create()
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "UASwitcher");
        Directory.CreateDirectory(root);
        return new(root, Path.Combine(root, "brain.db"), Path.Combine(root, "settings.json"));
    }
}