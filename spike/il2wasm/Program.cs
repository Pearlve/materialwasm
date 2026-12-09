using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

// A small C# to wasm compiler.
// It reads the IL of every public static method in an assembly and writes one
// binary wasm module. No text form and no assembler are needed.
//
// Branches: IL branches are unstructured, wasm control flow is structured. The
// compiler splits the method into basic blocks and runs them from a dispatch
// loop, so any branch pattern works.

var assemblyPath = args.Length > 0 ? args[0] : "sample/bin/Release/net11.0/Sample.dll";
var outputPath = args.Length > 1 ? args[1] : "sample.wasm";

var assembly = Assembly.LoadFrom(Path.GetFullPath(assemblyPath));
var methods = assembly.GetTypes()
    .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
    .Where(method => method.GetMethodBody() is not null)
    .ToList();

var index = new Dictionary<MethodBase, int>();
for (var i = 0; i < methods.Count; i++) index[methods[i]] = i;

var builder = new WasmBuilder();
foreach (var method in methods) builder.Add(method, index);

var bytes = builder.Build();
File.WriteAllBytes(outputPath, bytes);
Console.WriteLine($"{methods.Count} methods -> {outputPath} ({bytes.Length} bytes)");

/// <summary>Collects the compiled functions and writes the wasm binary.</summary>
internal sealed class WasmBuilder
{
    private readonly List<CompiledFunction> _functions = new();

    public void Add(MethodInfo method, Dictionary<MethodBase, int> index) =>
        _functions.Add(new FunctionCompiler(method, index).Compile());

    public byte[] Build()
    {
        var module = new List<byte> { 0x00, 0x61, 0x73, 0x6D, 0x01, 0x00, 0x00, 0x00 };

        // One type per distinct parameter count. Every function returns i32.
        var types = _functions.Select(f => f.ParameterCount).Distinct().OrderBy(c => c).ToList();
        var typeIndex = types.Select((count, i) => (count, i)).ToDictionary(p => p.count, p => p.i);

        var typeSection = new List<byte>();
        Leb.U32(typeSection, (uint)types.Count);
        foreach (var count in types)
        {
            typeSection.Add(0x60);
            Leb.U32(typeSection, (uint)count);
            for (var i = 0; i < count; i++) typeSection.Add(0x7F);
            Leb.U32(typeSection, 1);
            typeSection.Add(0x7F);
        }
        Section(module, 1, typeSection);

        // Import env.memory, so the compiled code shares the runtime heap.
        var importSection = new List<byte>();
        Leb.U32(importSection, 1);
        Leb.String(importSection, "env");
        Leb.String(importSection, "memory");
        importSection.Add(0x02);
        importSection.Add(0x00);
        Leb.U32(importSection, 2);
        Section(module, 2, importSection);

        var functionSection = new List<byte>();
        Leb.U32(functionSection, (uint)_functions.Count);
        foreach (var function in _functions) Leb.U32(functionSection, (uint)typeIndex[function.ParameterCount]);
        Section(module, 3, functionSection);

        var exportSection = new List<byte>();
        Leb.U32(exportSection, (uint)_functions.Count);
        for (var i = 0; i < _functions.Count; i++)
        {
            Leb.String(exportSection, _functions[i].Name);
            exportSection.Add(0x00);
            Leb.U32(exportSection, (uint)i);
        }
        Section(module, 7, exportSection);

        var codeSection = new List<byte>();
        Leb.U32(codeSection, (uint)_functions.Count);
        foreach (var function in _functions)
        {
            var body = new List<byte>();
            Leb.U32(body, 1);
            Leb.U32(body, (uint)function.LocalCount);
            body.Add(0x7F);
            body.AddRange(function.Body);

            Leb.U32(codeSection, (uint)body.Count);
            codeSection.AddRange(body);
        }
        Section(module, 10, codeSection);

        return module.ToArray();
    }

    private static void Section(List<byte> module, byte id, List<byte> content)
    {
        module.Add(id);
        Leb.U32(module, (uint)content.Count);
        module.AddRange(content);
    }
}

