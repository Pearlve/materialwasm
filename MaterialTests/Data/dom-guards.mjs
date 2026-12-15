// Runs the real dom.js on a fake page, so the two guards are proved and not just
// read. A listener id and an element handle are serials, so one that a stop or a
// release already used must find nothing after a new listener or element takes
// its slot.
//
// Usage: node dom-guards.mjs <path to dom.js>

import { readFileSync } from "node:fs";

const library = process.argv[2];
if (!library) {
  console.error("usage: node dom-guards.mjs <path to dom.js>");
  process.exit(2);
}

const source = readFileSync(library, "utf8");

let calls = 0;

function makeElement(tag) {
  const listeners = [];
  const element = {
    tagName: String(tag).toUpperCase(),
    className: "",
    textContent: "",
    children: [],
    parentNode: null,
    listeners,
    appendChild(child) {
      if (child.parentNode) {
        child.parentNode.children = child.parentNode.children.filter((item) => item !== child);
      }
      this.children.push(child);
      child.parentNode = this;
      return child;
    },
    // The elements under this one, as a release asks for them.
    getElementsByTagName() {
      const found = [];
      const walk = (node) => {
        for (const child of node.children) {
          found.push(child);
          walk(child);
        }
      };
      walk(this);
      return found;
    },
    addEventListener(name, listener) {
      listeners.push({ name, listener });
    },
    removeEventListener(name, listener) {
      const at = listeners.findIndex((item) => item.name === name && item.listener === listener);
      if (at >= 0) listeners.splice(at, 1);
    },
    // Calls the listeners of one event, as a click on the page would.
    fire(name) {
      for (const item of listeners.slice()) {
        if (item.name === name) item.listener({});
      }
    },
    setAttribute() {},
    removeAttribute() {},
    classList: { add() {}, remove() {}, toggle() {}, contains() { return false; } },
    style: { setProperty() {} },
  };
  return element;
}

const document = {
  createElement: makeElement,
  createElementNS: (space, tag) => makeElement(tag),
  body: makeElement("body"),
};

globalThis.document = document;
globalThis.Module = {};
globalThis.wasmTable = { get: () => () => { calls++; } };
// The library copies strings through these. The test passes strings instead of
// pointers, so the copy is the string itself.
globalThis.UTF8ToString = (text) => text;
globalThis.lengthBytesUTF8 = (text) => String(text).length;
globalThis.stringToUTF8 = () => 0;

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
const elementOf = (handle) => state.elements[state.elementSlots[handle]];

// The text of the element of a handle. A handle that finds no element says so,
// so a broken guard shows as a failed check and not as a crash.
const textOf = (handle) => {
  const element = elementOf(handle);
  return element ? element.textContent : "<no element>";
};

let failures = 0;

function check(name, actual, expected) {
  if (JSON.stringify(actual) === JSON.stringify(expected)) {
    console.log("ok   " + name);
    return;
  }

  failures++;
  console.log("FAIL " + name + ": got " + JSON.stringify(actual) + ", want " + JSON.stringify(expected));
}

// 1. A stale listener id cannot stop the listener that took its slot.
const button = dom_create("button", "");
const buttonElement = elementOf(button);
const first = dom_on(button, "click", 0, 0);

check("the first listener sits on the element", buttonElement.listeners.length, 1);

dom_off(first);
check("the stop takes the listener off", buttonElement.listeners.length, 0);
check("the stop takes the id out of the lookup", state.serials[first], undefined);
check("the slot of the listener goes back", state.freeSubs.length, 1);

const second = dom_on(button, "click", 0, 0);
check("the second listener takes the freed slot", state.freeSubs.length, 0);
check("the second listener has a new id", second !== first, true);
check("the old id names no listener", state.serials[first], undefined);

dom_off(first);
check("the stale stop leaves the live listener", buttonElement.listeners.length, 1);

buttonElement.fire("click");
check("the live listener still runs its callback", calls, 1);

dom_off(second);
check("the real stop takes the listener off", buttonElement.listeners.length, 0);

// 2. A stale element handle cannot touch the element that took its slot.
const firstBox = dom_create("div", "");
const firstSlot = state.elementSlots[firstBox];
const firstBoxElement = elementOf(firstBox);

dom_setText(firstBox, "one");
check("the first element takes its text", textOf(firstBox), "one");

dom_release(firstBox);
check("the release takes the handle out of the lookup", state.elementSlots[firstBox], undefined);

const secondBox = dom_create("div", "");
check("the new element takes the free slot", state.elementSlots[secondBox], firstSlot);
check("the new element has a new handle", secondBox !== firstBox, true);

dom_setText(firstBox, "stale");
check("a stale handle writes nothing", textOf(secondBox), "");

dom_release(firstBox);
check("a second release leaves the new element live", state.elementSlots[secondBox], firstSlot);
dom_setText(secondBox, "two");
check("the new element still takes its text", textOf(secondBox), "two");

// 3. A child of a released subtree is stale too, because the release took its
//    handle and gave its slot back.
const parent = dom_create("section", "");
const kid = dom_create("span", "");
const kidSlot = state.elementSlots[kid];
const kidElement = elementOf(kid);

dom_append(parent, kid);
dom_release(parent);
dom_setText(kid, "gone");
check("a child of a released subtree writes nothing", kidElement.textContent, "");
check("a stale child handle finds no element", domGet(kid), null);

const reused = dom_create("span", "");
check("the child slot goes to the new element", state.elementSlots[reused], kidSlot);

dom_release(kid);
check("a stale child release leaves the new element live", state.elementSlots[reused], kidSlot);

// 4. A long make and release loop keeps both tables short.
const elementTable = state.elements.length;
const listenerTable = state.subs.length;

for (let i = 0; i < 1000; i++) {
  const node = dom_create("p", "");
  const id = dom_on(node, "click", 0, 0);
  dom_off(id);
  dom_release(node);
}

check("the element table stays the same length", state.elements.length, elementTable);
check("the listener table stays the same length", state.subs.length, listenerTable);
check("no live element is left behind", Object.keys(state.elementSlots).length,
  state.elements.filter(Boolean).length);
check("no live listener is left behind", Object.keys(state.serials).length,
  state.subs.filter(Boolean).length);

// 5. A listener of a child stops when its parent leaves the page, and C# hears
//    the handler id of each one, so the callback table drops the handler too.
//    Without this, a removed parent keeps the listeners and the handlers of its
//    children for the life of the page.
const forgotten = [];
const box = dom_create("div", "");
const inner = dom_create("button", "");
const innerElement = elementOf(inner);
dom_append(box, inner);

const parentListener = dom_on(box, "click", 0, 101);
const childListener = dom_on(inner, "click", 0, 202);
check("the child holds its listener", innerElement.listeners.length, 1);

dom_release(box, (id) => forgotten.push(id));

check("the release stops the listener of the child", innerElement.listeners.length, 0);
check("the release reports both handler ids", forgotten.sort((a, b) => a - b), [101, 202]);
check("the child id leaves the lookup", state.serials[childListener], undefined);
check("the parent id leaves the lookup", state.serials[parentListener], undefined);

dom_off(childListener);
check("a stop after the release does nothing", innerElement.listeners.length, 0);

console.log(failures === 0 ? "PASS" : "FAILURES: " + failures);
process.exit(failures === 0 ? 0 : 1);
