// Control check: run the same .wasm in Node (V8, no browser) with the same stub
// dom_* imports. V8 accepts the legacy wasm exceptions that the stock build uses,
// so this shows whether a trap comes from the stub values or from the build.
//
// Usage: node node-host.mjs path/to/app.wasm

import fs from "node:fs";

const path = process.argv[2];
const bytes = fs.readFileSync(path);
const module = new WebAssembly.Module(bytes);

let memory = null;
let scratch = 0, size = 0, needed = 0;
let start = -1;
let nextHandle = 1, nextSub = 1;
const elements = new Map();
const texts = new Map();
const tags = {};
const calls = {};
const timers = [];
const mounts = [];
const logs = [], errors = [];
const envReads = [], fetches = [];
let theme = null, accent = null;
const recent = [];

let total = 0;
const trace = (s) => {
  recent.push(s); if (recent.length > 30) recent.shift();
  total++;
  if (total % 4000 === 0) console.log("[hb " + (performance.now() / 1000).toFixed(1) + "s] calls=" + total + " els=" + elements.size + " texts=" + texts.size + " last=" + s + " top=" + Object.entries(calls).sort((a, b) => b[1] - a[1]).slice(0, 5).map(([k, v]) => k + " " + v).join(", "));
};
const count = (n) => { calls[n] = (calls[n] || 0) + 1; trace(n); };
const decoder = new TextDecoder();
function cstr(ptr) {
  if (!ptr) return "";
  const buf = new Uint8Array(memory.buffer);
  let end = ptr;
  while (end < buf.length && buf[end] !== 0) end++;
  return decoder.decode(buf.subarray(ptr, end));
}
function write(text) {
  needed = 0;
  if (!scratch) return 0;
  const data = new TextEncoder().encode(text);
  const room = size - 1;
  if (data.length > room) needed = data.length + 1;
  const fit = Math.min(data.length, room);
  new Uint8Array(memory.buffer).set(data.subarray(0, fit), scratch);
  new Uint8Array(memory.buffer)[scratch + fit] = 0;
  return scratch;
}

