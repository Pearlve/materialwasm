using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;

// Reads the compiled Razor pass and writes the route and layout tables for the
// app. Arguments: <pass.dll> <output.cs> <rootNamespace>.
var arguments = args.SkipWhile(argument => argument != "--").Skip(1).ToList();
if (arguments.Count == 0) arguments = args.ToList();

if (arguments.Count < 3)
{
    Console.Error.WriteLine("Usage: MaterialRazorTables <pass.dll> <output.cs> <rootNamespace>");
    return 2;
}

var passPath = arguments[0];
var outputPath = arguments[1];
var rootNamespace = arguments[2];
var emitParameters = arguments.Count >= 4 && arguments[3] == "own";

using var stream = File.OpenRead(passPath);
using var pe = new PEReader(stream);
var reader = pe.GetMetadataReader();

var provider = new TypeNameProvider();
var routes = new List<Route>();
var routeOwners = new Dictionary<string, (string TypeName, string Template)>(StringComparer.Ordinal);
var layouts = new SortedSet<string>(StringComparer.Ordinal);
var knownTypes = new HashSet<string>(StringComparer.Ordinal);
foreach (var handle in reader.TypeDefinitions)
{
    knownTypes.Add(FullName(reader, reader.GetTypeDefinition(handle)));
}

foreach (var handle in reader.TypeDefinitions)
{
    var type = reader.GetTypeDefinition(handle);
    var typeName = FullName(reader, type);

    var routeTemplates = new List<string>();
    string? layoutName = null;
    var attributes = new List<CustomAttribute>();

    foreach (var attrHandle in type.GetCustomAttributes())
    {
        var attribute = reader.GetCustomAttribute(attrHandle);
        var attributeName = AttributeName(reader, attribute);
        if (attributeName == "Microsoft.AspNetCore.Components.RouteAttribute" ||
            attributeName == "Microsoft.AspNetCore.Components.LayoutAttribute")
        {
            attributes.Add(attribute);
        }
    }

    if (attributes.Count == 0) continue;

    foreach (var attribute in attributes)
    {
        var value = attribute.DecodeValue(provider);
        var attributeName = AttributeName(reader, attribute);
        if (value.FixedArguments.Length == 0) continue;
        var argument = value.FixedArguments[0].Value;

        if (attributeName == "Microsoft.AspNetCore.Components.RouteAttribute" && argument is string template)
            routeTemplates.Add(template);
        else if (attributeName == "Microsoft.AspNetCore.Components.LayoutAttribute" && argument is string layout)
            layoutName = CleanTypeName(layout);
    }

    if (layoutName is not null && !knownTypes.Contains(layoutName))
    {
        Console.Error.WriteLine("MaterialRazorTables: layout \"" + layoutName + "\" on " + typeName + " is not in the pass assembly.");
        return 1;
    }

    if (routeTemplates.Count == 0) continue;

    var stringParameters = StringParameterNames(reader, type, provider);
    foreach (var routeTemplate in routeTemplates)
    {
        if (!ParseTemplate(routeTemplate, out var templateParts, out var reason))
        {
            Console.Error.WriteLine("MaterialRazorTables: route template \"" + routeTemplate + "\" on " + typeName + " is not supported: " + reason + ". Use whole segments such as /orders/{id}.");
            return 1;
        }

        var routeKey = CanonicalTemplate(templateParts);
        if (routeOwners.TryGetValue(routeKey, out var owner))
        {
            var first = (Name: owner.TypeName, Template: owner.Template);
            var second = (Name: typeName, Template: routeTemplate);
            if (string.CompareOrdinal(first.Name, second.Name) > 0 ||
                (first.Name == second.Name && string.CompareOrdinal(first.Template, second.Template) > 0))
            {
                (first, second) = (second, first);
            }

            var samePage = string.Equals(first.Name, second.Name, StringComparison.Ordinal);
            var sameText = string.Equals(first.Template, second.Template, StringComparison.Ordinal);
            string conflict;
            if (samePage)
            {
                conflict = sameText
                    ? "route template \"" + first.Template + "\" is used more than once on " + first.Name
                    : "route templates \"" + first.Template + "\" and \"" + second.Template + "\" on " + first.Name + " are the same route";
            }
            else
            {
                conflict = sameText
                    ? "route template \"" + first.Template + "\" is used by both " + first.Name + " and " + second.Name
                    : "route template \"" + first.Template + "\" on " + first.Name + " and \"" + second.Template + "\" on " + second.Name + " are the same route";
            }

            Console.Error.WriteLine("MaterialRazorTables: " + conflict + ". Keep one page for each route template.");
            return 1;
        }

        routeOwners.Add(routeKey, (typeName, routeTemplate));

        var parameters = RouteParameters(templateParts);
        if (parameters.Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != parameters.Count)
        {
            Console.Error.WriteLine("MaterialRazorTables: route template \"" + routeTemplate + "\" on " + typeName + " names one parameter twice.");
            return 1;
        }

        var pageParameters = new List<string>();
        foreach (var parameter in parameters)
        {
            if (!TryParameterName(reader, type, parameter.Name, provider, out var propertyName, out var problem, parameter.Constraint))
            {
                var needed = parameter.Constraint.Length == 0 ? "string" : parameter.Constraint;
                Console.Error.WriteLine("MaterialRazorTables: route template \"" + routeTemplate + "\" on " + typeName + " needs a [Parameter] " + needed + " property for \"" + parameter.Name + "\": " + problem + ".");
                return 1;
            }

            pageParameters.Add(propertyName);
        }

        var queryParameters = new List<string>();
        foreach (var property in stringParameters)
        {
            if (!pageParameters.Contains(property, StringComparer.OrdinalIgnoreCase))
                queryParameters.Add(property);
        }

        routes.Add(new Route(typeName, routeTemplate, layoutName, parameters, pageParameters, queryParameters));
    }

    if (layoutName is not null) layouts.Add(layoutName);
}

Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

