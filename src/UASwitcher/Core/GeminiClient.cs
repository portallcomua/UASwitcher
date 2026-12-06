using System.Net.Http.Json;
using System.Text.Json;
namespace UASwitcher.Core;
public sealed class GeminiClient
{
    private readonly HttpClient _http = new() { Timeout = Timeout.InfiniteTimeSpan };
    public async Task<string?> CorrectAsync(string apiKey, string activeLayout, string previousWords, string buffer,
        TimeSpan timeout, string modelId = "gemini-3.8-flash", bool manualSelection = false, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) throw new InvalidOperationException("Gemini API key is not configured.");
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(timeout);
        var prompt = manualSelection
            ? "You are a strict keyboard-layout repair engine. Repair only text typed with the wrong physical keyboard layout. Never translate, paraphrase, rewrite, improve grammar, change style, or alter meaning. Keep proper names, numbers and technical identifiers unchanged. Return KEEP if uncertain. Return only the required JSON."
            : "You are a strict keyboard-layout repair engine. The user typed a token with the active keyboard layout shown in the input. Infer only whether the token is clearly mistyped because the physical keyboard layout was wrong. Use the preceding words only as minimal context. Never translate, paraphrase, rewrite, improve grammar, change style, or alter meaning. Do not autocorrect spelling. Keep proper names, numbers and technical identifiers unchanged. Return KEEP unless the layout conversion is unambiguous. Return only the required JSON.";
        var schema = new
        {
            type = "OBJECT",
            properties = new
            {
                action = new { type = "STRING", @enum = new[] { "REPLACE", "KEEP", "BLOCK_RU" } },
                target_layout = new { type = "STRING", @enum = new[] { "UK", "EN", "RU", "" } },
                corrected_text = new { type = "STRING" }
            },
            required = new[] { "action", "target_layout", "corrected_text" }
        };
        var body = new
        {
            system_instruction = new { parts = new[] { new { text = prompt } } },
            generationConfig = new { temperature = 0, maxOutputTokens = manualSelection ? 512 : 128, responseMimeType = "application/json", responseSchema = schema },
            contents = new[] { new { role = "user", parts = new[] { new { text = JsonSerializer.Serialize(new { active_layout = activeLayout, previous_context = previousWords, raw_token = buffer }) } } } }
        };
        var safeModel = string.IsNullOrWhiteSpace(modelId) ? "gemini-3.8-flash" : modelId.Trim();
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
