# Mini runtime: own heap, own collector, own corelib

The first slice of a runtime we own, written by hand in WebAssembly text. It has
no .NET runtime, no Mono and no closed compiler. The module is 1,236 bytes.

## Run it

```bash
cd spike/mini-runtime
npm install          # wabt, to assemble the .wat file
node build.mjs       # runtime.wat -> runtime.wasm
node test.mjs        # 15 checks
```

## What is inside

- **Heap.** Linear memory from 1024 bytes. Each block is `[size:u32][mark:u32]`
  followed by the payload. A payload pointer is the block start plus 8.
- **Allocator.** First fit in a free list, then a bump pointer, then a
  collection, then `memory.grow`.
- **Collector.** Mark and sweep. Roots sit on a small shadow stack. Marking is
  conservative: every payload word is treated as a possible pointer.
- **Corelib.** Strings: `string_new`, `string_len`, `string_get`, `string_set`,
  `string_concat` and `string_from`, which copies bytes from memory.
- **Objects and arrays.** `object_new(size)` returns a zeroed block, because a
  reused block keeps its old bytes. `array_new(len)` puts the length at offset 0
  and one four byte element after it.

## What the test proves

```
ok   joined = helloworld
ok   a survives = hello          # a rooted object is not collected
ok   reused a freed block = true # a dead block is reused
ok   heap stayed under 128 KB    # 5000 dead strings, no unbounded growth
```

## What is still missing

This is a toy. A real stack needs, in this order:

1. **Precise objects.** A type id in the header, so the collector walks fields
   instead of guessing. Arrays, structs and value types.
2. **A real corelib.** `List<T>`, `Dictionary<K,V>`, `StringBuilder`, boxing,
   exceptions and `try`/`catch` over wasm exception handling.
3. **A C# to wasm compiler.** Read the IL, map types, emit wasm, handle
   generics, virtual calls, delegates and `async`. This is the largest part and
   the reason NetWasm exists.
4. **Host imports.** `fetch` for HttpClient, a page-supplied environment, and
   the DOM calls the library needs.
5. **SDK integration.** An MSBuild target so `dotnet publish` produces the
   module.

## Honest estimate

NetWasm is a compiler, a CoreLib, a garbage collector and an SDK, built by a team
over years. A solo path to a toy compiler that runs simple programs is months of
work. LINQ, HttpClient and the rest of the BCL come much later, because they
need generics, delegates and a large part of the framework.

What we have today is step 1 of 5, and it works.
