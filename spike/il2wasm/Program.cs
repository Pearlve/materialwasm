using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Text;

// A small C# to wasm compiler.
// It reads the IL of every method in an assembly and writes one binary wasm
// module. No text form and no assembler are needed.
//
// Branches: IL branches are unstructured. wasm control flow is structured. The
// compiler splits the method into basic blocks and runs them from a dispatch
// loop, so any branch pattern works. A switch lowers to a br_table over one
// block per case.
//
// Objects, strings and arrays are pointers into the runtime heap. The module
// imports the runtime memory and a few runtime functions, so compiled code and
// the collector share one heap.

var assemblyPath = args.Length > 0 ? args[0] : "sample/bin/Release/net11.0/Sample.dll";
var outputPath = args.Length > 1 ? args[1] : "sample.wasm";

var assembly = Assembly.LoadFrom(Path.GetFullPath(assemblyPath));
var methods = Collect(assembly);

var calls = new Calls(assembly.ManifestModule);
var data = new DataPool();
var types = new TypeIds();
var virtuals = new Virtuals();
var statics = new StaticFields();
var lines = SourceLines.Load(assemblyPath, methods);

// The constructed types and the virtual methods are known before any code is
// written, because a virtual call goes through a wrapper that names them.
foreach (var method in methods) Scan(method, types, virtuals);

for (var i = 0; i < methods.Count; i++) calls.AddLocal(methods[i], Calls.ImportCount + i);
for (var i = 0; i < virtuals.Targets.Count; i++)
{
    virtuals.SetIndex(virtuals.Targets[i], Calls.ImportCount + methods.Count + i);
}

var builder = new WasmBuilder(calls, data, types, virtuals, statics, lines);
foreach (var method in methods) builder.Add(method);
builder.AddWrappers();

var bytes = builder.Build();
File.WriteAllBytes(outputPath, bytes);
Console.WriteLine($"{methods.Count} methods -> {outputPath} ({bytes.Length} bytes)");

// Every method with a body, in a fixed order, so the function indices are the
// same on every run. Constructors are not methods, so they are added too.
static List<MethodBase> Collect(Assembly assembly)
{
    var found = new List<MethodBase>();
    foreach (var type in assembly.GetTypes().OrderBy(t => t.FullName, StringComparer.Ordinal))
    {
        foreach (var ctor in type
                     .GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                     .OrderBy(m => m.MetadataToken))
        {
            if (ctor.GetMethodBody() is not null) found.Add(ctor);
        }

        foreach (var method in type
                     .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
                                 | BindingFlags.Static | BindingFlags.DeclaredOnly)
                     .OrderBy(m => m.MetadataToken))
        {
            if (!method.IsAbstract && method.GetMethodBody() is not null) found.Add(method);
        }
    }

    return found;
}

// Finds every constructed type and every target of a virtual call in one method.
static void Scan(MethodBase method, TypeIds types, Virtuals virtuals)
{
    foreach (var instruction in Decoder.Decode(method, out _))
    {
        if (instruction.Opcode == 0x73)
        {
            var ctor = method.Module.ResolveMethod(instruction.Operand);
            if (ctor?.DeclaringType is not null) types.Add(ctor.DeclaringType);
        }
        else if (instruction.Opcode == 0x6F)
        {
            if (method.Module.ResolveMethod(instruction.Operand) is MethodInfo info && info.IsVirtual && !info.IsFinal)
            {
                virtuals.Add(info);
            }
        }
    }
}

/// <summary>Collects the compiled functions and writes the wasm binary.</summary>
internal sealed class WasmBuilder
{
    private readonly List<CompiledFunction> _functions = new();
    private readonly Calls _calls;
    private readonly DataPool _data;
    private readonly TypeIds _types;
    private readonly Virtuals _virtuals;
    private readonly StaticFields _statics;
    private readonly SourceLines _lines;

    public WasmBuilder(Calls calls, DataPool data, TypeIds types, Virtuals virtuals, StaticFields statics,
        SourceLines lines)
    {
        _calls = calls;
        _data = data;
        _types = types;
        _virtuals = virtuals;
        _statics = statics;
        _lines = lines;
    }

    public void Add(MethodBase method) =>
        _functions.Add(new FunctionCompiler(method, _calls, _data, _types, _virtuals, _statics).Compile());

    public void AddWrappers()
    {
        foreach (var target in _virtuals.Targets)
        {
            _functions.Add(VirtualWrapper.Compile(target, _calls, _types));
        }
    }

