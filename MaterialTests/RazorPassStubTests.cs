using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace MaterialTests;

/// <summary>
/// The Razor pass compiles a page against the stub files in the package, not
/// against the real MaterialWasm types. A stub that falls behind the real API
/// lets a page fail in the pass, so every public member of a stub must still
/// match the real type, and every enum of a stub must hold the real values.
/// </summary>
public sealed class RazorPassStubTests
{
    [Fact]
    public void EveryStubMemberMatchesTheRealMaterialWasmType()
    {
        var root = Root();
        var stubs = ReadTypes(StubFiles(root));
        var real = ReadTypes(RealFiles(root));

        Assert.NotEmpty(stubs);

        var failures = new List<string>();

        foreach (var pair in stubs.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var name = pair.Key;
            var stub = pair.Value;

            if (!real.TryGetValue(name, out var actual))
            {
                failures.Add(name + ": the real type does not exist in the MaterialWasm sources");
                continue;
            }

            if (stub.Kind != actual.Kind)
            {
                failures.Add(name + ": the stub is a " + stub.Kind + " and the real type is a " + actual.Kind);
                continue;
            }

            if (stub.Kind == "enum")
            {
                foreach (var value in stub.EnumValues)
                {
                    if (!actual.EnumValues.TryGetValue(value.Key, out var realValue))
                        failures.Add(name + "." + value.Key + ": the stub names an enum value that the real enum does not have");
                    else if (realValue != value.Value)
                        failures.Add(name + "." + value.Key + ": the stub value " + value.Value + " does not match the real value " + realValue);
                }

                continue;
            }

            foreach (var member in stub.Members.OrderBy(member => member, StringComparer.Ordinal))
            {
                if (!actual.Members.Contains(member))
                    failures.Add(name + ": the stub member '" + member + "' has no match in the real type");
            }
        }

        Assert.True(
            failures.Count == 0,
            "The Razor pass stubs do not match the real MaterialWasm types:\n" + string.Join("\n", failures));
    }

    /// <summary>
    /// The other direction: every public type and member of MaterialWasm must be
    /// in the stubs, unless the allowlists below name it as an intentional
    /// omission. Without this, a new real API passes the test above and a page
    /// that uses it fails in the Razor pass.
    /// </summary>
    [Fact]
    public void EveryRealMaterialWasmTypeAndMemberIsInTheStubsOrAllowlist()
    {
        var root = Root();
        var stubs = ReadTypes(StubFiles(root));
        var real = ReadTypes(RealFiles(root));

        var failures = new List<string>();
        var omittedMembersUsed = new HashSet<string>(StringComparer.Ordinal);

        foreach (var pair in real.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var name = pair.Key;
            var actual = pair.Value;

            // The pass runs with the real ASP.NET Core types. Only the real
            // MaterialWasm API needs a stub.
            if (!name.StartsWith("MaterialWasm.", StringComparison.Ordinal)) continue;

            if (OmittedTypes.Contains(name)) continue;

            if (!stubs.TryGetValue(name, out var stub))
            {
                failures.Add(name + ": the real type has no stub in the Razor pass");
                continue;
            }

            if (actual.Kind == "enum")
            {
                foreach (var value in actual.EnumValues.OrderBy(value => value.Key, StringComparer.Ordinal))
                {
                    if (stub.EnumValues.ContainsKey(value.Key)) continue;

                    failures.Add(name + "." + value.Key + ": the real enum value has no stub in the Razor pass");
                }

                continue;
            }

            foreach (var member in actual.Members.OrderBy(member => member, StringComparer.Ordinal))
            {
                if (stub.Members.Contains(member)) continue;

                var key = name + ": " + member;
                if (OmittedMembers.Contains(key))
                {
                    omittedMembersUsed.Add(key);
                    continue;
                }

                failures.Add(name + ": the real member '" + member + "' has no stub in the Razor pass");
            }
        }

        // Keep the allowlists honest: stale entries must not hide a real gap later.
        foreach (var omitted in OmittedTypes.OrderBy(name => name, StringComparer.Ordinal))
        {
            if (!real.ContainsKey(omitted))
                failures.Add(omitted + ": OmittedTypes names a type that is not a real MaterialWasm type");
            else if (stubs.ContainsKey(omitted))
                failures.Add(omitted + ": the allowlist omits this type, but the Razor pass now has a stub; remove it from OmittedTypes");
        }

        foreach (var omitted in OmittedMembers.OrderBy(key => key, StringComparer.Ordinal))
        {
            if (!omittedMembersUsed.Contains(omitted))
                failures.Add(omitted + ": the allowlist omits this member, but it is not a missing real member; remove it");
        }

        Assert.True(
            failures.Count == 0,
            "The real MaterialWasm types have members that the Razor pass stubs are missing:\n" + string.Join("\n", failures));
    }

