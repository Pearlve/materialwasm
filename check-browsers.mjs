// Checks both built demo sites in the latest Chrome, Edge, Firefox and Safari
// engines.
//
//   node check-browsers.mjs
//   node check-browsers.mjs --chrome <path>
//   node check-browsers.mjs --require-all
//
// Locally it runs the built sites in every installed Chrome/Edge over the
// DevTools protocol, with no package. If Playwright is installed (or in
// .compat/node_modules) it also runs its Firefox and WebKit engines; WebKit is
// the engine behind Safari. With --require-all, every browser must launch, and
// Chrome and Edge must use the real channels when Playwright is present. The
// compatibility workflow installs Playwright and runs this script that way.
//
// For each browser and site it checks that the app renders, the theme toggle
// switches to dark, CSS color-mix is supported, and the filled button has a
// painted background. Build both sites first:
//   bash MaterialAotRazorSite/build.sh
//   bash MaterialAOTSite/build.sh

import { spawn } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { createRequire } from 'node:module';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const repo = dirname(fileURLToPath(import.meta.url));
const serveScript = resolve(repo, 'MaterialAOTWasm', 'buildTransitive', 'serve.js');
const sites = [
  { name: 'Razor', page: 'MaterialAotRazorSite/out', port: 8165 },
  { name: 'C#', page: 'MaterialAOTSite/out', port: 8166 },
];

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