    public byte[] Build()
    {
        var module = new List<byte> { 0x00, 0x61, 0x73, 0x6D, 0x01, 0x00, 0x00, 0x00 };

        // One type per distinct parameter count. Every function and every import
        // takes i32 values and returns one i32.
        var counts = Calls.ImportTable.Select(import => import.Params)
            .Concat(_functions.Select(f => f.ParameterCount))
            .Distinct().OrderBy(c => c).ToList();
        var typeIndex = counts.Select((count, i) => (count, i)).ToDictionary(p => p.count, p => p.i);

        var typeSection = new List<byte>();
        Leb.U32(typeSection, (uint)counts.Count);
        foreach (var count in counts)
        {
            typeSection.Add(0x60);
            Leb.U32(typeSection, (uint)count);
            for (var i = 0; i < count; i++) typeSection.Add(0x7F);
            Leb.U32(typeSection, 1);
            typeSection.Add(0x7F);
        }
        Section(module, 1, typeSection);

        // Import env.memory, so the compiled code shares the runtime heap, then
        // the runtime functions the compiled code calls.
        var importSection = new List<byte>();
        Leb.U32(importSection, (uint)(1 + Calls.ImportTable.Length));
        Leb.String(importSection, "env");
        Leb.String(importSection, "memory");
        importSection.Add(0x02);
        importSection.Add(0x00);
        Leb.U32(importSection, 2);
        foreach (var import in Calls.ImportTable)
        {
            Leb.String(importSection, "env");
            Leb.String(importSection, import.Name);
            importSection.Add(0x00);
            Leb.U32(importSection, (uint)typeIndex[import.Params]);
        }
        Section(module, 2, importSection);

        var functionSection = new List<byte>();
        Leb.U32(functionSection, (uint)_functions.Count);
        foreach (var function in _functions) Leb.U32(functionSection, (uint)typeIndex[function.ParameterCount]);
        Section(module, 3, functionSection);

        // One mutable i32 global per static field, starting at zero.
        if (_statics.Count > 0)
        {
            var globalSection = new List<byte>();
            Leb.U32(globalSection, (uint)_statics.Count);
            for (var i = 0; i < _statics.Count; i++)
            {
                globalSection.Add(0x7F); // i32
                globalSection.Add(0x01); // mutable
                globalSection.Add(0x41);
                Leb.S32(globalSection, 0);
                globalSection.Add(0x0B);
            }
            Section(module, 6, globalSection);
        }

        // The imports come first in the function index space, so a defined
        // function is its own index plus the count of imported functions.
        var exportSection = new List<byte>();
        Leb.U32(exportSection, (uint)_functions.Count);
        for (var i = 0; i < _functions.Count; i++)
        {
            Leb.String(exportSection, _functions[i].Name);
            exportSection.Add(0x00);
            Leb.U32(exportSection, (uint)(Calls.ImportCount + i));
        }
        Section(module, 7, exportSection);

        // A DWARF address counts from the function count at the start of the code
        // section content, so each function's code offset is recorded here.
        var codeContent = new List<byte>();
        Leb.U32(codeContent, (uint)_functions.Count);
        var codeStarts = new List<int>();

        foreach (var function in _functions)
        {
            var body = new List<byte>();
            Leb.U32(body, function.LocalCount > 0 ? 1u : 0u);
            if (function.LocalCount > 0)
            {
                Leb.U32(body, (uint)function.LocalCount);
                body.Add(0x7F);
            }
            var header = body.Count;
            body.AddRange(function.Body);

            Leb.U32(codeContent, (uint)body.Count);
            codeStarts.Add(codeContent.Count + header);
            codeContent.AddRange(body);
        }
        Section(module, 10, codeContent);

        // The text of every ldstr, below the heap, copied into a string when the
        // code runs.
        if (_data.Segments.Count > 0)
        {
            var dataSection = new List<byte>();
            Leb.U32(dataSection, (uint)_data.Segments.Count);
            foreach (var segment in _data.Segments)
            {
                Leb.U32(dataSection, 0); // active, memory 0
                dataSection.Add(0x41);
                Leb.S32(dataSection, segment.Offset);
                dataSection.Add(0x0B);
                Leb.U32(dataSection, (uint)segment.Bytes.Length);
                dataSection.AddRange(segment.Bytes);
            }
            Section(module, 11, dataSection);
        }

        // The line table: one row per change of source line, in address order.
        var rows = new List<LineEntry>();
        for (var i = 0; i < _functions.Count; i++)
        {
            foreach (var mark in _functions[i].Marks)
            {
                var line = _lines.At(_functions[i].Token, mark.IlOffset);
                if (line is null) continue;
                rows.Add(new LineEntry(codeStarts[i] + mark.WasmOffset, line.Value.File, line.Value.Line));
            }
        }

        rows.Sort((a, b) => a.Address.CompareTo(b.Address));
        var table = new List<LineEntry>();
        foreach (var row in rows)
        {
            if (table.Count > 0 && table[^1].File == row.File && table[^1].Line == row.Line) continue;
            table.Add(row);
        }

        if (table.Count > 0)
        {
            // One subprogram entry per method, so a consumer shows its name.
            var functions = new List<FunctionEntry>();
            for (var i = 0; i < _functions.Count; i++)
            {
                if (_functions[i].Display is null) continue;

                var low = codeStarts[i];
                var high = low + _functions[i].Body.Length;
                var first = table.FirstOrDefault(row => row.Address >= low && row.Address < high);
                if (first is null) continue;

                functions.Add(new FunctionEntry(_functions[i].Display!, low, high));
            }

            foreach (var (name, bytes) in Dwarf.Build(table, codeContent.Count, functions))
            {
                CustomSection(module, name, bytes);
            }
        }

        return module.ToArray();
    }

    private static void CustomSection(List<byte> module, string name, List<byte> content)
    {
        var body = new List<byte>();
        Leb.String(body, name);
        body.AddRange(content);
        Section(module, 0, body);
    }

    private static void Section(List<byte> module, byte id, List<byte> content)
    {
        module.Add(id);
        Leb.U32(module, (uint)content.Count);
        module.AddRange(content);
    }
}

internal sealed record CompiledFunction(string Name, string? Display, int Token, int ParameterCount, int LocalCount,
    byte[] Body, IReadOnlyList<(int WasmOffset, int IlOffset)> Marks);

internal sealed record Instruction(int Offset, byte Opcode, byte Second, int Operand, int Length);

/// <summary>Compiles one method into a wasm function body.</summary>
internal sealed class FunctionCompiler
{
    private readonly MethodBase _method;
    private readonly Calls _calls;
    private readonly DataPool _data;
    private readonly TypeIds _types;
    private readonly Virtuals _virtuals;
    private readonly StaticFields _statics;
    private readonly byte[] _il;
    private readonly int _parameterCount;
    private readonly int _localCount;
    private readonly int _temp;
    private readonly int _temp2;
    private readonly int _pc;
    private readonly Code _code = new();
    private readonly List<(int WasmOffset, int IlOffset)> _marks = new();
    private readonly List<Instruction> _instructions;
    private readonly Dictionary<int, int[]> _switches;
    private int[] _argTemps = Array.Empty<int>();
    private List<int> _boundaries = new();
    private Dictionary<int, int> _blockOf = new();

