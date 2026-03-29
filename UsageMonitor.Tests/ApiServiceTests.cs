using System.Net;
using System.Net.Http;
using UsageMonitor.Services;
using Xunit;

namespace UsageMonitor.Tests;

public class ApiServiceTests
{
    [Fact]
    public async Task FetchUsageAsync_ParsesFiveHourUtilization()
    {
        var sut = BuildService(HttpStatusCode.OK, FullUsageJson);
        Assert.Equal(35.0, (await sut.FetchUsageAsync()).CurrentSession.Utilization);
    }

    [Fact]
    public async Task FetchUsageAsync_ParsesSevenDayUtilization()
    {
        var sut = BuildService(HttpStatusCode.OK, FullUsageJson);
        Assert.Equal(12.5, (await sut.FetchUsageAsync()).WeeklyAll.Utilization);
    }

    [Fact]
    public async Task FetchUsageAsync_ParsesSevenDaySonnetUtilization()
    {
        var sut = BuildService(HttpStatusCode.OK, FullUsageJson);
        Assert.Equal(5.0, (await sut.FetchUsageAsync()).WeeklySonnet.Utilization);
    }

    [Fact]
    public async Task FetchUsageAsync_ParsesResetTimestamp()
    {
        var sut = BuildService(HttpStatusCode.OK, FullUsageJson);
        var result = await sut.FetchUsageAsync();
        Assert.NotNull(result.CurrentSession.ResetsAtUtc);
        Assert.Equal(new DateTime(2099, 6, 15, 12, 30, 0, DateTimeKind.Utc),
                     result.CurrentSession.ResetsAtUtc!.Value);
    }

    [Fact]
    public async Task FetchUsageAsync_ParsesAllBucketsTogether()
    {
        var sut = BuildService(HttpStatusCode.OK, FullUsageJson);
        var result = await sut.FetchUsageAsync();
        Assert.Equal(35.0, result.CurrentSession.Utilization);
        Assert.Equal(12.5, result.WeeklyAll.Utilization);
        Assert.Equal(5.0,  result.WeeklySonnet.Utilization);
        Assert.NotNull(result.CurrentSession.ResetsAtUtc);
        Assert.NotNull(result.WeeklyAll.ResetsAtUtc);
    }

    [Fact]
    public async Task FetchUsageAsync_WhenBucketIsNull_ReturnsZeroUtilization()
    {
        var json = """{"five_hour": null, "seven_day": null, "seven_day_sonnet": null}""";
        var sut = BuildService(HttpStatusCode.OK, json);
        var result = await sut.FetchUsageAsync();
        Assert.Equal(0.0, result.CurrentSession.Utilization);
        Assert.Equal(0.0, result.WeeklyAll.Utilization);
        Assert.Equal(0.0, result.WeeklySonnet.Utilization);
    }

    [Fact]
    public async Task FetchUsageAsync_WhenBucketFieldMissing_ReturnsZeroUtilization()
    {
        var json = """{"five_hour": {"utilization": 10.0, "resets_at": null}}""";
        var sut = BuildService(HttpStatusCode.OK, json);
        var result = await sut.FetchUsageAsync();
        Assert.Equal(10.0, result.CurrentSession.Utilization);
        Assert.Equal(0.0,  result.WeeklyAll.Utilization);
        Assert.Equal(0.0,  result.WeeklySonnet.Utilization);
    }

    [Fact]
    public async Task FetchUsageAsync_WhenResetIsNull_UtcValueIsNull()
    {
        var json = """{"five_hour": {"utilization": 50.0, "resets_at": null}}""";
        var sut = BuildService(HttpStatusCode.OK, json);
        Assert.Null((await sut.FetchUsageAsync()).CurrentSession.ResetsAtUtc);
    }

    [Fact]
    public async Task FetchUsageAsync_WhenResponseIsMinimalJson_DoesNotCrash()
    {
        var sut = BuildService(HttpStatusCode.OK, "{}");
        var result = await sut.FetchUsageAsync();
        Assert.Equal(0.0, result.CurrentSession.Utilization);
        Assert.Equal(0.0, result.WeeklyAll.Utilization);
    }

    [Fact]
    public async Task FetchUsageAsync_ExtraFieldsAreIgnored()
    {
        var json = """
        {
            "five_hour": {"utilization": 1.0, "resets_at": null},
            "seven_day": {"utilization": 2.0, "resets_at": null},
            "seven_day_sonnet": {"utilization": 3.0, "resets_at": null},
            "iguana_necktie": null,
            "extra_usage": null
        }
        """;
        var sut = BuildService(HttpStatusCode.OK, json);
        var result = await sut.FetchUsageAsync();
        Assert.Equal(1.0, result.CurrentSession.Utilization);
        Assert.Equal(2.0, result.WeeklyAll.Utilization);
        Assert.Equal(3.0, result.WeeklySonnet.Utilization);
    }

    [Fact]
    public async Task FetchUsageAsync_On401_ThrowsInvalidOperationException()
    {
        var sut = BuildService(HttpStatusCode.Unauthorized, "{}");
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => sut.FetchUsageAsync());
        Assert.Contains("expired", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task FetchUsageAsync_On429_ThrowsRateLimitedException()
    {
        var sut = BuildService(HttpStatusCode.TooManyRequests, "{}");
        await Assert.ThrowsAsync<RateLimitedException>(() => sut.FetchUsageAsync());
    }

    [Fact]
    public async Task FetchUsageAsync_On500_ThrowsHttpRequestException()
    {
        var sut = BuildService(HttpStatusCode.InternalServerError, "");
        await Assert.ThrowsAsync<HttpRequestException>(() => sut.FetchUsageAsync());
    }

    [Fact]
    public async Task FetchUsageAsync_SetsFetchedAtUtcToApproximatelyNow()
    {
        var before = DateTime.UtcNow.AddSeconds(-1);
        var result = await BuildService(HttpStatusCode.OK, FullUsageJson).FetchUsageAsync();
        Assert.InRange(result.FetchedAtUtc, before, DateTime.UtcNow.AddSeconds(1));
    }

    [Fact]
    public async Task FetchUsageAsync_WhenCancelled_ThrowsOperationCanceledException()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var sut = BuildService(HttpStatusCode.OK, FullUsageJson);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sut.FetchUsageAsync(cts.Token));
    }

    [Fact]
    public void Dispose_DoesNotThrow()
    {
        var sut = BuildService(HttpStatusCode.OK, FullUsageJson);
        Assert.Null(Record.Exception(() => sut.Dispose()));
    }

    // =========================================================================

    private const string FullUsageJson = """
    {
        "five_hour":        { "utilization": 35.0, "resets_at": "2099-06-15T12:30:00Z" },
        "seven_day":        { "utilization": 12.5, "resets_at": "2099-06-20T03:59:59Z" },
        "seven_day_sonnet": { "utilization": 5.0,  "resets_at": null }
    }
    """;

    private static ApiService BuildService(HttpStatusCode statusCode, string responseBody)
    {
        var handler = new FakeHttpMessageHandler(statusCode, responseBody);
        return new ApiService(new HttpClient(handler));
    }
}

internal class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly HttpStatusCode _statusCode;
    private readonly string _responseBody;

    public FakeHttpMessageHandler(HttpStatusCode statusCode, string responseBody)
    {
        _statusCode   = statusCode;
        _responseBody = responseBody;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new HttpResponseMessage(_statusCode)
        {
            Content = new StringContent(_responseBody)
        });
    }
}
