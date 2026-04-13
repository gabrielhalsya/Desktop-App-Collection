using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using SystemResourceAlertTool.Models;
using WpfMessageBox = System.Windows.MessageBox;

namespace SystemResourceAlertTool;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<SystemResourceLogEntry> _historyEntries = new();
    private readonly SystemResourceTrayApp? _trayApp;
    private SystemResourceSnapshot? _currentSnapshot;
    private bool _allowClose;

    public MainWindow()
    {
        InitializeComponent();
        HistoryDataGrid.ItemsSource = _historyEntries;
        UpdateVisualSummary();
    }

    internal MainWindow(SystemResourceTrayApp trayApp)
        : this()
    {
        _trayApp = trayApp;
    }

    public void ApplyState(
        SystemResourceAlertSettings settings,
        IReadOnlyList<SystemResourceLogEntry> history,
        SystemResourceSnapshot? snapshot)
    {
        _currentSnapshot = snapshot;
        LoadSettings(settings);
        SetHistory(history);
        UpdateVisualSummary();
    }

    public void PrepareForExit()
    {
        _allowClose = true;
    }

    private void LoadSettings(SystemResourceAlertSettings settings)
    {
        MonitorCpuCheckBox.IsChecked = settings.MonitorCpu;
        MonitorRamCheckBox.IsChecked = settings.MonitorRam;
        MonitorDiskCheckBox.IsChecked = settings.MonitorDisk;
        MonitorTemperatureCheckBox.IsChecked = settings.MonitorTemperature;
        CpuThresholdTextBox.Text = settings.CpuThresholdPercent.ToString();
        RamThresholdTextBox.Text = settings.RamThresholdPercent.ToString();
        DiskThresholdTextBox.Text = settings.DiskUsedThresholdPercent.ToString();
        TemperatureThresholdTextBox.Text = settings.TemperatureThresholdCelsius.ToString();
        SampleIntervalTextBox.Text = settings.SampleIntervalSeconds.ToString();
        DriveRootTextBox.Text = settings.DriveRoot;
        ShowTrayNotificationCheckBox.IsChecked = settings.ShowTrayNotification;
        ShowPopupCheckBox.IsChecked = settings.ShowPopup;
        PlaySoundCheckBox.IsChecked = settings.PlaySound;
        RunOnStartupCheckBox.IsChecked = settings.RunOnStartup;
    }

    private void SetHistory(IReadOnlyList<SystemResourceLogEntry> history)
    {
        _historyEntries.Clear();
        foreach (var entry in history)
        {
            _historyEntries.Add(entry);
        }

        EmptyHistoryTextBlock.Visibility = _historyEntries.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void UpdateVisualSummary()
    {
        if (_currentSnapshot is null)
        {
            HeaderStatusTextBlock.Text = "Monitoring active";
            CpuValueTextBlock.Text = "0%";
            RamValueTextBlock.Text = "0%";
            DiskValueTextBlock.Text = "0%";
            TemperatureValueTextBlock.Text = "N/A";
            PrimaryStatusTextBlock.Text = "Waiting for first sample";
            StatusDetailTextBlock.Text = "The monitor is about to sample CPU, memory, disk, and temperature.";
            LastSampleTextBlock.Text = "-";
            DiskDetailTextBlock.Text = "Waiting for first sample.";
            StatusBadgeTextBlock.Text = "CHECKING";
            StatusBadgeBorder.Background = (System.Windows.Media.Brush)FindResource("AccentSoftBrush");
            return;
        }

        CpuValueTextBlock.Text = $"{_currentSnapshot.CpuPercent:F0}%";
        RamValueTextBlock.Text = $"{_currentSnapshot.RamPercent:F0}%";
        DiskValueTextBlock.Text = $"{_currentSnapshot.DiskUsedPercent:F0}%";
        TemperatureValueTextBlock.Text = _currentSnapshot.IsTemperatureSupported && _currentSnapshot.TemperatureCelsius is not null
            ? $"{_currentSnapshot.TemperatureCelsius:F0}°C"
            : "N/A";
        LastSampleTextBlock.Text = _currentSnapshot.Timestamp.ToString("g");
        DiskDetailTextBlock.Text = $"{_currentSnapshot.DriveRoot} has {_currentSnapshot.DiskFreeGb:F1} GB free.";

        var concern = GetPrimaryConcern(_currentSnapshot);
        HeaderStatusTextBlock.Text = concern switch
        {
            "CPU" => "High CPU usage detected",
            "RAM" => "High memory usage detected",
            "Disk" => "Disk usage is high",
            "Temperature" => "Temperature is high",
            _ => "Resources healthy"
        };

        PrimaryStatusTextBlock.Text = concern switch
        {
            "CPU" => "CPU usage is above your configured threshold",
            "RAM" => "Memory usage is above your configured threshold",
            "Disk" => "System drive usage is above your configured threshold",
            "Temperature" => "Reported temperature is above your configured threshold",
            _ => "Resources look healthy"
        };

        StatusDetailTextBlock.Text = concern switch
        {
            "CPU" => $"CPU is at {_currentSnapshot.CpuPercent:F0}%. Consider checking active apps or background tasks.",
            "RAM" => $"Memory is at {_currentSnapshot.RamPercent:F0}%. Consider closing heavy apps or browser tabs.",
            "Disk" => $"Drive {_currentSnapshot.DriveRoot} is {_currentSnapshot.DiskUsedPercent:F0}% used with {_currentSnapshot.DiskFreeGb:F1} GB free.",
            "Temperature" => $"Reported temperature is {_currentSnapshot.TemperatureCelsius:F0}°C.",
            _ => "All monitored resources are currently below your alert thresholds."
        };

        StatusBadgeTextBlock.Text = concern?.ToUpperInvariant() ?? "HEALTHY";
        StatusBadgeBorder.Background = concern switch
        {
            "CPU" => new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(247, 219, 214)),
            "RAM" => new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(248, 231, 209)),
            "Disk" => new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(248, 238, 211)),
            "Temperature" => new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(246, 219, 214)),
            _ => new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(228, 243, 234))
        };
    }

    private string? GetPrimaryConcern(SystemResourceSnapshot snapshot)
    {
        if (double.TryParse(CpuThresholdTextBox.Text, out var cpuThreshold) && snapshot.CpuPercent >= cpuThreshold)
        {
            return "CPU";
        }

        if (double.TryParse(RamThresholdTextBox.Text, out var ramThreshold) && snapshot.RamPercent >= ramThreshold)
        {
            return "RAM";
        }

        if (double.TryParse(DiskThresholdTextBox.Text, out var diskThreshold) && snapshot.DiskUsedPercent >= diskThreshold)
        {
            return "Disk";
        }

        if (double.TryParse(TemperatureThresholdTextBox.Text, out var tempThreshold)
            && snapshot.TemperatureCelsius is not null
            && snapshot.TemperatureCelsius >= tempThreshold)
        {
            return "Temperature";
        }

        return null;
    }

    private bool TryBuildSettings(out SystemResourceAlertSettings settings)
    {
        settings = new SystemResourceAlertSettings();

        if (!int.TryParse(CpuThresholdTextBox.Text, out var cpuThreshold) || cpuThreshold < 1 || cpuThreshold > 100)
        {
            WpfMessageBox.Show(
                "Enter a CPU threshold between 1 and 100.",
                "System Resource Alert Tool",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return false;
        }

        if (!int.TryParse(RamThresholdTextBox.Text, out var ramThreshold) || ramThreshold < 1 || ramThreshold > 100)
        {
            WpfMessageBox.Show(
                "Enter a memory threshold between 1 and 100.",
                "System Resource Alert Tool",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return false;
        }

        if (!int.TryParse(DiskThresholdTextBox.Text, out var diskThreshold) || diskThreshold < 1 || diskThreshold > 100)
        {
            WpfMessageBox.Show(
                "Enter a disk threshold between 1 and 100.",
                "System Resource Alert Tool",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return false;
        }

        if (!int.TryParse(TemperatureThresholdTextBox.Text, out var tempThreshold) || tempThreshold < 30 || tempThreshold > 120)
        {
            WpfMessageBox.Show(
                "Enter a temperature threshold between 30 and 120 °C.",
                "System Resource Alert Tool",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return false;
        }

        if (!int.TryParse(SampleIntervalTextBox.Text, out var interval) || interval < 5 || interval > 3600)
        {
            WpfMessageBox.Show(
                "Enter a sample interval between 5 and 3600 seconds.",
                "System Resource Alert Tool",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return false;
        }

        var driveRoot = DriveRootTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(driveRoot))
        {
            WpfMessageBox.Show(
                "Enter a drive root such as C:\\.",
                "System Resource Alert Tool",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return false;
        }

        settings = new SystemResourceAlertSettings
        {
            MonitorCpu = MonitorCpuCheckBox.IsChecked == true,
            MonitorRam = MonitorRamCheckBox.IsChecked == true,
            MonitorDisk = MonitorDiskCheckBox.IsChecked == true,
            MonitorTemperature = MonitorTemperatureCheckBox.IsChecked == true,
            CpuThresholdPercent = cpuThreshold,
            RamThresholdPercent = ramThreshold,
            DiskUsedThresholdPercent = diskThreshold,
            TemperatureThresholdCelsius = tempThreshold,
            SampleIntervalSeconds = interval,
            DriveRoot = driveRoot,
            ShowTrayNotification = ShowTrayNotificationCheckBox.IsChecked == true,
            ShowPopup = ShowPopupCheckBox.IsChecked == true,
            PlaySound = PlaySoundCheckBox.IsChecked == true,
            RunOnStartup = RunOnStartupCheckBox.IsChecked == true
        }.Sanitize();

        return true;
    }

    private void SaveSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        if (_trayApp is null || !TryBuildSettings(out var settings))
        {
            return;
        }

        _trayApp.SaveSettings(settings);
    }

    private void RefreshNowButton_Click(object sender, RoutedEventArgs e)
    {
        _trayApp?.RefreshNow();
    }

    private void TestAlertButton_Click(object sender, RoutedEventArgs e)
    {
        _trayApp?.ShowTestAlert();
    }

    private void HideToTrayButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
    }

    private void ClearHistoryButton_Click(object sender, RoutedEventArgs e)
    {
        _trayApp?.ClearHistory();
    }

    private void Window_Closing(object sender, CancelEventArgs e)
    {
        if (_allowClose)
        {
            return;
        }

        e.Cancel = true;
        Hide();
    }
}
