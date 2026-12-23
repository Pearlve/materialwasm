// Shows one doc page at a time, from the URL path. Each control has its own
// path, such as /components/button. The pages render later from WebAssembly,
// so a watch applies the route as nodes arrive.
(function () {
  var base = new URL(document.baseURI).pathname;
  var staticPages = {
    overview: true, install: true, components: true, forms: true, data: true,
    theming: true, size: true, icons: true, actions: true, layout: true, inputs: true,
    choice: true, feedback: true, navigation: true
  };
  var timer = 0;
  var shown = "";
  if ("scrollRestoration" in history) history.scrollRestoration = "manual";
  function decode(part) {
    try { return decodeURIComponent(part); } catch (e) { return part; }
  }
  function routeFromPath(pathname) {
    var path = pathname;
    if (base !== "/" && path.indexOf(base) === 0) path = path.slice(base.length);
    else if (path === base) path = "";
    else if (base === "/" && path.charAt(0) === "/") path = path.slice(1);
    return path.replace(/^\/+|\/+$/g, "");
  }
  function pageFromRoute(route) {
    var text = decode(route);
    if (!text || text === "overview") return "overview";
    if (text === "components") return "components";
    if (text.indexOf("components/") === 0) return "control-" + text.slice("components/".length);
    if (staticPages[text]) return text;
    if (text.indexOf("control-") === 0) return text;
    return null;
  }
  function routeForPage(id) {
    if (!id || id === "overview") return "";
    if (id.indexOf("control-") === 0) return "components/" + id.slice("control-".length);
    return id;
  }
  function pathForPage(id) {
    return base + routeForPage(id);
  }
  function pageIdFromHash(hash) {
    var text = decode(hash || "");
    if (!text) return null;
    if (text === "overview") return "overview";
    if (text.indexOf("control-") === 0) return text;
    return staticPages[text] ? text : null;
  }
  function normalizePath(path) {
    return path.replace(/\/+$/, "") || "/";
  }
  function setHead(pageId) {
    var routes = window.MATERIAL_ROUTES || {};
    var meta = routes[pageId];
    if (!meta) return;
    if (meta.title) document.title = meta.title;
    var description = document.querySelector('meta[name="description"]');
    if (description && meta.description) description.setAttribute("content", meta.description);
  }
  function setActive(pageId) {
    var pages = document.querySelectorAll(".md-doc-page");
    var found = document.getElementById(pageId);
    if (!found || !found.classList || !found.classList.contains("md-doc-page")) {
      found = document.getElementById("overview");
    }
    for (var i = 0; i < pages.length; i++) {
      pages[i].classList.toggle("md-doc-page--active", pages[i] === found);
    }
    var wanted = normalizePath(pathForPage(pageId));
    var navs = document.querySelectorAll(".md-drawer__items a.md-nav-item[href], .md-app-bar__nav a.md-app-bar__link[href]");
    for (var n = 0; n < navs.length; n++) {
      var link = navs[n];
      var url;
      try { url = new URL(link.getAttribute("href"), document.baseURI); } catch (e) { continue; }
      if (url.origin !== location.origin) continue;
      var active = normalizePath(url.pathname) === wanted
        && (!url.hash || url.hash === "#" + pageId);
      if (link.classList.contains("md-nav-item")) link.classList.toggle("md-nav-item--active", active);
      else link.classList.toggle("md-app-bar__link--active", active);
    }
    return found ? found.id : "";
  }
  function apply() {
    timer = 0;
    var id = pageFromRoute(routeFromPath(location.pathname)) || "overview";
    var active = setActive(id);
    if (active === id) {
      var want = pathForPage(id);
      if (location.pathname !== want) {
        history.replaceState(null, "", want + location.search);
      }
    }
    if (active && active !== shown) {
      shown = active;
      setHead(active);
      window.scrollTo(0, 0);
    }
  }
  function schedule() {
    if (!timer) timer = setTimeout(apply, 0);
  }
  function navigate(id, path) {
    history.pushState({ page: id }, "", path);
    shown = "";
    apply();
  }
  function goHash(id) {
    var target = pathForPage(id);
    if (location.pathname === target && !location.hash) {
      window.scrollTo(0, 0);
      return;
    }
    navigate(id, target);
  }
  // Old share links with a hash move to the path form.
  (function () {
    var current = pageFromRoute(routeFromPath(location.pathname));
    if (location.hash && (!current || current === "overview")) {
      var id = pageIdFromHash(location.hash.slice(1));
      if (id) history.replaceState(null, "", pathForPage(id) + location.search);
    }
  })();
  document.addEventListener("click", function (event) {
    if (event.defaultPrevented || event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
    var node = event.target;
    while (node && node !== document && !(node.tagName && node.tagName.toLowerCase() === "a")) node = node.parentNode;
    if (!node || node === document) return;
    if (node.target && node.target !== "_self") return;
    if (node.hasAttribute("download")) return;
    var href = node.getAttribute("href");
    if (!href) return;
    if (href.charAt(0) === "#") {
      // A hash path such as #/accounts belongs to the app router, not to a
      // doc anchor, so the browser changes the hash itself.
      if (href.charAt(1) === "/") return;
      event.preventDefault();
      var hashId = pageIdFromHash(href.slice(1));
      if (hashId) {
        goHash(hashId);
        return;
      }
      var targetId = decode(href.slice(1));
      var anchor = targetId && document.getElementById(targetId);
      if (anchor) anchor.scrollIntoView({ block: "start" });
      return;
    }
    var url;
    try { url = new URL(href, document.baseURI); } catch (e) { return; }
    if (url.origin !== location.origin) return;
    var id = pageFromRoute(routeFromPath(url.pathname));
    if (!id) return;
    event.preventDefault();
    goHash(id);
  });
  window.addEventListener("popstate", function () {
    shown = "";
    apply();
  });
  window.addEventListener("hashchange", function () {
    var current = pageFromRoute(routeFromPath(location.pathname));
    if (!current || current === "overview") {
      var id = pageIdFromHash(location.hash.slice(1));
      if (id) {
        history.replaceState(null, "", pathForPage(id) + location.search);
        shown = "";
      }
    }
    apply();
  });
  new MutationObserver(schedule).observe(document.documentElement, { childList: true, subtree: true });
  if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", schedule);
  else schedule();
})();
