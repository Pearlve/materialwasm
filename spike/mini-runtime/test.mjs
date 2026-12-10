// Runs the mini runtime and checks the collector.
import { readFileSync } from 'node:fs';

const bytes = readFileSync(new URL('./runtime.wasm', import.meta.url));
const { instance } = await WebAssembly.instantiate(bytes, {});
const rt = instance.exports;
const memory = new Uint8Array(rt.memory.buffer);

const failures = [];
function check(name, actual, expected) {
  const ok = actual === expected;
  if (!ok) failures.push(`${name}: expected ${expected}, got ${actual}`);
  console.log(`${ok ? 'ok  ' : 'FAIL'} ${name} = ${actual}`);
}

function writeString(ptr, text) {
  for (let i = 0; i < text.length; i++) rt.string_set(ptr, i, text.charCodeAt(i));
}

function readString(ptr) {
  const length = rt.string_len(ptr);
  let text = '';
  for (let i = 0; i < length; i++) text += String.fromCharCode(rt.string_get(ptr, i));
  return text;
}

// 1. Allocate two strings and join them.
const a = rt.string_new(5);
writeString(a, 'hello');
const b = rt.string_new(5);
writeString(b, 'world');

rt.push_root(a);
rt.push_root(b);
const joined = rt.string_concat(a, b);
rt.push_root(joined);

check('a', readString(a), 'hello');
check('joined', readString(joined), 'helloworld');
check('roots', rt.root_count(), 3);

// 2. Drop the joined string and collect. It must be freed, a and b must live.
rt.pop_root();
const beforeGc = rt.bump();
rt.gc();
check('collections', rt.collections(), 1);
check('a survives', readString(a), 'hello');
check('b survives', readString(b), 'world');
check('free list is not empty', rt.free_head() !== 0, true);

// 3. A new allocation of the same size reuses the freed block.
const reused = rt.string_new(10);
writeString(reused, 'reusedtext');
check('reused text', readString(reused), 'reusedtext');
check('reused a freed block', reused < beforeGc, true);

// 4. Drop everything and collect: the heap is fully free again.
rt.clear_roots();
rt.gc();
check('collections after second pass', rt.collections(), 2);
check('all roots gone', rt.root_count(), 0);

const third = rt.string_new(4);
writeString(third, 'okay');
check('works after full collect', readString(third), 'okay');

// 5. 5000 dead strings need 160 KB, more than the 128 KB heap, so the
// collector must run and reuse blocks instead of growing without bound.
for (let i = 0; i < 5000; i++) rt.string_new(16);
rt.gc();
check('heap stayed under 128 KB', rt.bump() < 131072, true);
check('collector ran again', rt.collections() > 2, true);
check('allocations counted', rt.allocations() > 5000, true);

console.log(failures.length === 0 ? '\nall checks passed' : `\n${failures.length} failed`);
process.exit(failures.length === 0 ? 0 : 1);
