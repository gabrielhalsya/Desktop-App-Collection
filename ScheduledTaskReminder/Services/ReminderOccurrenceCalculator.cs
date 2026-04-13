using ScheduledTaskReminder.Models;

namespace ScheduledTaskReminder.Services;

public static class ReminderOccurrenceCalculator
{
    public static ReminderEvaluationResult Evaluate(ScheduledReminderItem item, DateTime now)
    {
        var sanitized = item.Clone().Sanitize();
        var due = GetDueOccurrence(sanitized, now);
        var next = due is not null
            ? GetNextOccurrenceAfter(sanitized, due.Value)
            : GetNextOccurrenceAfter(sanitized, now);

        return new ReminderEvaluationResult
        {
            DueOccurrence = due,
            NextOccurrence = next
        };
    }

    public static string BuildScheduleSummary(ScheduledReminderItem item)
    {
        var timeText = $"{item.Hour:00}:{item.Minute:00}";

        return item.Recurrence switch
        {
            ReminderRecurrence.Once => $"One time on {item.StartDate:dd MMM yyyy} at {timeText}",
            ReminderRecurrence.Daily => $"Every day at {timeText}",
            ReminderRecurrence.Weekly => $"Every {item.WeeklyDay} at {timeText}",
            ReminderRecurrence.Monthly => $"Day {item.MonthlyDay} each month at {timeText}",
            _ => "Custom"
        };
    }

    private static DateTime? GetDueOccurrence(ScheduledReminderItem item, DateTime now)
    {
        if (!item.IsEnabled)
        {
            return null;
        }

        if (item.PendingOccurrence is not null)
        {
            return item.PendingOccurrence;
        }

        var previous = GetPreviousOccurrence(item, now);
        if (previous is null)
        {
            return null;
        }

        return item.LastAcknowledgedOccurrence is null || previous > item.LastAcknowledgedOccurrence
            ? previous
            : null;
    }

    private static DateTime? GetPreviousOccurrence(ScheduledReminderItem item, DateTime now)
    {
        var firstOccurrence = GetFirstOccurrence(item);
        if (firstOccurrence is null || now < firstOccurrence.Value)
        {
            return null;
        }

        return item.Recurrence switch
        {
            ReminderRecurrence.Once => firstOccurrence,
            ReminderRecurrence.Daily => GetDailyPrevious(item, firstOccurrence.Value, now),
            ReminderRecurrence.Weekly => GetWeeklyPrevious(firstOccurrence.Value, now),
            ReminderRecurrence.Monthly => GetMonthlyPrevious(item, firstOccurrence.Value, now),
            _ => null
        };
    }

    private static DateTime? GetNextOccurrenceAfter(ScheduledReminderItem item, DateTime reference)
    {
        var firstOccurrence = GetFirstOccurrence(item);
        if (firstOccurrence is null)
        {
            return null;
        }

        if (reference < firstOccurrence.Value)
        {
            return firstOccurrence.Value;
        }

        return item.Recurrence switch
        {
            ReminderRecurrence.Once => null,
            ReminderRecurrence.Daily => GetDailyPrevious(item, firstOccurrence.Value, reference).AddDays(1),
            ReminderRecurrence.Weekly => GetWeeklyPrevious(firstOccurrence.Value, reference).AddDays(7),
            ReminderRecurrence.Monthly => GetMonthlyNext(item, firstOccurrence.Value, reference),
            _ => null
        };
    }

    private static DateTime? GetFirstOccurrence(ScheduledReminderItem item)
    {
        var start = item.ComposeDateTime(item.StartDate);

        return item.Recurrence switch
        {
            ReminderRecurrence.Once => start,
            ReminderRecurrence.Daily => start,
            ReminderRecurrence.Weekly => GetFirstWeeklyOccurrence(item, start),
            ReminderRecurrence.Monthly => GetFirstMonthlyOccurrence(item, start),
            _ => null
        };
    }

    private static DateTime GetDailyPrevious(ScheduledReminderItem item, DateTime firstOccurrence, DateTime now)
    {
        var daysSince = (int)Math.Floor((now.Date - firstOccurrence.Date).TotalDays);
        var candidate = firstOccurrence.AddDays(daysSince);

        if (candidate > now)
        {
            candidate = candidate.AddDays(-1);
        }

        return candidate;
    }

    private static DateTime GetWeeklyPrevious(DateTime firstOccurrence, DateTime now)
    {
        var weeksSince = (int)Math.Floor((now.Date - firstOccurrence.Date).TotalDays / 7d);
        var candidate = firstOccurrence.AddDays(weeksSince * 7);

        if (candidate > now)
        {
            candidate = candidate.AddDays(-7);
        }

        return candidate;
    }

    private static DateTime GetMonthlyPrevious(ScheduledReminderItem item, DateTime firstOccurrence, DateTime now)
    {
        var offset = ((now.Year - firstOccurrence.Year) * 12) + now.Month - firstOccurrence.Month;
        var candidate = BuildMonthlyOccurrence(item, firstOccurrence, offset);

        if (candidate > now)
        {
            candidate = BuildMonthlyOccurrence(item, firstOccurrence, offset - 1);
        }

        return candidate;
    }

    private static DateTime GetMonthlyNext(ScheduledReminderItem item, DateTime firstOccurrence, DateTime reference)
    {
        var offset = ((reference.Year - firstOccurrence.Year) * 12) + reference.Month - firstOccurrence.Month;
        var candidate = BuildMonthlyOccurrence(item, firstOccurrence, offset);

        if (candidate <= reference)
        {
            candidate = BuildMonthlyOccurrence(item, firstOccurrence, offset + 1);
        }

        return candidate;
    }

    private static DateTime GetFirstWeeklyOccurrence(ScheduledReminderItem item, DateTime start)
    {
        var offset = ((int)item.WeeklyDay - (int)start.DayOfWeek + 7) % 7;
        return item.ComposeDateTime(start.AddDays(offset));
    }

    private static DateTime GetFirstMonthlyOccurrence(ScheduledReminderItem item, DateTime start)
    {
        var monthStart = new DateTime(start.Year, start.Month, 1);
        var candidate = BuildMonthlyOccurrence(item, monthStart, 0);
        return candidate < start
            ? BuildMonthlyOccurrence(item, monthStart, 1)
            : candidate;
    }

    private static DateTime BuildMonthlyOccurrence(ScheduledReminderItem item, DateTime firstMonth, int offset)
    {
        var month = new DateTime(firstMonth.Year, firstMonth.Month, 1).AddMonths(offset);
        var day = Math.Min(item.MonthlyDay, DateTime.DaysInMonth(month.Year, month.Month));
        return item.ComposeDateTime(new DateTime(month.Year, month.Month, day));
    }
}