    public FunctionCompiler(MethodBase method, Calls calls, DataPool data, TypeIds types, Virtuals virtuals,
        StaticFields statics)
    {
        _method = method;
        _calls = calls;
        _data = data;
        _types = types;
        _virtuals = virtuals;
        _statics = statics;
        var body = method.GetMethodBody()!;
        _il = body.GetILAsByteArray()!;
        _instructions = Decoder.Decode(method, out _switches);
        // An instance method takes the object as its first argument.
        _parameterCount = method.GetParameters().Length + (method.IsStatic ? 0 : 1);
        _localCount = body.LocalVariables.Count;
        _temp = _parameterCount + _localCount;
        _temp2 = _temp + 1;
        _pc = _temp + 2;
    }

    private bool ReturnsVoid => _method is ConstructorInfo
        || (_method is MethodInfo info && info.ReturnType == typeof(void));

    public CompiledFunction Compile()
    {
        _argTemps = new int[MaxCtorArgs()];
        for (var i = 0; i < _argTemps.Length; i++) _argTemps[i] = _pc + 1 + i;

        ComputeBlocks();

        var count = _boundaries.Count;

        _code.I32Const(0);
        _code.LocalSet(_pc);

        _code.Block();
        _code.Loop();
        for (var i = 0; i < count; i++) _code.Block();

        _code.LocalGet(_pc);
        var labels = Enumerable.Range(0, count).Select(i => count - 1 - i).ToArray();
        _code.BrTable(labels, count + 1);

        // A branch to $bi lands after the end of $bi, so close the block first
        // and then write its code.
        for (var i = count - 1; i >= 0; i--)
        {
            _code.End();
            EmitBlock(i);
        }

        _code.End(); // loop
        _code.End(); // block
        _code.Op(0x00); // unreachable: the dispatch loop never falls through
        _code.End(); // function

        return new CompiledFunction(Name(), _method.DeclaringType!.Name + "." + _method.Name,
            _method.MetadataToken, _parameterCount, _localCount + 3 + _argTemps.Length,
            _code.Bytes.ToArray(), _marks);
    }

    // The most arguments any constructor call in this method takes.
    private int MaxCtorArgs()
    {
        var max = 0;
        foreach (var instruction in _instructions)
        {
            if (instruction.Opcode != 0x73) continue;
            var ctor = _method.Module.ResolveMethod(instruction.Operand);
            if (ctor is not null) max = Math.Max(max, ctor.GetParameters().Length);
        }
        return max;
    }

    private string Name()
    {
        if (_method.IsStatic) return _method.Name;
        var type = _method.DeclaringType!.Name;
        return _method is ConstructorInfo ? type + "_ctor" : type + "_" + _method.Name;
    }

    private void ComputeBlocks()
    {
        var starts = new SortedSet<int> { 0 };
        foreach (var instruction in _instructions)
        {
            if (_switches.TryGetValue(instruction.Offset, out var targets))
            {
                foreach (var target in targets) starts.Add(target);
                starts.Add(instruction.Offset + instruction.Length);
                continue;
            }

            if (!IsBranch(instruction.Opcode)) continue;
            starts.Add(instruction.Offset + instruction.Length + instruction.Operand);
            starts.Add(instruction.Offset + instruction.Length);
        }

        _boundaries = starts.Where(offset => offset < _il.Length).ToList();
        _blockOf = _boundaries.Select((offset, i) => (offset, i)).ToDictionary(p => p.offset, p => p.i);
    }

    private void EmitBlock(int block)
    {
        var start = _boundaries[block];
        var end = block + 1 < _boundaries.Count ? _boundaries[block + 1] : _il.Length;
        var instructions = _instructions.Where(x => x.Offset >= start && x.Offset < end).ToList();
        var last = instructions.Count > 0 ? instructions[^1] : null;

        // Each emitted instruction leaves a mark for the line table: the wasm
        // offset where its code starts, and the IL offset it came from.
        foreach (var instruction in instructions)
        {
            if (ReferenceEquals(instruction, last) && IsBranch(instruction.Opcode)) continue;
            _marks.Add((_code.Bytes.Count, instruction.Offset));
            EmitInstruction(instruction, block);
        }

        if (last is null)
        {
            SetPcAndLoop(block + 1, block);
            return;
        }

        // A ret, or a switch, which always jumps: nothing more in this block.
        if (last.Opcode is 0x2A or 0x45) return;

        if (IsBranch(last.Opcode))
        {
            _marks.Add((_code.Bytes.Count, last.Offset));
            EmitBranch(last, block);
        }
        else
        {
            SetPcAndLoop(block + 1, block);
        }
    }

    private void EmitBranch(Instruction branch, int block)
    {
        var target = _blockOf[branch.Offset + branch.Length + branch.Operand];
        var fallthrough = block + 1 < _boundaries.Count ? block + 1 : 0;

        switch (branch.Opcode)
        {
            case 0x2B or 0x38: // br
                SetPc(target);
                _code.Br(block);
                break;

            case 0x2C or 0x39: // brtrue
                EmitConditional(target, fallthrough, true, block);
                break;

            case 0x2D or 0x3A: // brfalse
                EmitConditional(target, fallthrough, false, block);
                break;

            default: // comparison branch
                _code.Op(CompareOpcode(branch.Opcode));
                EmitConditional(target, fallthrough, true, block);
                break;
        }
    }

    private void EmitConditional(int target, int fallthrough, bool jumpWhenTrue, int block)
    {
        _code.If();
        SetPc(jumpWhenTrue ? target : fallthrough);
        _code.Else();
        SetPc(jumpWhenTrue ? fallthrough : target);
        _code.End();
        _code.Br(block);
    }

    private void SetPc(int block)
    {
        _code.I32Const(block);
        _code.LocalSet(_pc);
    }

    private void SetPcAndLoop(int next, int block)
    {
        SetPc(next < _boundaries.Count ? next : 0);
        _code.Br(block);
    }

