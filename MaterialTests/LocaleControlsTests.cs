using System;
using System.Collections.Generic;
using System.Linq;
using MaterialWasm;

namespace MaterialTests;

/// <summary>
/// Built-in control text follows MaterialLocale in both paths. A locale change
/// also repaints the text of controls that are already on the page.
/// </summary>
[Collection("session")]
public sealed class LocaleControlsTests
{
    public LocaleControlsTests() => MaterialLocale.Use("en-US");

    [Fact]
    public void LocaleTextTablesCoverTheBuiltInPhrasesAndDigits()
    {
        try
        {
            MaterialLocale.Use("de-DE");
            Assert.Equal("Zeilen", MaterialLocale.Text("datagrid.rows"));
            Assert.Equal("1–2 von 5 Zeilen", MaterialLocale.Text("datagrid.rowsRange", "1", "2", "5"));
            Assert.Equal("Dezember", MaterialLocale.Text("calendar.month.12"));

            MaterialLocale.Use("ja-JP");
            Assert.Equal("2026年12月", MaterialLocale.Text("calendar.monthTitle", "12月", "2026"));
            Assert.Equal("5 行中 1–2 行", MaterialLocale.Text("datagrid.rowsRange", "1", "2", "5"));

            MaterialLocale.Use("ar-EG");
            Assert.Equal("٢٠٢٦", MaterialLocale.Digits("2026"));
            Assert.Equal("١–٢ من ٥ صفوف", MaterialLocale.Text("datagrid.rowsRange",
                MaterialLocale.Number(1, 0), MaterialLocale.Number(2, 0), MaterialLocale.Number(5, 0)));
            Assert.Equal("unknown.key", MaterialLocale.Text("unknown.key"));
        }
        finally
        {
            MaterialLocale.Use("en-US");
        }
    }

    [Fact]
    public void CSharpDataGridPagingFollowsTheLocaleAndChangesAtRuntime()
    {
        try
        {
            var grid = new DataGrid(2, "Name").AddRow("A").AddRow("B").AddRow("C");
            var footer = Element(grid.Root).Children[1];
            var count = footer.Children[0];
            var sizeLabel = footer.Children[1].Children[0];
            var select = footer.Children[1].Children[1];
            var previous = Find(footer.Children[2], "md-button__label")!;
            var next = Find(footer.Children[3], "md-button__label")!;

            Assert.Equal("1–2 of 3 rows", count.Text);
            Assert.Equal("Rows", sizeLabel.Text);
            Assert.Equal("Rows per page", select.Attributes["aria-label"]);
            Assert.Equal("Previous", previous.Text);
            Assert.Equal("Next", next.Text);
            Assert.Contains(select.Children, option => option.Text == "All");

            MaterialLocale.Use("de-DE");

            Assert.Equal("1–2 von 3 Zeilen", count.Text);
            Assert.Equal("Zeilen", sizeLabel.Text);
            Assert.Equal("Zeilen pro Seite", select.Attributes["aria-label"]);
            Assert.Equal("Zurück", previous.Text);
            Assert.Equal("Weiter", next.Text);
            Assert.Contains(select.Children, option => option.Text == "Alle");

            MaterialLocale.Use("fr-FR");

            Assert.Equal("1–2 sur 3 lignes", count.Text);
            Assert.Equal("Lignes", sizeLabel.Text);
            Assert.Equal("Précédent", previous.Text);
            Assert.Equal("Suivant", next.Text);
        }
        finally
        {
            MaterialLocale.Use("en-US");
        }
    }

    [Fact]
    public void CSharpDataGridExportButtonFollowsTheLocale()
    {
        try
        {
            var grid = new DataGrid(2, "Name").AddRow("A").Exportable();
            var footer = Element(grid.Root).Children[1];
            var export = footer.Children.First(child => child.HasClass("md-datagrid__export"));
            var label = Find(export, "md-button__label")!;

            Assert.Equal("Export CSV", label.Text);

            MaterialLocale.Use("de-DE");
            Assert.Equal("CSV exportieren", label.Text);

            MaterialLocale.Use("fr-FR");
            Assert.Equal("Exporter CSV", label.Text);
        }
        finally
        {
            MaterialLocale.Use("en-US");
        }
    }

    [Fact]
    public void CSharpDataGridRowDetailsFollowTheLocale()
    {
        try
        {
            var grid = new DataGrid(2, "Name").AddRow("A")
                .Details(values => Dom.Span("md-text", values[0]));
            var table = (FakeElement)grid.Element.Handle;
            var header = All(table).First(item => item.Tag == "th" && item.HasClass("md-table__expand-cell"));
            var button = All(table).First(item => item.Tag == "button" && item.HasClass("md-table__expand"));

            Assert.Equal("Row details", header.Attributes["aria-label"]);
            Assert.Equal("Show row details", button.Attributes["aria-label"]);

            button.Click();
            Assert.Equal("Hide row details", button.Attributes["aria-label"]);

            MaterialLocale.Use("de-DE");

            Assert.Equal("Zeilendetails", header.Attributes["aria-label"]);
            Assert.Equal("Zeilendetails anzeigen", button.Attributes["aria-label"]);

            button.Click();
            Assert.Equal("Zeilendetails ausblenden", button.Attributes["aria-label"]);

            MaterialLocale.Use("ja-JP");

            Assert.Equal("行の詳細", header.Attributes["aria-label"]);
            Assert.Equal("行の詳細を表示", button.Attributes["aria-label"]);
        }
        finally
        {
            MaterialLocale.Use("en-US");
        }
    }