// The typed parameter setters of the component model this repository owns.
// Each component registers its setter in a static constructor, so the browser
// needs no reflection and an ahead-of-time build keeps only parameter setters.
var parameterPath = Path.Combine(Path.GetDirectoryName(outputPath)!, "MaterialParameters.g.cs");
if (emitParameters)
{
    var shapes = new ShapeProvider();
    var components = new List<ComponentSpec>();
    foreach (var handle in reader.TypeDefinitions)
    {
        var type = reader.GetTypeDefinition(handle);
        var fullName = FullName(reader, type);
        if (fullName == "MaterialWasm" || fullName.StartsWith("MaterialWasm.", StringComparison.Ordinal)) continue;
        if (!type.GetDeclaringType().IsNil) continue;
        if ((type.Attributes & TypeAttributes.Interface) != 0) continue;
        if (type.GetGenericParameters().Count > 0) continue;
        if (!DerivesFromComponent(reader, handle)) continue;

        var problem = string.Empty;
        var properties = ComponentProperties(reader, handle, shapes, provider, new HashSet<TypeDefinitionHandle>(), ref problem);
        if (problem.Length > 0)
        {
            Console.Error.WriteLine("MaterialRazorTables: " + problem);
            return 1;
        }

        var named = new List<ComponentProperty>();
        string? capture = null;
        foreach (var property in properties)
        {
            if (property.Capture) capture = property.Name;
            else named.Add(property);
        }

        if (named.Count == 0 && capture is null) continue;
        named.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));

        components.Add(new ComponentSpec(
            fullName,
            reader.GetString(type.Namespace),
            reader.GetString(type.Name),
            (type.Attributes & TypeAttributes.VisibilityMask) == TypeAttributes.Public,
            named,
            capture));
    }

    components.Sort((a, b) => string.CompareOrdinal(a.FullName, b.FullName));

    if (components.Count == 0)
    {
        if (File.Exists(parameterPath)) File.Delete(parameterPath);
    }
    else
    {
        var parameters = new StringBuilder();
        parameters.AppendLine("// <auto-generated/>");
        parameters.AppendLine("#pragma warning disable 1591");
        parameters.AppendLine("#nullable enable");

        foreach (var component in components)
        {
            if (component.Namespace.Length > 0)
            {
                parameters.AppendLine("namespace " + component.Namespace);
                parameters.AppendLine("{");
            }

            var indent = component.Namespace.Length > 0 ? "    " : string.Empty;
            parameters.AppendLine(indent + (component.Public ? "public" : "internal") + " partial class " + component.Name);
            parameters.AppendLine(indent + "{");
            parameters.AppendLine(indent + "    static " + component.Name + "()");
            parameters.AppendLine(indent + "    {");
            parameters.AppendLine(indent + "        global::Microsoft.AspNetCore.Components.ComponentSetter<global::" + component.FullName + ">.Set = __SetParameters;");
            parameters.AppendLine(indent + "    }");
            parameters.AppendLine();
            parameters.AppendLine(indent + "    private static void __SetParameters(global::Microsoft.AspNetCore.Components.ComponentBase instance, string name, object? value)");
            parameters.AppendLine(indent + "    {");
            parameters.AppendLine(indent + "        var component = (global::" + component.FullName + ")instance;");
            parameters.AppendLine(indent + "        switch (name)");
            parameters.AppendLine(indent + "        {");

            foreach (var property in component.Properties)
            {
                parameters.AppendLine(indent + "            case \"" + Escape(property.Name) + "\":");
                if (property.Type.Kind == ParameterKind.Value)
                {
                    parameters.AppendLine(indent + "                if (value is null) return;");
                    parameters.AppendLine(indent + "                component." + property.Name + " = (" + property.Type.Name + ")value!;");
                }
                else if (property.Type.Kind == ParameterKind.NullableValue)
                {
                    parameters.AppendLine(indent + "                component." + property.Name + " = (" + property.Type.Name + ")value;");
                }
                else
                {
                    parameters.AppendLine(indent + "                component." + property.Name + " = (" + property.Type.Name + ")value!;");
                }

                parameters.AppendLine(indent + "                return;");
            }

            parameters.AppendLine(indent + "            default:");
            if (component.Capture is not null)
            {
                parameters.AppendLine(indent + "                global::Microsoft.AspNetCore.Components.ComponentParameters.Capture(component, component." + component.Capture + ", name, value, static (c, v) => c." + component.Capture + " = v);");
            }
            else
            {
                parameters.AppendLine(indent + "                global::Microsoft.AspNetCore.Components.ComponentParameters.Missing(instance, name);");
            }

            parameters.AppendLine(indent + "                return;");
            parameters.AppendLine(indent + "        }");
            parameters.AppendLine(indent + "    }");
            parameters.AppendLine(indent + "}");
            if (component.Namespace.Length > 0) parameters.AppendLine("}");
            parameters.AppendLine();
        }

        File.WriteAllText(parameterPath, parameters.ToString());
    }
}
else if (File.Exists(parameterPath))
{
    File.Delete(parameterPath);
}

