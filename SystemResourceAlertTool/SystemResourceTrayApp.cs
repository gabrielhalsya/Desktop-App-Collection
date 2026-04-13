using System.Drawing;
using System.Media;
using System.Windows;
using SystemResourceAlertTool.Models;
using SystemResourceAlertTool.Services;
using FormsContextMenuStrip = System.Windows.Forms.ContextMenuStrip;
using FormsNotifyIcon = System.Windows.Forms.NotifyIcon;
using FormsToolTipIcon = System.Windows.Forms.ToolTipIcon;
using WpfApplication = System.Windows.Application;
using WpfMessageBox = System.Windows.MessageBox;

namespace SystemResourceAlertTool;

public sealed class SystemResourceTrayApp : IDisposable
{
    private readonly AppDataStore _store = new();
    private readonly StartupRegistrationService _startupRegistrationService = new();

    private FormsNotifyIcon? _trayIcon;
    private SystemResourceSampleService? _sampleService;
    private MainWindow? _mainWindow;
    private ResourceAlertWindow? _alertWindow;
    private SystemResourceAlertSettings _settings = new();
    private List<SystemResourceLogEntry> _history = new();
    private SystemResourceSnapshot? _lastSnapshot;
    private bool _isDisposed;
    private bool _isExiting;

    public SystemResourceAlertSettings CurrentSettings => _settings.Clone();

    public IReadOnlyList<SystemResourceLogEntry> CurrentHistory => _history;

    public SystemResourceSnapshot? LastSnapshot => _lastSnapshot;

    public void Initialize()
    {
        _settings = _store.LoadSettings();
        ApplyStartupPreference(_settings.RunOnStartup);
        _settings.RunOnStartup = _startupRegistrationService.IsEnabled();
        _store.SaveSettings(_settings);

        _history = _store.LoadHistory();
        CreateTrayIcon();

        _sampleService = new SystemResourceSampleService(_settings);
        _sampleService.SnapshotUpdated += OnSnapshotUpdated;
        _sampleService.LogEntryCreated += OnLogEntryCreated;
        _sampleService.AlertTriggered += OnAlertTriggered;
        _sampleService.Start();

        OpenDashboard();
    }

    public void RefreshNow()
    {
        _sampleService?.RefreshNow();
    }

    public void OpenDashboard()
    {
        if (_mainWindow is null)
        {
            _mainWindow = new MainWindow(this);
            _mainWindow.Closed += (_, _) => _mainWindow = null;
        }

        _mainWindow.ApplyState(_settings, _history, _lastSnapshot);
        _mainWindow.Show();
        _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    public void SaveSettings(SystemResourceAlertSettings settings)
    {
        _settings = settings.Clone().Sanitize();
        ApplyStartupPreference(_settings.RunOnStartup);
        _settings.RunOnStartup = _startupRegistrationService.IsEnabled();
        _store.SaveSettings(_settings);

        _sampleService?.UpdateSettings(_settings);

        AddHistory(new SystemResourceLogEntry
        {
            Timestamp = DateTime.Now,
            EventType = "Settings",
            Metric = "System",
            Message = "Resource alert settings were updated."
        });

        _mainWindow?.ApplyState(_settings, _history, _lastSnapshot);
        ShowTrayBalloon("Settings saved", "Resource monitor settings were updated.", FormsToolTipIcon.Info);
    }

    public void ShowTestAlert()
    {
        var snapshot = _lastSnapshot ?? new SystemResourceSnapshot
        {
            Timestamp = DateTime.Now,
            CpuPercent = _settings.CpuThresholdPercent + 5,
            RamPercent = _settings.RamThresholdPercent - 2,
            DiskUsedPercent = _settings.DiskUsedThresholdPercent - 5,
            DiskFreeGb = 10,
            DriveRoot = _settings.DriveRoot,
            TemperatureCelsius = _settings.TemperatureThresholdCelsius - 5,
            IsTemperatureSupported = true
        };

        PresentAlert(new SystemResourceAlert(
            "Test resource alert",
            "This is a preview notification from System Resource Alert Tool.",
            "CPU",
            snapshot.CpuPercent,
            FormsToolTipIcon.Info,
            snapshot));
    }

    public void ClearHistory()
    {
        _history.Clear();
        _store.SaveHistory(_history);
        _mainWindow?.ApplyState(_settings, _history, _lastSnapshot);
    }

    public void ExitApplication()
    {
        if (_isExiting)
        {
            return;
        }

        _isExiting = true;
        _alertWindow?.Close();

        if (_mainWindow is not null)
        {
            _mainWindow.PrepareForExit();
            _mainWindow.Close();
            _mainWindow = null;
        }

        Dispose();
        WpfApplication.Current.Shutdown();
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;

        if (_sampleService is not null)
        {
            _sampleService.SnapshotUpdated -= OnSnapshotUpdated;
            _sampleService.LogEntryCreated -= OnLogEntryCreated;
            _sampleService.AlertTriggered -= OnAlertTriggered;
            _sampleService.Dispose();
            _sampleService = null;
        }

        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }
    }

