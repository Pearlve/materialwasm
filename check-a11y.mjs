// Checks both built demo sites for keyboard and accessibility faults in a
// browser.
//
//   node check-a11y.mjs
//   node check-a11y.mjs --chrome <path>
//
// It opens MaterialAotRazorSite/out and MaterialAOTSite/out in a headless
// Chrome, Chromium or Edge over the DevTools protocol, with no package. It
// checks:
// - every visible button, link and form field has an accessible name
// - icon-only buttons carry an aria-label
// - the first keyboard Tab stops move in order, every stop has a name, and
//   every stop shows a visible focus indicator
// - the dialog opens with focus inside, keeps Tab inside, and Escape closes it
// - form fields have labels, and invalid fields name a real error element
// - visible tab lists pair tabs and panels with ids and aria-selected
// - visible tree rows publish aria-expanded and toggle it on click
//
// It needs Node 22 or later, for `fetch` and `WebSocket`. Build both sites
// first: bash MaterialAotRazorSite/build.sh and bash MaterialAOTSite/build.sh.

import { spawn } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const repo = dirname(fileURLToPath(import.meta.url));
const serveScript = resolve(repo, 'MaterialAOTWasm', 'buildTransitive', 'serve.js');
const sites = [
  { name: 'Razor', page: 'MaterialAotRazorSite/out', port: 8160 },
  { name: 'C#', page: 'MaterialAOTSite/out', port: 8161 },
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

// A name for an interactive element, close to what a reader hears.
const NAME_FUNCTION = `
  const visible = (el) => {
    const r = el.getBoundingClientRect();
    if (r.width <= 0 || r.height <= 0) return false;
    const style = getComputedStyle(el);
    return style.visibility !== 'hidden' && style.display !== 'none';
  };
  const labelText = (el) => {
    const ids = el.getAttribute('aria-labelledby');
    if (ids) {
      const text = ids.split(/\\s+/).map((id) => document.getElementById(id)?.textContent || '').join(' ').trim();
      if (text) return text;
    }
    const aria = el.getAttribute('aria-label');
    if (aria && aria.trim()) return aria.trim();
    if (el.labels && el.labels.length) {
      const text = Array.from(el.labels).map((label) => label.textContent || '').join(' ').trim();
      if (text) return text;
    }
    const field = el.closest('.md-field, .md-field-wrap, .md-check, .md-switch, .md-radio, .md-upload');
    if (field) {
      const label = field.querySelector('.md-field__label, .md-field-wrap__label, .md-check__label, .md-switch__label, .md-radio__label, .md-upload__label');
      if (label && label.textContent.trim()) return label.textContent.trim();
    }
    if (el.tagName === 'INPUT' && (el.type === 'button' || el.type === 'submit' || el.type === 'reset')) {
      if ((el.value || '').trim()) return el.value.trim();
    }
    const text = (el.textContent || '').trim();
    if (text) return text.replace(/\\s+/g, ' ').slice(0, 80);
    const placeholder = el.getAttribute('placeholder');
    if (placeholder && placeholder.trim()) return placeholder.trim();
    if (el.getAttribute('title')) return el.getAttribute('title').trim();
    return '';
  };
`;

function startBrowser(browserPath, profile) {
  return new Promise(async (started, failed) => {
    try {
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
      started({ browser, socket, send, evaluate });
    } catch (error) {
      failed(error);
    }
  });
}

async function pressKey(send, key, code, virtualKey) {
  await send('Input.dispatchKeyEvent', {
    type: 'keyDown',
    key,
    code,
    windowsVirtualKeyCode: virtualKey,
    nativeVirtualKeyCode: virtualKey,
  });
  await send('Input.dispatchKeyEvent', {
    type: 'keyUp',
    key,
    code,
    windowsVirtualKeyCode: virtualKey,
    nativeVirtualKeyCode: virtualKey,
  });
  await pause(80);
}

async function openRoute(send, base, route, readyExpression) {
  await send('Page.navigate', { url: base + route });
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
  await waitUntil(evaluate, readyExpression || "!!document.querySelector('#app') && document.querySelectorAll('#app *').length > 100", 30000);
  await pause(700);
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

  const profile = mkdtempSync(join(tmpdir(), 'material-a11y-'));
  let browser = null;
  let socket = null;
  let server = null;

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
      const prefix = site.name + ': ';

      await openRoute(send, base, '', "!!document.querySelector('#app') && document.querySelectorAll('#app *').length > 500");

      const names = await evaluate(`(() => {
        ${NAME_FUNCTION}
        const targets = Array.from(document.querySelectorAll('button, a[href], input, select, textarea')).filter(visible);
        const unnamed = targets.filter((el) => !labelText(el)).slice(0, 6).map((el) => ({
          tag: el.tagName.toLowerCase(),
          cls: typeof el.className === 'string' ? el.className.slice(0, 80) : '',
          html: el.outerHTML.slice(0, 140),
        }));
        const iconUnnamed = Array.from(document.querySelectorAll('button')).filter(visible)
          .filter((el) => el.querySelector('.md-icon'))
          .filter((el) => !el.getAttribute('aria-label') && !el.getAttribute('aria-labelledby') && !labelText(el))
          .slice(0, 6).map((el) => el.outerHTML.slice(0, 140));
        return { count: targets.length, unnamed, iconUnnamed: iconUnnamed };
      })()`);
      check(prefix + 'interactive elements have accessible names', names.count > 0 && names.unnamed.length === 0, JSON.stringify(names));
      check(prefix + 'icon-only buttons carry aria-label', names.iconUnnamed.length === 0, JSON.stringify(names.iconUnnamed));

      // Keyboard order and visible focus.
      await evaluate(`(() => {
        const style = document.createElement('style');
        style.textContent = '*{transition:none!important;animation:none!important}';
        document.head.appendChild(style);
        if (document.activeElement) document.activeElement.blur();
      })()`);
      const stops = [];
      for (let i = 0; i < 12; i++) {
        await pressKey(send, 'Tab', 'Tab', 9);
        const stop = await evaluate(`(() => {
          ${NAME_FUNCTION}
          const el = document.activeElement;
          if (!el || el === document.body) return null;
          const style = getComputedStyle(el);
          const parentStyle = el.parentElement ? getComputedStyle(el.parentElement) : null;
          const focusRing = (s) => !!s && ((s.outlineStyle !== 'none' && parseFloat(s.outlineWidth) > 0) || (s.boxShadow && s.boxShadow !== 'none'));
          const r = el.getBoundingClientRect();
          return {
            tag: el.tagName.toLowerCase(),
            cls: typeof el.className === 'string' ? el.className.slice(0, 80) : '',
            name: labelText(el),
            visible: r.width > 0 && r.height > 0,
            focus: focusRing(style) || focusRing(parentStyle),
          };
        })()`);
        if (stop) stops.push(stop);
      }
      const distinct = new Set(stops.map((stop) => stop.tag + '.' + stop.cls + '|' + stop.name));
      const unnamedStops = stops.filter((stop) => !stop.name);
      const noFocus = stops.filter((stop) => !stop.focus);
      check(prefix + 'keyboard Tab moves through named, visible stops', stops.length >= 6 && distinct.size >= 6 && unnamedStops.length === 0 && stops.every((stop) => stop.visible), JSON.stringify({ stops: stops.length, distinct: distinct.size, unnamedStops: unnamedStops.slice(0, 3) }));
      check(prefix + 'keyboard focus shows a visible focus ring', noFocus.length === 0, JSON.stringify(noFocus.slice(0, 3)));

      // Dialog: open, focus trap and Escape return.
      await openRoute(send, base, 'components/dialog', "!!document.querySelector('h1') && /Dialog/i.test(document.querySelector('h1').textContent)");
      const triggerFound = await evaluate(`(() => {
        window.__a11yBeforeDialogs = new Set(document.querySelectorAll('dialog[open]'));
        const button = Array.from(document.querySelectorAll('button')).find((el) => /^open.*dialog$/i.test((el.textContent || '').trim()));
        if (!button) return '';
        window.__a11yDialogTrigger = button;
        button.focus();
        button.click();
        return (button.textContent || '').trim();
      })()`);
      const targetExpression = `(() => {
        const d = Array.from(document.querySelectorAll('dialog[open]'))
          .find((el) => !window.__a11yBeforeDialogs.has(el) && el.getBoundingClientRect().width > 0);
        window.__a11yDialog = d || null;
        return !!d;
      })()`;
      const opened = triggerFound.length > 0 && await waitUntil(evaluate, targetExpression, 4000);
      check(prefix + 'dialog opens from its trigger', opened, triggerFound || 'no Open dialog button');
      if (opened) {
        const inside = await evaluate(`(() => {
          const d = window.__a11yDialog;
          return !!d && d.open && d.contains(document.activeElement);
        })()`);
        check(prefix + 'dialog moves focus inside', inside);

        let trapped = true;
        let lastFocus = null;
        for (let i = 0; i < 8; i++) {
          await pressKey(send, 'Tab', 'Tab', 9);
          const state = await evaluate(`(() => {
            const d = window.__a11yDialog;
            const active = document.activeElement;
            return {
              inside: !!d && d.contains(active),
              active: active ? active.tagName.toLowerCase() + (typeof active.className === 'string' && active.className ? '.' + active.className.split(/\\s+/)[0] : '') : 'none',
              dialogOpen: !!d && d.open,
            };
          })()`);
          if (!state.inside || !state.dialogOpen) {
            trapped = false;
            lastFocus = state;
            break;
          }
        }
        check(prefix + 'dialog keeps Tab focus inside', trapped, trapped ? '' : JSON.stringify(lastFocus));

        await pressKey(send, 'Escape', 'Escape', 27);
        const closed = await waitUntil(
          evaluate,
          "(() => { const d = window.__a11yDialog; return !d || !d.open || d.getBoundingClientRect().width === 0; })()",
          4000,
        );
        check(prefix + 'Escape closes the dialog', closed);
        const returned = await evaluate(`(() => {
          const d = window.__a11yDialog;
          if (d && d.open && d.getBoundingClientRect().width > 0) return { ok: false, active: 'dialog still open' };
          const active = document.activeElement;
          const trigger = window.__a11yDialogTrigger;
          const ok = !!active && !!trigger && (active === trigger || trigger.contains(active));
          return {
            ok,
            active: active ? active.tagName.toLowerCase() + (typeof active.className === 'string' && active.className ? '.' + active.className.split(/\\s+/)[0] : '') : 'none',
          };
        })()`);
        check(prefix + 'focus returns to the trigger after Escape', returned.ok, JSON.stringify(returned));
      }

      // Forms: labels and error ARIA after an invalid submit.
      await openRoute(send, base, 'forms', "!!document.querySelector('#forms') && document.querySelectorAll('#forms input, #forms select, #forms textarea').length > 0");
      const fieldState = await evaluate(`(() => {
        ${NAME_FUNCTION}
        const fields = Array.from(document.querySelectorAll('input, select, textarea')).filter(visible)
          .filter((el) => !['button', 'submit', 'reset', 'hidden'].includes(el.type || ''));
        const unnamed = fields.filter((el) => !labelText(el)).slice(0, 6).map((el) => ({
          tag: el.tagName.toLowerCase(), type: el.type || '', cls: typeof el.className === 'string' ? el.className.slice(0, 80) : '',
        }));
        const submit = Array.from(document.querySelectorAll('button[type=submit], input[type=submit]')).filter(visible)
          .find((el) => /create account|send request|submit/i.test((el.textContent || el.value || '').trim()));
        const form = submit ? submit.closest('form') : null;
        if (form) form.noValidate = true;
        if (submit) submit.click();
        return {
          fields: fields.length,
          unnamed,
          submit: submit ? (submit.textContent || submit.value || '').trim() : '',
          buttonType: submit ? (submit.getAttribute('type') || '') : '',
          inForm: !!form,
        };
      })()`);
      await pause(500);
      const errors = await evaluate(`(() => {
        const visible = (el) => { const r = el.getBoundingClientRect(); return r.width > 0 && r.height > 0; };
        const invalid = Array.from(document.querySelectorAll('[aria-invalid="true"]')).filter(visible);
        const bad = [];
        for (const el of invalid) {
          const ids = (el.getAttribute('aria-describedby') || '').split(/\\s+/).filter(Boolean);
          const text = ids.map((id) => document.getElementById(id)?.textContent || '').join(' ').trim();
          if (!ids.length || !text) bad.push({ tag: el.tagName.toLowerCase(), describedby: ids.join(' '), text });
        }
        const live = invalid.filter((el) => (el.getAttribute('aria-describedby') || '').split(/\\s+/).some((id) => {
          const target = document.getElementById(id);
          return target && target.getAttribute('aria-live') === 'polite';
        })).length;
        const visibleErrors = Array.from(document.querySelectorAll('.md-field__support--error, .md-field-wrap--error, .md-error')).filter(visible).length;
        return { invalid: invalid.length, bad, live, visibleErrors };
      })()`);
      check(prefix + 'form fields have accessible labels', fieldState.fields > 0 && fieldState.unnamed.length === 0, JSON.stringify(fieldState));
      check(prefix + 'invalid fields point at a live error message', errors.invalid > 0 && errors.bad.length === 0 && errors.live === errors.invalid, JSON.stringify(errors));

      // Tabs: ids and selected state of the library Tabs control.
      await openRoute(send, base, 'components/tabs', "!!document.querySelector('.md-doc-page--active h1') && /Tabs/i.test(document.querySelector('.md-doc-page--active h1').textContent) && document.querySelectorAll('.md-tabs .md-tab').length > 0");
      const tabs = await evaluate(`(() => {
        const visible = (el) => { const r = el.getBoundingClientRect(); return r.width > 0 && r.height > 0; };
        const tabList = Array.from(document.querySelectorAll('.md-tabs .md-tabs__bar[role=tablist]')).filter(visible);
        const bad = [];
        let count = 0;
        for (const list of tabList) {
          for (const tab of Array.from(list.querySelectorAll('.md-tab[role=tab]')).filter(visible)) {
            count++;
            const selected = tab.getAttribute('aria-selected');
            const controls = tab.getAttribute('aria-controls');
            const panel = controls ? document.getElementById(controls) : null;
            const panelOk = !!panel && (panel.getAttribute('role') === 'tabpanel' || panel.classList.contains('md-tab-panel'));
            const labelled = !!panel && panel.getAttribute('aria-labelledby') === tab.id;
            if (!tab.id || (selected !== 'true' && selected !== 'false') || !panelOk || !labelled) {
              bad.push({ id: tab.id, selected, controls, panelOk, labelled, text: (tab.textContent || '').trim().slice(0, 30) });
            }
          }
        }
        return { lists: tabList.length, count, bad: bad.slice(0, 6) };
      })()`);
      check(prefix + 'tabs and tabpanels have linked ids and selected state', tabs.lists > 0 && tabs.count > 0 && tabs.bad.length === 0, JSON.stringify(tabs));

      // Tree: aria-expanded state.
      await openRoute(send, base, 'components/tree-view', "!!document.querySelector('.md-doc-page--active h1') && /Tree/i.test(document.querySelector('.md-doc-page--active h1').textContent) && document.querySelectorAll('[role=tree] .md-tree__row').length > 0");
      const tree = await evaluate(`(() => {
        const visible = (el) => { const r = el.getBoundingClientRect(); return r.width > 0 && r.height > 0; };
        const trees = Array.from(document.querySelectorAll('[role=tree]')).filter(visible);
        const rows = Array.from(document.querySelectorAll('[role=tree] .md-tree__row')).filter(visible);
        const bad = rows.filter((row) => !['true', 'false'].includes(row.getAttribute('aria-expanded')));
        const expandable = rows.find((row) => row.getAttribute('aria-expanded') === 'true') || rows.find((row) => row.getAttribute('aria-expanded') === 'false');
        let toggled = false;
        if (expandable) {
          const before = expandable.getAttribute('aria-expanded');
          expandable.click();
          toggled = expandable.getAttribute('aria-expanded') !== before;
        }
        return { trees: trees.length, rows: rows.length, bad: bad.length, toggled };
      })()`);
      check(prefix + 'tree rows publish and toggle aria-expanded', tree.trees > 0 && tree.rows > 0 && tree.bad === 0 && tree.toggled, JSON.stringify(tree));

      server.kill();
      server = null;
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

  const failed = checks.filter((entry) => !entry.ok);
  console.log('');
  console.log(checks.length - failed.length + ' of ' + checks.length + ' checks passed.');
  if (failed.length || checks.length === 0) process.exit(1);
}

await main();
