namespace DesktopApps.Reminders.Infrastructure;

public static class LocalAppDataPathBuilder
{
    public static string GetOrCreateAppDirectory(string appKey)
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var safeAppKey = string.Concat(appKey.Where(ch => !Path.GetInvalidFileNameChars().Contains(ch)));
        var appDirectory = Path.Combine(root, safeAppKey);
        Directory.CreateDirectory(appDirectory);
        return appDirectory;
    }
}