    [Fact]
    public void CSharpDataGridGroupsAndSummariesFollowTheLocale()
    {
        try
        {
            var grid = new DataGrid(0, "Group", "Rows", "Amount")
                .GroupBy(0)
                .Summarize(1, SummaryKind.Count)
                .Summarize(2, SummaryKind.Sum)
                .AddRow("", "10", "2.5")
                .AddRow("", "20", "3.5")
                .AddRow("eu", "5", "7");
            var table = (FakeElement)grid.Element.Handle;
            var body = table.Children.First(child => child.Tag == "tbody");
            var toggle = Find(body.Children[0], "md-table__group-toggle")!;

            Assert.Equal("Collapse group (empty)", toggle.Attributes["aria-label"]);
            Assert.Equal("(empty)", Find(body.Children[0], "md-table__group-label")!.Text);
            Assert.Equal("2", Find(body.Children[0], "md-table__group-count")!.Text);
            Assert.Equal("Count: 2", body.Children[3].Children[1].Text);
            Assert.Equal("Sum: 6", body.Children[3].Children[2].Text);

            MaterialLocale.Use("de-DE");

            body = table.Children.First(child => child.Tag == "tbody");
            toggle = Find(body.Children[0], "md-table__group-toggle")!;
            Assert.Equal("Gruppe (leer) einklappen", toggle.Attributes["aria-label"]);
            Assert.Equal("(leer)", Find(body.Children[0], "md-table__group-label")!.Text);
            Assert.Equal("2", Find(body.Children[0], "md-table__group-count")!.Text);
            Assert.Equal("Anzahl: 2", body.Children[3].Children[1].Text);
            Assert.Equal("Summe: 6", body.Children[3].Children[2].Text);

            toggle.Click();
            toggle = Find(body.Children[0], "md-table__group-toggle")!;
            Assert.Equal("Gruppe (leer) ausklappen", toggle.Attributes["aria-label"]);

            MaterialLocale.Use("ar-EG");

            body = table.Children.First(child => child.Tag == "tbody");
            toggle = Find(body.Children[0], "md-table__group-toggle")!;
            Assert.Equal("توسيع المجموعة (فارغ)", toggle.Attributes["aria-label"]);
            Assert.Equal("(فارغ)", Find(body.Children[0], "md-table__group-label")!.Text);
            Assert.Equal("٢", Find(body.Children[0], "md-table__group-count")!.Text);
            Assert.Equal("العدد: ٢", body.Children[3].Children[1].Text);
            Assert.Equal("المجموع: ٦", body.Children[3].Children[2].Text);
        }
        finally
        {
            MaterialLocale.Use("en-US");
        }
    }

    [Fact]
    public void CSharpTableRowDetailsFollowTheLocale()
    {
        try
        {
            var table = new Table("Name");
            var row = table.AddRow("A");
            var details = table.RowDetails(row, Dom.Span("md-text", "More"));
            var tableElement = (FakeElement)table.Element.Handle;
            var header = All(tableElement).First(item => item.Tag == "th" && item.HasClass("md-table__expand-cell"));
            var button = All(tableElement).First(item => item.Tag == "button" && item.HasClass("md-table__expand"));

            Assert.Equal("Row details", header.Attributes["aria-label"]);
            Assert.Equal("Show row details", button.Attributes["aria-label"]);

            details.Expand();
            Assert.Equal("Hide row details", button.Attributes["aria-label"]);

            MaterialLocale.Use("de-DE");

            Assert.Equal("Zeilendetails", header.Attributes["aria-label"]);
            Assert.Equal("Zeilendetails ausblenden", button.Attributes["aria-label"]);

            details.Collapse();
            Assert.Equal("Zeilendetails anzeigen", button.Attributes["aria-label"]);

            MaterialLocale.Use("ja-JP");

            Assert.Equal("行の詳細", header.Attributes["aria-label"]);
            Assert.Equal("行の詳細を表示", button.Attributes["aria-label"]);

            details.Expand();
            MaterialLocale.Use("ar-EG");

            Assert.Equal("تفاصيل الصف", header.Attributes["aria-label"]);
            Assert.Equal("إخفاء تفاصيل الصف", button.Attributes["aria-label"]);
        }
        finally
        {
            MaterialLocale.Use("en-US");
        }
    }

