using System;
using System.Collections.Generic;
using MaterialWasm;

namespace MaterialSite;

/// <summary>Small, normal and large samples of one control, by catalog id.</summary>
internal static class SizeSamples
{
    private static readonly Dictionary<string, Func<ControlSize, DomNode>> Samples = new()
    {
        ["button"] = size => new Button("Button", ButtonVariant.Filled).Size(size).Root,
        ["button-group"] = size =>
        {
            var group = new ButtonGroup(ButtonVariant.Outlined);
            group.Add("Save", () => Ui.Notify("Saved."));
            group.Add("Publish", () => Ui.Notify("Published."));
            return group.Size(size).Root;
        },
        ["icon-button"] = size => new IconButton("search", "Search").Size(size).Root,
        ["fab"] = size => new Fab("add", "New item").Size(size).Root,
        ["split-button"] = size => new SplitButton("Deploy", null, "rocket_launch").Size(size).Root,
        ["speed-dial"] = size => new SpeedDial().Size(size).Root,
        ["checkbox"] = size => new Checkbox("Release notes", true).Size(size).Root,
        ["radio-group"] = size => new RadioGroup("plan-" + size, new[] { "Starter", "Team", "Enterprise" }, "Team").Size(size).Root,
        ["switch"] = size => new Switch("Auto-deploy", true).Size(size).Root,
        ["slider"] = size => new Slider("Replicas", 1, 9, 5, null, " pods").Size(size).Root,
        ["chip"] = size => new Chip("Design", icon: "palette", selected: true, filter: true).Size(size).Root,
        ["rating"] = size => new Rating(3, 5).Size(size).Root,
        ["segmented"] = size => new Segmented(new[] { "Day", "Week", "Month" }, 1).Size(size).Root,
        ["tabs"] = size => new Tabs(
            new[] { "Overview", "Details" },
            new DomNode[]
            {
                Dom.Paragraph("md-text-sm", "The first panel."),
                Dom.Paragraph("md-text-sm", "The second panel."),
            }).Size(size).Root,
        ["pagination"] = size => new Pagination(5, 2).Size(size).Root,
        ["text-field"] = size => new TextField("Work email", leadingIcon: "mail").Size(size).Root,
        ["text-area"] = size => new TextArea("Message", 3).Size(size).Root,
        ["autocomplete"] = size => new Autocomplete("Find a component", new[] { "Button", "Card", "Dialog" }).Size(size).Root,
        ["select-field"] = size => new SelectField("Region", new[] { "Free", "Team", "Company" }, "Team").Size(size).Root,
        ["search-bar"] = size => new SearchBar("Search the catalog").Size(size).Root,
        ["file-field"] = size => new FileField("Attachment").Size(size).Root,
        ["otp-field"] = size => new OtpField("Verification code", 6).Size(size).Root,
        ["fieldset"] = size => new Fieldset("Notifications")
            .Add(new Switch("Email alerts", true).Root)
            .Size(size).Root,
        ["number-field"] = size => new NumberField("Seats", 1, 50, 4).Size(size).Root,
        ["copy-button"] = size => new CopyButton("dotnet new mataot", "Copy").Size(size).Root,
        ["data-grid"] = size =>
        {
            var grid = new DataGrid(2, "Package", "Owner");
            grid.AddRow("materialwasm", "Ada");
            grid.AddRow("materialwasm.templates", "Grace");
            return grid.Size(size).Root;
        },
        ["material-list"] = size => new MaterialList()
            .Add(new ListItem("Deploy the site", "Two minutes", "play"))
            .Size(size).Root,
        ["table"] = size =>
        {
            var table = new Table("Package", "Owner");
            table.AddRow("materialwasm", "Ada");
            table.AddRow("materialwasm.templates", "Grace");
            return table.Size(size).Root;
        },
    };

    /// <summary>Builds the three size samples of a control, or null when it has no sample.</summary>
    public static DomNode? Build(string id)
    {
        if (!Samples.TryGetValue(id, out var sample)) return null;

        var row = Dom.Div("md-size-samples");
        row.SetAttr("aria-label", id + " sizes");
        Add(row, "Small", sample(ControlSize.Small));
        Add(row, "Normal", sample(ControlSize.Normal));
        Add(row, "Large", sample(ControlSize.Large));
        return row;
    }

    private static void Add(DomNode row, string label, DomNode control)
    {
        var item = Dom.Div("md-size-samples__item");
        item.Add(Dom.Span("md-size-samples__label", label));
        item.Add(control);
        row.Add(item);
    }
}
