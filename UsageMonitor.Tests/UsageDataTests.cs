using UsageMonitor.Models;
using Xunit;

namespace UsageMonitor.Tests;

public class UsageDataTests
{
    [Fact]
    public void ResetCountdown_WhenResetIsInThePast_ReturnsNow()
    {
        var bucket = new UsageBucket { ResetsAtUtc = DateTime.UtcNow.AddSeconds(-5) };
        Assert.Equal("now", bucket.ResetCountdown);
    }

    [Fact]
    public void ResetCountdown_WhenUnderOneMinute_ShowsSeconds()
    {
        var bucket = new UsageBucket { ResetsAtUtc = DateTime.UtcNow.AddSeconds(45) };
        Assert.Matches(@"^\d+s$", bucket.ResetCountdown);
    }

    [Fact]
    public void ResetCountdown_WhenMinutesRange_ShowsMinutesAndSeconds()
    {
        var bucket = new UsageBucket { ResetsAtUtc = DateTime.UtcNow.AddMinutes(4).AddSeconds(22) };
        Assert.Matches(@"^\d+m \d+s$", bucket.ResetCountdown);
    }

    [Fact]
    public void ResetCountdown_WhenHoursRange_ShowsHoursAndMinutes()
    {
        var bucket = new UsageBucket { ResetsAtUtc = DateTime.UtcNow.AddHours(3).AddMinutes(42) };
        Assert.Matches(@"^\d+h \d+m$", bucket.ResetCountdown);
    }

    [Fact]
    public void ResetCountdown_WhenDaysRange_ShowsDaysAndHours()
    {
        var bucket = new UsageBucket { ResetsAtUtc = DateTime.UtcNow.AddDays(2).AddHours(5) };
        Assert.Matches(@"^\d+d \d+h$", bucket.ResetCountdown);
    }

    [Fact]
    public void ResetCountdown_WhenNoUtcValue_FallsBackToRawString()
    {
        var bucket = new UsageBucket { ResetsAtUtc = null, ResetsAtRaw = "2099-01-01T00:00:00Z" };
        Assert.Equal("2099-01-01T00:00:00Z", bucket.ResetCountdown);
    }

    [Fact]
    public void ResetCountdown_WhenNoUtcAndNoRaw_ReturnsDash()
    {
        var bucket = new UsageBucket { ResetsAtUtc = null, ResetsAtRaw = null };
        Assert.Equal("\u2014", bucket.ResetCountdown);
    }

    [Fact]
    public void ResetDisplay_WhenNoUtc_ReturnsDash()
    {
        var bucket = new UsageBucket { ResetsAtUtc = null };
        Assert.Equal("\u2014", bucket.ResetDisplay);
    }

    [Fact]
    public void ResetDisplay_WhenUnderOneDay_StartsWithIn()
    {
        var bucket = new UsageBucket { ResetsAtUtc = DateTime.UtcNow.AddHours(3) };
        Assert.StartsWith("in ", bucket.ResetDisplay);
    }

    [Fact]
    public void ResetDisplay_WhenOverOneDay_ContainsParenthesizedCountdown()
    {
        var bucket = new UsageBucket { ResetsAtUtc = DateTime.UtcNow.AddDays(3) };
        Assert.Contains("(", bucket.ResetDisplay);
        Assert.Contains(")", bucket.ResetDisplay);
    }

    [Fact]
    public void NewBucket_UtilizationDefaultsToZero()
    {
        Assert.Equal(0.0, new UsageBucket().Utilization);
    }

    [Fact]
    public void NewBucket_ResetsAtUtcDefaultsToNull()
    {
        Assert.Null(new UsageBucket().ResetsAtUtc);
    }

    [Fact]
    public void NewUsageData_AllBucketsAreInitialized()
    {
        var data = new UsageData();
        Assert.NotNull(data.CurrentSession);
        Assert.NotNull(data.WeeklyAll);
        Assert.NotNull(data.WeeklySonnet);
    }

    [Fact]
    public void NewUsageData_FetchedAtUtcIsRecentlySet()
    {
        var before = DateTime.UtcNow.AddSeconds(-1);
        var data = new UsageData();
        var after = DateTime.UtcNow.AddSeconds(1);
        Assert.InRange(data.FetchedAtUtc, before, after);
    }

    [Fact]
    public void NewUsageData_AllBucketsDefaultToZeroUtilization()
    {
        var data = new UsageData();
        Assert.Equal(0.0, data.CurrentSession.Utilization);
        Assert.Equal(0.0, data.WeeklyAll.Utilization);
        Assert.Equal(0.0, data.WeeklySonnet.Utilization);
    }
}
