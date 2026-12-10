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
2. `dotnet run` loads the assembly, reads each public static method body with
   `MethodBody.GetILAsByteArray()`, and writes the wasm binary itself: the type,
   import, function, export and code sections, with LEB128 numbers.
3. `test.mjs` starts the mini runtime, then the compiled module with
   `{ env: { memory: rt.memory } }`, and calls the exports.

IL and wasm are both stack machines, so most opcodes map one to one.

## Branches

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

## Opcodes that work

| IL | wasm |
| --- | --- |
| `ldarg.0`..`ldarg.3`, `ldarg.s` | `local.get` |
| `ldloc.0`..`ldloc.3`, `ldloc.s` | `local.get` |
| `stloc.0`..`stloc.3`, `stloc.s` | `local.set` |
| `ldc.i4.m1`, `ldc.i4.0`..`ldc.i4.8`, `ldc.i4.s`, `ldc.i4` | `i32.const` |
| `add`, `sub`, `mul`, `div` | `i32.add`, `i32.sub`, `i32.mul`, `i32.div_s` |
| `neg` | `0 - x` through a temp local |
| `dup`, `pop` | temp local, `drop` |
| `ceq`, `cgt`, `clt` | `i32.eq`, `i32.gt_s`, `i32.lt_s` |
| `br`, `br.s` | `pc = target`, `br $loop` |
| `brtrue`, `brfalse` | `if` / `else` around the `pc` write |
| `beq`, `bne.un`, `bgt`, `bge`, `blt`, `ble` and the unsigned forms | compare, then `if` / `else` |
| `call` | `call $index` |
| `ret` | `return` |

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
ok   runtime heap still works = 5
```

The generated module is 700 bytes for 11 methods.

## Limits

- **Ints only.** No `long`, `float`, `double`, objects, arrays or strings.
- **No `switch`.** It needs `br_table` on the IL side; the dispatch loop is
  already in place for it.
- **Build in Release.** A Debug build adds `nop` and `br.s` for the debugger.
- **No exceptions, no generics, no virtual calls, no delegates.**
- **The dispatch loop is slow.** Every block jump goes through `pc` and
  `br_table`. A relooper that emits `if` and `loop` directly would be faster.

## Next steps

1. `switch`, which is a small addition to the dispatch loop.
2. Objects: `newobj`, field loads and stores, and a type id in the heap header
   so the collector is precise.
3. Strings: `ldstr` and calls into the runtime's string functions.
4. A real entry point and a `Main` that the page can start.
