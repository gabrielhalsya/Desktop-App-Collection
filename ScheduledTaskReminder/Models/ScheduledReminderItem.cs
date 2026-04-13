namespace ScheduledTaskReminder.Models;

public sealed class ScheduledReminderItem
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Title { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public bool IsEnabled { get; set; } = true;

    public ReminderRecurrence Recurrence { get; set; } = ReminderRecurrence.Once;

    public DateTime StartDate { get; set; } = DateTime.Today;

    public int Hour { get; set; } = DateTime.Now.Hour;

    public int Minute { get; set; } = DateTime.Now.Minute;

    public DayOfWeek WeeklyDay { get; set; } = DateTime.Today.DayOfWeek;

    public int MonthlyDay { get; set; } = DateTime.Today.Day;

    public DateTime? LastAcknowledgedOccurrence { get; set; }

    public DateTime? PendingOccurrence { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    public ScheduledReminderItem Clone()
    {
        return new ScheduledReminderItem
        {
            Id = Id,
            Title = Title,
            Message = Message,
            IsEnabled = IsEnabled,
            Recurrence = Recurrence,
            StartDate = StartDate,
            Hour = Hour,
            Minute = Minute,
            WeeklyDay = WeeklyDay,
            MonthlyDay = MonthlyDay,
            LastAcknowledgedOccurrence = LastAcknowledgedOccurrence,
            PendingOccurrence = PendingOccurrence,
            CreatedAt = CreatedAt,
            UpdatedAt = UpdatedAt
        };
    }

    public ScheduledReminderItem Sanitize()
    {
        if (Id == Guid.Empty)
        {
            Id = Guid.NewGuid();
        }

        Title = (Title ?? string.Empty).Trim();
        Message = (Message ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(Title))
        {
            Title = "Reminder";
        }

        if (StartDate == default)
        {
            StartDate = DateTime.Today;
        }

        StartDate = StartDate.Date;
        Hour = Math.Clamp(Hour, 0, 23);
        Minute = Math.Clamp(Minute, 0, 59);
        MonthlyDay = Math.Clamp(MonthlyDay, 1, 31);

        if (CreatedAt == default)
        {
            CreatedAt = DateTime.Now;
        }

        UpdatedAt = DateTime.Now;
        return this;
    }

    public DateTime ComposeDateTime(DateTime date)
    {
        return date.Date.AddHours(Hour).AddMinutes(Minute);
    }
}
