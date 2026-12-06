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

        var raw = await _client.CorrectAsync(key, activeLayout, previousWords, buffer,
            TimeSpan.FromMilliseconds(manualSelection ? 3500 : 2500), settings.GeminiModelId, manualSelection, ct);
        if (string.IsNullOrWhiteSpace(raw)) return null;

        using var json = JsonDocument.Parse(raw);
        var root = json.RootElement;
        var action = Read(root, "action").ToUpperInvariant();
        var target = Read(root, "target_layout").ToUpperInvariant();
        var corrected = Read(root, "corrected_text");
        if (action is not ("REPLACE" or "KEEP")) return null;
        if (action == "KEEP") return new AiCorrection("KEEP", "", "");
        if (target is not ("UK" or "EN") || string.IsNullOrWhiteSpace(corrected) ||
            corrected.Length > (manualSelection ? 512 : 256) || corrected.Any(char.IsControl)) return null;
        var expected = activeLayout == "EN" ? "UK" : "EN";
        if (target != expected || corrected.Equals(buffer, StringComparison.Ordinal)) return null;
        // Accept only a literal keyboard-layout mapping; the model may decide whether it is safe,
        // but it is never allowed to invent, translate, or paraphrase replacement text.
        var mapped = LayoutMapper.Convert(buffer, activeLayout == "EN");
        if (!corrected.Equals(mapped, StringComparison.Ordinal)) return null;
        return new AiCorrection("REPLACE", target, corrected);
    }

    private static string Read(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? "" : "";
}

public sealed record AiCorrection(string Action, string TargetLayout, string CorrectedText);