    // Real types that the pass does not need. Add a type here only when no page
    // or control may name it; otherwise add it to the stub files instead.
    // Most of these are the imperative C# control builders. A .razor page uses
    // the Razor controls instead; the pass gets them from .razor files or from
    // MaterialRazorRefs, not from the MaterialWasm classes.
    private static readonly HashSet<string> OmittedTypes = OmittedNames(
        "Accordion",
        "Alert",
        "AnchorBar",
        "AppShell",
        "AuthorizeView",
        "Autocomplete",
        "Avatar",
        "AvatarGroup",
        "Badge",
        "Banner",
        "Binding",
        "BottomAppBar",
        "BottomSheet",
        "Breadcrumbs",
        "Button",
        "ButtonGroup",
        "Calendar",
        "CalendarMath",
        "CalendarScheduler",
        "Card",
        "Carousel",
        "Chart",
        "Checkbox",
        "Chip",
        "ChipSet",
        "CircularProgress",
        "Cluster",
        "Collapse",
        "ColorField",
        "ColorPicker",
        "Columns",
        "CommandPalette",
        "Computed",
        "Confirm",
        "Container",
        "ContextMenu",
        "ControlSizeCss",
        "CopyButton",
        "DataGrid",
        "DatePicker",
        "DateRangePicker+Range",
        "DateRangePicker",
        "DescriptionList",
        "Dialog",
        "DialogAction",
        "Divider",
        "Element",
        "EmptyState",
        "Env",
        "ErrorProvider",
        "ExpansionCard",
        "Fab",
        "Field",
        "FileField",
        "ForEach",
        "FormModel",
        "Grid",
        "GridItem",
        "Hide",
        "Highlighter",
        "IReadSignal",
        "IconButton",
        "Icons",
        "Image",
        "LinearProgress",
        "Link",
        "ListItem",
        "MaskedField",
        "MaterialForm",
        "MaterialList",
        "Menu",
        "Motion",
        "NavMenu",
        "NavMenuGroup",
        "NavigationBar",
        "NavigationDrawer",
        "NavigationRail",
        "NavigationResult",
        "NavigationStep",
        "NumberField",
        "Numbers",
        "OtpField",
        "Overlay",
        "PageGate",
        "Pagination",
        "Paging",
        "Paper",
        "PickedFile",
        "Popover",
        "ProgressButton",
        "RadioGroup",
        "RangeSlider",
        "Rating",
        "ReactiveNode",
        "ReportViewer",
        "RequiredLabel",
        "RequiredMark",
        "ResponsiveNav",
        "RouteEntry",
        "RowDetails",
        "ScrollToTop",
        "SearchBar",
        "Section",
        "Segmented",
        "SelectField",
        "Show",
        "SideSheet",
        "SignInCard",
        "Signal",
        "Skeleton",
        "Slider",
        "Snackbar",
        "Spacer",
        "SpeedDial",
        "SplitButton",
        "SplitPane",
        "Stack",
        "Stat",
        "Stepper",
        "Switch",
        "Table",
        "TableOfContents",
        "Tabs",
        "TagInput",
        "TextArea",
        "TextField",
        "TextRules",
        "ThemeProvider",
        "ThemeToggle",
        "TimePicker",
        "Timeline",
        "ToastQueue",
        "ToolBar",
        "Tooltip",
        "TopAppBar",
        "TreeItem",
        "TreeRow",
        "TreeTable",
        "TreeView",
        "Typography",
        "ValidationProvider",
        "VirtualList",
        "VirtualTable",
        "Wizard");