    private void EmitInstruction(Instruction instruction, int block)
    {
        var opcode = instruction.Opcode;
        switch (opcode)
        {
            case 0x00: // nop
                break;

            case >= 0x02 and <= 0x05: // ldarg.0 .. ldarg.3
                _code.LocalGet(opcode - 0x02);
                break;

            case >= 0x06 and <= 0x09: // ldloc.0 .. ldloc.3
                _code.LocalGet(_parameterCount + (opcode - 0x06));
                break;

            case >= 0x0A and <= 0x0D: // stloc.0 .. stloc.3
                _code.LocalSet(_parameterCount + (opcode - 0x0A));
                break;

            case 0x0E: // ldarg.s
                _code.LocalGet(instruction.Operand);
                break;

            case 0x11: // ldloc.s
                _code.LocalGet(_parameterCount + instruction.Operand);
                break;

            case 0x13: // stloc.s
                _code.LocalSet(_parameterCount + instruction.Operand);
                break;

            case 0x14: // ldnull
                _code.I32Const(0);
                break;

            case 0x15: // ldc.i4.m1
                _code.I32Const(-1);
                break;

            case >= 0x16 and <= 0x1E: // ldc.i4.0 .. ldc.i4.8
                _code.I32Const(opcode - 0x16);
                break;

            case 0x1F or 0x20: // ldc.i4.s, ldc.i4
                _code.I32Const(instruction.Operand);
                break;

            case 0x25: // dup
                _code.LocalSet(_temp);
                _code.LocalGet(_temp);
                _code.LocalGet(_temp);
                break;

            case 0x26: // pop
                _code.Drop();
                break;

            case 0x28 or 0x6F: // call, callvirt
            {
                var target = _method.Module.ResolveMethod(instruction.Operand)
                    ?? throw new NotSupportedException($"Cannot resolve method token at {instruction.Offset}.");
                // A base constructor does nothing here: the object is already zeroed.
                if (target.DeclaringType == typeof(object) && target.Name == ".ctor")
                {
                    _code.Drop();
                    break;
                }

                // A virtual call goes through its wrapper, which picks the method
                // by the type id of the object.
                if (opcode == 0x6F && target is MethodInfo info && info.IsVirtual && !info.IsFinal)
                {
                    _code.Call(_virtuals.IndexOf(info));
                    if (info.ReturnType == typeof(void)) _code.Drop();
                    break;
                }

                if (!_calls.TryResolve(target, out var targetIndex, out var returnsValue))
                {
                    throw new NotSupportedException(
                        $"Call to {target.DeclaringType?.Name}.{target.Name} is not supported yet.");
                }

                _code.Call(targetIndex);
                if (!returnsValue) _code.Drop();
                break;
            }

            case 0x2A: // ret
                if (ReturnsVoid) _code.I32Const(0);
                _code.Return();
                break;

            case 0x45: // switch
            {
                var targets = _switches[instruction.Offset];
                var cases = targets.Length;

                _code.LocalSet(_temp);
                _code.Block(); // the default case
                for (var i = 0; i < cases; i++) _code.Block();

                _code.LocalGet(_temp);
                var labels = Enumerable.Range(0, cases).Select(i => cases - 1 - i).ToArray();
                _code.BrTable(labels, cases);

                // Each case block ends with a jump back to the dispatch loop. The
                // loop is deeper now, by the default block and the case blocks
                // that are still open.
                for (var i = cases - 1; i >= 0; i--)
                {
                    _code.End();
                    SetPc(_blockOf[targets[i]]);
                    _code.Br(block + 1 + i);
                }

                _code.End(); // default: fall through to the block after the switch
                SetPcAndLoop(block + 1, block);
                break;
            }

            case 0x58: // add
                _code.Op(0x6A);
                break;

            case 0x59: // sub
                _code.Op(0x6B);
                break;

            case 0x5A: // mul
                _code.Op(0x6C);
                break;

            case 0x5B: // div
                _code.Op(0x6D);
                break;

            case 0x69 or 0x6D or 0xD3: // conv.i4, conv.u4, conv.i: already 32 bits
                break;

            case 0x65: // neg
                _code.LocalSet(_temp);
                _code.I32Const(0);
                _code.LocalGet(_temp);
                _code.Op(0x6B);
                break;

            case 0x72: // ldstr: copy the text into a new string
            {
                var text = _method.Module.ResolveString(instruction.Operand);
                var (offset, length) = _data.Add(text);
                _code.I32Const(offset);
                _code.I32Const(length);
                _code.Call(Calls.StringFrom);
                break;
            }

            case 0x73: // newobj: allocate, mark the type, then run the constructor on it
            {
                var ctor = _method.Module.ResolveMethod(instruction.Operand)
                    ?? throw new NotSupportedException($"Cannot resolve constructor at {instruction.Offset}.");
                var args = ctor.GetParameters().Length;
                var type = ctor.DeclaringType!;

                // The arguments sit on the stack. They wait in temps while the
                // object is made, then go back for the constructor.
                for (var i = args - 1; i >= 0; i--) _code.LocalSet(_argTemps[i]);

                _code.I32Const(Fields.Size(type));
                _code.Call(Calls.ObjectNew);
                _code.LocalSet(_temp);

                // The type id of the object, at offset 0. A virtual call reads it.
                _code.LocalGet(_temp);
                _code.I32Const(_types.Id(type));
                _code.I32Store(0);

                _code.LocalGet(_temp);
                for (var i = 0; i < args; i++) _code.LocalGet(_argTemps[i]);
                _code.Call(_calls.LocalIndex(ctor));
                _code.Drop();
                _code.LocalGet(_temp);
                break;
            }

            case 0x7B: // ldfld
                _code.I32Load(Fields.Offset(ResolveField(instruction)));
                break;

            case 0x7D: // stfld
                _code.I32Store(Fields.Offset(ResolveField(instruction)));
                break;

            case 0x7E: // ldsfld
                _code.GlobalGet(_statics.IndexOf(StaticField(instruction)));
                break;

            case 0x80: // stsfld
                _code.GlobalSet(_statics.IndexOf(StaticField(instruction)));
                break;

            case 0x8D: // newarr
            {
                var element = _method.Module.ResolveType(instruction.Operand);
                if (element != typeof(int))
                {
                    throw new NotSupportedException($"Array of {element.Name} is not supported yet.");
                }
                _code.Call(Calls.ArrayNew);
                break;
            }

            case 0x8E: // ldlen: the length sits at the start of the array
                _code.I32Load(0);
                break;

            case 0x94: // ldelem.i4: the elements start after the length
                _code.I32Const(4);
                _code.Op(0x6C); // i32.mul
                _code.Op(0x6A); // i32.add
                _code.I32Load(4);
                break;

            case 0x9E: // stelem.i4
                _code.LocalSet(_temp2); // value
                _code.LocalSet(_temp); // index
                _code.LocalGet(_temp);
                _code.I32Const(4);
                _code.Op(0x6C);
                _code.Op(0x6A);
                _code.LocalGet(_temp2);
                _code.I32Store(4);
                break;

            case 0xFE: // two byte opcodes
                _code.Op(instruction.Second switch
                {
                    0x01 => 0x46, // ceq
                    0x02 => 0x4A, // cgt
                    0x04 => 0x48, // clt
                    _ => throw new NotSupportedException($"IL 0xFE 0x{instruction.Second:X2} at {instruction.Offset}"),
                });
                break;

            default:
                throw new NotSupportedException(
                    $"IL 0x{opcode:X2} at {instruction.Offset} in {_method.Name} is not supported yet.");
        }
    }

