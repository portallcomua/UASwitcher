using System.Text.Json;
namespace UASwitcher.Core;
public static class AppSettingsTransfer
{
    public sealed record BackupFile(int SchemaVersion,DateTimeOffset CreatedUtc,UserSettings Settings,IReadOnlyList<BrainRule> Rules,IReadOnlyList<BrainFeedback>? Feedback);
    public static void Export(string settingsPath,BrainStore brain,string destination)
    {
        var settings=UserSettings.Load(settingsPath);
        settings.GeminiApiKeyProtected="";
        var payload=new BackupFile(2,DateTimeOffset.UtcNow,settings,brain.LoadHotRules(100000),brain.LoadFeedback());
        File.WriteAllText(destination,JsonSerializer.Serialize(payload,new JsonSerializerOptions{WriteIndented=true}));
    }
    public static int Import(string settingsPath,BrainStore brain,string source)
    {
        var payload=JsonSerializer.Deserialize<BackupFile>(File.ReadAllText(source));
        if(payload is null||payload.SchemaVersion is not (1 or 2)||payload.Settings is null||payload.Rules is null)
            throw new InvalidDataException("Файл резервної копії UASwitcher пошкоджений або має невідому версію.");
        var local=UserSettings.Load(settingsPath);
        payload.Settings.GeminiApiKeyProtected=local.GeminiApiKeyProtected;
        payload.Settings.Save(settingsPath);
        var count=0;
        foreach(var rule in payload.Rules)
        {
            if(string.IsNullOrWhiteSpace(rule.RawToken)||string.IsNullOrWhiteSpace(rule.SourceLayout)||string.IsNullOrWhiteSpace(rule.TargetLayout))continue;
            if(rule.Verdict is not ("REPLACE" or "KEEP" or "BLOCK_RU"))continue;
            brain.Upsert(rule);count++;
        }
        if(payload.Feedback is not null)brain.ImportFeedback(payload.Feedback);
        return count;
    }
    public static void SaveQuickReplacement(BrainStore brain,string source,string replacement)
    {
        source=source.Trim();replacement=replacement.Trim();
        if(source.Length is <1 or >100||replacement.Length is <1 or >256)throw new ArgumentException("Перевірте довжину фрази та заміни.");
        if(source.Any(ch=>!(char.IsLetter(ch)||ch=='-'||ch==39||ch=='’')))throw new ArgumentException("Скорочення має бути одним словом: літери, дефіс або апостроф.");
        if(source.Equals(replacement,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Фраза та заміна не повинні бути однаковими.");
        brain.Upsert(new BrainRule(source,"UK","EN",replacement,"REPLACE",0,"USER_QUICK_REPLACE",false));
        brain.Upsert(new BrainRule(source,"EN","UK",replacement,"REPLACE",0,"USER_QUICK_REPLACE",false));
    }
}