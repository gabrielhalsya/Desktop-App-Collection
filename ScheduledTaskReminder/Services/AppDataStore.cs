using System.IO;
using System.Text.Json;
using ScheduledTaskReminder.Models;

namespace ScheduledTaskReminder.Services;

public sealed class AppDataStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _settingsPath;
    private readonly string _remindersPath;
    private readonly string _historyPath;

    public AppDataStore()
    {
        var appDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ScheduledTaskReminder");

        Directory.CreateDirectory(appDirectory);

        _settingsPath = Path.Combine(appDirectory, "settings.json");
        _remindersPath = Path.Combine(appDirectory, "reminders.json");
        _historyPath = Path.Combine(appDirectory, "history.json");
    }

    public ScheduledReminderSettings LoadSettings()
    {
        try
        {
            if (File.Exists(_settingsPath))
            {
                var json = File.ReadAllText(_settingsPath);
                var settings = JsonSerializer.Deserialize<ScheduledReminderSettings>(json);
                if (settings is not null)
                {
                    return settings.Sanitize();
                }
            }
        }
        catch
        {
        }

        return new ScheduledReminderSettings().Sanitize();
    }

    public void SaveSettings(ScheduledReminderSettings settings)
    {
        var json = JsonSerializer.Serialize(settings.Clone().Sanitize(), JsonOptions);
        File.WriteAllText(_settingsPath, json);
    }

    public List<ScheduledReminderItem> LoadReminders()
    {
        try
        {
            if (File.Exists(_remindersPath))
            {
                var json = File.ReadAllText(_remindersPath);
                var items = JsonSerializer.Deserialize<List<ScheduledReminderItem>>(json);
                if (items is not null)
                {
                    return items
                        .Select(item => item.Sanitize())
                        .OrderBy(item => item.Title)
                        .ToList();
                }
            }
        }
        catch
        {
        }

        return new List<ScheduledReminderItem>();
    }

    public void SaveReminders(IEnumerable<ScheduledReminderItem> items)
    {
        var payload = items
            .Select(item => item.Clone().Sanitize())
            .OrderBy(item => item.Title)
            .ToList();

        var json = JsonSerializer.Serialize(payload, JsonOptions);
        File.WriteAllText(_remindersPath, json);
    }

    public List<ScheduledReminderLogEntry> LoadHistory()
    {
        try
        {
            if (File.Exists(_historyPath))
            {
                var json = File.ReadAllText(_historyPath);
                var items = JsonSerializer.Deserialize<List<ScheduledReminderLogEntry>>(json);
                if (items is not null)
                {
                    return items
                        .OrderByDescending(entry => entry.Timestamp)
                        .ToList();
                }
            }
        }
        catch
        {
        }

        return new List<ScheduledReminderLogEntry>();
    }

    public void SaveHistory(IEnumerable<ScheduledReminderLogEntry> entries)
    {
        var payload = entries
            .OrderByDescending(entry => entry.Timestamp)
            .ToList();

        var json = JsonSerializer.Serialize(payload, JsonOptions);
        File.WriteAllText(_historyPath, json);
    }
}