    [Fact]
    public void CSharpSchedulerMonthControlsTranslateAndRepaint()
    {
        try
        {
            var scheduler = new CalendarScheduler(new DateTime(2026, 12, 1));
            var root = Element(scheduler.Root);
            var title = Find(root, "md-scheduler__title")!;
            var previous = Find(root, "md-scheduler__nav--previous")!;
            var heading = Find(root, "md-scheduler__heading")!;
            var next = heading.Children.First(item => item.Tag == "button" && !item.HasClass("md-scheduler__nav--previous"));
            var week = Find(root, "md-scheduler__week")!;
            var actions = Find(root, "md-scheduler__actions")!;
            var today = Find(actions.Children[0], "md-button__label")!;
            var day1 = All(root).First(item => item.Tag == "button" && item.HasClass("md-scheduler__day") && item.Text == "1");

            Assert.Equal("December 2026", title.Text);
            Assert.Equal("Previous month", previous.Attributes["aria-label"]);
            Assert.Equal("Next month", next.Attributes["aria-label"]);
            Assert.Equal("Mon Tue Wed Thu Fri Sat Sun", string.Join(" ", week.Children.Select(day => day.Text)));
            Assert.Equal("Today", today.Text);
            Assert.Equal("1 December 2026", day1.Attributes["aria-label"]);
            Assert.Equal("Tuesday, 1 December 2026", Find(root, "md-scheduler__panel-title")!.Text);

            MaterialLocale.Use("de-DE");

            Assert.Equal("Dezember 2026", title.Text);
            Assert.Equal("Vorheriger Monat", previous.Attributes["aria-label"]);
            Assert.Equal("Vorheriger Monat", previous.Attributes["title"]);
            Assert.Equal("Nächster Monat", next.Attributes["aria-label"]);
            Assert.Equal("Mo Di Mi Do Fr Sa So", string.Join(" ", week.Children.Select(day => day.Text)));
            Assert.Equal("Heute", today.Text);
            Assert.Equal("1. Dezember 2026", day1.Attributes["aria-label"]);
            Assert.Equal("Dienstag, 1. Dezember 2026", Find(root, "md-scheduler__panel-title")!.Text);

            MaterialLocale.Use("ja-JP");

            Assert.Equal("2026年12月", title.Text);
            Assert.Equal("前の月", previous.Attributes["aria-label"]);
            Assert.Equal("月 火 水 木 金 土 日", string.Join(" ", week.Children.Select(day => day.Text)));
            Assert.Equal("今日", today.Text);
            Assert.Equal("2026年12月1日", day1.Attributes["aria-label"]);
            Assert.Equal("2026年12月1日火曜日", Find(root, "md-scheduler__panel-title")!.Text);

            MaterialLocale.Use("ar-EG");

            Assert.Equal("ديسمبر ٢٠٢٦", title.Text);
            Assert.Equal("١", day1.Text);
            Assert.Equal("١ ديسمبر ٢٠٢٦", day1.Attributes["aria-label"]);
            Assert.Equal("اليوم", today.Text);
            Assert.Equal("الثلاثاء، ١ ديسمبر ٢٠٢٦", Find(root, "md-scheduler__panel-title")!.Text);
        }
        finally
        {
            MaterialLocale.Use("en-US");
        }
    }

    [Fact]
    public void CSharpSchedulerEditorTranslatesAndRepaints()
    {
        try
        {
            var day = new DateTime(2026, 12, 1);
            var scheduler = new CalendarScheduler(day).SelectDate(day);
            var root = Element(scheduler.Root);
            Assert.Equal("No events on this day.", Find(root, "md-scheduler__agenda-empty")!.Text);
            var newLabel = Find(Find(root, "md-scheduler__actions")!.Children[1], "md-button__label")!;
            Assert.Equal("New event", newLabel.Text);

            MaterialLocale.Use("de-DE");

            root = Element(scheduler.Root);
            Assert.Equal("Keine Termine an diesem Tag.", Find(root, "md-scheduler__agenda-empty")!.Text);
            Assert.Equal("Neuer Termin", newLabel.Text);

            scheduler.NewEvent();
            root = Element(scheduler.Root);
            var dialog = Find(root, "md-scheduler__dialog")!;
            Assert.Equal("Neuer Termin", dialog.Attributes["aria-label"]);
            Assert.Equal("Neuer Termin", Find(dialog, "md-dialog__title")!.Text);
            Assert.Equal(new[] { "Titel", "Datum", "Startzeit", "Endzeit", "Details" },
                All(dialog).Where(item => item.HasClass("md-scheduler__label")).Select(item => item.Text).ToArray());
            var inputs = All(dialog).Where(item => item.HasClass("md-scheduler__input")).ToList();
            Assert.Equal("Termintitel", inputs[0].Attributes["placeholder"]);
            Assert.Equal("Notizen", inputs[4].Attributes["placeholder"]);
            Assert.Equal(new[] { "Abbrechen", "Termin hinzufügen" },
                All(dialog).Where(item => item.HasClass("md-button__label")).Select(item => item.Text).ToArray());

            var save = All(dialog).First(item => item.HasClass("md-button__label") && item.Text == "Termin hinzufügen");
            save.Parent!.Click();
            Assert.Equal("Geben Sie einen Titel ein.", Find(root, "md-scheduler__error")!.Text);

            MaterialLocale.Use("fr-FR");

            dialog = Find(root, "md-scheduler__dialog")!;
            Assert.Equal("Nouvel événement", Find(dialog, "md-dialog__title")!.Text);
            Assert.Equal(new[] { "Titre", "Date", "Heure de début", "Heure de fin", "Détails" },
                All(dialog).Where(item => item.HasClass("md-scheduler__label")).Select(item => item.Text).ToArray());
            Assert.Equal("Ajoutez un titre.", Find(dialog, "md-scheduler__error")!.Text);
            Assert.Equal(new[] { "Annuler", "Ajouter l'événement" },
                All(dialog).Where(item => item.HasClass("md-button__label")).Select(item => item.Text).ToArray());

            var cancel = All(dialog).First(item => item.HasClass("md-button__label") && item.Text == "Annuler");
            cancel.Parent!.Click();
            scheduler.AddEvent(new ScheduleEvent("Design", day,
                new TimeSpan(9, 0, 0), new TimeSpan(10, 0, 0)));
            Assert.True(scheduler.EditEvent(1));
            root = Element(scheduler.Root);
            dialog = Find(root, "md-scheduler__dialog")!;
            Assert.Equal("Modifier l'événement", Find(dialog, "md-dialog__title")!.Text);
            Assert.Equal(new[] { "Supprimer", "Annuler", "Enregistrer" },
                All(dialog).Where(item => item.HasClass("md-button__label")).Select(item => item.Text).ToArray());

            MaterialLocale.Use("de-DE");

            dialog = Find(Element(scheduler.Root), "md-scheduler__dialog")!;
            Assert.Equal("Termin bearbeiten", Find(dialog, "md-dialog__title")!.Text);
            Assert.Equal(new[] { "Löschen", "Abbrechen", "Speichern" },
                All(dialog).Where(item => item.HasClass("md-button__label")).Select(item => item.Text).ToArray());
        }
        finally
        {
            MaterialLocale.Use("en-US");
        }
    }

