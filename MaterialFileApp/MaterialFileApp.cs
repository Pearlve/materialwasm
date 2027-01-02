#:sdk GerardSmit.NativeAOT.LLVM@11.0.1-llvm.6
#:package MaterialAOTWasm.Controls@0.7.16
#:property TargetFramework=net11.0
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
// The SDK directive gets the NativeAOT-LLVM compiler, its runtime for
// browser-wasm and Emscripten 6.0.2.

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
