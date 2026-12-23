using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Components;

namespace MaterialWasm;

// The typed setters of the router and the route link. The build generates the
// same shape for every .razor component; these two live in this assembly, so
// the route table can give them their parameters with no reflection.

public sealed partial class Router
{
    static Router()
    {
        ComponentSetter<Router>.Set = SetParameters;
    }

    private static void SetParameters(ComponentBase instance, string name, object? value)
    {
        var router = (Router)instance;
        switch (name)
        {
            case "Routes":
                router.Routes = (IReadOnlyList<RouteEntry>)value!;
                return;
            case "Layouts":
                router.Layouts = (Func<string?, RenderFragment, RenderFragment>?)value;
                return;
            case "NotFound":
                router.NotFound = (RenderFragment?)value;
                return;
            case "Stopped":
                router.Stopped = (RenderFragment?)value;
                return;
            case "Redirects":
                router.Redirects = (IReadOnlyDictionary<string, string>?)value;
                return;
            case "Guards":
                router.Guards = (IReadOnlyList<NavigationGuard>?)value;
                return;
            default:
                ComponentParameters.Missing(instance, name);
                return;
        }
    }
}

public sealed partial class RouteLink
{
    static RouteLink()
    {
        ComponentSetter<RouteLink>.Set = SetParameters;
    }

    private static void SetParameters(ComponentBase instance, string name, object? value)
    {
        var link = (RouteLink)instance;
        switch (name)
        {
            case "Href":
                link.Href = (string?)value;
                return;
            case "ChildContent":
                link.ChildContent = (RenderFragment?)value;
                return;
            case "Text":
                link.Text = (string?)value;
                return;
            case "ClassName":
                link.ClassName = (string?)value;
                return;
            case "ActiveClass":
                link.ActiveClass = (string)value!;
                return;
            case "Match":
                if (value is null) return;
                link.Match = (RouteLinkMatch)value;
                return;
            case "KeepQuery":
                if (value is null) return;
                link.KeepQuery = (bool)value;
                return;
            default:
                ComponentParameters.Missing(instance, name);
                return;
        }
    }
}
