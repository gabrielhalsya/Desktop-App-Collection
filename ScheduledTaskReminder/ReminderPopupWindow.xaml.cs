using System.ComponentModel;
using System.Windows;
using ScheduledTaskReminder.Models;

namespace ScheduledTaskReminder;

public partial class ReminderPopupWindow : Window
{
    private readonly Action<Guid, DateTime> _acknowledgeAction;
    private readonly Action _openDashboardAction;
    private ScheduledReminderNotification _notification;
    private bool _allowClose;
    private bool _isPreview;

    public ReminderPopupWindow(
        ScheduledReminderNotification notification,
        bool keepOnTop,
        Action<Guid, DateTime> acknowledgeAction,
        Action openDashboardAction,
        bool isPreview)
    {
        InitializeComponent();
        _notification = notification;
        _acknowledgeAction = acknowledgeAction;
        _openDashboardAction = openDashboardAction;
        Topmost = keepOnTop;
        UpdateReminder(notification, isPreview);
    }

    public bool WasAcknowledged { get; private set; }

    public void UpdateReminder(ScheduledReminderNotification notification, bool isPreview)
    {
        _notification = notification;
        _isPreview = isPreview;
        PopupBadgeTextBlock.Text = isPreview ? "PREVIEW" : "ACKNOWLEDGEMENT REQUIRED";
        TitleTextBlock.Text = notification.Title;
        MessageTextBlock.Text = notification.Message;
        ScheduleTextBlock.Text = notification.ScheduleSummary;
        DueTimeTextBlock.Text = $"Due at {notification.OccurrenceTime:g}";
        AcknowledgeButton.Content = isPreview ? "Close Preview" : "Acknowledge";
    }

    public void AllowClose()
    {
        _allowClose = true;
    }

    public void MarkAcknowledgedAndClose()
    {
        WasAcknowledged = true;
        _allowClose = true;
        Close();
    }

    private void AcknowledgeButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isPreview)
        {
            _allowClose = true;
            WasAcknowledged = true;
            Close();
            return;
        }

        _acknowledgeAction.Invoke(_notification.ReminderId, _notification.OccurrenceTime);
    }

    private void OpenDashboardButton_Click(object sender, RoutedEventArgs e)
    {
        _openDashboardAction.Invoke();
    }

    private void Window_Closing(object sender, CancelEventArgs e)
    {
        if (_allowClose)
        {
            return;
        }

        e.Cancel = true;
        Activate();
    }
}
