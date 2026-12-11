// MaterialWasm DOM host. Runs in the page realm, where the DOM is available.
// Every function here is called from C# through [JSImport].

const root = document.documentElement;

// An icon is an svg element. createElement makes an HTML unknown element,
// which draws nothing, so the svg tags need the svg namespace.
const svgTags = new Set([
  "svg", "path", "g", "circle", "rect", "line", "polyline", "polygon",
  "ellipse", "defs", "use", "title", "text", "tspan", "clipPath", "mask"
]);

export function create(tag, className) {
  const element = svgTags.has(tag)
    ? document.createElementNS("http://www.w3.org/2000/svg", tag)
    : document.createElement(tag);
  if (className) element.className = className;
  return element;
}

export function setText(element, text) {
  if (element) element.textContent = text ?? "";
}

export function setHtml(element, html) {
  if (element) element.innerHTML = html ?? "";
}

export function setAttr(element, name, value) {
  if (!element) return;
  if (value === null || value === undefined) element.removeAttribute(name);
  else element.setAttribute(name, String(value));
}

export function removeAttr(element, name) {
  if (element) element.removeAttribute(name);
}

export function addClass(element, name) {
  if (element) element.classList.add(name);
}

export function removeClass(element, name) {
  if (element) element.classList.remove(name);
}

export function toggleClass(element, name, on) {
  if (element) element.classList.toggle(name, !!on);
}

export function hasClass(element, name) {
  return !!element && element.classList.contains(name);
}

export function style(element, property, value) {
  if (element) element.style.setProperty(property, value);
}

export function append(parent, child) {
  if (parent && child) parent.appendChild(child);
}

export function appendToBody(element) {
  if (element) document.body.appendChild(element);
}

export function mount(selector, element) {
  const parent = document.querySelector(selector) || document.body;
  parent.appendChild(element);
}

export function remove(element) {
  if (element) element.remove();
}

export function detach(element) {
  if (element && element.parentNode) element.parentNode.removeChild(element);
}

export function on(element, eventName, handler) {
  if (!element) return { dispose() {} };
  const listener = () => handler();
  element.addEventListener(eventName, listener);
  return {
    dispose() {
      element.removeEventListener(eventName, listener);
    },
  };
}

// Runs a handler once, after the current work, so the page paints first.
export function after(ms, handler) {
  const timer = setTimeout(handler, ms);
  return {
    dispose() {
      clearTimeout(timer);
    },
  };
}

export function onValue(element, eventName, handler) {
  if (!element) return { dispose() {} };
  const listener = () => handler(element.value ?? "");
  element.addEventListener(eventName, listener);
  return {
    dispose() {
      element.removeEventListener(eventName, listener);
    },
  };
}

export function onChecked(element, eventName, handler) {
  if (!element) return { dispose() {} };
  const listener = () => handler(!!element.checked);
  element.addEventListener(eventName, listener);
  return {
    dispose() {
      element.removeEventListener(eventName, listener);
    },
  };
}

export function onEnter(element, handler) {
  if (!element) return { dispose() {} };
  const listener = (event) => {
    if (event.key === "Enter") {
      event.preventDefault();
      handler();
    }
  };
  element.addEventListener("keydown", listener);
  return {
    dispose() {
      element.removeEventListener("keydown", listener);
    },
  };
}

export function onSubmit(form, handler) {
  if (!form) return { dispose() {} };
  const listener = (event) => {
    event.preventDefault();
    handler();
  };
  form.addEventListener("submit", listener);
  return {
    dispose() {
      form.removeEventListener("submit", listener);
    },
  };
}

export function getValue(element) {
  return element ? element.value ?? "" : "";
}

export function setValue(element, value) {
  if (element) element.value = value ?? "";
}

export function getChecked(element) {
  return !!(element && element.checked);
}

export function setChecked(element, value) {
  if (element) element.checked = !!value;
}

export function setDisabled(element, value) {
  if (element) element.disabled = !!value;
}

export function focus(element) {
  if (element) element.focus({ preventScroll: true });
}

export function scrollToId(id) {
  const target = document.getElementById(id);
  if (target) target.scrollIntoView({ behavior: "smooth", block: "start" });
}

export function scrollIntoView(element) {
  if (element) element.scrollIntoView({ behavior: "smooth", block: "center" });
}

export function scrollTop() {
  window.scrollTo({ top: 0, behavior: "smooth" });
}

export function setTitle(title) {
  document.title = title ?? document.title;
}

// Copies text. A hidden textarea works without a secure context, so it is tried
// first; the async clipboard API is the fallback.
// Values for one deployment. The page sets window.MaterialEnv before the module
// starts, and the build stamps window.MaterialMode. A local host counts as
// development, so a page that sets neither still knows where it runs.
export function envMode() {
  const env = globalThis.MaterialEnv || {};
  const named = env.MODE || env.ENV || globalThis.MaterialMode || globalThis.MATERIAL_ENV;
  if (named) return String(named).toLowerCase();
  const host = globalThis.location ? globalThis.location.hostname : "";
  return host === "" || host === "localhost" || host === "127.0.0.1" || host === "::1"
    ? "development"
    : "production";
}

