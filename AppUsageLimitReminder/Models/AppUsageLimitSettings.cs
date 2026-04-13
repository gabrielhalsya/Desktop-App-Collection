namespace AppUsageLimitReminder.Models;

public sealed class AppUsageLimitSettings
{
    public int PollingIntervalSeconds { get; set; } = 5;

    public bool ShowWarningBeforeLimit { get; set; } = true;

    public int WarningLeadMinutes { get; set; } = 10;
}
