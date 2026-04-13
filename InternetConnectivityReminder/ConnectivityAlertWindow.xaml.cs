using System.Windows;
using InternetConnectivityReminder.Models;

namespace InternetConnectivityReminder;

public partial class ConnectivityAlertWindow : Window
{
    private readonly Action _openDashboardAction;

    public ConnectivityAlertWindow(ConnectivityAlert alert, Action openDashboardAction)
    {
        InitializeComponent();
        _openDashboardAction = openDashboardAction;
        UpdateAlert(alert);
    }

    public void UpdateAlert(ConnectivityAlert alert)
    {
        TitleTextBlock.Text = alert.Title;
        MessageTextBlock.Text = alert.Message;
        StatusTextBlock.Text = alert.Snapshot.StatusText;
        DetailsTextBlock.Text = alert.Snapshot.LatencyMilliseconds is not null
            ? $"{alert.Snapshot.Details} Current latency: {alert.Snapshot.LatencyMilliseconds} ms."
            : alert.Snapshot.Details;

        var badgeColor = alert.Snapshot.Health switch
        {
            ConnectivityHealth.Disconnected => System.Windows.Media.Color.FromRgb(194, 92, 74),
            ConnectivityHealth.Slow => System.Windows.Media.Color.FromRgb(184, 129, 54),
            _ => System.Windows.Media.Color.FromRgb(45, 106, 106)
        };

        BadgeTextBlock.Text = alert.EventType.ToUpperInvariant();
        BadgeBorder.Background = new System.Windows.Media.SolidColorBrush(badgeColor);
        BadgeTextBlock.Foreground = System.Windows.Media.Brushes.White;
        Activate();
    }

    private void OpenDashboardButton_Click(object sender, RoutedEventArgs e)
    {
        _openDashboardAction.Invoke();
        Close();
    }

    private void DismissButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
