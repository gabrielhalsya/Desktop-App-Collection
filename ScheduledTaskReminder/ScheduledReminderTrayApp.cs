using System.Collections.ObjectModel;
using System.Drawing;
using System.Media;
using System.Windows;
using System.Windows.Threading;
using ScheduledTaskReminder.Models;
using ScheduledTaskReminder.Services;
using FormsContextMenuStrip = System.Windows.Forms.ContextMenuStrip;
using FormsNotifyIcon = System.Windows.Forms.NotifyIcon;
using FormsToolTipIcon = System.Windows.Forms.ToolTipIcon;
using WpfApplication = System.Windows.Application;
using WpfMessageBox = System.Windows.MessageBox;

namespace ScheduledTaskReminder;

public sealed class ScheduledReminderTrayApp : IDisposable
{
    private readonly AppDataStore _store = new();
    private readonly StartupRegistrationService _startupRegistrationService = new();

    private FormsNotifyIcon? _trayIcon;
    private DispatcherTimer? _timer;
    private MainWindow? _mainWindow;
    private ReminderPopupWindow? _popupWindow;
    private ScheduledReminderSettings _settings = new();
    private List<ScheduledReminderItem> _reminders = new();
    private List<ScheduledReminderLogEntry> _history = new();
    private bool _isDisposed;
    private bool _isExiting;
    private bool _isReminderDisplayed;

    public ScheduledReminderSettings CurrentSettings => _settings.Clone();

    public IReadOnlyList<ScheduledReminderItem> CurrentReminders => _reminders.Select(item => item.Clone()).ToList();

    public IReadOnlyList<ScheduledReminderLogEntry> CurrentHistory => _history;

    public void Initialize()
    {
        _settings = _store.LoadSettings();
        ApplyStartupPreference(_settings.RunOnStartup);
        _settings.RunOnStartup = _startupRegistrationService.IsEnabled();
        _store.SaveSettings(_settings);

        _reminders = _store.LoadReminders();
        _history = _store.LoadHistory();

        CreateTrayIcon();
        CreateMonitorTimer();
        RefreshNow();
        OpenDashboard();
    }

