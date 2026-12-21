# Il2Wasm: a small C# to WebAssembly compiler

It reads the IL of a compiled C# assembly and writes one **binary wasm file**
directly. There is no text form and no assembler step. The module imports the
memory of the mini runtime, so compiled code and the collector share one heap.

This is the same model as NetWasm: Roslyn emits the CIL, and the compiler turns
that CIL into wasm. No .NET runtime goes to the browser. The core library and
the collector are ours, in `spike/mini-runtime`.

## Run it

```bash
cd spike/il2wasm
npm test        # build the sample, compile it to sample.wasm, run it
```

The compile step is one command:

```bash
dotnet run -- sample/bin/Release/net11.0/Sample.dll sample.wasm
```

## How it works

1. `dotnet build sample -c Release` compiles the tiny C# program.
2. `dotnet run` loads the assembly, reads each method body with
   `MethodBody.GetILAsByteArray()`, and writes the wasm binary itself: the type,
   import, function, global, export, code and data sections, then the DWARF
   custom sections, with LEB128 numbers.
3. `test.mjs` starts the mini runtime, then the compiled module with the runtime
   memory and functions as its imports, and calls the exports.

IL and wasm are both stack machines, so most opcodes map one to one.

## Branches and switch

IL branches are unstructured. wasm control flow is structured. The compiler
splits each method into basic blocks at every branch target, then runs the
blocks from a dispatch loop:

```wat
(block $exit
  (loop $loop
    (block $b0 (block $b1 (block $b2
      local.get $pc
      br_table $b0 $b1 $b2 $exit
    ) ;; end $b2
      ;; code for block 2
    ) ;; end $b1
      ;; code for block 1
    ) ;; end $b0
      ;; code for block 0
  )
)
```

Each block ends with `pc = <next block>` and `br $loop`, or with `return`. This
handles `if`, `else`, `while`, `for` and `do` without a relooper.

A `switch` gets one block per case, chosen with a `br_table` at the switch site.
Each case block sets `pc` and jumps back to the dispatch loop, so a case may be
before or after the switch.

## Objects, strings and arrays

- **Objects.** Offset 0 of an object holds its type id. A field takes four bytes
  after it, in declaration order. `newobj` calls `object_new(size)`, which returns
  a zeroed block, writes the type id, then runs the constructor on the object with
  its arguments. `ldfld` and `stfld` are `i32.load` and `i32.store` at the field
  offset.
- **Virtual calls.** A virtual `callvirt` goes through a wrapper function with the
  same parameters. The wrapper reads the type id at offset 0 and calls the override
  for that type, among the types the module constructs.
- **Static fields.** Each one is a mutable i32 wasm global, in the order it is
  first used. It starts at zero, and a static constructor is not run.
- **Strings.** `ldstr` puts the UTF-8 text in the data section, below the heap.
  At run time it calls `string_from(offset, length)`, which copies the bytes into
  a new string. `String.Concat`, `String.Length` and `String[index]` call the
  runtime.
- **Arrays.** `newarr` calls `array_new(length)`. The length sits at offset 0 and
  the elements follow, four bytes each. `ldlen`, `ldelem.i4` and `stelem.i4` read
  and write them.

## Debugging

The compiler reads the portable PDB beside the assembly and writes DWARF 4 line
tables, so a debugger maps wasm offsets to C# lines:

- `.debug_line` maps code addresses to lines of `sample/Program.cs`. An address
  counts from the function count at the start of the code section, as the
  WebAssembly DWARF convention says. Each method has its own sequence, so code
  outside a method has no line.
- `.debug_info` holds one compile unit: the source name, the directory, the
  range of the code, and one subprogram per method with its name and code range.
- `.debug_abbrev` describes those entries.

A real consumer agrees. `wasm-tools addr2line --code-section-relative
sample.wasm 693` prints `Program.Pick H:/.../sample/Program.cs:63:0`, and
`llvm-objdump -S` and `llvm-symbolizer` read the sections with no warning.

To use it:

- **Chrome or Edge:** install the C/C++ DevTools Support (DWARF) extension. The
  Sources panel then shows the C# file.
- **VS Code:** install `ms-vscode.wasm-dwarf-debugging`, then start the page with
  the JavaScript debugger. A breakpoint in `Program.cs` stops the wasm.

The test parses `.debug_line` with its own reader, written from the DWARF 4 spec,
and checks that `Add`, `Pick`, `Counted`, `Areas`, `ArraySum` and `Tallied` map to
their C# lines. The reader accepts only the opcodes the compiler writes: `copy`,
`advance_pc`, `advance_line`, `set_file` and `end_sequence`. Any other opcode
stops the test.

## Opcodes that work

