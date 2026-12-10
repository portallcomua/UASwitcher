using System.Text.Json;

namespace UASwitcher.Core;

public sealed class UserSettings
{
    public string Language { get; set; } = "uk";
    public bool AutoCorrectionEnabled { get; set; } = true;
    public string GeminiApiKeyProtected { get; set; } = "";
    public string PurchaserEmail { get; set; } = "";
    public bool CloudAiEnabled { get; set; }
    public bool CloudDataConsent { get; set; }
    public string GeminiModelId { get; set; } = "gemini-2.5-flash";

    public static UserSettings Load(string path)
    {
        try { return JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(path)) ?? new(); }
        catch { return new(); }
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, path, true);
    }

    public string GetGeminiApiKey() => SecretVault.Unprotect(GeminiApiKeyProtected);
    public void SetGeminiApiKey(string value) => GeminiApiKeyProtected = SecretVault.Protect(value.Trim());
}