    [Fact]
    public void CSharpDatePickerTranslatesItsCalendarText()
    {
        try
        {
            var picker = new DatePicker(new DateTime(2026, 12, 20));
            var root = Element(picker.Root);
            var title = Find(root, "md-datepicker__title")!;
            var value = Find(root, "md-datepicker__value")!;
            var week = Find(root, "md-datepicker__week")!;
            var grid = Find(root, "md-datepicker__grid")!;
            var previous = Find(root, "md-datepicker__nav--previous")!;
            var next = Find(root, "md-datepicker__nav")!.Children.First(item => item.Tag == "button" && !item.HasClass("md-datepicker__nav--previous"));
            var today = Find(root, "md-button__label")!;
            var day20 = grid.Children.First(cell => cell.Text == "20");

            Assert.Equal("Date picker", root.Attributes["aria-label"]);
            Assert.Equal("Select date", Find(root, "md-datepicker__label")!.Text);
            Assert.Equal("December 2026", title.Text);
            Assert.Equal("Sun, Dec 20", value.Text);
            Assert.Equal("M T W T F S S", string.Join(" ", week.Children.Select(day => day.Text)));
            Assert.Equal("Previous month", previous.Attributes["aria-label"]);
            Assert.Equal("Next month", next.Attributes["aria-label"]);
            Assert.Equal("Today", today.Text);
            Assert.Equal("20 December 2026", day20.Attributes["aria-label"]);

            MaterialLocale.Use("de-DE");

            Assert.Equal("Datumsauswahl", root.Attributes["aria-label"]);
            Assert.Equal("Datum auswählen", Find(root, "md-datepicker__label")!.Text);
            Assert.Equal("Dezember 2026", title.Text);
            Assert.Equal("So, 20. Dez.", value.Text);
            Assert.Equal("M D M D F S S", string.Join(" ", week.Children.Select(day => day.Text)));
            Assert.Equal("Vorheriger Monat", previous.Attributes["aria-label"]);
            Assert.Equal("Nächster Monat", next.Attributes["aria-label"]);
            Assert.Equal("Heute", today.Text);
            Assert.Equal("20. Dezember 2026", day20.Attributes["aria-label"]);

            MaterialLocale.Use("ja-JP");

            Assert.Equal("2026年12月", title.Text);
            Assert.Equal("日 12月20日", value.Text);
            Assert.Equal("2026年12月20日", day20.Attributes["aria-label"]);
            Assert.Equal("今日", today.Text);

            MaterialLocale.Use("ar-EG");

            Assert.Equal("ديسمبر ٢٠٢٦", title.Text);
            Assert.Equal("٢٠ ديسمبر ٢٠٢٦", day20.Attributes["aria-label"]);
            Assert.Equal("الأحد، ٢٠ ديسمبر", value.Text);
        }
        finally
        {
            MaterialLocale.Use("en-US");
        }
    }

    [Fact]
    public void CSharpTimePickerTranslatesItsDialText()
    {
        try
        {
            var picker = new TimePicker(10, 30);
            var root = Element(picker.Root);
            var parts = All(root).Where(item => item.HasClass("md-clock__part")).ToList();
            var periods = All(root).Where(item => item.HasClass("md-clock__period-button")).ToList();

            Assert.Equal("Time picker", root.Attributes["aria-label"]);
            Assert.Equal("Set the hour", parts[0].Attributes["aria-label"]);
            Assert.Equal("Set the minute", parts[1].Attributes["aria-label"]);
            Assert.Equal("AM", periods[0].Text);
            Assert.Equal("PM", periods[1].Text);
            Assert.Equal("10", parts[0].Text);
            Assert.Equal("30", parts[1].Text);

            MaterialLocale.Use("de-DE");

            Assert.Equal("Uhrzeitauswahl", root.Attributes["aria-label"]);
            Assert.Equal("Stunde einstellen", parts[0].Attributes["aria-label"]);
            Assert.Equal("Minute einstellen", parts[1].Attributes["aria-label"]);
            Assert.Equal("vorm.", periods[0].Text);
            Assert.Equal("nachm.", periods[1].Text);

            MaterialLocale.Use("ja-JP");

            Assert.Equal("午前", periods[0].Text);
            Assert.Equal("午後", periods[1].Text);

            MaterialLocale.Use("ar-EG");

            Assert.Equal("١٠", parts[0].Text);
            Assert.Equal("٣٠", parts[1].Text);
            Assert.Equal("ص", periods[0].Text);
            Assert.Equal("م", periods[1].Text);
        }
        finally
        {
            MaterialLocale.Use("en-US");
        }
    }

