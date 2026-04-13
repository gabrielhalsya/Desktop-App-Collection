using System.IO;
using System.Text.Json;
using InternetConnectivityReminder.Models;

namespace InternetConnectivityReminder.Services;

public sealed class AppDataStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _settingsPath;
    private readonly string _historyPath;

    public AppDataStore()
    {
        var appDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "InternetConnectivityReminder");

        Directory.CreateDirectory(appDirectory);
        _settingsPath = Path.Combine(appDirectory, "settings.json");
        _historyPath = Path.Combine(appDirectory, "history.json");
    }

    public InternetConnectivitySettings LoadSettings()
    {
        try
        {
            if (File.Exists(_settingsPath))
            {
                var json = File.ReadAllText(_settingsPath);
                var settings = JsonSerializer.Deserialize<InternetConnectivitySettings>(json);
                if (settings is not null)
                {
                    return settings.Sanitize();
                }
            }
        }
        catch
        {
        }

        return new InternetConnectivitySettings().Sanitize();
    }

    public void SaveSettings(InternetConnectivitySettings settings)
    {
        var json = JsonSerializer.Serialize(settings.Clone().Sanitize(), JsonOptions);
        File.WriteAllText(_settingsPath, json);
    }

    public List<ConnectivityLogEntry> LoadHistory()
    {
        try
        {
            if (File.Exists(_historyPath))
            {
                var json = File.ReadAllText(_historyPath);
                var history = JsonSerializer.Deserialize<List<ConnectivityLogEntry>>(json);
                if (history is not null)
                {
                    return history.OrderByDescending(entry => entry.Timestamp).ToList();
                }
            }
        }
        catch
        {
        }

        return new List<ConnectivityLogEntry>();
    }

    public void SaveHistory(IEnumerable<ConnectivityLogEntry> history)
    {
        var ordered = history.OrderByDescending(entry => entry.Timestamp).ToList();
        var json = JsonSerializer.Serialize(ordered, JsonOptions);
        File.WriteAllText(_historyPath, json);
    }
}
