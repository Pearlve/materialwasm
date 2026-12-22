// Runs the real dom.js streamed fetch on a fake page, so headers, body chunks,
// cancellation and failure are proved without a browser.
//
// Usage: node dom-fetch.mjs <path to dom.js>

import { readFileSync } from "node:fs";

const library = process.argv[2];
if (!library) {
  console.error("usage: node dom-fetch.mjs <path to dom.js>");
  process.exit(2);
}

const source = readFileSync(library, "utf8");

const memory = new Uint8Array(1 << 20);
const encoder = new TextEncoder();
const decoder = new TextDecoder();
globalThis.HEAPU8 = memory;
globalThis.lengthBytesUTF8 = (text) => encoder.encode(String(text)).length;
globalThis.stringToUTF8 = (text, ptr, max) => {
  const bytes = encoder.encode(String(text));
  const count = Math.min(bytes.length, max - 1);
  memory.set(bytes.subarray(0, count), ptr);
  memory[ptr + count] = 0;
  return ptr;
};
globalThis.UTF8ToString = (ptr) => {
  if (!ptr) return "";
  let end = ptr;
  while (memory[end] !== 0) end++;
  return decoder.decode(memory.slice(ptr, end));
};
globalThis.document = { addEventListener() {} };
globalThis.window = globalThis;
globalThis.Module = {};

const callbacks = new Map();
globalThis.wasmTable = {
  get: (ptr) => (...args) => {
    const callback = callbacks.get(ptr);
    if (callback) callback(...args);
  },
};

const merged = {};
globalThis.LibraryManager = { library: merged };
globalThis.mergeInto = (target, from) => Object.assign(target, from);
new Function(source)();

for (const key of Object.keys(merged)) {
  if (key.endsWith("__deps")) continue;
  if (key.startsWith("$")) globalThis[key.slice(1)] = merged[key];
  else globalThis[key] = merged[key];
}

const state = globalThis.domState;
const scratch = 900000;
state.scratch = scratch;
state.size = 4096;

let nextPtr = 1024;
function putText(text) {
  const bytes = encoder.encode(text);
  const ptr = nextPtr;
  memory.set(bytes, ptr);
  memory[ptr + bytes.length] = 0;
  nextPtr += bytes.length + 16;
  return ptr;
}
function putBytes(bytes) {
  const ptr = nextPtr;
  memory.set(bytes, ptr);
  nextPtr += bytes.length + 16;
  return ptr;
}
function pause(ms = 0) {
  return new Promise((done) => setTimeout(done, ms));
}
async function waitUntil(check, timeout = 2000) {
  const until = Date.now() + timeout;
  while (Date.now() < until) {
    if (check()) return true;
    await pause(5);
  }
  return false;
}

let failures = 0;
function check(name, actual, expected) {
  if (JSON.stringify(actual) === JSON.stringify(expected)) {
    console.log("ok   " + name);
    return;
  }

  failures++;
  console.log("FAIL " + name + ": got " + JSON.stringify(actual) + ", want " + JSON.stringify(expected));
}

let fetchCalls = [];
let nextResponse = null;
globalThis.fetch = function (url, options) {
  const call = { url, options };
  fetchCalls.push(call);
  if (nextResponse) return nextResponse(call);
  return Promise.reject(new TypeError("no answer"));
};

function streamResponse(status, headers, chunks) {
  if (status === 204 || status === 304) return new Response(null, { status, headers });
  const stream = new ReadableStream({
    start(controller) {
      for (const chunk of chunks) controller.enqueue(new Uint8Array(chunk));
      controller.close();
    },
  });
  return new Response(stream, { status, headers });
}

