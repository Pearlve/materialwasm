// The DOM side of the AOT demo. C# calls these through P/Invoke, so every
// string is a UTF-8 pointer and every element is an integer handle.

mergeInto(LibraryManager.library, {
  $domState: {
    elements: [null],
    subs: [null],
    scratch: 0,
    size: 0,
    // The bytes the last string needed, when it did not fit. C# reads it with
    // dom_needed, grows the buffer and asks again.
    needed: 0,
  },

  $domGet: function (handle) {
    return domState.elements[handle] || null;
  },



  $domPut: function (element) {
    // The element keeps its own handle, so a release can find its children.
    element.__mdHandle = domState.elements.length;
    domState.elements.push(element);
    return element.__mdHandle;
  },

  // Copies a JS string into the buffer C# gave us and returns its address.
  // When the text does not fit, it copies the part that does fit, records how
  // many bytes the whole text needs in domState.needed, and C# gives us a
  // bigger buffer and reads again. A string never shrinks without a word.
  $domWrite__deps: ["$domState"],
  $domWrite: function (text) {
    domState.needed = 0;
    if (!domState.scratch) return 0;
    var value = text == null ? "" : String(text);
    var length = lengthBytesUTF8(value);
    var room = domState.size - 1;
    if (length > room) domState.needed = length + 1;
    var fit = length < room ? length : room;
    stringToUTF8(value, domState.scratch, fit + 1);
    return domState.scratch;
  },

  // The mode of this page. The page sets window.MaterialMode (the build stamps
  // it) or window.MaterialEnv.MODE. A local host counts as development.
  $domEnvModeText: function () {
    var env = globalThis.MaterialEnv || {};
    var named = env.MODE || env.ENV || globalThis.MaterialMode || globalThis.MATERIAL_ENV;
    if (named) return String(named).toLowerCase();
    var host = globalThis.location ? globalThis.location.hostname : "";
    return host === "" || host === "localhost" || host === "127.0.0.1" || host === "::1"
      ? "development"
      : "production";
  },

  $domAddSub: function (element, eventName, listener) {
    element.addEventListener(eventName, listener);
    domState.subs.push({ element: element, name: eventName, listener: listener });
    return domState.subs.length - 1;
  },

  // A Material ripple on the interactive surfaces, delegated once per page.
  $domRipple: function () {
    document.addEventListener("pointerdown", function (event) {
      var host = event.target.closest && event.target.closest(
        ".md-button, .md-icon-button, .md-fab, .md-chip, .md-tab, .md-nav-item, .md-segmented__item",
      );
      if (!host || host.disabled) return;
      var rect = host.getBoundingClientRect();
      var size = Math.max(rect.width, rect.height) * 1.6;
      var ripple = document.createElement("span");
      ripple.className = "md-ripple";
      ripple.style.width = size + "px";
      ripple.style.height = size + "px";
      ripple.style.left = event.clientX - rect.left - size / 2 + "px";
      ripple.style.top = event.clientY - rect.top - size / 2 + "px";
      host.appendChild(ripple);
      ripple.addEventListener("animationend", function () {
        ripple.remove();
      });
    });
  },

  dom_log: function (textPtr) {
    console.log(UTF8ToString(textPtr));
  },

  dom_error: function (textPtr) {
    console.error(UTF8ToString(textPtr));
  },

  // The size the last string needed, or 0 when it fit.
  dom_needed__deps: ["$domState"],
  dom_needed: function () {
    return domState.needed;
  },

  // Hands the C# start function to the page. The page sets Module.onMaterialStart,
  // so it runs the moment C# registers it. No timer, no polling.
  /// Places a panel beside its anchor: below when there is room, above when
  /// there is not, and inside the window either way. A panel asks for this with
  /// a data-place attribute, and the observer below finds it when it appears.
  $placePanel: function (panel, anchor) {
    var gap = 8;
    var margin = 12;
    var a = anchor.getBoundingClientRect();
    var p = panel.getBoundingClientRect();
    var roomBelow = window.innerHeight - a.bottom - gap - margin;
    var roomAbove = a.top - gap - margin;
    var below = roomBelow >= p.height || roomAbove < p.height;
    var top = below ? a.bottom + gap : a.top - p.height - gap;
    top = Math.max(margin, Math.min(top, window.innerHeight - p.height - margin));
    var left = Math.max(margin, Math.min(a.left, window.innerWidth - p.width - margin));
    panel.style.position = "fixed";
    panel.style.top = top + "px";
    panel.style.left = left + "px";
    // The controls set right: 0 in CSS, which would stretch a fixed panel.
    panel.style.right = "auto";
    panel.style.margin = "0";
    panel.setAttribute("data-placement", below ? "bottom" : "top");
  },

  /// True when a panel is on screen. A panel that just opened carries the open
  /// class before the browser has its new size, so the class answers first.
  $panelVisible: function (panel) {
    if (panel.classList && panel.classList.contains("md-menu--open")) return true;
    var box = panel.getBoundingClientRect();
    if (box.height === 0 || box.width === 0) return false;
    var style = window.getComputedStyle(panel);
    return style.display !== "none" && style.visibility !== "hidden" && style.opacity !== "0";
  },

  $watchPanels__deps: ["$placePanel", "$panelVisible"],
  $watchPanels: function () {
    function placeNow(panel) {
      var anchor = panel.parentElement;
      if (anchor && anchor.getBoundingClientRect) placePanel(panel, anchor);
    }

    // A panel that just opened is asked again for a few frames, because the
    // browser gives it its size and its visibility after the class lands.
    function attempt(panel, tries) {
      if (panelVisible(panel)) {
        placeNow(panel);
        return;
      }
      if (tries <= 0) return;
      setTimeout(function () { attempt(panel, tries - 1); }, 60);
    }

    function placeOne(panel) {
      if (!panel.parentElement) return;
      attempt(panel, 8);
    }

    function placeAll(node) {
      if (node.nodeType !== 1) return;
      if (node.matches && node.matches("[data-place]")) placeOne(node);
      if (node.querySelectorAll) {
        Array.prototype.forEach.call(node.querySelectorAll("[data-place]"), placeOne);
      }
    }

    // The click that opens a panel places it, so a menu needs no other hook.
    document.addEventListener("click", function (event) {
      var node = event.target;
      while (node && node !== document.body) {
        if (node.matches && (node.matches(".md-menu-anchor") || node.matches(".md-popover-anchor"))) {
          var panel = node.querySelector("[data-place]");
          if (panel) attempt(panel, 8);
          return;
        }
        node = node.parentElement;
      }
    }, true);

    if (typeof MutationObserver !== "undefined") {
      new MutationObserver(function (records) {
        records.forEach(function (record) {
          if (record.type === "attributes") {
            placeAll(record.target);
            return;
          }
          Array.prototype.forEach.call(record.addedNodes, placeAll);
        });
      }).observe(document.body, { childList: true, subtree: true, attributes: true, attributeFilter: ["class"] });
    }

    Array.prototype.forEach.call(document.querySelectorAll("[data-place]"), placeOne);
  },

  /// Keeps the Tab key inside an open dialog, and gives focus back on close.
  $focusTrap: function () {
    function openDialog() {
      var list = document.querySelectorAll("dialog[open], [role=\"dialog\"]");
      for (var i = list.length - 1; i >= 0; i--) {
        if (list[i].tagName === "DIALOG" ? list[i].open : list[i].offsetParent !== null) return list[i];
      }
      return null;
    }

    function items(box) {
      return box.querySelectorAll(
        "a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex='-1'])"
      );
    }

    var holder = null;
    var before = null;

    function enter(box) {
      if (box === holder) return;
      if (!holder) before = document.activeElement;
      holder = box;
      var first = items(box)[0];
      if (first) first.focus();
    }

    function leave() {
      if (!holder) return;
      holder = null;
      if (before && before.focus && document.body.contains(before)) before.focus();
      before = null;
    }

    document.addEventListener("keydown", function (event) {
      var box = openDialog();
      if (!box) { leave(); return; }
      if (box !== holder) enter(box);
      if (event.key !== "Tab") return;
      var list = items(box);
      if (list.length === 0) return;
      var first = list[0];
      var last = list[list.length - 1];
      if (!box.contains(document.activeElement)) {
        event.preventDefault();
        (event.shiftKey ? last : first).focus();
        return;
      }
      if (event.shiftKey && document.activeElement === first) {
        event.preventDefault();
        last.focus();
      } else if (!event.shiftKey && document.activeElement === last) {
        event.preventDefault();
        first.focus();
      }
    }, true);

    if (typeof MutationObserver !== "undefined") {
      new MutationObserver(function () {
        var box = openDialog();
        if (box) enter(box);
        else leave();
      }).observe(document.body, { childList: true, subtree: true, attributes: true, attributeFilter: ["open", "class"] });
    }
  },

  /// The arrow keys move between the items of an open menu, Home and End jump to
  /// the ends, and Escape closes the menu and gives focus to its trigger.
  $menuKeys: function () {
    function openMenu() {
      // A placed menu is fixed, so offsetParent is null for it; ask the style.
      var list = document.querySelectorAll(".md-menu--open");
      for (var i = list.length - 1; i >= 0; i--) {
        var style = window.getComputedStyle(list[i]);
        if (style.display !== "none" && style.visibility !== "hidden" && style.opacity !== "0") return list[i];
      }
      return null;
    }

    function items(panel) {
      return panel.querySelectorAll("button, a[href], [role='menuitem'], [tabindex]:not([tabindex='-1'])");
    }

    document.addEventListener("keydown", function (event) {
      var panel = openMenu();
      if (!panel) return;
      var list = items(panel);
      if (list.length === 0) return;

      if (event.key === "ArrowDown" || event.key === "ArrowUp" || event.key === "Home" || event.key === "End") {
        event.preventDefault();
        var index = Array.prototype.indexOf.call(list, document.activeElement);
        var next;
        if (event.key === "Home") next = 0;
        else if (event.key === "End") next = list.length - 1;
        else if (event.key === "ArrowDown") next = index < 0 ? 0 : (index + 1) % list.length;
        else next = index <= 0 ? list.length - 1 : index - 1;
        list[next].focus();
        return;
      }

      if (event.key === "Escape") {
        // The trigger closes the menu the way a click on it does.
        var trigger = panel.parentElement ? panel.parentElement.querySelector("button, a[href]") : null;
        if (!trigger || panel.contains(trigger)) return;
        event.preventDefault();
        trigger.focus();
        trigger.click();
      }
    }, true);
  },

  /// The arrow keys move between the tabs of a tab bar, Home and End jump to
  /// the ends, and Enter or Space chooses the focused tab.
  $tabKeys: function () {
    function barOf(node) {
      if (!node || !node.closest) return null;
      var bar = node.closest("[role='tablist']");
      return bar && bar.classList.contains("md-tabs__bar") ? bar : null;
    }

    document.addEventListener("keydown", function (event) {
      var bar = barOf(document.activeElement);
      if (!bar) return;
      var list = bar.querySelectorAll("[role='tab']");
      if (list.length === 0) return;
      var index = Array.prototype.indexOf.call(list, document.activeElement);
      if (index < 0) return;

      var key = event.key;
      if (key === "ArrowRight" || key === "ArrowDown" || key === "ArrowLeft" || key === "ArrowUp" || key === "Home" || key === "End") {
        event.preventDefault();
        var next;
        if (key === "Home") next = 0;
        else if (key === "End") next = list.length - 1;
        else if (key === "ArrowRight" || key === "ArrowDown") next = (index + 1) % list.length;
        else next = index <= 0 ? list.length - 1 : index - 1;
        list[next].focus();
        return;
      }

      if (key === "Enter" || key === " ") {
        // The tab chooses itself with a click, the way a click of the mouse does.
        event.preventDefault();
        list[index].click();
      }
    }, true);
  },

  /// The arrow keys move between the commands of a shown palette, Home and End
  /// jump to the ends, and Enter runs the focused command. Escape closes the
  /// palette through the control, as a dialog does.
  $paletteKeys: function () {
    function shownPalette() {
      var list = document.querySelectorAll("dialog.md-palette");
      for (var i = list.length - 1; i >= 0; i--) {
        if (list[i].open) return list[i];
      }
      return null;
    }

    function items(palette) {
      var list = palette.querySelectorAll(".md-palette__item");
      var kept = [];
      for (var i = 0; i < list.length; i++) {
        var style = window.getComputedStyle(list[i]);
        if (style.display !== "none" && style.visibility !== "hidden") kept.push(list[i]);
      }
      return kept;
    }

    var holder = null;

    function enter(palette) {
      if (palette === holder) return;
      holder = palette;
      var field = palette.querySelector(".md-palette__box input");
      if (field) field.focus();
    }

    document.addEventListener("keydown", function (event) {
      var palette = shownPalette();
      if (!palette) { holder = null; return; }
      if (palette !== holder) enter(palette);

      var list = items(palette);
      if (list.length === 0) return;
      var index = Array.prototype.indexOf.call(list, document.activeElement);
      var key = event.key;

      if (key === "ArrowDown" || key === "ArrowUp" || key === "Home" || key === "End") {
        event.preventDefault();
        var next;
        if (key === "Home") next = 0;
        else if (key === "End") next = list.length - 1;
        else if (key === "ArrowDown") next = index < 0 ? 0 : (index + 1) % list.length;
        else next = index <= 0 ? list.length - 1 : index - 1;
        list[next].focus();
        return;
      }

      if (key === "Enter") {
        // Enter in the field runs the first command, as it does in the C# palette.
        event.preventDefault();
        list[index >= 0 ? index : 0].click();
      }
    }, true);

    // A palette that appears takes focus in its search field.
    if (typeof MutationObserver !== "undefined") {
      new MutationObserver(function () {
        var palette = shownPalette();
        if (palette) enter(palette);
        else holder = null;
      }).observe(document.body, { childList: true, subtree: true, attributes: true, attributeFilter: ["open"] });
    }
  },

  /// A long list keeps only the rows in view on the page. The rest stay in the
  /// script and go back when the user scrolls to them, so a list of a thousand
  /// rows lays out and paints about fifteen.
  $virtualList: function () {
    var rowClass = "md-vlist__row";
    var keep = 6;

    function draw(list) {
      var items = list.querySelector(".md-vlist__items");
      if (!items || !items.__rows) return;
      var rows = items.__rows;
      var step = items.__step;
      var onpage = items.__onpage;

      var first = Math.floor(list.scrollTop / step) - keep;
      if (first < 0) first = 0;
      var last = Math.ceil((list.scrollTop + list.clientHeight) / step) + keep;
      if (last > rows.length) last = rows.length;

      var shown = {};
      for (var i = onpage.length - 1; i >= 0; i--) {
        var index = onpage[i];
        if (index >= first && index < last) { shown[index] = true; continue; }
        var gone = rows[index];
        if (gone.parentNode) gone.parentNode.removeChild(gone);
        onpage.splice(i, 1);
      }

      for (var k = first; k < last; k++) {
        if (shown[k]) continue;
        var row = rows[k];
        // A row in the window is laid out, so it needs no size hint.
        row.style.contentVisibility = "visible";
        row.style.position = "absolute";
        row.style.left = "0";
        row.style.right = "0";
        row.style.top = k * step + "px";
        items.appendChild(row);
        onpage.push(k);
      }
    }

    function setup(list) {
      var items = list.querySelector(".md-vlist__items");
      if (!items || items.__virtual) return;
      var rows = Array.prototype.slice.call(items.getElementsByClassName(rowClass));
      if (rows.length < 30) return;

      // The real height of the first rows is the step, so a row of more text
      // does not sit on the row below it. The size hint of a skipped row is not
      // its real height, so lay the first rows out before they are measured.
      var step = 0;
      var head = rows.length < 4 ? rows.length : 4;
      for (var i = 0; i < head; i++) {
        rows[i].style.contentVisibility = "visible";
        if (rows[i].offsetHeight > step) step = rows[i].offsetHeight;
      }
      if (step <= 0) step = 44;

      items.__virtual = true;
      items.__rows = rows;
      items.__step = step;
      items.__onpage = [];
      items.style.position = "relative";
      items.style.height = rows.length * step + "px";

      for (var j = 0; j < rows.length; j++) {
        // A screen reader still hears where a row sits in the whole list.
        rows[j].setAttribute("aria-posinset", String(j + 1));
        rows[j].setAttribute("aria-setsize", String(rows.length));
        if (rows[j].parentNode) rows[j].parentNode.removeChild(rows[j]);
      }

      list.addEventListener("scroll", function () { draw(list); });
      if (typeof MutationObserver !== "undefined") {
        new MutationObserver(function () {
          // Our own window counts as the page rows; any other count is new rows.
          if (items.getElementsByClassName(rowClass).length !== items.__onpage.length) {
            items.__virtual = false;
            setup(list);
          }
        }).observe(items, { childList: true });
      }
      draw(list);
    }

    function scan() {
      var lists = document.querySelectorAll(".md-vlist");
      for (var i = 0; i < lists.length; i++) setup(lists[i]);
    }

    scan();
    if (typeof MutationObserver !== "undefined") {
      // Only a new list needs a look; the rows the window moves are not one.
      new MutationObserver(function (records) {
        for (var i = 0; i < records.length; i++) {
          var added = records[i].addedNodes;
          for (var j = 0; j < added.length; j++) {
            var node = added[j];
            if (node.nodeType !== 1) continue;
            if (node.classList.contains("md-vlist") || node.querySelector(".md-vlist")) { scan(); return; }
          }
        }
      }).observe(document.body, { childList: true, subtree: true });
    }
  },

  dom_set_start__deps: ["$watchPanels", "$focusTrap", "$menuKeys", "$tabKeys", "$paletteKeys", "$virtualList"],
  dom_set_start: function (start) {
    var call = wasmTable.get(start);
    Module["md_start"] = call;
    watchPanels();
    focusTrap();
    menuKeys();
    tabKeys();
    paletteKeys();
    virtualList();
    if (typeof Module["onMaterialStart"] === "function") {
      Module["onMaterialStart"](call);
    } else {
      console.error("[dom] the page did not set Module.onMaterialStart");
    }
  },

  dom_init__deps: ["$domState", "$domWrite", "$domRipple"],
  dom_init: function (scratch, size) {
    domState.scratch = scratch;
    domState.size = size;
    domRipple();
  },

  dom_off__deps: ["$domState"],
  dom_off: function (id) {
    var sub = domState.subs[id];
    if (!sub) return;
    sub.element.removeEventListener(sub.name, sub.listener);
    // A menu or a context menu also listens on the document. Leaving those
    // listeners behind would keep the removed menu in memory.
    if (sub.extra) {
      for (var i = 0; i < sub.extra.length; i++) {
        sub.extra[i][0].removeEventListener(sub.extra[i][1], sub.extra[i][2]);
      }
    }
    domState.subs[id] = null;
  },

  // Lets go of the handles of one element and every element under it, so a
  // subtree that leaves the page can be collected. C# never uses a released
  // handle again.
  dom_release__deps: ["$domState"],
  dom_release: function (handle) {
    var element = domState.elements[handle];
    if (!element) return;
    domState.elements[handle] = null;
    var children = element.getElementsByTagName("*");
    for (var i = 0; i < children.length; i++) {
      var h = children[i].__mdHandle;
      if (h !== undefined) domState.elements[h] = null;
    }
  },

  dom_create__deps: ["$domGet", "$domPut"],
  dom_create: function (tagPtr, classPtr) {
    // An icon is an svg element. createElement makes an HTML unknown element,
    // which draws nothing, so the svg tags need the svg namespace.
    var tag = UTF8ToString(tagPtr);
    var svg = /^(svg|path|g|circle|rect|line|polyline|polygon|ellipse|defs|use|title|text|tspan)$/.test(tag);
    var element = svg
      ? document.createElementNS("http://www.w3.org/2000/svg", tag)
      : document.createElement(tag);
    var className = UTF8ToString(classPtr);
    if (className) element.className = className;
    return domPut(element);
  },

  dom_setText__deps: ["$domGet"],
  dom_setText: function (handle, textPtr) {
    var element = domGet(handle);
    if (element) element.textContent = UTF8ToString(textPtr);
  },

  dom_setHtml__deps: ["$domGet"],
  dom_setHtml: function (handle, htmlPtr) {
    var element = domGet(handle);
    if (element) element.innerHTML = UTF8ToString(htmlPtr);
  },

  dom_setAttr__deps: ["$domGet"],
  dom_setAttr: function (handle, namePtr, valuePtr) {
    var element = domGet(handle);
    if (!element) return;
    var name = UTF8ToString(namePtr);
    var value = UTF8ToString(valuePtr);
    // A field keeps its value as a property. The attribute alone does not pick an
    // option or move the cursor, so a value goes to the property.
    if (name === "value" && "value" in element) {
      element.value = value;
      return;
    }
    element.setAttribute(name, value);
  },

  dom_removeAttr__deps: ["$domGet"],
  dom_removeAttr: function (handle, namePtr) {
    var element = domGet(handle);
    if (element) element.removeAttribute(UTF8ToString(namePtr));
  },

  dom_addClass__deps: ["$domGet"],
  dom_addClass: function (handle, namePtr) {
    var element = domGet(handle);
    if (element) element.classList.add(UTF8ToString(namePtr));
  },

  dom_removeClass__deps: ["$domGet"],
  dom_removeClass: function (handle, namePtr) {
    var element = domGet(handle);
    if (element) element.classList.remove(UTF8ToString(namePtr));
  },

  dom_toggleClass__deps: ["$domGet"],
  dom_toggleClass: function (handle, namePtr, on) {
    var element = domGet(handle);
    if (element) element.classList.toggle(UTF8ToString(namePtr), !!on);
  },

  dom_hasClass__deps: ["$domGet"],
  dom_hasClass: function (handle, namePtr) {
    var element = domGet(handle);
    return element && element.classList.contains(UTF8ToString(namePtr)) ? 1 : 0;
  },

  dom_style__deps: ["$domGet"],
  dom_style: function (handle, propertyPtr, valuePtr) {
    var element = domGet(handle);
    if (element) element.style.setProperty(UTF8ToString(propertyPtr), UTF8ToString(valuePtr));
  },

  dom_append__deps: ["$domGet"],
  dom_append: function (parentHandle, childHandle) {
    var parent = domGet(parentHandle);
    var child = domGet(childHandle);
    if (parent && child) parent.appendChild(child);
  },

  dom_prepend__deps: ["$domGet"],
  dom_prepend: function (parentHandle, childHandle) {
    var parent = domGet(parentHandle);
    var child = domGet(childHandle);
    if (parent && child) parent.prepend(child);
  },

  dom_insertAfter__deps: ["$domGet"],
  dom_insertAfter: function (parentHandle, childHandle, refHandle) {
    var parent = domGet(parentHandle);
    var child = domGet(childHandle);
    if (!parent || !child) return;
    var reference = domGet(refHandle);
    parent.insertBefore(child, reference ? reference.nextSibling : null);
  },

  dom_insertBefore__deps: ["$domGet"],
  dom_insertBefore: function (parentHandle, childHandle, refHandle) {
    var parent = domGet(parentHandle);
    var child = domGet(childHandle);
    var reference = domGet(refHandle);
    if (parent && child && reference) parent.insertBefore(child, reference);
  },

  dom_appendToBody__deps: ["$domGet"],
  dom_appendToBody: function (handle) {
    var element = domGet(handle);
    if (element) document.body.appendChild(element);
  },

  dom_mount__deps: ["$domGet"],
  dom_mount: function (selectorPtr, handle) {
    var element = domGet(handle);
    if (!element) return;
    var parent = document.querySelector(UTF8ToString(selectorPtr)) || document.body;
    parent.appendChild(element);
  },

  dom_remove__deps: ["$domGet"],
  dom_remove: function (handle) {
    var element = domGet(handle);
    if (element) element.remove();
  },

  // Takes the element off the page and keeps its handle, for a node that goes
  // back on the page later with its handlers intact.
  dom_detach__deps: ["$domGet"],
  dom_detach: function (handle) {
    var element = domGet(handle);
    if (element && element.parentNode) element.parentNode.removeChild(element);
  },

  // Runs a handler once, after the current work, so the page paints first.
  dom_after: function (ms, callback, id) {
    setTimeout(function () {
      wasmTable.get(callback)(id);
    }, ms);
  },

  dom_on__deps: ["$domGet", "$domAddSub"],
  dom_on: function (handle, namePtr, callback, id) {
    var element = domGet(handle);
    if (!element) return 0;
    return domAddSub(element, UTF8ToString(namePtr), function () {
      wasmTable.get(callback)(id);
    });
  },

  dom_onValue__deps: ["$domGet", "$domAddSub", "$domWrite"],
  dom_onValue: function (handle, namePtr, callback, id) {
    var element = domGet(handle);
    if (!element) return 0;
    return domAddSub(element, UTF8ToString(namePtr), function () {
      wasmTable.get(callback)(id, domWrite(element.value ?? ""));
    });
  },

  dom_onChecked__deps: ["$domGet", "$domAddSub"],
  dom_onChecked: function (handle, namePtr, callback, id) {
    var element = domGet(handle);
    if (!element) return 0;
    return domAddSub(element, UTF8ToString(namePtr), function () {
      wasmTable.get(callback)(id, element.checked ? 1 : 0);
    });
  },

  dom_onEnter__deps: ["$domGet", "$domAddSub"],
  dom_onEnter: function (handle, callback, id) {
    var element = domGet(handle);
    if (!element) return 0;
    return domAddSub(element, "keydown", function (event) {
      if (event.key === "Enter") {
        event.preventDefault();
        wasmTable.get(callback)(id);
      }
    });
  },

  dom_onSubmit__deps: ["$domGet", "$domAddSub"],
  dom_onSubmit: function (handle, callback, id) {
    var element = domGet(handle);
    if (!element) return 0;
    return domAddSub(element, "submit", function (event) {
      event.preventDefault();
      wasmTable.get(callback)(id);
    });
  },

  dom_onKey__deps: ["$domGet", "$domAddSub", "$domWrite"],
  dom_onKey: function (handle, callback, id) {
    var element = domGet(handle);
    if (!element) return 0;
    return domAddSub(element, "keydown", function (event) {
      wasmTable.get(callback)(id, domWrite(event.key ?? ""));
    });
  },

  dom_getValue__deps: ["$domGet", "$domWrite"],
  dom_getValue: function (handle) {
    var element = domGet(handle);
    return domWrite(element ? element.value ?? "" : "");
  },

  dom_setValue__deps: ["$domGet"],
  dom_setValue: function (handle, valuePtr) {
    var element = domGet(handle);
    if (element) element.value = UTF8ToString(valuePtr);
  },

  dom_getChecked__deps: ["$domGet"],
  dom_getChecked: function (handle) {
    var element = domGet(handle);
    return element && element.checked ? 1 : 0;
  },

  dom_setChecked__deps: ["$domGet"],
  dom_setChecked: function (handle, value) {
    var element = domGet(handle);
    if (element) element.checked = !!value;
  },

  dom_setDisabled__deps: ["$domGet"],
  dom_setDisabled: function (handle, value) {
    var element = domGet(handle);
    if (element) element.disabled = !!value;
  },

  dom_focus__deps: ["$domGet"],
  dom_focus: function (handle) {
    var element = domGet(handle);
    if (element) element.focus({ preventScroll: true });
  },

  dom_scrollToId: function (idPtr) {
    var target = document.getElementById(UTF8ToString(idPtr));
    if (target) target.scrollIntoView({ behavior: "smooth", block: "start" });
  },

  dom_scrollIntoView__deps: ["$domGet"],
  dom_scrollIntoView: function (handle) {
    var element = domGet(handle);
    if (element) element.scrollIntoView({ behavior: "smooth", block: "center" });
  },

  dom_scrollTop: function () {
    window.scrollTo({ top: 0, behavior: "smooth" });
  },

  // Copies text to the clipboard. A hidden textarea works without a secure
  // context, so it is tried first; the async API is the fallback.
  dom_copyText: function (textPtr) {
    var text = UTF8ToString(textPtr);
    var area = document.createElement("textarea");
    area.value = text;
    area.setAttribute("readonly", "true");
    area.style.position = "fixed";
    area.style.top = "-1000px";
    area.style.opacity = "0";
    document.body.appendChild(area);
    area.select();
    var ok = false;
    try {
      ok = document.execCommand("copy");
    } catch (error) {
      ok = false;
    }
    area.remove();
    if (!ok && navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(text).catch(function () {});
    }
    // 1 means the copy happened now. 0 means the caller cannot know yet.
    return ok ? 1 : 0;
  },
  dom_setTitle: function (titlePtr) {
    var title = UTF8ToString(titlePtr);
    if (title) document.title = title;
  },

  dom_envMode__deps: ["$domWrite", "$domEnvModeText"],
  dom_envMode: function () {
    return domWrite(domEnvModeText());
  },

  // One value from window.MaterialEnv. The mode names fall back to the mode, so
  // Env.Mode and Env.Get("MODE") always answer.
  dom_envValue__deps: ["$domWrite", "$domEnvModeText"],
  dom_envValue: function (keyPtr) {
    var key = UTF8ToString(keyPtr);
    var env = globalThis.MaterialEnv;
    var value;
    if (env && Object.prototype.hasOwnProperty.call(env, key)) value = env[key];
    if (value === null || value === undefined) {
      value = key === "MODE" || key === "ENV" ? domEnvModeText() : "";
    }
    return domWrite(String(value));
  },

  dom_setTheme: function (themePtr) {
    var theme = UTF8ToString(themePtr);
    document.documentElement.dataset.theme = theme;
    var meta = document.querySelector('meta[name="theme-color"]');
    if (meta) meta.setAttribute("content", theme === "dark" ? "#141218" : "#fef7ff");
  },

  dom_setAccent: function (accentPtr) {
    document.documentElement.dataset.accent = UTF8ToString(accentPtr);
  },

  dom_setDialog__deps: ["$domGet"],
  dom_setDialog: function (handle, open) {
    var dialog = domGet(handle);
    if (!dialog) return;
    if (open) {
      if (!dialog.open) dialog.showModal();
    } else if (dialog.open) {
      dialog.close();
    }
  },

  // Closes a modal dialog when the pointer lands on the backdrop behind it.
  // A click inside the dialog box keeps it open.
  dom_bindDialogBackdrop__deps: ["$domGet", "$domAddSub"],
  dom_bindDialogBackdrop: function (handle, callback, id) {
    var dialog = domGet(handle);
    if (!dialog) return 0;
    var onBackdrop = function (event) {
      if (!dialog.open || event.target !== dialog) return;
      var box = dialog.getBoundingClientRect();
      var inside =
        event.clientX >= box.left &&
        event.clientX <= box.right &&
        event.clientY >= box.top &&
        event.clientY <= box.bottom;
      if (inside) return;
      dialog.close();
      if (callback) wasmTable.get(callback)(id);
    };
    return domAddSub(dialog, "click", onBackdrop);
  },

  dom_showSnackbar__deps: ["$domGet"],
  dom_showSnackbar: function (handle, milliseconds) {
    var element = domGet(handle);
    if (!element) return;
    element.classList.add("md-snackbar--open");
    clearTimeout(element.__mdTimer);
    if (milliseconds > 0) {
      element.__mdTimer = setTimeout(function () {
        element.classList.remove("md-snackbar--open");
        element.dispatchEvent(new CustomEvent("md-snackbar-hide"));
      }, milliseconds);
    }
  },

  dom_hideSnackbar__deps: ["$domGet"],
  dom_hideSnackbar: function (handle) {
    var element = domGet(handle);
    if (!element) return;
    clearTimeout(element.__mdTimer);
    // A snackbar that is already closed reports nothing, so a page that hides
    // it twice hears one dismiss.
    if (!element.classList.contains("md-snackbar--open")) return;
    element.classList.remove("md-snackbar--open");
    element.dispatchEvent(new CustomEvent("md-snackbar-hide"));
  },

  dom_bindMenu__deps: ["$domGet"],
  dom_bindMenu: function (triggerHandle, menuHandle) {
    var trigger = domGet(triggerHandle);
    var menu = domGet(menuHandle);
    if (!trigger || !menu) return 0;
    // Keeps the menu inside the viewport, even when its trigger sits near an edge.
    var place = function () {
      menu.style.right = "";
      var pad = 8;
      var rect = menu.getBoundingClientRect();
      var vw = document.documentElement.clientWidth;
      var shift = 0;
      if (rect.right > vw - pad) shift = vw - pad - rect.right;
      if (rect.left + shift < pad) shift = pad - rect.left;
      if (shift !== 0) menu.style.right = -shift + "px";
    };
    // The open and the close are reported as events on the menu, so C# hears
    // the click outside and the Escape, which it cannot see on its own.
    var setOpen = function (open) {
      if (open) {
        menu.classList.add("md-menu--open");
        menu.dispatchEvent(new CustomEvent("md-menu-open"));
        place();
      } else if (menu.classList.contains("md-menu--open")) {
        menu.classList.remove("md-menu--open");
        menu.dispatchEvent(new CustomEvent("md-menu-close"));
      }
    };
    var onTrigger = function (event) {
      event.stopPropagation();
      setOpen(!menu.classList.contains("md-menu--open"));
    };
    var onDocument = function (event) {
      if (!menu.contains(event.target) && !trigger.contains(event.target)) setOpen(false);
    };
    var onKey = function (event) {
      if (event.key === "Escape") setOpen(false);
    };
    trigger.addEventListener("click", onTrigger);
    document.addEventListener("click", onDocument);
    document.addEventListener("keydown", onKey);
    domState.subs.push({
      element: trigger,
      name: "click",
      listener: onTrigger,
      extra: [
        [document, "click", onDocument],
        [document, "keydown", onKey],
      ],
    });
    return domState.subs.length - 1;
  },

  dom_closeMenu__deps: ["$domGet"],
  dom_closeMenu: function (handle) {
    var menu = domGet(handle);
    if (!menu || !menu.classList.contains("md-menu--open")) return;
    menu.classList.remove("md-menu--open");
    menu.dispatchEvent(new CustomEvent("md-menu-close"));
  },

  dom_bindContextMenu__deps: ["$domGet"],
  dom_bindContextMenu: function (targetHandle, menuHandle) {
    var target = domGet(targetHandle);
    var menu = domGet(menuHandle);
    if (!target || !menu) return 0;
    var close = function () {
      if (!menu.classList.contains("md-menu--open")) return;
      menu.classList.remove("md-menu--open");
      menu.dispatchEvent(new CustomEvent("md-menu-close"));
    };
    var onOpen = function (event) {
      event.preventDefault();
      menu.classList.add("md-menu--open");
      menu.dispatchEvent(new CustomEvent("md-menu-open"));
      var pad = 8;
      var left = Math.min(event.clientX, window.innerWidth - menu.offsetWidth - pad);
      var top = Math.min(event.clientY, window.innerHeight - menu.offsetHeight - pad);
      menu.style.left = Math.max(pad, left) + "px";
      menu.style.top = Math.max(pad, top) + "px";
    };
    var onOutside = function (event) {
      if (!menu.contains(event.target)) close();
    };
    var onKey = function (event) {
      if (event.key === "Escape") close();
    };
    target.addEventListener("contextmenu", onOpen);
    document.addEventListener("pointerdown", onOutside);
    document.addEventListener("keydown", onKey);
    domState.subs.push({
      element: target,
      name: "contextmenu",
      listener: onOpen,
      extra: [
        [document, "pointerdown", onOutside],
        [document, "keydown", onKey],
      ],
    });
    return domState.subs.length - 1;
  },

  dom_bindOutside__deps: ["$domGet"],
  dom_bindOutside: function (panelHandle, exceptHandle) {
    var panel = domGet(panelHandle);
    var except = domGet(exceptHandle);
    if (!panel) return 0;
    var listener = function (event) {
      if (panel.contains(event.target)) return;
      if (except && except.contains(event.target)) return;
      panel.classList.remove("md-combo--open");
    };
    document.addEventListener("pointerdown", listener);
    domState.subs.push({ element: document, name: "pointerdown", listener: listener });
    return domState.subs.length - 1;
  },

  dom_sortTable__deps: ["$domGet"],
  dom_sortTable: function (handle, column, ascending) {
    var table = domGet(handle);
    var body = table && table.tBodies ? table.tBodies[0] : null;
    if (!body) return;
    // A row-details row belongs to the row above it, so the sort leaves it out
    // and the caller puts it back.
    var rows = Array.from(body.rows).filter(function (row) {
      return !row.classList.contains("md-table__details");
    });
    var text = function (row) {
      var cell = row.cells[column];
      return (cell ? cell.textContent : "").trim();
    };
    var numeric = function (value) {
      return /^-?[\d.,\s]+$/.test(value);
    };
    rows.sort(function (a, b) {
      var av = text(a);
      var bv = text(b);
      var result;
      if (av && bv && numeric(av) && numeric(bv)) {
        result = parseFloat(av.replace(/[^\d.-]/g, "")) - parseFloat(bv.replace(/[^\d.-]/g, ""));
      } else {
        result = av.localeCompare(bv, undefined, { numeric: true, sensitivity: "base" });
      }
      return ascending ? result : -result;
    });
    for (var i = 0; i < rows.length; i++) body.appendChild(rows[i]);
  },

  dom_fileNames__deps: ["$domGet", "$domWrite"],
  dom_fileNames: function (handle) {
    var input = domGet(handle);
    if (!input || !input.files) return domWrite("");
    var names = [];
    for (var i = 0; i < input.files.length; i++) names.push(input.files[i].name);
    return domWrite(names.join("\n"));
  },

  dom_fileInfo__deps: ["$domGet", "$domWrite"],
  dom_fileInfo: function (handle) {
    var input = domGet(handle);
    if (!input || !input.files) return domWrite("");
    var lines = [];
    for (var i = 0; i < input.files.length; i++) {
      var file = input.files[i];
      lines.push(file.name + "\t" + file.size + "\t" + file.type);
    }
    return domWrite(lines.join("\n"));
  },

  dom_validate__deps: ["$domGet"],
  dom_validate: function (handle) {
    var form = domGet(handle);
    return form && form.reportValidity() ? 1 : 0;
  },

  dom_reset__deps: ["$domGet"],
  dom_reset: function (handle) {
    var form = domGet(handle);
    if (form) form.reset();
  },
});
