// Captures a small set of page screens in both built demo sites and compares
// them with stored PNG baselines in visual/screens.
//
//   node check-screens.mjs
//   node check-screens.mjs --chrome <path>
//   node check-screens.mjs --update-baseline
//
// The screens are the two ThemeProvider examples, the main DataGrid demo, and
// the pinned DataGrid demo at its left edge and scrolled to its trailing edge. Each screen
// is the element box at a fixed 1280x900 viewport, with transitions and
// animations off, the page in the light violet theme, and fixed Arial and
// Courier New font tokens so a missing machine font does not move the layout.
// The check averages each image into 8x8 blocks and compares the block colors
// with the baseline, with a small per-channel tolerance, so browser
// antialiasing changes do not fail, while a changed theme token, a missing
// pinned column or a moved element does. The bottom strip of a box that
// scrolls sideways is skipped, so a browser scrollbar skin does not fail.
//
// It needs Node 22 or later, for `fetch` and `WebSocket`, and a browser of its
// own: Chrome, Chromium or Edge. It speaks to that browser over the DevTools
// protocol, so no package is installed. Build both sites first:
//   bash MaterialAotRazorSite/build.sh
//   bash MaterialAOTSite/build.sh
// Pass --update-baseline after an intended visual change to rewrite the PNGs.

import { spawn } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { inflateSync } from 'node:zlib';

const repo = dirname(fileURLToPath(import.meta.url));
const serveScript = resolve(repo, 'MaterialAOTWasm', 'buildTransitive', 'serve.js');
const screensDir = resolve(repo, 'visual', 'screens');
const sites = [
  { name: 'Razor', key: 'razor', page: 'MaterialAotRazorSite/out', port: 8167 },
  { name: 'C#', key: 'csharp', page: 'MaterialAOTSite/out', port: 8168 },
];
const screens = [
  { id: 'themeprovider-dark', route: 'theming', selector: '#theming .md-theme[data-theme="dark"][data-accent="blue"]' },
  { id: 'themeprovider-light', route: 'theming', selector: '#theming .md-theme[data-theme="light"][data-accent="rose"]' },
  { id: 'datagrid-main', route: 'data', selector: '#data [data-demo="main-grid"]' },
  { id: 'datagrid-pinned', route: 'data', selector: '#data [data-demo="pinned-grid"]' },
  { id: 'datagrid-pinned-scrolled', route: 'data', selector: '#data [data-demo="pinned-grid"]', scroll: 'right' },
];
const routes = [...new Set(screens.map((entry) => entry.route))];
const blockSize = 8;
const defaultTolerance = 20;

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

// Reads an 8-bit RGB or RGBA PNG from a CDP screenshot.
function decodePng(buffer) {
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

  return { width, height, channels, pixels };
}

// Averages each image into blocks and reports the largest block color change,
// skipping the bottom scrollbar strip when ignoreBottom is above zero.
function blockDiff(actual, baseline, ignoreBottom = 0) {
  if (actual.width !== baseline.width || actual.height !== baseline.height) {
    return { size: actual.width + 'x' + actual.height + ' vs ' + baseline.width + 'x' + baseline.height };
  }

  const cutoff = actual.height - ignoreBottom;
  let max = 0;
  let worst = { x: 0, y: 0 };
  let total = 0;
  let count = 0;
  for (let by = 0; by < actual.height; by += blockSize) {
    if (ignoreBottom > 0 && by + blockSize > cutoff) break;
    for (let bx = 0; bx < actual.width; bx += blockSize) {
      const endY = Math.min(by + blockSize, actual.height);
      const endX = Math.min(bx + blockSize, actual.width);
      const sums = [0, 0, 0, 0, 0, 0];
      let pixels = 0;
      for (let y = by; y < endY; y++) {
        for (let x = bx; x < endX; x++) {
          const a = (y * actual.width + x) * actual.channels;
          const b = (y * baseline.width + x) * baseline.channels;
          for (let c = 0; c < 3; c++) {
            sums[c] += actual.pixels[a + c];
            sums[c + 3] += baseline.pixels[b + c];
          }
          pixels++;
        }
      }
      const dr = Math.abs(sums[0] - sums[3]) / pixels;
      const dg = Math.abs(sums[1] - sums[4]) / pixels;
      const db = Math.abs(sums[2] - sums[5]) / pixels;
      const delta = Math.max(dr, dg, db);
      total += dr + dg + db;
      count += 3;
      if (delta > max) {
        max = delta;
        worst = { x: bx, y: by };
      }
    }
  }

  return {
    max: Math.round(max * 10) / 10,
    mean: Math.round((total / count) * 100) / 100,
    worst,
  };
}

function screenName(site, screen) {
  return site.key + '-' + screen.id + '.png';
}

function readyFor(route) {
  if (route === 'theming') {
    return `!!document.querySelector('#theming.md-doc-page--active .md-theme[data-theme="dark"][data-accent="blue"]')`
      + ` && !!document.querySelector('#theming.md-doc-page--active .md-theme[data-theme="light"][data-accent="rose"]')`;
  }
  return `!!document.querySelector('#data.md-doc-page--active [data-demo="pinned-grid"]')`;
}

