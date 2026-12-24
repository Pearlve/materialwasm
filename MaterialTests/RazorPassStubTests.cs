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

                foreach (var value in actual.EnumValues)
                {
                    if (!stub.EnumValues.ContainsKey(value.Key))
                        failures.Add(name + "." + value.Key + ": the real enum has this value and the stub does not");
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
