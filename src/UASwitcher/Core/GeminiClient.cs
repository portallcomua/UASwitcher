using System.Net.Http.Json;
using System.Text.Json;
namespace UASwitcher.Core;
public sealed class GeminiClient
{
    private readonly HttpClient _http = new();
    public async Task<string?> CorrectAsync(string apiKey,string activeLayout,string previousWords,string buffer,TimeSpan timeout,
        string modelId="gemini-3.8-flash",bool manualSelection=false,CancellationToken ct=default)
    {
        if(string.IsNullOrWhiteSpace(apiKey))throw new InvalidOperationException("Gemini API key is not configured.");
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(timeout);
        var prompt=manualSelection
            ?"You correct selected text for wrong keyboard layout and obvious mechanical typos. You may repair punctuation only when clearly missing. Never translate, paraphrase, change meaning, style, or language. If Russian text is detected, return BLOCK_RU. Return JSON matching the response schema."
            :"You are a keyboard-layout correction engine. Only repair wrong keyboard layout and obvious mechanical typing errors. Do not translate, paraphrase, alter meaning, grammar, or style. If Russian text is detected, return BLOCK_RU. Return JSON matching the response schema.";
        var schema=new
        {
            type="OBJECT",
            properties=new
            {
                action=new{type="STRING",@enum=new[]{"REPLACE","KEEP","BLOCK_RU"}},
                target_layout=new{type="STRING",@enum=new[]{"UK","EN","RU",""}},
                corrected_text=new{type="STRING"},
                learned_pairs=new
                {
                    type="ARRAY",
                    items=new
                    {
                        type="OBJECT",
                        properties=new Dictionary<string,object>
                        {
                            ["raw"]=new{type="STRING"},["fixed"]=new{type="STRING"},
                            ["action"]=new{type="STRING",@enum=new[]{"REPLACE","KEEP","BLOCK_RU"}},
                            ["to"]=new{type="STRING",@enum=new[]{"UK","EN","RU",""}}
                        },
                        required=new[]{"raw","fixed","action","to"}
                    }
                }
            },
            required=new[]{"action","target_layout","corrected_text","learned_pairs"}
        };
        var body=new
        {
            system_instruction=new{parts=new[]{new{text=prompt}}},
            generationConfig=new{temperature=0,responseMimeType="application/json",responseSchema=schema},
            contents=new[]{new{role="user",parts=new[]{new{text=JsonSerializer.Serialize(new{active_layout=activeLayout,prev_words=previousWords,buffer})}}}}
        };
        var safeModel=string.IsNullOrWhiteSpace(modelId)?"gemini-3.8-flash":modelId.Trim();
        var url="https://generativelanguage.googleapis.com/v1beta/models/"+Uri.EscapeDataString(safeModel)+":generateContent";
        using var request=new HttpRequestMessage(HttpMethod.Post,url);
        request.Headers.TryAddWithoutValidation("x-goog-api-key",apiKey);
        request.Content=JsonContent.Create(body);
        using var response=await _http.SendAsync(request,linked.Token);
        response.EnsureSuccessStatusCode();
        using var json=await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(linked.Token),cancellationToken:linked.Token);
        var text=json.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString();
        if(string.IsNullOrWhiteSpace(text))return null;
        using var contract=JsonDocument.Parse(text);
        return contract.RootElement.GetRawText();
    }
}
