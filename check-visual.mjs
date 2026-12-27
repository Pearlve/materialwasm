// Checks light, dark and all eight accents in both built sites with a stable
// visual specimen.
//
//   node check-visual.mjs
//   node check-visual.mjs --chrome <path>
//   node check-visual.mjs --update-baseline
//
// Full-page screenshot hashes vary with fonts, browser version and dirty
// rectangles, so this check does not hash a page. It injects one 480x240
// specimen made only of token colour blocks, shape corners and Material classes
// with no text or font-dependent layout. It captures that specimen for each of
// the sixteen scheme/accent pairs with CDP in headless Chrome, Chromium or Edge,
// decodes the PNG with Node's built-in zlib, and averages each image into a
// 12x6 colour grid. The grid is compared with visual/baseline.json with a small
// per-cell tolerance, so antialiasing differences across Windows machines do
// not fail, while a missing token, a wrong scheme or an unchanged accent does.
//
// The check also fails when two themes produce the same average colour, so an
// accent that stops changing the page cannot hide behind a stale baseline.
// Pass --update-baseline after an intended style change to rewrite the baseline.
//
// It needs Node 22 or later, for `fetch` and `WebSocket`. Build both sites first:
// bash MaterialAotRazorSite/build.sh and bash MaterialAOTSite/build.sh.

import { spawn } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, rmSync, writeFileSync, mkdirSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { inflateSync } from 'node:zlib';

const repo = dirname(fileURLToPath(import.meta.url));
const serveScript = resolve(repo, 'MaterialAOTWasm', 'buildTransitive', 'serve.js');
const baselineFile = resolve(repo, 'visual', 'baseline.json');
const sites = [
  { name: 'Razor', page: 'MaterialAotRazorSite/out', port: 8163 },
  { name: 'C#', page: 'MaterialAOTSite/out', port: 8164 },
];
const themes = [];
for (const scheme of ['light', 'dark']) {
  for (const accent of ['violet', 'blue', 'green', 'orange', 'rose', 'teal', 'indigo', 'lime']) {
    themes.push({ id: scheme + '-' + accent, scheme, accent });
  }
}
const gridColumns = 12;
const gridRows = 6;
const defaultTolerance = 14;

function flag(name, fallback) {
  const index = process.argv.indexOf('--' + name);
  return index > 0 && process.argv[index + 1] ? process.argv[index + 1] : fallback;
}

function hasFlag(name) {
  return process.argv.includes('--' + name);
}

function pause(ms) {
  return new Promise((done) => setTimeout(done, ms));
}

const checks = [];
function check(name, ok, detail) {
  checks.push({ name, ok, detail });
  console.log((ok ? 'ok   ' : 'FAIL ') + name + (detail ? ' — ' + detail : ''));
}

function findBrowser() {
  const names = [
    process.env.CHROME,
    flag('chrome', null),
    'C:/Program Files/Google/Chrome/Application/chrome.exe',
    'C:/Program Files (x86)/Google/Chrome/Application/chrome.exe',
    'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
    'C:/Program Files/Microsoft/Edge/Application/msedge.exe',
    '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome',
    '/usr/bin/google-chrome',
    '/usr/bin/chromium',
    '/usr/bin/chromium-browser',
  ];

  for (const name of names) if (name && existsSync(name)) return name;
  return null;
}

async function waitForFile(file, timeout) {
  const until = Date.now() + timeout;
  while (Date.now() < until) {
    if (existsSync(file)) {
      try {
        const text = readFileSync(file, 'utf8');
        if (/^\d+/.test(text)) return text;
      } catch {
        // Windows can hold the file while the browser writes it.
      }
    }
    await pause(100);
  }
  return null;
}

async function waitUntil(evaluate, expression, timeout) {
  const until = Date.now() + timeout;
  while (Date.now() < until) {
    try {
      if (await evaluate(expression)) return true;
    } catch {
      // The page can replace its execution context while it loads.
    }
    await pause(150);
  }
  return false;
}

