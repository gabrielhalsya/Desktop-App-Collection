namespace ScheduledTaskReminder.Models;

public sealed record ScheduledReminderNotification(
    Guid ReminderId,
    string Title,
    string Message,
    DateTime OccurrenceTime,
    string ScheduleSummary);
