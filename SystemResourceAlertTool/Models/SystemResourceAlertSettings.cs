using System.IO;

namespace SystemResourceAlertTool.Models;

public sealed class SystemResourceAlertSettings
{
    public int SampleIntervalSeconds { get; set; } = 20;

    public int CpuThresholdPercent { get; set; } = 85;

    public int RamThresholdPercent { get; set; } = 85;

    public int DiskUsedThresholdPercent { get; set; } = 90;

    public int TemperatureThresholdCelsius { get; set; } = 80;

    public bool MonitorCpu { get; set; } = true;

    public bool MonitorRam { get; set; } = true;

    public bool MonitorDisk { get; set; } = true;

    public bool MonitorTemperature { get; set; } = true;

    public bool ShowTrayNotification { get; set; } = true;

    public bool ShowPopup { get; set; } = false;

    public bool PlaySound { get; set; } = true;

    public bool RunOnStartup { get; set; }

    public int MaxHistoryEntries { get; set; } = 300;

    public string DriveRoot { get; set; } = string.Empty;

    public SystemResourceAlertSettings Clone()
    {
        return new SystemResourceAlertSettings
        {
            SampleIntervalSeconds = SampleIntervalSeconds,
            CpuThresholdPercent = CpuThresholdPercent,
            RamThresholdPercent = RamThresholdPercent,
            DiskUsedThresholdPercent = DiskUsedThresholdPercent,
            TemperatureThresholdCelsius = TemperatureThresholdCelsius,
            MonitorCpu = MonitorCpu,
            MonitorRam = MonitorRam,
            MonitorDisk = MonitorDisk,
            MonitorTemperature = MonitorTemperature,
            ShowTrayNotification = ShowTrayNotification,
            ShowPopup = ShowPopup,
            PlaySound = PlaySound,
            RunOnStartup = RunOnStartup,
            MaxHistoryEntries = MaxHistoryEntries,
            DriveRoot = DriveRoot
        };
    }

    public SystemResourceAlertSettings Sanitize()
    {
        SampleIntervalSeconds = Math.Clamp(SampleIntervalSeconds, 5, 3600);
        CpuThresholdPercent = Math.Clamp(CpuThresholdPercent, 1, 100);
        RamThresholdPercent = Math.Clamp(RamThresholdPercent, 1, 100);
        DiskUsedThresholdPercent = Math.Clamp(DiskUsedThresholdPercent, 1, 100);
        TemperatureThresholdCelsius = Math.Clamp(TemperatureThresholdCelsius, 30, 120);
        MaxHistoryEntries = Math.Clamp(MaxHistoryEntries, 50, 1000);

        if (string.IsNullOrWhiteSpace(DriveRoot))
        {
            DriveRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
        }

        return this;
    }
}
