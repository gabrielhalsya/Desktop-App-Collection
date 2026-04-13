namespace DesktopStickyNotes.Models;

public sealed class DesktopStickyNoteSettings
{
    public bool KeepNotesOnTop { get; set; } = true;

    public bool EnableAlertSounds { get; set; } = true;

    public int DefaultWidth { get; set; } = 260;
}
