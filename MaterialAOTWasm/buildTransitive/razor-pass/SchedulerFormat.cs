// The scheduler event and its text rules, for the Razor pass only. The app
// compiles the same names against the real types in MaterialWasm.Core.
// Nothing here ships to the browser.

using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>A stub of the scheduler text rules, so a page that calls them compiles in the pass.</summary>
public static class SchedulerFormat
{
    public static string Date(DateTime value) => string.Empty;

    public static string Time(TimeSpan value) => string.Empty;

    public static string TimeRange(ScheduleEvent item) => string.Empty;

    public static string LongDate(DateTime date) => string.Empty;

    public static string DayLabel(DateTime date) => string.Empty;

    public static DateTime? ParseDate(string? text) => null;

    public static TimeSpan? ParseTime(string? text) => null;

    public static string? Check(string? title, DateTime? date, TimeSpan? start, TimeSpan? end) => null;

    public static void SortByStart(List<ScheduleEvent> events)
    {
    }
}