function findBrowsers() {
  const found = [];
  const custom = process.env.CHROME || flag('chrome', null);
  if (custom && existsSync(custom)) {
    found.push({ name: /edge|msedge/i.test(custom) ? 'Edge' : 'Chrome', path: custom });
  }
  const paths = [
    ['Chrome', 'C:/Program Files/Google/Chrome/Application/chrome.exe'],
    ['Chrome', 'C:/Program Files (x86)/Google/Chrome/Application/chrome.exe'],
    ['Edge', 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'],
    ['Edge', 'C:/Program Files/Microsoft/Edge/Application/msedge.exe'],
    ['Chrome', '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'],
    ['Chrome', '/usr/bin/google-chrome'],
    ['Chrome', '/usr/bin/chromium'],
    ['Chrome', '/usr/bin/chromium-browser'],
  ];
  for (const [name, path] of paths) {
    if (existsSync(path) && !found.some((entry) => entry.path.toLowerCase() === path.toLowerCase())) {
      found.push({ name, path });
    }
  }
  return found;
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

async function loadPlaywright() {
  try {
    return await import('playwright');
  } catch {
    // Try the folder that the compatibility workflow installs into.
  }
  try {
    const require = createRequire(join(repo, '.compat', 'package.json'));
    return require('playwright');
  } catch {
    return null;
  }
}

const PROBE = `(() => {
  const toggle = Array.from(document.querySelectorAll('.md-app-bar button'))
    .find((el) => /switch to dark theme/i.test(el.getAttribute('aria-label') || ''));
  if (toggle) toggle.click();
  return new Promise((done) => setTimeout(() => {
    const filled = document.querySelector('.md-button--filled');
    const bg = filled ? getComputedStyle(filled).backgroundColor : '';
    const colorMix = window.CSS && CSS.supports ? CSS.supports('color', 'color-mix(in srgb, red 50%, blue)') : false;
    done({
      nodes: document.querySelectorAll('#app *').length,
      theme: document.documentElement.dataset.theme || '',
      colorMix,
      bg,
    });
  }, 350));
})()`;

async function probePlaywright(page, url) {
  const errors = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  page.on('console', (message) => {
    if (message.type() === 'error') errors.push(message.text());
  });
  await page.goto(url, { waitUntil: 'load', timeout: 30000 });
  await page.waitForFunction(() => !!document.querySelector('#app') && document.querySelectorAll('#app *').length > 500, { timeout: 30000 });
  const state = await page.evaluate(PROBE);
  state.errors = errors;
  return state;
}

async function runPlaywright(playwright, servers, requireAll) {
  const engines = [
    { name: 'Chrome', engine: 'chromium', options: { channel: 'chrome' } },
    { name: 'Edge', engine: 'chromium', options: { channel: 'msedge' } },
    { name: 'Firefox', engine: 'firefox', options: {} },
    { name: 'Safari', engine: 'webkit', options: {} },
  ];

  for (const engine of engines) {
    let browser = null;
    try {
      browser = await playwright[engine.engine].launch({ headless: true, ...engine.options });
    } catch (error) {
      check(engine.name + ': browser is available', !requireAll, String(error.message || error).split('\n')[0]);
      continue;
    }

    check(engine.name + ': browser is available', true);
    try {
      for (const site of servers) {
        const page = await browser.newPage();
        const state = await probePlaywright(page, site.base);
        await page.close();
        const prefix = engine.name + ' / ' + site.name + ': ';
        check(prefix + 'app renders', state.nodes > 500, 'nodes ' + state.nodes);
        check(prefix + 'theme toggle switches to dark', state.theme === 'dark', 'theme ' + state.theme);
        check(prefix + 'CSS color-mix and filled button paint', state.colorMix && !!state.bg && state.bg !== 'rgba(0, 0, 0, 0)' && state.bg !== 'transparent', JSON.stringify({ colorMix: state.colorMix, bg: state.bg }));
        check(prefix + 'no page errors', state.errors.length === 0, JSON.stringify(state.errors.slice(0, 3)));
      }
    } finally {
      await browser.close();
    }
  }
}

async function startCdpBrowser(browserPath, profile) {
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
  const errors = [];
  socket.onmessage = (message) => {
    const data = JSON.parse(message.data);
    if (data.method === 'Runtime.exceptionThrown') {
      errors.push(data.params.exceptionDetails.exception?.description || data.params.exceptionDetails.text);
    }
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
  return { browser, socket, send, evaluate, errors };
}

async function runLocalCdp(servers) {
  const local = findBrowsers();
  if (local.length === 0) {
    check('Chrome or Edge is installed locally', false, 'pass one with --chrome <path>');
    return;
  }

  for (let index = 0; index < local.length; index++) {
    const entry = local[index];
    const profile = mkdtempSync(join(tmpdir(), 'material-compat-'));
    let started = null;
    try {
      started = await startCdpBrowser(entry.path, profile);
      check(entry.name + ': browser launches', true);
      for (const site of servers) {
        started.errors.length = 0;
        await started.send('Page.navigate', { url: site.base });
        const ready = await waitUntil(started.evaluate, "!!document.querySelector('#app') && document.querySelectorAll('#app *').length > 500", 30000);
        const state = ready ? await started.evaluate(PROBE) : null;
        const prefix = entry.name + ' / ' + site.name + ': ';
        check(prefix + 'app renders', !!state && state.nodes > 500, state ? 'nodes ' + state.nodes : 'page did not load');
        check(prefix + 'theme toggle switches to dark', !!state && state.theme === 'dark', state ? 'theme ' + state.theme : '');
        check(prefix + 'CSS color-mix and filled button paint', !!state && state.colorMix && !!state.bg && state.bg !== 'rgba(0, 0, 0, 0)' && state.bg !== 'transparent', state ? JSON.stringify({ colorMix: state.colorMix, bg: state.bg }) : '');
        check(prefix + 'no page errors', started.errors.length === 0, JSON.stringify(started.errors.slice(0, 3)));
      }
    } catch (error) {
      check(entry.name + ': browser runs', false, String(error.message || error).split('\n')[0]);
    } finally {
      if (started) {
        try { started.socket.close(); } catch { /* already closed */ }
        await new Promise((done) => {
          if (process.platform !== 'win32' || !started.browser.pid) {
            started.browser.kill();
            done();
            return;
          }
          const killer = spawn('taskkill', ['/pid', String(started.browser.pid), '/T', '/F'], { stdio: 'ignore' });
          killer.on('exit', done);
          killer.on('error', () => { started.browser.kill(); done(); });
        });
      }
      await pause(300);
      try { rmSync(profile, { recursive: true, force: true }); } catch { /* Windows holds for a moment */ }
    }
  }
}

async function main() {
  for (const site of sites) {
    if (!existsSync(join(repo, site.page, 'index.html'))) {
      console.error('No page in ' + join(repo, site.page) + '. Build both sites first.');
      process.exit(2);
    }
  }

  const requireAll = hasFlag('require-all');
  const servers = [];
  for (const site of sites) {
    const basePath = basePathOf(site);
    const started = await startServer(site.page, site.port, basePath);
    servers.push({ ...site, server: started.server, base: started.base.replace(/\/$/, '') + basePath });
  }

  try {
    const playwright = await loadPlaywright();
    if (playwright) {
      await runPlaywright(playwright, servers, requireAll);
    } else {
      console.log('Playwright is not installed; running local Chrome/Edge and skipping Firefox/Safari.');
      if (requireAll) {
        check('Playwright is installed for Chrome, Edge, Firefox and Safari', false, 'install playwright and run again');
      }
      await runLocalCdp(servers);
    }
  } finally {
    for (const site of servers) site.server.kill();
  }

  const failed = checks.filter((entry) => !entry.ok);
  console.log('');
  console.log(checks.length - failed.length + ' of ' + checks.length + ' checks passed.');
  if (failed.length || checks.length === 0) process.exit(1);
}

await main();
