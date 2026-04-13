using System.Text.Json;
using DesktopApps.Reminders.Core;

namespace DesktopApps.Reminders.Infrastructure;

public sealed class JsonObjectStore<TSettings> : ISettingsStore<TSettings>
    where TSettings : class, new()
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _filePath;
    private readonly Func<TSettings, TSettings> _normalize;

    public JsonObjectStore(
        string appKey,
        string fileName,
        Func<TSettings, TSettings>? normalize = null)
    {
        var directory = LocalAppDataPathBuilder.GetOrCreateAppDirectory(appKey);
        _filePath = Path.Combine(directory, fileName);
        _normalize = normalize ?? (settings => settings);
    }

    public TSettings Load()
    {
        try
        {
            if (File.Exists(_filePath))
            {
                var json = File.ReadAllText(_filePath);
                var settings = JsonSerializer.Deserialize<TSettings>(json);
                if (settings is not null)
                {
                    return _normalize(settings);
                }
            }
        }
        catch
        {
        }

        return _normalize(new TSettings());
    }

    public void Save(TSettings settings)
    {
        var json = JsonSerializer.Serialize(_normalize(settings), JsonOptions);
        File.WriteAllText(_filePath, json);
    }
}
