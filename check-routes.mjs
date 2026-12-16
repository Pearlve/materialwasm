// Checks both built demo sites for path routing in a browser: each control has
// its own URL path, Back and Forward change the page without a reload, and old
// hash links such as #control-button move to the path form.
//
//   node check-routes.mjs
//   node check-routes.mjs --chrome <path>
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
  {
    name: 'Razor',
    page: 'MaterialAotRazorSite/out',
    // A line that only the Button preview shows, once it is built.
    previewText: 'Click me',
  },
  {
    name: 'C#',
    page: 'MaterialAOTSite/out',
    previewText: 'Save',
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

// The page reports its route facts in one value.
function snapshotScript(site) {
  return `(() => {
  const active = document.querySelector('#app .md-doc-page--active');
  const card = active ? active.querySelector('.md-catalog__card') : null;
  const nav = document.querySelector('.md-drawer__items a.md-nav-item--active');
  const heading = active ? active.querySelector('h1') : null;
  const description = document.querySelector('meta[name="description"]');
  const text = card ? (card.textContent || '') : '';
  return {
    path: location.pathname,
    hash: location.hash,
    active: active ? active.id : '',
    heading: heading ? heading.textContent.trim() : '',
    title: document.title,
    description: description ? description.getAttribute('content') : '',
    navHref: nav ? nav.getAttribute('href') : '',
    previewBuilt: !!card
      && !text.includes('The preview builds when you open this card.')
      && text.includes(${JSON.stringify(site.previewText)}),
    marker: window.__routeMarker || 0,
  };
})()`;
}

function describe(snap) {
  if (!snap) return 'no page state';
  return JSON.stringify({
    path: snap.path,
    hash: snap.hash,
    active: snap.active,
    title: snap.title,
    nav: snap.navHref,
    preview: snap.previewBuilt,
    marker: snap.marker,
  });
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

  // A profile of its own on every run, so nothing a run leaves can change the
  // answer of the next one.
  const profile = mkdtempSync(join(tmpdir(), 'material-routes-'));
  const servers = [];
  let browser = null;
  let socket = null;
  let send = null;

  try {
    for (let i = 0; i < sites.length; i++) {
      sites[i].basePath = basePathOf(sites[i]);
      sites[i].prefix = sites[i].basePath === '/' ? '' : sites[i].basePath.slice(0, -1);
      const started = await startServer(sites[i].page, 8144 + i, sites[i].basePath);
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

    const open = async (site, route) => {
      await send('Page.navigate', { url: site.base + route });
    };

    const snapshot = async (site) => evaluate(snapshotScript(site));

    const waitForPage = async (site, expectedPath, expectedId, timeout) => {
      const until = Date.now() + (timeout || 20000);
      let last = null;
      while (Date.now() < until) {
        try {
          last = await snapshot(site);
        } catch {
          // The page can replace its execution context while it loads.
        }
        if (last && last.path === expectedPath && last.active === expectedId) {
          return { ok: true, snap: last };
        }
        await pause(150);
      }
      return { ok: false, snap: last };
    };

    const waitForPreview = async (site, timeout) => {
      const until = Date.now() + (timeout || 15000);
      let last = null;
      while (Date.now() < until) {
        try {
          last = await snapshot(site);
        } catch {
          // The page can replace its execution context while it loads.
        }
        if (last && last.previewBuilt) return last;
        await pause(150);
      }
      return last;
    };

    // Clicks the first link that matches, and waits for it to arrive.
    const clickLink = async (site, selector) => {
      const until = Date.now() + 15000;
      while (Date.now() < until) {
        try {
          const href = await evaluate(`(() => {
  const link = document.querySelector(${JSON.stringify(selector)});
  if (!link) return null;
  link.click();
  return link.getAttribute('href');
})()`);
          if (href !== null) return href;
        } catch {
          // The page can replace its execution context while it loads.
        }
        await pause(100);
      }
      return null;
    };

    for (const site of sites) {
      const name = site.name;
      const routePath = (route) => site.prefix + '/' + route;
      let page;
      let snap;
      let clicked;

      // The static files of a route carry their own title and description, so a
      // link preview reads the right words before any script runs.
      const routeFiles = [
        ['components/button', '<title>Button — MaterialWasm</title>', 'Five emphasis levels'],
        ['theming', '<title>Theming — MaterialWasm</title>', 'Light and dark schemes'],
      ];
      const missing = [];
      for (const [route, title, description] of routeFiles) {
        const file = join(repo, site.page, route, 'index.html');
        const html = existsSync(file) ? readFileSync(file, 'utf8') : '';
        if (!html.includes(title) || !html.includes(description)) missing.push(route);
      }
      check(
        name + ' route files have their own title and description',
        missing.length === 0,
        missing.length ? 'missing in ' + missing.join(', ') : routeFiles.length + ' route files checked',
      );

      // A shared link to a control opens that control's page at once.
      await open(site, 'components/button');
      page = await waitForPage(site, routePath('components/button'), 'control-button');
      snap = page.snap || {};
      check(
        name + ' direct path shows Button at /components/button',
        page.ok && snap.heading === 'Button' && snap.navHref === 'components/button' && snap.hash === ''
          && snap.title === 'Button — MaterialWasm' && String(snap.description).includes('Five emphasis levels'),
        describe(snap),
      );
      snap = (await waitForPreview(site)) || snap;
      check(name + ' direct path builds the preview', snap.previewBuilt === true, describe(snap));

      // GitHub Pages adds a trailing slash to a folder URL. The router removes it.
      await open(site, 'components/table/');
      page = await waitForPage(site, routePath('components/table'), 'control-table');
      check(name + ' trailing slash cleans the URL', page.ok && (page.snap || {}).hash === '', describe(page.snap));

      // A click on the index card changes the URL without a reload.
      await open(site, 'components');
      page = await waitForPage(site, routePath('components'), 'components');
      check(name + ' index path shows /components', page.ok, describe(page.snap));
      await evaluate('window.__routeMarker = 1');
      clicked = await clickLink(site, '.md-index-card[href="components/card"]');
      page = await waitForPage(site, routePath('components/card'), 'control-card');
      snap = page.snap || {};
      check(
        name + ' index card click opens /components/card without reload',
        clicked !== null && page.ok && snap.marker === 1 && snap.navHref === 'components/card'
          && snap.title === 'Card — MaterialWasm',
        describe(snap),
      );

      // A click in the drawer changes the URL without a reload.
      clicked = await clickLink(site, '.md-drawer__items a.md-nav-item[href="components/table"]');
      page = await waitForPage(site, routePath('components/table'), 'control-table');
      snap = page.snap || {};
      check(
        name + ' drawer link click opens /components/table without reload',
        clicked !== null && page.ok && snap.marker === 1 && snap.navHref === 'components/table',
        describe(snap),
      );

      // Back and Forward move through the same history without a reload.
      await evaluate('history.back()');
      page = await waitForPage(site, routePath('components/card'), 'control-card');
      snap = page.snap || {};
      check(
        name + ' Back returns to /components/card without reload',
        page.ok && snap.marker === 1 && snap.navHref === 'components/card',
        describe(snap),
      );

      await evaluate('history.forward()');
      page = await waitForPage(site, routePath('components/table'), 'control-table');
      snap = page.snap || {};
      check(
        name + ' Forward returns to /components/table without reload',
        page.ok && snap.marker === 1 && snap.navHref === 'components/table',
        describe(snap),
      );

      // A static page link uses its own path too.
      clicked = await clickLink(site, '.md-app-bar__nav a.md-app-bar__link[href="theming"]');
      page = await waitForPage(site, routePath('theming'), 'theming');
      snap = page.snap || {};
      check(
        name + ' app bar link opens /theming without reload',
        clicked !== null && page.ok && snap.marker === 1 && snap.navHref === 'theming'
          && snap.title === 'Theming — MaterialWasm',
        describe(snap),
      );

      // An old share link with a hash moves to the path form in the same entry.
      await open(site, '#control-button');
      page = await waitForPage(site, routePath('components/button'), 'control-button');
      snap = page.snap || {};
      const oldHash = {
        ok: page.ok && snap.hash === '' && snap.navHref === 'components/button',
        snap,
      };
      snap = (await waitForPreview(site)) || snap;
      check(
        name + ' old hash link opens /components/button',
        oldHash.ok && snap.previewBuilt === true && snap.path === routePath('components/button') && snap.active === 'control-button',
        describe(snap),
      );
      await evaluate('history.back()');
      page = await waitForPage(site, routePath('theming'), 'theming', 10000);
      snap = page.snap || {};
      check(
        name + ' old hash link adds no extra history entry',
        page.ok && snap.hash === '' && snap.active === 'theming',
        describe(snap),
      );

      // A hash link in a preview also goes to the path when it names a page.
      await open(site, 'components/navigation-drawer');
      page = await waitForPage(site, routePath('components/navigation-drawer'), 'control-navigation-drawer');
      await evaluate('window.__routeMarker = 1');
      clicked = await clickLink(site, '#control-navigation-drawer a[href="#components"]');
      page = await waitForPage(site, routePath('components'), 'components');
      snap = page.snap || {};
      check(
        name + ' preview hash link opens /components without reload',
        clicked !== null && page.ok && snap.marker === 1 && snap.hash === '' && snap.navHref === 'components'
          && snap.title === 'Components — MaterialWasm',
        describe(snap),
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
