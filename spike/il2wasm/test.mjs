// Runs the compiled C# on the mini runtime.
import { readFileSync } from 'node:fs';

const runtimeBytes = readFileSync(new URL('../mini-runtime/runtime.wasm', import.meta.url));
const sampleBytes = readFileSync(new URL('./sample.wasm', import.meta.url));

const runtime = await WebAssembly.instantiate(runtimeBytes, {});
const rt = runtime.instance.exports;

// The compiled module imports the runtime's memory, so both share one heap.
const sample = await WebAssembly.instantiate(sampleBytes, { env: { memory: rt.memory } });
const p = sample.instance.exports;

const failures = [];
function check(name, actual, expected) {
  const ok = actual === expected;
  if (!ok) failures.push(`${name}: expected ${expected}, got ${actual}`);
  console.log(`${ok ? 'ok  ' : 'FAIL'} ${name} = ${actual}`);
}

check('Add(2, 3)', p.Add(2, 3), 5);
check('MulAdd(2, 3, 4)', p.MulAdd(2, 3, 4), 10);
check('Average(4, 6)', p.Average(4, 6), 5);
check('Combo(2, 3)', p.Combo(2, 3), 10);
check('Local(4)', p.Local(4), 10);
check('Negate(7)', p.Negate(7), -7);
check('Greater(5, 3)', p.Greater(5, 3), 1);
check('Greater(3, 5)', p.Greater(3, 5), 0);

// Branches.
check('Max(3, 7)', p.Max(3, 7), 7);
check('Max(9, 2)', p.Max(9, 2), 9);
check('Abs(-5)', p.Abs(-5), 5);
check('Abs(4)', p.Abs(4), 4);

// Loops.
check('Sum(5)', p.Sum(5), 10);
check('Sum(0)', p.Sum(0), 0);
check('Factorial(5)', p.Factorial(5), 120);
check('Factorial(1)', p.Factorial(1), 1);

// The runtime still works after the compiled code ran, on the same memory.
const text = rt.string_new(5);
for (let i = 0; i < 5; i++) rt.string_set(text, i, 'heap!'.charCodeAt(i));
check('runtime heap still works', rt.string_len(text), 5);

console.log(failures.length === 0 ? '\nall checks passed' : `\n${failures.length} failed`);
process.exit(failures.length === 0 ? 0 : 1);
