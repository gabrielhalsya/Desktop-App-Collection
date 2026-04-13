namespace AppUsageLimitReminder.Services;

public sealed class AppUsageLimitService
{
    public string Summary =>
        "Tracks app runtime against configured limits and decides when to warn or enforce a stop.";
}
