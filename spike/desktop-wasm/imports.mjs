// Dump the type of every import of a wasm module.
import fs from "node:fs";

const bytes = fs.readFileSync(process.argv[2]);
let p = 8;

function uleb() {
  let result = 0, shift = 0, b;
  do { b = bytes[p++]; result |= (b & 0x7f) << shift; shift += 7; } while (b & 0x80);
  return result >>> 0;
}
function sleb() {
  let result = 0, shift = 0, b;
  do { b = bytes[p++]; result |= (b & 0x7f) << shift; shift += 7; } while (b & 0x80);
  if (shift < 32 && (b & 0x40)) result |= -(1 << shift);
  return result;
}
function str() {
  const n = uleb();
  const s = bytes.subarray(p, p + n).toString("utf8");
  p += n;
  return s;
}
const val = (t) => ({ 0x7f: "i32", 0x7e: "i64", 0x7d: "f32", 0x7c: "f64" }[t] || "0x" + t.toString(16));

const types = [];
const out = [];
while (p < bytes.length) {
  const id = bytes[p++];
  const size = uleb();
  const end = p + size;
  if (id === 1) {
    const n = uleb();
    for (let i = 0; i < n; i++) {
      p++; // func
      const np = uleb();
      const ps = [];
      for (let j = 0; j < np; j++) ps.push(val(bytes[p++]));
      const nr = uleb();
      const rs = [];
      for (let j = 0; j < nr; j++) rs.push(val(bytes[p++]));
      types.push(`(${ps.join(", ")}) -> (${rs.join(", ")})`);
    }
  } else if (id === 2) {
    const n = uleb();
    for (let i = 0; i < n; i++) {
      const mod = str();
      const name = str();
      const kind = bytes[p++];
      if (kind === 0) {
        const ti = uleb();
        out.push(`${mod}.${name} ${types[ti]}`);
      } else {
        // table, memory, global: skip
        if (kind === 1) { p++; const fl = uleb(); if (fl & 1) uleb(); uleb(); }
        else if (kind === 2) { const fl = uleb(); uleb(); if (fl & 1) uleb(); }
        else if (kind === 3) { p++; p++; }
        out.push(`${mod}.${name} <kind ${kind}>`);
      }
    }
  }
  p = end;
}
console.log(out.join("\n"));
