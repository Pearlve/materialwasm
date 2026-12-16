// Checks both built sites for responsive layout faults at 390, 768 and 1280 px.
// A run fails if a page scrolls sideways, a card goes past the viewport, or a
// table cell loses its label.
//
//   node check-layout.mjs
//   node check-layout.mjs --chrome <path>
//
// It needs Node 22 or later, for `fetch` and `WebSocket`, and a browser of its
// own: Chromium, Chrome or Edge. It speaks to that browser over the DevTools
// protocol, so no package is installed. It serves the repository folder with
// serve.js and opens the built pages:
//   MaterialAotRazorSite/out/ and MaterialAOTSite/out/
// It reads each page's <base href> and serves the page under that path prefix,
// so a build with MATERIAL_BASE runs at its real base path.
// Build both sites first: bash MaterialAotRazorSite/build.sh and
// bash MaterialAOTSite/build.sh.

import { spawn } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const repo = dirname(fileURLToPath(import.meta.url));
const serveScript = resolve(repo, 'MaterialAOTWasm', 'buildTransitive', 'serve.js');
const widths = [390, 768, 1280];
const sites = [
  {
    name: 'Razor',
    page: 'MaterialAotRazorSite/out',
    path: 'components/table',
    ready: "!!document.querySelector('#app .md-catalog__card') && document.querySelectorAll('#app *').length > 1000",
  },
  {
    name: 'C#',
    page: 'MaterialAOTSite/out',
    path: 'components/table',
    ready: "document.querySelectorAll('#app .md-table').length > 0 && document.querySelectorAll('#app *').length > 500",
  },
];

function flag(name, fallback) {
  const index = process.argv.indexOf('--' + name);
  return index > 0 && process.argv[index + 1] ? process.argv[index + 1] : fallback;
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
        // Windows can hold the file while the browser is still writing it.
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

// The path prefix of a built page, from its <base href>, such as /materialwasm/.
function basePathOf(site) {
  const html = readFileSync(join(repo, site.page, 'index.html'), 'utf8');
  const match = html.match(/<base\s+href="([^"]*)"/i);
  let base = match ? match[1] : '/';
  if (!base.startsWith('/')) base = '/' + base;
  if (!base.endsWith('/')) base += '/';
  return base;
}

// Starts serve.js on a free port and reads the port the server picked.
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

