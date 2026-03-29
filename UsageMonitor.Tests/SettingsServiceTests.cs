using System.IO;
using UsageMonitor.Services;
using Xunit;

namespace UsageMonitor.Tests;

public class SettingsServiceTests : IDisposable
{
    private static readonly string ConfigPath =
        Path.Combine(AppContext.BaseDirectory, "config.json");

    private readonly SettingsService _sut = new();

    public void Dispose()
    {
        if (File.Exists(ConfigPath))
            File.Delete(ConfigPath);
    }

    [Fact]
    public void Load_WhenNoConfigFile_ReturnsDefaultSettings()
    {
        EnsureNoConfig();
        var settings = _sut.Load();
        Assert.Equal(string.Empty, settings.SessionKey);
        Assert.Equal(-1, settings.WindowLeft);
        Assert.Equal(-1, settings.WindowTop);
        Assert.Equal(0.85, settings.Opacity);
    }

    [Fact]
    public void Load_WhenCorruptJson_ReturnsDefaults()
    {
        File.WriteAllText(ConfigPath, "{ not valid json }}}");
        Assert.Equal(string.Empty, _sut.Load().SessionKey);
    }

    [Fact]
    public void Load_WhenEmpty_ReturnsDefaults()
    {
        File.WriteAllText(ConfigPath, "");
        Assert.Equal(string.Empty, _sut.Load().SessionKey);
    }

    [Fact]
    public void Load_WhenJsonNull_ReturnsDefaults()
    {
        File.WriteAllText(ConfigPath, "null");
        var s = _sut.Load();
        Assert.NotNull(s);
        Assert.Equal(string.Empty, s.SessionKey);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsSessionKey()
    {
        _sut.Save(new AppSettings { SessionKey = "sk-ant-sid01-test123" });
        Assert.Equal("sk-ant-sid01-test123", _sut.Load().SessionKey);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsWindowPosition()
    {
        _sut.Save(new AppSettings { WindowLeft = 123.5, WindowTop = 456.75 });
        var loaded = _sut.Load();
        Assert.Equal(123.5, loaded.WindowLeft);
        Assert.Equal(456.75, loaded.WindowTop);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsOpacity()
    {
        _sut.Save(new AppSettings { Opacity = 0.6 });
        Assert.Equal(0.6, _sut.Load().Opacity);
    }

    [Fact]
    public void Save_WritesIndentedJson()
    {
        _sut.Save(new AppSettings { SessionKey = "sk-ant-sid01-abc" });
        var json = File.ReadAllText(ConfigPath);
        Assert.Contains(Environment.NewLine, json);
        Assert.Contains("SessionKey", json);
    }

    [Fact]
    public void Load_WhenOnlySessionKeyInFile_OthersGetDefaults()
    {
        File.WriteAllText(ConfigPath, """{"SessionKey": "sk-ant-sid01-partial"}""");
        var loaded = _sut.Load();
        Assert.Equal("sk-ant-sid01-partial", loaded.SessionKey);
        Assert.Equal(-1, loaded.WindowLeft);
        Assert.Equal(0.85, loaded.Opacity);
    }

    [Fact]
    public void Load_WhenOnlyPositionInFile_SessionKeyIsEmpty()
    {
        File.WriteAllText(ConfigPath, """{"WindowLeft": 100, "WindowTop": 200}""");
        var loaded = _sut.Load();
        Assert.Equal(string.Empty, loaded.SessionKey);
        Assert.Equal(100, loaded.WindowLeft);
    }

    [Fact]
    public void OAuthCredentials_WhenExpiresAtInFuture_IsNotExpired()
    {
        var creds = new OAuthCredentials
        {
            AccessToken = "sk-ant-oat01-test",
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeMilliseconds()
        };
        Assert.False(creds.IsExpired);
    }

    [Fact]
    public void OAuthCredentials_WhenExpiresAtInPast_IsExpired()
    {
        var creds = new OAuthCredentials
        {
            AccessToken = "sk-ant-oat01-test",
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(-1).ToUnixTimeMilliseconds()
        };
        Assert.True(creds.IsExpired);
    }

    [Fact]
    public void TryLoadOAuthCredentials_DoesNotThrow()
    {
        var result = _sut.TryLoadOAuthCredentials();
        _ = result;
    }

    private static void EnsureNoConfig()
    {
        if (File.Exists(ConfigPath))
            File.Delete(ConfigPath);
    }
}