const env = {
  dom_init(a, b) { scratch = a; size = b; count("dom_init"); },
  dom_envValue(p) { const k = cstr(p); if (envReads.length < 10) envReads.push(k); return write(k === "MODE" || k === "ENV" ? "development" : ""); },
  dom_needed() { return needed; },
  dom_log(p) { const t = cstr(p); logs.push(t); console.log("  [wasm log] " + t); },
  dom_error(p) { const t = cstr(p); errors.push(t); console.log("  [wasm ERR] " + t); },
  dom_set_start(s) { start = s; console.log("  [host] dom_set_start(" + s + ")"); },
  dom_create(tp, cp) {
    const tag = cstr(tp), cls = cstr(cp), h = nextHandle++;
    elements.set(h, [tag, cls]); tags[tag] = (tags[tag] || 0) + 1;
    trace("create " + tag + "." + cls + " #" + h);
    return h;
  },
  dom_setText(h, p) { const t = cstr(p); texts.set(h, t); count("dom_setText"); trace("= " + t.slice(0, 40)); },
  dom_setAttr() { count("dom_setAttr"); },
  dom_mount(sel, el) { mounts.push([cstr(sel), el]); count("dom_mount"); },
  dom_after(ms, cb, id) { timers.push([cb, id]); count("dom_after"); },
  dom_on() { count("dom_on"); return nextSub++; },
  dom_onKey() { count("dom_onKey"); return nextSub++; },
  dom_onOpen() { count("dom_onOpen"); return nextSub++; },
  dom_onValue() { count("dom_onValue"); return nextSub++; },
  dom_onSubmit() { count("dom_onSubmit"); return nextSub++; },
  dom_childHeights() { count("dom_childHeights"); return write(""); },
  dom_clientHeightOf() { count("dom_clientHeightOf"); return 0; },
  dom_scrollHeightOf() { count("dom_scrollHeightOf"); return 0; },
  dom_scrollTopOf() { count("dom_scrollTopOf"); return 0; },
  dom_getStorage() { count("dom_getStorage"); return write(""); },
  dom_copyText() { count("dom_copyText"); return 1; },
  dom_setTheme(p) { theme = cstr(p); count("dom_setTheme"); },
  dom_setAccent(p) { accent = cstr(p); count("dom_setAccent"); },
  dom_setControlSize() { count("dom_setControlSize"); },
  dom_setThemeOption() { count("dom_setThemeOption"); },
  dom_setStorage() { count("dom_setStorage"); },
  dom_setValue() { count("dom_setValue"); },
  dom_focus() { count("dom_focus"); },
  dom_prepend() { count("dom_prepend"); },
  dom_insertAfter() { count("dom_insertAfter"); },
  dom_remove() { count("dom_remove"); },
  dom_removeAttr() { count("dom_removeAttr"); },
  dom_release() { count("dom_release"); },
  dom_off() { count("dom_off"); },
  dom_scrollTop() { count("dom_scrollTop"); },
  dom_scrollToEnd() { count("dom_scrollToEnd"); },
  dom_fetch(m, u) { fetches.push(cstr(m) + " " + cstr(u)); count("dom_fetch"); },
  dom_fetchRead() { count("dom_fetchRead"); return 0; },
  dom_fetchHeader() { count("dom_fetchHeader"); return 0; },
  dom_fetchClose() { count("dom_fetchClose"); },
  RhpInitializeStackTraceIpMap() { count("RhpInitializeStackTraceIpMap"); },
  dom_envMode() { return write("development"); },
  dom_addClass() { count("dom_addClass"); },
  dom_removeClass() { count("dom_removeClass"); },
  dom_toggleClass() { count("dom_toggleClass"); },
  dom_hasClass() { return 0; },
  dom_style() { count("dom_style"); },
  dom_append() { count("dom_append"); },
  dom_insertBefore() { count("dom_insertBefore"); },
  dom_onData() { return nextSub++; },
  dom_setHtml() { count("dom_setHtml"); },
  abort() { throw new Error("wasm called abort"); },
  emscripten_get_heap_max() { return 0x7fffffff; },
  RhpGetBiasedWasmFunctionIndexForFunctionPointer() { return 0; },
  RhpGetCurrentBrowserThreadStackTrace() { return 0; },
  SystemJS_RandomBytes(p, n) { new Uint8Array(memory.buffer).set(crypto.getRandomValues(new Uint8Array(n)), p); return 0; },
  emscripten_async_call(f, a, d) { timers.push([f, a]); count("async_call"); },
  emscripten_date_now() { return Date.now(); },
  _emscripten_get_now_is_monotonic() { return 1; },
  emscripten_get_now() { return performance.now(); },
  emscripten_resize_heap(req) {
    const cur = memory.buffer.byteLength;
    if (req <= cur) return 1;
    const pages = Math.ceil((req - cur) / 65536);
    try { memory.grow(pages); return 1; } catch { return 0; }
  },
  __syscall_fcntl64() { return -1; },
  __syscall_openat() { return -1; },
  __syscall_fstat64() { return -1; },
  __syscall_stat64() { return -1; },
  __syscall_newfstatat() { return -1; },
  __syscall_lstat64() { return -1; },
  __syscall_getcwd() { return -1; },
  __syscall_fadvise64() { return -1; },
  __syscall_getdents64() { return -1; },
  __syscall_readlinkat() { return -1; },
  __syscall_unlinkat() { return -1; },
};
const wasi = {
  environ_sizes_get(a, b) { new Uint32Array(memory.buffer, a, 1)[0] = 0; new Uint32Array(memory.buffer, b, 1)[0] = 0; return 0; },
  environ_get() { return 0; },
  fd_close() { return 0; },
  fd_write(fd, iovs, len, nwritten) {
    // Each iovec is { ptr, len }. Write the bytes to this process's stdout.
    const view = new DataView(memory.buffer);
    let total = 0;
    for (let i = 0; i < len; i++) {
      const ptr = view.getUint32(iovs + i * 8, true);
      const count = view.getUint32(iovs + i * 8 + 4, true);
      if (!count) continue;
      fs.writeSync(1, Buffer.from(new Uint8Array(memory.buffer, ptr, count)));
      total += count;
    }
    view.setUint32(nwritten, total, true);
    return 0;
  },
  fd_read() { return 0; },
  fd_seek() { return 0; },
  fd_pread() { return 0; },
};

let ok = false, rc = null;
try {
  const instance = new WebAssembly.Instance(module, { env, wasi_snapshot_preview1: wasi });
  memory = instance.exports.memory;
  const table = instance.exports.__indirect_function_table;
  instance.exports.__wasm_call_ctors();
  rc = instance.exports.__main_argc_argv(0, 0);
  console.log("[host] __main_argc_argv returned " + rc);
  if (start >= 0) {
    table.get(start)();
    console.log("[host] start returned");
    ok = true;
  }
  let fired = 0;
  while (timers.length && fired < 1000) {
    const [cb, arg] = timers.shift();
    table.get(cb)(arg);
    fired++;
  }
  console.log("[host] fired " + fired + " timers, " + timers.length + " left");
} catch (e) {
  console.log("[host] TRAP: " + (e && e.message ? e.message.split("\n")[0] : e));
}

console.log("\n=== report ===");
console.log("module: " + path);
console.log("main return: " + rc + ", start called: " + (start >= 0));
console.log("elements created: " + elements.size);
console.log("top tags: " + Object.entries(tags).sort((a, b) => b[1] - a[1]).slice(0, 8).map(([k, v]) => k + " " + v).join(", "));
console.log("texts set: " + texts.size);
console.log("mounts: " + JSON.stringify(mounts));
console.log("theme: " + theme + ", accent: " + accent);
console.log("env reads: " + JSON.stringify(envReads) + ", fetch: " + JSON.stringify(fetches));
console.log("logs: " + logs.length + ", errors: " + errors.length);
console.log("first texts: " + [...texts.values()].filter(Boolean).slice(0, 12).join(" | "));
console.log("call counts: " + Object.entries(calls).sort((a, b) => b[1] - a[1]).slice(0, 14).map(([k, v]) => k + " " + v).join(", "));
console.log("last dom calls: " + recent.join(" > "));
console.log("RESULT: " + (ok ? "STARTED" : "FAILED"));
process.exit(ok ? 0 : 1);
