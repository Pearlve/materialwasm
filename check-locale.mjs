// Checks the localized DataGrid row details, grouped rows and scheduler editor
// on both built demo sites in a browser, including live locale changes.
//
// It opens the data page of the Razor site and the C# site and checks that:
// - DataGrid row details start folded with English aria labels, open with the
//   right values and update their labels after a live locale change
// - grouped rows show localized group labels, counts, summary labels and
//   digits, and keep the collapsed state through a live locale change
// - the scheduler editor opens for a new event and for an existing event,
//   reports the localized validation error, and repaints its title, fields,
//   placeholders, buttons and error when the locale changes while it is open
//
//   node check-locale.mjs
//   node check-locale.mjs --chrome <path>
//
// It needs Node 22 or later, for `fetch` and `WebSocket`, and a browser of its
// own: Chromium, Chrome or Edge. It speaks to that browser over the DevTools
// protocol, so no package is installed. It serves the repository folder with
// serve.js and opens the built pages:
//   MaterialAotRazorSite/out/ and MaterialAOTSite/out/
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
  { name: 'Razor', page: 'MaterialAotRazorSite/out', port: 8153 },
  { name: 'C#', page: 'MaterialAOTSite/out', port: 8154 },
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

// The path prefix of the built page, from its <base href>, such as /materialwasm/.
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

// The state of the DataGrid row details demo.
const detailsScript = `(() => {
  const wrap = document.querySelector('#data [data-demo="details-grid"]');
  if (!wrap) return null;
  const header = wrap.querySelector('thead th.md-table__expand-cell');
  const buttons = Array.from(wrap.querySelectorAll('tbody button.md-table__expand'));
  const detailsRows = Array.from(wrap.querySelectorAll('tbody tr.md-table__details'))
    .filter((row) => !row.hasAttribute('hidden') && row.getBoundingClientRect().height > 0);
  return {
    headerLabel: header ? header.getAttribute('aria-label') : '',
    buttonLabels: buttons.map((button) => button.getAttribute('aria-label')),
    expanded: buttons.map((button) => button.getAttribute('aria-expanded')),
    openCount: buttons.filter((button) => button.getAttribute('aria-expanded') === 'true').length,
    detailCount: detailsRows.length,
    detailTexts: detailsRows.map((row) => row.textContent.trim()),
  };
})()`;

// Clicks the chevron of the first row in the DataGrid row details demo.
const detailsToggleScript = `(() => {
  const wrap = document.querySelector('#data [data-demo="details-grid"]');
  const button = wrap ? wrap.querySelector('tbody button.md-table__expand') : null;
  if (!button) return false;
  button.click();
  return true;
})()`;

// The state of the grouped rows demo: labels, counts, summaries and hidden rows.
const groupedScript = `(() => {
  const wrap = document.querySelector('#data [data-demo="grouped-grid"]');
  if (!wrap) return null;
  const rows = Array.from(wrap.querySelectorAll('tbody tr'));
  const visible = (el) => !!el && !el.hasAttribute('hidden') && el.getBoundingClientRect().height > 0;
  const groups = rows.filter((row) => row.classList.contains('md-table__group'));
  const summaries = rows.filter((row) => row.classList.contains('md-table__summary'));
  const data = rows.filter((row) => !row.classList.contains('md-table__group') && !row.classList.contains('md-table__summary'));
  const buttons = groups.map((row) => row.querySelector('.md-table__group-toggle'));
  return {
    toggleLabels: buttons.map((button) => (button ? button.getAttribute('aria-label') : '')),
    groupLabels: groups.map((row) => (row.querySelector('.md-table__group-label') || {}).textContent || ''),
    groupCounts: groups.map((row) => (row.querySelector('.md-table__group-count') || {}).textContent || ''),
    summaryTexts: summaries.map((row) => Array.from(row.querySelectorAll('td')).map((cell) => cell.textContent.trim()).filter(Boolean).join('|')),
    dataRows: data.length,
    visibleDataRows: data.filter(visible).length,
    hiddenDataRows: data.filter((row) => row.hasAttribute('hidden')).length,
    hiddenSummaries: summaries.filter((row) => row.hasAttribute('hidden')).length,
    expanded: buttons[0] ? buttons[0].getAttribute('aria-expanded') : '',
  };
})()`;

