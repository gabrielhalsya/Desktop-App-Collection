using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using ScheduledTaskReminder.Models;
using ScheduledTaskReminder.Services;
using WpfMessageBox = System.Windows.MessageBox;

namespace ScheduledTaskReminder;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<ReminderListRow> _rows = new();
    private readonly ObservableCollection<ScheduledReminderLogEntry> _history = new();
    private readonly ScheduledReminderTrayApp? _trayApp;
    private List<ScheduledReminderItem> _reminders = new();
    private Guid? _selectedReminderId;
    private bool _allowClose;

    public MainWindow()
    {
        InitializeComponent();
        ReminderDataGrid.ItemsSource = _rows;
        HistoryDataGrid.ItemsSource = _history;

        RecurrenceComboBox.ItemsSource = Enum.GetValues(typeof(ReminderRecurrence));
        WeeklyDayComboBox.ItemsSource = Enum.GetValues(typeof(DayOfWeek));
        HourComboBox.ItemsSource = Enumerable.Range(0, 24).Select(value => value.ToString("00")).ToList();
        MinuteComboBox.ItemsSource = Enumerable.Range(0, 60).Select(value => value.ToString("00")).ToList();
        MonthlyDayComboBox.ItemsSource = Enumerable.Range(1, 31).Select(value => value.ToString()).ToList();

        ResetEditor();
    }

    internal MainWindow(ScheduledReminderTrayApp trayApp)
        : this()
    {
        _trayApp = trayApp;
    }

    public void ApplyState(
        ScheduledReminderSettings settings,
        IReadOnlyList<ScheduledReminderItem> reminders,
        IReadOnlyList<ScheduledReminderLogEntry> history)
    {
        _reminders = reminders.Select(item => item.Clone()).ToList();
        var selectedId = _selectedReminderId;

        RefreshReminderRows();

        _history.Clear();
        foreach (var entry in history)
        {
            _history.Add(entry);
        }

        EmptyHistoryTextBlock.Visibility = _history.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        LoadSettings(settings);
        RestoreSelection(selectedId);
        UpdateTopSummary();
        UpdateEditorChrome();
    }

    public void PrepareForExit()
    {
        _allowClose = true;
    }

    private void LoadSettings(ScheduledReminderSettings settings)
    {
        RunOnStartupCheckBox.IsChecked = settings.RunOnStartup;
        PlaySoundCheckBox.IsChecked = settings.PlaySound;
        TrayNotificationCheckBox.IsChecked = settings.ShowTrayNotification;
        KeepPopupOnTopCheckBox.IsChecked = settings.KeepPopupOnTop;
        MonitorIntervalTextBox.Text = settings.MonitorIntervalSeconds.ToString();
    }

    private void RefreshReminderRows()
    {
        var query = (SearchTextBox.Text ?? string.Empty).Trim();
        var filtered = _reminders
            .Where(item => string.IsNullOrWhiteSpace(query)
                || item.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                || item.Message.Contains(query, StringComparison.OrdinalIgnoreCase)
                || ReminderOccurrenceCalculator.BuildScheduleSummary(item).Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderBy(item => item.Title)
            .ToList();

        _rows.Clear();
        foreach (var reminder in filtered)
        {
            _rows.Add(_trayApp!.BuildRow(reminder, DateTime.Now));
        }

        EmptyReminderTextBlock.Text = string.IsNullOrWhiteSpace(query)
            ? "No reminders yet. Start with the form on the right."
            : "No reminders match this search.";
        EmptyReminderTextBlock.Visibility = _rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RestoreSelection(Guid? selectedId)
    {
        if (selectedId is null)
        {
            UpdateEditorChrome();
            return;
        }

        var row = _rows.FirstOrDefault(item => item.Id == selectedId.Value);
        if (row is not null)
        {
            ReminderDataGrid.SelectedItem = row;
        }
        else
        {
            ReminderDataGrid.SelectedItem = null;
            UpdateEditorChrome();
        }
    }

    private void ResetEditor()
    {
        _selectedReminderId = null;
        TitleTextBox.Text = string.Empty;
        MessageTextBox.Text = string.Empty;
        IsEnabledCheckBox.IsChecked = true;
        RecurrenceComboBox.SelectedItem = ReminderRecurrence.Once;
        StartDatePicker.SelectedDate = DateTime.Today;
        HourComboBox.SelectedItem = DateTime.Now.Hour.ToString("00");
        MinuteComboBox.SelectedItem = DateTime.Now.Minute.ToString("00");
        WeeklyDayComboBox.SelectedItem = DateTime.Today.DayOfWeek;
        MonthlyDayComboBox.SelectedItem = DateTime.Today.Day.ToString();
        SetValidationMessage(null);
        UpdateRecurrencePanels();
        UpdateEditorChrome();
        UpdateSchedulePreview();
    }

    private void LoadReminder(ScheduledReminderItem reminder)
    {
        _selectedReminderId = reminder.Id;
        TitleTextBox.Text = reminder.Title;
        MessageTextBox.Text = reminder.Message;
        IsEnabledCheckBox.IsChecked = reminder.IsEnabled;
        RecurrenceComboBox.SelectedItem = reminder.Recurrence;
        StartDatePicker.SelectedDate = reminder.StartDate;
        HourComboBox.SelectedItem = reminder.Hour.ToString("00");
        MinuteComboBox.SelectedItem = reminder.Minute.ToString("00");
        WeeklyDayComboBox.SelectedItem = reminder.WeeklyDay;
        MonthlyDayComboBox.SelectedItem = reminder.MonthlyDay.ToString();
        SetValidationMessage(null);
        UpdateRecurrencePanels();
        UpdateEditorChrome();
        UpdateSchedulePreview();
    }

    private void UpdateRecurrencePanels()
    {
        var recurrence = GetSelectedRecurrence();
        WeeklyDayComboBox.IsEnabled = recurrence == ReminderRecurrence.Weekly;
        MonthlyOptionsPanel.Visibility = recurrence == ReminderRecurrence.Monthly
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void UpdateTopSummary()
    {
        var dueNowCount = _rows.Count(row => row.Status == "Due now");
        HeaderStatusTextBlock.Text = dueNowCount > 0
            ? $"{dueNowCount} reminder(s) waiting for acknowledgement"
            : "Monitoring active";

        NextDueTextBlock.Text = _trayApp?.GetNextDueSummary() ?? "No active reminders";
        ActiveReminderCountTextBlock.Text = $"{_reminders.Count(item => item.IsEnabled)} enabled";
        DueNowCountTextBlock.Text = dueNowCount == 0 ? "0 waiting" : $"{dueNowCount} waiting";
    }

    private void UpdateEditorChrome()
    {
        var selected = _reminders.FirstOrDefault(item => item.Id == _selectedReminderId);
        var hasSelection = selected is not null;

        EditorModeBadgeTextBlock.Text = hasSelection ? "EDITING" : "NEW REMINDER";
        EditorTitleTextBlock.Text = hasSelection ? selected!.Title : "Create a reminder";
        EditorHelperTextBlock.Text = hasSelection
            ? "You are editing an existing reminder. Save when you are happy with the changes."
            : "Start with title, date, and time. The preview updates live as you go.";

        SaveReminderButton.Content = hasSelection ? "Save Changes" : "Create Reminder";
        DeleteReminderButton.IsEnabled = hasSelection;
        QuickDeleteButton.IsEnabled = hasSelection;
        ToggleSelectedReminderButton.IsEnabled = hasSelection;
        ToggleSelectedReminderButton.Content = hasSelection && selected!.IsEnabled ? "Pause" : "Enable";

        SelectionSummaryTextBlock.Text = hasSelection
            ? selected!.Title
            : "Creating a new reminder";
        SelectionMetaTextBlock.Text = hasSelection
            ? ReminderOccurrenceCalculator.BuildScheduleSummary(selected!)
            : "Pick a reminder from the list to edit it, or start a fresh one on the right.";
    }

    private void UpdateSchedulePreview()
    {
        if (!TryBuildDraftReminder(out var reminder, out var helperMessage))
        {
            SchedulePreviewTextBlock.Text = "Finish the basics to preview the schedule.";
            SchedulePreviewDetailTextBlock.Text = helperMessage;
            return;
        }

        var evaluation = ReminderOccurrenceCalculator.Evaluate(reminder, DateTime.Now);
        SchedulePreviewTextBlock.Text = ReminderOccurrenceCalculator.BuildScheduleSummary(reminder);
        SchedulePreviewDetailTextBlock.Text = evaluation.DueOccurrence is not null
            ? $"This reminder is already due since {evaluation.DueOccurrence:g}."
            : evaluation.NextOccurrence is not null
                ? $"Next occurrence: {evaluation.NextOccurrence:g}"
                : "This one-time reminder has already passed and will not repeat.";
    }

    private bool TryBuildDraftReminder(out ScheduledReminderItem reminder, out string helperMessage)
    {
        reminder = new ScheduledReminderItem();
        helperMessage = "Add a title, date, and time to see when this reminder will appear.";

        if (string.IsNullOrWhiteSpace(TitleTextBox.Text))
        {
            helperMessage = "Enter a short title so the popup is easy to understand.";
            return false;
        }

        if (StartDatePicker.SelectedDate is null)
        {
            helperMessage = "Choose the first date this reminder should be eligible to appear.";
            return false;
        }

        if (!TryReadTimeValues(out var hour, out var minute))
        {
            helperMessage = "Choose both hour and minute.";
            return false;
        }

        var recurrence = GetSelectedRecurrence();
        var monthlyDay = DateTime.Today.Day;

        if (recurrence == ReminderRecurrence.Monthly
            && !int.TryParse(MonthlyDayComboBox.SelectedItem as string, out monthlyDay))
        {
            helperMessage = "Pick a day of month for monthly reminders.";
            return false;
        }

        reminder = new ScheduledReminderItem
        {
            Id = _selectedReminderId ?? Guid.NewGuid(),
            Title = TitleTextBox.Text,
            Message = MessageTextBox.Text,
            IsEnabled = IsEnabledCheckBox.IsChecked == true,
            Recurrence = recurrence,
            StartDate = StartDatePicker.SelectedDate.Value,
            Hour = hour,
            Minute = minute,
            WeeklyDay = (DayOfWeek?)WeeklyDayComboBox.SelectedItem ?? DayOfWeek.Monday,
            MonthlyDay = monthlyDay
        }.Sanitize();

        helperMessage = string.Empty;
        return true;
    }

    private bool TryBuildReminder(out ScheduledReminderItem reminder)
    {
        if (!TryBuildDraftReminder(out reminder, out var helperMessage))
        {
            SetValidationMessage(helperMessage);
            return false;
        }

        var existing = _reminders.FirstOrDefault(item => item.Id == _selectedReminderId);
        reminder.LastAcknowledgedOccurrence = existing?.LastAcknowledgedOccurrence;
        reminder.PendingOccurrence = existing?.PendingOccurrence;
        reminder.CreatedAt = existing?.CreatedAt ?? DateTime.Now;
        reminder = reminder.Sanitize();

        SetValidationMessage(null);
        return true;
    }

    private bool TryBuildSettings(out ScheduledReminderSettings settings)
    {
        settings = new ScheduledReminderSettings();

        if (!int.TryParse(MonitorIntervalTextBox.Text, out var seconds) || seconds < 5 || seconds > 3600)
        {
            SetValidationMessage("Check interval must be between 5 and 3600 seconds.");
            return false;
        }

        settings = new ScheduledReminderSettings
        {
            RunOnStartup = RunOnStartupCheckBox.IsChecked == true,
            PlaySound = PlaySoundCheckBox.IsChecked == true,
            ShowTrayNotification = TrayNotificationCheckBox.IsChecked == true,
            KeepPopupOnTop = KeepPopupOnTopCheckBox.IsChecked == true,
            MonitorIntervalSeconds = seconds
        }.Sanitize();

        SetValidationMessage(null);
        return true;
    }

    private bool TryReadTimeValues(out int hour, out int minute)
    {
        hour = -1;
        minute = -1;

        return int.TryParse(HourComboBox.SelectedItem as string, out hour)
            && int.TryParse(MinuteComboBox.SelectedItem as string, out minute);
    }

    private ReminderRecurrence GetSelectedRecurrence()
    {
        return (ReminderRecurrence?)RecurrenceComboBox.SelectedItem ?? ReminderRecurrence.Once;
    }

    private void SetValidationMessage(string? message)
    {
        ValidationTextBlock.Text = message ?? string.Empty;
        ValidationBorder.Visibility = string.IsNullOrWhiteSpace(message)
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private void ReminderDataGrid_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (ReminderDataGrid.SelectedItem is not ReminderListRow row)
        {
            if (_selectedReminderId is not null)
            {
                ResetEditor();
            }

            return;
        }

        var reminder = _reminders.FirstOrDefault(item => item.Id == row.Id);
        if (reminder is not null)
        {
            LoadReminder(reminder);
        }
    }

    private void SearchTextBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        var selectedId = _selectedReminderId;
        RefreshReminderRows();
        RestoreSelection(selectedId);
        UpdateTopSummary();
    }

    private void RecurrenceComboBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        UpdateRecurrencePanels();
        UpdateSchedulePreview();
        UpdateEditorChrome();
    }

    private void EditorFieldChanged(object sender, RoutedEventArgs e)
    {
        SetValidationMessage(null);
        UpdateSchedulePreview();
        UpdateEditorChrome();
    }

    private void EditorFieldChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        SetValidationMessage(null);
        UpdateSchedulePreview();
        UpdateEditorChrome();
    }

    private void EditorDateChanged(object? sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        SetValidationMessage(null);
        UpdateSchedulePreview();
        UpdateEditorChrome();
    }

    private void SaveReminderButton_Click(object sender, RoutedEventArgs e)
    {
        if (_trayApp is null || !TryBuildReminder(out var reminder))
        {
            return;
        }

        _trayApp.SaveReminder(reminder);
        _selectedReminderId = reminder.Id;
    }

    private void NewReminderButton_Click(object sender, RoutedEventArgs e)
    {
        ReminderDataGrid.SelectedItem = null;
        ResetEditor();
    }

    private void DeleteReminderButton_Click(object sender, RoutedEventArgs e)
    {
        if (_trayApp is null || _selectedReminderId is null)
        {
            return;
        }

        var result = WpfMessageBox.Show(
            "Delete the selected reminder?",
            "Scheduled Task Reminder",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes)
        {
            return;
        }

        _trayApp.DeleteReminder(_selectedReminderId.Value);
        ReminderDataGrid.SelectedItem = null;
        ResetEditor();
    }

    private void ToggleSelectedReminderButton_Click(object sender, RoutedEventArgs e)
    {
        if (_trayApp is null || _selectedReminderId is null)
        {
            return;
        }

        var reminder = _reminders.FirstOrDefault(item => item.Id == _selectedReminderId.Value);
        if (reminder is null)
        {
            return;
        }

        _trayApp.ToggleReminder(reminder.Id, !reminder.IsEnabled);
    }

    private void PreviewReminderButton_Click(object sender, RoutedEventArgs e)
    {
        if (_trayApp is null)
        {
            return;
        }

        if (_selectedReminderId is not null)
        {
            _trayApp.PreviewReminder(_selectedReminderId.Value);
            return;
        }

        if (!TryBuildDraftReminder(out var reminder, out var helperMessage))
        {
            SetValidationMessage(helperMessage);
            return;
        }

        SetValidationMessage(null);
        _trayApp.PreviewDraftReminder(reminder);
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
