using System.Text.Json;
using DesktopApps.Reminders.Core;

namespace DesktopApps.Reminders.Infrastructure;

public sealed class JsonListStore<TEntry> : IHistoryStore<TEntry>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _filePath;
    private readonly Func<IEnumerable<TEntry>, IReadOnlyList<TEntry>> _normalize;

    public JsonListStore(
        string appKey,
        string fileName,
        Func<IEnumerable<TEntry>, IReadOnlyList<TEntry>>? normalize = null)
    {
        var directory = LocalAppDataPathBuilder.GetOrCreateAppDirectory(appKey);
        _filePath = Path.Combine(directory, fileName);
        _normalize = normalize ?? (entries => entries.ToList());
    }

    public IReadOnlyList<TEntry> Load()
    {
        try
        {
            if (File.Exists(_filePath))
            {
                var json = File.ReadAllText(_filePath);
                var items = JsonSerializer.Deserialize<List<TEntry>>(json);
                if (items is not null)
                {
                    return _normalize(items);
                }
            }
        }
        catch
        {
        }

        return Array.Empty<TEntry>();
    }

    public void Save(IEnumerable<TEntry> entries)
    {
        var normalized = _normalize(entries);
        var json = JsonSerializer.Serialize(normalized, JsonOptions);
        File.WriteAllText(_filePath, json);
    }
}
