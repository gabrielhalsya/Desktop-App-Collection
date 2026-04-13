namespace FileFolderChangeReminder.Models;

public sealed class FileFolderChangeReminderSettings
{
    public int StaleThresholdHours { get; set; } = 24;

    public bool IncludeSubdirectories { get; set; } = true;

    public bool NotifyOnAnyChange { get; set; }
}
