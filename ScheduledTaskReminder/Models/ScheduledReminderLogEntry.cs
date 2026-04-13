namespace ScheduledTaskReminder.Models;

public sealed class ScheduledReminderLogEntry
{
    public DateTime Timestamp { get; set; }

    public Guid ReminderId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string EventType { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public DateTime? OccurrenceTime { get; set; }
}
