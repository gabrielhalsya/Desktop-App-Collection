namespace ScheduledTaskReminder.Models;

public sealed class ReminderListRow
{
    public Guid Id { get; init; }

    public string Title { get; init; } = string.Empty;

    public string Schedule { get; init; } = string.Empty;

    public string NextDue { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;
}