if (routes.Count == 0 && layouts.Count == 0)
{
    if (File.Exists(outputPath)) File.Delete(outputPath);
    return 0;
}

var text = new StringBuilder();
text.AppendLine("// <auto-generated/>");
text.AppendLine("#pragma warning disable 1591");
text.AppendLine("#nullable enable");
text.AppendLine("namespace " + rootNamespace);
text.AppendLine("{");
text.AppendLine("    /// <summary>The generated route table of the app.</summary>");
text.AppendLine("    internal static class MaterialRouteTable");
text.AppendLine("    {");
text.AppendLine("        public static readonly global::MaterialWasm.RouteEntry[] All = new global::MaterialWasm.RouteEntry[]");
text.AppendLine("        {");

foreach (var route in routes)
{
    var layout = route.Layout is null ? "null" : "\"" + Escape(route.Layout) + "\"";
    text.AppendLine("            new global::MaterialWasm.RouteEntry(\"" + Escape(route.Template) + "\", " + layout + ", values => builder =>");
    text.AppendLine("            {");
    text.AppendLine("                builder.OpenComponent<global::" + route.TypeName + ">(0);");
    var keyText = new StringBuilder("\"" + Escape(route.Template) + "\"");
    for (var i = 0; i < route.Parameters.Count; i++)
    {
        var local = "key" + (i + 1);
        keyText.Append(" + \"|\" + (values.TryGetValue(\"" + Escape(route.Parameters[i].Name) + "\", out var " + local + ") ? " + local + " : string.Empty)");
    }
    text.AppendLine("                builder.SetKey(" + keyText + ");");
    var sequence = 1;
    for (var i = 0; i < route.Parameters.Count; i++)
    {
        var parameter = route.Parameters[i];
        var key = parameter.Name;
        var property = route.PageParameters[i];
        if (parameter.Optional)
        {
            var local = "route" + sequence;
            text.AppendLine("                if (values.TryGetValue(\"" + Escape(key) + "\", out var " + local + ")) builder.AddComponentParameter(" + sequence++ + ", \"" + Escape(property) + "\", " + local + ");");
        }
        else
        {
            text.AppendLine("                builder.AddComponentParameter(" + sequence++ + ", \"" + Escape(property) + "\", values[\"" + Escape(key) + "\"]);");
        }
    }
    foreach (var property in route.QueryParameters)
    {
        var local = "query" + sequence;
        text.AppendLine("                builder.AddComponentParameter(" + sequence++ + ", \"" + Escape(property) + "\", values.TryGetValue(\"" + Escape(property) + "\", out var " + local + ") ? " + local + " : string.Empty);");
    }
    text.AppendLine("                builder.CloseComponent();");
    text.AppendLine("            }),");
}

text.AppendLine("        };");
text.AppendLine("    }");
text.AppendLine();
text.AppendLine("    /// <summary>The generated layout table of the app.</summary>");
text.AppendLine("    internal static class MaterialLayoutTable");
text.AppendLine("    {");
text.AppendLine("        public static global::Microsoft.AspNetCore.Components.RenderFragment Wrap(string? name, global::Microsoft.AspNetCore.Components.RenderFragment body)");
text.AppendLine("        {");
text.AppendLine("            switch (name)");
text.AppendLine("            {");
foreach (var layout in layouts)
{
    text.AppendLine("                case \"" + Escape(layout) + "\":");
    text.AppendLine("                    return builder =>");
    text.AppendLine("                    {");
    text.AppendLine("                        builder.OpenComponent<global::" + layout + ">(0);");
    text.AppendLine("                        builder.AddComponentParameter(1, \"Body\", body);");
    text.AppendLine("                        builder.CloseComponent();");
    text.AppendLine("                    };");
}
text.AppendLine("                default:");
text.AppendLine("                    return body;");
text.AppendLine("            }");
text.AppendLine("        }");
text.AppendLine("    }");
text.AppendLine("}");
File.WriteAllText(outputPath, text.ToString());
return 0;

