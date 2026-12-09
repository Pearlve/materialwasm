# Il2Wasm: a small C# to WebAssembly compiler

It reads the IL of a compiled C# assembly and writes one wasm module. The module
imports the memory of the mini runtime, so compiled code and the collector share
one heap.

## Run it

```bash
cd spike/il2wasm
npm install
npm test        # build the sample, compile it, assemble it, run it
```

## How it works

1. `dotnet build sample -c Release` compiles the tiny C# program.
2. `dotnet run -- sample/bin/Release/net11.0/Sample.dll sample.wat` loads the
   assembly, reads each public static method body with
   `MethodBody.GetILAsByteArray()`, and writes wasm text.
3. `assemble.mjs` turns the text into `sample.wasm` with wabt.
4. `test.mjs` starts the mini runtime, then the compiled module with
   `{ env: { memory: rt.memory } }`, and calls the exports.

IL and wasm are both stack machines, so most opcodes map one to one.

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
| `call` | `call $Name` |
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
ok   runtime heap still works = 5
```

The generated module is 216 bytes.

## Limits

- **No branches.** `br`, `br.s`, `brtrue` and `brfalse` are not supported, so
  `if`, `while` and `for` fail. This is the next big step: IL branches are
  unstructured, wasm control flow is structured, so the compiler needs a
  control-flow graph and a relooper.
- **Build in Release.** A Debug build adds `nop` and `br.s` for the debugger, so
  the compiler stops with `IL 0x2B ... is not supported yet`.
- **Ints only.** No `long`, `float`, `double`, objects, arrays or strings.
- **No exceptions, no generics, no virtual calls, no delegates.**

## Next steps

1. Branches: build a control-flow graph, then emit `block`/`loop`/`if` or a
   dispatch loop with `br_table`.
2. Objects: `newobj`, field loads and stores, and a type id in the heap header
   so the collector is precise.
3. Strings: `ldstr` and calls into the runtime's string functions.
4. A real entry point and a `Main` that the page can start.
