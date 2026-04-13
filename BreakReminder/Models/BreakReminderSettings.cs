namespace BreakReminder.Models;

public sealed class BreakReminderSettings
{
    public int WorkIntervalMinutes { get; set; } = 50;

    public int BreakDurationMinutes { get; set; } = 5;

    public bool RequireAcknowledgement { get; set; } = true;
}