static string FullName(MetadataReader reader, TypeDefinition type)
{
    var name = reader.GetString(type.Name);
    var declaring = type.GetDeclaringType();
    if (!declaring.IsNil) return FullName(reader, reader.GetTypeDefinition(declaring)) + "." + name;

    var ns = reader.GetString(type.Namespace);
    return ns.Length == 0 ? name : ns + "." + name;
}

static string TypeName(MetadataReader reader, EntityHandle handle)
{
    switch (handle.Kind)
    {
        case HandleKind.TypeReference:
        {
            var reference = reader.GetTypeReference((TypeReferenceHandle)handle);
            var ns = reader.GetString(reference.Namespace);
            var name = reader.GetString(reference.Name);
            return ns.Length == 0 ? name : ns + "." + name;
        }
        case HandleKind.TypeDefinition:
            return FullName(reader, reader.GetTypeDefinition((TypeDefinitionHandle)handle));
        default:
            return string.Empty;
    }
}

static string AttributeName(MetadataReader reader, CustomAttribute attribute)
{
    var ctor = attribute.Constructor;
    if (ctor.Kind == HandleKind.MemberReference)
    {
        var member = reader.GetMemberReference((MemberReferenceHandle)ctor);
        return TypeName(reader, member.Parent);
    }

    if (ctor.Kind == HandleKind.MethodDefinition)
    {
        var method = reader.GetMethodDefinition((MethodDefinitionHandle)ctor);
        return FullName(reader, reader.GetTypeDefinition(method.GetDeclaringType()));
    }

    return string.Empty;
}

static string CleanTypeName(string name)
{
    var comma = name.IndexOf(',');
    if (comma >= 0) name = name.Substring(0, comma);
    return name.Trim().Replace('+', '.');
}

// Two templates are the same route when their literals, constraints and
// optional or catch-all positions match. Parameter names do not change a route.
static string CanonicalTemplate(List<TemplatePart> parts)
{
    var text = new StringBuilder();
    foreach (var part in parts)
    {
        text.Append('/');
        if (part.CatchAll) text.Append("*");
        else if (part.Name is not null) text.Append('{').Append(part.Constraint).Append(part.Optional ? "?" : string.Empty).Append('}');
        else text.Append('=').Append(part.Literal.ToUpperInvariant());
    }

    return text.ToString();
}

static bool ParseTemplate(string template, out List<TemplatePart> parts, out string reason)
{
    parts = new List<TemplatePart>();
    reason = string.Empty;

    // The Router trims the template, drops the trailing slashes and skips the
    // one leading slash. An empty segment in the middle is not a route.
    var text = template.Trim();
    if (text.Length == 0 || text[0] != '/') text = "/" + text;
    while (text.Length > 1 && text.EndsWith("/", StringComparison.Ordinal)) text = text.Substring(0, text.Length - 1);
    var segments = text.Length == 1 ? Array.Empty<string>() : text.Substring(1).Split('/');
    var optionalSeen = false;

    for (var index = 0; index < segments.Length; index++)
    {
        var part = segments[index];
        if (part.Length == 0)
        {
            reason = "a segment is empty";
            return false;
        }

        if (part[0] != '{' && part[^1] != '}')
        {
            if (part.IndexOf('{') >= 0 || part.IndexOf('}') >= 0)
            {
                reason = "braces must hold one whole segment";
                return false;
            }

            if (optionalSeen)
            {
                reason = "an optional segment must come after every required segment";
                return false;
            }

            parts.Add(new TemplatePart(part, null, string.Empty, false, false));
            continue;
        }

        if (part[0] != '{' || part[^1] != '}' || part.Length < 3 || part.IndexOf('{', 1) >= 0 || part.IndexOf('}') != part.Length - 1)
        {
            reason = "braces must hold one whole segment";
            return false;
        }

        var body = part.Substring(1, part.Length - 2).Trim();
        if (body.Length == 0)
        {
            reason = "a parameter needs a name";
            return false;
        }

        var catchAll = body[0] == '*';
        if (catchAll) body = body.Substring(1).Trim();

        var optional = body.EndsWith("?", StringComparison.Ordinal);
        if (optional) body = body.Substring(0, body.Length - 1).Trim();
        if (catchAll && optional)
        {
            reason = "a catch-all segment cannot be optional";
            return false;
        }

        var colon = body.IndexOf(':');
        var name = colon < 0 ? body : body.Substring(0, colon).Trim();
        var constraint = colon < 0 ? string.Empty : body.Substring(colon + 1).Trim();
        if (constraint.IndexOf(':') >= 0)
        {
            reason = "a parameter takes one constraint";
            return false;
        }

        if (name.Length == 0)
        {
            reason = "a parameter needs a name";
            return false;
        }

        foreach (var c in name)
        {
            if (!char.IsLetterOrDigit(c) && c != '_')
            {
                reason = "a parameter name holds letters, digits and _ only";
                return false;
            }
        }

        if (!IsConstraint(constraint))
        {
            reason = "the constraint \"" + constraint + "\" is not supported";
            return false;
        }

        if (catchAll)
        {
            if (constraint.Length > 0)
            {
                reason = "a catch-all segment cannot have a constraint";
                return false;
            }

            if (optionalSeen)
            {
                reason = "an optional segment must come after every required segment";
                return false;
            }

            if (index != segments.Length - 1)
            {
                reason = "a catch-all segment must be last";
                return false;
            }

            parts.Add(new TemplatePart(string.Empty, name, string.Empty, false, true));
            continue;
        }

        if (optional) optionalSeen = true;
        else if (optionalSeen)
        {
            reason = "an optional segment must come after every required segment";
            return false;
        }

        parts.Add(new TemplatePart(string.Empty, name, constraint, optional, false));
    }

    return true;
}

