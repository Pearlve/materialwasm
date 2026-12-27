// Razor pass stub for MaterialWasm.ScheduleEvent. Nothing here ships to the browser.

using System;

namespace MaterialWasm;

/// <summary>A stub of one scheduler event, so a page that names it compiles in the pass.</summary>
public sealed class ScheduleEvent
{
    public int Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public DateTime Date { get; set; } = DateTime.Today;

    public TimeSpan Start { get; set; } = new TimeSpan(9, 0, 0);

    public TimeSpan End { get; set; } = new TimeSpan(10, 0, 0);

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
