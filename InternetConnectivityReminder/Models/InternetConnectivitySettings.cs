namespace InternetConnectivityReminder.Models;

public sealed class InternetConnectivitySettings
{
    public string ProbeUrl { get; set; } = "https://www.msftconnecttest.com/connecttest.txt";

    public int ProbeIntervalSeconds { get; set; } = 20;

    public int RequestTimeoutSeconds { get; set; } = 8;

    public int SlowConnectionMilliseconds { get; set; } = 800;

    public bool NotifyOnDisconnect { get; set; } = true;

    public bool NotifyOnRestore { get; set; } = true;

    public bool NotifyOnSlow { get; set; } = true;

    public bool ShowTrayNotification { get; set; } = true;

    public bool ShowPopup { get; set; } = false;

    public bool PlaySound { get; set; } = true;

    public bool RunOnStartup { get; set; }

    public int MaxHistoryEntries { get; set; } = 300;

    public InternetConnectivitySettings Clone()
    {
        return new InternetConnectivitySettings
        {
            ProbeUrl = ProbeUrl,
            ProbeIntervalSeconds = ProbeIntervalSeconds,
            RequestTimeoutSeconds = RequestTimeoutSeconds,
            SlowConnectionMilliseconds = SlowConnectionMilliseconds,
            NotifyOnDisconnect = NotifyOnDisconnect,
            NotifyOnRestore = NotifyOnRestore,
            NotifyOnSlow = NotifyOnSlow,
            ShowTrayNotification = ShowTrayNotification,
            ShowPopup = ShowPopup,
            PlaySound = PlaySound,
            RunOnStartup = RunOnStartup,
            MaxHistoryEntries = MaxHistoryEntries
        };
    }

    public InternetConnectivitySettings Sanitize()
    {
        ProbeUrl = string.IsNullOrWhiteSpace(ProbeUrl)
            ? "https://www.msftconnecttest.com/connecttest.txt"
            : ProbeUrl.Trim();
        ProbeIntervalSeconds = Math.Clamp(ProbeIntervalSeconds, 5, 3600);
        RequestTimeoutSeconds = Math.Clamp(RequestTimeoutSeconds, 2, 60);
        SlowConnectionMilliseconds = Math.Clamp(SlowConnectionMilliseconds, 50, 10000);
        MaxHistoryEntries = Math.Clamp(MaxHistoryEntries, 50, 1000);
        return this;
    }
}