static bool IsConstraint(string constraint) =>
    constraint.Length == 0 || constraint == "int" || constraint == "long" || constraint == "bool" ||
    constraint == "double" || constraint == "decimal" || constraint == "guid";

static List<RouteParameter> RouteParameters(List<TemplatePart> parts)
{
    var parameters = new List<RouteParameter>();
    foreach (var part in parts)
    {
        if (part.Name is not null)
            parameters.Add(new RouteParameter(part.Name, part.Constraint, part.Optional, part.CatchAll));
    }

    return parameters;
}

static List<string> StringParameterNames(MetadataReader reader, TypeDefinition type, TypeNameProvider provider)
{
    var names = new List<string>();
    foreach (var handle in type.GetProperties())
    {
        var name = reader.GetString(reader.GetPropertyDefinition(handle).Name);
        if (TryParameterName(reader, type, name, provider, out var propertyName, out _))
            names.Add(propertyName);
    }

    return names;
}

static bool TryParameterName(MetadataReader reader, TypeDefinition type, string routeName, TypeNameProvider provider, out string propertyName, out string problem, string constraint = "")
{
    propertyName = string.Empty;
    problem = string.Empty;

    var matched = default(PropertyDefinition);
    var matches = 0;
    foreach (var handle in type.GetProperties())
    {
        var property = reader.GetPropertyDefinition(handle);
        var name = reader.GetString(property.Name);
        if (!string.Equals(name, routeName, StringComparison.OrdinalIgnoreCase)) continue;

        matched = property;
        matches++;
    }

    if (matches == 0)
    {
        problem = "the page has no property with that name";
        return false;
    }

    if (matches > 1)
    {
        problem = "the page has more than one property with that name";
        return false;
    }

    var hasParameter = false;
    foreach (var attrHandle in matched.GetCustomAttributes())
    {
        var attribute = reader.GetCustomAttribute(attrHandle);
        if (AttributeName(reader, attribute) == "Microsoft.AspNetCore.Components.ParameterAttribute")
        {
            hasParameter = true;
            break;
        }
    }

    if (!hasParameter)
    {
        problem = "the property needs the [Parameter] attribute";
        return false;
    }

    string typeName;
    try
    {
        typeName = matched.DecodeSignature(provider, null).ReturnType;
    }
    catch (BadImageFormatException)
    {
        problem = "the type of the property cannot be read";
        return false;
    }

    var accepted = constraint switch
    {
        "" => typeName == "String" || typeName == "System.String",
        "int" => MatchesType(typeName, "Int32", "System.Int32"),
        "long" => MatchesType(typeName, "Int64", "System.Int64"),
        "bool" => MatchesType(typeName, "Boolean", "System.Boolean"),
        "double" => MatchesType(typeName, "Double", "System.Double"),
        "decimal" => MatchesType(typeName, "Decimal", "System.Decimal"),
        "guid" => MatchesType(typeName, "Guid", "System.Guid"),
        _ => false
    };

    if (!accepted)
    {
        var expected = constraint.Length == 0 ? "a string" : constraint;
        problem = "the property must be " + expected + ", not " + typeName;
        return false;
    }

    var accessors = matched.GetAccessors();
    if (accessors.Setter.IsNil)
    {
        problem = "the property needs a setter";
        return false;
    }

    var setter = reader.GetMethodDefinition(accessors.Setter);
    if ((setter.Attributes & MethodAttributes.MemberAccessMask) != MethodAttributes.Public)
    {
        problem = "the setter must be public";
        return false;
    }

    if ((setter.Attributes & MethodAttributes.Static) != 0)
    {
        problem = "the property must not be static";
        return false;
    }

    propertyName = reader.GetString(matched.Name);
    return true;
}

static bool MatchesType(string typeName, string primitive, string systemName)
{
    if (typeName == primitive || typeName == systemName) return true;
    return typeName == "System.Nullable`1<" + primitive + ">" ||
           typeName == "System.Nullable`1<" + systemName + ">" ||
           typeName == "Nullable`1<" + primitive + ">";
}