const STABLE_STATE = `(async () => {
  const root = document.documentElement;
  root.dataset.theme = 'light';
  root.dataset.accent = 'violet';
  root.removeAttribute('data-density');
  root.removeAttribute('data-shape');
  root.style.setProperty('--md-font', 'Arial, sans-serif');
  root.style.setProperty('--md-mono', '"Courier New", monospace');
  root.style.scrollBehavior = 'auto';
  const style = document.createElement('style');
  style.textContent = '*,*::before,*::after{transition:none!important;animation:none!important;caret-color:transparent!important}';
  document.head.appendChild(style);
  if (document.getSelection) document.getSelection().removeAllRanges();
  window.scrollTo(0, 0);
  if (document.fonts && document.fonts.ready) await document.fonts.ready;
})()`;

function measureScript(screen) {
  return `(() => {
    const element = document.querySelector(${JSON.stringify(screen.selector)});
    if (!element) return null;
    element.scrollLeft = ${screen.scroll === 'right' ? 'element.scrollWidth - element.clientWidth' : '0'};
    const start = element.getBoundingClientRect();
    // Keep the element 80px below the fixed app bar, inside the viewport.
    window.scrollTo(0, Math.round(start.top + window.scrollY - 80));
    const rect = element.getBoundingClientRect();
    const style = getComputedStyle(element);
    const border = parseFloat(style.borderTopWidth) + parseFloat(style.borderBottomWidth);
    return {
      x: Math.round(rect.left + window.scrollX),
      y: Math.round(rect.top + window.scrollY),
      width: Math.round(rect.width),
      height: Math.round(rect.height),
      scrollLeft: element.scrollLeft || 0,
      scrollbar: Math.max(0, element.offsetHeight - element.clientHeight - border),
      inView: rect.top >= 0 && rect.bottom <= window.innerHeight,
    };
  })()`;
}

// Waits until the element box stops moving, so a late layout change above the
// element does not shift the clipped region.
async function stableBox(evaluate, screen) {
  const until = Date.now() + 6000;
  let previous = null;
  let same = 0;
  while (Date.now() < until) {
    const box = await evaluate(measureScript(screen));
    if (box && previous && box.x === previous.x && box.y === previous.y
      && box.width === previous.width && box.height === previous.height
      && box.scrollLeft === previous.scrollLeft && box.inView) {
      same++;
      if (same >= 2) return box;
    } else {
      same = 0;
    }
    previous = box;
    await pause(150);
  }
  return previous;
}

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
  await new Promise((opened, failed) => {
    socket.onopen = opened;
    socket.onerror = () => failed(new Error('The browser refused the connection.'));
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
  const profile = mkdtempSync(join(tmpdir(), 'material-screens-'));
  let browser = null;
  let socket = null;
  let server = null;
  let written = 0;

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

      for (const route of routes) {
        await send('Page.navigate', { url: base + route + '/' });
        const ready = await waitUntil(evaluate, readyFor(route), 30000);
        check(site.name + ' / ' + route + ': section loads for its screens', ready);
        if (!ready) continue;

        await evaluate(STABLE_STATE);
        await pause(150);

        for (const screen of screens.filter((entry) => entry.route === route)) {
          const name = screenName(site, screen);
          const label = site.name + ' / ' + screen.id;
          const box = await stableBox(evaluate, screen);
          if (!box || box.width < 40 || box.height < 40) {
            check(label + ': element is on the page', false, box ? box.width + 'x' + box.height : 'not found');
            continue;
          }
          if (screen.scroll === 'right' && box.scrollLeft <= 0) {
            check(label + ': grid scrolls to its trailing edge', false, 'scrollLeft ' + box.scrollLeft);
            continue;
          }
          await pause(80);

          const shot = await send('Page.captureScreenshot', {
            format: 'png',
            fromSurface: true,
            captureBeyondViewport: false,
            clip: { x: box.x, y: box.y, width: box.width, height: box.height, scale: 1 },
          });
          const image = Buffer.from(shot.data, 'base64');

          if (update) {
            mkdirSync(screensDir, { recursive: true });
            writeFileSync(join(screensDir, name), image);
            written++;
            console.log('     wrote visual/screens/' + name + ' (' + box.width + 'x' + box.height + ')');
            continue;
          }

          const file = join(screensDir, name);
          if (!existsSync(file)) {
            check(label + ': baseline exists', false, 'missing visual/screens/' + name);
            continue;
          }

          let diff;
          try {
            diff = blockDiff(decodePng(image), decodePng(readFileSync(file)), box.scrollbar);
          } catch (error) {
            check(label + ': screenshot matches the baseline', false, String(error.message || error));
            continue;
          }
          check(
            label + ': screen matches the baseline',
            !diff.size && typeof diff.max === 'number' && diff.max <= tolerance,
            diff.size
              ? 'size ' + diff.size
              : 'max ' + diff.max + ', mean ' + diff.mean + ', worst block ' + diff.worst.x + ',' + diff.worst.y
                + (box.scrollbar > 0 ? ', bottom ' + box.scrollbar + 'px skipped' : ''),
          );
        }
      }

      server.kill();
      server = null;
    }

    if (update) {
      const expected = sites.length * screens.length;
      console.log('Wrote ' + written + ' screen baselines to ' + screensDir + '.');
      if (written !== expected) {
        console.error('Captured ' + written + ' of ' + expected + ' screens.');
        process.exitCode = 1;
      }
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
