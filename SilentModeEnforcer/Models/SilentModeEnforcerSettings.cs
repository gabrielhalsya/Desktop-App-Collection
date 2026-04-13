namespace SilentModeEnforcer.Models;

public sealed class SilentModeEnforcerSettings
{
    public bool RestorePreviousVolume { get; set; } = true;

    public bool MuteOnSchedule { get; set; } = true;

    public int FadeSeconds { get; set; } = 1;
}