static string Escape(string text) => text.Replace("\\", "\\\\").Replace("\"", "\\\"");

// True when the type gets its base from the component model, directly or through
// a layout or another component in the same pass assembly.
static bool DerivesFromComponent(MetadataReader reader, TypeDefinitionHandle handle)
{
    var visited = new HashSet<TypeDefinitionHandle>();
    var current = handle;
    while (!current.IsNil && visited.Add(current))
    {
        var type = reader.GetTypeDefinition(current);
        var baseHandle = type.BaseType;
        if (baseHandle.IsNil) return false;
        if (baseHandle.Kind == HandleKind.TypeDefinition)
        {
            current = (TypeDefinitionHandle)baseHandle;
            continue;
        }

        if (baseHandle.Kind == HandleKind.TypeReference)
        {
            var name = ReferenceName(reader, (TypeReferenceHandle)baseHandle);
            return name == "Microsoft.AspNetCore.Components.ComponentBase" ||
                   name == "Microsoft.AspNetCore.Components.LayoutComponentBase";
        }

        return false;
    }

    return false;
}

static List<ComponentProperty> ComponentProperties(
    MetadataReader reader,
    TypeDefinitionHandle handle,
    ShapeProvider shapes,
    TypeNameProvider names,
    HashSet<TypeDefinitionHandle> seen,
    ref string problem)
{
    var list = new List<ComponentProperty>();
    var type = reader.GetTypeDefinition(handle);
    var baseHandle = type.BaseType;
    if (!baseHandle.IsNil)
    {
        if (baseHandle.Kind == HandleKind.TypeDefinition)
        {
            var parent = (TypeDefinitionHandle)baseHandle;
            if (seen.Add(parent))
            {
                var inherited = ComponentProperties(reader, parent, shapes, names, seen, ref problem);
                if (problem.Length > 0) return list;
                list.AddRange(inherited);
            }
        }
        else if (baseHandle.Kind == HandleKind.TypeReference)
        {
            var baseName = ReferenceName(reader, (TypeReferenceHandle)baseHandle);
            if (baseName == "Microsoft.AspNetCore.Components.LayoutComponentBase")
            {
                list.Add(new ComponentProperty(
                    "Body",
                    new ParameterShape("global::Microsoft.AspNetCore.Components.RenderFragment", ParameterKind.Reference),
                    false));
            }
        }
    }

    foreach (var propertyHandle in type.GetProperties())
    {
        var property = reader.GetPropertyDefinition(propertyHandle);
        if (!IsParameter(reader, property, names, out var capture)) continue;

        var accessors = property.GetAccessors();
        if (accessors.Setter.IsNil) continue;
        var setter = reader.GetMethodDefinition(accessors.Setter);
        if ((setter.Attributes & MethodAttributes.MemberAccessMask) != MethodAttributes.Public) continue;
        if ((setter.Attributes & MethodAttributes.Static) != 0) continue;

        var propertyName = reader.GetString(property.Name);
        ParameterShape shape;
        try
        {
            shape = property.DecodeSignature(shapes, null).ReturnType;
        }
        catch (Exception error) when (error is BadImageFormatException || error is InvalidOperationException)
        {
            problem = "cannot read the type of parameter \"" + propertyName + "\" on " + FullName(reader, type) + ".";
            return list;
        }

        var index = list.FindIndex(item => item.Name == propertyName);
        var entry = new ComponentProperty(propertyName, shape, capture);
        if (index >= 0) list[index] = entry;
        else list.Add(entry);
    }

    return list;
}

static bool IsParameter(MetadataReader reader, PropertyDefinition property, TypeNameProvider names, out bool capture)
{
    capture = false;
    foreach (var handle in property.GetCustomAttributes())
    {
        var attribute = reader.GetCustomAttribute(handle);
        if (AttributeName(reader, attribute) != "Microsoft.AspNetCore.Components.ParameterAttribute") continue;

        try
        {
            var value = attribute.DecodeValue(names);
            foreach (var argument in value.NamedArguments)
            {
                if (argument.Name == "CaptureUnmatchedValues" && argument.Value is bool flag) capture = flag;
            }
        }
        catch (BadImageFormatException)
        {
        }

        return true;
    }

    return false;
}

static string ReferenceName(MetadataReader reader, TypeReferenceHandle handle)
{
    var reference = reader.GetTypeReference(handle);
    var name = reader.GetString(reference.Name);
    var scope = reference.ResolutionScope;
    if (scope.Kind == HandleKind.TypeReference)
        return ReferenceName(reader, (TypeReferenceHandle)scope) + "." + name;

    var ns = reader.GetString(reference.Namespace);
    return ns.Length == 0 ? name : ns + "." + name;
}

sealed class TypeNameProvider : ICustomAttributeTypeProvider<string>, ISignatureTypeProvider<string, object?>
{
    public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode.ToString();

    public string GetSystemType() => "System.Type";

    public string GetSZArrayType(string elementType) => elementType + "[]";

