using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MaterialRazorSite.Components.Material;
using MaterialWasm;
using MaterialWasm.Real;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Xunit;

namespace MaterialRealTests;

/// <summary>The .razor scheduler on the real component model and the in-memory page.</summary>
public sealed class SchedulerRealTests
{
    private static string TextOf(FakeElement element)
    {
        var text = element.Text;
        if (!string.IsNullOrEmpty(element.Html)) text += Regex.Replace(element.Html, "<[^>]+>", " ");
        foreach (var child in element.Children) text += " " + TextOf(child);
        return Regex.Replace(text, @"\s+", " ").Trim();
    }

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

    private static FakeElement Button(FakeElement root, string label) =>
        Descendants(root).First(item => item.Tag == "button" && TextOf(item).Trim() == label);

    private static List<FakeElement> Inputs(FakeElement root) =>
        Descendants(root).Where(item => item.HasClass("md-scheduler__input")).ToList();

    [Fact]
    public void AddsEditsAndDeletesAnEventThroughTheEditor()
    {
        DomBackend.Created.Clear();
        DomBackend.Messages.Clear();
        var page = new SchedulerHost();
        var renderer = new FrameRenderer(page, Dom.Div());
        renderer.Mount("#app");
        var host = DomBackend.Created[0];

        Assert.Contains("Design review", TextOf(host));
        Assert.Single(page.Items);

        // Add a new event on the selected day, in the editor dialog.
        Button(host, "New event").Click();
        Assert.Contains(Descendants(host), item => item.Tag == "dialog" && item.HasClass("md-dialog"));
        var fields = Inputs(host);
        Assert.Equal(5, fields.Count);
        Assert.Equal("2026-12-11", fields[1].Attributes["value"]);
        fields[0].Input("  Planning  ");
        fields[1].Input("2026-12-12");
        fields[2].Input("09:30");
        fields[3].Input("10:45");
        fields[4].Input("  Bring notes.  ");
        Button(host, "Add event").Click();

        Assert.Equal(2, page.Items.Count);
        var saved = page.Items.Single(item => item.Title == "Planning");
        Assert.Equal(new DateTime(2026, 12, 12), saved.Date);
        Assert.Equal(new TimeSpan(9, 30, 0), saved.Start);
        Assert.Equal(new TimeSpan(10, 45, 0), saved.End);
        Assert.Equal("Bring notes.", saved.Details);
        Assert.True(saved.Id > 0);
        Assert.Equal("Added Planning.", page.Note);
        Assert.Contains("Planning", TextOf(host));
        Assert.Contains("Bring notes.", TextOf(host));
        Assert.DoesNotContain(Descendants(host), item => item.Tag == "dialog");

        // Edit the event from its cell button and save it.
        var eventButton = Descendants(host).First(item =>
            item.HasClass("md-scheduler__event") && TextOf(item).Contains("Planning"));
        eventButton.Click();
        fields = Inputs(host);
        Assert.Equal("Planning", fields[0].Attributes["value"]);
        Assert.Equal("09:30", fields[2].Attributes["value"]);
        fields[0].Input("Planning v2");
        fields[2].Input("11:00");
        fields[3].Input("12:00");
        Button(host, "Save").Click();

        Assert.Equal(2, page.Items.Count);
        Assert.Equal("Planning v2", page.Items.Single(item => item.Id == saved.Id).Title);
        Assert.Equal(new TimeSpan(11, 0, 0), page.Items.Single(item => item.Id == saved.Id).Start);
        Assert.Equal("Saved Planning v2.", page.Note);

        // Delete it from its editor.
        var agenda = Descendants(host).First(item =>
            item.HasClass("md-scheduler__agenda-item") && TextOf(item).Contains("Planning v2"));
        agenda.Click();
        Button(host, "Delete").Click();

        Assert.Single(page.Items);
        Assert.Equal("Design review", page.Items[0].Title);
        Assert.Equal("Deleted Planning v2.", page.Note);

        // A blank title is refused, and the editor stays open with its error.
        Button(host, "New event").Click();
        fields = Inputs(host);
        fields[0].Input("");
        Button(host, "Add event").Click();

        Assert.Single(page.Items);
        var error = Descendants(host).Single(item => item.HasClass("md-scheduler__error"));
        Assert.Equal("Add a title.", TextOf(error));
        Assert.Contains(Descendants(host), item => item.Tag == "dialog" && item.HasClass("md-dialog"));

        // Cancel closes the dialog without adding or changing an event.
        Button(host, "Cancel").Click();
        Assert.DoesNotContain(Descendants(host), item => item.Tag == "dialog");
        Assert.Single(page.Items);

        renderer.Unmount();
    }

    private sealed class SchedulerHost : ComponentBase
    {
        private IReadOnlyList<ScheduleEvent> _events = new[]
        {
            new ScheduleEvent("Design review", new DateTime(2026, 12, 11),
                new TimeSpan(10, 0, 0), new TimeSpan(11, 0, 0), id: 1),
        };

        public IReadOnlyList<ScheduleEvent> Items => _events;

        public string Note { get; private set; } = string.Empty;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<CalendarScheduler>(0);
            builder.AddComponentParameter(1, "Events", _events);
            builder.AddComponentParameter(2, "Month", new DateTime(2026, 12, 1));
            builder.AddComponentParameter(3, "SelectedDate", new DateTime(2026, 12, 11));
            builder.AddComponentParameter(4, "OnAdd", EventCallback.Factory.Create<ScheduleEvent>(this, Added));
            builder.AddComponentParameter(5, "OnEdit", EventCallback.Factory.Create<ScheduleEvent>(this, Edited));
            builder.AddComponentParameter(6, "OnDelete", EventCallback.Factory.Create<ScheduleEvent>(this, Deleted));
            builder.CloseComponent();

            builder.OpenElement(7, "p");
            builder.AddContent(8, Note);
            builder.CloseElement();
        }

        private void Added(ScheduleEvent item)
        {
            var list = new List<ScheduleEvent>(_events) { item };
            _events = list;
            Note = "Added " + item.Title + ".";
        }

        private void Edited(ScheduleEvent item)
        {
            var list = new List<ScheduleEvent>(_events);
            for (var i = 0; i < list.Count; i++)
            {
                if (list[i].Id == item.Id) { list[i] = item; break; }
            }
            _events = list;
            Note = "Saved " + item.Title + ".";
        }

        private void Deleted(ScheduleEvent item)
        {
            var list = new List<ScheduleEvent>(_events);
            list.RemoveAll(entry => entry.Id == item.Id);
            _events = list;
            Note = "Deleted " + item.Title + ".";
        }
    }
}
