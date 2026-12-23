// Checks the real site in a browser, with no hand work: it counts the buttons,
// clicks one, fills and submits the model form, and reads the console. Every
// fault of the real path so far showed in a browser and nowhere else, so this
// check must be one command and give the same answer every time.
//
//   node MaterialAotRazorSite/check.mjs
//   node MaterialAotRazorSite/check.mjs --url http://127.0.0.1:8139/ --chrome <path>
//
// It needs Node 22 or later, for `fetch` and `WebSocket`, and a browser of its
// own: Chromium, Chrome or Edge. It speaks to that browser over the DevTools
// protocol, so no package is installed. When nothing answers on the URL, it
// starts serve.js on the port the URL names, with out-real as the page.
//
// The checks are the ones a hand pass made: the page paints whole, a click runs
// its handler, the model form shows the values the page holds, the routed
// accounts demo gates, signs in and moves by hash, and the console stays empty.

import { spawn } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { tmpdir } from 'node:os';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));

function flag(name, fallback) {
  const index = process.argv.indexOf('--' + name);
  return index > 0 && process.argv[index + 1] ? process.argv[index + 1] : fallback;
}

const url = flag('url', 'http://127.0.0.1:8139/');
const port = Number(new URL(url).port || 80);
const viewport = { width: 1280, height: 900 };

// The page the site publishes, and the server that sends it.
const pageRoot = resolve(here, 'out-real');
const serveScript = resolve(here, '..', 'MaterialAOTWasm', 'buildTransitive', 'serve.js');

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

async function answers(address) {
  try {
    const response = await fetch(address, { signal: AbortSignal.timeout(1500) });
    return response.ok;
  } catch {
    return false;
  }
}

// Reads a number that the browser writes, waiting for it to appear.
async function waitForFile(file, timeout) {
  const until = Date.now() + timeout;
  while (Date.now() < until) {
    if (existsSync(file)) return readFileSync(file, 'utf8');
    await new Promise((done) => setTimeout(done, 100));
  }
  return null;
}