    public string GetArrayType(string elementType, ArrayShape shape) => elementType + "[,]";

    public string GetByReferenceType(string elementType) => elementType + "&";

    public string GetFunctionPointerType(MethodSignature<string> signature) => "function pointer";

    public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments) =>
        genericType + "<" + string.Join(",", typeArguments) + ">";

    public string GetGenericMethodParameter(object? genericContext, int index) => "!!" + index;

    public string GetGenericTypeParameter(object? genericContext, int index) => "!" + index;

    public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType;

    public string GetPinnedType(string elementType) => elementType;

    public string GetPointerType(string elementType) => elementType + "*";

    public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind)
    {
        var type = reader.GetTypeDefinition(handle);
        var ns = reader.GetString(type.Namespace);
        var name = reader.GetString(type.Name);
        return ns.Length == 0 ? name : ns + "." + name;
    }

    public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind)
    {
        var type = reader.GetTypeReference(handle);
        var ns = reader.GetString(type.Namespace);
        var name = reader.GetString(type.Name);
        return ns.Length == 0 ? name : ns + "." + name;
    }

    public string GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind)
    {
        return "type specification";
    }

    public string GetTypeFromSerializedName(string name) => name;

    public PrimitiveTypeCode GetUnderlyingEnumType(string type) => PrimitiveTypeCode.Int32;

    public bool IsSystemType(string type) => type == "System.Type";
}

sealed record Route(
    string TypeName,
    string Template,
    string? Layout,
    List<RouteParameter> Parameters,
    List<string> PageParameters,
    List<string> QueryParameters);

sealed record RouteParameter(string Name, string Constraint, bool Optional, bool CatchAll);

sealed record TemplatePart(string Literal, string? Name, string Constraint, bool Optional, bool CatchAll);

enum ParameterKind
{
    Reference,
    Value,
    NullableValue,
}

sealed record ParameterShape(string Name, ParameterKind Kind);

sealed record ComponentProperty(string Name, ParameterShape Type, bool Capture);

sealed record ComponentSpec(
    string FullName,
    string Namespace,
    string Name,
    bool Public,
    List<ComponentProperty> Properties,
    string? Capture);

sealed class ShapeProvider : ISignatureTypeProvider<ParameterShape, object?>
{
    private static readonly HashSet<string> KnownValues = new(StringComparer.Ordinal)
    {
        "System.DateTime",
        "System.DateTimeOffset",
        "System.TimeSpan",
        "System.Guid",
        "System.Decimal",
        "System.DateOnly",
        "System.TimeOnly",
        "System.Half",
        "System.IntPtr",
        "System.UIntPtr",
        "System.ValueTuple`1",
        "System.ValueTuple`2",
        "System.ValueTuple`3",
        "System.ValueTuple`4",
        "System.ValueTuple`5",
        "System.ValueTuple`6",
        "System.ValueTuple`7",
        "System.ValueTuple`8",
        "Microsoft.AspNetCore.Components.EventCallback",
        "Microsoft.AspNetCore.Components.EventCallback`1",
        "Microsoft.AspNetCore.Components.MarkupString",
        "Microsoft.AspNetCore.Components.ElementReference",
    };

    private readonly Dictionary<TypeDefinitionHandle, bool> _values = new();

    public ParameterShape GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode switch
    {
        PrimitiveTypeCode.Boolean => new("global::System.Boolean", ParameterKind.Value),
        PrimitiveTypeCode.Byte => new("global::System.Byte", ParameterKind.Value),
        PrimitiveTypeCode.SByte => new("global::System.SByte", ParameterKind.Value),
        PrimitiveTypeCode.Char => new("global::System.Char", ParameterKind.Value),
        PrimitiveTypeCode.Int16 => new("global::System.Int16", ParameterKind.Value),
        PrimitiveTypeCode.UInt16 => new("global::System.UInt16", ParameterKind.Value),
        PrimitiveTypeCode.Int32 => new("global::System.Int32", ParameterKind.Value),
        PrimitiveTypeCode.UInt32 => new("global::System.UInt32", ParameterKind.Value),
        PrimitiveTypeCode.Int64 => new("global::System.Int64", ParameterKind.Value),
        PrimitiveTypeCode.UInt64 => new("global::System.UInt64", ParameterKind.Value),
        PrimitiveTypeCode.Single => new("global::System.Single", ParameterKind.Value),
        PrimitiveTypeCode.Double => new("global::System.Double", ParameterKind.Value),
        PrimitiveTypeCode.IntPtr => new("global::System.IntPtr", ParameterKind.Value),
        PrimitiveTypeCode.UIntPtr => new("global::System.UIntPtr", ParameterKind.Value),
        PrimitiveTypeCode.String => new("global::System.String", ParameterKind.Reference),
        PrimitiveTypeCode.Object => new("global::System.Object", ParameterKind.Reference),
        _ => new("global::System.Object", ParameterKind.Reference),
    };

