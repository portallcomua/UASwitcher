using System.Net.Http.Headers;
using System.Text.Json;
namespace UASwitcher.Core;
public sealed class GitHubUpdateClient
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(8) };
    public GitHubUpdateClient()
    {
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("UASwitcher", "2.0"));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
    }
    public async Task<ReleaseInfo?> GetLatestAsync(CancellationToken ct = default)
    {
        using var response = await _http.GetAsync("https://api.github.com/repos/portallcomua/UASwitcher/releases/latest", ct);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var root = json.RootElement;
        return new ReleaseInfo(
            root.TryGetProperty("tag_name", out var tag) ? tag.GetString() ?? "" : "",
            root.TryGetProperty("html_url", out var url) ? url.GetString() ?? "" : "",
            root.TryGetProperty("body", out var body) ? body.GetString() ?? "" : "");
    }
}
public sealed record ReleaseInfo(string Tag, string Url, string Notes);
