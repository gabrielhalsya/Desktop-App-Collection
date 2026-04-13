namespace ScheduledTaskReminder.Models;

public sealed class ScheduledReminderSettings
{
    public bool RunOnStartup { get; set; }

    public bool PlaySound { get; set; } = true;

    public bool ShowTrayNotification { get; set; } = true;

    public bool KeepPopupOnTop { get; set; } = true;

    public int MonitorIntervalSeconds { get; set; } = 20;

    public int MaxHistoryEntries { get; set; } = 300;

    public ScheduledReminderSettings Clone()
    {
        return new ScheduledReminderSettings
        {
            RunOnStartup = RunOnStartup,
            PlaySound = PlaySound,
            ShowTrayNotification = ShowTrayNotification,
            KeepPopupOnTop = KeepPopupOnTop,
            MonitorIntervalSeconds = MonitorIntervalSeconds,
            MaxHistoryEntries = MaxHistoryEntries
        };
    }

    public ScheduledReminderSettings Sanitize()
    {
        MonitorIntervalSeconds = Math.Clamp(MonitorIntervalSeconds, 5, 3600);
        MaxHistoryEntries = Math.Clamp(MaxHistoryEntries, 50, 1000);
        return this;
    }
}