| IL | wasm |
| --- | --- |
| `ldarg.0`..`ldarg.3`, `ldarg.s` | `local.get` |
| `ldloc.0`..`ldloc.3`, `ldloc.s` | `local.get` |
| `stloc.0`..`stloc.3`, `stloc.s` | `local.set` |
| `ldc.i4.m1`, `ldc.i4.0`..`ldc.i4.8`, `ldc.i4.s`, `ldc.i4` | `i32.const` |
| `ldnull` | `i32.const 0` |
| `add`, `sub`, `mul`, `div` | `i32.add`, `i32.sub`, `i32.mul`, `i32.div_s` |
| `neg` | `0 - x` through a temp local |
| `dup`, `pop` | temp local, `drop` |
| `conv.i4`, `conv.u4`, `conv.i` | nothing: the value is already 32 bits |
| `ceq`, `cgt`, `clt` | `i32.eq`, `i32.gt_s`, `i32.lt_s` |
| `br`, `br.s` | `pc = target`, `br $loop` |
| `brtrue`, `brfalse` | `if` / `else` around the `pc` write |
| `beq`, `bne.un`, `bgt`, `bge`, `blt`, `ble` and the unsigned forms | compare, then `if` / `else` |
| `switch` | `br_table` over one block per case |
| `call`, `callvirt` | `call` to a local function or a runtime import; a virtual `callvirt` calls its wrapper |
| `newobj` | `object_new`, the type id, then the constructor with its arguments |
| `ldfld`, `stfld` | `i32.load`, `i32.store` at the field offset |
| `ldsfld`, `stsfld` | `global.get`, `global.set` |
| `newarr`, `ldlen`, `ldelem.i4`, `stelem.i4` | `array_new`, `i32.load`, `i32.load`, `i32.store` |
| `ldstr` | `string_from` over the data section |
| `ret` | `return`, with a 0 for a void method |

## Result

```
ok   Add(2, 3) = 5
ok   MulAdd(2, 3, 4) = 10
ok   Average(4, 6) = 5
ok   Combo(2, 3) = 10
ok   Local(4) = 10
ok   Negate(7) = -7
ok   Greater(5, 3) = 1
ok   Greater(3, 5) = 0
ok   Max(3, 7) = 7
ok   Max(9, 2) = 9
ok   Abs(-5) = 5
ok   Abs(4) = 4
ok   Sum(5) = 10
ok   Sum(0) = 0
ok   Factorial(5) = 120
ok   Factorial(1) = 1
ok   Pick(0) = 10
ok   Pick(1) = 20
ok   Pick(2) = 30
ok   Pick(9) = -1
ok   Counted(3) = 7
ok   Areas() = 19
ok   Tallied(2, 5) = 7
ok   Tallied(1, 1) = 2
ok   ArraySum(4) = 10
ok   ArraySum(0) = 0
ok   JoinedLength() = 11
ok   TextChar(1) = 98
ok   Greeting() = hi there
ok   a .debug_line section is in the module = true
ok   a .debug_info section is in the module = true
ok   a .debug_abbrev section is in the module = true
ok   the line table is DWARF version 4 = 4
ok   every row names sample/Program.cs = true
ok   each sequence is in address order = true
ok   the table ends with an end_sequence row = true
ok   Add maps to its C# line = true
ok   Pick maps to its first two cases = true
ok   Pick maps to its last case and its default = true
ok   Counted maps to its object creation = true
ok   Areas maps to its virtual calls = true
ok   ArraySum maps to its array loop = true
ok   Tallied maps to its static field calls = true
ok   runtime heap still works = 5
```

The generated module is 3,737 bytes for 31 functions: 30 methods and one virtual
wrapper. The DWARF sections are about 1,450 bytes of that.

## Limits

- **Ints only.** No `long`, `float`, `double`, structs or value types.
- **One field type.** Every field is four bytes, so a field that holds a pointer
  works and a field that holds a `long` does not.
- **Static fields start at zero.** A static constructor is not run, and a static
  field of another assembly is not supported.
- **No generics, delegates, exceptions or `async`.**
- **Virtual calls see only this module's types.** The wrapper picks the override
  by the type id of the object, over the types the module constructs. Explicit
  interface implementations are not dispatched.
- **Arrays of `int` only.**
- **Strings are bytes.** `ldstr` copies UTF-8 bytes, so a character above 127
  takes more than one slot.
- **Build in Release.** A Debug build adds `nop` and `br.s` for the debugger.
- **The dispatch loop is slow.** Every block jump goes through `pc` and
  `br_table`. A relooper that emits `if` and `loop` directly would be faster.
- **No variable entries.** The DWARF has a subprogram per method, so a debugger
  shows C# lines and method names, but not locals or parameters.

## Next steps

1. Static constructors, so a static field can start with a value.
2. Delegates, and virtual calls through interfaces.
3. Exceptions over wasm exception handling.
4. Generics, which the Razor output needs.
5. Variable DIEs, so a debugger shows locals and parameters.