export function envValue(key) {
  const env = globalThis.MaterialEnv;
  if (env && Object.prototype.hasOwnProperty.call(env, key)) {
    const value = env[key];
    if (value !== null && value !== undefined) return String(value);
  }
  return key === "MODE" || key === "ENV" ? envMode() : "";
}

export function copyText(text) {
  const area = document.createElement("textarea");
  area.value = text ?? "";
  area.setAttribute("readonly", "true");
  area.style.position = "fixed";
  area.style.top = "-1000px";
  area.style.opacity = "0";
  document.body.appendChild(area);
  area.select();
  let ok = false;
  try {
    ok = document.execCommand("copy");
  } catch {
    ok = false;
  }
  area.remove();
  if (!ok && navigator.clipboard?.writeText) {
    navigator.clipboard.writeText(text ?? "").catch(() => {});
  }
  // true means the copy happened now. false means the caller cannot know yet.
  return ok;
}

export function setTheme(theme) {
  root.dataset.theme = theme;
  const meta = document.querySelector('meta[name="theme-color"]');
  if (meta) {
    meta.setAttribute(
      "content",
      theme === "dark" ? "#141218" : "#fef7ff",
    );
  }
}

export function setAccent(accent) {
  root.dataset.accent = accent;
}

export function setDialog(dialog, open) {
  if (!dialog) return;
  if (open) {
    if (!dialog.open) dialog.showModal();
  } else if (dialog.open) {
    dialog.close();
  }
}

// Closes a modal dialog when the pointer lands on the backdrop behind it.
// A click inside the dialog box keeps it open.
export function bindDialogBackdrop(dialog, callback) {
  if (!dialog) return { dispose() {} };
  const onBackdrop = (event) => {
    if (!dialog.open || event.target !== dialog) return;
    const box = dialog.getBoundingClientRect();
    const inside =
      event.clientX >= box.left &&
      event.clientX <= box.right &&
      event.clientY >= box.top &&
      event.clientY <= box.bottom;
    if (inside) return;
    dialog.close();
    if (callback) callback();
  };
  dialog.addEventListener("click", onBackdrop);
  return {
    dispose() {
      dialog.removeEventListener("click", onBackdrop);
    },
  };
}

export function showSnackbar(element, milliseconds) {
  if (!element) return;
  element.classList.add("md-snackbar--open");
  clearTimeout(element.__mdTimer);
  if (milliseconds > 0) {
    element.__mdTimer = setTimeout(() => {
      element.classList.remove("md-snackbar--open");
      element.dispatchEvent(new CustomEvent("md-snackbar-hide"));
    }, milliseconds);
  }
}

export function hideSnackbar(element) {
  if (!element) return;
  clearTimeout(element.__mdTimer);
  // A snackbar that is already closed reports nothing, so a page that hides it
  // twice hears one dismiss.
  if (!element.classList.contains("md-snackbar--open")) return;
  element.classList.remove("md-snackbar--open");
  element.dispatchEvent(new CustomEvent("md-snackbar-hide"));
}

export function bindMenu(trigger, menu) {
  if (!trigger || !menu) return { dispose() {} };
  // Keeps the menu inside the viewport, even when its trigger sits near an edge.
  const place = () => {
    menu.style.right = "";
    const pad = 8;
    const rect = menu.getBoundingClientRect();
    const vw = document.documentElement.clientWidth;
    let shift = 0;
    if (rect.right > vw - pad) shift = vw - pad - rect.right;
    if (rect.left + shift < pad) shift = pad - rect.left;
    if (shift !== 0) menu.style.right = `${-shift}px`;
  };
  // The open and the close are reported as events on the menu, so C# hears the
  // click outside and the Escape, which it cannot see on its own.
  const setOpen = (open) => {
    if (open) {
      menu.classList.add("md-menu--open");
      menu.dispatchEvent(new CustomEvent("md-menu-open"));
      place();
    } else if (menu.classList.contains("md-menu--open")) {
      menu.classList.remove("md-menu--open");
      menu.dispatchEvent(new CustomEvent("md-menu-close"));
    }
  };
  const onTrigger = (event) => {
    event.stopPropagation();
    setOpen(!menu.classList.contains("md-menu--open"));
  };
  const onDocument = (event) => {
    if (!menu.contains(event.target) && !trigger.contains(event.target)) setOpen(false);
  };
  const onKey = (event) => {
    if (event.key === "Escape") setOpen(false);
  };
  trigger.addEventListener("click", onTrigger);
  document.addEventListener("click", onDocument);
  document.addEventListener("keydown", onKey);
  return {
    dispose() {
      trigger.removeEventListener("click", onTrigger);
      document.removeEventListener("click", onDocument);
      document.removeEventListener("keydown", onKey);
    },
  };
}

