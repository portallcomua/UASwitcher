using System.Text.Json;

namespace UASwitcher.Core;

public sealed class CloudAiService
{
    private readonly GeminiClient _client = new();

    public async Task<AiCorrection?> CorrectAsync(
        UserSettings settings, bool isPro, string activeLayout,
        string previousWords, string buffer, bool manualSelection = false, CancellationToken ct = default)
    {
        if (!isPro) throw new InvalidOperationException("Cloud AI is a PRO feature.");
        if (!settings.CloudAiEnabled || !settings.CloudDataConsent)
            throw new InvalidOperationException("Cloud AI is disabled or consent was not granted.");
        if (PrivacyGuard.IsPrivateOrExcluded())
            throw new InvalidOperationException("Cloud AI is blocked in private or excluded fields.");

        var key = settings.GetGeminiApiKey();
        if (string.IsNullOrWhiteSpace(key))
            throw new InvalidOperationException("Add your Gemini API key in PRO settings.");

        var raw = await _client.CorrectAsync(
            key, activeLayout, previousWords, buffer,
            TimeSpan.FromMilliseconds(manualSelection ? 4000 : 2500),
            settings.GeminiModelId, manualSelection, ct);

        if (string.IsNullOrWhiteSpace(raw)) return null;
        using var json = JsonDocument.Parse(raw);
        var root = json.RootElement;

        var action = Read(root, "action").ToUpperInvariant();
        var target = Read(root, "target_layout").ToUpperInvariant();
        var corrected = Read(root, "corrected_text");
        var pairs = ParsePairs(root);

        if (action == "BLOCK_RU")
            return new AiCorrection("BLOCK_RU", "UK", "", pairs);

        if (action == "KEEP")
            return new AiCorrection("KEEP", "", "", pairs);

        if (action != "REPLACE" || target is not ("UK" or "EN") || string.IsNullOrWhiteSpace(corrected))
            return null;

        if (!manualSelection && corrected.Any(char.IsControl)) return null;
        if (corrected.Length > Math.Max(64, buffer.Length * 2 + 16) || corrected.Length > (manualSelection ? 640 : 256))
            return null;
        if (corrected.Equals(buffer, StringComparison.Ordinal)) return null;

        if (target == "UK" && !corrected.Any(IsUkrainianOrCyrillic)) return null;
        if (target == "EN" && !corrected.Any(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z')) return null;

        return new AiCorrection("REPLACE", target, corrected, pairs);
    }

    private static IReadOnlyList<AiLearnedPair> ParsePairs(JsonElement root)
    {
        var list = new List<AiLearnedPair>();
        if (!root.TryGetProperty("learned_pairs", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return list;

        foreach (var item in arr.EnumerateArray())
        {
            var raw = Read(item, "raw").Trim();
            var fixedText = Read(item, "fixed_text").Trim();
            var action = Read(item, "action").ToUpperInvariant();
            var to = Read(item, "to").ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(raw) || raw.Length > 80 || action is not ("REPLACE" or "BLOCK_RU") || to is not ("UK" or "EN"))
                continue;
            if (action == "REPLACE" && (string.IsNullOrWhiteSpace(fixedText) || fixedText.Equals(raw, StringComparison.Ordinal)))
                continue;
            list.Add(new AiLearnedPair(raw, fixedText, action, to));
        }
        return list;
    }

    private static bool IsUkrainianOrCyrillic(char c) =>
        c is >= 'а' and <= 'я' or >= 'А' and <= 'Я' or 'і' or 'І' or 'ї' or 'Ї' or 'є' or 'Є' or 'ґ' or 'Ґ';

    private static string Read(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";
}

public sealed record AiLearnedPair(string Raw, string FixedText, string Action, string TargetLayout);
public sealed record AiCorrection(string Action, string TargetLayout, string CorrectedText, IReadOnlyList<AiLearnedPair> LearnedPairs);
