// Settings for one deployment.
//
// The page loads appsettings.json, then appsettings.<Mode>.json, and puts the
// result in window.MaterialEnv. Env.Get reads those values, and Env.Mode reads
// the MODE key. A value that the page sets itself wins over both files, so a
// server can change one value and keep the rest.
//
// This is a classic script: load it with <script src="./settings.js"></script>
// before the app starts, and wait for window.MaterialSettings.ready.
(function () {
  var state = { values: {}, mode: "" };

  function fileMode(mode) {
    return mode.charAt(0).toUpperCase() + mode.slice(1);
  }

  async function read(url) {
    try {
      var response = await fetch(url, { cache: "no-store" });
      if (!response.ok) return {};
      var text = await response.text();
      return text ? JSON.parse(text) : {};
    } catch (error) {
      // A missing file is normal: the base file already carries the values.
      return {};
    }
  }

  async function load() {
    var base = await read("./appsettings.json");
    var page = window.MaterialEnv || {};
    // The page and the build stamp win over the base file, so a production
    // build reads appsettings.Production.json even when the base file says
    // development.
    var named = page.MODE || window.MaterialMode || base.MODE || "development";
    var mode = String(named).toLowerCase();
    var mine = await read("./appsettings." + fileMode(mode) + ".json");

    var values = Object.assign({}, base, mine, page);
    window.MaterialEnv = values;
    window.MaterialMode = String(values.MODE || mode).toLowerCase();
    state.values = values;
    state.mode = window.MaterialMode;
    return values;
  }

  state.load = load;
  state.ready = load();
  window.MaterialSettings = state;
})();
