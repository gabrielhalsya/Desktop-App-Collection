namespace DesktopApps.Reminders.Core;

public interface ISettingsStore<TSettings>
    where TSettings : class, new()
{
    TSettings Load();

    void Save(TSettings settings);
}
