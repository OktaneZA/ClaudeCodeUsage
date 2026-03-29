using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace UsageMonitor.Services;

public class AppSettings
{
    public string SessionKey { get; set; } = string.Empty;
    public double WindowLeft { get; set; } = -1;
    public double WindowTop { get; set; } = -1;
    public double Opacity { get; set; } = 0.85;
}

/// <summary>
/// OAuth credentials auto-detected from ~/.claude/.credentials.json.
/// </summary>
public class OAuthCredentials
{
    public string AccessToken { get; set; } = string.Empty;
    public long ExpiresAt { get; set; }
    public string SubscriptionType { get; set; } = string.Empty;

    public bool IsExpired =>
        DateTimeOffset.FromUnixTimeMilliseconds(ExpiresAt) < DateTimeOffset.UtcNow;
}

public class SettingsService
{
    private static readonly string ConfigPath =
        Path.Combine(
            Path.GetDirectoryName(Process.GetCurrentProcess().MainModule?.FileName)
            ?? AppContext.BaseDirectory,
            "config.json");

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public AppSettings Load()
    {
        if (!File.Exists(ConfigPath))
            return new AppSettings();
        try
        {
            var json = File.ReadAllText(ConfigPath);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOpts) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        var json = JsonSerializer.Serialize(settings, JsonOpts);
        File.WriteAllText(ConfigPath, json);
    }

    /// <summary>
    /// Tries to read OAuth credentials from the CLI tool's credentials file.
    /// Returns null if not found or expired.
    /// </summary>
    public OAuthCredentials? TryLoadOAuthCredentials()
    {
        try
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var credPath = Path.Combine(home, ".claude", ".credentials.json");

            if (!File.Exists(credPath))
            {
                Logger.Log($"OAuth credentials not found at {credPath}");
                return null;
            }

            var json = File.ReadAllText(credPath);
            using var doc = JsonDocument.Parse(json);

            if (!doc.RootElement.TryGetProperty("claudeAiOauth", out var oauth))
            {
                Logger.Log("No claudeAiOauth property in credentials");
                return null;
            }

            var creds = new OAuthCredentials
            {
                AccessToken = oauth.GetProperty("accessToken").GetString() ?? "",
                ExpiresAt = oauth.GetProperty("expiresAt").GetInt64(),
                SubscriptionType = oauth.TryGetProperty("subscriptionType", out var sub)
                    ? sub.GetString() ?? "" : ""
            };

            if (creds.IsExpired)
            {
                Logger.Log($"OAuth token expired at {DateTimeOffset.FromUnixTimeMilliseconds(creds.ExpiresAt):u}");
                return null;
            }

            Logger.Log($"OAuth credentials loaded — subscription: {creds.SubscriptionType}, expires: {DateTimeOffset.FromUnixTimeMilliseconds(creds.ExpiresAt):u}");
            return creds;
        }
        catch (Exception ex)
        {
            Logger.Log("Failed to load OAuth credentials", ex);
            return null;
        }
    }
}
