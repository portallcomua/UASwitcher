using System.Net.Http.Json;
using System.Text.Json;
namespace UASwitcher.Core;
public sealed class ProjectManagerClient
{
    private const string Site = "https://uaserver.pp.ua/";
    private const string ServiceSlug = "ua-switcher";
    private const string ProjectSlug = "ua-switcher";
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(5) };
    public async Task<ProStatus> CheckProAsync(string email, string domain, CancellationToken ct = default)
    {
        var query = new List<string> { "service=" + Uri.EscapeDataString(ServiceSlug) };
        if (!string.IsNullOrWhiteSpace(email)) query.Add("email=" + Uri.EscapeDataString(email.Trim()));
        if (!string.IsNullOrWhiteSpace(domain)) query.Add("domain=" + Uri.EscapeDataString(domain.Trim()));
        var url = new Uri(new Uri(Site), "wp-json/upb/v1/license/status?" + string.Join("&", query));
        using var response = await _http.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var root = json.RootElement;
        return new ProStatus(root.TryGetProperty("valid", out var valid) && valid.GetBoolean(),
            root.TryGetProperty("status", out var status) ? status.GetString() ?? "unknown" : "unknown",
            root.TryGetProperty("lifetime", out var lifetime) && lifetime.GetBoolean(),
            root.TryGetProperty("expires", out var expires) && expires.TryGetInt64(out var ts) ? ts : 0);
    }
    public async Task<ServiceInfo> GetServiceInfoAsync(string email, string locale, CancellationToken ct = default)
    {
        var query = "service=" + Uri.EscapeDataString(ServiceSlug) + "&locale=" + Uri.EscapeDataString(locale);
        if (!string.IsNullOrWhiteSpace(email)) query += "&email=" + Uri.EscapeDataString(email.Trim());
        var url = new Uri(new Uri(Site), "wp-json/upb/v1/service?" + query);
        using var response = await _http.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var root = json.RootElement;
        return new ServiceInfo(
            root.TryGetProperty("enabled", out var enabled) && enabled.GetBoolean(),
            root.TryGetProperty("name", out var name) ? name.GetString() ?? "UASwitcher PRO" : "UASwitcher PRO",
            root.TryGetProperty("price", out var price) ? price.GetString() ?? "" : "",
            root.TryGetProperty("checkout_url", out var checkout) ? checkout.GetString() ?? "" : "",
            root.TryGetProperty("privat_enabled", out var privat) && privat.GetBoolean(),
            root.TryGetProperty("privat_url", out var privatUrl) ? privatUrl.GetString() ?? "" : "");
    }
    public async Task<AdContent> GetSettingsAdAsync(CancellationToken ct = default)
    {
        var url = new Uri(new Uri(Site), "wp-json/uapm/v1/ad/" + ProjectSlug);
        using var response = await _http.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var root = json.RootElement;
        return new AdContent(root.TryGetProperty("active", out var active) && active.GetBoolean(),
            root.TryGetProperty("html", out var html) ? html.GetString() ?? "" : "");
    }
    public async Task<ProjectDisplayConfig> GetProjectConfigAsync(CancellationToken ct = default)
    {
        var url = new Uri(new Uri(Site), "wp-json/uapm/v1/project-config/" + ProjectSlug);
        using var response = await _http.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var root = json.RootElement;
        var adsense = root.TryGetProperty("adsense", out var a) ? a : default;
        return new ProjectDisplayConfig(
            root.TryGetProperty("advertising_available", out var available) && available.GetBoolean(),
            adsense.ValueKind == JsonValueKind.Object && adsense.TryGetProperty("enabled", out var enabled) && enabled.GetBoolean());
    }
}
public sealed record ServiceInfo(bool Enabled,string Name,string Price,string CheckoutUrl,bool PrivatEnabled,string PrivatUrl);
public sealed record ProStatus(bool IsPro, string Status, bool Lifetime, long Expires);
public sealed record AdContent(bool Active, string Html);
public sealed record ProjectDisplayConfig(bool AdvertisingAvailable, bool AdSenseEnabled);