    public ParameterShape GetSystemType() => new("global::System.Type", ParameterKind.Reference);

    public ParameterShape GetSZArrayType(ParameterShape elementType) =>
        new(elementType.Name + "[]", ParameterKind.Reference);

    public ParameterShape GetArrayType(ParameterShape elementType, ArrayShape shape) =>
        new(elementType.Name + "[,]", ParameterKind.Reference);

    public ParameterShape GetByReferenceType(ParameterShape elementType) =>
        new(elementType.Name + "&", ParameterKind.Reference);

    public ParameterShape GetFunctionPointerType(MethodSignature<ParameterShape> signature) =>
        new("global::System.IntPtr", ParameterKind.Value);

    public ParameterShape GetGenericInstantiation(ParameterShape genericType, ImmutableArray<ParameterShape> typeArguments)
    {
        if (genericType.Name == "global::System.Nullable" && typeArguments.Length == 1)
            return new ParameterShape(genericType.Name + "<" + typeArguments[0].Name + ">", ParameterKind.NullableValue);

        var arguments = new string[typeArguments.Length];
        for (var i = 0; i < typeArguments.Length; i++) arguments[i] = typeArguments[i].Name;
        return new ParameterShape(genericType.Name + "<" + string.Join(",", arguments) + ">", genericType.Kind);
    }

    public ParameterShape GetGenericMethodParameter(object? genericContext, int index) =>
        new("global::System.Object", ParameterKind.Reference);

    public ParameterShape GetGenericTypeParameter(object? genericContext, int index) =>
        new("global::System.Object", ParameterKind.Reference);

    public ParameterShape GetModifiedType(ParameterShape modifier, ParameterShape unmodifiedType, bool isRequired) =>
        unmodifiedType;

    public ParameterShape GetPinnedType(ParameterShape elementType) => elementType;

    public ParameterShape GetPointerType(ParameterShape elementType) =>
        new(elementType.Name + "*", ParameterKind.Value);

    public ParameterShape GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind)
    {
        var name = CSharpName(DefinitionName(reader, handle));
        var kind = IsValueType(reader, handle) ? ParameterKind.Value : ParameterKind.Reference;
        return new ParameterShape(name, kind);
    }

    public ParameterShape GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind)
    {
        var raw = ReferenceName(reader, handle);
        var kind = KnownValues.Contains(raw) ? ParameterKind.Value : ParameterKind.Reference;
        return new ParameterShape(CSharpName(raw), kind);
    }

    public ParameterShape GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind) =>
        new("global::System.Object", ParameterKind.Reference);

    public ParameterShape GetTypeFromSerializedName(string name) =>
        new(CSharpName(name), ParameterKind.Reference);

    public PrimitiveTypeCode GetUnderlyingEnumType(ParameterShape type) => PrimitiveTypeCode.Int32;

    public bool IsSystemType(ParameterShape type) => type.Name == "global::System.Type";

    private bool IsValueType(MetadataReader reader, TypeDefinitionHandle handle)
    {
        if (_values.TryGetValue(handle, out var known)) return known;
        _values[handle] = false;

        var type = reader.GetTypeDefinition(handle);
        var baseHandle = type.BaseType;
        var value = false;
        if (!baseHandle.IsNil)
        {
            if (baseHandle.Kind == HandleKind.TypeDefinition)
            {
                value = IsValueType(reader, (TypeDefinitionHandle)baseHandle);
            }
            else if (baseHandle.Kind == HandleKind.TypeReference)
            {
                var name = ReferenceName(reader, (TypeReferenceHandle)baseHandle);
                value = name == "System.ValueType" || name == "System.Enum";
            }
        }

        _values[handle] = value;
        return value;
    }

    private static string ReferenceName(MetadataReader reader, TypeReferenceHandle handle)
    {
        var reference = reader.GetTypeReference(handle);
        var name = reader.GetString(reference.Name);
        var scope = reference.ResolutionScope;
        if (scope.Kind == HandleKind.TypeReference)
            return ReferenceName(reader, (TypeReferenceHandle)scope) + "." + name;

        var ns = reader.GetString(reference.Namespace);
        return ns.Length == 0 ? name : ns + "." + name;
    }

    private static string DefinitionName(MetadataReader reader, TypeDefinitionHandle handle)
    {
        var type = reader.GetTypeDefinition(handle);
        var name = reader.GetString(type.Name);
        var declaring = type.GetDeclaringType();
        if (!declaring.IsNil) return DefinitionName(reader, declaring) + "." + name;

        var ns = reader.GetString(type.Namespace);
        return ns.Length == 0 ? name : ns + "." + name;
    }

    private static string CSharpName(string metadataName)
    {
        var parts = metadataName.Split('.');
        for (var i = 0; i < parts.Length; i++)
        {
            var tick = parts[i].IndexOf('`');
            if (tick >= 0) parts[i] = parts[i].Substring(0, tick);
        }

        return "global::" + string.Join(".", parts);
    }
}