// Clicks the first group header of the grouped grid.
const groupToggleScript = `(() => {
  const wrap = document.querySelector('#data [data-demo="grouped-grid"]');
  const button = wrap ? wrap.querySelector('.md-table__group-toggle') : null;
  if (!button) return false;
  button.click();
  return true;
})()`;

// Gives the active doc page and the state of its scheduler editor.
const schedulerScript = `(() => {
  const page = document.querySelector('.md-doc-page--active');
  if (!page) return null;
  const root = page.querySelector('.md-scheduler');
  if (!root) return null;
  const dialog = root.querySelector('.md-scheduler__dialog');
  const labels = dialog ? Array.from(dialog.querySelectorAll('.md-scheduler__label')).map((el) => el.textContent.trim()) : [];
  const inputs = dialog ? Array.from(dialog.querySelectorAll('.md-scheduler__input')) : [];
  const error = dialog ? dialog.querySelector('.md-scheduler__error') : null;
  const actions = root.querySelectorAll('.md-scheduler__actions button');
  const newButton = actions[1];
  return {
    page: page.id,
    month: ((root.querySelector('.md-scheduler__title') || {}).textContent || '').trim(),
    newLabel: newButton ? newButton.textContent.trim() : '',
    dialogOpen: !!dialog,
    title: dialog ? ((dialog.querySelector('.md-dialog__title') || {}).textContent || '').trim() : '',
    ariaLabel: dialog ? dialog.getAttribute('aria-label') : '',
    labels,
    placeholders: inputs.map((el) => el.getAttribute('placeholder') || ''),
    buttons: dialog ? Array.from(dialog.querySelectorAll('.md-button__label')).map((el) => el.textContent.trim()) : [],
    error: error ? error.textContent.trim() : '',
    errorVisible: !!error && !error.hasAttribute('hidden') && error.getBoundingClientRect().height > 0,
  };
})()`;

// Clicks the New event action in the active scheduler.
const schedulerOpenNewScript = `(() => {
  const page = document.querySelector('.md-doc-page--active');
  const root = page ? page.querySelector('.md-scheduler') : null;
  const button = root ? root.querySelectorAll('.md-scheduler__actions button')[1] : null;
  if (!button) return false;
  button.click();
  return true;
})()`;

// Clicks the filled save button in the scheduler editor dialog.
const schedulerSaveScript = `(() => {
  const page = document.querySelector('.md-doc-page--active');
  const root = page ? page.querySelector('.md-scheduler') : null;
  const button = root ? root.querySelector('.md-scheduler__dialog .md-dialog__actions .md-button--filled') : null;
  if (!button) return false;
  button.click();
  return true;
})()`;

// Clicks the text cancel button in the scheduler editor dialog.
const schedulerCancelScript = `(() => {
  const page = document.querySelector('.md-doc-page--active');
  const root = page ? page.querySelector('.md-scheduler') : null;
  const button = root ? root.querySelector('.md-scheduler__dialog .md-dialog__actions .md-button--text') : null;
  if (!button) return false;
  button.click();
  return true;
})()`;

// Opens the first event in the agenda of the active scheduler.
const schedulerOpenEditScript = `(() => {
  const page = document.querySelector('.md-doc-page--active');
  const root = page ? page.querySelector('.md-scheduler') : null;
  const button = root ? root.querySelector('.md-scheduler__agenda-item') : null;
  if (!button) return false;
  button.click();
  return true;
})()`;

// Clicks the site's own locale button in the theming section. The section can
// be off screen while the locale changes live on the current page.
function localeClickScript(label) {
  return `(() => {
    const section = document.querySelector('#theming');
    if (!section) return false;
    const button = Array.from(section.querySelectorAll('button'))
      .find((el) => el.textContent.trim() === ${JSON.stringify(label)});
    if (!button) return false;
    button.click();
    return true;
  })()`;
}