    // Real members of a stubbed type that the pass does not need, as
    // "Full.Type: member signature". Exact, so a new overload still fails.
    // The Dom methods here take a raw object element; pages use the DomNode
    // methods that the stub already has. The Router properties are set by the
    // app markup, not read by a page.
    private static readonly HashSet<string> OmittedMembers = new(StringComparer.Ordinal)
    {
        "MaterialWasm.BrowserHttpHandler: static field HttpRequestOptionsKey<Boolean> Credentials",
        "MaterialWasm.Dom: static method Boolean GetChecked(Object)",
        "MaterialWasm.Dom: static method Boolean HasClass(Object, String)",
        "MaterialWasm.Dom: static method Boolean Validate(Object)",
        "MaterialWasm.Dom: static method DomNode Create(String, String = \"\", String? = null)",
        "MaterialWasm.Dom: static method DomNode Div(String = \"\")",
        "MaterialWasm.Dom: static method DomNode Icon(String, String = \"md-icon\")",
        "MaterialWasm.Dom: static method DomNode Link(String, String, String)",
        "MaterialWasm.Dom: static method DomNode Paragraph(String, String)",
        "MaterialWasm.Dom: static method DomNode Span(String = \"\", String? = null)",
        "MaterialWasm.Dom: static method String GetValue(Object)",
        "MaterialWasm.Dom: static method String[] FileInfo(Object)",
        "MaterialWasm.Dom: static method String[] FileNames(Object)",
        "MaterialWasm.Dom: static method Subscription BindContextMenu(Object, Object)",
        "MaterialWasm.Dom: static method Subscription BindDialogBackdrop(Object)",
        "MaterialWasm.Dom: static method Subscription BindDialogBackdrop(Object, Action)",
        "MaterialWasm.Dom: static method Subscription BindMenu(Object, Object)",
        "MaterialWasm.Dom: static method Subscription BindOutside(Object, Object)",
        "MaterialWasm.Dom: static method Subscription OnChecked(Object, String, Action<Boolean>)",
        "MaterialWasm.Dom: static method Subscription OnEnter(Object, Action)",
        "MaterialWasm.Dom: static method Subscription OnEvent(Object, String, Action)",
        "MaterialWasm.Dom: static method Subscription OnEventData(Object, String, Action<String>)",
        "MaterialWasm.Dom: static method Subscription OnHashChange(Action)",
        "MaterialWasm.Dom: static method Subscription OnKey(Object, Action<String>)",
        "MaterialWasm.Dom: static method Subscription OnOpen(Object, String, Action<Boolean>)",
        "MaterialWasm.Dom: static method Subscription OnSubmit(Object, Action)",
        "MaterialWasm.Dom: static method Subscription OnValue(Object, String, Action<String>)",
        "MaterialWasm.Dom: static method Subscription VirtualList(Object, Int32, Int32, Func<Int32, Object>)",
        "MaterialWasm.Dom: static method Void AddClass(Object, String)",
        "MaterialWasm.Dom: static method Void Append(Object, Object)",
        "MaterialWasm.Dom: static method Void AppendToBody(DomNode)",
        "MaterialWasm.Dom: static method Void CloseMenu(Object)",
        "MaterialWasm.Dom: static method Void Detach(Object)",
        "MaterialWasm.Dom: static method Void Error(String)",
        "MaterialWasm.Dom: static method Void Focus(Object)",
        "MaterialWasm.Dom: static method Void FocusHeading()",
        "MaterialWasm.Dom: static method Void HideSnackbar(Object)",
        "MaterialWasm.Dom: static method Void InsertAfter(Object, Object, Object)",
        "MaterialWasm.Dom: static method Void InsertBefore(Object, Object, Object)",
        "MaterialWasm.Dom: static method Void Mount(String, DomNode)",
        "MaterialWasm.Dom: static method Void Prepend(Object, Object)",
        "MaterialWasm.Dom: static method Void Remove(Object)",
        "MaterialWasm.Dom: static method Void RemoveAttribute(Object, String)",
        "MaterialWasm.Dom: static method Void RemoveClass(Object, String)",
        "MaterialWasm.Dom: static method Void Reset(Object)",
        "MaterialWasm.Dom: static method Void ScrollIntoView(Object)",
        "MaterialWasm.Dom: static method Void ScrollTo(String)",
        "MaterialWasm.Dom: static method Void SetAccent(String)",
        "MaterialWasm.Dom: static method Void SetAttribute(Object, String, String)",
        "MaterialWasm.Dom: static method Void SetChecked(Object, Boolean)",
        "MaterialWasm.Dom: static method Void SetControlSize(String)",
        "MaterialWasm.Dom: static method Void SetDialog(Object, Boolean)",
        "MaterialWasm.Dom: static method Void SetDisabled(Object, Boolean)",
        "MaterialWasm.Dom: static method Void SetHash(String)",
        "MaterialWasm.Dom: static method Void SetHtml(Object, String)",
        "MaterialWasm.Dom: static method Void SetStyle(Object, String, String)",
        "MaterialWasm.Dom: static method Void SetText(Object, String)",
        "MaterialWasm.Dom: static method Void SetTheme(String)",
        "MaterialWasm.Dom: static method Void SetThemeOption(String, String)",
        "MaterialWasm.Dom: static method Void SetTitle(String)",
        "MaterialWasm.Dom: static method Void SetValue(Object, String)",
        "MaterialWasm.Dom: static method Void ShowSnackbar(Object, Int32)",
        "MaterialWasm.Dom: static method Void SortTable(Object, Int32, Boolean)",
        "MaterialWasm.Dom: static method Void ToggleClass(Object, String, Boolean)",
        "MaterialWasm.MaterialLocale: static event Action? Changed",
        "MaterialWasm.MaterialLocale: static field String[] Names",
        "MaterialWasm.RouteLink: method Void Dispose()",
        "MaterialWasm.Router: method Void Dispose()",
        "MaterialWasm.Router: property Func<String?, RenderFragment, RenderFragment>? Layouts { get; set; }",
        "MaterialWasm.Router: property IReadOnlyDictionary<String, String>? Redirects { get; set; }",
        "MaterialWasm.Router: property IReadOnlyList<NavigationGuard>? Guards { get; set; }",
        "MaterialWasm.Router: property IReadOnlyList<RouteEntry> Routes { get; set; }",
        "MaterialWasm.Router: property RenderFragment? NotFound { get; set; }",
        "MaterialWasm.Router: property RenderFragment? Stopped { get; set; }",
        "MaterialWasm.User: method String ToString()",
        "MaterialWasm.User: method User WithClaim(String, String)",
        "MaterialWasm.User: method User WithRole(String)"
    };