    private void CreateTrayIcon()
    {
        _trayIcon = new FormsNotifyIcon
        {
            Icon = SystemIcons.Information,
            Visible = true,
            Text = "System Resource Alert Tool"
        };

        var contextMenu = new FormsContextMenuStrip();
        contextMenu.Items.Add("Open Dashboard", null, (_, _) => OpenDashboard());
        contextMenu.Items.Add("Check Now", null, (_, _) => RefreshNow());
        contextMenu.Items.Add("Show Test Alert", null, (_, _) => ShowTestAlert());
        contextMenu.Items.Add("Exit", null, (_, _) => ExitApplication());

        _trayIcon.ContextMenuStrip = contextMenu;
        _trayIcon.DoubleClick += (_, _) => OpenDashboard();
    }

    private void OnSnapshotUpdated(object? sender, SystemResourceSnapshot snapshot)
    {
        _lastSnapshot = snapshot;

        if (_trayIcon is not null)
        {
            var trayText = $"CPU {snapshot.CpuPercent:F0}% | RAM {snapshot.RamPercent:F0}% | Disk {snapshot.DiskUsedPercent:F0}%";
            _trayIcon.Text = trayText.Length > 63 ? trayText[..63] : trayText;
        }

        _mainWindow?.ApplyState(_settings, _history, _lastSnapshot);
    }

    private void OnLogEntryCreated(object? sender, SystemResourceLogEntry entry)
    {
        AddHistory(entry);
        _mainWindow?.ApplyState(_settings, _history, _lastSnapshot);
    }

    private void OnAlertTriggered(object? sender, SystemResourceAlert alert)
    {
        PresentAlert(alert);
    }

    private void PresentAlert(SystemResourceAlert alert)
    {
        if (_settings.PlaySound)
        {
            SystemSounds.Exclamation.Play();
        }

        if (_settings.ShowTrayNotification || !_settings.ShowPopup)
        {
            ShowTrayBalloon(alert.Title, alert.Message, alert.Icon);
        }

        if (_settings.ShowPopup)
        {
            ShowPopup(alert);
        }
    }

    private void ShowPopup(SystemResourceAlert alert)
    {
        if (_alertWindow is null || !_alertWindow.IsLoaded)
        {
            _alertWindow = new ResourceAlertWindow(alert, OpenDashboard);
            _alertWindow.Closed += (_, _) => _alertWindow = null;
            _alertWindow.Show();
            return;
        }

        _alertWindow.UpdateAlert(alert);
        _alertWindow.Show();
        _alertWindow.Activate();
    }

    private void ShowTrayBalloon(string title, string message, FormsToolTipIcon icon)
    {
        _trayIcon?.ShowBalloonTip(5000, title, message, icon);
    }

    private void AddHistory(SystemResourceLogEntry entry)
    {
        _history.Insert(0, entry);
        if (_history.Count > _settings.MaxHistoryEntries)
        {
            _history = _history.Take(_settings.MaxHistoryEntries).ToList();
        }

        _store.SaveHistory(_history);
    }

    private void ApplyStartupPreference(bool enabled)
    {
        try
        {
            _startupRegistrationService.SetEnabled(enabled);
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show(
                $"Startup registration could not be updated.\n\n{ex.Message}",
                "System Resource Alert Tool",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }
}