// Clicks an app drawer link, so the site router changes the page without a reload.
function spaLinkClickScript(href) {
  return `(() => {
    const link = Array.from(document.querySelectorAll('a.md-nav-item'))
      .find((el) => el.getAttribute('href') === ${JSON.stringify(href)});
    if (!link) return false;
    link.click();
    return true;
  })()`;
}

const localeStateScript = `(() => ({
  lang: document.documentElement.getAttribute('lang') || '',
  dir: document.documentElement.getAttribute('dir') || '',
}))()`;

const detailsLabelsOk = (state, header, show, hide) => !!state
  && state.headerLabel === header
  && state.buttonLabels.every((label, index) =>
    label === (state.expanded[index] === 'true' ? hide : show));

const schedulerEditorOk = (state, expected) => !!state
  && state.dialogOpen === true
  && state.title === expected.title
  && state.ariaLabel === expected.title
  && state.labels.join('|') === expected.labels.join('|')
  && state.placeholders.join('|') === expected.placeholders.join('|')
  && state.buttons.join('|') === expected.buttons.join('|');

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

  const profile = mkdtempSync(join(tmpdir(), 'material-locale-'));
  let server = null;
  let browser = null;
  let socket = null;
  let send = null;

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

    // A headless page starts out of focus, so a focus call fires no event until
    // the page thinks it has the focus.
    await send('Emulation.setFocusEmulationEnabled', { enabled: true });

    for (const site of sites) {
      const basePath = basePathOf(site);
      const started = await startServer(site.page, site.port, basePath);
      server = started.server;
      const base = started.base + basePath.slice(1);
      const prefix = site.name + ': ';
      const localeLabel = (code) => {
        if (site.name === 'Razor') {
          if (code === 'en-US') return 'English (US)';
          if (code === 'de-DE') return 'Deutsch';
          if (code === 'ar-EG') return 'العربية';
        }
        return code;
      };

      await send('Page.navigate', { url: base + 'data/' });
      const ready = await waitUntil(
        evaluate,
        "!!document.querySelector('#data.md-doc-page--active [data-demo=\"details-grid\"]')"
          + " && !!document.querySelector('#data.md-doc-page--active [data-demo=\"grouped-grid\"]')",
        30000,
      );
      check(prefix + 'data page shows the row details and grouped grids', ready);
      if (!ready) {
        server.kill();
        server = null;
        continue;
      }

      const localesReady = await waitUntil(
        evaluate,
        `(() => {
          const section = document.querySelector('#theming');
          return !!section && Array.from(section.querySelectorAll('button'))
            .some((el) => el.textContent.trim() === ${JSON.stringify(localeLabel('de-DE'))});
        })()`,
        10000,
      );
      check(prefix + 'theming section offers the locale controls', localesReady);

      // Row details in English.
      const detailsInitial = await evaluate(detailsScript);
      check(
        prefix + 'DataGrid row details start folded in English',
        !!detailsInitial
          && detailsInitial.headerLabel === 'Row details'
          && detailsInitial.buttonLabels.join('|') === 'Show row details|Show row details'
          && detailsInitial.expanded.join('|') === 'false|false'
          && detailsInitial.detailCount === 0,
        JSON.stringify(detailsInitial),
      );

      const detailsOpened = await evaluate(detailsToggleScript) && await waitUntil(
        evaluate,
        `(() => {
          const state = ${detailsScript};
          return !!state && state.openCount === 1 && state.detailCount === 1
            && state.expanded[0] === 'true' && state.buttonLabels[0] === 'Hide row details'
            && state.detailTexts[0].includes('eu-west-1') && state.detailTexts[0].includes('Healthy');
        })()`,
        5000,
      );
      check(
        prefix + 'a row chevron opens the detail row with its values',
        detailsOpened,
        JSON.stringify(await evaluate(detailsScript)),
      );

      const detailsClosed = await evaluate(detailsToggleScript) && await waitUntil(
        evaluate,
        `(() => {
          const state = ${detailsScript};
          return !!state && state.openCount === 0 && state.detailCount === 0
            && state.expanded[0] === 'false' && state.buttonLabels[0] === 'Show row details';
        })()`,
        5000,
      );
      check(
        prefix + 'a second click closes the detail row and restores its label',
        detailsClosed,
        JSON.stringify(await evaluate(detailsScript)),
      );

      // Open the detail row and leave it open for the live locale change.
      await evaluate(detailsToggleScript);
      await waitUntil(evaluate, `(() => { const s = ${detailsScript}; return !!s && s.openCount === 1; })()`, 5000);

      // Grouped rows in English.
      const groupedInitial = await evaluate(groupedScript);
      check(
        prefix + 'grouped rows start open with English group and summary labels',
        !!groupedInitial
          && groupedInitial.groupLabels.join('|') === 'eu-west-1|us-east-1|ap-south-1'
          && groupedInitial.groupCounts.join('|') === '2|2|1'
          && groupedInitial.toggleLabels.join('|') === 'Collapse group eu-west-1|Collapse group us-east-1|Collapse group ap-south-1'
          && groupedInitial.summaryTexts.join('/') === 'Sum: 200|Sum: 3/Sum: 200|Sum: 3/Sum: 90|Sum: 1'
          && groupedInitial.expanded === 'true'
          && groupedInitial.visibleDataRows === 5
          && groupedInitial.hiddenDataRows === 0,
        JSON.stringify(groupedInitial),
      );

      const groupCollapsed = await evaluate(groupToggleScript) && await waitUntil(
        evaluate,
        `(() => {
          const state = ${groupedScript};
          return !!state && state.expanded === 'false' && state.hiddenDataRows === 2 && state.hiddenSummaries === 1
            && state.toggleLabels[0] === 'Expand group eu-west-1';
        })()`,
        5000,
      );
      check(
        prefix + 'a group header click folds its rows and summary',
        groupCollapsed,
        JSON.stringify(await evaluate(groupedScript)),
      );

      // Live locale change to German.
      const germanClicked = await evaluate(localeClickScript(localeLabel('de-DE')));
      const germanReady = germanClicked && await waitUntil(
        evaluate,
        `(() => {
          const details = ${detailsScript};
          const grouped = ${groupedScript};
          return !!details && details.headerLabel === 'Zeilendetails'
            && !!grouped && grouped.toggleLabels[0] === 'Gruppe eu-west-1 ausklappen';
        })()`,
        5000,
      );
      const detailsGerman = await evaluate(detailsScript);
      check(
        prefix + 'row details repaint in German on a live locale change',
        germanReady
          && detailsLabelsOk(detailsGerman, 'Zeilendetails', 'Zeilendetails anzeigen', 'Zeilendetails ausblenden'),
        JSON.stringify(detailsGerman),
      );

      const groupedGerman = await evaluate(groupedScript);
      check(
        prefix + 'group labels, summaries and folded state repaint in German',
        !!groupedGerman
          && groupedGerman.groupLabels.join('|') === 'eu-west-1|us-east-1|ap-south-1'
          && groupedGerman.groupCounts.join('|') === '2|2|1'
          && groupedGerman.toggleLabels.join('|') === 'Gruppe eu-west-1 ausklappen|Gruppe us-east-1 einklappen|Gruppe ap-south-1 einklappen'
          && groupedGerman.summaryTexts.join('/') === 'Summe: 200|Summe: 3/Summe: 200|Summe: 3/Summe: 90|Summe: 1'
          && groupedGerman.expanded === 'false'
          && groupedGerman.hiddenDataRows === 2
          && groupedGerman.hiddenSummaries === 1
          && groupedGerman.visibleDataRows === 3,
        JSON.stringify(groupedGerman),
      );

      // Open the detail row in German and read the German hide label.
      if (detailsGerman && detailsGerman.expanded[0] === 'true') {
        await evaluate(detailsToggleScript);
        await waitUntil(evaluate, `(() => { const s = ${detailsScript}; return !!s && s.expanded[0] === 'false'; })()`, 5000);
      }
      const germanOpened = await evaluate(detailsToggleScript) && await waitUntil(
        evaluate,
        `(() => {
          const state = ${detailsScript};
          return !!state && state.openCount === 1 && state.detailCount === 1
            && state.buttonLabels[0] === 'Zeilendetails ausblenden'
            && state.detailTexts[0].includes('eu-west-1') && state.detailTexts[0].includes('Healthy');
        })()`,
        5000,
      );
      check(
        prefix + 'a row chevron opens the detail row in German',
        germanOpened,
        JSON.stringify(await evaluate(detailsScript)),
      );

      // Fold the first group again so Arabic checks the expand label.
      const germanGroupExpanded = groupedGerman && groupedGerman.expanded === 'false'
        && await evaluate(groupToggleScript) && await waitUntil(
          evaluate,
          `(() => {
            const state = ${groupedScript};
            return !!state && state.expanded === 'true' && state.toggleLabels[0] === 'Gruppe eu-west-1 einklappen';
          })()`,
          5000,
        );
      check(
        prefix + 'a group header opens in German and updates its label',
        germanGroupExpanded,
        JSON.stringify(await evaluate(groupedScript)),
      );
      if (germanGroupExpanded) {
        await evaluate(groupToggleScript);
        await waitUntil(evaluate, `(() => { const s = ${groupedScript}; return !!s && s.expanded === 'false'; })()`, 5000);
      }

      // Live locale change to Arabic, with right-to-left layout and digits.
      const arabicClicked = await evaluate(localeClickScript(localeLabel('ar-EG')));
      const arabicReady = arabicClicked && await waitUntil(
        evaluate,
        `(() => {
          const details = ${detailsScript};
          const grouped = ${groupedScript};
          return !!details && details.headerLabel === 'تفاصيل الصف'
            && !!grouped && grouped.toggleLabels[0].startsWith('توسيع المجموعة');
        })()`,
        5000,
      );
      const localeArabic = await evaluate(localeStateScript);
      check(
        prefix + 'Arabic locale switches the page to right-to-left',
        arabicReady && localeArabic.lang === 'ar-EG' && localeArabic.dir === 'rtl',
        JSON.stringify(localeArabic),
      );

      const detailsArabic = await evaluate(detailsScript);
      check(
        prefix + 'row details repaint in Arabic with Arabic labels',
        arabicReady
          && detailsLabelsOk(detailsArabic, 'تفاصيل الصف', 'إظهار تفاصيل الصف', 'إخفاء تفاصيل الصف'),
        JSON.stringify(detailsArabic),
      );

      const groupedArabic = await evaluate(groupedScript);
      check(
        prefix + 'group labels, summaries, counts and folded state repaint in Arabic',
        !!groupedArabic
          && groupedArabic.groupLabels.join('|') === 'eu-west-1|us-east-1|ap-south-1'
          && groupedArabic.groupCounts.join('|') === '٢|٢|١'
          && groupedArabic.toggleLabels.join('|') === 'توسيع المجموعة eu-west-1|طي المجموعة us-east-1|طي المجموعة ap-south-1'
          && groupedArabic.summaryTexts.join('/') === 'المجموع: ٢٠٠|المجموع: ٣/المجموع: ٢٠٠|المجموع: ٣/المجموع: ٩٠|المجموع: ١'
          && groupedArabic.expanded === 'false'
          && groupedArabic.hiddenDataRows === 2
          && groupedArabic.hiddenSummaries === 1
          && groupedArabic.visibleDataRows === 3,
        JSON.stringify(groupedArabic),
      );

      // Restore English through the same live control before opening the scheduler.
      const englishClicked = await evaluate(localeClickScript(localeLabel('en-US')));
      const englishReady = englishClicked && await waitUntil(
        evaluate,
        `(() => {
          const details = ${detailsScript};
          const grouped = ${groupedScript};
          return !!details && details.headerLabel === 'Row details'
            && !!grouped && grouped.toggleLabels[0] === 'Expand group eu-west-1';
        })()`,
        5000,
      );
      check(prefix + 'English locale restores the English labels live', englishReady);

      // Move to the scheduler control page without reloading the page.
      await evaluate("window.__localeProbe = 'kept'");
      const pageClicked = await evaluate(spaLinkClickScript('components/calendar-scheduler'));
      const schedulerReady = pageClicked && await waitUntil(
        evaluate,
        `(() => {
          const page = document.querySelector('#control-calendar-scheduler.md-doc-page--active');
          return !!page && !!page.querySelector('.md-scheduler .md-scheduler__actions button');
        })()`,
        10000,
      );
      const probe = await evaluate("window.__localeProbe || ''");
      check(prefix + 'the calendar scheduler page opens with the scheduler editor', schedulerReady && probe === 'kept');
      if (!schedulerReady) {
        server.kill();
        server = null;
        continue;
      }

      const schedulerEnglish = await evaluate(schedulerScript);
      check(
        prefix + 'scheduler editor starts in English',
        !!schedulerEnglish
          && schedulerEnglish.month === 'December 2026'
          && schedulerEnglish.newLabel === 'New event'
          && schedulerEnglish.dialogOpen === false,
        JSON.stringify(schedulerEnglish),
      );

      const newEventOpened = await evaluate(schedulerOpenNewScript) && await waitUntil(
        evaluate,
        `(() => {
          const state = ${schedulerScript};
          return !!state && state.dialogOpen === true && state.title === 'New event'
            && state.labels.length === 5;
        })()`,
        5000,
      );
      const schedulerNewEnglish = await evaluate(schedulerScript);
      check(
        prefix + 'New event opens the English scheduler editor',
        newEventOpened && schedulerEditorOk(schedulerNewEnglish, {
          title: 'New event',
          labels: ['Title', 'Date', 'Start time', 'End time', 'Details'],
          placeholders: ['Event title', '', '', '', 'Notes'],
          buttons: ['Cancel', 'Add event'],
        }) && schedulerNewEnglish.errorVisible === false,
        JSON.stringify(schedulerNewEnglish),
      );

      const errorShown = await evaluate(schedulerSaveScript) && await waitUntil(
        evaluate,
        `(() => {
          const state = ${schedulerScript};
          return !!state && state.dialogOpen === true && state.error === 'Add a title.' && state.errorVisible === true;
        })()`,
        5000,
      );
      check(
        prefix + 'the scheduler editor shows the English validation error',
        errorShown,
        JSON.stringify(await evaluate(schedulerScript)),
      );

      // Live locale change to German while the editor is open.
      const schedulerGermanClicked = await evaluate(localeClickScript(localeLabel('de-DE')));
      const schedulerGermanReady = schedulerGermanClicked && await waitUntil(
        evaluate,
        `(() => {
          const state = ${schedulerScript};
          return !!state && state.dialogOpen === true && state.title === 'Neuer Termin'
            && state.error === 'Geben Sie einen Titel ein.';
        })()`,
        5000,
      );
      const schedulerNewGerman = await evaluate(schedulerScript);
      check(
        prefix + 'the open scheduler editor repaints in German on a live locale change',
        schedulerGermanReady
          && schedulerNewGerman.month === 'Dezember 2026'
          && schedulerEditorOk(schedulerNewGerman, {
            title: 'Neuer Termin',
            labels: ['Titel', 'Datum', 'Startzeit', 'Endzeit', 'Details'],
            placeholders: ['Termintitel', '', '', '', 'Notizen'],
            buttons: ['Abbrechen', 'Termin hinzufügen'],
          })
          && schedulerNewGerman.error === 'Geben Sie einen Titel ein.'
          && schedulerNewGerman.errorVisible === true,
        JSON.stringify(schedulerNewGerman),
      );

      // Live locale change to Arabic while the editor is still open.
      const schedulerArabicClicked = await evaluate(localeClickScript(localeLabel('ar-EG')));
      const schedulerArabicReady = schedulerArabicClicked && await waitUntil(
        evaluate,
        `(() => {
          const state = ${schedulerScript};
          return !!state && state.dialogOpen === true && state.title === 'حدث جديد'
            && state.error === 'أضف عنوانًا.';
        })()`,
        5000,
      );
      const schedulerNewArabic = await evaluate(schedulerScript);
      check(
        prefix + 'the open scheduler editor repaints in Arabic on a live locale change',
        schedulerArabicReady
          && schedulerNewArabic.month === 'ديسمبر ٢٠٢٦'
          && schedulerEditorOk(schedulerNewArabic, {
            title: 'حدث جديد',
            labels: ['العنوان', 'التاريخ', 'وقت البدء', 'وقت الانتهاء', 'التفاصيل'],
            placeholders: ['عنوان الحدث', '', '', '', 'ملاحظات'],
            buttons: ['إلغاء', 'إضافة حدث'],
          })
          && schedulerNewArabic.error === 'أضف عنوانًا.'
          && schedulerNewArabic.errorVisible === true,
        JSON.stringify(schedulerNewArabic),
      );

      // Return to English while the dialog is open, then close it and open an
      // existing event to check the edit labels.
      await evaluate(localeClickScript(localeLabel('en-US')));
      const schedulerBackEnglish = await waitUntil(
        evaluate,
        `(() => {
          const state = ${schedulerScript};
          return !!state && state.title === 'New event' && state.error === 'Add a title.';
        })()`,
        5000,
      );
      const closedNew = schedulerBackEnglish && await evaluate(schedulerCancelScript) && await waitUntil(
        evaluate,
        `(() => { const state = ${schedulerScript}; return !!state && state.dialogOpen === false; })()`,
        5000,
      );
      check(
        prefix + 'the scheduler editor cancels and closes after the locale returns to English',
        closedNew,
        JSON.stringify(await evaluate(schedulerScript)),
      );

      const editOpened = closedNew && await evaluate(schedulerOpenEditScript) && await waitUntil(
        evaluate,
        `(() => {
          const state = ${schedulerScript};
          return !!state && state.dialogOpen === true && state.title === 'Edit event';
        })()`,
        5000,
      );
      const schedulerEditEnglish = await evaluate(schedulerScript);
      check(
        prefix + 'an existing event opens the English edit dialog',
        editOpened && schedulerEditorOk(schedulerEditEnglish, {
          title: 'Edit event',
          labels: ['Title', 'Date', 'Start time', 'End time', 'Details'],
          placeholders: ['Event title', '', '', '', 'Notes'],
          buttons: ['Delete', 'Cancel', 'Save'],
        }),
        JSON.stringify(schedulerEditEnglish),
      );

      const editGermanClicked = await evaluate(localeClickScript(localeLabel('de-DE')));
      const editGermanReady = editGermanClicked && await waitUntil(
        evaluate,
        `(() => {
          const state = ${schedulerScript};
          return !!state && state.dialogOpen === true && state.title === 'Termin bearbeiten';
        })()`,
        5000,
      );
      const schedulerEditGerman = await evaluate(schedulerScript);
      check(
        prefix + 'the open edit dialog repaints in German on a live locale change',
        editGermanReady && schedulerEditorOk(schedulerEditGerman, {
          title: 'Termin bearbeiten',
          labels: ['Titel', 'Datum', 'Startzeit', 'Endzeit', 'Details'],
          placeholders: ['Termintitel', '', '', '', 'Notizen'],
          buttons: ['Löschen', 'Abbrechen', 'Speichern'],
        }),
        JSON.stringify(schedulerEditGerman),
      );

      await evaluate(schedulerCancelScript);
      await waitUntil(evaluate, `(() => { const state = ${schedulerScript}; return !!state && state.dialogOpen === false; })()`, 5000);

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
