// Checks the Report viewer demo on both built demo sites in a browser.
// It opens the data page of the Razor site and the report-viewer page of the
// C# site, and checks that:
// - the viewer draws the report that Sales.rdlc holds: its title, page header
//   and footer, rows and totals
// - the page asks the server for Sales.rdlc and gets 200, through the
//   BrowserHttpHandler HttpClient path
// - the page writes no console error, throws no exception and makes no failed
//   request. The pages probe ./_framework/dotnet.js to find a Debug Mono build;
//   that 404 is expected in a Release build and is not counted.
//
//   node check-report.mjs
//   node check-report.mjs --chrome <path>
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
  { name: 'Razor', page: 'MaterialAotRazorSite/out', port: 8167, path: 'data/', container: '#data' },
  { name: 'C#', page: 'MaterialAOTSite/out', port: 8168, path: 'components/report-viewer/', container: '#control-report-viewer' },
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

// Starts serve.js on a fixed port and reads the port the server picked.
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

// The report box, its pages and the text of the report, or null before the
// viewer is on the page.
function reportScript(container) {
  return `(() => {
    const page = document.querySelector(${JSON.stringify(container)});
    const report = page ? page.querySelector('.md-report') : null;
    if (!report) return null;
    const pages = Array.from(report.querySelectorAll('.md-report__page'));
    const empty = report.querySelector('.md-report__empty');
    return {
      pages: pages.length,
      empty: empty ? empty.textContent.trim() : '',
      text: report.textContent.replace(/\\s+/g, ' ').trim(),
      visible: report.getBoundingClientRect().height > 0,
    };
  })()`;
}

const wanted = ['Quarterly sales', 'Page 1 of 1', 'Region', 'Amount', 'North', 'South', 'East', 'Total', 'Report total: 3450'];

// A Release page asks for this file to tell whether a Debug Mono build is
// beside it. The 404 answer is expected here.
const expectedProbe = /\/_framework\/dotnet\.js$/;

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

  const profile = mkdtempSync(join(tmpdir(), 'material-report-'));
  let browser = null;
  let socket = null;
  let send = null;
  let server = null;

  try {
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
    const tab = pages.find((entry) => entry.type === 'page');
    if (!tab) throw new Error('The browser opened no page.');

    socket = new WebSocket(tab.webSocketDebuggerUrl);
    await new Promise((opened, failed) => {
      socket.onopen = opened;
      socket.onerror = () => failed(new Error('The browser refused the connection.'));
    });

    let next = 0;
    const waiting = new Map();
    let responses = [];
    let errors = [];

    socket.onmessage = (message) => {
      const data = JSON.parse(message.data);
      if (data.id && waiting.has(data.id)) {
        const { done, fail } = waiting.get(data.id);
        waiting.delete(data.id);
        if (data.error) fail(new Error(data.error.message));
        else done(data.result);
        return;
      }
      if (data.method === 'Network.responseReceived') {
        const response = data.params.response;
        if (response.url.includes('Sales.rdlc')) responses.push({ url: response.url, status: response.status });
        if (response.status >= 400 && !expectedProbe.test(response.url)) errors.push('HTTP ' + response.status + ': ' + response.url);
      } else if (data.method === 'Network.loadingFailed') {
        errors.push('request failed: ' + data.params.errorText);
      } else if (data.method === 'Runtime.consoleAPICalled') {
        if (data.params.type === 'error' || data.params.type === 'assert') {
          const args = data.params.args.map((arg) => arg.value ?? arg.description ?? '');
          if (!args.join(' ').includes('_framework/dotnet.js')) errors.push('console.' + data.params.type + ': ' + args.join(' '));
        }
      } else if (data.method === 'Runtime.exceptionThrown') {
        const details = data.params.exceptionDetails;
        errors.push('exception: ' + (details.exception?.description || details.text));
      } else if (data.method === 'Log.entryAdded') {
        const entry = data.params.entry;
        const probe = expectedProbe.test(entry.url || '') || entry.text.includes('_framework/dotnet.js');
        if (entry.level === 'error' && !probe) {
          errors.push('console error: ' + entry.text + (entry.url ? ' (' + entry.url + ')' : ''));
        }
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
    await send('Log.enable');
    await send('Network.enable');
    await send('Network.setCacheDisabled', { cacheDisabled: true });

    for (const site of sites) {
      responses = [];
      errors = [];
      const basePath = basePathOf(site);
      const started = await startServer(site.page, site.port, basePath);
      server = started.server;
      const base = started.base + basePath.slice(1);
      const prefix = site.name + ': ';

      await send('Page.navigate', { url: base + site.path });

      const viewerReady = await waitUntil(
        evaluate,
        `!!document.querySelector(${JSON.stringify(site.container + '.md-doc-page--active .md-report')})`,
        40000,
      );
      check(prefix + 'report viewer appears on the page', viewerReady);
      if (!viewerReady) {
        server.kill();
        server = null;
        continue;
      }

      const drawn = await waitUntil(
        evaluate,
        `(() => {
          const state = ${reportScript(site.container)};
          return !!state && (state.pages > 0 || state.empty.length > 0);
        })()`,
        20000,
      );
      check(prefix + 'report viewer draws a result', drawn);

      const state = await evaluate(reportScript(site.container));
      const text = state ? state.text : '';
      const missing = wanted.filter((word) => !text.includes(word));
      check(
        prefix + 'report shows the loaded Sales.rdlc content',
        !!state && state.pages >= 1 && state.empty === '' && state.visible && missing.length === 0,
        state
          ? 'pages=' + state.pages + (missing.length ? ' missing=' + missing.join(',') : '') + ' text=' + text.slice(0, 240)
          : 'no report',
      );

      const rdlc = responses.find((entry) => entry.url.includes('Sales.rdlc'));
      check(
        prefix + 'Sales.rdlc request returns 200',
        !!rdlc && rdlc.status === 200,
        responses.length ? responses.map((entry) => entry.status + ' ' + entry.url).join(', ') : 'no Sales.rdlc response seen',
      );

      const uniqueErrors = [...new Set(errors)];
      check(
        prefix + 'no console errors or failed requests',
        uniqueErrors.length === 0,
        uniqueErrors.length ? uniqueErrors.length + ' error(s)' : 'no console errors',
      );
      for (const error of uniqueErrors.slice(0, 5)) {
        console.log('       ' + error.replace(/\r?\n/g, '\n       '));
      }

      server.kill();
      server = null;
    }
  } finally {
    if (send) {
      await Promise.race([send('Browser.close').catch(() => {}), pause(3000)]);
      await pause(800);
    }

    if (socket) socket.close();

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

    if (server) server.kill();
  }

  const failed = checks.filter((entry) => !entry.ok);
  console.log('');
  console.log(checks.length - failed.length + ' of ' + checks.length + ' checks passed.');
  if (failed.length) process.exit(1);
}

await main();
