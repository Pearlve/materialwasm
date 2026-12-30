#:package MaterialAOTWasm.Controls@0.7.10
#:package Microsoft.DotNet.ILCompiler.LLVM@10.0.0-*
#:package runtime.win-x64.Microsoft.DotNet.ILCompiler.LLVM@10.0.0-*
#:package runtime.linux-x64.Microsoft.DotNet.ILCompiler.LLVM@10.0.0-*
#:property PublishAot=
#:property TargetFramework=net10.0
#:property RuntimeIdentifier=browser-wasm
#:property OutputType=Exe
#:property SelfContained=true
#:property PublishTrimmed=true
#:property AllowUnsafeBlocks=true
#:property LangVersion=15.0

// A file-based app. The directives above replace a .csproj. App.razor in this
// folder is the page; the Razor pass turns it into C#, and the compiler links
// the controls from MaterialAOTWasm.Controls into one WebAssembly module.
//
// PublishAot is empty on purpose: file-based apps set it to true by default,
// and the SDK rejects NativeAOT for browser-wasm. The empty value keeps the
// same NativeAOT-LLVM path that the templates use.

using System;
using System.Runtime.InteropServices;
using MaterialWasm;

namespace MaterialFileApp;

public static class Program
{
    public static unsafe void Main()
    {
        Aot.SetStart(&Start);
        Aot.Log("Main ran.");
    }

    [UnmanagedCallersOnly]
    private static void Start()
    {
        MaterialTheme.Apply(ThemeMode.Light, Accent.Violet);
        new PageRenderer(new App()).Mount("#app");
        Console.WriteLine("[file-app] mounted the page");
    }
}
