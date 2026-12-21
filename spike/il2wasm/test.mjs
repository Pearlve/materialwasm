// Runs the compiled C# on the mini runtime.
import { readFileSync } from 'node:fs';

const runtimeBytes = readFileSync(new URL('../mini-runtime/runtime.wasm', import.meta.url));
const sampleBytes = readFileSync(new URL('./sample.wasm', import.meta.url));

const runtime = await WebAssembly.instantiate(runtimeBytes, {});
const rt = runtime.instance.exports;

// The compiled module imports the runtime's memory and its functions, so both
// share one heap and one collector.
const sample = await WebAssembly.instantiate(sampleBytes, {
  env: {
    memory: rt.memory,
    string_concat: rt.string_concat,
    string_len: rt.string_len,
    string_get: rt.string_get,
    string_from: rt.string_from,
    object_new: rt.object_new,
    array_new: rt.array_new,
  },
});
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

// A switch, lowered to a br_table.
check('Pick(0)', p.Pick(0), 10);
check('Pick(1)', p.Pick(1), 20);
check('Pick(2)', p.Pick(2), 30);
check('Pick(9)', p.Pick(9), -1);

// An object with a field, a constructor and a method.
check('Counted(3)', p.Counted(3), 7);

// Constructor arguments and a virtual call.
check('Areas()', p.Areas(), 19);

// A static field in a wasm global.
check('Tallied(2, 5)', p.Tallied(2, 5), 7);
check('Tallied(1, 1)', p.Tallied(1, 1), 2);

// An int array.
check('ArraySum(4)', p.ArraySum(4), 10);
check('ArraySum(0)', p.ArraySum(0), 0);

// Strings: Concat, Length and get_Chars.
check('JoinedLength()', p.JoinedLength(), 11);
check('TextChar(1)', p.TextChar(1), 98);

// A string the compiled code made, read back from the shared heap.
function readString(ptr) {
  const length = rt.string_len(ptr);
  let text = '';
  for (let i = 0; i < length; i++) text += String.fromCharCode(rt.string_get(ptr, i));
  return text;
}

check('Greeting()', readString(p.Greeting()), 'hi there');

// ---- DWARF line table ----
// A parser written from the DWARF 4 spec, not from the compiler, so a wrong
// table fails this check.
function uleb(bytes, pos) {
  let value = 0;
  let shift = 0;
  const start = pos;
  let byte;
  do {
    byte = bytes[pos++];
    value |= (byte & 0x7f) << shift;
    shift += 7;
  } while (byte & 0x80);
  return [value >>> 0, pos - start];
}

function sleb(bytes, pos) {
  let value = 0;
  let shift = 0;
  const start = pos;
  let byte;
  do {
    byte = bytes[pos++];
    value |= (byte & 0x7f) << shift;
    shift += 7;
  } while (byte & 0x80);
  if (shift < 32 && (byte & 0x40)) value |= -(1 << shift);
  return [value, pos - start];
}

function utf8(bytes, start, end) {
  return Buffer.from(bytes).toString('utf8', start, end);
}

function cstr(bytes, pos) {
  let end = pos;
  while (bytes[end] !== 0) end++;
  return [utf8(bytes, pos, end), end - pos + 1];
}

function u16(bytes, pos) {
  return bytes[pos] | (bytes[pos + 1] << 8);
}

function u32(bytes, pos) {
  return (bytes[pos] | (bytes[pos + 1] << 8) | (bytes[pos + 2] << 16) | (bytes[pos + 3] << 24)) >>> 0;
}

function wasmSections(bytes) {
  const sections = [];
  let pos = 8;
  while (pos < bytes.length) {
    const id = bytes[pos];
    const [size, sz] = uleb(bytes, pos + 1);
    const start = pos + 1 + sz;
    sections.push({ id, start, size });
    pos = start + size;
  }
  return sections;
}

function customName(bytes, section) {
  const [len, sz] = uleb(bytes, section.start);
  return utf8(bytes, section.start + sz, section.start + sz + len);
}

