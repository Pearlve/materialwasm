// Checks all five project templates from freshly packed packages.
//
//   node check-templates.mjs
//   node check-templates.mjs --packages <dir>
//   node check-templates.mjs --chrome <path>
//
// It installs MaterialAOTWasm.Templates and MaterialAOTWasm.Controls.Template
// from the package folder into a temporary dotnet new hive. For each template
// it creates a project, restores and builds Debug with the local package folder
// as the only package source, starts `dotnet run -c Debug`, and opens the page
// in a headless Chromium, Chrome or Edge browser. It also publishes the
// template in Release and checks that the publish writes brotli files for the
// module, script, page and stylesheet.
//
// A run fails on a restore, build or publish error, on a missing brotli file,
// on a page that does not show the template heading, or on any browser console
// error or failed request. No
// package is installed for the browser: the script speaks the DevTools
// protocol with Node's built-in fetch and WebSocket, so it needs Node 22 or
// later.
//
// The packages folder defaults to nupkg/ in the repository. The publish
// workflow packs the packages there before it calls this script, so a broken
// template stops the release before anything is pushed to nuget.org.

import { spawn, spawnSync } from 'node:child_process';
import {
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
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const repo = dirname(fileURLToPath(import.meta.url));
const packagesFlag = flag('packages', 'nupkg');
const packagesDir = resolve(repo, packagesFlag);
const requiredPackages = [
  'MaterialAOTWasm',
  'MaterialAOTWasm.Web',
  'MaterialAOTWasm.Controls',
  'MaterialAOTWasm.Templates',
  'MaterialAOTWasm.Controls.Template',
];
const templates = [
  {
    name: 'mataot',
    short: 'mataot',
    heading: 'Hello from C#.',
  },
  {
    name: 'mataotrazor',
    short: 'mataotrazor',
    heading: 'Hello from .razor.',
  },
  {
    name: 'matcontrols',
    short: 'matcontrols',
    heading: 'Hello from a DLL.',
  },
  {
    name: 'mataotstarter',
    short: 'mataotstarter',
    heading: 'MaterialWasm starter',
  },
  {
    name: 'mataotpwa',
    short: 'mataotpwa',
    heading: 'MaterialWasm PWA.',
    assets: ['./manifest.webmanifest', './service-worker.js'],
  },
];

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
    // Start the child in its own group, so the signal reaches every process it
    // started, such as the helper processes of the browser.
    process.kill(-child.pid, 'SIGTERM');
  } catch {
    try {
      child.kill();
    } catch {
      // The process already ended.
    }
  }
}

