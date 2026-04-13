using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using InternetConnectivityReminder.Models;
using WpfMessageBox = System.Windows.MessageBox;

namespace InternetConnectivityReminder;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<ConnectivityLogEntry> _historyEntries = new();
    private readonly InternetConnectivityTrayApp? _trayApp;
    private ConnectivitySnapshot? _currentSnapshot;
    private bool _allowClose;

    public MainWindow()
    {
        InitializeComponent();
        HistoryDataGrid.ItemsSource = _historyEntries;
        UpdateStatusVisuals();
    }

    internal MainWindow(InternetConnectivityTrayApp trayApp)
        : this()
    {
        _trayApp = trayApp;
    }

    public void ApplyState(
        InternetConnectivitySettings settings,
        IReadOnlyList<ConnectivityLogEntry> history,
        ConnectivitySnapshot? snapshot)
    {
        LoadSettings(settings);
        SetHistory(history);
        _currentSnapshot = snapshot;
        UpdateStatusVisuals();
    }

    public void PrepareForExit()
    {
        _allowClose = true;
    }

    private void LoadSettings(InternetConnectivitySettings settings)
    {
        ProbeUrlTextBox.Text = settings.ProbeUrl;
        ProbeIntervalTextBox.Text = settings.ProbeIntervalSeconds.ToString();
        RequestTimeoutTextBox.Text = settings.RequestTimeoutSeconds.ToString();
        SlowThresholdTextBox.Text = settings.SlowConnectionMilliseconds.ToString();
        NotifyOnDisconnectCheckBox.IsChecked = settings.NotifyOnDisconnect;
        NotifyOnRestoreCheckBox.IsChecked = settings.NotifyOnRestore;
        NotifyOnSlowCheckBox.IsChecked = settings.NotifyOnSlow;
        ShowTrayNotificationCheckBox.IsChecked = settings.ShowTrayNotification;
        ShowPopupCheckBox.IsChecked = settings.ShowPopup;
        PlaySoundCheckBox.IsChecked = settings.PlaySound;
        RunOnStartupCheckBox.IsChecked = settings.RunOnStartup;
        ProbeTargetSummaryTextBlock.Text = settings.ProbeUrl;
    }

    private void SetHistory(IReadOnlyList<ConnectivityLogEntry> history)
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

    private void UpdateStatusVisuals()
    {
        if (_currentSnapshot is null)
        {
            HeaderStatusTextBlock.Text = "Monitoring active";
            CurrentStateTextBlock.Text = "Checking";
            LatencyValueTextBlock.Text = "- ms";
            PrimaryStatusTextBlock.Text = "Checking connection";
            StatusDetailTextBlock.Text = "The connectivity monitor is probing your target now.";
            LastCheckedTextBlock.Text = "-";
            ResponseDetailTextBlock.Text = "Waiting for first response.";
            StatusBadgeTextBlock.Text = "CHECKING";
            StatusBadgeBorder.Background = (System.Windows.Media.Brush)FindResource("AccentSoftBrush");
            return;
        }

        CurrentStateTextBlock.Text = _currentSnapshot.StatusText;
        LatencyValueTextBlock.Text = _currentSnapshot.LatencyMilliseconds is not null
            ? $"{_currentSnapshot.LatencyMilliseconds} ms"
            : "- ms";
        LastCheckedTextBlock.Text = _currentSnapshot.Timestamp.ToString("g");
        ProbeTargetSummaryTextBlock.Text = _currentSnapshot.ProbeUrl;
        ResponseDetailTextBlock.Text = _currentSnapshot.StatusCode is not null
            ? $"{_currentSnapshot.Details} Status code: {_currentSnapshot.StatusCode}."
            : _currentSnapshot.Details;

        switch (_currentSnapshot.Health)
        {
            case ConnectivityHealth.Connected:
                HeaderStatusTextBlock.Text = "Connection healthy";
                StatusBadgeTextBlock.Text = "ONLINE";
                PrimaryStatusTextBlock.Text = "Internet connection looks healthy";
                StatusDetailTextBlock.Text = $"The probe target responded in {_currentSnapshot.LatencyMilliseconds} ms.";
                StatusBadgeBorder.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(228, 243, 234));
                break;
            case ConnectivityHealth.Slow:
                HeaderStatusTextBlock.Text = "Slow connection detected";
                StatusBadgeTextBlock.Text = "SLOW";
                PrimaryStatusTextBlock.Text = "Internet is working, but slower than usual";
                StatusDetailTextBlock.Text = $"Latency is {_currentSnapshot.LatencyMilliseconds} ms, above your configured slow threshold.";
                StatusBadgeBorder.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(248, 235, 208));
                break;
            case ConnectivityHealth.Disconnected:
                HeaderStatusTextBlock.Text = "Connection unavailable";
                StatusBadgeTextBlock.Text = "OFFLINE";
                PrimaryStatusTextBlock.Text = "Internet probe failed";
                StatusDetailTextBlock.Text = "The monitor could not reach the probe target. Check Wi-Fi, cable, VPN, or upstream internet.";
                StatusBadgeBorder.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(247, 219, 214));
                break;
            default:
                HeaderStatusTextBlock.Text = "Monitoring active";
                StatusBadgeTextBlock.Text = "CHECKING";
                PrimaryStatusTextBlock.Text = "Checking connection";
                StatusDetailTextBlock.Text = "The connectivity monitor is probing your target now.";
                StatusBadgeBorder.Background = (System.Windows.Media.Brush)FindResource("AccentSoftBrush");
                break;
        }
    }

    private bool TryBuildSettings(out InternetConnectivitySettings settings)
    {
        settings = new InternetConnectivitySettings();

        if (!Uri.TryCreate(ProbeUrlTextBox.Text, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            WpfMessageBox.Show(
                "Enter a valid HTTP or HTTPS probe URL.",
                "Internet Connectivity Reminder",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return false;
        }

        if (!int.TryParse(ProbeIntervalTextBox.Text, out var intervalSeconds)
            || intervalSeconds < 5
            || intervalSeconds > 3600)
        {
            WpfMessageBox.Show(
                "Enter a check interval between 5 and 3600 seconds.",
                "Internet Connectivity Reminder",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return false;
        }

        if (!int.TryParse(RequestTimeoutTextBox.Text, out var timeoutSeconds)
            || timeoutSeconds < 2
            || timeoutSeconds > 60)
        {
            WpfMessageBox.Show(
                "Enter a request timeout between 2 and 60 seconds.",
                "Internet Connectivity Reminder",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return false;
        }

        if (!int.TryParse(SlowThresholdTextBox.Text, out var slowMs)
            || slowMs < 50
            || slowMs > 10000)
        {
            WpfMessageBox.Show(
                "Enter a slow threshold between 50 and 10000 milliseconds.",
                "Internet Connectivity Reminder",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return false;
        }

        settings = new InternetConnectivitySettings
        {
            ProbeUrl = ProbeUrlTextBox.Text,
            ProbeIntervalSeconds = intervalSeconds,
            RequestTimeoutSeconds = timeoutSeconds,
            SlowConnectionMilliseconds = slowMs,
            NotifyOnDisconnect = NotifyOnDisconnectCheckBox.IsChecked == true,
            NotifyOnRestore = NotifyOnRestoreCheckBox.IsChecked == true,
            NotifyOnSlow = NotifyOnSlowCheckBox.IsChecked == true,
            ShowTrayNotification = ShowTrayNotificationCheckBox.IsChecked == true,
            ShowPopup = ShowPopupCheckBox.IsChecked == true,
            PlaySound = PlaySoundCheckBox.IsChecked == true,
            RunOnStartup = RunOnStartupCheckBox.IsChecked == true
        }.Sanitize();

        return true;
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

    private void SaveSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        if (_trayApp is null || !TryBuildSettings(out var settings))
        {
            return;
        }

        _trayApp.SaveSettings(settings);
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
