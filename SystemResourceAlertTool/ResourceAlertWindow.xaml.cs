using System.Windows;
using SystemResourceAlertTool.Models;

namespace SystemResourceAlertTool;

public partial class ResourceAlertWindow : Window
{
    private readonly Action _openDashboardAction;

    public ResourceAlertWindow(SystemResourceAlert alert, Action openDashboardAction)
    {
        InitializeComponent();
        _openDashboardAction = openDashboardAction;
        UpdateAlert(alert);
    }

    public void UpdateAlert(SystemResourceAlert alert)
    {
        TitleTextBlock.Text = alert.Title;
        MessageTextBlock.Text = alert.Message;
        MetricTextBlock.Text = $"{alert.Metric}: {alert.Value:F0}";
        SummaryTextBlock.Text =
            $"{alert.Snapshot.SummaryText} | Free disk {alert.Snapshot.DiskFreeGb:F1} GB";

        BadgeTextBlock.Text = alert.Metric.ToUpperInvariant();
        BadgeBorder.Background = alert.Metric switch
        {
            "CPU" => new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(196, 92, 72)),
            "RAM" => new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(189, 120, 72)),
            "Disk" => new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(168, 130, 58)),
            "Temperature" => new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(174, 80, 72)),
            _ => (System.Windows.Media.Brush)FindResource("AccentBrush")
        };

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
