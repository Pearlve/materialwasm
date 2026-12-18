using System;
using System.Collections.Generic;
using System.Globalization;

namespace MaterialWasm;

/// <summary>One event in a <see cref="CalendarScheduler"/>.</summary>
public sealed class ScheduleEvent
{
    /// <summary>The id the scheduler uses to edit or delete this event. Zero lets the scheduler assign one.</summary>
    public int Id { get; set; }

    /// <summary>The title shown on the calendar and in the day list.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>The day of the event. The time part is ignored.</summary>
    public DateTime Date { get; set; } = DateTime.Today;

    /// <summary>The time the event starts.</summary>
    public TimeSpan Start { get; set; } = new TimeSpan(9, 0, 0);

    /// <summary>The time the event ends.</summary>
    public TimeSpan End { get; set; } = new TimeSpan(10, 0, 0);

    /// <summary>Optional notes for the event.</summary>
    public string? Details { get; set; }

    public ScheduleEvent()
    {
    }

    public ScheduleEvent(string title, DateTime date, TimeSpan start, TimeSpan end, string? details = null, int id = 0)
    {
        Id = id;
        Title = title;
        Date = date.Date;
        Start = start;
        End = end;
        Details = details;
    }
}

/// <summary>
/// The text, checks and order of scheduler events that need no page. Both the
/// C# and .razor schedulers use these rules.
/// </summary>
public static class SchedulerFormat
{
    /// <summary>A date as the date input reads it: <c>yyyy-MM-dd</c>.</summary>
    public static string Date(DateTime value)
    {
        var day = value.Date;
        return Year(day.Year) + "-" + Two(day.Month) + "-" + Two(day.Day);
    }

    /// <summary>A time as the time input reads it: <c>HH:mm</c>.</summary>
    public static string Time(TimeSpan value)
    {
        var time = value < TimeSpan.Zero ? TimeSpan.Zero : value;
        return Two(time.Hours) + ":" + Two(time.Minutes);
    }

    /// <summary>A date and time range as the agenda reads it.</summary>
    public static string TimeRange(ScheduleEvent item) => Time(item.Start) + " \u2013 " + Time(item.End);

    /// <summary>The selected day as the panel heading.</summary>
    public static string LongDate(DateTime date) =>
        date.ToString("dddd, d MMMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>A date label for a day cell, as a screen reader reads it.</summary>
    public static string DayLabel(DateTime date) =>
        date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>Reads the text of a date input, or null when it is not a day.</summary>
    public static DateTime? ParseDate(string? text)
    {
        if (text is null || text.Length < 10) return null;
        if (text[4] != '-' || text[7] != '-') return null;

        var year = Number(text, 0, 4);
        var month = Number(text, 5, 7);
        var day = Number(text, 8, 10);

        if (year < 1 || month < 1 || month > 12 || day < 1) return null;
        if (day > DateTime.DaysInMonth(year, month)) return null;

        return new DateTime(year, month, day);
    }

    /// <summary>Reads the text of a time input, or null when it is not a time.</summary>
    public static TimeSpan? ParseTime(string? text)
    {
        if (text is null || text.Length < 5 || text[2] != ':') return null;

        var hour = Number(text, 0, 2);
        var minute = Number(text, 3, 5);
        if (hour < 0 || hour > 23 || minute < 0 || minute > 59) return null;

        return new TimeSpan(hour, minute, 0);
    }

    /// <summary>The message of the first broken editor field, or null when the event is ready to save.</summary>
    public static string? Check(string? title, DateTime? date, TimeSpan? start, TimeSpan? end)
    {
        if (string.IsNullOrWhiteSpace(title)) return "Add a title.";
        if (date is null) return "Choose a valid date.";
        if (start is null || end is null) return "Choose a valid start and end time.";
        if (end.Value <= start.Value) return "The end time must be after the start time.";
        return null;
    }

    /// <summary>Orders the events of one day by start time, then by title.</summary>
    public static void SortByStart(List<ScheduleEvent> events)
    {
        for (var i = 1; i < events.Count; i++)
        {
            var item = events[i];
            var j = i - 1;

            while (j >= 0 && Compare(events[j], item) > 0)
            {
                events[j + 1] = events[j];
                j--;
            }

            events[j + 1] = item;
        }
    }

    private static int Compare(ScheduleEvent left, ScheduleEvent right)
    {
        var time = left.Start.CompareTo(right.Start);
        if (time != 0) return time;
        return string.CompareOrdinal(left.Title, right.Title);
    }

    private static int Number(string text, int start, int end)
    {
        var value = 0;

        for (var i = start; i < end; i++)
        {
            var c = text[i];
            if (c < '0' || c > '9') return -1;
            value = value * 10 + (c - '0');
        }

        return value;
    }

    private static string Year(int value)
    {
        var text = Numbers.Digits(value);
        return text.Length >= 4 ? text : new string('0', 4 - text.Length) + text;
    }

    private static string Two(int value) =>
        value < 10 ? "0" + Numbers.Digits(value) : Numbers.Digits(value);
}
