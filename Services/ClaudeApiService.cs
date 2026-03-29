using System.Net.Http;
using System.Text.Json;
using UsageMonitor.Models;

namespace UsageMonitor.Services;

public class ApiService : IDisposable
{
    private readonly HttpClient _http;
    private readonly AuthMode _authMode;
    private string? _organizationId;

    private enum AuthMode { OAuth, SessionKey }

    /// <summary>
    /// Create service using OAuth token (auto-detected from credentials).
    /// </summary>
    public static ApiService FromOAuth(string accessToken)
    {
        var svc = new ApiService();
        svc._http.DefaultRequestHeaders.Add("Authorization", $"Bearer {accessToken}");
        svc._http.DefaultRequestHeaders.Add("anthropic-beta", "oauth-2025-04-20");
        return svc;
    }

    /// <summary>
    /// Create service using session cookie (manual fallback).
    /// </summary>
    public static ApiService FromSessionKey(string sessionKey)
    {
        var svc = new ApiService(AuthMode.SessionKey);
        svc._http.DefaultRequestHeaders.Add("Cookie", $"sessionKey={sessionKey}");
        svc._http.DefaultRequestHeaders.Add("anthropic-client-platform", "web_claude_ai");
        return svc;
    }

    /// <summary>
    /// Test constructor — accepts a pre-built HttpClient.
    /// </summary>
    internal ApiService(HttpClient httpClient)
    {
        _http = httpClient;
        _authMode = AuthMode.OAuth;
    }

    private ApiService(AuthMode mode = AuthMode.OAuth)
    {
        _http = new HttpClient();
        _http.DefaultRequestHeaders.Add("accept", "*/*");
        _http.Timeout = TimeSpan.FromSeconds(15);
        _authMode = mode;
    }

    public async Task<UsageData> FetchUsageAsync(CancellationToken ct = default)
    {
        string json;

        if (_authMode == AuthMode.OAuth)
        {
            var response = await _http.GetAsync("https://api.anthropic.com/api/oauth/usage", ct);
            Logger.Log($"OAuth usage response: {(int)response.StatusCode} {response.StatusCode}");

            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                throw new InvalidOperationException("OAuth token expired or invalid. Re-authenticate in the CLI.");

            if (response.StatusCode == (System.Net.HttpStatusCode)429)
                throw new RateLimitedException();

            response.EnsureSuccessStatusCode();
            json = await response.Content.ReadAsStringAsync(ct);
        }
        else
        {
            if (_organizationId == null)
            {
                _organizationId = await FetchOrganizationIdAsync(ct);
                Logger.Log($"Discovered org ID: {_organizationId}");
            }

            var url = $"https://claude.ai/api/organizations/{_organizationId}/usage";
            var response = await _http.GetAsync(url, ct);
            Logger.Log($"Session usage response: {(int)response.StatusCode} {response.StatusCode}");

            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized ||
                response.StatusCode == System.Net.HttpStatusCode.Forbidden)
                throw new InvalidOperationException("Session key expired. Get a new one from browser cookies.");

            if (response.StatusCode == (System.Net.HttpStatusCode)429)
                throw new RateLimitedException();

            response.EnsureSuccessStatusCode();
            json = await response.Content.ReadAsStringAsync(ct);
        }

        Logger.Log($"Usage JSON: {json[..Math.Min(json.Length, 500)]}");
        return ParseUsageJson(json);
    }

    private async Task<string> FetchOrganizationIdAsync(CancellationToken ct)
    {
        var response = await _http.GetAsync("https://claude.ai/api/organizations", ct);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(ct);

        using var doc = JsonDocument.Parse(json);
        var orgs = doc.RootElement;

        if (orgs.ValueKind == JsonValueKind.Array && orgs.GetArrayLength() > 0)
        {
            var orgId = orgs[0].GetProperty("uuid").GetString();
            if (!string.IsNullOrEmpty(orgId))
                return orgId;
        }

        throw new InvalidOperationException("Could not find organization ID. Check your session key.");
    }

    private static UsageData ParseUsageJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        return new UsageData
        {
            CurrentSession = ParseBucket(root, "five_hour"),
            WeeklyAll      = ParseBucket(root, "seven_day"),
            WeeklySonnet   = ParseBucket(root, "seven_day_sonnet"),
            FetchedAtUtc   = DateTime.UtcNow
        };
    }

    private static UsageBucket ParseBucket(JsonElement root, string fieldName)
    {
        var bucket = new UsageBucket();

        if (!root.TryGetProperty(fieldName, out var el) || el.ValueKind == JsonValueKind.Null)
            return bucket;

        if (el.TryGetProperty("utilization", out var util))
            bucket.Utilization = util.GetDouble();

        if (el.TryGetProperty("resets_at", out var resets) && resets.ValueKind == JsonValueKind.String)
        {
            var raw = resets.GetString() ?? "";
            bucket.ResetsAtRaw = raw;
            if (DateTimeOffset.TryParse(raw, out var dto))
                bucket.ResetsAtUtc = dto.UtcDateTime;
        }

        return bucket;
    }

    public void Dispose() => _http.Dispose();
}
