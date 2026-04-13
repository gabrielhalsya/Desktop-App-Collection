using System.Drawing;
using System.Media;
using System.Windows;
using InternetConnectivityReminder.Models;
using InternetConnectivityReminder.Services;
using FormsContextMenuStrip = System.Windows.Forms.ContextMenuStrip;
using FormsNotifyIcon = System.Windows.Forms.NotifyIcon;
using FormsToolTipIcon = System.Windows.Forms.ToolTipIcon;
using WpfApplication = System.Windows.Application;
using WpfMessageBox = System.Windows.MessageBox;

namespace InternetConnectivityReminder;

public sealed class InternetConnectivityTrayApp : IDisposable
{
    private readonly AppDataStore _store = new();
    private readonly StartupRegistrationService _startupRegistrationService = new();

    private FormsNotifyIcon? _trayIcon;
    private InternetConnectivityMonitorService? _monitorService;
    private MainWindow? _mainWindow;
    private ConnectivityAlertWindow? _alertWindow;
    private InternetConnectivitySettings _settings = new();
    private List<ConnectivityLogEntry> _history = new();
    private ConnectivitySnapshot? _lastSnapshot;
    private bool _isDisposed;
    private bool _isExiting;

    public InternetConnectivitySettings CurrentSettings => _settings.Clone();

    public IReadOnlyList<ConnectivityLogEntry> CurrentHistory => _history;

    public ConnectivitySnapshot? LastSnapshot => _lastSnapshot;

    public void Initialize()
    {
        _settings = _store.LoadSettings();
        ApplyStartupPreference(_settings.RunOnStartup);
        _settings.RunOnStartup = _startupRegistrationService.IsEnabled();
        _store.SaveSettings(_settings);

        _history = _store.LoadHistory();
        CreateTrayIcon();

        _monitorService = new InternetConnectivityMonitorService(_settings);
        _monitorService.SnapshotUpdated += OnSnapshotUpdated;
        _monitorService.LogEntryCreated += OnLogEntryCreated;
        _monitorService.AlertTriggered += OnAlertTriggered;
        _monitorService.Start();

        OpenDashboard();
    }

    public async void RefreshNow()
    {
        if (_monitorService is null)
        {
            return;
        }

        await _monitorService.RefreshNowAsync();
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

    public void SaveSettings(InternetConnectivitySettings settings)
    {
        _settings = settings.Clone().Sanitize();
        ApplyStartupPreference(_settings.RunOnStartup);
        _settings.RunOnStartup = _startupRegistrationService.IsEnabled();
        _store.SaveSettings(_settings);

        _monitorService?.UpdateSettings(_settings);
        AddHistory(new ConnectivityLogEntry
        {
            Timestamp = DateTime.Now,
            EventType = "Settings",
            Status = _lastSnapshot?.StatusText ?? "Monitoring",
            Message = "Connectivity settings were updated."
        });

        _mainWindow?.ApplyState(_settings, _history, _lastSnapshot);
        ShowTrayBalloon("Settings saved", "Connectivity monitor settings were updated.", FormsToolTipIcon.Info);
    }

    public void ShowTestAlert()
    {
        var snapshot = _lastSnapshot ?? new ConnectivitySnapshot
        {
            Timestamp = DateTime.Now,
            ProbeUrl = _settings.ProbeUrl,
            Health = ConnectivityHealth.Slow,
            LatencyMilliseconds = _settings.SlowConnectionMilliseconds + 120,
            Details = "Preview alert"
        };

        PresentAlert(new ConnectivityAlert(
            "Test connectivity alert",
            "This is a preview of the connectivity notification flow.",
            FormsToolTipIcon.Info,
            "Preview",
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

        if (_monitorService is not null)
        {
            _monitorService.SnapshotUpdated -= OnSnapshotUpdated;
            _monitorService.LogEntryCreated -= OnLogEntryCreated;
            _monitorService.AlertTriggered -= OnAlertTriggered;
            _monitorService.Dispose();
            _monitorService = null;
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
            Text = "Internet Connectivity Reminder"
        };

        var contextMenu = new FormsContextMenuStrip();
        contextMenu.Items.Add("Open Dashboard", null, (_, _) => OpenDashboard());
        contextMenu.Items.Add("Check Now", null, (_, _) => RefreshNow());
        contextMenu.Items.Add("Show Test Alert", null, (_, _) => ShowTestAlert());
        contextMenu.Items.Add("Exit", null, (_, _) => ExitApplication());

        _trayIcon.ContextMenuStrip = contextMenu;
        _trayIcon.DoubleClick += (_, _) => OpenDashboard();
    }

    private void OnSnapshotUpdated(object? sender, ConnectivitySnapshot snapshot)
    {
        _lastSnapshot = snapshot;

        if (_trayIcon is not null)
        {
            var trayText = snapshot.Health switch
            {
                ConnectivityHealth.Disconnected => "Internet offline",
                ConnectivityHealth.Slow => $"Slow internet - {snapshot.LatencyMilliseconds} ms",
                ConnectivityHealth.Connected => $"Internet online - {snapshot.LatencyMilliseconds} ms",
                _ => "Checking connectivity"
            };

            _trayIcon.Text = trayText.Length > 63 ? trayText[..63] : trayText;
        }

        _mainWindow?.ApplyState(_settings, _history, _lastSnapshot);
    }

    private void OnLogEntryCreated(object? sender, ConnectivityLogEntry entry)
    {
        AddHistory(entry);
        _mainWindow?.ApplyState(_settings, _history, _lastSnapshot);
    }

    private void OnAlertTriggered(object? sender, ConnectivityAlert alert)
    {
        PresentAlert(alert);
    }

    private void PresentAlert(ConnectivityAlert alert)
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

    private void ShowPopup(ConnectivityAlert alert)
    {
        if (_alertWindow is null || !_alertWindow.IsLoaded)
        {
            _alertWindow = new ConnectivityAlertWindow(alert, OpenDashboard);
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

    private void AddHistory(ConnectivityLogEntry entry)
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
                "Internet Connectivity Reminder",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }
}