function basePathOf(site) {
  const html = readFileSync(join(repo, site.page, 'index.html'), 'utf8');
  const match = html.match(/<base\s+href="([^"]*)"/i);
  let base = match ? match[1] : '/';
  if (!base.startsWith('/')) base = '/' + base;
  if (!base.endsWith('/')) base += '/';
  return base;
}

function startServer(root, port, base) {
  return new Promise((started, failed) => {
    const server = spawn(process.execPath, [serveScript, '--root', resolve(repo, root), '--port', String(port), '--base', base, '--no-open'], {
      stdio: ['ignore', 'pipe', 'pipe'],
    });

    let output = '';
    let settled = false;
    const finish = (error, value) => {
      if (settled) return;
      settled = true;
      clearTimeout(timer);
      if (error) failed(error);
      else started(value);
    };
    const read = (chunk) => {
      output += String(chunk);
      const match = output.match(/open (http:\/\/127\.0\.0\.1:\d+)\//);
      if (match) finish(null, { server, base: match[1] + '/' });
    };
    const timer = setTimeout(() => {
      server.kill();
      finish(new Error('serve.js did not start: ' + output.trim()));
    }, 10000);

    server.stdout.on('data', read);
    server.stderr.on('data', read);
    server.on('error', (error) => finish(error));
    server.on('exit', (code) => finish(new Error('serve.js exited with code ' + code + ': ' + output.trim())));
  });
}

// Reads an 8-bit RGB or RGBA PNG from a CDP screenshot and averages it into
// the small colour grid that the baseline stores.
function pngGrid(buffer) {
  const signature = [137, 80, 78, 71, 13, 10, 26, 10];
  for (let i = 0; i < signature.length; i++) {
    if (buffer[i] !== signature[i]) throw new Error('The screenshot is not a PNG.');
  }

  let width = 0;
  let height = 0;
  let colorType = 0;
  const idat = [];
  let at = 8;
  while (at < buffer.length) {
    const length = buffer.readUInt32BE(at);
    const type = buffer.toString('ascii', at + 4, at + 8);
    const data = buffer.subarray(at + 8, at + 8 + length);
    if (type === 'IHDR') {
      width = data.readUInt32BE(0);
      height = data.readUInt32BE(4);
      if (data[8] !== 8) throw new Error('The screenshot PNG is not 8-bit.');
      colorType = data[9];
      if (colorType !== 2 && colorType !== 6) throw new Error('The screenshot PNG has an unexpected color type: ' + colorType);
      if (data[12] !== 0) throw new Error('The screenshot PNG is interlaced.');
    } else if (type === 'IDAT') {
      idat.push(data);
    } else if (type === 'IEND') {
      break;
    }
    at += 12 + length;
  }
  if (!width || !height) throw new Error('The screenshot PNG has no size.');

  const channels = colorType === 6 ? 4 : 3;
  const stride = width * channels;
  const raw = inflateSync(Buffer.concat(idat));
  if (raw.length < height * (stride + 1)) throw new Error('The screenshot PNG data is short.');

  const pixels = Buffer.alloc(stride * height);
  let readAt = 0;
  for (let y = 0; y < height; y++) {
    const filter = raw[readAt++];
    const rowStart = y * stride;
    for (let x = 0; x < stride; x++) {
      const value = raw[readAt++];
      const left = x >= channels ? pixels[rowStart + x - channels] : 0;
      const up = y > 0 ? pixels[rowStart - stride + x] : 0;
      const upLeft = y > 0 && x >= channels ? pixels[rowStart - stride + x - channels] : 0;
      let out;
      if (filter === 0) out = value;
      else if (filter === 1) out = value + left;
      else if (filter === 2) out = value + up;
      else if (filter === 3) out = value + Math.floor((left + up) / 2);
      else if (filter === 4) {
        const p = left + up - upLeft;
        const pa = Math.abs(p - left);
        const pb = Math.abs(p - up);
        const pc = Math.abs(p - upLeft);
        const predictor = pa <= pb && pa <= pc ? left : pb <= pc ? up : upLeft;
        out = value + predictor;
      } else {
        throw new Error('The screenshot PNG uses an unknown filter: ' + filter);
      }
      pixels[rowStart + x] = out & 0xff;
    }
  }

  const grid = [];
  for (let gy = 0; gy < gridRows; gy++) {
    for (let gx = 0; gx < gridColumns; gx++) {
      const x0 = Math.floor(gx * width / gridColumns);
      const x1 = Math.floor((gx + 1) * width / gridColumns);
      const y0 = Math.floor(gy * height / gridRows);
      const y1 = Math.floor((gy + 1) * height / gridRows);
      let r = 0;
      let g = 0;
      let b = 0;
      let n = 0;
      for (let y = y0; y < y1; y++) {
        for (let x = x0; x < x1; x++) {
          const p = (y * width + x) * channels;
          r += pixels[p];
          g += pixels[p + 1];
          b += pixels[p + 2];
          n++;
        }
      }
      grid.push([Math.round(r / n), Math.round(g / n), Math.round(b / n)]);
    }
  }
  return { width, height, grid };
}

function gridDiff(actual, baseline) {
  if (!Array.isArray(baseline) || actual.length !== baseline.length) return Infinity;
  let max = 0;
  let total = 0;
  for (let i = 0; i < actual.length; i++) {
    for (let c = 0; c < 3; c++) {
      const delta = Math.abs(actual[i][c] - baseline[i][c]);
      if (delta > max) max = delta;
      total += delta;
    }
  }
  return { max, mean: total / (actual.length * 3) };
}

function averageColor(grid) {
  let r = 0;
  let g = 0;
  let b = 0;
  for (const cell of grid) {
    r += cell[0];
    g += cell[1];
    b += cell[2];
  }
  const n = grid.length || 1;
  return [Math.round(r / n), Math.round(g / n), Math.round(b / n)];
}

const SPECIMEN_SCRIPT = `(() => {
  document.querySelectorAll('#visual-specimen').forEach((node) => node.remove());
  const box = document.createElement('div');
  box.id = 'visual-specimen';
  box.setAttribute('aria-hidden', 'true');
  box.style.cssText = [
    'position:fixed', 'left:0', 'top:0', 'width:480px', 'height:240px',
    'z-index:2147483647', 'background:var(--md-surface)',
    'display:grid', 'grid-template-columns:repeat(4,1fr)', 'grid-template-rows:repeat(2,1fr)',
    'gap:12px', 'padding:16px', 'box-sizing:border-box',
  ].join(';');
  box.innerHTML = [
    '<div style="grid-column:span 2;display:grid;grid-template-columns:repeat(3,1fr);gap:8px">',
      '<div style="background:var(--md-primary);border-radius:var(--md-shape-md)"></div>',
      '<div style="background:var(--md-primary-container);border-radius:var(--md-shape-lg)"></div>',
      '<div style="background:var(--md-secondary-container);border-radius:var(--md-shape-xl)"></div>',
      '<div style="background:var(--md-surface-container-lowest);border:1px solid var(--md-outline-variant);border-radius:var(--md-shape-md)"></div>',
      '<div style="background:var(--md-surface-container);border-radius:var(--md-shape-md)"></div>',
      '<div style="background:var(--md-surface-container-high);border-radius:var(--md-shape-md)"></div>',
    '</div>',
    '<div class="md-button md-button--filled" style="width:100%;height:100%;padding:0;border-radius:var(--md-shape-xl)"></div>',
    '<div class="md-card md-card--outlined" style="width:100%;height:100%;border-radius:var(--md-shape-lg)"></div>',
    '<div class="md-card md-card--filled" style="width:100%;height:100%;border-radius:var(--md-shape-md)"></div>',
    '<div class="md-chip md-chip--selected" style="width:100%;height:100%;border-radius:var(--md-shape-sm);display:block"></div>',
    '<div style="background:var(--md-surface-container-highest);border-radius:var(--md-shape-md)"></div>',
    '<div style="background:var(--md-tertiary);border-radius:var(--md-shape-sm)"></div>',
    '<div style="background:var(--md-error);border-radius:var(--md-shape-md)"></div>',
  ].join('');
  document.body.appendChild(box);
})()`;

async function startBrowser(browserPath, profile) {
  const browser = spawn(browserPath, [
    '--headless=new',
    '--remote-debugging-port=0',
    '--user-data-dir=' + profile,
    '--no-first-run',
    '--no-default-browser-check',
    '--disable-gpu',
    '--disable-dev-shm-usage',
    '--window-size=1280,900',
    'about:blank',
  ], { stdio: 'ignore' });

  const active = await waitForFile(join(profile, 'DevToolsActivePort'), 20000);
  if (!active) throw new Error('The browser did not start.');
  const browserPort = Number(active.split('\n')[0].trim());
  const pages = await (await fetch('http://127.0.0.1:' + browserPort + '/json/list')).json();
  const tab = pages.find((entry) => entry.type === 'page');
  if (!tab) throw new Error('The browser opened no page.');

  const socket = new WebSocket(tab.webSocketDebuggerUrl);
  await new Promise((opened, error) => {
    socket.onopen = opened;
    socket.onerror = () => error(new Error('The browser refused the connection.'));
  });

  let next = 0;
  const waiting = new Map();
  socket.onmessage = (message) => {
    const data = JSON.parse(message.data);
    if (data.id && waiting.has(data.id)) {
      const { done, fail } = waiting.get(data.id);
      waiting.delete(data.id);
      if (data.error) fail(new Error(data.error.message));
      else done(data.result);
    }
  };

  const send = (method, params) =>
    new Promise((done, fail) => {
      const id = ++next;
      waiting.set(id, { done, fail });
      socket.send(JSON.stringify({ id, method, params: params || {} }));
    });

  const evaluate = async (expression) => {
    const result = await send('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true });
    if (result.exceptionDetails) {
      throw new Error(result.exceptionDetails.exception?.description || result.exceptionDetails.text);
    }
    return result.result.value;
  };

  await send('Page.enable');
  await send('Runtime.enable');
  await send('Network.enable');
  await send('Network.setCacheDisabled', { cacheDisabled: true });
  await send('Emulation.setDeviceMetricsOverride', { width: 1280, height: 900, deviceScaleFactor: 1, mobile: false });
  return { browser, socket, send, evaluate };
}

async function main() {
  for (const site of sites) {
    if (!existsSync(join(repo, site.page, 'index.html'))) {
      console.error('No page in ' + join(repo, site.page) + '. Build both sites first.');
      process.exit(2);
    }
  }

  const browserPath = findBrowser();
  if (!browserPath) {
    console.error('No Chrome, Chromium or Edge found. Pass one with --chrome <path>.');
    process.exit(2);
  }

  const update = hasFlag('update-baseline');
  const tolerance = Number(flag('tolerance', defaultTolerance));
  let baseline = null;
  if (!update) {
    if (!existsSync(baselineFile)) {
      console.error('No visual baseline at ' + baselineFile + '. Run node check-visual.mjs --update-baseline once.');
      process.exit(2);
    }
    baseline = JSON.parse(readFileSync(baselineFile, 'utf8'));
  }

  const profile = mkdtempSync(join(tmpdir(), 'material-visual-'));
  let browser = null;
  let socket = null;
  let server = null;
  const captured = {};

  try {
    const startedBrowser = await startBrowser(browserPath, profile);
    browser = startedBrowser.browser;
    socket = startedBrowser.socket;
    const { send, evaluate } = startedBrowser;

    for (const site of sites) {
      const basePath = basePathOf(site);
      const startedServer = await startServer(site.page, site.port, basePath);
      server = startedServer.server;
      const base = startedServer.base.replace(/\/$/, '') + basePath;

      await send('Page.navigate', { url: base });
      const ready = await waitUntil(evaluate, "!!document.querySelector('#app') && document.querySelectorAll('#app *').length > 500", 30000);
      check(site.name + ': page loads for the visual specimen', ready);
      if (!ready) continue;

      await evaluate(`(() => {
        const style = document.createElement('style');
        style.textContent = '*{transition:none!important;animation:none!important}';
        document.head.appendChild(style);
      })()`);

      for (const theme of themes) {
        await evaluate(`(() => {
          const root = document.documentElement;
          root.dataset.theme = ${JSON.stringify(theme.scheme)};
          root.dataset.accent = ${JSON.stringify(theme.accent)};
          root.removeAttribute('data-density');
          root.removeAttribute('data-shape');
          window.scrollTo(0, 0);
        })()`);
        await evaluate(SPECIMEN_SCRIPT);
        await pause(120);

        const shot = await send('Page.captureScreenshot', {
          format: 'png',
          fromSurface: true,
          clip: { x: 0, y: 0, width: 480, height: 240, scale: 1 },
        });
        const image = Buffer.from(shot.data, 'base64');
        const grid = pngGrid(image);
        if (grid.width !== 480 || grid.height !== 240) {
          check(site.name + ' ' + theme.id + ': screenshot has the expected size', false, grid.width + 'x' + grid.height);
          continue;
        }

        const siteKey = theme.id;
        if (!captured[siteKey]) captured[siteKey] = { Razor: grid.grid, 'C#': grid.grid };
        else captured[siteKey][site.name] = grid.grid;

        if (baseline) {
          const expected = baseline.themes?.[siteKey];
          const diff = expected ? gridDiff(grid.grid, expected) : Infinity;
          check(
            site.name + ' ' + theme.id + ': specimen matches the baseline',
            !!expected && diff !== Infinity && diff.max <= tolerance,
            diff === Infinity ? 'no baseline entry' : 'max ' + diff.max + ', mean ' + diff.mean.toFixed(2),
          );
        }
      }

      await evaluate("document.querySelectorAll('#visual-specimen').forEach((node) => node.remove())");
      server.kill();
      server = null;
    }

    // All sixteen theme pairs must produce different average colours.
    const signatures = new Set();
    let missing = 0;
    for (const theme of themes) {
      const grids = captured[theme.id];
      const grid = grids?.Razor || grids?.['C#'];
      if (!grid) missing++;
      else signatures.add(JSON.stringify(averageColor(grid)));
    }
    check(
      'light, dark and all eight accents produce sixteen different themes',
      missing === 0 && signatures.size === themes.length,
      signatures.size + ' of ' + themes.length + ' distinct' + (missing ? ', ' + missing + ' missing' : ''),
    );

    if (update) {
      const themesOut = {};
      for (const theme of themes) {
        const grids = captured[theme.id];
        if (!grids) continue;
        // Both sites must agree after the tolerance, so one baseline serves both.
        const razor = grids.Razor;
        const csharp = grids['C#'];
        if (razor && csharp) {
          const diff = gridDiff(csharp, razor);
          if (diff.max > tolerance) {
            console.log('     note: Razor and C# specimens differ for ' + theme.id + ': max ' + diff.max);
          }
        }
        themesOut[theme.id] = razor || csharp;
      }
      mkdirSync(dirname(baselineFile), { recursive: true });
      writeFileSync(baselineFile, JSON.stringify({
        description: 'Average 12x6 RGB grid of a 480x240 token specimen per scheme and accent. Regenerate with node check-visual.mjs --update-baseline.',
        tolerance: defaultTolerance,
        themes: themesOut,
      }, null, 2) + '\n');
      console.log('Wrote ' + baselineFile + ' with ' + Object.keys(themesOut).length + ' themes.');
    }
  } finally {
    if (socket) {
      try { socket.close(); } catch { /* already closed */ }
    }
    if (browser) {
      await new Promise((done) => {
        if (process.platform !== 'win32' || !browser.pid) {
          browser.kill();
          done();
          return;
        }
        const killer = spawn('taskkill', ['/pid', String(browser.pid), '/T', '/F'], { stdio: 'ignore' });
        killer.on('exit', done);
        killer.on('error', () => { browser.kill(); done(); });
      });
    }
    await pause(400);
    try { rmSync(profile, { recursive: true, force: true }); } catch { /* Windows holds for a moment */ }
    if (server) server.kill();
  }

  if (!update) {
    const failed = checks.filter((entry) => !entry.ok);
    console.log('');
    console.log(checks.length - failed.length + ' of ' + checks.length + ' checks passed.');
    if (failed.length || checks.length === 0) process.exit(1);
  }
}

await main();
