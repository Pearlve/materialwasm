// Checks that `material apply` switches token presets in a browser on a built
// page that keeps precompressed `.br` sidecars. It copies the built .razor page
// to a scratch folder, applies `default`, adds `material-preset.css.br`, then
// switches to `forest` and back to `default`. Each switch must update the CSS
// sidecar, keep serve.js sending it as Brotli, and show the new accent and
// shape tokens without a C# rebuild.
//
//   node check-presets.mjs
//   node check-presets.mjs --chrome <path>
//
// It needs Node 22 or later, for `fetch` and `WebSocket`, and a browser of its
// own: Chromium, Chrome or Edge. It speaks to that browser over the DevTools
// protocol, so no package is installed. It serves the built page with serve.js
// at its <base href>:
//   MaterialAotRazorSite/out/
// Build the page first: bash MaterialAotRazorSite/build.sh
// Build the tool first: dotnet build MaterialAOTWasm.Cli -c Release

import { spawn, spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import http from 'node:http';
import { cpSync, existsSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { brotliCompressSync, brotliDecompressSync } from 'node:zlib';

const repo = dirname(fileURLToPath(import.meta.url));
const serveScript = resolve(repo, 'MaterialAOTWasm', 'buildTransitive', 'serve.js');
const pageDir = join(repo, 'MaterialAotRazorSite', 'out');
const cliDll = join(repo, 'MaterialAOTWasm.Cli', 'bin', 'Release', 'net10.0', 'material.dll');

const presets = {
  default: { accent: '#6750a4', shapes: ['4px', '8px', '12px', '16px', '28px'] },
  forest: { accent: '#006c4c', shapes: ['2px', '4px', '6px', '10px', '18px'] },
};
const switchOrder = ['forest', 'default'];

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

// The path prefix of the built page, from its <base href>, such as /materialwasm/.
function basePathOf() {
  const html = readFileSync(join(pageDir, 'index.html'), 'utf8');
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

// Asks serve.js for the preset CSS as a browser would, and reads the bytes.
function fetchCss(url) {
  return new Promise((done, failed) => {
    const request = http.get(url, { agent: false, headers: { 'accept-encoding': 'br' } }, (response) => {
      const chunks = [];
      response.on('data', (chunk) => chunks.push(chunk));
      response.on('end', () => done({
        status: response.statusCode,
        encoding: response.headers['content-encoding'] || '',
        body: Buffer.concat(chunks),
      }));
    });
    request.on('error', failed);
  });
}

function sha256(path) {
  return createHash('sha256').update(readFileSync(path)).digest('hex');
}

function applyPreset(folder, name) {
  return spawnSync('dotnet', [cliDll, 'apply', name], { cwd: folder, encoding: 'utf8' });
}

function outputText(result) {
  return (result.stdout || '').trim().split(/\r?\n/).join(' | ');
}

async function removeFolder(folder) {
  for (let attempt = 0; attempt < 10; attempt++) {
    try {
      rmSync(folder, { recursive: true, force: true });
      return;
    } catch {
      await pause(200);
    }
  }
}

const snapshotScript = `(() => {
  const root = document.documentElement;
  const style = getComputedStyle(root);
  const token = (name) => style.getPropertyValue(name).trim();
  return {
    ready: !!document.querySelector('.md-hero__stat'),
    accent: token('--md-accent'),
    shapes: ['xs', 'sm', 'md', 'lg', 'xl'].map((name) => token('--md-shape-' + name)),
    pageAccent: root.getAttribute('data-accent') || '',
    links: Array.from(document.querySelectorAll('link[rel="stylesheet"]'))
      .map((link) => link.getAttribute('href') || ''),
  };
})()`;

async function main() {
  if (!existsSync(join(pageDir, 'index.html')) || !existsSync(join(pageDir, 'index.html.br'))) {
    console.error('No built .razor page with index.html.br in ' + pageDir + '. Build it first: bash MaterialAotRazorSite/build.sh');
    process.exit(2);
  }

  if (!existsSync(cliDll)) {
    console.error('No built material tool in ' + cliDll + '. Build it first: dotnet build MaterialAOTWasm.Cli -c Release');
    process.exit(2);
  }

  const browserPath = findBrowser();
  if (!browserPath) {
    console.error('No Chrome, Chromium or Edge found. Pass one with --chrome <path>.');
    process.exit(2);
  }

  const basePath = basePathOf();
  const temp = mkdtempSync(join(tmpdir(), 'material-presets-page-'));
  const profile = mkdtempSync(join(tmpdir(), 'material-presets-browser-'));
  let server = null;
  let browser = null;
  let socket = null;
  let send = null;

  try {
    cpSync(pageDir, temp, { recursive: true });
    writeFileSync(
      join(temp, 'Demo.csproj'),
      '<Project Sdk="Microsoft.NET.Sdk">\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n    <EnableDefaultContentItems>false</EnableDefaultContentItems>\n  </PropertyGroup>\n</Project>\n',
    );

    const indexPath = join(temp, 'index.html');
    const indexSidecar = indexPath + '.br';
    const cssPath = join(temp, 'material-preset.css');
    const cssSidecar = cssPath + '.br';
    const wasmPath = join(temp, 'materialaotrazorsite.wasm');
    const originalWasm = sha256(wasmPath);

    const initial = applyPreset(temp, 'default');
    if (initial.status !== 0) throw new Error('material apply default failed: ' + outputText(initial) + (initial.stderr || ''));
    let indexSidecarText = '';
    try {
      indexSidecarText = brotliDecompressSync(readFileSync(indexSidecar)).toString('utf8');
    } catch {
      // The check below reports a missing or bad sidecar.
    }
    const initialPage = readFileSync(indexPath, 'utf8');
    check(
      'material apply default links the preset and refreshes index.html.br',
      existsSync(cssPath)
        && (initialPage.match(/material-preset\.css/g) || []).length === 1
        && indexSidecarText === initialPage,
    );

    // A built page that already uses a preset has the compressed CSS beside it.
    writeFileSync(cssSidecar, brotliCompressSync(readFileSync(cssPath)));

    const started = await startServer(temp, 8156, basePath);
    server = started.server;
    const pageUrl = started.base.replace(/\/$/, '') + basePath;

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

    const waitForPreset = async (preset, timeout) => {
      const until = Date.now() + (timeout || 20000);
      let last = null;
      while (Date.now() < until) {
        try {
          last = await evaluate(snapshotScript);
        } catch {
          // The page can replace its execution context while it loads.
        }
        if (
          last
          && last.ready
          && last.accent === preset.accent
          && preset.shapes.every((value, index) => last.shapes[index] === value)
        ) {
          return last;
        }
        await pause(150);
      }
      return last;
    };

    const checkPreset = async (name) => {
      const preset = presets[name];
      const css = readFileSync(cssPath, 'utf8');

      let sidecarText = '';
      try {
        if (existsSync(cssSidecar)) sidecarText = brotliDecompressSync(readFileSync(cssSidecar)).toString('utf8');
      } catch {
        // The check below reports a missing or bad sidecar.
      }
      check(
        name + ': material-preset.css.br holds the new CSS',
        existsSync(cssSidecar) && sidecarText === css,
      );

      const response = await fetchCss(pageUrl + 'material-preset.css');
      let served = '';
      try {
        if (response.status === 200 && response.encoding === 'br') {
          served = brotliDecompressSync(response.body).toString('utf8');
        }
      } catch {
        // The check below reports a bad compressed response.
      }
      check(
        name + ': serve.js sends the new CSS with content-encoding br',
        response.status === 200 && response.encoding === 'br' && served === css,
        'status=' + response.status + ' encoding=' + response.encoding + ' matches=' + (served === css),
      );

      await send('Page.navigate', { url: pageUrl });
      const snap = (await waitForPreset(preset)) || {};
      check(
        name + ': browser shows ' + preset.accent + ' and shape scale ' + preset.shapes.join('/'),
        snap.accent === preset.accent
          && preset.shapes.every((value, index) => snap.shapes && snap.shapes[index] === value),
        'accent=' + (snap.accent || '') + ' shapes=' + ((snap.shapes || []).join('/') || ''),
      );
      return snap;
    };

    let finalSnapshot = null;
    for (const name of switchOrder) {
      const applied = applyPreset(temp, name);
      if (applied.status !== 0) throw new Error('material apply ' + name + ' failed: ' + outputText(applied) + (applied.stderr || ''));
      finalSnapshot = await checkPreset(name);
    }

    const finalPage = readFileSync(indexPath, 'utf8');
    check(
      'page keeps data-accent=violet, loads ./material-preset.css, and wasm is unchanged',
      finalSnapshot.pageAccent === 'violet'
        && Array.isArray(finalSnapshot.links)
        && finalSnapshot.links.includes('./material-preset.css')
        && sha256(wasmPath) === originalWasm,
      'data-accent=' + (finalSnapshot.pageAccent || '') + ' links=' + ((finalSnapshot.links || []).join(',') || ''),
    );
    check(
      'preset switches keep one material-preset.css link in index.html',
      (finalPage.match(/material-preset\.css/g) || []).length === 1,
    );
  } catch (error) {
    console.error('FAIL ' + (error?.message || error));
    process.exitCode = 1;
  } finally {
    if (socket) socket.close();

    // A browser opens more than one process. On Windows, kill the tree while the
    // parent still lives, so child processes cannot orphan the profile.
    if (browser) {
      if (process.platform === 'win32' && browser.pid) {
        await new Promise((done) => {
          const killer = spawn('taskkill', ['/pid', String(browser.pid), '/T', '/F'], { stdio: 'ignore' });
          killer.on('exit', done);
          killer.on('error', () => {
            browser.kill();
            done();
          });
        });
      } else {
        if (send) await Promise.race([send('Browser.close').catch(() => {}), pause(3000)]);
        await pause(300);
        browser.kill();
      }
    }

    await pause(500);
    await removeFolder(profile);

    if (server) {
      server.kill();
      await pause(200);
    }
    await removeFolder(temp);
  }

  const failed = checks.filter((entry) => !entry.ok);
  console.log('');
  console.log(checks.length - failed.length + ' of ' + checks.length + ' checks passed.');
  if (failed.length) process.exitCode = 1;
}

await main();