export function closeMenu(menu) {
  if (!menu || !menu.classList.contains("md-menu--open")) return;
  menu.classList.remove("md-menu--open");
  menu.dispatchEvent(new CustomEvent("md-menu-close"));
}

export function bindContextMenu(target, menu) {
  if (!target || !menu) return { dispose() {} };
  const close = () => {
    if (!menu.classList.contains("md-menu--open")) return;
    menu.classList.remove("md-menu--open");
    menu.dispatchEvent(new CustomEvent("md-menu-close"));
  };
  const onOpen = (event) => {
    event.preventDefault();
    menu.classList.add("md-menu--open");
    menu.dispatchEvent(new CustomEvent("md-menu-open"));
    const pad = 8;
    const left = Math.min(event.clientX, window.innerWidth - menu.offsetWidth - pad);
    const top = Math.min(event.clientY, window.innerHeight - menu.offsetHeight - pad);
    menu.style.left = `${Math.max(pad, left)}px`;
    menu.style.top = `${Math.max(pad, top)}px`;
  };
  const onOutside = (event) => {
    if (!menu.contains(event.target)) close();
  };
  const onKey = (event) => {
    if (event.key === "Escape") close();
  };
  target.addEventListener("contextmenu", onOpen);
  document.addEventListener("pointerdown", onOutside);
  document.addEventListener("keydown", onKey);
  return {
    dispose() {
      target.removeEventListener("contextmenu", onOpen);
      document.removeEventListener("pointerdown", onOutside);
      document.removeEventListener("keydown", onKey);
    },
  };
}

export function onKey(element, handler) {
  if (!element) return { dispose() {} };
  const listener = (event) => handler(event.key ?? "");
  element.addEventListener("keydown", listener);
  return {
    dispose() {
      element.removeEventListener("keydown", listener);
    },
  };
}

// Closes a popover panel when the pointer lands outside it and its trigger.
export function bindOutside(panel, except) {
  if (!panel) return { dispose() {} };
  const listener = (event) => {
    if (panel.contains(event.target)) return;
    if (except && except.contains(event.target)) return;
    panel.classList.remove("md-combo--open");
  };
  document.addEventListener("pointerdown", listener);
  return {
    dispose() {
      document.removeEventListener("pointerdown", listener);
    },
  };
}

export function fileNames(input) {
  if (!input || !input.files) return [];
  return Array.from(input.files).map((file) => file.name);
}

// One line for each file: name, size in bytes and type, told apart by a tab.
export function fileInfo(input) {
  if (!input || !input.files) return [];
  return Array.from(input.files).map((file) => `${file.name}\t${file.size}\t${file.type}`);
}

export function validate(form) {
  return form ? form.reportValidity() : false;
}

export function reset(form) {
  if (form) form.reset();
}

// A Material ripple on the interactive surfaces, delegated once per page.
document.addEventListener("pointerdown", (event) => {
  const host = event.target.closest?.(
    ".md-button, .md-icon-button, .md-fab, .md-chip, .md-tab, .md-nav-item, .md-segmented__item",
  );
  if (!host || host.disabled) return;
  const rect = host.getBoundingClientRect();
  const size = Math.max(rect.width, rect.height) * 1.6;
  const ripple = document.createElement("span");
  ripple.className = "md-ripple";
  ripple.style.width = `${size}px`;
  ripple.style.height = `${size}px`;
  ripple.style.left = `${event.clientX - rect.left - size / 2}px`;
  ripple.style.top = `${event.clientY - rect.top - size / 2}px`;
  host.appendChild(ripple);
  ripple.addEventListener("animationend", () => ripple.remove());
});

export function prepend(parent, child) {
  if (parent && child) parent.prepend(child);
}

// Puts a child straight after a reference child, inside the parent.
export function insertAfter(parent, child, reference) {
  if (parent && child) parent.insertBefore(child, reference ? reference.nextSibling : null);
}

// Puts a child straight before a reference child, inside the parent.
export function insertBefore(parent, child, reference) {
  if (parent && child && reference) parent.insertBefore(child, reference);
}

// Reorders the body rows of a table by the text of one column.
export function sortTable(table, column, ascending) {
  const body = table?.tBodies?.[0];
  if (!body) return;
  // A row-details row belongs to the row above it, so the sort leaves it out
  // and the caller puts it back.
  const rows = Array.from(body.rows).filter((row) => !row.classList.contains("md-table__details"));
  const text = (row) => (row.cells[column]?.textContent ?? "").trim();
  const numeric = (value) => /^-?[\d.,\s]+$/.test(value);
  rows.sort((a, b) => {
    const av = text(a);
    const bv = text(b);
    let result;
    if (av && bv && numeric(av) && numeric(bv)) {
      result = parseFloat(av.replace(/[^\d.-]/g, "")) - parseFloat(bv.replace(/[^\d.-]/g, ""));
    } else {
      result = av.localeCompare(bv, undefined, { numeric: true, sensitivity: "base" });
    }
    return ascending ? result : -result;
  });
  for (const row of rows) body.appendChild(row);
}
