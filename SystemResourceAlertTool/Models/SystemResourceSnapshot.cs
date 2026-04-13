namespace SystemResourceAlertTool.Models;

public sealed class SystemResourceSnapshot
{
    public DateTime Timestamp { get; init; }

    public double CpuPercent { get; init; }

    public double RamPercent { get; init; }

    public double DiskUsedPercent { get; init; }

    public double DiskFreeGb { get; init; }

    public string DriveRoot { get; init; } = string.Empty;

    public double? TemperatureCelsius { get; init; }

    public bool IsTemperatureSupported { get; init; }

    public string SummaryText =>
        $"CPU {CpuPercent:F0}% | RAM {RamPercent:F0}% | Disk {DiskUsedPercent:F0}%";
}