    private FieldInfo ResolveField(Instruction instruction) =>
        _method.Module.ResolveField(instruction.Operand)
        ?? throw new NotSupportedException($"Cannot resolve field at {instruction.Offset}.");

    private FieldInfo StaticField(Instruction instruction)
    {
        var field = ResolveField(instruction);
        if (field.Module != _method.Module)
        {
            throw new NotSupportedException(
                $"Static field {field.DeclaringType?.Name}.{field.Name} of another assembly is not supported yet.");
        }
        return field;
    }

    private static bool IsBranch(byte opcode) =>
        opcode is 0x2B or 0x2C or 0x2D or 0x38 or 0x39 or 0x3A
        || opcode is >= 0x2E and <= 0x37
        || opcode is >= 0x3B and <= 0x44;

    private static byte CompareOpcode(byte opcode) => opcode switch
    {
        0x2E or 0x3B => 0x46, // beq    -> i32.eq
        0x2F or 0x3C => 0x4E, // bge    -> i32.ge_s
        0x30 or 0x3D => 0x4A, // bgt    -> i32.gt_s
        0x31 or 0x3E => 0x4C, // ble    -> i32.le_s
        0x32 or 0x3F => 0x48, // blt    -> i32.lt_s
        0x33 or 0x40 => 0x47, // bne.un -> i32.ne
        0x34 or 0x41 => 0x4F, // bge.un -> i32.ge_u
        0x35 or 0x42 => 0x4B, // bgt.un -> i32.gt_u
        0x36 or 0x43 => 0x4D, // ble.un -> i32.le_u
        0x37 or 0x44 => 0x49, // blt.un -> i32.lt_u
        _ => throw new NotSupportedException($"Branch 0x{opcode:X2} has no comparison."),
    };
}

/// <summary>Reads the IL of one method into instructions.</summary>
internal static class Decoder
{
    public static List<Instruction> Decode(MethodBase method, out Dictionary<int, int[]> switches)
    {
        var il = method.GetMethodBody()!.GetILAsByteArray()!;
        var instructions = new List<Instruction>();
        switches = new Dictionary<int, int[]>();
        var position = 0;

        while (position < il.Length)
        {
            var start = position;
            var opcode = il[position++];
            byte second = 0;
            var operand = 0;

            switch (opcode)
            {
                case 0xFE:
                    second = il[position++];
                    break;

                case 0x0E or 0x11 or 0x13: // ldarg.s, ldloc.s, stloc.s: unsigned byte
                    operand = il[position++];
                    break;

                case 0x1F: // ldc.i4.s: signed byte
                    operand = (sbyte)il[position++];
                    break;

                case 0x20 or 0x28 or 0x38 or 0x39 or 0x3A or 0x6F or 0x72 or 0x73 or 0x7B or 0x7D or 0x7E or 0x80
                    or 0x8D or >= 0x3B and <= 0x44: // int32 operand
                    operand = BitConverter.ToInt32(il, position);
                    position += 4;
                    break;

                case >= 0x2B and <= 0x37: // short branches: signed byte
                    operand = (sbyte)il[position++];
                    break;

                case 0x45: // switch: a count, then one relative offset per case
                {
                    var cases = BitConverter.ToInt32(il, position);
                    position += 4;
                    var table = position;
                    position += cases * 4;

                    // Each offset counts from the end of the whole instruction.
                    var targets = new int[cases];
                    for (var i = 0; i < cases; i++)
                    {
                        targets[i] = position + BitConverter.ToInt32(il, table + i * 4);
                    }
                    switches[start] = targets;
                    break;
                }
            }

            instructions.Add(new Instruction(start, opcode, second, operand, position - start));
        }

        return instructions;
    }
}

/// <summary>The type id of every object the module makes. The id sits at offset 0.</summary>
internal sealed class TypeIds
{
    private readonly Dictionary<Type, int> _ids = new();
    private readonly List<Type> _constructed = new();

    public IReadOnlyList<Type> Constructed => _constructed;

    public void Add(Type type)
    {
        if (_ids.ContainsKey(type)) return;
        _ids[type] = _ids.Count + 1;
        _constructed.Add(type);
    }

    public int Id(Type type) => _ids[type];
}

/// <summary>The virtual methods the module calls, each with one wrapper function.</summary>
internal sealed class Virtuals
{
    private readonly List<MethodInfo> _targets = new();
    private readonly Dictionary<MethodInfo, int> _index = new();

    public IReadOnlyList<MethodInfo> Targets => _targets;

