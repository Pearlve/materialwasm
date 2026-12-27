using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace MaterialTests;

/// <summary>
/// A page can name a control that lives in a DLL. The app sets MaterialRazorRefs
/// to a copy of that DLL built with the real ASP.NET Core types, and a plain
/// dotnet build makes the page C# without a script or an edit of the pass.
/// </summary>
public sealed class DllPathTests
{
    [Fact]
    public void APageNamesAControlFromADll()
    {
        var root = Path.Combine(Path.GetTempPath(), "material-dll-" + Guid.NewGuid().ToString("N"));
        var controls = Path.Combine(root, "Controls");
        var app = Path.Combine(root, "App");
        Directory.CreateDirectory(controls);
        Directory.CreateDirectory(app);

        try
        {
            // The types the app has at run time. The test compiles the library
            // sources itself, so the DLLs come from a build of the base package.
            var baseProject = RepoFile("MaterialAOTWasm.Base", "MaterialAOTWasm.Base.csproj");
            var repoRoot = Path.GetDirectoryName(Path.GetDirectoryName(baseProject))!;
            var baseBuilt = Run(repoRoot, "build", baseProject, "-c", "Release");
            Assert.True(baseBuilt.Code == 0, "The base build failed:\n" + baseBuilt.Output);

            var baseDll = Path.Combine(repoRoot, "MaterialAOTWasm.Base", "bin", "Release", "net10.0", "MaterialAOTWasm.Base.dll");
            var webDll = Path.Combine(Path.GetDirectoryName(baseDll)!, "Microsoft.AspNetCore.Components.Web.dll");
            Assert.True(File.Exists(baseDll), "The base package is missing: " + baseDll);

            var targets = RepoFile("MaterialAOTWasm", "buildTransitive", "MaterialAOTWasm.Razor.targets");

            File.WriteAllText(Path.Combine(controls, "Directory.Build.props"), """
                <Project>
                  <PropertyGroup>
                    <BaseIntermediateOutputPath Condition="'$(RealBlazor)' == 'true'">obj/real/</BaseIntermediateOutputPath>
                    <BaseIntermediateOutputPath Condition="'$(RealBlazor)' != 'true'">obj/shim/</BaseIntermediateOutputPath>
                  </PropertyGroup>
                </Project>
                """);

            File.WriteAllText(Path.Combine(controls, "Controls.csproj"), $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>net10.0</TargetFramework>
                    <Nullable>enable</Nullable>
                    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
                    <AssemblyName Condition="'$(RealBlazor)' == 'true'">Controls.Real</AssemblyName>
                    <AssemblyName Condition="'$(RealBlazor)' != 'true'">Controls</AssemblyName>
                    <AppendTargetFrameworkToOutputPath>false</AppendTargetFrameworkToOutputPath>
                    <OutputPath Condition="'$(RealBlazor)' == 'true'">bin/real/</OutputPath>
                    <OutputPath Condition="'$(RealBlazor)' != 'true'">bin/shim/</OutputPath>
                  </PropertyGroup>
                  <ItemGroup>
                    <Compile Include="Toggle.cs" />
                  </ItemGroup>
                  <ItemGroup Condition="'$(RealBlazor)' == 'true'">
                    <FrameworkReference Include="Microsoft.AspNetCore.App" />
                  </ItemGroup>
                  <ItemGroup Condition="'$(RealBlazor)' != 'true'">
                    <Reference Include="MaterialAOTWasm.Base"><HintPath>{baseDll}</HintPath></Reference>
                    <Reference Include="Microsoft.AspNetCore.Components.Web"><HintPath>{webDll}</HintPath></Reference>
                  </ItemGroup>
                </Project>
                """);

            File.WriteAllText(Path.Combine(controls, "Toggle.cs"), """
                using Microsoft.AspNetCore.Components;
                using Microsoft.AspNetCore.Components.Rendering;

                namespace Controls;

                public class Toggle : ComponentBase
                {
                    [Parameter] public string Label { get; set; } = string.Empty;

                    protected override void BuildRenderTree(RenderTreeBuilder builder)
                    {
                        builder.OpenElement(0, "button");
                        builder.AddAttribute(1, "class", "md-button");
                        builder.AddContent(2, Label);
                        builder.CloseElement();
                    }
                }
                """);

            File.WriteAllText(Path.Combine(app, "Home.razor"), """
                @using Controls

                <div class="md-page">
                    <Toggle Label="from the DLL" />
                    @if (mode == MaterialWasm.ThemeMode.Dark)
                    {
                        <span>dark</span>
                    }
                </div>

                @code {
                    private MaterialWasm.ThemeMode mode = MaterialWasm.ThemeMode.Light;
                }
                """);

            File.WriteAllText(Path.Combine(app, "RefApp.csproj"), $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>net10.0</TargetFramework>
                    <OutputType>Library</OutputType>
                    <AssemblyName>RefApp</AssemblyName>
                    <RootNamespace>RefApp</RootNamespace>
                    <EnableDefaultRazorComponentItems>false</EnableDefaultRazorComponentItems>
                    <MaterialRazorRefs>{Path.Combine(controls, "bin", "real", "Controls.Real.dll")}</MaterialRazorRefs>
                  </PropertyGroup>
                  <ItemGroup>
                    <Reference Include="MaterialAOTWasm.Base"><HintPath>{baseDll}</HintPath></Reference>
                    <Reference Include="Microsoft.AspNetCore.Components.Web"><HintPath>{webDll}</HintPath></Reference>
                    <Reference Include="Controls"><HintPath>{Path.Combine(controls, "bin", "shim", "Controls.dll")}</HintPath></Reference>
                  </ItemGroup>
                  <Import Project="{targets}" />
                </Project>
                """);

            // The control DLL, twice: the real types the pass reads, and the
            // types the app has.
            var real = Run(controls, "build", "Controls.csproj", "-c", "Release", "-p:RealBlazor=true");
            Assert.True(real.Code == 0, "The real-types build failed:\n" + real.Output);

            var shim = Run(controls, "build", "Controls.csproj", "-c", "Release");
            Assert.True(shim.Code == 0, "The app-types build failed:\n" + shim.Output);

            // The app: a plain build. The pass reads the page and the DLL, and it
            // makes the C# the app compiles.
            var built = Run(app, "build", "RefApp.csproj", "-c", "Release");
            Assert.True(built.Code == 0, "The app build failed:\n" + built.Output);
            Assert.DoesNotContain("CS0436", built.Output);

            var generated = Directory.GetFiles(app, "Home_razor.g.cs", SearchOption.AllDirectories);
            Assert.NotEmpty(generated);

            var text = File.ReadAllText(generated[0]);
            Assert.Contains("Controls.Toggle", text);

            // The DLL carries no stub type, so the pass keeps every stub file.
            var stubsProps = Path.Combine(app, "obj", "material-razor", "pass", "Stubs.props");
            Assert.True(File.Exists(stubsProps), "The pass wrote no Stubs.props: " + stubsProps);
            Assert.DoesNotContain("Compile Remove", File.ReadAllText(stubsProps));
        }
        finally
        {
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    [Fact]
    public void ARefDllWithStubsNeedsNoFlag()
    {
        // The reference DLL declares the pass stub types, as
        // MaterialRazorControls.Real.dll does. The pass must see them by itself
        // and compile no stub file of its own, without a property value.
        var root = Path.Combine(Path.GetTempPath(), "material-dll-stubs-" + Guid.NewGuid().ToString("N"));
        var controls = Path.Combine(root, "Controls");
        var app = Path.Combine(root, "App");
        Directory.CreateDirectory(controls);
        Directory.CreateDirectory(app);

        try
        {
            var baseProject = RepoFile("MaterialAOTWasm.Base", "MaterialAOTWasm.Base.csproj");
            var repoRoot = Path.GetDirectoryName(Path.GetDirectoryName(baseProject))!;
            var baseBuilt = Run(repoRoot, "build", baseProject, "-c", "Release");
            Assert.True(baseBuilt.Code == 0, "The base build failed:\n" + baseBuilt.Output);

            var baseDll = Path.Combine(repoRoot, "MaterialAOTWasm.Base", "bin", "Release", "net10.0", "MaterialAOTWasm.Base.dll");
            var webDll = Path.Combine(Path.GetDirectoryName(baseDll)!, "Microsoft.AspNetCore.Components.Web.dll");
            Assert.True(File.Exists(baseDll), "The base package is missing: " + baseDll);

            var targets = RepoFile("MaterialAOTWasm", "buildTransitive", "MaterialAOTWasm.Razor.targets");
            var stubDir = Path.GetDirectoryName(RepoFile("MaterialAOTWasm", "buildTransitive", "razor-pass", "Theme.cs"))!;

            File.WriteAllText(Path.Combine(controls, "Directory.Build.props"), """
                <Project>
                  <PropertyGroup>
                    <BaseIntermediateOutputPath Condition="'$(RealBlazor)' == 'true'">obj/real/</BaseIntermediateOutputPath>
                    <BaseIntermediateOutputPath Condition="'$(RealBlazor)' != 'true'">obj/shim/</BaseIntermediateOutputPath>
                  </PropertyGroup>
                </Project>
                """);

            File.WriteAllText(Path.Combine(controls, "Controls.csproj"), $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>net10.0</TargetFramework>
                    <Nullable>enable</Nullable>
                    <LangVersion>15.0</LangVersion>
                    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
                    <AssemblyName Condition="'$(RealBlazor)' == 'true'">Controls.Real</AssemblyName>
                    <AssemblyName Condition="'$(RealBlazor)' != 'true'">Controls</AssemblyName>
                    <AppendTargetFrameworkToOutputPath>false</AppendTargetFrameworkToOutputPath>
                    <OutputPath Condition="'$(RealBlazor)' == 'true'">bin/real/</OutputPath>
                    <OutputPath Condition="'$(RealBlazor)' != 'true'">bin/shim/</OutputPath>
                  </PropertyGroup>
                  <ItemGroup>
                    <Compile Include="Toggle.cs" />
                  </ItemGroup>
                  <ItemGroup Condition="'$(RealBlazor)' == 'true'">
                    <Compile Include="{stubDir}\*.cs" />
                    <FrameworkReference Include="Microsoft.AspNetCore.App" />
                  </ItemGroup>
                  <ItemGroup Condition="'$(RealBlazor)' != 'true'">
                    <Reference Include="MaterialAOTWasm.Base"><HintPath>{baseDll}</HintPath></Reference>
                    <Reference Include="Microsoft.AspNetCore.Components.Web"><HintPath>{webDll}</HintPath></Reference>
                  </ItemGroup>
                </Project>
                """);

            File.WriteAllText(Path.Combine(controls, "Toggle.cs"), """
                using Microsoft.AspNetCore.Components;
                using Microsoft.AspNetCore.Components.Rendering;

                namespace Controls;

                public class Toggle : ComponentBase
                {
                    [Parameter] public string Label { get; set; } = string.Empty;

                    protected override void BuildRenderTree(RenderTreeBuilder builder)
                    {
                        builder.OpenElement(0, "button");
                        builder.AddAttribute(1, "class", "md-button");
                        builder.AddContent(2, Label);
                        builder.CloseElement();
                    }
                }
                """);

            File.WriteAllText(Path.Combine(app, "Home.razor"), """
                @using Controls

                <div class="md-page">
                    <Toggle Label="from the DLL" />
                    @if (mode == MaterialWasm.ThemeMode.Dark)
                    {
                        <span>dark</span>
                    }
                </div>

                @code {
                    private MaterialWasm.ThemeMode mode = MaterialWasm.ThemeMode.Light;
                }
                """);

            File.WriteAllText(Path.Combine(app, "RefApp.csproj"), $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>net10.0</TargetFramework>
                    <OutputType>Library</OutputType>
                    <AssemblyName>RefApp</AssemblyName>
                    <RootNamespace>RefApp</RootNamespace>
                    <EnableDefaultRazorComponentItems>false</EnableDefaultRazorComponentItems>
                    <MaterialRazorRefs>{Path.Combine(controls, "bin", "real", "Controls.Real.dll")}</MaterialRazorRefs>
                  </PropertyGroup>
                  <ItemGroup>
                    <Reference Include="MaterialAOTWasm.Base"><HintPath>{baseDll}</HintPath></Reference>
                    <Reference Include="Microsoft.AspNetCore.Components.Web"><HintPath>{webDll}</HintPath></Reference>
                    <Reference Include="Controls"><HintPath>{Path.Combine(controls, "bin", "shim", "Controls.dll")}</HintPath></Reference>
                  </ItemGroup>
                  <Import Project="{targets}" />
                </Project>
                """);

            var real = Run(controls, "build", "Controls.csproj", "-c", "Release", "-p:RealBlazor=true");
            Assert.True(real.Code == 0, "The real-types build failed:\n" + real.Output);

            var shim = Run(controls, "build", "Controls.csproj", "-c", "Release");
            Assert.True(shim.Code == 0, "The app-types build failed:\n" + shim.Output);

            var built = Run(app, "build", "RefApp.csproj", "-c", "Release");
            Assert.True(built.Code == 0, "The app build failed:\n" + built.Output);
            Assert.DoesNotContain("CS0436", built.Output);

            var generated = Directory.GetFiles(app, "Home_razor.g.cs", SearchOption.AllDirectories);
            Assert.NotEmpty(generated);
            Assert.Contains("Controls.Toggle", File.ReadAllText(generated[0]));

            // The DLL carries the stub types, so the pass leaves every stub file
            // with types out, and keeps Empty.cs, which declares no type.
            var stubsProps = Path.Combine(app, "obj", "material-razor", "pass", "Stubs.props");
            Assert.True(File.Exists(stubsProps), "The pass wrote no Stubs.props: " + stubsProps);
            var stubsText = File.ReadAllText(stubsProps);
            foreach (var stub in new[] { "Theme.cs", "Enums.cs", "Dom.cs", "Auth.cs", "ToggleEventArgs.cs", "Scheduler.cs", "Rdl.cs", "Router.cs" })
            {
                Assert.Contains("Remove=\"" + stub + "\"", stubsText);
            }
            Assert.DoesNotContain("Remove=\"Empty.cs\"", stubsText);
        }
        finally
        {
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    [Fact]
    public void AControlPackageGivesTheDlls()
    {
        var root = Path.Combine(Path.GetTempPath(), "material-controls-" + Guid.NewGuid().ToString("N"));
        var feed = Path.Combine(root, "feed");
        var app = Path.Combine(root, "App");
        Directory.CreateDirectory(feed);
        Directory.CreateDirectory(app);

        try
        {
            var repoRoot = Path.GetDirectoryName(Path.GetDirectoryName(RepoFile("MaterialAOTWasm.Base", "MaterialAOTWasm.Base.csproj")))!;
            var package = PackControls(repoRoot, feed);

            // The id holds a dot of its own, so the version starts after the
            // whole id, not after the last dot.
            var version = Path.GetFileNameWithoutExtension(package)["MaterialAOTWasm.Controls.".Length..];

            File.WriteAllText(Path.Combine(app, "nuget.config"), $"""
                <?xml version="1.0" encoding="utf-8"?>
                <configuration>
                  <packageSources>
                    <clear />
                    <add key="controls" value="{feed}" />
                  </packageSources>
                </configuration>
                """);

            File.WriteAllText(Path.Combine(app, "App.csproj"), $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>net10.0</TargetFramework>
                    <OutputType>Library</OutputType>
                    <AssemblyName>PackageApp</AssemblyName>
                    <RootNamespace>PackageApp</RootNamespace>
                    <EnableDefaultRazorComponentItems>false</EnableDefaultRazorComponentItems>
                  </PropertyGroup>
                  <ItemGroup>
                    <PackageReference Include="MaterialAOTWasm.Controls" Version="{version}" />
                  </ItemGroup>
                </Project>
                """);

            File.WriteAllText(Path.Combine(app, "Home.razor"), """
                @using MaterialRazorControls.Components.Material

                <div class="md-page">
                    <Button Label="Save" />
                </div>
                """);

            // The app names the controls and adds no reference of its own: the
            // package points the pass at its real-types copy.
            var built = Run(app, "build", "App.csproj", "-c", "Release",
                "-p:RestorePackagesPath=" + Path.Combine(root, "packages"));
            Assert.True(built.Code == 0, "The app build failed:\n" + built.Output);
            Assert.DoesNotContain("CS0436", built.Output);

            var generated = Directory.GetFiles(app, "Home_razor.g.cs", SearchOption.AllDirectories);
            Assert.NotEmpty(generated);
            Assert.Contains("MaterialRazorControls.Components.Material.Button", File.ReadAllText(generated[0]));
        }
        finally
        {
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    [Fact]
    public void ThePackageHoldsTheControlsInBothTypeWorlds()
    {
        // The page links the copy built against the MaterialWasm types, and the
        // pass reads the copy built against the real ASP.NET Core types. A swap
        // of the two would look the same in a file name, so the references in
        // each DLL say which one it is.
        var root = Path.Combine(Path.GetTempPath(), "material-package-" + Guid.NewGuid().ToString("N"));
        var feed = Path.Combine(root, "feed");
        Directory.CreateDirectory(feed);

        try
        {
            var repoRoot = Path.GetDirectoryName(Path.GetDirectoryName(RepoFile("MaterialAOTWasm.Base", "MaterialAOTWasm.Base.csproj")))!;
            var package = PackControls(repoRoot, feed);

            using var zip = ZipFile.OpenRead(package);
            var lib = References(zip, "lib/net10.0/MaterialRazorControls.dll");
            var tools = References(zip, "tools/net10.0/MaterialRazorControls.Real.dll");

            // The MaterialWasm types live in the base package, and the real
            // types live in the ASP.NET Core framework, which has no such DLL.
            Assert.Contains("MaterialAOTWasm.Base", lib);
            Assert.DoesNotContain("MaterialAOTWasm.Base", tools);
        }
        finally
        {
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    /// <summary>Packs the controls into a feed and returns the package path.</summary>
    private static string PackControls(string repoRoot, string feed)
    {
        // The controls package depends on the Web package, so the feed needs
        // both. The Web package carries the runtime of the base project, and its
        // assembly must be built first.
        var baseBuild = Run(repoRoot, "build",
            Path.Combine("MaterialAOTWasm.Base", "MaterialAOTWasm.Base.csproj"),
            "-c", "Release");
        Assert.True(baseBuild.Code == 0, "The base build failed:\n" + baseBuild.Output);

        var web = Run(repoRoot, "pack",
            Path.Combine("MaterialAOTWasm.Web", "MaterialAOTWasm.Web.csproj"),
            "-c", "Release", "-o", feed);
        Assert.True(web.Code == 0, "The pack of the Web package failed:\n" + web.Output);

        var packed = Run(repoRoot, "pack",
            Path.Combine("MaterialAOTWasm.Controls", "MaterialAOTWasm.Controls.csproj"),
            "-c", "Release", "-o", feed);
        Assert.True(packed.Code == 0, "The pack failed:\n" + packed.Output);

        return Assert.Single(Directory.GetFiles(feed, "MaterialAOTWasm.Controls.*.nupkg"));
    }

    [Fact]
    public void AProjectWithBothPathsStopsTheBuild()
    {
        // The two paths carry the same types, so a project that takes both must
        // stop with the message that names the choice, and not fail later on a
        // type that is declared twice.
        var root = Path.Combine(Path.GetTempPath(), "material-one-path-" + Guid.NewGuid().ToString("N"));
        var feed = Path.Combine(root, "feed");
        var app = Path.Combine(root, "App");
        Directory.CreateDirectory(feed);
        Directory.CreateDirectory(app);

        try
        {
            var repoRoot = Path.GetDirectoryName(Path.GetDirectoryName(RepoFile("MaterialAOTWasm.Base", "MaterialAOTWasm.Base.csproj")))!;
            var csharpPackage = Pack(repoRoot, feed, "MaterialAOTWasm", Path.Combine("MaterialAOTWasm", "MaterialAOTWasm.csproj"));
            PackControls(repoRoot, feed);
            var webPackage = FindPackage(feed, "MaterialAOTWasm.Web");

            File.WriteAllText(Path.Combine(app, "nuget.config"), $"""
                <?xml version="1.0" encoding="utf-8"?>
                <configuration>
                  <packageSources>
                    <clear />
                    <add key="one" value="{feed}" />
                  </packageSources>
                </configuration>
                """);

            File.WriteAllText(Path.Combine(app, "App.csproj"), $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>net10.0</TargetFramework>
                    <OutputType>Library</OutputType>
                  </PropertyGroup>
                  <ItemGroup>
                    <PackageReference Include="MaterialAOTWasm" Version="{VersionOf(csharpPackage, "MaterialAOTWasm")}" />
                    <PackageReference Include="MaterialAOTWasm.Web" Version="{VersionOf(webPackage, "MaterialAOTWasm.Web")}" />
                  </ItemGroup>
                </Project>
                """);

            var built = Run(app, "build", "App.csproj", "-c", "Release",
                "-p:RestorePackagesPath=" + Path.Combine(root, "packages"));

            Assert.False(built.Code == 0, "The build took both paths:\n" + built.Output);
            Assert.Contains("Take one path", built.Output);
        }
        finally
        {
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    /// <summary>Packs one project into a feed and returns the package path.</summary>
    private static string Pack(string repoRoot, string feed, string id, string project)
    {
        var packed = Run(repoRoot, "pack", project, "-c", "Release", "-o", feed);
        Assert.True(packed.Code == 0, "The pack of " + id + " failed:\n" + packed.Output);

        return FindPackage(feed, id);
    }

    /// <summary>Finds the package of one id in a feed. Another id with the same start does not match.</summary>
    private static string FindPackage(string feed, string id)
    {
        var prefix = id + ".";

        return Assert.Single(Directory.GetFiles(feed, id + "*.nupkg")
            .Where(file =>
            {
                var name = Path.GetFileNameWithoutExtension(file);
                return name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    && name[prefix.Length..].All(character => char.IsDigit(character) || character == '.');
            }));
    }

    /// <summary>The version of a package file, taken from its name.</summary>
    private static string VersionOf(string package, string id) =>
        Path.GetFileNameWithoutExtension(package)[(id.Length + 1)..];

    /// <summary>Lists the assemblies a DLL in a package references.</summary>
    private static string[] References(ZipArchive zip, string path)
    {
        var entry = zip.GetEntry(path) ?? throw new FileNotFoundException("The package has no " + path);
        using var stream = new MemoryStream();
        using (var content = entry.Open()) content.CopyTo(stream);
        stream.Position = 0;

        using var pe = new PEReader(stream);
        var reader = pe.GetMetadataReader();
        return reader.AssemblyReferences
            .Select(handle => reader.GetString(reader.GetAssemblyReference(handle).Name))
            .ToArray();
    }

    /// <summary>Runs dotnet in a folder and returns the exit code and the output.</summary>
    private static (int Code, string Output) Run(string folder, params string[] args)
    {
        var info = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        foreach (var arg in args) info.ArgumentList.Add(arg);
        info.ArgumentList.Add("-nodeReuse:false");
        info.Environment["MSBUILDDISABLENODEREUSE"] = "1";

        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output);
    }

    /// <summary>Finds a file of the repository from the test output folder.</summary>
    private static string RepoFile(params string[] parts)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(new[] { dir.FullName }.Concat(parts).ToArray());
            if (File.Exists(candidate)) return candidate;
        }

        throw new FileNotFoundException(string.Join(Path.DirectorySeparatorChar, parts));
    }
}