    [Fact]
    public void CSharpDateRangePickerTranslatesDefaultLabelsButKeepsCustomOnes()
    {
        try
        {
            var range = new DateRangePicker();
            var root = Element(range.Root);
            var labels = All(root).Where(item => item.HasClass("md-field__label")).ToList();
            var inputs = All(root).Where(item => item.HasClass("md-field__input")).ToList();

            Assert.Equal("From", labels[0].Text);
            Assert.Equal("To", labels[1].Text);
            Assert.Equal("From to To", root.Attributes["aria-label"]);

            MaterialLocale.Use("fr-FR");

            Assert.Equal("De", labels[0].Text);
            Assert.Equal("À", labels[1].Text);
            Assert.Equal("De à À", root.Attributes["aria-label"]);
            Assert.Equal("De", inputs[0].Attributes["aria-label"]);
            Assert.Equal("À", inputs[1].Attributes["aria-label"]);

            var custom = new DateRangePicker("Start", "End");
            var customRoot = Element(custom.Root);

            MaterialLocale.Use("de-DE");

            Assert.Equal("Start bis End", customRoot.Attributes["aria-label"]);
            Assert.Equal(new[] { "Start", "End" },
                All(customRoot).Where(item => item.HasClass("md-field__label")).Select(item => item.Text).ToArray());
        }
        finally
        {
            MaterialLocale.Use("en-US");
        }
    }

    [Fact]
    public void RazorDataGridPagingRepaintsInTheNewLocale()
    {
        MaterialLocale.Use("de-DE");
        var grid = new MaterialTests.Razor.DataGrid
        {
            Headers = new[] { "Name" },
            Rows = new[]
            {
                new[] { "A" }, new[] { "B" }, new[] { "C" }, new[] { "D" }, new[] { "E" },
            },
            PageSize = 3,
        };

        var renderer = new PageRenderer(grid);
        try
        {
            DomBackend.Created.Clear();
            renderer.Mount("#app");
            var footer = DomBackend.Created.Find(item => item.HasClass("md-datagrid__footer"))!;
            var count = Find(footer, "md-datagrid__count")!;
            var sizeLabel = Find(footer, "md-datagrid__size-label")!;
            var select = Find(footer, "md-datagrid__size-select")!;
            var buttons = All(footer).Where(item => item.Tag == "button" && item.HasClass("md-button--text")).ToList();

            Assert.Equal("1–3 von 5 Zeilen", count.Text);
            Assert.Equal("Zeilen", sizeLabel.Text);
            Assert.Equal("Zeilen pro Seite", select.Attributes["aria-label"]);
            Assert.Contains(select.Children, option => option.Text == "Alle");
            Assert.Equal("Zurück", buttons[0].Text);
            Assert.Equal("Weiter", buttons[1].Text);

            MaterialLocale.Use("fr-FR");

            Assert.Equal("1–3 sur 5 lignes", count.Text);
            Assert.Equal("Lignes", sizeLabel.Text);
            Assert.Equal("Lignes par page", select.Attributes["aria-label"]);
            Assert.Contains(select.Children, option => option.Text == "Tout");
            Assert.Equal("Précédent", buttons[0].Text);
            Assert.Equal("Suivant", buttons[1].Text);
        }
        finally
        {
            renderer.Dispose();
            MaterialLocale.Use("en-US");
        }
    }

    [Fact]
    public void RazorDataGridFilterAndExportFollowTheLocale()
    {
        MaterialLocale.Use("de-DE");
        var grid = new MaterialTests.Razor.DataGrid
        {
            Headers = new[] { "Name" },
            Rows = new[] { new[] { "A" } },
            Filterable = true,
            Exportable = true,
        };

        var renderer = new PageRenderer(grid);
        try
        {
            DomBackend.Created.Clear();
            renderer.Mount("#app");
            var input = DomBackend.Created.Find(item => item.HasClass("md-datagrid__filter-input"))!;
            var export = DomBackend.Created.Find(item => item.HasClass("md-datagrid__export"))!;

            Assert.Equal("Zeilen filtern", input.Attributes["placeholder"]);
            Assert.Equal("Zeilen filtern", input.Attributes["aria-label"]);
            Assert.Equal("CSV exportieren", export.Text);

            MaterialLocale.Use("fr-FR");

            Assert.Equal("Filtrer les lignes", input.Attributes["placeholder"]);
            Assert.Equal("Filtrer les lignes", input.Attributes["aria-label"]);
            Assert.Equal("Exporter CSV", export.Text);
        }
        finally
        {
            renderer.Dispose();
            DomBackend.Created.Clear();
        }

        MaterialLocale.Use("de-DE");
        var custom = new MaterialTests.Razor.DataGrid
        {
            Headers = new[] { "Name" },
            Rows = new[] { new[] { "A" } },
            Filterable = true,
            FilterPlaceholder = "Find a name",
        };

        renderer = new PageRenderer(custom);
        try
        {
            DomBackend.Created.Clear();
            renderer.Mount("#app");
            var input = DomBackend.Created.Find(item => item.HasClass("md-datagrid__filter-input"))!;
            Assert.Equal("Find a name", input.Attributes["placeholder"]);

            MaterialLocale.Use("fr-FR");

            Assert.Equal("Find a name", input.Attributes["placeholder"]);
        }
        finally
        {
            renderer.Dispose();
            MaterialLocale.Use("en-US");
        }
    }

    [Fact]
    public void RazorDataGridRowDetailsFollowTheLocale()
    {
        MaterialLocale.Use("de-DE");
        var grid = new MaterialTests.Razor.DataGrid
        {
            Headers = new[] { "Name" },
            Rows = new[] { new[] { "A" } },
            OpenRow = 0,
            Details = values => builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddContent(1, values[0]);
                builder.CloseElement();
            },
        };