    public void Add(MethodInfo target)
    {
        if (_index.ContainsKey(target)) return;
        _index[target] = -1;
        _targets.Add(target);
    }

    public void SetIndex(MethodInfo target, int index) => _index[target] = index;

    public int IndexOf(MethodInfo target) => _index[target];
}

/// <summary>
/// One function per virtual method. It reads the type id of the object and calls
/// the override for that type.
/// </summary>
internal static class VirtualWrapper
{
    public static CompiledFunction Compile(MethodInfo target, Calls calls, TypeIds types)
    {
        var parameters = target.GetParameters().Length + 1;
        var code = new Code();

        foreach (var type in types.Constructed)
        {
            if (!target.DeclaringType!.IsAssignableFrom(type)) continue;

            code.LocalGet(0);
            code.I32Load(0);
            code.I32Const(types.Id(type));
            code.Op(0x46); // i32.eq
            code.If();

            for (var i = 0; i < parameters; i++) code.LocalGet(i);
            code.Call(calls.LocalIndex(Override(type, target)));
            code.Return();
            code.End();
        }

        code.Op(0x00); // unreachable: the object has a type the module does not make
        code.End();    // function
        return new CompiledFunction("virt_" + target.DeclaringType!.Name + "_" + target.Name, null,
            target.MetadataToken, parameters, 0, code.Bytes.ToArray(), Array.Empty<(int, int)>());
    }

    // The method a type uses for a virtual method: its nearest override.
    private static MethodInfo Override(Type type, MethodInfo target)
    {
        var signature = target.GetParameters().Select(p => p.ParameterType).ToArray();
        for (var t = type; t is not null; t = t.BaseType)
        {
            var found = t.GetMethod(target.Name,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly,
                null, signature, null);
            if (found is not null) return found;
        }
        return target;
    }
}

/// <summary>Maps a call in the IL to a wasm function index.</summary>
internal sealed class Calls
{
    /// <summary>The runtime functions the compiled code calls, in index order.</summary>
    public static readonly (string Key, string Name, int Params)[] ImportTable =
    {
        ("System.String::Concat/2", "string_concat", 2),
        ("System.String::get_Length/0", "string_len", 1),
        ("System.String::get_Chars/1", "string_get", 2),
        ("", "string_from", 2),
        ("", "object_new", 1),
        ("", "array_new", 1),
    };

    public static int ImportCount => ImportTable.Length;
    public static readonly int StringFrom = IndexOf("string_from");
    public static readonly int ObjectNew = IndexOf("object_new");
    public static readonly int ArrayNew = IndexOf("array_new");

    private static int IndexOf(string name) => Array.FindIndex(ImportTable, import => import.Name == name);

    private readonly Module _module;
    private readonly Dictionary<int, int> _local = new();
    private readonly Dictionary<string, int> _import = new();

    public Calls(Module module)
    {
        _module = module;
        for (var i = 0; i < ImportTable.Length; i++)
        {
            if (ImportTable[i].Key.Length > 0) _import[ImportTable[i].Key] = i;
        }
    }

    public void AddLocal(MethodBase method, int index) => _local[method.MetadataToken] = index;

    public int LocalIndex(MethodBase method) => _local[method.MetadataToken];

    public bool TryResolve(MethodBase target, out int index, out bool returnsValue)
    {
        index = -1;
        returnsValue = true;

        if (target.Module == _module && _local.TryGetValue(target.MetadataToken, out index))
        {
            returnsValue = target is MethodInfo info && info.ReturnType != typeof(void);
            return true;
        }

        return _import.TryGetValue(Key(target), out index);
    }

    private static string Key(MethodBase target) =>
        $"{target.DeclaringType?.FullName}::{target.Name}/{target.GetParameters().Length}";
}

/// <summary>The source line of each IL offset, read from the portable PDB.</summary>
internal sealed class SourceLines
{
    private readonly Dictionary<int, List<(int Offset, int Line, string File)>> _points = new();

    public static SourceLines Load(string assemblyPath, IEnumerable<MethodBase> methods)
    {
        var lines = new SourceLines();
        var pdbPath = Path.ChangeExtension(assemblyPath, ".pdb");
        if (!File.Exists(pdbPath)) return lines;

        using var stream = File.OpenRead(pdbPath);
        using var provider = MetadataReaderProvider.FromPortablePdbStream(stream);
        var pdb = provider.GetMetadataReader();

        foreach (var method in methods)
        {
            if (method.MetadataToken >> 24 != 0x06) continue; // only method definitions

            var handle = MetadataTokens.MethodDefinitionHandle(method.MetadataToken & 0x00FFFFFF);
            var info = pdb.GetMethodDebugInformation(handle);
            if (info.SequencePointsBlob.IsNil) continue;

            var points = new List<(int Offset, int Line, string File)>();
            foreach (var point in info.GetSequencePoints())
            {
                if (point.IsHidden) continue;
                var document = pdb.GetDocument(point.Document);
                var file = pdb.GetString(document.Name).Replace('\\', '/');
                points.Add((point.Offset, point.StartLine, file));
            }

            if (points.Count > 0) lines._points[method.MetadataToken] = points;
        }

        return lines;
    }

    /// <summary>The line of the nearest sequence point at or before an IL offset.</summary>
    public (int Line, string File)? At(int token, int ilOffset)
    {
        if (!_points.TryGetValue(token, out var points)) return null;

        (int Line, string File)? found = null;
        foreach (var point in points)
        {
            if (point.Offset > ilOffset) break;
            found = (point.Line, point.File);
        }
        return found;
    }
}

internal sealed record LineEntry(int Address, string File, int Line);

internal sealed record FunctionEntry(string Name, int LowPc, int HighPc);

