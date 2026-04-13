namespace DesktopApps.Reminders.Core;

public interface IHistoryStore<TEntry>
{
    IReadOnlyList<TEntry> Load();

    void Save(IEnumerable<TEntry> entries);
}