async function main() {
  if (!existsSync(join(pageRoot, 'index.html'))) {
    console.error('No page in ' + pageRoot + '. Build it first: bash ' + join(here, 'build.sh') + ' --real');
    process.exit(2);
  }

  // The page must answer, or the check says nothing. Starting the server here
  // keeps the check to one command.
  let server = null;
  if (!(await answers(url))) {
    console.log('starting the server on port ' + port);
    server = spawn(process.execPath, [serveScript, '--root', pageRoot, '--port', String(port), '--no-open'], {
      stdio: 'ignore',
    });

    const until = Date.now() + 10000;
    while (Date.now() < until && !(await answers(url))) await new Promise((done) => setTimeout(done, 200));

    if (!(await answers(url))) {
      console.error('The page does not answer at ' + url + '.');
      server.kill();
      process.exit(2);
    }
  }

  const browserPath = findBrowser();
  if (!browserPath) {
    console.error('No Chrome, Chromium or Edge found. Pass one with --chrome <path>.');
    if (server) server.kill();
    process.exit(2);
  }

  // A profile of its own on every run, so nothing a run leaves can change the
  // answer of the next one. Windows holds the files of such a folder after the
  // browser goes, so the system clears it in its own time.
  const profile = mkdtempSync(join(tmpdir(), 'material-check-'));
  const browser = spawn(browserPath, [
    '--headless=new',
    '--remote-debugging-port=0',
    '--user-data-dir=' + profile,
    '--no-first-run',
    '--no-default-browser-check',
    '--disable-gpu',
    '--disable-dev-shm-usage',
    '--window-size=' + viewport.width + ',' + viewport.height,
    'about:blank',
  ], { stdio: 'ignore' });

  let socket = null;
  let send = null;

  try {
    // A port of 0 leaves the choice to the browser, which writes it here.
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
    const consoleLines = [];
    const faults = [];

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
        const text = (data.params.args || []).map((arg) => arg.value ?? arg.description ?? '').join(' ');
        consoleLines.push(data.params.type + ': ' + text);
        if (data.params.type === 'error') faults.push('console.error: ' + text);
        return;
      }

      if (data.method === 'Runtime.exceptionThrown') {
        const details = data.params.exceptionDetails;
        faults.push('exception: ' + (details.exception?.description || details.text));
        return;
      }

      // A page needs no icon, and a browser asks for one anyway. An ahead-of-time
      // build also probes for _framework/dotnet.js to choose the runtime, and a
      // 404 there is expected.
      if (data.method === 'Log.entryAdded' && data.params.entry.level === 'error') {
        const entry = data.params.entry;
        const url = String(entry.url || '');
        const expected = url.endsWith('/favicon.ico')
          || (url.endsWith('/_framework/dotnet.js') && String(entry.text || '').includes('404'));
        if (!expected) faults.push('page error: ' + entry.text + ' ' + url);
      }
    };

    send = (method, params) =>
      new Promise((done, fail) => {
        const id = ++next;
        waiting.set(id, { done, fail });
        socket.send(JSON.stringify({ id, method, params: params || {} }));
      });

    // A result the page answers with, as a value and not an object graph.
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

    // The middle of one element, after the page is scrolled to it. A click must
    // land where the element is, and the page is long.
    const centre = async (expression) => {
      const found = await evaluate(`(() => {
        const el = ${expression};
        if (!el) return false;
        el.scrollIntoView({ block: 'center', inline: 'center', behavior: 'instant' });
        return true;
      })()`);

      if (!found) return null;

      // The page scrolls smoothly unless told otherwise, and a smooth scroll is
      // still moving when it returns. The place is read after it stops.
      await pause(300);

      return evaluate(`(() => {
        const r = (${expression}).getBoundingClientRect();
        return { x: Math.round(r.left + r.width / 2), y: Math.round(r.top + r.height / 2) };
      })()`);
    };

    // A press and a release with the mouse, as a user gives them.
    const click = async (expression) => {
      let point = null;

      // The page may still be moving, and a click must land on the element and
      // not near it, so the point is read again until the element is there.
      for (let attempt = 0; attempt < 5; attempt++) {
        point = await centre(expression);
        if (!point) throw new Error('No element for: ' + expression);

        const ahead = await evaluate(`(() => {
          const el = ${expression};
          const hit = document.elementFromPoint(${point.x}, ${point.y});
          return !!hit && (hit === el || el.contains(hit));
        })()`);

        if (ahead) break;
        point = null;
        await pause(200);
      }

      if (!point) throw new Error('Nothing covers the place of: ' + expression);

      await send('Page.bringToFront');

      await send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: point.x, y: point.y, buttons: 1 });
      await send('Input.dispatchMouseEvent', {
        type: 'mousePressed', x: point.x, y: point.y, button: 'left', buttons: 1, clickCount: 1,
      });
      await send('Input.dispatchMouseEvent', {
        type: 'mouseReleased', x: point.x, y: point.y, button: 'left', buttons: 0, clickCount: 1,
      });
      await pause(300);
    };

    // Real text into a box: it takes the focus, selects what is there, and the
    // browser types. The box sends the input event a keystroke sends.
    const type = async (expression, text) => {
      const focused = await evaluate(`(() => {
        const el = ${expression};
        if (!el) return false;
        el.scrollIntoView({ block: 'center' });
        el.focus();
        el.select();
        return true;
      })()`);

      if (!focused) throw new Error('No box for: ' + expression);
      await send('Input.insertText', { text });
      await pause(200);
    };

    // Waits for a condition in the page, and says whether it came true.
    const waitFor = async (expression, timeout) => {
      const limit = Date.now() + timeout;
      while (Date.now() < limit) {
        if (await evaluate(expression)) return true;
        await pause(200);
      }
      return false;
    };

    const base = new URL(url);
    const pageAt = (path) => new URL(path, base).href;

    // Opens one page of the site and waits until its view is ready.
    const open = async (path, ready, timeout = 30000) => {
      await send('Page.navigate', { url: pageAt(path) });
      if (!(await waitFor(ready, timeout))) throw new Error('The page did not open: ' + path);
    };

    await send('Page.enable');
    await send('Runtime.enable');
    await send('Log.enable');
    // A headless browser keeps its page out of focus, and a page out of focus
    // takes no click. This makes it behave as the page in front does.
    await send('Emulation.setFocusEmulationEnabled', { enabled: true });
    await send('Page.navigate', { url });

    // The page builds its tree from one module, so the count of buttons says
    // when it is whole. The site shows over 500 of them.
    const until = Date.now() + 30000;
    let buttons = 0;
    while (Date.now() < until) {
      buttons = await evaluate("document.querySelectorAll('#app button').length");
      if (buttons >= 500) break;
      await pause(300);
    }

    const text = await evaluate('document.body.innerText.length');
    check('the page paints whole', buttons >= 500, buttons + ' buttons, ' + text + ' characters of text');

    // The number field keeps its value, its label and its two steps in one box.
    // The label floats over the top border when the box holds a value, and both
    // steps sit inside the end of the box, over the input. A cut rule or a
    // missing class moves one of them out, and these checks then fail.
    const layout = await evaluate(`(() => {
      const fields = Array.from(document.querySelectorAll('.md-number'))
        .filter((field) => field.querySelector('input[type=number]'));
      if (!fields.length) return null;

      const within = (ir, r) => r.left >= ir.left - 1 && r.right <= ir.right + 1
        && r.top >= ir.top - 1 && r.bottom <= ir.bottom + 1;

      const outside = [];
      const steps = [];
      let label = null;

      for (const field of fields) {
        const input = field.querySelector('input[type=number]');
        const ir = input.getBoundingClientRect();
        const group = field.querySelector('.md-number__steps');
        const buttons = group ? Array.from(group.querySelectorAll('.md-number__step')) : [];
        steps.push(buttons.length);

        if (!group) outside.push('no steps');
        else {
          if (!within(ir, group.getBoundingClientRect())) outside.push('the steps');
          if (buttons.some((b) => !within(ir, b.getBoundingClientRect()))) outside.push('a step');
        }

        // One field with a value shows the floated label: 12px, on the border.
        const span = input.value !== '' && field.querySelector('.md-field__label');
        if (span && !label) {
          const lr = span.getBoundingClientRect();
          label = {
            name: span.textContent.trim(),
            size: Math.round(parseFloat(getComputedStyle(span).fontSize) * 100) / 100,
            overTop: Math.round(lr.top + lr.height / 2 - ir.top),
          };
        }
      }

      return { label, steps, outside };
    })()`);

    check(
      'the number label floats over its value',
      !!layout?.label && layout.label.size <= 13 && Math.abs(layout.label.overTop) <= 3,
      layout?.label ? JSON.stringify(layout.label) : 'no number field with a value',
    );

    check(
      'both steps sit inside the field box',
      !!layout && layout.outside.length === 0 && layout.steps.every((n) => n >= 2),
      layout ? JSON.stringify({ steps: layout.steps, outside: layout.outside }) : 'no number field',
    );

    // A click runs the handler the page wrote, and the page paints again. The
    // Button card sits in its own doc page, so open that page first.
    await open(
      'components/button',
      "document.querySelector('#control-button.md-doc-page--active') !== null && Array.from(document.querySelectorAll('button')).some(b => b.textContent.trim() === 'Click me' && b.getBoundingClientRect().width > 0)",
    );
    const clickMe = "Array.from(document.querySelectorAll('button')).find(b => b.textContent.trim() === 'Click me' && b.getBoundingClientRect().width > 0)";
    await click(clickMe);
    const clicked = await evaluate(`(() => {
      const b = ${clickMe};
      return b ? b.parentElement.textContent.replace(/\\s+/g, ' ').trim() : '';
    })()`);
    check('a click runs its handler', clicked.includes('The button ran.'), JSON.stringify(clicked.slice(0, 60)));

    // The model form holds a field bound with @bind-Value and a number field
    // bound with @bind-Value. Both must reach the page, and the form must show
    // what the page holds. The form sits on its own doc page.
    const form = "(Array.from(document.querySelectorAll('form')).find(f => f.textContent.includes('Account email') && f.getBoundingClientRect().width > 0))";
    await open('forms', "document.querySelector('#forms.md-doc-page--active') !== null && !!" + form);

    await type(form + ".querySelector('input[type=email]')", 'ada@pearlve.dev');
    await type(form + ".querySelector('input[type=number]')", '25');

    const held = await evaluate(`(() => {
      const f = ${form};
      return f.querySelector('input[type=email]').value + '|' + f.querySelector('input[type=number]').value;
    })()`);
    check('the boxes hold the typed text', held === 'ada@pearlve.dev|25', JSON.stringify(held));

    const beforeSubmit = await evaluate(form + '.parentElement.textContent.replace(/\\s+/g, " ").trim()');
    check('the form starts unsent', beforeSubmit.includes('Nothing sent'), JSON.stringify(beforeSubmit.slice(-40)));

    await click(form + ".querySelector('button[type=submit]')");

    const note = await evaluate(form + '.parentElement.textContent.replace(/\\s+/g, " ").trim()');
    const shown = note.slice(note.indexOf('Sent for'));
    check(
      'the model form shows the bound email and seats',
      note.includes('Sent for ada@pearlve.dev with 25 seats.'),
      JSON.stringify(shown || note.slice(-60)),
    );

    // The routed accounts demo: the layout and its gate hold the page back, a
    // sign-in opens it, and the hash moves between pages without a reload.
    await open('#/accounts', "document.querySelector('#app') !== null && document.querySelector('#app').innerText.includes('Sign in')");

    const gate = await evaluate(`(() => {
      const text = document.querySelector('#app').innerText;
      const header = document.querySelector('#app .md-layout__header');
      const footer = document.querySelector('#app .md-layout__footer');
      return {
        hash: location.hash,
        header: !!header && header.textContent.includes('Accounts'),
        footer: !!footer && footer.textContent.includes('Accounts layout'),
        card: text.includes('Sign in') && text.includes('ada@example.com'),
        hidden: !text.includes('All accounts.'),
      };
    })()`);
    check(
      'the gate shows the sign-in card inside the layout',
      gate.hash === '#/accounts' && gate.header && gate.footer && gate.card && gate.hidden,
      JSON.stringify(gate),
    );

    await type("document.querySelector('#app input[type=email]')", 'ada@example.com');
    await type("document.querySelector('#app input[type=password]')", 'secret');
    await click("document.querySelector('#app .md-signin__submit')");
    const opened = await waitFor("document.querySelector('#app').innerText.includes('All accounts.')", 5000);
    check('the gate opens after sign-in', opened, opened ? 'All accounts.' : 'still closed');

    // A route link sets a hash href, and only the link of the current route is
    // active.
    const routeLinks = () => evaluate(`Array.from(document.querySelectorAll('#app a.md-route-link')).map(a => ({
      text: a.textContent.trim(),
      href: a.getAttribute('href'),
      active: a.classList.contains('md-route-link--active'),
      current: a.getAttribute('aria-current'),
    }))`);

    const listLinks = await routeLinks();
    const listAccounts = listLinks.find((link) => link.text === 'Accounts');
    const listDocs = listLinks.find((link) => link.text === 'Docs');
    check(
      'route links set hash hrefs and mark the active route',
      !!listAccounts && listAccounts.href === '#/accounts' && listAccounts.active && listAccounts.current === 'page'
        && !!listDocs && listDocs.href === '#/' && !listDocs.active && !listDocs.current,
      JSON.stringify(listLinks),
    );

    const open42 = "Array.from(document.querySelectorAll('#app a')).find(a => a.textContent.includes('Open account 42'))";
    await click(open42);
    const at42 = await waitFor(
      "location.hash === '#/accounts/42' && document.querySelector('#app').innerText.includes('Account 42')",
      5000,
    );
    check('a hash link moves to the parameter page', at42, at42 ? 'Account 42' : 'no move');

    const accountLinks = await routeLinks();
    const accountNav = accountLinks.find((link) => link.text === 'Accounts');
    const accountBack = accountLinks.find((link) => link.text === 'All accounts');
    check(
      'the active route link follows the route change',
      !!accountNav && !accountNav.active && !accountNav.current
        && !!accountBack && accountBack.href === '#/accounts' && !accountBack.active,
      JSON.stringify(accountLinks),
    );

    await evaluate('history.back()');
    const backAtList = await waitFor(
      "location.hash === '#/accounts' && document.querySelector('#app').innerText.includes('All accounts.')",
      5000,
    );
    check('back returns to the list page', backAtList, backAtList ? 'All accounts.' : 'no return');

    await click("Array.from(document.querySelectorAll('#app a')).find(a => a.textContent.trim() === 'Sort by name')");
    const sorted = await waitFor(
      "location.hash === '#/accounts?sort=name' && document.querySelector('#app').innerText.includes('Sort: name')",
      5000,
    );
    const sortLinks = await routeLinks();
    const sortNav = sortLinks.find((link) => link.text === 'Accounts');
    check(
      'a query value reaches the page and keeps the route link active',
      sorted && !!sortNav && sortNav.active && sortNav.current === 'page',
      sorted ? 'Sort: name' : 'no query value',
    );

    await click("Array.from(document.querySelectorAll('#app a')).find(a => a.textContent.includes('Open account 42'))");
    const at42Sorted = await waitFor(
      "location.hash === '#/accounts/42?sort=name' && document.querySelector('#app').innerText.includes('Account 42')",
      5000,
    );
    const keptLinks = await routeLinks();
    const keptNav = keptLinks.find((link) => link.text === 'Accounts');
    const keptBack = keptLinks.find((link) => link.text === 'All accounts');
    check(
      'a route link with KeepQuery keeps the query value and clears the active nav link',
      at42Sorted && !!keptNav && !keptNav.active && !keptNav.current
        && !!keptBack && keptBack.href === '#/accounts?sort=name' && !keptBack.active,
      JSON.stringify(keptLinks),
    );

    await click("Array.from(document.querySelectorAll('#app a')).find(a => a.textContent.trim() === 'All accounts')");
    const backSorted = await waitFor(
      "location.hash === '#/accounts?sort=name' && document.querySelector('#app').innerText.includes('Sort: name')",
      5000,
    );
    const backLinks = await routeLinks();
    const backNav = backLinks.find((link) => link.text === 'Accounts');
    check(
      'the route link back keeps the query value and marks its route active',
      backSorted && !!backNav && backNav.active && backNav.current === 'page',
      backSorted ? 'Sort: name' : 'no return with query',
    );

    await evaluate("location.hash = '#/accounts?sort'");
    const bareSort = await waitFor(
      "location.hash === '#/accounts?sort' && document.querySelector('#app').innerText.includes('Sort:') && !document.querySelector('#app').innerText.includes('Sort: name')",
      5000,
    );
    check('a query key with no value gives an empty string', bareSort, bareSort ? 'Sort:' : 'value kept');

    // The demo pages fit in one screen, so a tall spacer lets the window scroll.
    // A new route moves focus to the page heading and scrolls to the top. A
    // query change keeps the page, so focus and scroll stay where they are.
    const scrollTo = (top) => evaluate(`(() => {
      window.scrollTo({ top: ${top}, behavior: 'instant' });
      return Math.round(window.scrollY);
    })()`);
    const scrollState = () => evaluate(`(() => {
      const el = document.activeElement;
      return {
        scrollY: Math.round(window.scrollY),
        tag: el ? el.tagName : null,
        text: el ? el.textContent.trim().slice(0, 40) : '',
        tabindex: el ? el.getAttribute('tabindex') : null,
      };
    })()`);

    await evaluate(`(() => {
      const spacer = document.createElement('div');
      spacer.id = 'check-spacer';
      spacer.style.height = '1600px';
      document.body.appendChild(spacer);
    })()`);

    const listScrolled = await scrollTo(1400);
    await evaluate("location.hash = '#/accounts/42'");
    const movedToAccount = await waitFor(
      "location.hash === '#/accounts/42' && document.querySelector('#app').innerText.includes('Account 42')",
      5000,
    );
    const atTop = await waitFor('Math.round(window.scrollY) === 0', 5000);
    const focused = await scrollState();
    check(
      'a new route focuses the page heading and scrolls to the top',
      listScrolled > 0 && movedToAccount && atTop
        && focused.scrollY === 0 && focused.tag === 'H2'
        && focused.text === 'Account 42' && focused.tabindex === '-1',
      JSON.stringify({ listScrolled, movedToAccount, atTop, focused }),
    );

    const pageScrolled = await scrollTo(1400);
    await evaluate(`(() => {
      const link = Array.from(document.querySelectorAll('#app a')).find(a => a.textContent.trim() === 'All accounts');
      if (link) link.focus({ preventScroll: true });
    })()`);
    const beforeQuery = await scrollState();
    await evaluate("location.hash = '#/accounts/42?sort=name'");
    const queryHash = await waitFor(
      "location.hash === '#/accounts/42?sort=name' && document.querySelector('#app').innerText.includes('Account 42')",
      5000,
    );
    await pause(500);
    const afterQuery = await scrollState();
    check(
      'a query change keeps focus and scroll',
      pageScrolled > 0 && queryHash
        && beforeQuery.tag === 'A' && beforeQuery.text === 'All accounts'
        && afterQuery.scrollY === beforeQuery.scrollY && afterQuery.scrollY > 0
        && afterQuery.tag === 'A' && afterQuery.text === 'All accounts',
      JSON.stringify({ pageScrolled, beforeQuery, afterQuery }),
    );

    await evaluate("document.getElementById('check-spacer')?.remove()");

    const docsLink = "Array.from(document.querySelectorAll('#app a')).find(a => a.textContent.trim() === 'Docs')";
    await click(docsLink);
    const atDocs = await waitFor(
      "location.hash === '#/' && document.querySelectorAll('#app button').length >= 500",
      10000,
    );
    check('the docs page shows at the root hash', atDocs, atDocs ? '#/' : 'no docs page');

    await evaluate("location.hash = '#/nowhere'");
    const missing = await waitFor(
      "document.querySelector('#app').innerText.includes('No page matches this address.')",
      5000,
    );
    check('an unknown hash path shows the fallback', missing, missing ? 'fallback shown' : 'no fallback');

    await evaluate("location.hash = '#/'");
    await waitFor("location.hash === '#/' && document.querySelectorAll('#app button').length >= 500", 5000);
    await evaluate("location.hash = '#layout-section'");
    await pause(500);
    const anchor = await evaluate(`(() => ({
      hash: location.hash,
      site: document.querySelectorAll('#app button').length >= 500,
      missing: document.querySelector('#app').innerText.includes('No page matches this address.'),
    }))()`);
    check(
      'a plain anchor hash keeps the page',
      anchor.hash === '#layout-section' && anchor.site && !anchor.missing,
      JSON.stringify(anchor),
    );

    // A page that threw writes its fault to the page, and a broken script writes
    // to the console. Either one fails the check.
    check('the console is empty', faults.length === 0, faults.join(' | ').slice(0, 300));
    if (consoleLines.length) console.log('console: ' + consoleLines.join('\n         '));
  } finally {
    // A browser that is asked to close puts its profile in order first; one that
    // is killed leaves the folder locked. So it is asked, and then killed.
    if (send) {
      await Promise.race([send('Browser.close').catch(() => {}), pause(3000)]);
      await pause(800);
    }

    if (socket) socket.close();

    // A browser opens more than one process, and the profile stays locked while
    // any of them lives, so the whole tree goes.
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

    await pause(800);

    if (server) server.kill();
  }

  const failed = checks.filter((entry) => !entry.ok);
  console.log('');
  console.log(checks.length - failed.length + ' of ' + checks.length + ' checks passed.');
  if (failed.length) process.exit(1);
}

function pause(ms) {
  return new Promise((done) => setTimeout(done, ms));
}

await main();
