// Checks the file-based sample app in MaterialFileApp in a browser.
//
//   node check-fileapp.mjs
//   node check-fileapp.mjs --packages <dir>
//   node check-fileapp.mjs --chrome <path>
//
// It copies MaterialFileApp to a temporary folder, points its package
// directives at the freshly packed MaterialAOTWasm.Controls package in the
// packages folder, publishes the app in Release (NativeAOT-LLVM), serves the
// output with serve.js, and opens the page in a headless Chromium, Chrome or
// Edge browser.
//
// A run fails on a restore or publish error, on missing output files, on a
// page that does not show the sample heading, on a greeting that does not
// appear after typing a name, or on any browser console error or failed
// request. No package is installed for the browser: the script speaks the
// DevTools protocol with Node's built-in fetch and WebSocket, so it needs
// Node 22 or later.
//
// The packages folder defaults to nupkg/ in the repository. Pack the packages
// first:
//   dotnet build MaterialAOTWasm.Base -c Release
//   dotnet pack MaterialAOTWasm.Web -c Release -o nupkg
//   dotnet pack MaterialAOTWasm.Controls -c Release -o nupkg
// The Deploy workflow does this before it calls this script, so a change that
// breaks the file-based Razor path stops the deploy.

import { spawn, spawnSync } from 'node:child_process';
import {
  cpSync,
  existsSync,
  mkdirSync,
  mkdtempSync,
  readFileSync,
  readdirSync,
  rmSync,
  statSync,
  writeFileSync,
} from 'node:fs';
import { tmpdir } from 'node:os';
import { basename, dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const repo = dirname(fileURLToPath(import.meta.url));
const packagesFlag = flag('packages', 'nupkg');
const packagesDir = resolve(repo, packagesFlag);
const sampleDir = resolve(repo, 'MaterialFileApp');
const serveScript = resolve(repo, 'MaterialAOTWasm', 'buildTransitive', 'serve.js');
const requiredPackages = ['MaterialAOTWasm.Controls', 'MaterialAOTWasm.Web'];
const heading = 'Hello from a file-based app.';

function flag(name, fallback) {
  const index = process.argv.indexOf('--' + name);
  return index > 0 && process.argv[index + 1] ? process.argv[index + 1] : fallback;
}

function pause(ms) {
  return new Promise((done) => setTimeout(done, ms));
}

class SetupError extends Error {}

const checks = [];
function check(name, ok, detail) {
  checks.push({ name, ok, detail });
  console.log((ok ? 'ok   ' : 'FAIL ') + name + (detail ? ' — ' + detail : ''));
}

function tail(text, lines = 20) {
  return String(text || '').trim().split(/\r?\n/).slice(-lines).join('\n');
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

function packagePathFor(id, files) {
  const pattern = new RegExp('^' + id.replace(/[.*+?^${}()|[\]\\]/g, '\\$&') + '\\.\\d[^/]*\\.nupkg$', 'i');
  // A local package folder can hold older versions too. Use the newest file
  // for each package id, which is the one just packed.
  const matches = files
    .filter((name) => pattern.test(name))
    .map((name) => ({ path: join(packagesDir, name), time: statSync(join(packagesDir, name)).mtimeMs }))
    .sort((a, b) => b.time - a.time);
  return matches.length ? matches[0].path : null;
}

function dotnet(args, cwd, env, timeout = 300000) {
  const result = spawnSync('dotnet', args, {
    cwd,
    env,
    encoding: 'utf8',
    timeout,
    maxBuffer: 20 * 1024 * 1024,
  });
  const output = `${result.stdout || ''}${result.stderr || ''}`;
  if (result.error) return { ok: false, output: `${output}\n${result.error.message}` };
  return { ok: result.status === 0, output };
}

async function removeTree(path) {
  // Edge on Windows can hold a file in its temporary profile for a moment
  // after it exits. Try again until the lock is gone.
  for (let attempt = 0; attempt < 25; attempt++) {
    try {
      rmSync(path, { recursive: true, force: true, maxRetries: 2, retryDelay: 100 });
      return;
    } catch {
      await pause(200);
    }
  }
}

function stopTree(child) {
  if (!child || !child.pid) return;
  if (process.platform === 'win32') {
    spawnSync('taskkill', ['/pid', String(child.pid), '/T', '/F'], { stdio: 'ignore' });
    return;
  }
  try {
    process.kill(-child.pid, 'SIGTERM');
  } catch {
    try {
      child.kill();
    } catch {
      // The process already ended.
    }
  }
}

function startServer(root) {
  return new Promise((started, failed) => {
    const server = spawn(
      process.execPath,
      [serveScript, '--root', root, '--port', '8171', '--no-open'],
      { stdio: ['ignore', 'pipe', 'pipe'] },
    );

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
      if (match) finish(null, { server, url: match[1] + '/' });
    };
    const timer = setTimeout(() => {
      stopTree(server);
      finish(new Error('serve.js did not start: ' + output.trim()));
    }, 10000);

    server.stdout.on('data', read);
    server.stderr.on('data', read);
    server.on('error', (error) => finish(error));
    server.on('exit', (code) => finish(new Error('serve.js exited with code ' + code + ': ' + output.trim())));
  });
}

async function waitUntil(evaluate, expression, timeout, stopOnError) {
  const until = Date.now() + timeout;
  while (Date.now() < until) {
    try {
      if (await evaluate(expression)) return true;
    } catch {
      // The page can replace its execution context while it loads.
    }
    if (stopOnError && stopOnError()) return false;
    await pause(150);
  }
  return false;
}

async function main() {
  if (!existsSync(packagesDir)) {
    throw new SetupError('No package folder at ' + packagesDir + '. Pack the packages first or pass --packages <dir>.');
  }

  const files = readdirSync(packagesDir);
  const packagePaths = new Map();
  for (const id of requiredPackages) {
    const path = packagePathFor(id, files);
    if (!path) {
      throw new SetupError('No ' + id + ' package in ' + packagesDir + '. Pack the packages first.');
    }
    packagePaths.set(id, path);
  }

  const controlsName = basename(packagePaths.get('MaterialAOTWasm.Controls'));
  const versionMatch = controlsName.match(/^MaterialAOTWasm\.Controls\.(.+)\.nupkg$/i);
  if (!versionMatch) {
    throw new SetupError('Cannot read the package version from ' + controlsName + '.');
  }
  const version = versionMatch[1];

  const browserPath = findBrowser();
  if (!browserPath) {
    throw new SetupError('No Chrome, Chromium or Edge found. Pass one with --chrome <path>.');
  }

  const work = mkdtempSync(join(tmpdir(), 'material-fileapp-'));
  const projectDir = join(work, 'MaterialFileApp');
  const outDir = join(projectDir, 'out');
  const packagesCache = join(work, 'packages');
  const profile = join(work, 'browser');
  const env = {
    ...process.env,
    NUGET_PACKAGES: packagesCache,
    DOTNET_CLI_TELEMETRY_OPTOUT: '1',
    DOTNET_NOLOGO: '1',
  };

  let server = null;
  let browser = null;
  let socket = null;
  let send = null;
  let errors = [];

  try {
    // Copy the sample on its own: the repository files above it hold the
    // package version and settings for the repository build.
    cpSync(sampleDir, projectDir, {
      recursive: true,
      filter: (source) => {
        const name = basename(source);
        return !['obj', 'bin', 'out', 'publish', 'node_modules'].includes(name);
      },
    });

    // The sample names the newest released package. Point the copy at the
    // package just packed from this tree, so a change in the Razor pass or the
    // controls fails here before a release.
    const mainFile = join(projectDir, 'MaterialFileApp.cs');
    const mainText = readFileSync(mainFile, 'utf8');
    if (!/#:package MaterialAOTWasm\.Controls@/.test(mainText)) {
      check('file app names the controls package', false, 'no #:package MaterialAOTWasm.Controls@ line in MaterialFileApp.cs');
      return;
    }
    writeFileSync(
      mainFile,
      mainText.replace(/#:package MaterialAOTWasm\.Controls@[^\s]+/, '#:package MaterialAOTWasm.Controls@' + version),
    );

    // Add the freshly packed folder as the first source. Package source
    // mapping sends every MaterialAOTWasm package there, so the sample cannot
    // restore an older package of the same version from nuget.org. The other
    // packages (the targeting and linker packs that the SDK does not carry)
    // still restore from nuget.org and dotnet-experimental.
    const nugetConfig = join(projectDir, 'nuget.config');
    const freshSource = packagesDir
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;');
    let nuget = readFileSync(nugetConfig, 'utf8');
    const addSource = `    <add key="fresh" value="${freshSource}" />`;
    if (/<clear\s*\/>/.test(nuget)) {
      nuget = nuget.replace(/<clear\s*\/>/, (match) => match + '\n' + addSource);
    } else {
      nuget = nuget.replace(/<packageSources>/, (match) => match + '\n' + addSource);
    }
    nuget = nuget.replace('</configuration>', `  <packageSourceMapping>
    <packageSource key="fresh">
      <package pattern="MaterialAOTWasm*" />
      <package pattern="MaterialWasm*" />
    </packageSource>
    <packageSource key="dotnet-experimental">
      <package pattern="Microsoft.DotNet.ILCompiler*" />
      <package pattern="runtime.*" />
    </packageSource>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>`);
    writeFileSync(nugetConfig, nuget);

    check('file app is set up with package version ' + version, true);

    const published = dotnet(
      ['publish', 'MaterialFileApp.cs', '-c', 'Release', '-o', outDir, '-nologo', '-v:q'],
      projectDir,
      env,
      900000,
    );
    if (!published.ok) {
      check('file app publishes', false, tail(published.output, 20));
      return;
    }
    check('file app publishes', true);

    const outputs = ['MaterialFileApp.wasm', 'MaterialFileApp.js', 'index.html', 'material.css'];
    const missing = outputs.filter((name) => {
      const file = join(outDir, name);
      return !existsSync(file) || statSync(file).size === 0;
    });
    check(
      'file app publish output has the module, script, page and stylesheet',
      missing.length === 0,
      missing.length ? 'missing or empty: ' + missing.join(', ') : outputs.join(', '),
    );
    if (missing.length) return;

    const brotli = ['MaterialFileApp.wasm.br', 'MaterialFileApp.js.br', 'material.css.br'];
    const missingBrotli = brotli.filter((name) => {
      const file = join(outDir, name);
      return !existsSync(file) || statSync(file).size === 0;
    });
    check(
      'file app publish output has brotli files',
      missingBrotli.length === 0,
      missingBrotli.length ? 'missing or empty: ' + missingBrotli.join(', ') : brotli.join(', '),
    );
    if (missingBrotli.length) return;

    let started = null;
    try {
      started = await startServer(outDir);
      server = started.server;
      check('file app serves', true, started.url);

      mkdirSync(profile, { recursive: true });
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
      ], {
        stdio: 'ignore',
        detached: process.platform !== 'win32',
      });

      const active = await waitForFile(join(profile, 'DevToolsActivePort'), 20000);
      if (!active) throw new SetupError('The browser did not start.');
      const browserPort = Number(active.split('\n')[0].trim());
      const pages = await (await fetch('http://127.0.0.1:' + browserPort + '/json/list')).json();
      const page = pages.find((entry) => entry.type === 'page');
      if (!page) throw new SetupError('The browser opened no page.');

      socket = new WebSocket(page.webSocketDebuggerUrl);
      await new Promise((opened, failed) => {
        socket.onopen = opened;
        socket.onerror = () => failed(new SetupError('The browser refused the connection.'));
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
          return;
        }
        if (data.method === 'Runtime.consoleAPICalled') {
          if (data.params.type === 'error' || data.params.type === 'assert') {
            const args = data.params.args.map((arg) => arg.value ?? arg.description ?? arg.type);
            errors.push('console.' + data.params.type + ': ' + args.join(' '));
          }
        } else if (data.method === 'Runtime.exceptionThrown') {
          const details = data.params.exceptionDetails;
          errors.push('exception: ' + (details.exception?.description || details.text));
        } else if (data.method === 'Log.entryAdded') {
          const entry = data.params.entry;
          if (entry.level === 'error') {
            errors.push('console error: ' + entry.text + (entry.url ? ' (' + entry.url + ')' : ''));
          }
        } else if (data.method === 'Network.responseReceived') {
          const response = data.params.response;
          if (response.status >= 400) {
            errors.push('HTTP ' + response.status + ': ' + response.url);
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

      await send('Page.navigate', { url: started.url });
      const readyExpression = `(() => {
        const app = document.getElementById('app');
        return !!app && app.innerText.includes(${JSON.stringify(heading)});
      })()`;
      const rendered = await waitUntil(evaluate, readyExpression, 60000, () => errors.length > 0);
      if (rendered) await pause(500);

      const shown = await evaluate(`document.getElementById('app')?.innerText || ''`);
      const headingOk = rendered && shown.includes(heading);
      check(
        'file app renders',
        headingOk,
        headingOk ? JSON.stringify(heading) : 'page did not show ' + JSON.stringify(heading),
      );

      const typed = await evaluate(`(() => {
        const input = document.querySelector('#app input.md-field__input');
        if (!input) return false;
        input.focus();
        input.value = 'Ada';
        input.dispatchEvent(new Event('input', { bubbles: true }));
        return true;
      })()`);
      await pause(250);
      const clicked = await evaluate(`(() => {
        const buttons = Array.from(document.querySelectorAll('#app button'));
        const target = buttons.find((el) => (el.innerText || '').trim() === 'Say hello');
        if (!target) return false;
        target.click();
        return true;
      })()`);
      const greeted = clicked && await waitUntil(
        evaluate,
        `document.getElementById('app')?.innerText.includes('Hello, Ada.') || false`,
        10000,
        () => errors.length > 0,
      );
      check(
        'file app greets the typed name',
        !!greeted,
        greeted ? JSON.stringify('Hello, Ada.') : JSON.stringify({ typed, clicked }),
      );

      const uniqueErrors = [...new Set(errors)];
      check(
        'file app console',
        uniqueErrors.length === 0,
        uniqueErrors.length ? uniqueErrors.length + ' error(s)' : 'no console errors',
      );
      for (const error of uniqueErrors.slice(0, 5)) {
        console.log('       ' + error.replace(/\r?\n/g, '\n       '));
      }
      if (uniqueErrors.length > 5) console.log('       ... and ' + (uniqueErrors.length - 5) + ' more.');
    } finally {
      stopTree(server);
      server = null;
      await pause(500);
    }
  } finally {
    // Stop the whole browser tree while the connection is still open, so the
    // browser is certainly alive when taskkill walks its process tree.
    if (browser) {
      stopTree(browser);
      await pause(700);
    }
    if (socket) {
      try {
        socket.close();
      } catch {
        // The socket already closed.
      }
    }
    if (server) stopTree(server);
    await removeTree(work);
  }
}

try {
  await main();
} catch (error) {
  if (error instanceof SetupError) {
    console.error(error.message);
    process.exitCode = 2;
  } else {
    console.error(error?.stack || String(error));
    process.exitCode = 1;
  }
}

const failed = checks.filter((entry) => !entry.ok);
console.log('');
console.log(checks.length - failed.length + ' of ' + checks.length + ' checks passed.');
if (failed.length || checks.length === 0) process.exitCode = 1;
