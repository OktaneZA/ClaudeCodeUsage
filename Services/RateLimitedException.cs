namespace UsageMonitor.Services;

/// <summary>
/// Thrown when the usage API returns HTTP 429 (Too Many Requests).
/// </summary>
public class RateLimitedException : Exception
{
    public RateLimitedException()
        : base("Rate limited (429). Backing off.") { }

    public RateLimitedException(string message)
        : base(message) { }
}
