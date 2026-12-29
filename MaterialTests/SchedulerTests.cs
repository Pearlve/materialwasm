using System;
using System.Collections.Generic;
using System.Linq;
using MaterialWasm;
using Xunit;

namespace MaterialTests;

[Collection("session")]
public class SchedulerFormatTests
{
    [Fact]
    public void WritesAndReadsDateAndTimeInputText()
    {
        var day = new DateTime(2026, 3, 7);
        Assert.Equal("2026-03-07", SchedulerFormat.Date(day));
        Assert.Equal(day, SchedulerFormat.ParseDate("2026-03-07"));

        var time = new TimeSpan(9, 5, 0);
        Assert.Equal("09:05", SchedulerFormat.Time(time));
        Assert.Equal(time, SchedulerFormat.ParseTime("09:05"));
        Assert.Equal("09:05 \u2013 10:30", SchedulerFormat.TimeRange(
            new ScheduleEvent("Stand-up", day, new TimeSpan(9, 5, 0), new TimeSpan(10, 30, 0))));
    }

    [Theory]
    [InlineData("")]
    [InlineData("2026-02-30")]
    [InlineData("2026-13-01")]
    [InlineData("2026/03/07")]
    [InlineData("not a date")]
    public void RefusesTextThatIsNotADate(string text)
    {
        Assert.Null(SchedulerFormat.ParseDate(text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("24:00")]
    [InlineData("09:60")]
    [InlineData("9:05")]
    [InlineData("noon")]
    public void RefusesTextThatIsNotATime(string text)
    {
        Assert.Null(SchedulerFormat.ParseTime(text));
    }

    [Fact]
    public void ChecksTheEditorFields()
    {
        var day = new DateTime(2026, 12, 11);
        var start = new TimeSpan(10, 0, 0);
        var end = new TimeSpan(11, 0, 0);

        Assert.Equal("Add a title.", SchedulerFormat.Check("", day, start, end));
        Assert.Equal("Add a title.", SchedulerFormat.Check("   ", day, start, end));
        Assert.Equal("Choose a valid date.", SchedulerFormat.Check("Review", null, start, end));
        Assert.Equal("Choose a valid start and end time.", SchedulerFormat.Check("Review", day, null, end));
        Assert.Equal("The end time must be after the start time.", SchedulerFormat.Check("Review", day, end, start));
        Assert.Equal("The end time must be after the start time.", SchedulerFormat.Check("Review", day, start, start));
        Assert.Null(SchedulerFormat.Check("Review", day, start, end));
    }

    [Fact]
    public void OrdersEventsByStartThenTitle()
    {
        var day = new DateTime(2026, 12, 11);
        var events = new List<ScheduleEvent>
        {
            new("Late", day, new TimeSpan(14, 0, 0), new TimeSpan(15, 0, 0)),
            new("Beta", day, new TimeSpan(9, 0, 0), new TimeSpan(10, 0, 0)),
            new("Alpha", day, new TimeSpan(9, 0, 0), new TimeSpan(10, 0, 0)),
        };

        SchedulerFormat.SortByStart(events);

        Assert.Equal(new[] { "Alpha", "Beta", "Late" }, events.Select(item => item.Title).ToArray());
    }
}

[Collection("session")]
public class CalendarSchedulerTests
{
    private static FakeElement Element(DomNode node) => (FakeElement)node.Handle;

    private static List<FakeElement> Descendants(FakeElement root)
    {
        var all = new List<FakeElement>();
        Walk(root);
        return all;

        void Walk(FakeElement node)
        {
            all.Add(node);
            foreach (var child in node.Children) Walk(child);
        }
    }

    private static string TextOf(FakeElement node)
    {
        var text = node.Text;
        foreach (var child in node.Children) text += TextOf(child);
        return text;
    }

    private static FakeElement Button(FakeElement root, string label) =>
        Descendants(root).First(item => item.Tag == "button" && TextOf(item).Trim() == label);

    private static List<FakeElement> Inputs(FakeElement root) =>
        Descendants(root).Where(item => item.HasClass("md-scheduler__input")).ToList();

    [Fact]
    public void AddsEditsAndDeletesAnEventThroughTheEditor()
    {
        var day = new DateTime(2026, 12, 11);
        var scheduler = new CalendarScheduler(new DateTime(2026, 12, 1))
            .SetEvents(new[]
            {
                new ScheduleEvent("Design review", day, new TimeSpan(10, 0, 0), new TimeSpan(11, 0, 0)),
            })
            .SelectDate(day);

        var added = new List<ScheduleEvent>();
        var edited = new List<ScheduleEvent>();
        var deleted = new List<ScheduleEvent>();
        scheduler.OnAdd(added.Add).OnEdit(edited.Add).OnDelete(deleted.Add);

        var root = Element(scheduler.Root);
        Assert.Contains(Descendants(root), item => TextOf(item).Contains("Design review"));
        Assert.Single(scheduler.Events);

        // Add a new event on the selected day, in the editor dialog.
        Button(root, "New event").Click();
        Assert.Contains(Descendants(root), item => item.Tag == "dialog" && item.HasClass("md-dialog"));
        var fields = Inputs(root);
        Assert.Equal(5, fields.Count);
        Assert.Equal("2026-12-11", fields[1].Value);
        fields[0].Value = "  Planning  ";
        fields[1].Value = "2026-12-12";
        fields[2].Value = "09:30";
        fields[3].Value = "10:45";
        fields[4].Value = "  Bring notes.  ";
        Button(root, "Add event").Click();

        Assert.Single(added);
        Assert.Equal(2, scheduler.Events.Count);
        var saved = scheduler.Events.Single(item => item.Title == "Planning");
        Assert.Equal(new DateTime(2026, 12, 12), saved.Date);
        Assert.Equal(new TimeSpan(9, 30, 0), saved.Start);
        Assert.Equal(new TimeSpan(10, 45, 0), saved.End);
        Assert.Equal("Bring notes.", saved.Details);
        Assert.True(saved.Id > 0);
        Assert.Equal(saved.Id, added[0].Id);
        Assert.Equal(new DateTime(2026, 12, 12), scheduler.SelectedDate);
        Assert.Equal(new DateTime(2026, 12, 1), scheduler.Month);
        root = Element(scheduler.Root);
        Assert.DoesNotContain(Descendants(root), item => item.Tag == "dialog");

        // Edit the event and save it.
        Assert.True(scheduler.EditEvent(saved.Id));
        root = Element(scheduler.Root);
        fields = Inputs(root);
        Assert.Equal("Planning", fields[0].Value);
        Assert.Equal("2026-12-12", fields[1].Value);
        Assert.Equal("09:30", fields[2].Value);
        Assert.Equal("10:45", fields[3].Value);
        Assert.Equal("Bring notes.", fields[4].Value);
        fields[0].Value = "Planning v2";
        fields[2].Value = "11:00";
        fields[3].Value = "12:00";
        Button(root, "Save").Click();

        Assert.Single(edited);
        Assert.Equal(saved.Id, edited[0].Id);
        Assert.Equal("Planning v2", scheduler.Events.Single(item => item.Id == saved.Id).Title);
        Assert.Equal(new TimeSpan(11, 0, 0), scheduler.Events.Single(item => item.Id == saved.Id).Start);
        Assert.Empty(added.Skip(1));

        // Delete the event from its editor.
        Assert.True(scheduler.EditEvent(saved.Id));
        root = Element(scheduler.Root);
        Button(root, "Delete").Click();

        Assert.Single(deleted);
        Assert.Equal(saved.Id, deleted[0].Id);
        Assert.Single(scheduler.Events);
        Assert.Equal("Design review", scheduler.Events[0].Title);

        // Cancel closes the dialog and keeps the event list.
        Button(Element(scheduler.Root), "New event").Click();
        root = Element(scheduler.Root);
        Button(root, "Cancel").Click();
        root = Element(scheduler.Root);
        Assert.DoesNotContain(Descendants(root), item => item.Tag == "dialog");
        Assert.Single(scheduler.Events);
    }

    [Fact]
    public void ShowsAnErrorAndKeepsTheEditorOpenWhenAFieldIsWrong()
    {
        var scheduler = new CalendarScheduler(new DateTime(2026, 12, 1));
        var added = new List<ScheduleEvent>();
        scheduler.OnAdd(added.Add);

        var root = Element(scheduler.Root);
        Button(root, "New event").Click();
        root = Element(scheduler.Root);
        var fields = Inputs(root);
        fields[0].Value = "";
        Button(root, "Add event").Click();

        Assert.Empty(added);
        Assert.Empty(scheduler.Events);
        root = Element(scheduler.Root);
        var error = Descendants(root).Single(item => item.HasClass("md-scheduler__error"));
        Assert.Equal("Add a title.", error.Text);
        Assert.Contains("Add event", Descendants(root).Select(TextOf));

        // A wrong time range is refused too, and the date and title stay in the fields.
        fields = Inputs(root);
        Assert.Equal("2026-12-01", fields[1].Value);
        fields[0].Value = "Late meeting";
        fields[2].Value = "15:00";
        fields[3].Value = "14:00";
        Button(root, "Add event").Click();

        Assert.Empty(added);
        root = Element(scheduler.Root);
        Assert.Equal("The end time must be after the start time.",
            Descendants(root).Single(item => item.HasClass("md-scheduler__error")).Text);
        Assert.Equal("Late meeting", Inputs(root)[0].Value);
        Assert.Contains(Descendants(root), item => item.Tag == "dialog" && item.HasClass("md-dialog"));
    }

    [Fact]
    public void MovesBetweenMonthsAndSelectsDays()
    {
        var scheduler = new CalendarScheduler(new DateTime(2026, 12, 1));
        scheduler.SetEvents(new[]
        {
            new ScheduleEvent("Design review", new DateTime(2026, 12, 11),
                new TimeSpan(10, 0, 0), new TimeSpan(11, 0, 0)),
        });
        scheduler.SelectDate(new DateTime(2026, 12, 11));

        var months = new List<DateTime>();
        var days = new List<DateTime>();
        scheduler.OnMonthChange(months.Add).OnSelectDate(days.Add);

        var root = Element(scheduler.Root);
        Descendants(root).Single(item => item.Attributes.GetValueOrDefault("aria-label") == "Next month").Click();

        Assert.Equal(new DateTime(2027, 1, 1), scheduler.Month);
        Assert.Equal(new DateTime(2027, 1, 11), scheduler.SelectedDate);
        Assert.Single(months);
        Assert.Contains("January 2027", Descendants(root).Select(TextOf));

        // Pick a day in the shown month.
        var target = new DateTime(2027, 1, 20);
        Descendants(root).Single(item =>
            item.Tag == "button" &&
            item.Attributes.GetValueOrDefault("aria-label") == SchedulerFormat.DayLabel(target)).Click();

        Assert.Equal(target, scheduler.SelectedDate);
        Assert.Equal(new[] { target }, days.ToArray());

        // Today returns to the current month and day.
        Button(root, "Today").Click();
        Assert.Equal(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), scheduler.Month);
        Assert.Equal(DateTime.Today, scheduler.SelectedDate);
        Assert.Contains(DateTime.Today, days);
    }

    [Fact]
    public void HoldsEventsThroughTheProgrammaticMethods()
    {
        var day = new DateTime(2026, 12, 11);
        var scheduler = new CalendarScheduler(new DateTime(2026, 12, 1))
            .SetEvents(new[]
            {
                new ScheduleEvent("One", day, new TimeSpan(9, 0, 0), new TimeSpan(10, 0, 0), id: 5),
                new ScheduleEvent("Two", day, new TimeSpan(11, 0, 0), new TimeSpan(12, 0, 0)),
            });

        Assert.Equal(5, scheduler.Events[0].Id);
        Assert.Equal(6, scheduler.Events[1].Id);

        var added = scheduler.AddEvent(new ScheduleEvent("Three", day,
            new TimeSpan(13, 0, 0), new TimeSpan(14, 0, 0)));
        Assert.Equal(7, added.Id);
        Assert.Equal(3, scheduler.Events.Count);

        Assert.True(scheduler.UpdateEvent(new ScheduleEvent("Two moved", day,
            new TimeSpan(11, 30, 0), new TimeSpan(12, 30, 0), "Moved room.", id: 6)));
        Assert.Equal("Two moved", scheduler.Events[1].Title);
        Assert.Equal("Moved room.", scheduler.Events[1].Details);
        Assert.False(scheduler.UpdateEvent(new ScheduleEvent("Missing", day,
            new TimeSpan(9, 0, 0), new TimeSpan(10, 0, 0), id: 99)));

        Assert.True(scheduler.RemoveEvent(5));
        Assert.False(scheduler.RemoveEvent(5));
        Assert.Equal(new[] { 6, 7 }, scheduler.Events.Select(item => item.Id).ToArray());

        scheduler.SelectDate(day);
        scheduler.SetMonth(new DateTime(2027, 2, 1));
        Assert.Equal(new DateTime(2027, 2, 1), scheduler.Month);
        Assert.Equal(new DateTime(2027, 2, 11), scheduler.SelectedDate);
    }
}
