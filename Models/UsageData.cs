namespace UsageMonitor.Models;

public class UsageBucket
{
    public double Utilization { get; set; }
    public string? ResetsAtRaw { get; set; }
    public DateTime? ResetsAtUtc { get; set; }

    public string ResetCountdown
    {
        get
        {
            if (ResetsAtUtc is not { } reset)
                return ResetsAtRaw ?? "—";
            var delta = reset - DateTime.UtcNow;
            if (delta <= TimeSpan.Zero) return "now";
            if (delta.TotalDays >= 1)
                return $"{(int)delta.TotalDays}d {delta.Hours}h";
            if (delta.TotalHours >= 1)
                return $"{(int)delta.TotalHours}h {delta.Minutes}m";
            if (delta.TotalMinutes >= 1)
                return $"{delta.Minutes}m {delta.Seconds}s";
            return $"{delta.Seconds}s";
        }
    }

    public string ResetDisplay
    {
        get
        {
            if (ResetsAtUtc is not { } reset)
                return "—";
            var local = reset.ToLocalTime();
            var delta = reset - DateTime.UtcNow;
            if (delta.TotalDays >= 1)
                return $"{local:ddd h:mm tt} ({ResetCountdown})";
            return $"in {ResetCountdown}";
        }
    }
}

public class UsageData
{
    public UsageBucket CurrentSession { get; set; } = new(); // five_hour
    public UsageBucket WeeklyAll { get; set; } = new();      // seven_day
    public UsageBucket WeeklySonnet { get; set; } = new();   // seven_day_sonnet
    public DateTime FetchedAtUtc { get; set; } = DateTime.UtcNow;
}
