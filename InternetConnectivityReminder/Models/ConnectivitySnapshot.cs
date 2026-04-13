namespace InternetConnectivityReminder.Models;

public sealed class ConnectivitySnapshot
{
    public DateTime Timestamp { get; init; }

    public string ProbeUrl { get; init; } = string.Empty;

    public ConnectivityHealth Health { get; init; }

    public int? LatencyMilliseconds { get; init; }

    public int? StatusCode { get; init; }

    public string Details { get; init; } = string.Empty;

    public bool IsReachable => Health != ConnectivityHealth.Disconnected && Health != ConnectivityHealth.Checking;

    public string StatusText =>
        Health switch
        {
            ConnectivityHealth.Connected => "Online",
            ConnectivityHealth.Slow => "Slow connection",
            ConnectivityHealth.Disconnected => "Offline",
            _ => "Checking"
        };
}
