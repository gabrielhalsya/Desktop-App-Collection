namespace StartupChecklistReminder.Models;

public sealed class StartupChecklistSettings
{
    public bool RunOnStartup { get; set; } = true;

    public bool ShowChecklistImmediately { get; set; } = true;

    public bool RequireCompletion { get; set; }
}