    private static HashSet<string> OmittedNames(params string[] names) =>
        new(names.Select(name => "MaterialWasm." + name), StringComparer.Ordinal);

    private static IEnumerable<string> StubFiles(string root) =>
        Directory.GetFiles(
            Path.Combine(root, "MaterialAOTWasm", "buildTransitive", "razor-pass"), "*.cs", SearchOption.TopDirectoryOnly);

    private static IEnumerable<string> RealFiles(string root)
    {
        var files = new List<string>(Directory.GetFiles(
            Path.Combine(root, "MaterialWasm"), "*.cs", SearchOption.AllDirectories)
            .Where(file => !IsUnder(file, "obj") && !IsUnder(file, "bin")));

        files.Add(Path.Combine(root, "MaterialAOTWasm", "Razor", "Router.cs"));
        files.Add(Path.Combine(root, "MaterialAOTWasm", "Razor", "EventHandlers.cs"));
        files.Add(Path.Combine(root, "MaterialAOTWasm", "Razor", "Components.cs"));
        return files;
    }

    private static bool IsUnder(string file, string folder) =>
        file.Replace('\\', '/').Contains("/" + folder + "/", StringComparison.OrdinalIgnoreCase);

    private static Dictionary<string, TypeApi> ReadTypes(IEnumerable<string> files)
    {
        var types = new Dictionary<string, TypeApi>(StringComparer.Ordinal);
        var options = new CSharpParseOptions(LanguageVersion.Preview);

        foreach (var file in files)
        {
            var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(file), options, file);

            foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
            {
                if (!IsPublic(declaration.Modifiers)) continue;

                var name = FullName(declaration);
                if (!types.TryGetValue(name, out var api))
                {
                    api = new TypeApi();
                    types[name] = api;
                }

                AddType(api, declaration);
            }
        }