/// <summary>Writes the DWARF sections: one compile unit and the line table.</summary>
internal static class Dwarf
{
    private const uint TagCompileUnit = 0x11;
    private const uint TagSubprogram = 0x2E;
    private const uint FormAddr = 0x01;
    private const uint FormString = 0x08;
    private const uint FormSecOffset = 0x17;
    private const uint AtProducer = 0x25;
    private const uint AtName = 0x03;
    private const uint AtCompDir = 0x1B;
    private const uint AtLowPc = 0x11;
    private const uint AtHighPc = 0x12;
    private const uint AtStmtList = 0x10;

    public static List<(string Name, List<byte> Data)> Build(List<LineEntry> rows, int codeLength,
        List<FunctionEntry> functions)
    {
        var files = new List<string>();
        foreach (var row in rows)
        {
            if (!files.Contains(row.File)) files.Add(row.File);
        }

        var entries = rows
            .Select(row => (row.Address, File: files.IndexOf(row.File) + 1, row.Line))
            .ToList();

        var first = files[0];
        var name = Path.GetFileName(first);
        var directory = Path.GetDirectoryName(first) ?? ".";

        return new List<(string Name, List<byte> Data)>
        {
            (".debug_abbrev", Abbrev()),
            (".debug_info", Info(name, directory, 0, codeLength, functions)),
            (".debug_line", Line(files, entries, functions)),
        };
    }

    private static List<byte> Abbrev()
    {
        var bytes = new List<byte>();
        Leb.U32(bytes, 1); // abbreviation code 1
        Leb.U32(bytes, TagCompileUnit);
        bytes.Add(0x01); // has children
        Attribute(bytes, AtProducer, FormString);
        Attribute(bytes, AtName, FormString);
        Attribute(bytes, AtCompDir, FormString);
        Attribute(bytes, AtLowPc, FormAddr);
        Attribute(bytes, AtHighPc, FormAddr);
        Attribute(bytes, AtStmtList, FormSecOffset);
        bytes.Add(0x00); // end of the attributes: a zero name and a zero form
        bytes.Add(0x00);

        Leb.U32(bytes, 2); // abbreviation code 2
        Leb.U32(bytes, TagSubprogram);
        bytes.Add(0x00); // no children
        Attribute(bytes, AtName, FormString);
        Attribute(bytes, AtLowPc, FormAddr);
        Attribute(bytes, AtHighPc, FormAddr);
        bytes.Add(0x00); // end of the attributes: a zero name and a zero form
        bytes.Add(0x00);

        bytes.Add(0x00); // end of the table
        return bytes;
    }

    private static List<byte> Info(string name, string directory, int lowPc, int highPc,
        List<FunctionEntry> functions)
    {
        var body = new List<byte>();
        U16(body, 4); // DWARF version
        U32(body, 0); // offset into .debug_abbrev
        body.Add(4); // address size: wasm32
        Leb.U32(body, 1); // abbreviation code 1: the compile unit
        Text(body, "il2wasm");
        Text(body, name);
        Text(body, directory);
        U32(body, (uint)lowPc);
        U32(body, (uint)highPc);
        U32(body, 0); // DW_AT_stmt_list: the start of .debug_line

        foreach (var function in functions)
        {
            Leb.U32(body, 2); // abbreviation code 2: a subprogram
            Text(body, function.Name);
            U32(body, (uint)function.LowPc);
            U32(body, (uint)function.HighPc);
        }

        body.Add(0x00); // end of the children of the compile unit

        var section = new List<byte>();
        U32(section, (uint)body.Count);
        section.AddRange(body);
        return section;
    }

    private static List<byte> Line(List<string> files, List<(int Address, int File, int Line)> entries,
        List<FunctionEntry> functions)
    {
        var header = new List<byte>();
        header.Add(1); // minimum instruction length
        header.Add(1); // maximum operations per instruction
        header.Add(1); // default_is_stmt
        header.Add(unchecked((byte)-5)); // line_base
        header.Add(14); // line_range
        header.Add(13); // opcode_base
        header.AddRange(new byte[] { 0, 1, 1, 1, 1, 0, 0, 0, 1, 0, 0, 1 }); // standard opcode lengths
        header.Add(0); // no include directories
        foreach (var path in files)
        {
            Text(header, path);
            Leb.U32(header, 0); // directory index: the compilation directory
            Leb.U32(header, 0); // modification time
            Leb.U32(header, 0); // file size
        }
        header.Add(0); // end of the file names

        // One sequence per method, as clang writes them. A sequence ends at the
        // end of its method, so code outside a method has no line.
        var program = new List<byte>();
        var address = 0;
        var line = 1;
        var file = 1;

        foreach (var function in functions)
        {
            foreach (var entry in entries)
            {
                if (entry.Address < function.LowPc || entry.Address >= function.HighPc) continue;
                if (entry.File != file)
                {
                    program.Add(0x04); // DW_LNS_set_file
                    Leb.U32(program, (uint)entry.File);
                    file = entry.File;
                }
                if (entry.Address != address)
                {
                    program.Add(0x02); // DW_LNS_advance_pc
                    Leb.U32(program, (uint)(entry.Address - address));
                    address = entry.Address;
                }
                if (entry.Line != line)
                {
                    program.Add(0x03); // DW_LNS_advance_line
                    Leb.S32(program, entry.Line - line);
                    line = entry.Line;
                }
                program.Add(0x01); // DW_LNS_copy
            }

            if (function.HighPc != address)
            {
                program.Add(0x02); // DW_LNS_advance_pc
                Leb.U32(program, (uint)(function.HighPc - address));
            }
            program.Add(0x00); // DW_LNE_end_sequence
            Leb.U32(program, 1);
            program.Add(0x01);

            address = 0;
            line = 1;
            file = 1;
        }

        var body = new List<byte>();
        U16(body, 4); // DWARF version
        U32(body, (uint)header.Count);
        body.AddRange(header);
        body.AddRange(program);

        var section = new List<byte>();
        U32(section, (uint)body.Count);
        section.AddRange(body);
        return section;
    }

    private static void Attribute(List<byte> bytes, uint at, uint form)
    {
        Leb.U32(bytes, at);
        Leb.U32(bytes, form);
    }

