namespace SystemResourceAlertTool.Models;

public sealed class SystemResourceLogEntry
{
    public DateTime Timestamp { get; set; }

    public string EventType { get; set; } = string.Empty;

    public string Metric { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public double? Value { get; set; }
}
