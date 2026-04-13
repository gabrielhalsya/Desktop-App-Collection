using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using SystemResourceAlertTool.Models;
using FormsToolTipIcon = System.Windows.Forms.ToolTipIcon;

namespace SystemResourceAlertTool.Services;

public sealed class SystemResourceSampleService : IDisposable
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private sealed class MemoryStatusEx
    {
        public uint Length = (uint)Marshal.SizeOf<MemoryStatusEx>();
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatusEx buffer);

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint LowDateTime;
        public uint HighDateTime;

        public ulong ToUInt64() => ((ulong)HighDateTime << 32) | LowDateTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(
        out FileTime idleTime,
        out FileTime kernelTime,
        out FileTime userTime);

    private readonly DispatcherTimer _timer;
    private SystemResourceAlertSettings _settings;
    private SystemResourceSnapshot? _lastSnapshot;
    private bool _cpuAlertArmed = true;
    private bool _ramAlertArmed = true;
    private bool _diskAlertArmed = true;
    private bool _temperatureAlertArmed = true;
    private ulong _previousIdleTime;
    private ulong _previousKernelTime;
    private ulong _previousUserTime;
    private bool _hasCpuBaseline;

    public SystemResourceSampleService(SystemResourceAlertSettings settings)
    {
        _settings = settings.Clone().Sanitize();
        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(_settings.SampleIntervalSeconds)
        };

        _timer.Tick += OnTimerTick;
    }

    public event EventHandler<SystemResourceSnapshot>? SnapshotUpdated;

    public event EventHandler<SystemResourceLogEntry>? LogEntryCreated;

    public event EventHandler<SystemResourceAlert>? AlertTriggered;

    public void Start()
    {
        RefreshNow();
        _timer.Start();
    }

    public void RefreshNow()
    {
        Sample();
    }

    public void UpdateSettings(SystemResourceAlertSettings settings)
    {
        _settings = settings.Clone().Sanitize();
        _timer.Interval = TimeSpan.FromSeconds(_settings.SampleIntervalSeconds);
        RecalculateAlertArming();
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= OnTimerTick;
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        Sample();
    }

    private void Sample()
    {
        var snapshot = CaptureSnapshot();
        var previous = _lastSnapshot;
        _lastSnapshot = snapshot;

        SnapshotUpdated?.Invoke(this, snapshot);

        if (previous is null)
        {
            LogEntryCreated?.Invoke(this, new SystemResourceLogEntry
            {
                Timestamp = snapshot.Timestamp,
                EventType = "Started",
                Metric = "System",
                Message = "Resource monitoring started.",
                Value = null
            });
        }

        foreach (var logEntry in BuildSignificantChangeLogs(previous, snapshot))
        {
            LogEntryCreated?.Invoke(this, logEntry);
        }

        var alert = CreateAlert(snapshot);
        if (alert is not null)
        {
            AlertTriggered?.Invoke(this, alert);
            LogEntryCreated?.Invoke(this, new SystemResourceLogEntry
            {
                Timestamp = snapshot.Timestamp,
                EventType = "Alert",
                Metric = alert.Metric,
                Message = alert.Message,
                Value = alert.Value
            });
        }
    }

    private SystemResourceSnapshot CaptureSnapshot()
    {
        var driveRoot = _settings.DriveRoot;
        var drive = new DriveInfo(driveRoot);
        var totalGb = drive.TotalSize / 1024d / 1024d / 1024d;
        var freeGb = drive.AvailableFreeSpace / 1024d / 1024d / 1024d;
        var usedPercent = totalGb <= 0 ? 0 : ((totalGb - freeGb) / totalGb) * 100d;

        var memory = new MemoryStatusEx();
        GlobalMemoryStatusEx(memory);
        var ramPercent = memory.MemoryLoad;

        var cpuPercent = ReadCpuUsagePercent();
        var temperature = TryReadTemperature(out var isSupported);

        return new SystemResourceSnapshot
        {
            Timestamp = DateTime.Now,
            CpuPercent = cpuPercent,
            RamPercent = ramPercent,
            DiskUsedPercent = usedPercent,
            DiskFreeGb = freeGb,
            DriveRoot = driveRoot,
            TemperatureCelsius = temperature,
            IsTemperatureSupported = isSupported
        };
    }

    private IEnumerable<SystemResourceLogEntry> BuildSignificantChangeLogs(
        SystemResourceSnapshot? previous,
        SystemResourceSnapshot current)
    {
        if (previous is null)
        {
            yield break;
        }

        if (Math.Abs(current.CpuPercent - previous.CpuPercent) >= 20)
        {
            yield return new SystemResourceLogEntry
            {
                Timestamp = current.Timestamp,
                EventType = "Change",
                Metric = "CPU",
                Message = $"CPU usage changed to {current.CpuPercent:F0}%.",
                Value = current.CpuPercent
            };
        }

        if (Math.Abs(current.RamPercent - previous.RamPercent) >= 10)
        {
            yield return new SystemResourceLogEntry
            {
                Timestamp = current.Timestamp,
                EventType = "Change",
                Metric = "RAM",
                Message = $"Memory usage changed to {current.RamPercent:F0}%.",
                Value = current.RamPercent
            };
        }
    }

    private SystemResourceAlert? CreateAlert(SystemResourceSnapshot snapshot)
    {
        if (_settings.MonitorCpu && snapshot.CpuPercent >= _settings.CpuThresholdPercent && _cpuAlertArmed)
        {
            _cpuAlertArmed = false;
            return new SystemResourceAlert(
                "High CPU usage",
                $"CPU usage reached {snapshot.CpuPercent:F0}%, above your threshold of {_settings.CpuThresholdPercent}%.",
                "CPU",
                snapshot.CpuPercent,
                FormsToolTipIcon.Warning,
                snapshot);
        }

        if (!_settings.MonitorCpu || snapshot.CpuPercent < _settings.CpuThresholdPercent)
        {
            _cpuAlertArmed = true;
        }

        if (_settings.MonitorRam && snapshot.RamPercent >= _settings.RamThresholdPercent && _ramAlertArmed)
        {
            _ramAlertArmed = false;
            return new SystemResourceAlert(
                "High memory usage",
                $"RAM usage reached {snapshot.RamPercent:F0}%, above your threshold of {_settings.RamThresholdPercent}%.",
                "RAM",
                snapshot.RamPercent,
                FormsToolTipIcon.Warning,
                snapshot);
        }

        if (!_settings.MonitorRam || snapshot.RamPercent < _settings.RamThresholdPercent)
        {
            _ramAlertArmed = true;
        }

        if (_settings.MonitorDisk && snapshot.DiskUsedPercent >= _settings.DiskUsedThresholdPercent && _diskAlertArmed)
        {
            _diskAlertArmed = false;
            return new SystemResourceAlert(
                "Disk space running low",
                $"{snapshot.DriveRoot} is {snapshot.DiskUsedPercent:F0}% used with {snapshot.DiskFreeGb:F1} GB free.",
                "Disk",
                snapshot.DiskUsedPercent,
                FormsToolTipIcon.Warning,
                snapshot);
        }

        if (!_settings.MonitorDisk || snapshot.DiskUsedPercent < _settings.DiskUsedThresholdPercent)
        {
            _diskAlertArmed = true;
        }

        if (_settings.MonitorTemperature
            && snapshot.IsTemperatureSupported
            && snapshot.TemperatureCelsius is not null
            && snapshot.TemperatureCelsius >= _settings.TemperatureThresholdCelsius
            && _temperatureAlertArmed)
        {
            _temperatureAlertArmed = false;
            return new SystemResourceAlert(
                "Temperature running high",
                $"Reported temperature reached {snapshot.TemperatureCelsius:F0}°C, above your threshold of {_settings.TemperatureThresholdCelsius}°C.",
                "Temperature",
                snapshot.TemperatureCelsius.Value,
                FormsToolTipIcon.Warning,
                snapshot);
        }

        if (!_settings.MonitorTemperature
            || !snapshot.IsTemperatureSupported
            || snapshot.TemperatureCelsius is null
            || snapshot.TemperatureCelsius < _settings.TemperatureThresholdCelsius)
        {
            _temperatureAlertArmed = true;
        }

        return null;
    }

    private void RecalculateAlertArming()
    {
        if (_lastSnapshot is null)
        {
            _cpuAlertArmed = true;
            _ramAlertArmed = true;
            _diskAlertArmed = true;
            _temperatureAlertArmed = true;
            return;
        }

        _cpuAlertArmed = _lastSnapshot.CpuPercent < _settings.CpuThresholdPercent;
        _ramAlertArmed = _lastSnapshot.RamPercent < _settings.RamThresholdPercent;
        _diskAlertArmed = _lastSnapshot.DiskUsedPercent < _settings.DiskUsedThresholdPercent;
        _temperatureAlertArmed = _lastSnapshot.TemperatureCelsius is null
            || _lastSnapshot.TemperatureCelsius < _settings.TemperatureThresholdCelsius;
    }

    private static double? TryReadTemperature(out bool isSupported)
    {
        isSupported = false;
        return null;
    }

    private double ReadCpuUsagePercent()
    {
        if (!GetSystemTimes(out var idleTime, out var kernelTime, out var userTime))
        {
            return _lastSnapshot?.CpuPercent ?? 0d;
        }

        var idle = idleTime.ToUInt64();
        var kernel = kernelTime.ToUInt64();
        var user = userTime.ToUInt64();

        if (!_hasCpuBaseline)
        {
            _previousIdleTime = idle;
            _previousKernelTime = kernel;
            _previousUserTime = user;
            _hasCpuBaseline = true;
            return 0d;
        }

        var idleDiff = idle - _previousIdleTime;
        var kernelDiff = kernel - _previousKernelTime;
        var userDiff = user - _previousUserTime;
        var total = kernelDiff + userDiff;

        _previousIdleTime = idle;
        _previousKernelTime = kernel;
        _previousUserTime = user;

        if (total == 0)
        {
            return _lastSnapshot?.CpuPercent ?? 0d;
        }

        var usage = (1d - ((double)idleDiff / total)) * 100d;
        return Math.Clamp(usage, 0d, 100d);
    }
}