        var renderer = new PageRenderer(grid);
        try
        {
            DomBackend.Created.Clear();
            renderer.Mount("#app");
            var header = DomBackend.Created.Find(item => item.Tag == "th" && item.HasClass("md-table__expand-cell"))!;
            var button = DomBackend.Created.Find(item => item.Tag == "button" && item.HasClass("md-table__expand"))!;

            Assert.Equal("Zeilendetails", header.Attributes["aria-label"]);
            Assert.Equal("Zeilendetails ausblenden", button.Attributes["aria-label"]);

            MaterialLocale.Use("fr-FR");

            Assert.Equal("Détails de la ligne", header.Attributes["aria-label"]);
            Assert.Equal("Masquer les détails de la ligne", button.Attributes["aria-label"]);

            MaterialLocale.Use("ja-JP");

            Assert.Equal("行の詳細", header.Attributes["aria-label"]);
            Assert.Equal("行の詳細を隠す", button.Attributes["aria-label"]);
        }
        finally
        {
            renderer.Dispose();
            DomBackend.Created.Clear();
            MaterialLocale.Use("en-US");
        }
    }

    [Fact]
    public void RazorDataGridCellEditingFollowsTheLocale()
    {
        MaterialLocale.Use("de-DE");
        var grid = new MaterialTests.Razor.DataGrid
        {
            Headers = new[] { "Name" },
            Rows = new[] { new[] { "A" } },
            Editable = true,
        };

        var renderer = new PageRenderer(grid);
        try
        {
            DomBackend.Created.Clear();
            renderer.Mount("#app");
            var cell = DomBackend.Created.Find(item => item.Tag == "td" && item.HasClass("md-table__cell"))!;
            cell.Click();
            var input = DomBackend.Created.Find(item => item.HasClass("md-datagrid__edit"))!;
            Assert.Equal("Zelle bearbeiten", input.Attributes["aria-label"]);

            MaterialLocale.Use("fr-FR");

            input = DomBackend.Created.Find(item => item.HasClass("md-datagrid__edit"))!;
            Assert.Equal("Modifier la cellule", input.Attributes["aria-label"]);

            MaterialLocale.Use("ja-JP");

            input = DomBackend.Created.Find(item => item.HasClass("md-datagrid__edit"))!;
            Assert.Equal("セルを編集", input.Attributes["aria-label"]);

            MaterialLocale.Use("ar-EG");

            input = DomBackend.Created.Find(item => item.HasClass("md-datagrid__edit"))!;
            Assert.Equal("تعديل الخلية", input.Attributes["aria-label"]);
        }
        finally
        {
            renderer.Dispose();
            DomBackend.Created.Clear();
            MaterialLocale.Use("en-US");
        }
    }

    [Fact]
    public void RazorDataGridGroupsAndSummariesFollowTheLocale()
    {
        MaterialLocale.Use("de-DE");
        var grid = new MaterialTests.Razor.DataGrid
        {
            Headers = new[] { "Group", "Rows", "Amount" },
            Rows = new[]
            {
                new[] { "", "10", "2.5" },
                new[] { "", "20", "3.5" },
                new[] { "eu", "5", "7" },
            },
            PageSize = 0,
            GroupBy = 0,
            Summaries = new[]
            {
                new GridSummary(1, SummaryKind.Count),
                new GridSummary(2, SummaryKind.Sum),
            },
        };

        var renderer = new PageRenderer(grid);
        try
        {
            DomBackend.Created.Clear();
            renderer.Mount("#app");
            var body = DomBackend.Created.Find(item => item.Tag == "tbody")!;
            var toggle = Find(body.Children[0], "md-table__group-toggle")!;

            Assert.Equal("Gruppe (leer) einklappen", toggle.Attributes["aria-label"]);
            Assert.Equal("(leer)", Find(body.Children[0], "md-table__group-label")!.Text);
            Assert.Equal("2", Find(body.Children[0], "md-table__group-count")!.Text);
            Assert.Equal("Anzahl: 2", body.Children[3].Children[1].Text);
            Assert.Equal("Summe: 6", body.Children[3].Children[2].Text);

            MaterialLocale.Use("fr-FR");

            body = DomBackend.Created.Find(item => item.Tag == "tbody")!;
            toggle = Find(body.Children[0], "md-table__group-toggle")!;
            Assert.Equal("Réduire le groupe (vide)", toggle.Attributes["aria-label"]);
            Assert.Equal("(vide)", Find(body.Children[0], "md-table__group-label")!.Text);
            Assert.Equal("Nombre : 2", body.Children[3].Children[1].Text);
            Assert.Equal("Somme : 6", body.Children[3].Children[2].Text);

            MaterialLocale.Use("ar-EG");

            body = DomBackend.Created.Find(item => item.Tag == "tbody")!;
            toggle = Find(body.Children[0], "md-table__group-toggle")!;
            Assert.Equal("طي المجموعة (فارغ)", toggle.Attributes["aria-label"]);
            Assert.Equal("٢", Find(body.Children[0], "md-table__group-count")!.Text);
            Assert.Equal("العدد: ٢", body.Children[3].Children[1].Text);
            Assert.Equal("المجموع: ٦", body.Children[3].Children[2].Text);
        }
        finally
        {
            renderer.Dispose();
            DomBackend.Created.Clear();
            MaterialLocale.Use("en-US");
        }
    }

    [Fact]
    public void RazorTableRowDetailsFollowTheLocale()
    {
        MaterialLocale.Use("de-DE");
        var table = new MaterialTests.Razor.Table
        {
            Headers = new[] { "Name" },
            Rows = new[] { new[] { "A" } },
            DetailsOpenRow = 0,
            Details = values => builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddContent(1, values[0]);
                builder.CloseElement();
            },
        };

        var renderer = new PageRenderer(table);
        try
        {
            DomBackend.Created.Clear();
            renderer.Mount("#app");
            var header = DomBackend.Created.Find(item => item.Tag == "th" && item.HasClass("md-table__expand-cell"))!;
            var button = DomBackend.Created.Find(item => item.Tag == "button" && item.HasClass("md-table__expand"))!;

            Assert.Equal("Zeilendetails", header.Attributes["aria-label"]);
            Assert.Equal("Zeilendetails ausblenden", button.Attributes["aria-label"]);

            MaterialLocale.Use("fr-FR");

            Assert.Equal("Détails de la ligne", header.Attributes["aria-label"]);
            Assert.Equal("Masquer les détails de la ligne", button.Attributes["aria-label"]);

            MaterialLocale.Use("ja-JP");

            Assert.Equal("行の詳細", header.Attributes["aria-label"]);
            Assert.Equal("行の詳細を隠す", button.Attributes["aria-label"]);
        }
        finally
        {
            renderer.Dispose();
            DomBackend.Created.Clear();
            MaterialLocale.Use("en-US");
        }
    }

    [Fact]
    public void RazorSchedulerMonthControlsTranslateAndRepaint()
    {
        MaterialLocale.Use("de-DE");
        var scheduler = new MaterialTests.Razor.CalendarScheduler
        {
            Month = new DateTime(2026, 12, 1),
            SelectedDate = new DateTime(2026, 12, 1),
        };

        var renderer = new PageRenderer(scheduler);
        try
        {
            DomBackend.Created.Clear();
            renderer.Mount("#app");
            var title = DomBackend.Created.Find(item => item.HasClass("md-scheduler__title"))!;
            var previous = DomBackend.Created.Find(item => item.HasClass("md-scheduler__nav--previous"))!;
            var next = DomBackend.Created.Find(item => item.Tag == "button" && item.HasClass("md-scheduler__nav") && !item.HasClass("md-scheduler__nav--previous"))!;
            var week = DomBackend.Created.Find(item => item.HasClass("md-scheduler__week"))!;
            var actions = DomBackend.Created.Find(item => item.HasClass("md-scheduler__actions"))!;
            var today = Find(actions.Children[0], "md-button__label")!;
            var day1 = DomBackend.Created.Find(item => item.Tag == "button" && item.HasClass("md-scheduler__day") && item.Text == "1")!;

            Assert.Equal("Dezember 2026", title.Text);
            Assert.Equal("Vorheriger Monat", previous.Attributes["aria-label"]);
            Assert.Equal("Nächster Monat", next.Attributes["aria-label"]);
            Assert.Equal("Mo Di Mi Do Fr Sa So", string.Join(" ", week.Children.Select(day => day.Text)));
            Assert.Equal("Heute", today.Text);
            Assert.Equal("1. Dezember 2026", day1.Attributes["aria-label"]);
            Assert.Equal("Dienstag, 1. Dezember 2026",
                DomBackend.Created.Find(item => item.HasClass("md-scheduler__panel-title"))!.Text);

            MaterialLocale.Use("fr-FR");

            Assert.Equal("décembre 2026", title.Text);
            Assert.Equal("Mois précédent", previous.Attributes["aria-label"]);
            Assert.Equal("Mois suivant", next.Attributes["aria-label"]);
            Assert.Equal("lun. mar. mer. jeu. ven. sam. dim.", string.Join(" ", week.Children.Select(day => day.Text)));
            Assert.Equal("Aujourd'hui", today.Text);
            Assert.Equal("1 décembre 2026", day1.Attributes["aria-label"]);
            Assert.Equal("mardi 1 décembre 2026",
                DomBackend.Created.Find(item => item.HasClass("md-scheduler__panel-title"))!.Text);
        }
        finally
        {
            renderer.Dispose();
            MaterialLocale.Use("en-US");
        }
    }

    [Fact]
    public void RazorSchedulerEditorTranslatesAndRepaints()
    {
        MaterialLocale.Use("de-DE");
        var day = new DateTime(2026, 12, 1);
        var scheduler = new MaterialTests.Razor.CalendarScheduler
        {
            Month = day,
            SelectedDate = day,
        };

        var renderer = new PageRenderer(scheduler);
        try
        {
            DomBackend.Created.Clear();
            renderer.Mount("#app");
            Assert.Equal("Keine Termine an diesem Tag.",
                DomBackend.Created.Find(item => item.HasClass("md-scheduler__agenda-empty"))!.Text);
            var newLabel = Find(DomBackend.Created.Find(item => item.HasClass("md-scheduler__actions"))!.Children[1], "md-button__label")!;
            Assert.Equal("Neuer Termin", newLabel.Text);

            newLabel.Parent!.Click();
            var dialog = DomBackend.Created.Find(item => item.HasClass("md-scheduler__dialog"))!;
            Assert.Equal("Neuer Termin", dialog.Attributes["aria-label"]);
            Assert.Equal("Neuer Termin", Find(dialog, "md-dialog__title")!.Text);
            Assert.Equal(new[] { "Titel", "Datum", "Startzeit", "Endzeit", "Details" },
                All(dialog).Where(item => item.HasClass("md-scheduler__label")).Select(item => item.Text).ToArray());
            var inputs = All(dialog).Where(item => item.HasClass("md-scheduler__input")).ToList();
            Assert.Equal("Termintitel", inputs[0].Attributes["placeholder"]);
            Assert.Equal("Notizen", inputs[4].Attributes["placeholder"]);
            Assert.Equal(new[] { "Abbrechen", "Termin hinzufügen" },
                All(dialog).Where(item => item.HasClass("md-button__label")).Select(item => item.Text).ToArray());

            var save = All(dialog).First(item => item.HasClass("md-button__label") && item.Text == "Termin hinzufügen");
            save.Parent!.Click();
            dialog = DomBackend.Created.Find(item => item.HasClass("md-scheduler__dialog"))!;
            Assert.Equal("Geben Sie einen Titel ein.", Find(dialog, "md-scheduler__error")!.Text);

            MaterialLocale.Use("fr-FR");

            dialog = DomBackend.Created.Find(item => item.HasClass("md-scheduler__dialog"))!;
            Assert.Equal("Nouvel événement", Find(dialog, "md-dialog__title")!.Text);
            Assert.Equal(new[] { "Titre", "Date", "Heure de début", "Heure de fin", "Détails" },
                All(dialog).Where(item => item.HasClass("md-scheduler__label")).Select(item => item.Text).ToArray());
            Assert.Equal("Ajoutez un titre.", Find(dialog, "md-scheduler__error")!.Text);
            Assert.Equal(new[] { "Annuler", "Ajouter l'événement" },
                All(dialog).Where(item => item.HasClass("md-button__label")).Select(item => item.Text).ToArray());
        }
        finally
        {
            renderer.Dispose();
            DomBackend.Created.Clear();
        }

        MaterialLocale.Use("de-DE");
        var editing = new MaterialTests.Razor.CalendarScheduler
        {
            Month = day,
            SelectedDate = day,
            Events = new[]
            {
                new ScheduleEvent("Design", day, new TimeSpan(9, 0, 0), new TimeSpan(10, 0, 0), id: 1),
            },
        };

        renderer = new PageRenderer(editing);
        try
        {
            DomBackend.Created.Clear();
            renderer.Mount("#app");
            var item = DomBackend.Created.Find(element => element.HasClass("md-scheduler__agenda-item"))!;
            item.Click();
            var dialog = DomBackend.Created.Find(element => element.HasClass("md-scheduler__dialog"))!;
            Assert.Equal("Termin bearbeiten", Find(dialog, "md-dialog__title")!.Text);
            Assert.Equal(new[] { "Löschen", "Abbrechen", "Speichern" },
                All(dialog).Where(element => element.HasClass("md-button__label")).Select(element => element.Text).ToArray());

            MaterialLocale.Use("fr-FR");

            dialog = DomBackend.Created.Find(element => element.HasClass("md-scheduler__dialog"))!;
            Assert.Equal("Modifier l'événement", Find(dialog, "md-dialog__title")!.Text);
            Assert.Equal(new[] { "Supprimer", "Annuler", "Enregistrer" },
                All(dialog).Where(element => element.HasClass("md-button__label")).Select(element => element.Text).ToArray());
        }
        finally
        {
            renderer.Dispose();
            MaterialLocale.Use("en-US");
        }
    }

    [Fact]
    public void RazorPickersRepaintInTheNewLocale()
    {
        MaterialLocale.Use("de-DE");
        var picker = new MaterialTests.Razor.DatePicker();
        var time = new MaterialTests.Razor.TimePicker();
        var range = new MaterialTests.Razor.DateRangePicker();

        var renderer = new PageRenderer(picker);
        try
        {
            DomBackend.Created.Clear();
            renderer.Mount("#app");
            Assert.Equal("Datum auswählen", DomBackend.Created.Find(item => item.HasClass("md-field__label"))!.Text);
            Assert.Equal("Kein Datum ausgewählt", DomBackend.Created.Find(item => item.HasClass("md-field__support"))!.Text);

            MaterialLocale.Use("fr-FR");

            Assert.Equal("Choisir une date", DomBackend.Created.Find(item => item.HasClass("md-field__label"))!.Text);
            Assert.Equal("Aucune date sélectionnée", DomBackend.Created.Find(item => item.HasClass("md-field__support"))!.Text);
        }
        finally
        {
            renderer.Dispose();
        }

        MaterialLocale.Use("de-DE");
        renderer = new PageRenderer(time);
        try
        {
            DomBackend.Created.Clear();
            renderer.Mount("#app");
            Assert.Equal("Uhrzeit auswählen", DomBackend.Created.Find(item => item.HasClass("md-field__label"))!.Text);

            MaterialLocale.Use("ja-JP");

            Assert.Equal("時刻を選択", DomBackend.Created.Find(item => item.HasClass("md-field__label"))!.Text);
        }
        finally
        {
            renderer.Dispose();
        }

        MaterialLocale.Use("de-DE");
        renderer = new PageRenderer(range);
        try
        {
            DomBackend.Created.Clear();
            renderer.Mount("#app");
            Assert.Equal(new[] { "Von", "Bis" },
                DomBackend.Created.FindAll(item => item.HasClass("md-field__label")).Select(item => item.Text).ToArray());

            MaterialLocale.Use("es-ES");

            Assert.Equal(new[] { "Desde", "Hasta" },
                DomBackend.Created.FindAll(item => item.HasClass("md-field__label")).Select(item => item.Text).ToArray());
        }
        finally
        {
            renderer.Dispose();
            MaterialLocale.Use("en-US");
        }
    }

    private static FakeElement Element(DomNode node) => (FakeElement)node.Handle;

    private static FakeElement? Find(FakeElement root, string className)
    {
        if (root.HasClass(className)) return root;
        foreach (var child in root.Children)
        {
            var found = Find(child, className);
            if (found is not null) return found;
        }
        return null;
    }

    private static List<FakeElement> All(FakeElement root)
    {
        var list = new List<FakeElement>();
        Collect(root, list);
        return list;
    }

    private static void Collect(FakeElement root, List<FakeElement> into)
    {
        foreach (var child in root.Children)
        {
            into.Add(child);
            Collect(child, into);
        }
    }
}