    public void OpenDashboard()
    {
        if (_mainWindow is null)
        {
            _mainWindow = new MainWindow(this);
            _mainWindow.Closed += (_, _) => _mainWindow = null;
        }

        _mainWindow.ApplyState(_settings, _reminders, _history);
        _mainWindow.Show();
        _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    public void RefreshNow()
    {
        EvaluateReminders();
        _mainWindow?.ApplyState(_settings, _reminders, _history);
        UpdateTrayText();
    }

    public void SaveSettings(ScheduledReminderSettings settings)
    {
        _settings = settings.Clone().Sanitize();
        ApplyStartupPreference(_settings.RunOnStartup);
        _settings.RunOnStartup = _startupRegistrationService.IsEnabled();
        _store.SaveSettings(_settings);

        if (_timer is not null)
        {
            _timer.Interval = TimeSpan.FromSeconds(_settings.MonitorIntervalSeconds);
        }

        AddHistory(
            new ScheduledReminderLogEntry
            {
                Timestamp = DateTime.Now,
                EventType = "Settings",
                Title = "Settings updated",
                Message = "Reminder preferences were updated."
            });

        _mainWindow?.ApplyState(_settings, _reminders, _history);
        ShowTrayBalloon("Settings saved", "Scheduled Task Reminder settings were updated.", FormsToolTipIcon.Info);
    }

    public void SaveReminder(ScheduledReminderItem reminder)
    {
        var sanitized = reminder.Clone().Sanitize();
        var existingIndex = _reminders.FindIndex(item => item.Id == sanitized.Id);

        if (existingIndex >= 0)
        {
            sanitized.CreatedAt = _reminders[existingIndex].CreatedAt;
            _reminders[existingIndex] = sanitized;
        }
        else
        {
            _reminders.Insert(0, sanitized);
        }

        PersistReminders();
        AddHistory(
            new ScheduledReminderLogEntry
            {
                Timestamp = DateTime.Now,
                ReminderId = sanitized.Id,
                Title = sanitized.Title,
                EventType = existingIndex >= 0 ? "Updated" : "Created",
                Message = ReminderOccurrenceCalculator.BuildScheduleSummary(sanitized)
            });

        RefreshNow();
    }

    public void DeleteReminder(Guid reminderId)
    {
        var reminder = _reminders.FirstOrDefault(item => item.Id == reminderId);
        if (reminder is null)
        {
            return;
        }

        _reminders.RemoveAll(item => item.Id == reminderId);
        PersistReminders();

        AddHistory(
            new ScheduledReminderLogEntry
            {
                Timestamp = DateTime.Now,
                ReminderId = reminderId,
                Title = reminder.Title,
                EventType = "Deleted",
                Message = "Reminder removed."
            });

        RefreshNow();
    }

    public void ToggleReminder(Guid reminderId, bool enabled)
    {
        var reminder = _reminders.FirstOrDefault(item => item.Id == reminderId);
        if (reminder is null)
        {
            return;
        }

        reminder.IsEnabled = enabled;
        reminder.PendingOccurrence = enabled ? reminder.PendingOccurrence : null;
        reminder.UpdatedAt = DateTime.Now;
        PersistReminders();

        AddHistory(
            new ScheduledReminderLogEntry
            {
                Timestamp = DateTime.Now,
                ReminderId = reminder.Id,
                Title = reminder.Title,
                EventType = enabled ? "Enabled" : "Paused",
                Message = enabled ? "Reminder enabled." : "Reminder paused."
            });

        RefreshNow();
    }

    public void AcknowledgeReminder(Guid reminderId, DateTime occurrenceTime)
    {
        var reminder = _reminders.FirstOrDefault(item => item.Id == reminderId);
        if (reminder is null)
        {
            return;
        }

        reminder.LastAcknowledgedOccurrence = occurrenceTime;
        reminder.PendingOccurrence = null;
        reminder.UpdatedAt = DateTime.Now;
        PersistReminders();

        AddHistory(
            new ScheduledReminderLogEntry
            {
                Timestamp = DateTime.Now,
                ReminderId = reminderId,
                Title = reminder.Title,
                EventType = "Acknowledged",
                Message = $"Acknowledged due reminder for {occurrenceTime:g}.",
                OccurrenceTime = occurrenceTime
            });

        _isReminderDisplayed = false;
        _popupWindow?.MarkAcknowledgedAndClose();
        _popupWindow = null;
        RefreshNow();
    }

    public void PreviewReminder(Guid reminderId)
    {
        var reminder = _reminders.FirstOrDefault(item => item.Id == reminderId);
        if (reminder is null)
        {
            return;
        }

        PreviewDraftReminder(reminder);
    }

    public void PreviewDraftReminder(ScheduledReminderItem reminder)
    {
        var occurrenceTime = DateTime.Now;
        var notification = new ScheduledReminderNotification(
            reminder.Id,
            reminder.Title,
            string.IsNullOrWhiteSpace(reminder.Message) ? "Scheduled reminder preview." : reminder.Message,
            occurrenceTime,
            ReminderOccurrenceCalculator.BuildScheduleSummary(reminder));

        ShowReminder(notification, isPreview: true);
    }

    public void ClearHistory()
    {
        _history.Clear();
        _store.SaveHistory(_history);
        _mainWindow?.ApplyState(_settings, _reminders, _history);
    }

    public void ExitApplication()
    {
        if (_isExiting)
        {
            return;
        }

        _isExiting = true;

        _popupWindow?.AllowClose();
        _popupWindow?.Close();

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

        if (_timer is not null)
        {
            _timer.Stop();
            _timer.Tick -= OnTimerTick;
            _timer = null;
        }

        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }
    }

    internal ReminderListRow BuildRow(ScheduledReminderItem item, DateTime now)
    {
        var evaluation = ReminderOccurrenceCalculator.Evaluate(item, now);

        return new ReminderListRow
        {
            Id = item.Id,
            Title = item.Title,
            Schedule = ReminderOccurrenceCalculator.BuildScheduleSummary(item),
            NextDue = evaluation.DueOccurrence?.ToString("g")
                ?? evaluation.NextOccurrence?.ToString("g")
                ?? "Completed",
            Status = !item.IsEnabled
                ? "Paused"
                : evaluation.DueOccurrence is not null
                    ? "Due now"
                    : "Scheduled"
        };
    }

    internal string GetNextDueSummary()
    {
        var now = DateTime.Now;
        var next = _reminders
            .Where(item => item.IsEnabled)
            .Select(item => new
            {
                Item = item,
                Evaluation = ReminderOccurrenceCalculator.Evaluate(item, now)
            })
            .Select(result => result.Evaluation.DueOccurrence ?? result.Evaluation.NextOccurrence)
            .Where(date => date is not null)
            .OrderBy(date => date)
            .FirstOrDefault();

        return next?.ToString("ddd, dd MMM yyyy HH:mm") ?? "No active reminders";
    }

    private void CreateTrayIcon()
    {
        _trayIcon = new FormsNotifyIcon
        {
            Icon = SystemIcons.Information,
            Visible = true,
            Text = "Scheduled Task Reminder"
        };

        var contextMenu = new FormsContextMenuStrip();
        contextMenu.Items.Add("Open Dashboard", null, (_, _) => OpenDashboard());
        contextMenu.Items.Add("Check Now", null, (_, _) => RefreshNow());
        contextMenu.Items.Add("Exit", null, (_, _) => ExitApplication());

        _trayIcon.ContextMenuStrip = contextMenu;
        _trayIcon.DoubleClick += (_, _) => OpenDashboard();
    }

