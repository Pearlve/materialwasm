// The DOM side of the AOT demo. C# calls these through P/Invoke, so every
// string is a UTF-8 pointer and every element is an integer handle.

mergeInto(LibraryManager.library, {
  $domState: {
    elements: [null],
    subs: [null],
    // The slots that a release or a stop gave back, ready for the next element
    // or listener. A page that makes and removes nodes keeps its tables short.
    freeElements: [],
    freeSubs: [],
    // The slot of each live listener, by its serial. A stop reads this table,
    // so an id that a stop already used names nothing and cannot touch the
    // listener that took its slot.
    serials: {},
    // The slot of each live element, by its handle. A release deletes the entry,
    // so a handle that a release already used names nothing and cannot touch the
    // element that took its slot.
    elementSlots: {},
    nextSerial: 1,
    scratch: 0,
    size: 0,
    // The bytes the last string needed, when it did not fit. C# reads it with
    // dom_needed, grows the buffer and asks again.
    needed: 0,
    // The answers whose body C# has not finished reading, by request id.
    fetches: {},
  },

  // The element of a handle, or null. The handle is a serial, so a handle that
  // a release already used names no element, even when its slot is in use.
  $domGet: function (handle) {
    var slot = domState.elementSlots[handle];
    return slot === undefined ? null : (domState.elements[slot] || null);
  },



  // Keeps one element in a slot that a release gave back when there is one, so a
  // page that makes and removes nodes does not grow the table. The handle it
  // gives back is a serial and not the slot, so a handle that C# still holds
  // after a release never names the element that took its place.
  $domPut__deps: ["$domState"],
  $domPut: function (element) {
    var slot = domState.freeElements.pop();
    if (slot === undefined) {
      slot = domState.elements.length;
      domState.elements.push(element);
    } else {
      domState.elements[slot] = element;
    }

    var handle = domState.nextSerial++;
    domState.elementSlots[handle] = slot;
    // The element keeps its own handle, so a release can find its children.
    element.__mdSerial = handle;
    return handle;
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

  // Keeps one listener in the table, in a slot that a stop gave back when there
  // is one, so a page that binds and unbinds does not grow the table. The id it
  // gives back is a serial and not the slot, so an id that an old subscription
  // still holds never names a newer listener.
  $domAddEntry__deps: ["$domState"],
  $domAddEntry: function (entry) {
    var slot = domState.freeSubs.pop();
    if (slot === undefined) {
      slot = domState.subs.length;
      domState.subs.push(entry);
    } else {
      domState.subs[slot] = entry;
    }

    var serial = domState.nextSerial++;
    entry.serial = serial;
    domState.serials[serial] = slot;
    return serial;
  },

  $domAddSub__deps: ["$domAddEntry"],
  $domAddSub: function (element, eventName, listener, handlerId) {
    element.addEventListener(eventName, listener);
    var serial = domAddEntry({ element: element, name: eventName, listener: listener, id: handlerId });

    // The element keeps the ids of its listeners, so a release can stop them all
    // when the subtree leaves the page. A listener of a menu has no handler of
    // its own, so its id is 0.
    if (!element.__mdSubs) element.__mdSubs = [];
    element.__mdSubs.push(serial);
    return serial;
  },

  // Lets go of the object URL of an audio element, so a removed file does not
  // stay in memory for the life of the page.
  $domDropAudioUrl: function (element) {
    if (!element || !element.__mdObjectUrl) return;
    try {
      if (typeof URL !== "undefined" && URL.revokeObjectURL) URL.revokeObjectURL(element.__mdObjectUrl);
    } catch (e) {}
    element.__mdObjectUrl = null;
  },

  // Stops an audio element and moves it back to the start.
  $domStopAudio: function (audio) {
    try { audio.pause(); } catch (e) {}
    try { audio.currentTime = 0; } catch (e) {}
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
      // A host that leaves mid-animation, or a page with the animation turned
      // off, would keep the span on the page. A fallback timer takes it either
      // way; removing a span that is already gone does nothing.
      setTimeout(function () { ripple.remove(); }, 1000);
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

    // A placed panel is the only thing worth a scan here, so a record that
    // cannot hold one is skipped before placeAll runs over it. The placement
    // answers the same whatever the page did.
    function holdsPlace(node) {
      return node && node.nodeType === 1 &&
        ((node.matches && node.matches("[data-place]")) ||
         (node.querySelector && node.querySelector("[data-place]")));
    }

    if (typeof MutationObserver !== "undefined") {
      new MutationObserver(function (records) {
        for (var i = 0; i < records.length; i++) {
          var record = records[i];
          if (record.type === "attributes") {
            if (holdsPlace(record.target)) placeAll(record.target);
          } else {
            for (var j = 0; j < record.addedNodes.length; j++) {
              if (holdsPlace(record.addedNodes[j])) placeAll(record.addedNodes[j]);
            }
          }
        }
      }).observe(document.body, { childList: true, subtree: true, attributes: true, attributeFilter: ["class"] });
    }

    Array.prototype.forEach.call(document.querySelectorAll("[data-place]"), placeOne);
  },

  /// Keeps the Tab key inside an open dialog, and gives focus back on close.
  $focusTrap: function () {
    function openDialog() {
      var list = document.querySelectorAll("dialog[open], [role=\"dialog\"]");
      for (var i = list.length - 1; i >= 0; i--) {
        // A dialog on a hidden route page is open in the DOM, but it is not
        // visible and must not take the Tab trap from the visible dialog.
        var visible = list[i].offsetParent !== null ||
          (list[i].getClientRects && list[i].getClientRects().length > 0);
        if (!visible) continue;
        if (list[i].tagName === "DIALOG") {
          if (list[i].open) return list[i];
        } else {
          return list[i];
        }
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

    // A dialog is the only thing worth a whole-document scan here, so a record
    // that cannot hold one is skipped before the scan runs. The enter and the
    // leave answer the same whatever the page did, so skipping a record that
    // holds no dialog changes nothing.
    function isDialog(node) {
      return node && node.nodeType === 1 &&
        (node.tagName === "DIALOG" || (node.getAttribute && node.getAttribute("role") === "dialog"));
    }
    function holdsDialog(nodes) {
      for (var i = 0; i < nodes.length; i++) {
        var node = nodes[i];
        if (!node || node.nodeType !== 1) continue;
        if (isDialog(node)) return true;
        if (node.querySelector && node.querySelector("dialog, [role='dialog']")) return true;
      }
      return false;
    }

    if (typeof MutationObserver !== "undefined") {
      new MutationObserver(function (records) {
        for (var i = 0; i < records.length; i++) {
          var record = records[i];
          if (record.type === "attributes"
            ? isDialog(record.target)
            : holdsDialog(record.addedNodes) || holdsDialog(record.removedNodes)) {
            var box = openDialog();
            if (box) enter(box);
            else leave();
            return;
          }
        }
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
      // A disabled tab is skipped: it stays out of the focus order.
      var list = Array.prototype.filter.call(bar.querySelectorAll("[role='tab']"), function (tab) {
        return !tab.disabled && tab.getAttribute("aria-disabled") !== "true";
      });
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

    // A palette dialog is the only thing worth a whole-document scan here, so a
    // record that cannot hold one is skipped before the scan runs. The enter
    // and the holder answer the same whatever the page did.
    function isPalette(node) {
      return node && node.nodeType === 1 &&
        node.tagName === "DIALOG" && node.classList && node.classList.contains("md-palette");
    }
    function holdsPalette(nodes) {
      for (var i = 0; i < nodes.length; i++) {
        var node = nodes[i];
        if (!node || node.nodeType !== 1) continue;
        if (isPalette(node)) return true;
        if (node.querySelector && node.querySelector("dialog.md-palette")) return true;
      }
      return false;
    }

    // A palette that appears takes focus in its search field.
    if (typeof MutationObserver !== "undefined") {
      new MutationObserver(function (records) {
        for (var i = 0; i < records.length; i++) {
          var record = records[i];
          if (record.type === "attributes"
            ? isPalette(record.target)
            : holdsPalette(record.addedNodes) || holdsPalette(record.removedNodes)) {
            var palette = shownPalette();
            if (palette) enter(palette);
            else holder = null;
            return;
          }
        }
      }).observe(document.body, { childList: true, subtree: true, attributes: true, attributeFilter: ["open"] });
    }
  },

  /// A long list keeps only the rows in view on the page. A row that comes into
  /// view is made at that moment, when the page offers a way to make one, so a
  /// list of ten thousand rows starts with about fifteen. Each row keeps the
  /// height it has, so a tall row pushes the rows below it down.
  $virtualList: function () {
    var saved = Module["__mdVirtualList"];
    if (saved) return saved;

    var rowClass = "md-vlist__row";
    var keep = 6;

    // The top of every row, from the heights that are known. A row that is not
    // on the page yet counts with the guess, until it is measured once.
    function offsets(st) {
      var starts = new Array(st.count);
      var y = 0;
      for (var i = 0; i < st.count; i++) {
        starts[i] = y;
        y += st.heights[i] || st.hint;
      }
      st.starts = starts;
      st.total = y;
      st.items.style.height = y + "px";
    }

    // The row that holds this point of the list.
    function indexAt(st, y) {
      var lo = 0;
      var hi = st.count - 1;
      var found = 0;
      while (lo <= hi) {
        var mid = (lo + hi) >> 1;
        if (st.starts[mid] <= y) { found = mid; lo = mid + 1; }
        else { hi = mid - 1; }
      }
      return found;
    }

    // The row on the page, made now when the page has a row maker.
    function element(st, k) {
      if (!st.lazy) return st.rows[k];
      var known = st.built[k];
      if (known) return known;
      // The row maker adds one row to the box, so the new row is the last one.
      st.make(k);
      var row = st.items.lastElementChild;
      if (!row) return null;
      row.__vindex = k;
      st.built[k] = row;
      return row;
    }

    function draw(st) {
      if (!st.count) return;
      var list = st.list;

      // A list that is not on the page yet has no heights: draw it when the page
      // takes it, and not before.
      if (!list.isConnected) { st.waiting = true; return; }
      st.waiting = false;

      var items = st.items;
      var first = indexAt(st, list.scrollTop) - keep;
      if (first < 0) first = 0;
      var last = indexAt(st, list.scrollTop + list.clientHeight) + 1 + keep;
      if (last > st.count) last = st.count;

      var dirty = false;
      for (var i = st.shown.length - 1; i >= 0; i--) {
        var goneAt = st.shown[i];
        if (goneAt >= first && goneAt < last) continue;
        var gone = st.lazy ? st.built[goneAt] : st.rows[goneAt];
        if (gone && gone.parentNode) gone.parentNode.removeChild(gone);
        if (st.lazy) delete st.built[goneAt];
        st.shown.splice(i, 1);
      }

      for (var k = first; k < last; k++) {
        if (st.shown.indexOf(k) >= 0) continue;
        var row = element(st, k);
        if (!row) continue;
        row.style.contentVisibility = "visible";
        row.style.position = "absolute";
        row.style.left = "0";
        row.style.right = "0";
        row.style.top = (st.starts[k] || 0) + "px";
        // A screen reader still hears where a row sits in the whole list.
        row.setAttribute("aria-posinset", String(k + 1));
        row.setAttribute("aria-setsize", String(st.count));

        // Keep the reading order of the rows that are on the page.
        var next = null;
        for (var c = items.firstElementChild; c; c = c.nextElementSibling) {
          if (c === row) continue;
          if (c.__vindex !== undefined && c.__vindex > k) { next = c; break; }
        }
        if (next) items.insertBefore(row, next);
        else if (row.parentNode !== items) items.appendChild(row);

        // The real height of the row is the step from here down. It is rounded
        // up, so a height of 44.6 does not let the next row creep up 0.4 px.
        var h = Math.ceil(row.getBoundingClientRect().height);
        if (h > 0 && st.heights[k] !== h) { st.heights[k] = h; dirty = true; }
        st.shown.push(k);
      }

      if (dirty) {
        offsets(st);
        for (var j = 0; j < st.shown.length; j++) {
          var index = st.shown[j];
          var el = st.lazy ? st.built[index] : st.rows[index];
          if (el) el.style.top = (st.starts[index] || 0) + "px";
        }
      }
    }

    // A list the page made no row maker for keeps the rows it has in the markup.
    function setup(list) {
      var items = list.querySelector(".md-vlist__items");
      if (!items || items.__vlist) return;
      var rows = Array.prototype.slice.call(items.getElementsByClassName(rowClass));
      if (rows.length < 30) return;

      for (var j = 0; j < rows.length; j++) {
        rows[j].__vindex = j;
        rows[j].setAttribute("aria-posinset", String(j + 1));
        rows[j].setAttribute("aria-setsize", String(rows.length));
      }

      // The guess for a row that is not on the page yet comes from the size hint
      // the markup sets. The draw measures the rows it puts on the page, so a
      // guess that is wrong is gone after the first look.
      var hint = 44;
      var size = rows[0].style.containIntrinsicSize;
      if (size) {
        var parts = size.split(" ");
        var last = parseFloat(parts[parts.length - 1]);
        if (last > 0) hint = last;
      }
      var st = {
        list: list,
        items: items,
        count: rows.length,
        hint: hint,
        heights: new Array(rows.length),
        rows: rows,
        shown: [],
        lazy: false,
      };
      items.__vlist = st;
      items.style.position = "relative";
      offsets(st);

      for (var i = 0; i < rows.length; i++) {
        if (rows[i].parentNode) rows[i].parentNode.removeChild(rows[i]);
      }

      // A list that is set up again must let go of its old watcher and its old
      // scroll listener, or every re-setup stacks another of each, and each
      // holds the heights and the rows of the list it replaced.
      if (items.__vlistWatch) {
        items.__vlistWatch.disconnect();
        items.__vlistWatch = null;
      }
      if (items.__vlistScroll) {
        list.removeEventListener("scroll", items.__vlistScroll);
        items.__vlistScroll = null;
      }

      if (typeof MutationObserver !== "undefined") {
        var watch = new MutationObserver(function () {
          // Our own window counts as the page rows; any other count is new rows.
          if (items.getElementsByClassName(rowClass).length !== st.shown.length) {
            items.__vlist = null;
            setup(list);
          }
        });
        watch.observe(items, { childList: true });
        items.__vlistWatch = watch;
      }

      var scroll = function () { draw(st); };
      items.__vlistScroll = scroll;
      list.addEventListener("scroll", scroll);
      draw(st);
    }

    // Makes a list whose page has a row maker, and draws the first window.
    function register(items, count, hint, callback, id) {
      var list = items.parentNode;
      if (!list || items.__vlist || count <= 0) return;
      items.style.position = "relative";

      var call = null;
      var st = {
        list: list,
        items: items,
        count: count,
        hint: hint > 0 ? hint : 44,
        heights: new Array(count),
        built: {},
        shown: [],
        lazy: true,
        make: function (index) {
          if (!call) call = wasmTable.get(callback);
          call(id, index);
        },
      };
      items.__vlist = st;
      offsets(st);
      list.addEventListener("scroll", function () { draw(st); });
      draw(st);
    }

    function scan() {
      var lists = document.querySelectorAll(".md-vlist");
      for (var i = 0; i < lists.length; i++) {
        var items = lists[i].querySelector(".md-vlist__items");
        // A list that waited for the page draws now that the page holds it.
        if (items && items.__vlist) {
          if (items.__vlist.waiting) draw(items.__vlist);
          continue;
        }
        setup(lists[i]);
      }
    }

    var api = { scan: scan, register: register };
    Module["__mdVirtualList"] = api;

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
    return api;
  },

  /// A click outside an open menu, popover, field panel or speed dial closes it,
  /// and so does Escape. The page hears mdclose on the open element, sets its own
  /// open state, and the next paint keeps the panel closed. A panel a C# control
  /// bound keeps its own listener, so this one leaves it alone.
  $outsideClose: function () {
    var open = [".md-menu--open", ".md-popover--open", ".md-combo--open", ".md-speed-dial--open"];

    // The part of the page that owns the panel: a click inside it is not outside.
    function boxOf(panel) {
      return panel.closest(".md-menu-anchor, .md-split, .md-popover-anchor, .md-combo, .md-speed-dial") || panel;
    }

    function close(panel) {
      if (panel.__mdBound) return;
      panel.classList.remove("md-menu--open");
      panel.classList.remove("md-popover--open");
      panel.classList.remove("md-combo--open");
      panel.classList.remove("md-speed-dial--open");
      // The control hears close and sets its own open flag to false.
      panel.dispatchEvent(new CustomEvent("close", { bubbles: true }));
    }

    document.addEventListener("pointerdown", function (event) {
      // One query for every open panel, not one per kind. The close takes the
      // panel off whichever class it carries, so the set is the same.
      var list = document.querySelectorAll(open.join(", "));
      for (var i = 0; i < list.length; i++) {
        var panel = list[i];
        if (boxOf(panel).contains(event.target)) continue;
        close(panel);
      }
    }, true);

    document.addEventListener("keydown", function (event) {
      if (event.key !== "Escape") return;
      // One query for every open panel, not one per kind.
      var list = document.querySelectorAll(open.join(", "));
      for (var i = 0; i < list.length; i++) close(list[i]);
    });
  },

  /// A dialog of the markup opens as a modal one: it dims the page, takes the
  /// focus, closes on Escape and on a click behind it, and the page hears mdclose
  /// on the dialog so its own open flag goes back to false. The page marks the
  /// state with data-open, so the native open attribute stays the browser's.
  $modalDialogs: function () {
    function wanted(dialog) {
      return dialog.getAttribute("data-open") === "true";
    }

    function settle(dialog) {
      // Only a dialog of the markup has data-open. A C# dialog keeps its own
      // open and close calls.
      if (!dialog.hasAttribute("data-open")) { dialog.__mdQuiet = false; return; }
      if (!wanted(dialog)) {
        // The page agrees the dialog is closed, so the next open is free. The
        // page turns its flag off on a footer action and on Escape, so the
        // dialog hides both ways.
        dialog.__mdQuiet = false;
        if (dialog.open) dialog.close();
        return;
      }
      // The close ran a moment ago; the page has not answered it yet, so the old
      // data-open is not a reason to show the dialog again.
      if (dialog.__mdQuiet) return;
      if (!dialog.open) {
        try { dialog.showModal(); }
        catch (error) { dialog.setAttribute("open", ""); }
      }
    }

    // The native close event tells the control, so the page hides the dialog.
    // A browser can hold that event back or drop it, so the control gets one
    // here, at once, and its Open flag goes back to false.
    function tell(dialog) {
      if (!dialog.open) return;
      dialog.__mdQuiet = true;
      dialog.close();
      dialog.dispatchEvent(new Event("close"));
    }

    // A pointer outside the open dialog landed on the backdrop, which the browser
    // reports as the page behind it.
    document.addEventListener("pointerdown", function (event) {
      // Only a markup dialog answers this listener. A C# dialog or a static
      // open example keeps open there without data-open and must not hide the
      // markup dialog that really is on top.
      var list = document.querySelectorAll("dialog.md-dialog[data-open][open]");
      if (list.length === 0) return;
      var dialog = list[list.length - 1];
      // The browser reports a click on the backdrop as a click on the dialog box
      // itself, so only a child of the box is a click inside the dialog.
      if (event.target !== dialog && dialog.contains(event.target)) return;
      // A dialog whose page keeps the click outside open stays open there.
      if (dialog.getAttribute("data-close-on-outside-click") === "false") return;
      if (wanted(dialog)) tell(dialog);
    }, true);

    // A dialog that keeps Escape open stops the close request here. Cancel is
    // not always cancelable, so the key press itself is the guard.
    document.addEventListener("keydown", function (event) {
      if (event.key !== "Escape") return;
      var list = document.querySelectorAll("dialog.md-dialog[open]");
      if (list.length === 0) return;
      var dialog = list[list.length - 1];
      if (dialog.getAttribute("data-close-on-escape") === "false") event.preventDefault();
    }, true);

    document.addEventListener("cancel", function (event) {
      var dialog = event.target;
      if (!dialog || dialog.tagName !== "DIALOG") return;
      if (!dialog.hasAttribute("data-open")) {
        // A C# dialog whose page keeps Escape open stops the close here.
        if (dialog.getAttribute("data-close-on-escape") === "false") {
          event.preventDefault();
          return;
        }
        // A C# dialog closes itself, and the browser holds back the close event,
        // so the control gets one here, before the dialog goes.
        dialog.dispatchEvent(new Event("close"));
        return;
      }
      event.preventDefault();
      // A dialog whose page keeps Escape open stays open; a footer action closes it.
      if (dialog.getAttribute("data-close-on-escape") === "false") return;
      if (wanted(dialog)) tell(dialog);
      else dialog.close();
    }, true);

    function all() {
      var list = document.querySelectorAll("dialog.md-dialog");
      for (var i = 0; i < list.length; i++) settle(list[i]);
    }

    // A dialog of the markup is the only thing worth a whole-document scan
    // here, so a record that cannot hold one is skipped before the scan runs.
    // The settle answers the same whatever the page did.
    function isMarkupDialog(node) {
      return node && node.nodeType === 1 &&
        node.tagName === "DIALOG" && node.classList && node.classList.contains("md-dialog");
    }
    function holdsMarkupDialog(nodes) {
      for (var i = 0; i < nodes.length; i++) {
        var node = nodes[i];
        if (!node || node.nodeType !== 1) continue;
        if (isMarkupDialog(node)) return true;
        if (node.querySelector && node.querySelector("dialog.md-dialog")) return true;
      }
      return false;
    }

    all();
    if (typeof MutationObserver !== "undefined") {
      new MutationObserver(function (records) {
        for (var i = 0; i < records.length; i++) {
          var record = records[i];
          if (record.type === "attributes"
            ? isMarkupDialog(record.target)
            : holdsMarkupDialog(record.addedNodes) || holdsMarkupDialog(record.removedNodes)) {
            all();
            return;
          }
        }
      }).observe(document.body, { childList: true, subtree: true, attributes: true, attributeFilter: ["data-open", "open"] });
    }
  },

  /// A page says yes to a file over a box that carries data-drop, so the drop
  /// lands there and the browser does not open the file itself.
  $dropTargets: function () {
    function target(event) {
      return event.target.closest && event.target.closest('[data-drop="true"]');
    }

    document.addEventListener("dragover", function (event) {
      if (target(event)) event.preventDefault();
    }, true);

    document.addEventListener("drop", function (event) {
      if (target(event)) event.preventDefault();
    }, true);
  },

  // A native form reset, from a button with type="reset" or form.reset(),
  // clears a file input without a change event. Wait for the browser to clear
  // the input, then send its change event so a FileField shows no file, stops
  // its audio and lets go of its object URL.
  $formResets: function () {
    document.addEventListener("reset", function (event) {
      var form = event.target;
      if (!form || form.tagName !== "FORM" || event.defaultPrevented) return;
      if (form.__mdResetSync) return;
      var inputs = [];
      try {
        var found = form.querySelectorAll('input.md-upload__input[type="file"]');
        for (var i = 0; i < found.length; i++) {
          if (found[i].value || (found[i].files && found[i].files.length)) inputs.push(found[i]);
        }
      } catch (e) {}
      if (inputs.length === 0) return;
      setTimeout(function () {
        for (var j = 0; j < inputs.length; j++) {
          var input = inputs[j];
          // A reset listener can stop the reset, which keeps the file in place.
          if (input.value || (input.files && input.files.length)) continue;
          try { input.dispatchEvent(new Event("change", { bubbles: true })); } catch (e) {}
        }
      }, 0);
    });
  },

  // Gives dom.js's list engine a row maker, so a list the page makes costs only
  // the rows in view.
  dom_virtualList__deps: ["$domGet", "$virtualList"],
  dom_virtualList: function (itemsHandle, count, hint, callback, id) {
    var items = domGet(itemsHandle);
    if (!items) return;
    virtualList().register(items, count, hint, callback, id);
  },

  dom_set_start__deps: ["$watchPanels", "$focusTrap", "$menuKeys", "$tabKeys", "$paletteKeys", "$virtualList", "$outsideClose", "$modalDialogs", "$dropTargets", "$formResets"],
  dom_set_start: function (start) {
    var call = wasmTable.get(start);
    Module["md_start"] = call;
    globalThis.__materialStart = call;
    watchPanels();
    focusTrap();
    menuKeys();
    tabKeys();
    paletteKeys();
    outsideClose();
    modalDialogs();
    dropTargets();
    formResets();
    virtualList();
    var hook = typeof Module["onMaterialStart"] === "function"
      ? Module["onMaterialStart"]
      : (globalThis.Module && typeof globalThis.Module.onMaterialStart === "function"
        ? globalThis.Module.onMaterialStart
        : (typeof globalThis.onMaterialStart === "function" ? globalThis.onMaterialStart : null));
    if (hook) {
      hook(call);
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

  // Stops one listener: it leaves the element, its slot goes back, and C# drops
  // the handler when the caller gives a forget function. The id is the serial
  // that domAddEntry gave, so an id that a stop already used finds no slot: a
  // second stop of an old subscription cannot remove the listener that took its
  // place.
  $domStopSub__deps: ["$domState"],
  $domStopSub: function (serial, forget) {
    var slot = domState.serials[serial];
    if (slot === undefined) return;

    delete domState.serials[serial];
    var sub = domState.subs[slot];
    if (!sub || sub.serial !== serial) return;

    domState.subs[slot] = null;
    domState.freeSubs.push(slot);

    sub.element.removeEventListener(sub.name, sub.listener);
    // A menu or a context menu also listens on the document. Leaving those
    // listeners behind would keep the removed menu in memory.
    if (sub.extra) {
      for (var i = 0; i < sub.extra.length; i++) {
        sub.extra[i][0].removeEventListener(sub.extra[i][1], sub.extra[i][2]);
      }
    }

    // The id goes off the list of its element, so a release does not stop it
    // again.
    var ids = sub.element.__mdSubs;
    if (ids) {
      var at = ids.indexOf(serial);
      if (at >= 0) ids.splice(at, 1);
    }

    // C# holds the handler, and only C# can drop it. A listener of a menu has no
    // handler of its own, so it passes none. A C# function pointer arrives as a
    // table index; an AOT callback wrapper can arrive as a function instead.
    if (forget && sub.id) {
      if (typeof forget === "function") forget(sub.id);
      else wasmTable.get(forget)(sub.id);
    }
  },

  // Stops every listener of one element. A release walks the elements of a
  // subtree and calls this for each one.
  $domStopSubsOf__deps: ["$domStopSub"],
  $domStopSubsOf: function (element, forget) {
    var ids = element.__mdSubs;
    if (!ids) return;

    // The list changes under the loop, so each id leaves it before the stop runs.
    while (ids.length > 0) domStopSub(ids.pop(), forget);
    element.__mdSubs = undefined;
  },

  // Stops one listener of a live element, as a page does when it lets go of a
  // control. The subscription drops its own handler in C#, so it passes none.
  dom_off__deps: ["$domStopSub"],
  dom_off: function (id) {
    domStopSub(id, null);
  },

  // Lets go of the handles of one element and every element under it, so a
  // subtree that leaves the page can be collected. The listeners of the subtree
  // stop too: a child's listener would keep the child, and the handler in C#
  // would keep the control that made it, for the life of the page. The forget
  // function takes each handler id that C# must drop. The handle is a serial, so
  // a handle that a release already used, or that C# calls again by mistake,
  // finds no element and cannot give back the slot of the element that holds it
  // now.
  dom_release__deps: ["$domState", "$domStopSubsOf", "$domDropAudioUrl"],
  dom_release: function (handle, forget) {
    var slot = domState.elementSlots[handle];
    if (slot === undefined) return;

    delete domState.elementSlots[handle];
    var element = domState.elements[slot];
    if (!element) return;

    domState.elements[slot] = null;
    domState.freeElements.push(slot);
    element.__mdSerial = undefined;
    domDropAudioUrl(element);

    // The listeners of this element go while it still has its own slot.
    domStopSubsOf(element, forget);

    var children = element.getElementsByTagName("*");
    for (var i = 0; i < children.length; i++) {
      var h = children[i].__mdSerial;
      if (h === undefined) continue;
      var childSlot = domState.elementSlots[h];
      if (childSlot === undefined) continue;
      delete domState.elementSlots[h];
      // A child that a release already let go has no element to give back.
      if (domState.elements[childSlot]) {
        domState.elements[childSlot] = null;
        domState.freeElements.push(childSlot);
      }
      children[i].__mdSerial = undefined;
      domDropAudioUrl(children[i]);
      domStopSubsOf(children[i], forget);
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

  // Runs a callback on the main thread. A call from another thread queues the
  // callback for the main thread's event loop, so it can change the page.
  dom_post__sig: "vii",
  dom_post__proxy: "async",
  dom_post: function (callback, id) {
    wasmTable.get(callback)(id);
  },

  // Copies the next part of a stored answer into the buffer C# owns, and
  // returns how many bytes it copied. The entry keeps its read position, so a
  // body of any size travels a chunk at a time.
  $domFetchCopy__deps: ["$domState"],
  // Copies the next part of a stored answer into the buffer C# owns, and
  // returns how many bytes it copied. The entry keeps its chunks, so a body of
  // any size travels a chunk at a time and the page does not wait for the whole
  // answer before C# reads it.
  $domFetchCopy__deps: ["$domState"],
  $domFetchCopy: function (entry, bufferPtr, capacity) {
    var copied = 0;
    while (copied < capacity && entry.chunks.length > 0) {
      var chunk = entry.chunks[0];
      var left = chunk.length - entry.offset;
      var count = capacity - copied < left ? capacity - copied : left;
      if (count <= 0) break;
      HEAPU8.set(chunk.subarray(entry.offset, entry.offset + count), bufferPtr + copied);
      entry.offset += count;
      copied += count;
      if (entry.offset >= chunk.length) {
        entry.chunks.shift();
        entry.offset = 0;
      }
    }
    return copied;
  },

  // Starts a request through the browser and streams the answer. The headers
  // arrive first, and then each chunk of the body as it arrives. The callback
  // takes (id, kind, value): 0 is the status and the headers, 1 is body bytes
  // ready, 2 is the end of the body, and 3 is a failure (value 1 when the
  // request was stopped). C# copies the bytes with dom_fetchRead, aborts with
  // dom_fetchCancel, and lets the answer go with dom_fetchClose. The request
  // does not block the page.
  dom_fetch__deps: ["$domState"],
  dom_fetch: function (methodPtr, urlPtr, headersPtr, bodyPtr, bodyLength, cookie, id, callbackPtr) {
    var reply = wasmTable.get(callbackPtr);
    var entry = {
      status: 0,
      headers: "",
      chunks: [],
      offset: 0,
      controller: new AbortController(),
      reader: null,
      failed: false,
    };
    domState.fetches[id] = entry;

    function fail(error) {
      var current = domState.fetches[id];
      if (!current || current.failed) return;
      current.failed = true;
      var aborted = error && error.name === "AbortError";
      reply(id, 3, aborted ? 1 : 0, 0);
    }

    try {
      var method = UTF8ToString(methodPtr) || "GET";
      var url = UTF8ToString(urlPtr);
      var headerText = headersPtr ? UTF8ToString(headersPtr) : "";
      var options = { method: method, mode: "cors", signal: entry.controller.signal };
      if (cookie) options.credentials = "include";

      var headers = new Headers();
      if (headerText) {
        var lines = headerText.split("\n");
        for (var i = 0; i < lines.length; i++) {
          var line = lines[i];
          if (!line) continue;
          var at = line.indexOf(":");
          if (at <= 0) continue;
          try {
            headers.append(line.substring(0, at).trim(), line.substring(at + 1).trim());
          } catch (ignored) {
            // The browser refuses a header name or value it cannot send.
          }
        }
      }
      options.headers = headers;

      // The body travels as bytes, so a binary upload is not changed. A length
      // below zero means there is no body.
      if (bodyLength >= 0) {
        options.body = HEAPU8.slice(bodyPtr, bodyPtr + bodyLength);
      }

      fetch(url, options).then(function (response) {
        if (!domState.fetches[id]) return;
        entry.status = response.status;
        var out = [];
        response.headers.forEach(function (value, name) {
          out.push(name + ": " + String(value).replace(/[\r\n]+/g, " "));
        });
        entry.headers = out.join("\n");
        reply(id, 0, response.status, 0);

        if (!response.body || typeof response.body.getReader !== "function") {
          return response.arrayBuffer().then(function (buffer) {
            if (!domState.fetches[id]) return;
            if (buffer.byteLength > 0) {
              entry.chunks.push(new Uint8Array(buffer));
              reply(id, 1, buffer.byteLength, 0);
            }
            if (domState.fetches[id]) reply(id, 2, 0, 0);
          });
        }

        var reader = response.body.getReader();
        entry.reader = reader;
        function pump() {
          reader.read().then(function (part) {
            if (!domState.fetches[id]) return;
            if (part.done) {
              reply(id, 2, 0, 0);
              return;
            }
            if (part.value && part.value.length > 0) {
              entry.chunks.push(part.value);
              reply(id, 1, part.value.length, 0);
            }
            pump();
          }, fail);
        }
        pump();
      }).catch(fail);
    } catch (error) {
      fail(error);
    }
  },

  // Copies the next part of the answer into the buffer, and returns the number
  // of bytes it copied. 0 means no part is ready yet or the answer is gone.
  dom_fetchRead__deps: ["$domState", "$domFetchCopy"],
  dom_fetchRead: function (id, bufferPtr, capacity) {
    var entry = domState.fetches[id];
    return entry ? domFetchCopy(entry, bufferPtr, capacity) : 0;
  },

  // The headers of the answer as lines of "Name: value", in the shared string
  // buffer.
  dom_fetchHeaders__deps: ["$domState", "$domWrite"],
  dom_fetchHeaders: function (id) {
    var entry = domState.fetches[id];
    return domWrite(entry ? entry.headers || "" : "");
  },

  // Stops the request: the page drops the connection and the stream stops.
  dom_fetchCancel__deps: ["$domState"],
  dom_fetchCancel: function (id) {
    var entry = domState.fetches[id];
    if (!entry) return;
    try { entry.controller.abort(); } catch (ignored) {}
    if (entry.reader) {
      try { entry.reader.cancel().catch(function () {}); } catch (ignored) {}
    }
  },

  // Lets the stored body go, once C# has copied it or no longer needs it.
  dom_fetchClose__deps: ["$domState"],
  dom_fetchClose: function (id) {
    var entry = domState.fetches[id];
    if (!entry) return;
    delete domState.fetches[id];
    try { entry.controller.abort(); } catch (ignored) {}
    if (entry.reader) {
      try { entry.reader.cancel().catch(function () {}); } catch (ignored) {}
    }
  },

  // The fields of an event, as lines of "name=value". A click carries where it
  // happened, a key event carries the key, and a box carries its value.
  $domEventText: function (event) {
    var target = event.target || {};
    function text(value) {
      var out = value === undefined || value === null ? "" : String(value);
      return out.replace(/[\r\n]+/g, " ");
    }
    return [
      "type=" + text(event.type),
      "clientX=" + text(event.clientX || 0),
      "clientY=" + text(event.clientY || 0),
      "deltaX=" + text(event.deltaX || 0),
      "deltaY=" + text(event.deltaY || 0),
      "key=" + text(event.key),
      "code=" + text(event.code),
      "repeat=" + (event.repeat ? 1 : 0),
      "ctrlKey=" + (event.ctrlKey ? 1 : 0),
      "shiftKey=" + (event.shiftKey ? 1 : 0),
      "altKey=" + (event.altKey ? 1 : 0),
      "metaKey=" + (event.metaKey ? 1 : 0),
      // A check reports its state, as Blazor's change event does for a box:
      // "true" or "false", not the value attribute, which is "on". The kind of
      // box goes along, so the page reads a bool from a check and a text from
      // every other box.
      "value=" + (target.type === "checkbox" ? (target.checked ? "true" : "false") : text(target.value)),
      "field=" + text(target.type),
      "open=" + (target.open ? 1 : 0),
    ].join("\n");
  },

  dom_onData__deps: ["$domGet", "$domAddSub", "$domWrite", "$domEventText"],
  dom_onData: function (handle, namePtr, callback, id) {
    var element = domGet(handle);
    if (!element) return 0;
    return domAddSub(element, UTF8ToString(namePtr), function (event) {
      // A submit that the page handles must not also send the page to the server,
      // which would throw away the page and everything it holds.
      if (event.type === "submit") event.preventDefault();

      wasmTable.get(callback)(id, domWrite(domEventText(event)));
    }, id);
  },

  dom_on__deps: ["$domGet", "$domAddSub"],
  dom_on: function (handle, namePtr, callback, id) {
    var element = domGet(handle);
    if (!element) return 0;
    return domAddSub(element, UTF8ToString(namePtr), function () {
      wasmTable.get(callback)(id);
    }, id);
  },

  dom_onValue__deps: ["$domGet", "$domAddSub", "$domWrite"],
  dom_onValue: function (handle, namePtr, callback, id) {
    var element = domGet(handle);
    if (!element) return 0;
    return domAddSub(element, UTF8ToString(namePtr), function () {
      // A box reports its state, as Blazor's change event does for a box:
      // "true" or "false", not the value attribute, which is "on" by default.
      var text = element.type === "checkbox" ? (element.checked ? "true" : "false") : element.value ?? "";
      wasmTable.get(callback)(id, domWrite(text));
    }, id);
  },

  dom_onChecked__deps: ["$domGet", "$domAddSub"],
  dom_onChecked: function (handle, namePtr, callback, id) {
    var element = domGet(handle);
    if (!element) return 0;
    return domAddSub(element, UTF8ToString(namePtr), function () {
      wasmTable.get(callback)(id, element.checked ? 1 : 0);
    }, id);
  },

  // A details element changes its own open state, so the handler gets that state
  // after the change, the way a click handler gets the event.
  dom_onOpen__deps: ["$domGet", "$domAddSub"],
  dom_onOpen: function (handle, namePtr, callback, id) {
    var element = domGet(handle);
    if (!element) return 0;
    return domAddSub(element, UTF8ToString(namePtr), function () {
      wasmTable.get(callback)(id, element.open ? 1 : 0);
    }, id);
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
    }, id);
  },

  dom_onSubmit__deps: ["$domGet", "$domAddSub"],
  dom_onSubmit: function (handle, callback, id) {
    var element = domGet(handle);
    if (!element) return 0;
    return domAddSub(element, "submit", function (event) {
      event.preventDefault();
      wasmTable.get(callback)(id);
    }, id);
  },

  dom_onKey__deps: ["$domGet", "$domAddSub", "$domWrite"],
  dom_onKey: function (handle, callback, id) {
    var element = domGet(handle);
    if (!element) return 0;
    return domAddSub(element, "keydown", function (event) {
      var key = event.key ?? "";
      // A combobox trigger that is not a native input takes the arrow keys,
      // Home, End, Enter, Space and Escape, so the page must not scroll or
      // activate another control on the same key.
      var tag = element.tagName;
      if (element.getAttribute && element.getAttribute("role") === "combobox"
          && tag !== "INPUT" && tag !== "SELECT" && tag !== "TEXTAREA"
          && (key === "ArrowDown" || key === "ArrowUp" || key === "Home" || key === "End"
              || key === "Enter" || key === " " || key === "Escape")) {
        event.preventDefault();
      }
      wasmTable.get(callback)(id, domWrite(key));
    }, id);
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

  // Moves focus to the first heading the reader can see, so a new page starts
  // at its name. A heading has no tab stop, and the page does not scroll, so
  // the caller can scroll to the top on its own.
  dom_focusHeading: function () {
    var list = document.querySelectorAll("h1, h2, h3, h4, h5, h6");
    for (var i = 0; i < list.length; i++) {
      var heading = list[i];
      if (!heading.getClientRects().length) continue;
      if (!heading.hasAttribute("tabindex")) heading.setAttribute("tabindex", "-1");
      heading.focus({ preventScroll: true });
      return;
    }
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

  // The scroll offset of an element, in pixels, so a control that shows only
  // the rows in view knows where the user is.
  dom_scrollTopOf__deps: ["$domGet"],
  dom_scrollTopOf: function (handle) {
    var element = domGet(handle);
    return element ? Math.round(element.scrollTop || 0) : 0;
  },

  // The visible height of an element, in pixels.
  dom_clientHeightOf__deps: ["$domGet"],
  dom_clientHeightOf: function (handle) {
    var element = domGet(handle);
    return element ? Math.round(element.clientHeight || 0) : 0;
  },

  // The full scrollable height of an element, in pixels.
  dom_scrollHeightOf__deps: ["$domGet"],
  dom_scrollHeightOf: function (handle) {
    var element = domGet(handle);
    return element ? Math.round(element.scrollHeight || 0) : 0;
  },

  // Moves an element to its end, so a tall row does not hide the last one.
  dom_scrollToEnd__deps: ["$domGet"],
  dom_scrollToEnd: function (handle) {
    var element = domGet(handle);
    if (element) element.scrollTop = element.scrollHeight;
  },

  // Scrolls an element by a number of pixels, such as a tab bar one page of
  // tabs at a time.
  dom_scrollBy__deps: ["$domGet"],
  dom_scrollBy: function (handle, left, top) {
    var element = domGet(handle);
    if (element) element.scrollBy({ left: left, top: top, behavior: "smooth" });
  },

  // The height of each child element, rounded up, one per line, so a list or
  // table knows the real height of the rows on the page. The box is read once
  // first, so the browser lays out every row before the measure.
  dom_childHeights__deps: ["$domGet", "$domWrite"],
  dom_childHeights: function (handle) {
    var element = domGet(handle);
    if (!element || !element.children) return domWrite("");
    element.getBoundingClientRect();
    var heights = [];
    for (var i = 0; i < element.children.length; i++) {
      heights.push(Math.ceil(element.children[i].getBoundingClientRect().height));
    }
    return domWrite(heights.join("\n"));
  },

  dom_scrollTop: function () {
    window.scrollTo({ top: 0, behavior: "smooth" });
  },

  dom_hash__deps: ["$domWrite"],
  dom_hash: function () {
    return domWrite(globalThis.location ? globalThis.location.hash || "" : "");
  },

  dom_onHashChange__deps: ["$domAddSub"],
  dom_onHashChange: function (callback, id) {
    if (!globalThis.addEventListener) return 0;
    return domAddSub(globalThis, "hashchange", function () {
      wasmTable.get(callback)(id);
    }, id);
  },

  dom_setHash: function (hashPtr) {
    var hash = UTF8ToString(hashPtr);
    if (globalThis.location) globalThis.location.hash = hash;
  },

  dom_path__deps: ["$domWrite"],
  dom_path: function () {
    return domWrite(globalThis.location ? globalThis.location.pathname || "" : "");
  },

  dom_baseUrl__deps: ["$domWrite"],
  dom_baseUrl: function () {
    var base = globalThis.document ? globalThis.document.baseURI : "";
    if (!base && globalThis.location) base = globalThis.location.href || "";
    return domWrite(base);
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
  // Saves text as a file download. 1 means the download started, 0 means the
  // page could not start it.
  dom_saveText: function (fileNamePtr, textPtr, mimePtr) {
    if (!document || !document.body || typeof Blob === "undefined") return 0;
    var fileName = UTF8ToString(fileNamePtr) || "download.txt";
    var text = UTF8ToString(textPtr);
    var mime = UTF8ToString(mimePtr) || "text/plain";
    try {
      if (!URL || !URL.createObjectURL) return 0;
      var url = URL.createObjectURL(new Blob([text], { type: mime }));
      var link = document.createElement("a");
      link.href = url;
      link.download = fileName;
      link.style.display = "none";
      document.body.appendChild(link);
      link.click();
      link.remove();
      setTimeout(function () { URL.revokeObjectURL(url); }, 1000);
      return 1;
    } catch (error) {
      return 0;
    }
  },
  dom_setTitle: function (titlePtr) {
    var title = UTF8ToString(titlePtr);
    if (title) document.title = title;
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

  dom_setThemeOption: function (namePtr, valuePtr) {
    var name = UTF8ToString(namePtr);
    var value = UTF8ToString(valuePtr);
    var root = document.documentElement;
    if (name === "seed") {
      if (value) root.style.setProperty("--md-accent", value);
      else root.style.removeProperty("--md-accent");
    } else if (name === "direction") {
      root.dir = value || "ltr";
    } else if (name === "lang") {
      if (value) root.setAttribute("lang", value);
      else root.removeAttribute("lang");
    } else if (name === "density" || name === "shape") {
      if (value) root.dataset[name] = value;
      else delete root.dataset[name];
    }
  },

  dom_setControlSize: function (sizePtr) {
    var size = UTF8ToString(sizePtr);
    var nodes = document.querySelectorAll("[data-md-size-auto]");
    for (var i = 0; i < nodes.length; i++) {
      var node = nodes[i];
      node.classList.remove("md-size--small", "md-size--large", "md-size--normal");
      if (size === "small") node.classList.add("md-size--small");
      else if (size === "large") node.classList.add("md-size--large");
      else node.classList.add("md-size--normal");
    }
  },

  dom_getStorage__deps: ["$domWrite"],
  dom_getStorage: function (keyPtr) {
    var key = UTF8ToString(keyPtr);
    var value = "";
    try {
      if (globalThis.localStorage) value = globalThis.localStorage.getItem(key) || "";
    } catch (error) {
      value = "";
    }
    return domWrite(value);
  },

  dom_setStorage: function (keyPtr, valuePtr) {
    var key = UTF8ToString(keyPtr);
    var value = UTF8ToString(valuePtr);
    try {
      if (globalThis.localStorage) globalThis.localStorage.setItem(key, value);
    } catch (error) {
      // Storage can be off, such as in a private window. The page still works.
    }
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
      // A C# dialog whose page keeps the click outside open stays open there.
      if (dialog.getAttribute("data-close-on-outside-click") === "false") return;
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
    return domAddSub(dialog, "click", onBackdrop, id);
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

  dom_bindMenu__deps: ["$domGet", "$domAddEntry"],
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
        trigger.setAttribute("aria-expanded", "true");
        menu.dispatchEvent(new CustomEvent("md-menu-open"));
        place();
      } else if (menu.classList.contains("md-menu--open")) {
        menu.classList.remove("md-menu--open");
        trigger.setAttribute("aria-expanded", "false");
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
    // This menu closes itself, so the markup close leaves it alone.
    menu.__mdBound = true;
    menu.__mdTrigger = trigger;
    trigger.addEventListener("click", onTrigger);
    document.addEventListener("click", onDocument);
    document.addEventListener("keydown", onKey);
    return domAddEntry({
      element: trigger,
      name: "click",
      listener: onTrigger,
      extra: [
        [document, "click", onDocument],
        [document, "keydown", onKey],
      ],
    });
  },

  dom_closeMenu__deps: ["$domGet"],
  dom_closeMenu: function (handle) {
    var menu = domGet(handle);
    if (!menu || !menu.classList.contains("md-menu--open")) return;
    if (menu.__mdTrigger) menu.__mdTrigger.setAttribute("aria-expanded", "false");
    menu.classList.remove("md-menu--open");
    menu.dispatchEvent(new CustomEvent("md-menu-close"));
  },

  dom_bindContextMenu__deps: ["$domGet", "$domAddEntry"],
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
    // This menu closes itself, so the markup close leaves it alone.
    menu.__mdBound = true;
    target.addEventListener("contextmenu", onOpen);
    document.addEventListener("pointerdown", onOutside);
    document.addEventListener("keydown", onKey);
    return domAddEntry({
      element: target,
      name: "contextmenu",
      listener: onOpen,
      extra: [
        [document, "pointerdown", onOutside],
        [document, "keydown", onKey],
      ],
    });
  },

  dom_bindOutside__deps: ["$domGet", "$domAddEntry"],
  dom_bindOutside: function (panelHandle, exceptHandle) {
    var panel = domGet(panelHandle);
    var except = domGet(exceptHandle);
    if (!panel) return 0;
    var close = function () {
      if (!panel.classList.contains("md-combo--open")) return;
      panel.classList.remove("md-combo--open");
      panel.dispatchEvent(new CustomEvent("close", { bubbles: true }));
    };
    var listener = function (event) {
      if (panel.contains(event.target)) return;
      if (except && except.contains(event.target)) return;
      close();
    };
    var onKey = function (event) {
      if (event.key === "Escape") close();
    };
    // This panel closes itself, so the markup close leaves it alone.
    panel.__mdBound = true;
    document.addEventListener("pointerdown", listener);
    document.addEventListener("keydown", onKey);
    return domAddEntry({
      element: document,
      name: "pointerdown",
      listener: listener,
      extra: [[document, "keydown", onKey]],
    });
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

  dom_clearFile__deps: ["$domGet"],
  dom_clearFile: function (handle) {
    var input = domGet(handle);
    if (!input) return;
    // A file input keeps its chosen file until the value is cleared. This lets
    // the user pick the same file again and tells the form it is now empty.
    input.value = "";
  },

  dom_audioLoad__deps: ["$domGet", "$domDropAudioUrl", "$domStopAudio"],
  dom_audioLoad: function (audioHandle, inputHandle) {
    var audio = domGet(audioHandle);
    if (!audio) return 0;

    domDropAudioUrl(audio);
    domStopAudio(audio);
    try { audio.removeAttribute("src"); } catch (e) {}
    try { audio.load(); } catch (e) {}

    var input = domGet(inputHandle);
    if (!input || !input.files) return 0;

    for (var i = 0; i < input.files.length; i++) {
      var file = input.files[i];
      if (!file) continue;
      var type = String(file.type || "").toLowerCase();
      var name = String(file.name || "").toLowerCase();
      if (type.indexOf("audio/") !== 0 &&
          !/\.(mp3|wav|ogg|oga|m4a|aac|flac|opus|weba|mid|midi)$/.test(name)) continue;

      var url = null;
      try {
        if (typeof URL !== "undefined" && URL.createObjectURL) url = URL.createObjectURL(file);
      } catch (e) {}
      if (!url) return 0;

      audio.__mdObjectUrl = url;
      audio.src = url;
      try { audio.load(); } catch (e) {}
      return 1;
    }
    return 0;
  },

  dom_audioPlay__deps: ["$domGet"],
  dom_audioPlay: function (handle) {
    var audio = domGet(handle);
    if (!audio) return;
    try {
      var result = audio.play();
      if (result && result.catch) result.catch(function () {});
    } catch (e) {}
  },

  dom_audioPause__deps: ["$domGet"],
  dom_audioPause: function (handle) {
    var audio = domGet(handle);
    if (!audio) return;
    try { audio.pause(); } catch (e) {}
  },

  dom_audioStop__deps: ["$domGet", "$domStopAudio"],
  dom_audioStop: function (handle) {
    var audio = domGet(handle);
    if (audio) domStopAudio(audio);
  },

  dom_validate__deps: ["$domGet"],
  dom_validate: function (handle) {
    var form = domGet(handle);
    return form && form.reportValidity() ? 1 : 0;
  },

  dom_reset__deps: ["$domGet"],
  dom_reset: function (handle) {
    var form = domGet(handle);
    if (!form) return;

    // A file input gets no change event from a form reset. Keep the inputs that
    // held a file, so each field hears that it is empty and stops its audio.
    var files = [];
    try {
      var inputs = form.querySelectorAll ? form.querySelectorAll('input[type="file"]') : [];
      for (var i = 0; i < inputs.length; i++) {
        if (inputs[i].value || (inputs[i].files && inputs[i].files.length)) files.push(inputs[i]);
      }
    } catch (e) {}

    // The reset event listener skips this reset, because the change events go
    // out here and must not go out a second time.
    form.__mdResetSync = true;
    try {
      form.reset();
    } finally {
      form.__mdResetSync = false;
    }

    for (var j = 0; j < files.length; j++) {
      try { files[j].dispatchEvent(new Event("change", { bubbles: true })); } catch (e) {}
    }
  },
});