function startTemplateServer(projectDir, env) {
  return new Promise((started, failed) => {
    const child = spawn('dotnet', ['run', '-c', 'Debug', '--no-build', '--launch-profile', 'http'], {
      cwd: projectDir,
      env,
      stdio: ['ignore', 'pipe', 'pipe'],
      detached: process.platform !== 'win32',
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
      const match = output.match(/App url:\s*(http:\/\/[^\s]+)/);
      if (match) finish(null, { server: child, url: match[1] });
    };
    const timer = setTimeout(() => {
      stopTree(child);
      finish(new Error('dotnet run did not print an App url: ' + tail(output)));
    }, 90000);

    child.stdout.on('data', read);
    child.stderr.on('data', read);
    child.on('error', (error) => finish(error));
    child.on('exit', (code) => {
      finish(new Error('dotnet run exited with code ' + code + ': ' + tail(output)));
    });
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

  const browserPath = findBrowser();
  if (!browserPath) {
    throw new SetupError('No Chrome, Chromium or Edge found. Pass one with --chrome <path>.');
  }

  const work = mkdtempSync(join(tmpdir(), 'material-templates-'));
  const hive = join(work, 'hive');
  const packagesCache = join(work, 'packages');
  const profile = join(work, 'browser');
  const env = {
    ...process.env,
    NUGET_PACKAGES: packagesCache,
    DOTNET_CLI_TELEMETRY_OPTOUT: '1',
    DOTNET_NOLOGO: '1',
  };

  const servers = [];
  let browser = null;
  let socket = null;
  let send = null;
  let errors = [];
  let evaluate = null;

  try {
    for (const id of ['MaterialAOTWasm.Templates', 'MaterialAOTWasm.Controls.Template']) {
      const installed = dotnet(
        ['new', 'install', packagePaths.get(id), '--debug:custom-hive', hive, '--force'],
        repo,
        env,
        180000,
      );
      if (!installed.ok) {
        throw new SetupError('Could not install ' + id + ' from ' + packagesDir + ':\n' + tail(installed.output));
      }
    }

    mkdirSync(profile, { recursive: true });
    browser = spawn(browserPath, [
      '--headless=new',
      '--remote-debugging-port=0',
      '--user-data-dir=' + profile,
      '--no-first-run',
      '--no-default-browser-check',
      '--disable-gpu',
      '--disable-dev-shm-usage',
      '--disable-extensions',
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
          const text = args.join(' ');
          // The .NET WebAssembly loader reports this progress with console.error
          // while the first module loads; it is not an app error.
          const loading = text === 'still waiting on run dependencies:'
            || text.startsWith('dependency: ')
            || text === '(end of list)';
          if (!loading) errors.push('console.' + data.params.type + ': ' + text);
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

    evaluate = async (expression) => {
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

    for (const template of templates) {
      const projectDir = join(work, template.name);

      const created = dotnet(
        ['new', template.short, '-n', 'MyApp', '-o', projectDir, '--debug:custom-hive', hive],
        work,
        env,
        120000,
      );
      if (!created.ok) {
        check(template.name + ' creates', false, tail(created.output, 8));
        continue;
      }
      const project = readdirSync(projectDir).find((name) => name.endsWith('.csproj'));
      if (!project) {
        check(template.name + ' creates', false, 'no .csproj file in ' + projectDir);
        continue;
      }
      const csproj = join(projectDir, project);
      const nugetConfig = join(projectDir, 'nuget.config');
      if (!existsSync(nugetConfig)) {
        check(template.name + ' includes nuget.config', false, 'the generated project has no nuget.config');
        continue;
      }

      // Add the freshly packed folder as the first source. Package source
      // mapping sends every MaterialAOTWasm package there, so the template
      // cannot restore an older package of the same version from nuget.org.
      // The other packages (the targeting and linker packs that the SDK does
      // not carry) still restore from nuget.org and dotnet-experimental.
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
    <packageSource key="nuget">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>`);
      writeFileSync(nugetConfig, nuget);

      const restored = dotnet(
        ['restore', csproj, '-p:Configuration=Debug', '-nologo', '-v:q'],
        projectDir,
        env,
        300000,
      );
      if (!restored.ok) {
        check(template.name + ' restores', false, tail(restored.output, 12));
        continue;
      }

      const built = dotnet(
        ['build', csproj, '-c', 'Debug', '--no-restore', '-nologo', '-v:q'],
        projectDir,
        env,
        300000,
      );
      if (!built.ok) {
        check(template.name + ' builds', false, tail(built.output, 12));
        continue;
      }
      check(template.name + ' restores and builds', true);

      let server = null;
      try {
        const started = await startTemplateServer(projectDir, env);
        server = started.server;
        servers.push(server);
        check(template.name + ' runs', true, started.url);

        errors = [];
        await send('Page.navigate', { url: started.url });
        const readyExpression = `(() => {
          const app = document.getElementById('app');
          return !!app && app.innerText.includes(${JSON.stringify(template.heading)});
        })()`;
        const rendered = await waitUntil(evaluate, readyExpression, 60000, () => errors.length > 0);
        if (rendered) await pause(2500);

        const shown = await evaluate(`document.getElementById('app')?.innerText || ''`);
        const headingOk = rendered && shown.includes(template.heading);
        check(
          template.name + ' renders',
          headingOk,
          headingOk ? JSON.stringify(template.heading) : 'page did not show ' + JSON.stringify(template.heading),
        );

        if (template.name === 'mataotstarter') {
          const routed = await evaluate(`(() => {
            const links = Array.from(document.querySelectorAll('a.md-button'));
            const dashboard = links.find((el) => el.textContent.trim() === 'Dashboard');
            if (!dashboard) return false;
            dashboard.click();
            return true;
          })()`);
          await pause(300);
          const dashboardShown = routed
            && await evaluate(`document.getElementById('app')?.innerText.includes('Dashboard') || false`);
          const signInClicked = await evaluate(`(() => {
            const links = Array.from(document.querySelectorAll('a.md-button'));
            const signIn = links.find((el) => el.textContent.trim() === 'Sign in');
            if (!signIn) return false;
            signIn.click();
            return true;
          })()`);
          await pause(300);
          const signInShown = signInClicked
            && await evaluate(`!!document.querySelector('.md-signin') && document.getElementById('app')?.innerText.includes('Sign in')`);
          check(
            template.name + ' routes between pages',
            dashboardShown && signInShown,
            JSON.stringify({ dashboardShown, signInShown }),
          );
        }

        if (template.assets) {
          for (const asset of template.assets) {
            const response = await fetch(new URL(asset, started.url));
            const body = response.ok ? await response.text() : '';
            check(
              template.name + ' serves ' + asset,
              response.ok && body.length > 0,
              response.ok ? 'HTTP ' + response.status : 'HTTP ' + response.status,
            );
          }
        }

        const uniqueErrors = [...new Set(errors)];
        check(
          template.name + ' console',
          uniqueErrors.length === 0,
          uniqueErrors.length ? uniqueErrors.length + ' error(s)' : 'no console errors',
        );
        for (const error of uniqueErrors.slice(0, 5)) {
          console.log('       ' + error.replace(/\r?\n/g, '\n       '));
        }
        if (uniqueErrors.length > 5) console.log('       ... and ' + (uniqueErrors.length - 5) + ' more.');
      } finally {
        stopTree(server);
        await pause(500);
      }

      const publishDir = join(projectDir, 'publish');
      const published = dotnet(
        ['publish', csproj, '-c', 'Release', '-o', publishDir, '-nologo', '-v:q', '-nodeReuse:false'],
        projectDir,
        env,
        900000,
      );
      if (!published.ok) {
        check(template.name + ' publishes', false, tail(published.output, 20));
        continue;
      }
      check(template.name + ' publishes', true);

      const assembly = readFileSync(csproj, 'utf8').match(/<AssemblyName>([^<]+)<\/AssemblyName>/)?.[1]
        || project.replace(/\.csproj$/i, '');
      const brotli = [
        assembly + '.wasm.br',
        assembly + '.js.br',
        'material.css.br',
        'index.html.br',
      ];
      const missingBrotli = brotli.filter((name) => {
        const file = join(publishDir, name);
        return !existsSync(file) || statSync(file).size === 0;
      });
      check(
        template.name + ' publish output has brotli files',
        missingBrotli.length === 0,
        missingBrotli.length ? 'missing or empty: ' + missingBrotli.join(', ') : brotli.join(', '),
      );
    }
  } finally {
    // Stop the whole browser tree while the connection is still open, so the
    // browser is certainly alive when taskkill walks its process tree. A
    // helper process that outlives the first browser process holds files in
    // the profile, and then the profile cannot be removed.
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
    for (const server of servers) stopTree(server);
    await removeTree(work);
  }

  const failed = checks.filter((entry) => !entry.ok);
  console.log('');
  console.log(checks.length - failed.length + ' of ' + checks.length + ' checks passed.');
  if (failed.length || checks.length === 0) process.exitCode = 1;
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