function functionImports(bytes, sections) {
  let count = 0;
  for (const section of sections) {
    if (section.id !== 2) continue;
    let pos = section.start;
    const [n, a] = uleb(bytes, pos);
    pos += a;
    for (let i = 0; i < n; i++) {
      const [ml, ma] = uleb(bytes, pos); pos += ma + ml;
      const [nl, na] = uleb(bytes, pos); pos += na + nl;
      const kind = bytes[pos++];
      if (kind === 0) { const [, b] = uleb(bytes, pos); pos += b; count++; }
      else if (kind === 1) { pos++; const [f, fn] = uleb(bytes, pos); pos += fn; const [, b] = uleb(bytes, pos); pos += b; if (f & 1) { const [, c] = uleb(bytes, pos); pos += c; } }
      else if (kind === 2) { const [f, fn] = uleb(bytes, pos); pos += fn; const [, b] = uleb(bytes, pos); pos += b; if (f & 1) { const [, c] = uleb(bytes, pos); pos += c; } }
      else { pos += 2; }
    }
  }
  return count;
}

function exportIndex(bytes, sections, name, imports) {
  for (const section of sections) {
    if (section.id !== 7) continue;
    let pos = section.start;
    const [n, a] = uleb(bytes, pos);
    pos += a;
    for (let i = 0; i < n; i++) {
      const [len, l] = uleb(bytes, pos); pos += l;
      const found = utf8(bytes, pos, pos + len); pos += len;
      const kind = bytes[pos++];
      const [index, x] = uleb(bytes, pos); pos += x;
      if (kind === 0 && found === name) return index - imports;
    }
  }
  return -1;
}

// Each body is its size ULEB, its locals, then its code. The code offset counts
// from the start of the code section content, which is what DWARF uses.
function codeBodies(bytes, section) {
  let pos = section.start;
  const base = section.start;
  const [n, a] = uleb(bytes, pos); pos += a;
  const bodies = [];
  for (let i = 0; i < n; i++) {
    const [size, s] = uleb(bytes, pos); pos += s;
    const bodyStart = pos;
    const [groups, g] = uleb(bytes, pos); pos += g;
    for (let j = 0; j < groups; j++) {
      const [, c] = uleb(bytes, pos); pos += c;
      pos += 1;
    }
    bodies.push({ code: pos - base, end: bodyStart - base + size });
    pos = bodyStart + size;
  }
  return bodies;
}

function parseLine(bytes, section) {
  // A custom section starts with its name, then the DWARF data.
  const [nameLength, nameSize] = uleb(bytes, section.start);
  let pos = section.start + nameSize + nameLength;
  const dataStart = pos;
  const unitLength = u32(bytes, pos);
  const unitEnd = dataStart + 4 + unitLength;
  pos += 4;
  const version = u16(bytes, pos); pos += 2;
  const headerLength = u32(bytes, pos); pos += 4;
  const headerEnd = pos + headerLength;
  pos++; // minimum instruction length
  pos++; // maximum operations per instruction
  pos++; // default_is_stmt
  pos += 2; // line_base and line_range: only special opcodes use them
  const opcodeBase = bytes[pos++];
  for (let i = 1; i < opcodeBase; i++) pos++; // standard opcode lengths
  while (pos < headerEnd && bytes[pos] !== 0) { const [, s] = cstr(bytes, pos); pos += s; }
  pos++; // end of include directories
  const files = [];
  while (pos < headerEnd && bytes[pos] !== 0) {
    const [name, s] = cstr(bytes, pos); pos += s;
    const [, d] = uleb(bytes, pos); pos += d;
    const [, m] = uleb(bytes, pos); pos += m;
    const [, z] = uleb(bytes, pos); pos += z;
    files.push(name);
  }
  pos = headerEnd; // the line program starts here

  const rows = [];
  let address = 0;
  let line = 1;
  let file = 1;
  while (pos < unitEnd) {
    const op = bytes[pos++];
    // The compiler writes only these opcodes. Any other opcode is a bug in
    // the writer, so stop instead of guessing what it means.
    if (op === 0) {
      const [len, l] = uleb(bytes, pos); pos += l;
      const subEnd = pos + len;
      if (bytes[pos] !== 1) throw new Error(`the line program uses extended opcode ${bytes[pos]}`);
      rows.push({ address, file, line, end: true });
      address = 0; line = 1; file = 1; // the next sequence starts fresh
      pos = subEnd;
    } else if (op === 1) {
      rows.push({ address, file, line, end: false });
    } else if (op === 2) {
      const [d, s] = uleb(bytes, pos); pos += s; address += d;
    } else if (op === 3) {
      const [d, s] = sleb(bytes, pos); pos += s; line += d;
    } else if (op === 4) {
      const [f, s] = uleb(bytes, pos); pos += s; file = f;
    } else {
      throw new Error(`the line program uses opcode ${op}`);
    }
  }

  return { version, files, rows };
}