        return types;
    }

    private static void AddType(TypeApi api, BaseTypeDeclarationSyntax declaration)
    {
        if (declaration is EnumDeclarationSyntax enumeration)
        {
            api.Kind = "enum";
            long next = 0;

            foreach (var member in enumeration.Members)
            {
                var value = next;
                if (member.EqualsValue is not null && TryNumber(member.EqualsValue.Value, out var explicitValue))
                {
                    value = explicitValue;
                }

                api.EnumValues[member.Identifier.Text] = value.ToString();
                next = value + 1;
            }

            return;
        }

        if (declaration is not TypeDeclarationSyntax typeDeclaration) return;

        api.Kind = declaration switch
        {
            StructDeclarationSyntax => "struct",
            InterfaceDeclarationSyntax => "interface",
            _ => "class",
        };

        foreach (var member in typeDeclaration.Members)
        {
            switch (member)
            {
                case MethodDeclarationSyntax method when IsPublic(method.Modifiers):
                    api.Members.Add(MethodSignature(method));
                    break;

                case ConstructorDeclarationSyntax constructor when IsPublic(constructor.Modifiers):
                    api.Members.Add("constructor(" + Parameters(constructor.ParameterList) + ")");
                    break;

                case PropertyDeclarationSyntax property when IsPublic(property.Modifiers):
                    api.Members.Add(PropertySignature(property));
                    break;

                case FieldDeclarationSyntax field when IsPublic(field.Modifiers):
                    foreach (var variable in field.Declaration.Variables)
                        api.Members.Add(Prefix(field.Modifiers) + "field " + TypeName(field.Declaration.Type) + " " + variable.Identifier.Text);
                    break;

                case EventFieldDeclarationSyntax events when IsPublic(events.Modifiers):
                    foreach (var variable in events.Declaration.Variables)
                        api.Members.Add(Prefix(events.Modifiers) + "event " + TypeName(events.Declaration.Type) + " " + variable.Identifier.Text);
                    break;

                case EventDeclarationSyntax @event when IsPublic(@event.Modifiers):
                    api.Members.Add(Prefix(@event.Modifiers) + "event " + TypeName(@event.Type) + " " + @event.Identifier.Text);
                    break;
            }
        }
    }

    private static string MethodSignature(MethodDeclarationSyntax method)
    {
        var generic = method.TypeParameterList?.Parameters.Count ?? 0;
        return Prefix(method.Modifiers) + "method " + TypeName(method.ReturnType) + " " +
               method.Identifier.Text + (generic > 0 ? "`" + generic : string.Empty) +
               "(" + Parameters(method.ParameterList) + ")";
    }

    private static string PropertySignature(PropertyDeclarationSyntax property)
    {
        var get = property.ExpressionBody is not null;
        var set = false;

        if (property.AccessorList is not null)
        {
            foreach (var accessor in property.AccessorList.Accessors)
            {
                // An accessor with no modifier is as public as the property.
                var isPublic = accessor.Modifiers.Count == 0 || IsPublic(accessor.Modifiers);
                if (!isPublic) continue;

                if (accessor.IsKind(SyntaxKind.GetAccessorDeclaration)) get = true;
                if (accessor.IsKind(SyntaxKind.SetAccessorDeclaration) || accessor.IsKind(SyntaxKind.InitAccessorDeclaration)) set = true;
            }
        }

        return Prefix(property.Modifiers) + "property " + TypeName(property.Type) + " " + property.Identifier.Text +
               " { " + (get ? "get; " : string.Empty) + (set ? "set; " : string.Empty) + "}";
    }

    private static string Parameters(ParameterListSyntax list) =>
        string.Join(", ", list.Parameters.Select(parameter =>
        {
            var prefix = string.Empty;
            if (parameter.Modifiers.Any(SyntaxKind.RefKeyword)) prefix += "ref ";
            if (parameter.Modifiers.Any(SyntaxKind.OutKeyword)) prefix += "out ";
            if (parameter.Modifiers.Any(SyntaxKind.InKeyword)) prefix += "in ";
            if (parameter.Modifiers.Any(SyntaxKind.ParamsKeyword)) prefix += "params ";

            var type = parameter.Type is null ? "?" : TypeName(parameter.Type);
            var value = parameter.Default is null
                ? string.Empty
                : " = " + string.Concat(parameter.Default.Value.ToString().Where(c => !char.IsWhiteSpace(c)));

            return prefix + type + value;
        }));

    private static string Prefix(SyntaxTokenList modifiers) =>
        modifiers.Any(SyntaxKind.StaticKeyword) ? "static " : string.Empty;

    private static bool IsPublic(SyntaxTokenList modifiers) =>
        modifiers.Any(SyntaxKind.PublicKeyword);

    private static string TypeName(TypeSyntax type) => type switch
    {
        PredefinedTypeSyntax predefined => Alias(predefined.Keyword.Text),
        IdentifierNameSyntax identifier => identifier.Identifier.Text,
        QualifiedNameSyntax qualified => TypeName(qualified.Right),
        AliasQualifiedNameSyntax alias => TypeName(alias.Name),
        GenericNameSyntax generic =>
            generic.Identifier.Text + "<" + string.Join(", ", generic.TypeArgumentList.Arguments.Select(TypeName)) + ">",
        NullableTypeSyntax nullable => TypeName(nullable.ElementType) + "?",
        ArrayTypeSyntax array =>
            TypeName(array.ElementType) + "[" +
            string.Join(",", array.RankSpecifiers.Select(rank => new string(',', rank.Rank - 1))) + "]",
        TupleTypeSyntax tuple => "(" + string.Join(", ", tuple.Elements.Select(element => TypeName(element.Type))) + ")",
        RefTypeSyntax reference => "ref " + TypeName(reference.Type),
        _ => string.Concat(type.ToString().Where(c => !char.IsWhiteSpace(c))),
    };

    private static string Alias(string keyword) => keyword switch
    {
        "bool" => "Boolean",
        "byte" => "Byte",
        "char" => "Char",
        "decimal" => "Decimal",
        "double" => "Double",
        "float" => "Single",
        "int" => "Int32",
        "long" => "Int64",
        "object" => "Object",
        "sbyte" => "SByte",
        "short" => "Int16",
        "string" => "String",
        "uint" => "UInt32",
        "ulong" => "UInt64",
        "ushort" => "UInt16",
        "void" => "Void",
        _ => keyword,
    };

    private static bool TryNumber(ExpressionSyntax expression, out long value)
    {
        var text = expression.ToString().Trim().Replace("_", string.Empty);
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return long.TryParse(text[2..], System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out value);

        return long.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out value);
    }

    private static string FullName(BaseTypeDeclarationSyntax declaration)
    {
        var namespaces = new List<string>();
        var types = new List<string>();

        for (var node = declaration.Parent; node is not null; node = node.Parent)
        {
            if (node is BaseTypeDeclarationSyntax parentType) types.Insert(0, parentType.Identifier.Text);
            else if (node is BaseNamespaceDeclarationSyntax @namespace) namespaces.Insert(0, @namespace.Name.ToString());
        }

        types.Add(declaration.Identifier.Text);
        var typeName = string.Join("+", types);
        return namespaces.Count == 0 ? typeName : string.Join(".", namespaces) + "." + typeName;
    }

    /// <summary>The folder of the repository, found above the test binary.</summary>
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "MaterialAOTWasm", "buildTransitive", "razor-pass")))
                return directory.FullName;
            directory = directory.Parent;
        }

        throw new InvalidOperationException("The repository folder is above the test binary.");
    }

    private sealed class TypeApi
    {
        public string Kind { get; set; } = string.Empty;

        public HashSet<string> Members { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, string> EnumValues { get; } = new(StringComparer.Ordinal);
    }
}
