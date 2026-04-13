namespace InternetConnectivityReminder.Models;

public sealed class ConnectivityLogEntry
{
    public DateTime Timestamp { get; set; }

    public string EventType { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public int? LatencyMilliseconds { get; set; }
}