const source = readFileSync(new URL('./sample/Program.cs', import.meta.url), 'utf8').split(/\r?\n/);
const lineOf = (part) => source.findIndex((line) => line.includes(part)) + 1;

const sections = wasmSections(sampleBytes);
const custom = (name) => sections.find((s) => s.id === 0 && customName(sampleBytes, s) === name);
const lineSection = custom('.debug_line');

check('a .debug_line section is in the module', lineSection !== undefined, true);
check('a .debug_info section is in the module', custom('.debug_info') !== undefined, true);
check('a .debug_abbrev section is in the module', custom('.debug_abbrev') !== undefined, true);

const table = parseLine(sampleBytes, lineSection);
check('the line table is DWARF version 4', table.version, 4);
check('every row names sample/Program.cs',
  table.rows.every((r) => table.files[r.file - 1].endsWith('sample/Program.cs')), true);
check('each sequence is in address order',
  table.rows.every((r, i) => i === 0 || table.rows[i - 1].end || table.rows[i - 1].address <= r.address), true);
check('the table ends with an end_sequence row',
  table.rows.length > 0 && table.rows[table.rows.length - 1].end, true);

const imports = functionImports(sampleBytes, sections);
const bodies = codeBodies(sampleBytes, sections.find((s) => s.id === 10));

function linesIn(fn) {
  const body = bodies[exportIndex(sampleBytes, sections, fn, imports)];
  return new Set(table.rows
    .filter((r) => !r.end && r.address >= body.code && r.address < body.end)
    .map((r) => r.line));
}

check('Add maps to its C# line', linesIn('Add').has(lineOf('public static int Add(int a, int b)')), true);
check('Pick maps to its first two cases',
  linesIn('Pick').has(lineOf('case 0: return 10;')) && linesIn('Pick').has(lineOf('case 1: return 20;')), true);
check('Pick maps to its last case and its default',
  linesIn('Pick').has(lineOf('case 2: return 30;')) && linesIn('Pick').has(lineOf('default: return -1;')), true);
check('Counted maps to its object creation',
  linesIn('Counted').has(lineOf('var counter = new Counter();')), true);
check('Areas maps to its virtual calls',
  linesIn('Areas').has(lineOf('return a.Area() + b.Area();')), true);
check('ArraySum maps to its array loop',
  linesIn('ArraySum').has(lineOf('var values = new int[n];')), true);
check('Tallied maps to its static field calls',
  linesIn('Tallied').has(lineOf('Tally.Reset();')), true);

// The runtime still works after the compiled code ran, on the same memory.
const text = rt.string_new(5);
for (let i = 0; i < 5; i++) rt.string_set(text, i, 'heap!'.charCodeAt(i));
check('runtime heap still works', rt.string_len(text), 5);

console.log(failures.length === 0 ? '\nall checks passed' : `\n${failures.length} failed`);
process.exit(failures.length === 0 ? 0 : 1);
