using System.Net.Http.Json;
using System.Text.Json;

namespace UASwitcher.Core;

public sealed class GeminiClient
{
    private readonly HttpClient _http = new() { Timeout = Timeout.InfiniteTimeSpan };

    internal static string NormalizeModelId(string? modelId)
    {
        var trimmed = (modelId ?? "").Trim();
        return trimmed switch
        {
            "" or "gemini-3.8-flash" => "gemini-2.5-flash",
            "gemini-3.5-flash-lite" => "gemini-2.5-flash-lite",
            _ => trimmed
        };
    }

    public async Task<string?> CorrectAsync(
        string apiKey, string activeLayout, string previousWords, string buffer,
        TimeSpan timeout, string modelId = "gemini-2.5-flash", bool manualSelection = false, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) throw new InvalidOperationException("Gemini API key is not configured.");
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(timeout);

        var prompt = manualSelection
            ? "You are a strict UK/EN keyboard-layout repair engine. Repair text typed with the wrong physical keyboard layout (Ukrainian QWERTY <-> English QWERTY). Fix minor adjacent-key typos and restore missing punctuation if clearly intended. Never translate between languages or paraphrase. If the intended text is Russian (even typed in EN/UK layout), return action BLOCK_RU and target_layout UK. Also extract individual word pairs into learned_pairs. Return KEEP if uncertain. Return only JSON."
            : "You are a strict UK/EN keyboard-layout repair engine. The user typed raw_token under active_layout. Determine if it was mistyped due to wrong physical layout (UK <-> EN) using previous_context. Minor typo repair is allowed when unambiguous. Never translate between languages. If the intended text is Russian (even typed in EN/UK layout), return action BLOCK_RU and target_layout UK. Populate learned_pairs with individual raw->fixed word mappings so offline cache learns. Return KEEP unless unambiguous. Return only JSON.";

        var schema = new
        {
            type = "OBJECT",
            properties = new
            {
                action = new { type = "STRING", @enum = new[] { "REPLACE", "KEEP", "BLOCK_RU" } },
                target_layout = new { type = "STRING", @enum = new[] { "UK", "EN", "" } },
                corrected_text = new { type = "STRING" },
                learned_pairs = new
                {
                    type = "ARRAY",
                    items = new
                    {
                        type = "OBJECT",
                        properties = new
                        {
                            raw = new { type = "STRING" },
                            fixed_text = new { type = "STRING" },
                            action = new { type = "STRING", @enum = new[] { "REPLACE", "BLOCK_RU" } },
                            to = new { type = "STRING", @enum = new[] { "UK", "EN" } }
                        },
                        required = new[] { "raw", "fixed_text", "action", "to" }
                    }
                }
            },
            required = new[] { "action", "target_layout", "corrected_text", "learned_pairs" }
        };

        var body = new
        {
            system_instruction = new { parts = new[] { new { text = prompt } } },
            generationConfig = new
            {
                temperature = 0,
                maxOutputTokens = manualSelection ? 768 : 256,
                responseMimeType = "application/json",
                responseSchema = schema
            },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[]
                    {
                        new { text = JsonSerializer.Serialize(new { active_layout = activeLayout, previous_context = previousWords, raw_token = buffer }) }
                    }
                }
            }
        };

        var safeModel = NormalizeModelId(modelId);
        var url = "https://generativelanguage.googleapis.com/v1beta/models/" + Uri.EscapeDataString(safeModel) + ":generateContent";
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.TryAddWithoutValidation("x-goog-api-key", apiKey);
        request.Content = JsonContent.Create(body);

        using var response = await _http.SendAsync(request, linked.Token);
        response.EnsureSuccessStatusCode();

        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(linked.Token), cancellationToken: linked.Token);
        if (!json.RootElement.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0) return null;
        var candidate = candidates[0];
        if (!candidate.TryGetProperty("content", out var content) || !content.TryGetProperty("parts", out var parts) || parts.GetArrayLength() == 0) return null;
        var text = parts[0].TryGetProperty("text", out var partText) ? partText.GetString() : null;
        if (string.IsNullOrWhiteSpace(text)) return null;
        using var contract = JsonDocument.Parse(text);
        return contract.RootElement.GetRawText();
    }
}