    private static void Text(List<byte> bytes, string text)
    {
        bytes.AddRange(Encoding.UTF8.GetBytes(text));
        bytes.Add(0);
    }

    private static void U16(List<byte> bytes, ushort value)
    {
        bytes.Add((byte)value);
        bytes.Add((byte)(value >> 8));
    }

    private static void U32(List<byte> bytes, uint value)
    {
        bytes.Add((byte)value);
        bytes.Add((byte)(value >> 8));
        bytes.Add((byte)(value >> 16));
        bytes.Add((byte)(value >> 24));
    }
}

/// <summary>One wasm global per static field, in the order they are first used.</summary>
internal sealed class StaticFields
{
    private readonly Dictionary<int, int> _index = new();

    public int Count => _index.Count;

    public int IndexOf(FieldInfo field)
    {
        if (!_index.TryGetValue(field.MetadataToken, out var index))
        {
            index = _index.Count;
            _index[field.MetadataToken] = index;
        }
        return index;
    }
}

/// <summary>The fields of an object, four bytes each, in declaration order.</summary>
internal static class Fields
{
    private static readonly Dictionary<Type, Dictionary<int, int>> _maps = new();

    // Offset 0 holds the type id, so the first field is at offset 4.
    public static int Offset(FieldInfo field) => 4 + Map(field.DeclaringType!)[field.MetadataToken];

    public static int Size(Type type) => 4 + 4 * Map(type).Count;

    private static Dictionary<int, int> Map(Type type)
    {
        if (_maps.TryGetValue(type, out var known)) return known;

        var fields = type
            .GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .OrderBy(f => f.MetadataToken)
            .ToList();

        var map = new Dictionary<int, int>();
        for (var i = 0; i < fields.Count; i++) map[fields[i].MetadataToken] = 4 * i;
        _maps[type] = map;
        return map;
    }
}

/// <summary>The text of every ldstr, placed below the heap.</summary>
internal sealed class DataPool
{
    private readonly Dictionary<string, (int Offset, int Length)> _texts = new();
    private readonly List<(int Offset, byte[] Bytes)> _segments = new();
    private int _next = 16;

    public IReadOnlyList<(int Offset, byte[] Bytes)> Segments => _segments;

    public (int Offset, int Length) Add(string text)
    {
        if (_texts.TryGetValue(text, out var known)) return known;

        var bytes = Encoding.UTF8.GetBytes(text);
        if (_next + bytes.Length > 1024)
        {
            throw new NotSupportedException("The string data does not fit in the 1 KB area below the heap.");
        }

        var entry = (_next, bytes.Length);
        _segments.Add((_next, bytes));
        _texts[text] = entry;
        _next += bytes.Length;
        return entry;
    }
}

/// <summary>Builds the instruction bytes of one function body.</summary>
internal sealed class Code
{
    public List<byte> Bytes { get; } = new();

    public void Op(byte opcode) => Bytes.Add(opcode);

    public void LocalGet(int index)
    {
        Bytes.Add(0x20);
        Leb.U32(Bytes, (uint)index);
    }

    public void LocalSet(int index)
    {
        Bytes.Add(0x21);
        Leb.U32(Bytes, (uint)index);
    }

    public void I32Const(int value)
    {
        Bytes.Add(0x41);
        Leb.S32(Bytes, value);
    }

    // A memory argument is the alignment, as a power of two, then the offset.
    public void GlobalGet(int index)
    {
        Bytes.Add(0x23);
        Leb.U32(Bytes, (uint)index);
    }

    public void GlobalSet(int index)
    {
        Bytes.Add(0x24);
        Leb.U32(Bytes, (uint)index);
    }

    public void I32Load(int offset)
    {
        Bytes.Add(0x28);
        Leb.U32(Bytes, 2);
        Leb.U32(Bytes, (uint)offset);
    }

    public void I32Store(int offset)
    {
        Bytes.Add(0x36);
        Leb.U32(Bytes, 2);
        Leb.U32(Bytes, (uint)offset);
    }

    public void Call(int index)
    {
        Bytes.Add(0x10);
        Leb.U32(Bytes, (uint)index);
    }

    public void Drop() => Bytes.Add(0x1A);

    public void Return() => Bytes.Add(0x0F);

    public void Block()
    {
        Bytes.Add(0x02);
        Bytes.Add(0x40);
    }

    public void Loop()
    {
        Bytes.Add(0x03);
        Bytes.Add(0x40);
    }

    public void If()
    {
        Bytes.Add(0x04);
        Bytes.Add(0x40);
    }

    public void Else() => Bytes.Add(0x05);

    public void End() => Bytes.Add(0x0B);

    public void Br(int depth)
    {
        Bytes.Add(0x0C);
        Leb.U32(Bytes, (uint)depth);
    }

    public void BrTable(int[] labels, int fallback)
    {
        Bytes.Add(0x0E);
        Leb.U32(Bytes, (uint)labels.Length);
        foreach (var label in labels) Leb.U32(Bytes, (uint)label);
        Leb.U32(Bytes, (uint)fallback);
    }
}

/// <summary>Writes the variable length numbers the wasm format uses.</summary>
internal static class Leb
{
    public static void U32(List<byte> bytes, uint value)
    {
        do
        {
            var next = (byte)(value & 0x7F);
            value >>= 7;
            if (value != 0) next |= 0x80;
            bytes.Add(next);
        }
        while (value != 0);
    }

    public static void S32(List<byte> bytes, int value)
    {
        bool more;
        do
        {
            var next = (byte)(value & 0x7F);
            value >>= 7;
            more = !((value == 0 && (next & 0x40) == 0) || (value == -1 && (next & 0x40) != 0));
            if (more) next |= 0x80;
            bytes.Add(next);
        }
        while (more);
    }

    public static void String(List<byte> bytes, string text)
    {
        var data = Encoding.UTF8.GetBytes(text);
        U32(bytes, (uint)data.Length);
        bytes.AddRange(data);
    }
}