// 1. Request headers and body, response headers and streamed body bytes.
{
  fetchCalls = [];
  nextResponse = () =>
    Promise.resolve(streamResponse(201, { "Content-Type": "application/octet-stream", "X-Test": "ok" }, [[1, 2, 3], [4, 5, 250]]));
  const events = [];
  callbacks.set(11, (id, kind, value) => events.push([id, kind, value]));
  const requestHeaders = putText("X-Api-Key: secret\nAuthorization: Bearer token\n");
  const requestBody = putBytes([9, 8, 7]);

  dom_fetch(putText("POST"), putText("https://api.example/items"), requestHeaders, requestBody, 3, 1, 42, 11);

  check("the headers arrive before the body", await waitUntil(() => events.length > 0 && events[0][1] === 0), true);
  check("the headers report the status", events[0][2], 201);

  const headerText = UTF8ToString(dom_fetchHeaders(42));
  check(
    "the response headers are readable",
    headerText.includes("x-test: ok") && headerText.includes("content-type: application/octet-stream"),
    true,
  );
  check("the headers fit the shared buffer", state.needed, 0);

  check("the body finishes", await waitUntil(() => events.some((event) => event[1] === 2)), true);

  const out = new Uint8Array(16);
  const outPtr = putBytes(out);
  let total = 0;
  let count;
  while ((count = dom_fetchRead(42, outPtr, 2)) > 0) {
    for (let i = 0; i < count; i++) out[total++] = memory[outPtr + i];
  }
  check("the body reads back in chunks", Array.from(out.slice(0, total)), [1, 2, 3, 4, 5, 250]);

  dom_fetchClose(42);
  check("close lets the answer go", state.fetches[42], undefined);

  const call = fetchCalls[0];
  check("the request method is kept", call.options.method, "POST");
  check("the request headers arrive", call.options.headers.get("x-api-key"), "secret");
  check("the authorization arrives", call.options.headers.get("authorization"), "Bearer token");
  check("the cookie goes with the request", call.options.credentials, "include");
  check("the body bytes are unchanged", Array.from(call.options.body), [9, 8, 7]);
}

// 2. A request with no body and no cookie.
{
  fetchCalls = [];
  nextResponse = () => Promise.resolve(streamResponse(204, {}, []));
  const events = [];
  callbacks.set(12, (id, kind, value) => events.push([id, kind, value]));

  dom_fetch(putText("GET"), putText("https://api.example/empty"), 0, 0, -1, 0, 43, 12);

  check("an empty answer finishes", await waitUntil(() => events.some((event) => event[1] === 2)), true);
  const call = fetchCalls[0];
  check("no body is sent by default", call.options.body, undefined);
  check("no cookie is sent by default", call.options.credentials, undefined);
  dom_fetchClose(43);
}

// 3. Cancellation aborts the request.
{
  fetchCalls = [];
  const events = [];
  callbacks.set(13, (id, kind, value) => events.push([id, kind, value]));
  nextResponse = (call) =>
    new Promise((resolve, reject) => {
      call.options.signal.addEventListener("abort", () => {
        const error = new Error("aborted");
        error.name = "AbortError";
        reject(error);
      });
    });

  dom_fetch(putText("GET"), putText("https://api.example/slow"), 0, 0, -1, 0, 44, 13);
  await pause(5);
  dom_fetchCancel(44);

  check("cancel reports a stopped request", await waitUntil(() => events.some((event) => event[1] === 3 && event[2] === 1)), true);
  dom_fetchClose(44);
  check("close after cancel cleans up", state.fetches[44], undefined);
}

// 4. A network failure reports kind 3 with value 0.
{
  const events = [];
  callbacks.set(14, (id, kind, value) => events.push([id, kind, value]));
  nextResponse = () => Promise.reject(new TypeError("offline"));

  dom_fetch(putText("GET"), putText("https://api.example/down"), 0, 0, -1, 0, 45, 14);

  check("a network failure is reported", await waitUntil(() => events.some((event) => event[1] === 3 && event[2] === 0)), true);
  dom_fetchClose(45);
}

console.log(failures === 0 ? "PASS" : "FAILURES: " + failures);
process.exit(failures === 0 ? 0 : 1);