// The browser reports the layout facts of one page in one value.
const layoutScript = `(() => {
  const vw = document.documentElement.clientWidth;
  const html = document.documentElement.scrollWidth;
  const body = document.body.scrollWidth;
  const scroll = { vw, html, body, ok: Math.max(html, body) <= vw + 1 };

  const describe = (el) => {
    const r = el.getBoundingClientRect();
    const raw = typeof el.className === 'string' ? el.className.trim() : '';
    const cls = raw ? raw.split(/\\s+/).slice(0, 3).join('.') : '';
    return {
      tag: el.tagName.toLowerCase(),
      cls,
      left: Math.round(r.left),
      right: Math.round(r.right),
      width: Math.round(r.width),
      text: (el.textContent || '').trim().replace(/\\s+/g, ' ').slice(0, 40),
    };
  };

  let cardCount = 0;
  const cards = [];
  for (const el of document.querySelectorAll('.md-card')) {
    const r = el.getBoundingClientRect();
    if (r.width === 0 || r.height === 0) continue;
    cardCount++;
    if (r.left < -1 || r.right > vw + 1) cards.push(describe(el));
  }

  let tables = 0;
  let cells = 0;
  const faults = [];
  for (const table of document.querySelectorAll('.md-table')) {
    const tableRect = table.getBoundingClientRect();
    if (tableRect.width === 0 || tableRect.height === 0 || getComputedStyle(table).display === 'none') continue;
    tables++;

    const thead = table.querySelector('thead');
    const headVisible = !!thead
      && getComputedStyle(thead).display !== 'none'
      && thead.getBoundingClientRect().height > 0;
    const headers = headVisible ? Array.from(thead.querySelectorAll('th')) : [];

    for (const row of table.querySelectorAll('tbody tr')) {
      if (row.hidden || row.classList.contains('md-table__details')) continue;
      const rowRect = row.getBoundingClientRect();
      if (rowRect.width === 0 || rowRect.height === 0) continue;

      const rowCells = Array.from(row.children).filter((el) => el.tagName === 'TD');
      for (let i = 0; i < rowCells.length; i++) {
        const td = rowCells[i];
        if (td.hidden || getComputedStyle(td).display === 'none') continue;
        if (td.classList.contains('md-table__select-cell')
          || td.classList.contains('md-table__expand-cell')
          || td.classList.contains('md-table__details-cell')) continue;
        const cellRect = td.getBoundingClientRect();
        if (cellRect.width === 0 || cellRect.height === 0) continue;
        cells++;

        if (headVisible) {
          const th = headers[i];
          const label = th ? (th.textContent || '').trim() : '';
          const thRect = th ? th.getBoundingClientRect() : null;
          if (!th || !label || !thRect || thRect.width === 0 || thRect.height === 0
            || getComputedStyle(th).display === 'none') {
            faults.push({ reason: 'header', cell: describe(td) });
          }
          continue;
        }

        const label = (td.getAttribute('data-label') || '').trim();
        const before = getComputedStyle(td, '::before');
        let content = before.content || '';
        if (content && content !== 'none' && content !== 'normal') {
          try {
            content = JSON.parse(content);
          } catch {
            content = content.replace(/^"|"$/g, '');
          }
        }
        const shown = !!label
          && content.trim() === label
          && before.display !== 'none'
          && before.visibility !== 'hidden';
        if (!shown) {
          faults.push({
            reason: label ? 'pseudo-label' : 'data-label',
            cell: describe(td),
            label,
            content: before.content,
          });
        }
      }
    }
  }

  return { vw, scroll, cardCount, cards, tables, cells, faults };
})()`;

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

  // A profile of its own on every run, so nothing a run leaves can change the
  // answer of the next one.
  const profile = mkdtempSync(join(tmpdir(), 'material-layout-'));
  const servers = [];
  let browser = null;
  let socket = null;
  let send = null;

  try {
    for (let i = 0; i < sites.length; i++) {
      const basePath = basePathOf(sites[i]);
      const started = await startServer(sites[i].page, 8142 + i, basePath);
      servers.push(started.server);
      sites[i].base = started.base.replace(/\/$/, '') + basePath;
    }

    browser = spawn(browserPath, [
      '--headless=new',
      '--remote-debugging-port=0',
      '--user-data-dir=' + profile,
      '--no-first-run',
      '--no-default-browser-check',
      '--disable-gpu',
      '--disable-dev-shm-usage',
      '--hide-scrollbars',
      'about:blank',
    ], { stdio: 'ignore' });

    const active = await waitForFile(join(profile, 'DevToolsActivePort'), 20000);
    if (!active) throw new Error('The browser did not start.');
    const browserPort = Number(active.split('\n')[0].trim());

    const pages = await (await fetch('http://127.0.0.1:' + browserPort + '/json/list')).json();
    const page = pages.find((entry) => entry.type === 'page');
    if (!page) throw new Error('The browser opened no page.');

    socket = new WebSocket(page.webSocketDebuggerUrl);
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

    send = (method, params) =>
      new Promise((done, fail) => {
        const id = ++next;
        waiting.set(id, { done, fail });
        socket.send(JSON.stringify({ id, method, params: params || {} }));
      });

    const evaluate = async (expression) => {
      const result = await send('Runtime.evaluate', {
        expression,
        returnByValue: true,
        awaitPromise: true,
      });
      if (result.exceptionDetails) {
        throw new Error(result.exceptionDetails.exception?.description || result.exceptionDetails.text);
      }
      return result.result.value;
    };

    await send('Page.enable');
    await send('Runtime.enable');
    await send('Network.enable');
    await send('Network.setCacheDisabled', { cacheDisabled: true });

    for (const width of widths) {
      await send('Emulation.setDeviceMetricsOverride', {
        width,
        height: 900,
        deviceScaleFactor: 1,
        mobile: false,
      });

      for (const site of sites) {
        const label = site.name + ' ' + width + 'px';
        await send('Page.navigate', { url: site.base + site.path });
        const ready = await waitUntil(evaluate, site.ready, 30000);
        if (!ready) {
          check(label + ' loads', false, 'the page did not finish loading in 30 s');
          continue;
        }
        await pause(500);

        const result = await evaluate(layoutScript);
        check(label + ' loads', true, result.cardCount + ' cards, ' + result.tables + ' tables, ' + result.cells + ' cells');
        check(
          label + ' does not scroll sideways',
          result.scroll.ok,
          'viewport ' + result.scroll.vw + 'px, page ' + Math.max(result.scroll.html, result.scroll.body) + 'px',
        );
        check(
          label + ' cards stay inside the viewport',
          result.cards.length === 0,
          result.cards.length === 0
            ? result.cardCount + ' cards checked'
            : result.cards.length + ' of ' + result.cardCount + ' cards past the viewport: '
              + JSON.stringify(result.cards.slice(0, 3)),
        );
        check(
          label + ' table cells keep their labels',
          result.tables > 0 && result.cells > 0 && result.faults.length === 0,
          result.faults.length === 0
            ? result.cells + ' cells in ' + result.tables + ' tables checked'
            : result.faults.length + ' of ' + result.cells + ' cells lost a label: '
              + JSON.stringify(result.faults.slice(0, 3)),
        );
      }
    }
  } finally {
    if (send) {
      await Promise.race([send('Browser.close').catch(() => {}), pause(3000)]);
      await pause(800);
    }

    if (socket) socket.close();

    // A browser opens more than one process, and the profile stays locked while
    // any of them lives, so the whole tree goes.
    if (browser) {
      await new Promise((done) => {
        if (process.platform !== 'win32' || !browser.pid) {
          browser.kill();
          done();
          return;
        }
        const killer = spawn('taskkill', ['/pid', String(browser.pid), '/T', '/F'], { stdio: 'ignore' });
        killer.on('exit', done);
        killer.on('error', () => {
          browser.kill();
          done();
        });
      });
    }

    await pause(500);
    try {
      rmSync(profile, { recursive: true, force: true });
    } catch {
      // Windows can hold the profile for a moment after the browser closes.
    }

    for (const server of servers) server.kill();
  }

  const failed = checks.filter((entry) => !entry.ok);
  console.log('');
  console.log(checks.length - failed.length + ' of ' + checks.length + ' checks passed.');
  if (failed.length) process.exit(1);
}

await main();