internal sealed record CompiledFunction(string Name, int ParameterCount, int LocalCount, byte[] Body);

internal sealed record Instruction(int Offset, byte Opcode, byte Second, int Operand, int Length);

/// <summary>Compiles one method into a wasm function body.</summary>
internal sealed class FunctionCompiler
{
    private readonly MethodInfo _method;
    private readonly Dictionary<MethodBase, int> _index;
    private readonly byte[] _il;
    private readonly int _parameterCount;
    private readonly int _localCount;
    private readonly int _temp;
    private readonly int _pc;
    private readonly Code _code = new();
    private readonly List<Instruction> _instructions = new();
    private List<int> _boundaries = new();
    private Dictionary<int, int> _blockOf = new();

    public FunctionCompiler(MethodInfo method, Dictionary<MethodBase, int> index)
    {
        _method = method;
        _index = index;
        var body = method.GetMethodBody()!;
        _il = body.GetILAsByteArray()!;
        _parameterCount = method.GetParameters().Length;
        _localCount = body.LocalVariables.Count;
        _temp = _parameterCount + _localCount;
        _pc = _temp + 1;
    }

    public CompiledFunction Compile()
    {
        Decode();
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

        return new CompiledFunction(_method.Name, _parameterCount, _localCount + 2, _code.Bytes.ToArray());
    }

    private void Decode()
    {
        var position = 0;
        while (position < _il.Length)
        {
            var start = position;
            var opcode = _il[position++];
            byte second = 0;
            var operand = 0;

            switch (opcode)
            {
                case 0xFE:
                    second = _il[position++];
                    break;

                case 0x0E or 0x11 or 0x13: // ldarg.s, ldloc.s, stloc.s: unsigned byte
                    operand = _il[position++];
                    break;

                case 0x1F: // ldc.i4.s: signed byte
                    operand = (sbyte)_il[position++];
                    break;

                case 0x20 or 0x28 or 0x38 or 0x39 or 0x3A or >= 0x3B and <= 0x44: // int32 operand
                    operand = BitConverter.ToInt32(_il, position);
                    position += 4;
                    break;

                case >= 0x2B and <= 0x37: // short branches: signed byte
                    operand = (sbyte)_il[position++];
                    break;

                case 0x45: // switch
                    var cases = BitConverter.ToInt32(_il, position);
                    position += 4 + cases * 4;
                    break;
            }

            _instructions.Add(new Instruction(start, opcode, second, operand, position - start));
        }
    }

    private void ComputeBlocks()
    {
        var starts = new SortedSet<int> { 0 };
        foreach (var instruction in _instructions)
        {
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

        foreach (var instruction in instructions)
        {
            if (ReferenceEquals(instruction, last) && IsBranch(instruction.Opcode)) continue;
            EmitInstruction(instruction);
        }

        if (last is null)
        {
            SetPcAndLoop(block + 1, block);
            return;
        }

        if (last.Opcode == 0x2A) return; // ret already emitted

        if (IsBranch(last.Opcode)) EmitBranch(last, block);
        else SetPcAndLoop(block + 1, block);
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

    private void EmitInstruction(Instruction instruction)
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

            case 0x28: // call
            {
                var target = _method.Module.ResolveMethod(BitConverter.ToInt32(_il, instruction.Offset + 1))
                    ?? throw new NotSupportedException($"Cannot resolve method token at {instruction.Offset}.");
                if (!_index.TryGetValue(target, out var targetIndex))
                {
                    throw new NotSupportedException($"Call to {target.Name} is not in this module.");
                }
                _code.Call(targetIndex);
                break;
            }

            case 0x2A: // ret
                _code.Return();
                break;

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

            case 0x65: // neg
                _code.LocalSet(_temp);
                _code.I32Const(0);
                _code.LocalGet(_temp);
                _code.Op(0x6B);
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

            case 0x45: // switch
                throw new NotSupportedException($"switch at {instruction.Offset} is not supported yet.");

            default:
                throw new NotSupportedException(
                    $"IL 0x{opcode:X2} at {instruction.Offset} in {_method.Name} is not supported yet.");
        }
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
