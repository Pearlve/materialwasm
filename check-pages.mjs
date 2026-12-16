// Checks every generated route page on both built demo sites in a browser.
// Each route from `site-routes.js` must have a page on disk, open at its own
// path, show the right active page, and report the title and description that
// the route map gives it.
//
//   node check-pages.mjs
//   node check-pages.mjs --chrome <path>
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
const sites = [
  { name: 'Razor', page: 'MaterialAotRazorSite/out' },
  { name: 'C#', page: 'MaterialAOTSite/out' },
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

// The path prefix of a built page, from its <base href>, such as /materialwasm/.
function basePathOf(site) {
  const html = readFileSync(join(repo, site.page, 'index.html'), 'utf8');
  const match = html.match(/<base\s+href="([^"]*)"/i);
  let base = match ? match[1] : '/';
  if (!base.startsWith('/')) base = '/' + base;
  if (!base.endsWith('/')) base += '/';
  return base;
}

// Every route in the built route map, with the page file and URL path it owns.
function routesOf(site) {
  const text = readFileSync(join(repo, site.page, 'site-routes.js'), 'utf8');
  const match = text.match(/window\.MATERIAL_ROUTES\s*=\s*(\{[\s\S]*\})\s*;?\s*$/);
  if (!match) throw new Error('site-routes.js in ' + site.page + ' holds no route map.');
  const map = JSON.parse(match[1]);
  return Object.keys(map).map((id) => {
    if (id === 'overview') return { id, route: '', file: 'index.html', meta: map[id] };
    if (id.startsWith('control-')) {
      const control = id.slice('control-'.length);
      return {
        id,
        route: 'components/' + control,
        file: join('components', control, 'index.html'),
        meta: map[id],
      };
    }
    return { id, route: id, file: join(id, 'index.html'), meta: map[id] };
  });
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

// The page reports its route facts in one value.
const snapshotScript = `(() => {
  const active = document.querySelector('#app .md-doc-page--active');
  const description = document.querySelector('meta[name="description"]');
  return {
    path: location.pathname,
    active: active ? active.id : '',
    title: document.title,
    description: description ? description.getAttribute('content') : '',
  };
})()`;

async function main() {
  for (const site of sites) {
    if (!existsSync(join(repo, site.page, 'index.html')) || !existsSync(join(repo, site.page, 'site-routes.js'))) {
      console.error('No built page in ' + join(repo, site.page) + '. Build both sites first.');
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
  const profile = mkdtempSync(join(tmpdir(), 'material-pages-'));
  const servers = [];
  let browser = null;
  let socket = null;
  let send = null;

  try {
    for (let i = 0; i < sites.length; i++) {
      sites[i].basePath = basePathOf(sites[i]);
      const started = await startServer(sites[i].page, 8146 + i, sites[i].basePath);
      servers.push(started.server);
      sites[i].base = started.base.replace(/\/$/, '') + sites[i].basePath;
    }

    browser = spawn(browserPath, [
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

    const snapshot = async () => evaluate(snapshotScript);

    const waitForActive = async (expectedId, timeout) => {
      const until = Date.now() + (timeout || 20000);
      let last = null;
      while (Date.now() < until) {
        try {
          last = await snapshot();
        } catch {
          // The page can replace its execution context while it loads.
        }
        if (last && last.active === expectedId) return last;
        await pause(100);
      }
      return last;
    };

    for (const site of sites) {
      const name = site.name;
      const routes = routesOf(site);
      const broken = [];

      for (const entry of routes) {
        const expectedPath = site.basePath + entry.route;
        const file = join(repo, site.page, entry.file);
        if (!existsSync(file)) {
          broken.push({
            route: entry.id,
            path: expectedPath,
            problem: 'missing page file ' + entry.file,
          });
          continue;
        }

        await send('Page.navigate', { url: site.base + entry.route });
        const snap = await waitForActive(entry.id);
        const got = snap || {};
        const ok = snap
          && got.active === entry.id
          && got.path === expectedPath
          && got.title === entry.meta.title
          && got.description === entry.meta.description;
        if (!ok) {
          broken.push({
            route: entry.id,
            path: expectedPath,
            want: { active: entry.id, path: expectedPath, title: entry.meta.title, description: entry.meta.description },
            got: {
              active: got.active || '',
              path: got.path || '',
              title: got.title || '',
              description: got.description || '',
            },
          });
        }
      }

      for (const item of broken.slice(0, 8)) {
        console.log('  bad  ' + name + ' ' + item.route + ' ' + JSON.stringify(item));
      }
      if (broken.length > 8) console.log('  and ' + (broken.length - 8) + ' more bad pages.');
      check(
        name + ' every generated route page has the right title, description and active page',
        broken.length === 0,
        broken.length
          ? broken.length + ' of ' + routes.length + ' pages bad: ' + broken.slice(0, 4).map((item) => item.route).join(', ')
            + (broken.length > 4 ? ', ...' : '')
          : routes.length + ' pages checked',
      );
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
