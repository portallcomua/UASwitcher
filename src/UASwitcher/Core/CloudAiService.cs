namespace UASwitcher.Core;
public sealed class CloudAiService
{
    private readonly GeminiClient _client=new();
    public Task<string?> CorrectAsync(UserSettings settings,bool isPro,string activeLayout,string previousWords,string buffer,bool manualSelection,CancellationToken ct=default)
    {
        if(!isPro)throw new InvalidOperationException("Cloud AI is a PRO feature.");
        if(!settings.CloudAiEnabled||!settings.CloudDataConsent)throw new InvalidOperationException("Cloud AI is disabled or consent was not granted.");
        if(PrivacyGuard.IsPrivateOrExcluded())throw new InvalidOperationException("Cloud AI is blocked in private or excluded fields.");
        var key=settings.GetGeminiApiKey();
        if(string.IsNullOrWhiteSpace(key))throw new InvalidOperationException("Add your Gemini API key in PRO settings.");
        var timeout=manualSelection?TimeSpan.FromSeconds(3):TimeSpan.FromMilliseconds(500);
        return _client.CorrectAsync(key,activeLayout,previousWords,buffer,timeout,settings.GeminiModelId,manualSelection,ct);
    }
}
