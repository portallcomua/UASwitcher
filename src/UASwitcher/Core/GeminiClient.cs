using System.Net.Http.Json;
using System.Text.Json;
namespace UASwitcher.Core;
public sealed class GeminiClient
{
    private readonly HttpClient _http = new();
    public async Task<string?> CorrectAsync(string apiKey, string activeLayout, string previousWords, string buffer, TimeSpan timeout, string modelId = "gemini-3.8-flash", CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) throw new InvalidOperationException("Gemini API key is not configured.");
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(timeout);
        const string prompt = "You are a keyboard-layout correction engine. Do not change meaning, style, or language. Only repair wrong keyboard layout and obvious mechanical typing errors. Never translate. If Russian text is detected, return action BLOCK_RU. Return strict JSON only with action, target_layout, corrected_text, learned_pairs.";
        var body = new
        {
            system_instruction = new { parts = new[] { new { text = prompt } } },
            generationConfig = new { temperature = 0, responseMimeType = "application/json" },
            contents = new[] { new { role = "user", parts = new[] { new { text = JsonSerializer.Serialize(new { active_layout = activeLayout, prev_words = previousWords, buffer }) } } } }
        };
        var safeModel = string.IsNullOrWhiteSpace(modelId) ? "gemini-3.8-flash" : modelId.Trim();
        var url = "https://generativelanguage.googleapis.com/v1beta/models/" + Uri.EscapeDataString(safeModel) + ":generateContent";
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.TryAddWithoutValidation("x-goog-api-key", apiKey);
        request.Content = JsonContent.Create(body);
        using var response = await _http.SendAsync(request, linked.Token);
        response.EnsureSuccessStatusCode();
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(linked.Token), cancellationToken: linked.Token);
        var text = json.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString();
        if (string.IsNullOrWhiteSpace(text)) return null;
        using var contract = JsonDocument.Parse(text);
        return contract.RootElement.GetRawText();
    }
}
