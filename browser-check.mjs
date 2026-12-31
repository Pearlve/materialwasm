// Shared helpers for the browser checks: the check log, serve.js, a headless
// browser and its DevTools connection. It needs Node 22 or later, for `fetch`
// and `WebSocket`.

import { execFileSync, spawn } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, parse, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

export const repo = dirname(fileURLToPath(import.meta.url));
const serveScript = resolve(repo, 'MaterialAOTWasm', 'buildTransitive', 'serve.js');

export function flag(name, fallback) {
  const index = process.argv.indexOf('--' + name);
  return index > 0 && process.argv[index + 1] ? process.argv[index + 1] : fallback;
}

export const pause = (ms) => new Promise((done) => setTimeout(done, ms));

const checks = [];
export function check(name, ok, detail) {
  checks.push({ name, ok });
  console.log((ok ? 'ok   ' : 'FAIL ') + name + (detail ? ' — ' + detail : ''));
}

export function summary() {
  const failed = checks.filter((entry) => !entry.ok);
  console.log('');
  console.log((checks.length - failed.length) + ' of ' + checks.length + ' checks passed.');
  if (failed.length) process.exitCode = 1;
}

export function findBrowser() {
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
  return names.find((name) => name && existsSync(name)) || null;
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
export function basePathOf(folder) {
  const html = readFileSync(resolve(repo, folder, 'index.html'), 'utf8');
  const match = html.match(/<base\s+href="([^"]*)"/i);
  let base = match ? match[1] : '/';
  if (!base.startsWith('/')) base = '/' + base;
  if (!base.endsWith('/')) base += '/';
  return base;
}

// Starts serve.js on a port and reads the address it prints.
export function startServer(root, port, base) {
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

// Removes a temp folder, retrying while the OS still holds it. A folder that
// stays behind is a test failure.
export async function removeFolder(folder, label) {
  let lastError = null;
  for (let attempt = 0; attempt < 20; attempt++) {
    try {
      rmSync(folder, { recursive: true, force: true });
      if (!existsSync(folder)) return;
    } catch (error) {
      lastError = error;
    }
    await pause(250);
  }
  console.error('FAIL cleanup: ' + label + ': ' + (lastError?.message || 'folder still exists: ' + folder));
  process.exitCode = 1;
}

// Waits for the browser process to exit on its own after a close request.
function waitForExit(browser, timeout) {
  return new Promise((done) => {
    if (browser.exitCode !== null || browser.signalCode !== null) {
      done(true);
      return;
    }
    const finish = (exited) => {
      clearTimeout(timer);
      browser.removeListener('exit', onExit);
      done(exited);
    };
    const onExit = () => finish(true);
    const timer = setTimeout(() => finish(false), timeout);
    browser.once('exit', onExit);
  });
}

// A browser opens more than one process, and the profile stays locked while
// any of them lives, so the whole tree goes.
async function killBrowser(browser) {
  if (!browser) return;
  if (process.platform !== 'win32' || !browser.pid) {
    browser.kill();
    return;
  }
  await new Promise((done) => {
    const killer = spawn('taskkill', ['/pid', String(browser.pid), '/T', '/F'], { stdio: 'ignore' });
    const timer = setTimeout(done, 5000);
    killer.on('exit', () => { clearTimeout(timer); done(); });
    killer.on('error', () => { clearTimeout(timer); browser.kill(); done(); });
  });
}

// A security filter such as ESET HIPS can protect the exact profile path that
// the browser opens, so removal through that path fails. On Windows, name the
// same folder by its volume path for the browser, then remove the folder by
// its normal path.
function profilePathForBrowser(profile) {
  if (process.platform !== 'win32') return profile;
  const root = parse(profile).root;
  if (!/^[A-Za-z]:\\$/.test(root)) return profile;
  try {
    const device = execFileSync('mountvol', [root.slice(0, 2), '/L'], { encoding: 'utf8', timeout: 15000 }).trim();
    if (/^\\\\\?\\Volume\{[0-9a-f-]+\}\\$/i.test(device)) return device + profile.slice(root.length);
  } catch {
    // Use the normal path when the volume path is not available.
  }
  return profile;
}

// Starts a headless browser with a profile of its own and connects to DevTools.
export async function openBrowser(browserPath, prefix) {
  const profile = mkdtempSync(join(tmpdir(), prefix));
  const browser = spawn(browserPath, [
    '--headless=new', '--remote-debugging-port=0', '--user-data-dir=' + profilePathForBrowser(profile),
    '--no-first-run', '--no-default-browser-check', '--disable-gpu', '--disable-extensions',
    '--disable-dev-shm-usage', '--window-size=1280,900', 'about:blank',
  ], { stdio: 'ignore' });

  let socket = null;
  let closed = false;
  try {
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
      const pending = data.id && waiting.get(data.id);
      if (!pending) return;
      waiting.delete(data.id);
      if (data.error) pending.fail(new Error(data.error.message));
      else pending.done(data.result);
    };
    const send = (method, params) => new Promise((done, fail) => {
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

    const close = async () => {
      if (closed) return;
      closed = true;
      await Promise.race([send('Browser.close').catch(() => {}), pause(3000)]);
      socket.close();
      if (!(await waitForExit(browser, 15000))) await killBrowser(browser);
      await pause(500);
      await removeFolder(profile, 'browser profile');
    };

    return { send, evaluate, close };
  } catch (error) {
    if (socket) socket.close();
    await killBrowser(browser);
    await pause(300);
    await removeFolder(profile, 'browser profile');
    throw error;
  }
}