    private void CreateMonitorTimer()
    {
        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(_settings.MonitorIntervalSeconds)
        };

        _timer.Tick += OnTimerTick;
        _timer.Start();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        EvaluateReminders();
        _mainWindow?.ApplyState(_settings, _reminders, _history);
        UpdateTrayText();
    }

    private void EvaluateReminders()
    {
        var now = DateTime.Now;
        var due = _reminders
            .Where(item => item.IsEnabled)
            .Select(item => new
            {
                Item = item,
                Evaluation = ReminderOccurrenceCalculator.Evaluate(item, now)
            })
            .Where(result => result.Evaluation.DueOccurrence is not null)
            .OrderBy(result => result.Evaluation.DueOccurrence)
            .FirstOrDefault();

        if (due is null)
        {
            return;
        }

        if (due.Item.PendingOccurrence is null && due.Evaluation.DueOccurrence is not null)
        {
            due.Item.PendingOccurrence = due.Evaluation.DueOccurrence;
            due.Item.UpdatedAt = DateTime.Now;
            PersistReminders();

            AddHistory(
                new ScheduledReminderLogEntry
                {
                    Timestamp = DateTime.Now,
                    ReminderId = due.Item.Id,
                    Title = due.Item.Title,
                    EventType = "Triggered",
                    Message = due.Item.Message,
                    OccurrenceTime = due.Evaluation.DueOccurrence
                });
        }

        if (_isReminderDisplayed)
        {
            return;
        }

        var notification = new ScheduledReminderNotification(
            due.Item.Id,
            due.Item.Title,
            string.IsNullOrWhiteSpace(due.Item.Message)
                ? "This scheduled reminder needs your acknowledgement."
                : due.Item.Message,
            due.Item.PendingOccurrence ?? DateTime.Now,
            ReminderOccurrenceCalculator.BuildScheduleSummary(due.Item));

        ShowReminder(notification, isPreview: false);
    }

    private void ShowReminder(ScheduledReminderNotification notification, bool isPreview)
    {
        if (_settings.PlaySound)
        {
            SystemSounds.Exclamation.Play();
        }

        if (_settings.ShowTrayNotification)
        {
            ShowTrayBalloon(notification.Title, notification.Message, FormsToolTipIcon.Info);
        }

        if (_popupWindow is null || !_popupWindow.IsLoaded)
        {
            _popupWindow = new ReminderPopupWindow(
                notification,
                _settings.KeepPopupOnTop,
                AcknowledgeReminder,
                OpenDashboard,
                isPreview);
            _popupWindow.Closed += OnPopupClosed;
            _popupWindow.Show();
        }
        else
        {
            _popupWindow.UpdateReminder(notification, isPreview);
            _popupWindow.Show();
            _popupWindow.Activate();
        }

        if (!isPreview)
        {
            _isReminderDisplayed = true;
        }
    }

    private void OnPopupClosed(object? sender, EventArgs e)
    {
        if (_popupWindow?.WasAcknowledged == true || _isExiting)
        {
            _isReminderDisplayed = false;
            _popupWindow = null;
            return;
        }

        if (_popupWindow is not null)
        {
            _popupWindow.Show();
            _popupWindow.Activate();
        }
    }

    private void UpdateTrayText()
    {
        if (_trayIcon is null)
        {
            return;
        }

        var enabledCount = _reminders.Count(item => item.IsEnabled);
        var dueCount = _reminders.Count(item => ReminderOccurrenceCalculator.Evaluate(item, DateTime.Now).DueOccurrence is not null);
        var trayText = dueCount > 0
            ? $"{dueCount} reminder(s) due"
            : enabledCount > 0
                ? $"{enabledCount} active reminder(s)"
                : "No active reminders";

        _trayIcon.Text = trayText.Length > 63 ? trayText[..63] : trayText;
    }

    private void ShowTrayBalloon(string title, string message, FormsToolTipIcon icon)
    {
        _trayIcon?.ShowBalloonTip(5000, title, message, icon);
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
                "Scheduled Task Reminder",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void PersistReminders()
    {
        _store.SaveReminders(_reminders);
    }

    private void AddHistory(ScheduledReminderLogEntry entry)
    {
        _history.Insert(0, entry);
        if (_history.Count > _settings.MaxHistoryEntries)
        {
            _history = _history.Take(_settings.MaxHistoryEntries).ToList();
        }

        _store.SaveHistory(_history);
    }
}
