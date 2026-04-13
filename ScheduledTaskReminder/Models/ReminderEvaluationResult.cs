namespace ScheduledTaskReminder.Models;

public sealed class ReminderEvaluationResult
{
    public DateTime? DueOccurrence { get; init; }

    public DateTime? NextOccurrence { get; init; }
}
