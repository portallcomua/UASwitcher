using System.Text.Json;
namespace UASwitcher.Core;
public static class BrainLibraryTransfer
{
    public static void Export(BrainStore brain,string path)
    {
        var payload=new BrainExport(1,DateTimeOffset.UtcNow,brain.LoadHotRules(100000));
        File.WriteAllText(path,JsonSerializer.Serialize(payload,new JsonSerializerOptions{WriteIndented=true}));
    }
    public static int Import(BrainStore brain,string path)
    {
        var payload=JsonSerializer.Deserialize<BrainExport>(File.ReadAllText(path));
        if(payload is null||payload.SchemaVersion!=1||payload.Rules is null)throw new InvalidDataException("Unsupported Brain library format.");
        var count=0;
        foreach(var rule in payload.Rules)
        {
            if(string.IsNullOrWhiteSpace(rule.RawToken)||string.IsNullOrWhiteSpace(rule.SourceLayout)||string.IsNullOrWhiteSpace(rule.TargetLayout))continue;
            if(rule.Verdict is not ("REPLACE" or "KEEP" or "BLOCK_RU"))continue;
            brain.Upsert(rule);count++;
        }
        return count;
    }
    private sealed record BrainExport(int SchemaVersion,DateTimeOffset ExportedUtc,IReadOnlyList<BrainRule> Rules);
}
