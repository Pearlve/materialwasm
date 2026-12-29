// Checks the tree table and virtual table demos on both built demo sites in a
// browser. It opens the data page of each site and checks that:
// - the tree table shows its headings and rows, with the collapsed child rows
//   hidden
// - a chevron opens and closes the child rows and updates aria-expanded
// - a row click reports the selected row
// - the virtual table shows its headings and first row, keeps only a window of
//   rows in the page, reports the clicked row and reaches its last row after a
//   scroll to the end, even when rows are taller than RowHeight
// - the virtual list keeps only a window of rows in the page and reaches its
//   last row after a scroll to the end, even when rows are taller than RowHeight
// - the pinned grid keeps its first and last columns in view while it scrolls
//   sideways, and its Export CSV button starts a download with the set file name
// - the grouped grid shows a header and a summary row for each group, and a
//   click on a group header hides its rows and summary and sets aria-expanded
// - the series chart draws both series, with one focusable value target for
//   each point, and a hover or a focus opens its value tip and a leave or a
//   blur closes it again
//
//   node check-data.mjs
//   node check-data.mjs --chrome <path>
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
  { name: 'Razor', page: 'MaterialAotRazorSite/out', port: 8151 },
  { name: 'C#', page: 'MaterialAOTSite/out', port: 8152 },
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

// The state of the tree table in the data section, and the note or toast text.
const treeScript = `(() => {
  const data = document.querySelector('#data');
  if (!data) return null;
  const table = Array.from(data.querySelectorAll('table')).find((el) => el.querySelector('.md-table__expand'));
  if (!table) return null;
  const rows = Array.from(table.querySelectorAll('tbody tr'));
  const findRow = (text) => rows.find((row) => ((row.children[0] && row.children[0].textContent) || '').includes(text));
  const src = findRow('src');
  const components = findRow('Components');
  const button = findRow('Button.cs');
  const toggle = components ? components.querySelector('.md-table__expand') : null;
  const visible = (el) => !!el && !el.hasAttribute('hidden') && el.getBoundingClientRect().height > 0;
  return {
    headers: Array.from(table.querySelectorAll('thead th')).map((el) => el.textContent.trim()),
    rows: rows.length,
    srcVisible: visible(src),
    componentsVisible: visible(components),
    componentsOpen: toggle ? toggle.getAttribute('aria-expanded') : '',
    buttonHidden: !!button && button.hasAttribute('hidden'),
    buttonVisible: visible(button),
  };
})()`;

// The state of the virtual table in the data section.
const virtualScript = `(() => {
  const data = document.querySelector('#data');
  const table = data ? data.querySelector('.md-vtable') : null;
  if (!table) return null;
  const rows = Array.from(table.querySelectorAll('.md-vlist__row'));
  const first = rows[0];
  const last = rows[rows.length - 1];
  return {
    headers: Array.from(table.querySelectorAll('.md-vtable__head .md-vtable__cell')).map((el) => el.textContent.trim()),
    first: first ? Array.from(first.querySelectorAll('.md-vtable__cell')).map((el) => el.textContent.trim()) : [],
    lastText: last ? last.textContent.trim() : '',
    rowNodes: rows.length,
    scrollTop: table.scrollTop,
    scrollHeight: table.scrollHeight,
    clientHeight: table.clientHeight,
  };
})()`;

// The state of the virtual list in the data section, or null when the page has
// no virtual list of its own.
const listScript = `(() => {
  const data = document.querySelector('#data');
  const list = data ? data.querySelector('.md-vlist:not(.md-vtable)') : null;
  if (!list) return null;
  const rows = Array.from(list.querySelectorAll('.md-vlist__row'));
  const first = rows[0];
  return {
    first: first ? first.textContent.trim() : '',
    rowNodes: rows.length,
    scrollTop: list.scrollTop,
    scrollHeight: list.scrollHeight,
    clientHeight: list.clientHeight,
  };
})()`;

// The state of the pinned grid in the data section, before and after a
// sideways scroll to the end.
const pinnedScript = `(() => {
  const wrap = document.querySelector('#data [data-demo="pinned-grid"]');
  if (!wrap) return null;
  const start = wrap.querySelector('tbody td.md-table__pin-start');
  const end = wrap.querySelector('tbody td.md-table__pin-end');
  if (!start || !end) return { error: 'no pinned cells' };
  wrap.scrollLeft = 0;
  const r0 = start.getBoundingClientRect();
  const e0 = end.getBoundingClientRect();
  wrap.scrollLeft = wrap.scrollWidth - wrap.clientWidth;
  const r1 = start.getBoundingClientRect();
  const e1 = end.getBoundingClientRect();
  const box = wrap.getBoundingClientRect();
  return {
    scrollable: wrap.scrollWidth > wrap.clientWidth + 1,
    scrollLeft: wrap.scrollLeft,
    startStays: Math.abs(r1.left - r0.left) <= 1,
    endStays: Math.abs(e1.left - e0.left) <= 1,
    startVisible: r1.left >= box.left - 1 && r1.right <= box.right + 1,
    endVisible: e1.left >= box.left - 1 && e1.right <= box.right + 1,
  };
})()`;

// Clicks the export button with the download click captured, so the check sees
// the file name the page asks for and no real file lands on the machine.
const exportScript = `(() => {
  const wrap = document.querySelector('#data [data-demo="pinned-grid"]');
  const button = wrap ? wrap.querySelector('.md-datagrid__export') : null;
  if (!button) return '';
  let saved = '';
  const original = HTMLAnchorElement.prototype.click;
  HTMLAnchorElement.prototype.click = function () { saved = this.download || ''; };
  try { button.click(); } finally { HTMLAnchorElement.prototype.click = original; }
  return saved;
})()`;

// The state of the grouped grid in the data section: its group headers, summary
// rows and whether its data rows are in view.
const groupedScript = `(() => {
  const wrap = document.querySelector('#data [data-demo="grouped-grid"]');
  if (!wrap) return null;
  const rows = Array.from(wrap.querySelectorAll('tbody tr'));
  const visible = (el) => !!el && !el.hasAttribute('hidden') && el.getBoundingClientRect().height > 0;
  const groups = rows.filter((row) => row.classList.contains('md-table__group'));
  const summaries = rows.filter((row) => row.classList.contains('md-table__summary'));
  const data = rows.filter((row) => !row.classList.contains('md-table__group') && !row.classList.contains('md-table__summary'));
  const button = groups[0] ? groups[0].querySelector('.md-table__group-toggle') : null;
  return {
    groupLabels: groups.map((row) => (row.querySelector('.md-table__group-label') || {}).textContent || ''),
    groupCounts: groups.map((row) => (row.querySelector('.md-table__group-count') || {}).textContent || ''),
    summaryTexts: summaries.map((row) => Array.from(row.querySelectorAll('td')).map((cell) => cell.textContent.trim()).filter(Boolean).join('|')),
    dataRows: data.length,
    visibleDataRows: data.filter(visible).length,
    expanded: button ? button.getAttribute('aria-expanded') : '',
    hiddenDataRows: data.filter((row) => row.hasAttribute('hidden')).length,
    hiddenSummaries: summaries.filter((row) => row.hasAttribute('hidden')).length,
  };
})()`;

// The state of the series chart in the data section: its drawing, its value
// targets and its value tip.
const chartScript = `(() => {
  const chart = document.querySelector('#data [data-demo="series-chart"]');
  if (!chart) return null;
  const plot = chart.querySelector('.md-chart__plot');
  const tip = chart.querySelector('.md-chart__tip');
  const hits = [...chart.querySelectorAll('.md-chart__hit')];
  const lines = [...chart.querySelectorAll('.md-chart__line')];
  return {
    aria: plot ? plot.getAttribute('aria-label') : '',
    lines: lines.length,
    hitCount: hits.length,
    hitLabels: hits.map((hit) => hit.getAttribute('aria-label')),
    tipHidden: tip ? tip.hasAttribute('hidden') : true,
    tipText: tip ? tip.textContent.trim() : '',
  };
})()`;

// Sends a pointer enter or leave to a value target of the series chart.
function chartPointerScript(index, enter) {
  return `(() => {
    const hits = document.querySelectorAll('#data [data-demo="series-chart"] .md-chart__hit');
    const hit = hits[${index}];
    if (!hit) return false;
    hit.dispatchEvent(new MouseEvent('${enter ? 'mouseenter' : 'mouseleave'}'));
    return true;
  })()`;
}

// Gives the keyboard focus to a value target of the series chart, or takes it away.
function chartFocusScript(index, on) {
  return `(() => {
    const hits = document.querySelectorAll('#data [data-demo="series-chart"] .md-chart__hit');
    const hit = hits[${index}];
    if (!hit) return false;
    hit.${on ? 'focus' : 'blur'}();
    return true;
  })()`;
}

// Clicks the first group header of the grouped grid.
const groupToggleScript = `(() => {
  const wrap = document.querySelector('#data [data-demo="grouped-grid"]');
  const button = wrap ? wrap.querySelector('.md-table__group-toggle') : null;
  if (!button) return false;
  button.click();
  return true;
})()`;

// True when a visible note or toast in the page holds the expected text.
function noticeScript(text) {
  return `(() => {
    const nodes = Array.from(document.querySelectorAll('.md-snackbar--open .md-snackbar__message, #data .site-note'));
    return nodes.some((el) => {
      const r = el.getBoundingClientRect();
      return r.width > 0 && r.height > 0 && el.textContent.includes(${JSON.stringify(text)});
    });
  })()`;
}

const treeOk = (state) => !!state
  && state.headers.join('|') === 'Name|Kind|Size'
  && state.rows === 6
  && state.srcVisible === true
  && state.componentsVisible === true
  && state.componentsOpen === 'false'
  && state.buttonHidden === true
  && state.buttonVisible === false;

// Clicks a chevron or label in the tree row that holds the text.
function treeClickScript(label, selector) {
  return `(() => {
    const table = Array.from(document.querySelectorAll('#data table')).find((el) => el.querySelector('.md-table__expand'));
    if (!table) return false;
    const row = Array.from(table.querySelectorAll('tbody tr'))
      .find((el) => ((el.children[0] && el.children[0].textContent) || '').includes(${JSON.stringify(label)}));
    const target = row ? row.querySelector(${JSON.stringify(selector)}) : null;
    if (!target) return false;
    target.click();
    return true;
  })()`;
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

  const profile = mkdtempSync(join(tmpdir(), 'material-data-'));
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

      await send('Page.navigate', { url: base + 'data/' });
      const ready = await waitUntil(
        evaluate,
        "!!document.querySelector('#data.md-doc-page--active .md-vtable .md-vlist__row')"
          + " && !!document.querySelector('#data.md-doc-page--active .md-table__expand')",
        30000,
      );
      check(prefix + 'data page shows the tree table and virtual table', ready);
      if (!ready) {
        server.kill();
        server = null;
        continue;
      }

      const initial = await evaluate(treeScript);
      check(prefix + 'tree table starts with collapsed children hidden', treeOk(initial), JSON.stringify(initial));

      const toggled = await evaluate(treeClickScript('Components', '.md-table__expand'));
      const opened = toggled && await waitUntil(
        evaluate,
        `(() => {
          const state = ${treeScript};
          return !!state && state.componentsOpen === 'true' && state.buttonHidden === false && state.buttonVisible === true;
        })()`,
        5000,
      );
      check(
        prefix + 'a chevron opens the child rows and updates aria-expanded',
        opened,
        toggled ? JSON.stringify(await evaluate(treeScript)) : 'no chevron found',
      );

      const closed = await evaluate(treeClickScript('Components', '.md-table__expand')) && await waitUntil(
        evaluate,
        `(() => {
          const state = ${treeScript};
          return !!state && state.componentsOpen === 'false' && state.buttonHidden === true && state.buttonVisible === false;
        })()`,
        5000,
      );
      check(prefix + 'a second click closes the child rows again', closed, JSON.stringify(await evaluate(treeScript)));

      const picked = await evaluate(treeClickScript('src', 'td > span'))
        && await waitUntil(evaluate, noticeScript('Selected src.'), 5000);
      check(prefix + 'a row click reports the selected row', picked);

      const pinned = await evaluate(pinnedScript);
      check(
        prefix + 'pinned grid pins both edges while it scrolls sideways',
        !!pinned
          && pinned.scrollable === true
          && pinned.scrollLeft >= 60
          && pinned.startStays === true
          && pinned.endStays === true
          && pinned.startVisible === true
          && pinned.endVisible === true,
        JSON.stringify(pinned),
      );

      const savedName = await evaluate(exportScript);
      check(
        prefix + 'the export button starts a CSV download',
        savedName === 'pinned-demo.csv',
        String(savedName),
      );

      const grouped = await evaluate(groupedScript);
      check(
        prefix + 'grouped grid shows group headers and summary rows',
        !!grouped
          && grouped.groupLabels.join('|') === 'eu-west-1|us-east-1|ap-south-1'
          && grouped.groupCounts.join('|') === '2|2|1'
          && grouped.summaryTexts.join('/') === 'Sum: 200|Sum: 3/Sum: 200|Sum: 3/Sum: 90|Sum: 1'
          && grouped.dataRows === 5
          && grouped.visibleDataRows === 5
          && grouped.expanded === 'true',
        JSON.stringify(grouped),
      );

      const groupToggled = await evaluate(groupToggleScript) && await waitUntil(
        evaluate,
        `(() => {
          const state = ${groupedScript};
          return !!state && state.expanded === 'false' && state.hiddenDataRows === 2 && state.hiddenSummaries === 1;
        })()`,
        5000,
      );
      check(
        prefix + 'a group header click hides its rows and summary',
        groupToggled,
        JSON.stringify(await evaluate(groupedScript)),
      );

      const groupOpened = await evaluate(groupToggleScript) && await waitUntil(
        evaluate,
        `(() => {
          const state = ${groupedScript};
          return !!state && state.expanded === 'true' && state.hiddenDataRows === 0 && state.hiddenSummaries === 0 && state.visibleDataRows === 5;
        })()`,
        5000,
      );
      check(
        prefix + 'a second click on the group header opens its rows again',
        groupOpened,
        JSON.stringify(await evaluate(groupedScript)),
      );

      const chart = await evaluate(chartScript);
      check(
        prefix + 'series chart shows both series with a value target for each point',
        !!chart
          && chart.lines === 2
          && chart.hitCount === 8
          && chart.hitLabels.join('|') === 'Orders: 12|Orders: 18|Orders: 9|Orders: 26|Refunds: 4|Refunds: 9|Refunds: 3|Refunds: 11'
          && chart.aria === 'Orders and refunds. Orders: 12, 18, 9, 26; Refunds: 4, 9, 3, 11'
          && chart.tipHidden === true,
        JSON.stringify(chart),
      );

      const chartHovered = await evaluate(chartPointerScript(0, true)) && await waitUntil(
        evaluate,
        `(() => {
          const state = ${chartScript};
          return !!state && state.tipHidden === false && state.tipText === 'Orders: 12';
        })()`,
        5000,
      );
      check(
        prefix + 'a hover on a value target shows its value tip',
        chartHovered,
        JSON.stringify(await evaluate(chartScript)),
      );

      const chartLeft = await evaluate(chartPointerScript(0, false)) && await waitUntil(
        evaluate,
        `(() => {
          const state = ${chartScript};
          return !!state && state.tipHidden === true;
        })()`,
        5000,
      );
      check(
        prefix + 'a pointer leave hides the value tip again',
        chartLeft,
        JSON.stringify(await evaluate(chartScript)),
      );

      const chartFocused = await evaluate(chartFocusScript(4, true)) && await waitUntil(
        evaluate,
        `(() => {
          const state = ${chartScript};
          return !!state && state.tipHidden === false && state.tipText === 'Refunds: 4';
        })()`,
        5000,
      );
      check(
        prefix + 'a keyboard focus on a value target shows its value tip',
        chartFocused,
        JSON.stringify(await evaluate(chartScript)),
      );

      const chartBlurred = await evaluate(chartFocusScript(4, false)) && await waitUntil(
        evaluate,
        `(() => {
          const state = ${chartScript};
          return !!state && state.tipHidden === true;
        })()`,
        5000,
      );
      check(
        prefix + 'a blur hides the value tip again',
        chartBlurred,
        JSON.stringify(await evaluate(chartScript)),
      );

      const beforeScroll = await evaluate(virtualScript);
      check(
        prefix + 'virtual table shows its headings and first row',
        !!beforeScroll
          && beforeScroll.headers.join('|') === 'Name|Region|Status'
          && beforeScroll.first.join('|') === 'api-1|eu-west-1|Restarting'
          && beforeScroll.scrollHeight > beforeScroll.clientHeight,
        JSON.stringify(beforeScroll),
      );

      check(
        prefix + 'virtual table keeps only a window of rows in the page',
        !!beforeScroll && beforeScroll.rowNodes > 0 && beforeScroll.rowNodes < 40,
        JSON.stringify(beforeScroll),
      );

      const rowPicked = await evaluate(`(() => {
        const row = document.querySelector('#data .md-vtable .md-vlist__row');
        if (!row) return false;
        row.click();
        return true;
      })()`) && await waitUntil(evaluate, noticeScript('Row 1.'), 5000);
      check(prefix + 'a virtual row click reports the row number', rowPicked);

      const scrolled = await evaluate(`(() => {
        const table = document.querySelector('#data .md-vtable');
        if (!table) return false;
        table.scrollTop = table.scrollHeight;
        return true;
      })()`);
      // The Razor table measures tall rows, so the last row must sit inside the
      // table box. The C# table is checked for the row alone.
      const insideBox = site.name === 'Razor'
        ? 'r.top >= box.top - 1 && r.bottom <= box.bottom + 1'
        : 'true';
      const lastShown = scrolled && await waitUntil(
        evaluate,
        `(() => {
          const table = document.querySelector('#data .md-vtable');
          if (!table) return false;
          const rows = Array.from(table.querySelectorAll('.md-vlist__row'));
          const box = table.getBoundingClientRect();
          return rows.some((row) => {
            if (!row.textContent.includes('api-500')) return false;
            const text = Array.from(row.querySelectorAll('.md-vtable__cell')).map((el) => el.textContent.trim()).join('|');
            const r = row.getBoundingClientRect();
            return r.height > 0 && ${insideBox} && text.startsWith('api-500|');
          });
        })()`,
        5000,
      );
      check(prefix + 'a scroll to the end shows the last row', lastShown, JSON.stringify(await evaluate(virtualScript)));

      const afterScroll = await evaluate(virtualScript);
      check(
        prefix + 'virtual table keeps a small row window after a scroll',
        !!afterScroll && afterScroll.rowNodes > 0 && afterScroll.rowNodes < 40,
        JSON.stringify(afterScroll),
      );

      const listBefore = await evaluate(listScript);
      if (listBefore) {
        check(
          prefix + 'virtual list keeps only a window of rows in the page',
          listBefore.rowNodes > 0
            && listBefore.rowNodes < 40
            && listBefore.first === 'Row 1 of 200'
            && listBefore.scrollHeight > listBefore.clientHeight,
          JSON.stringify(listBefore),
        );

        // Scroll the page to the list, stop in the middle, then go to the end.
        // The rows are on screen for the whole move, as they are for a user.
        const listScrolled = await evaluate(`(() => {
          const list = document.querySelector('#data .md-vlist:not(.md-vtable)');
          if (!list) return false;
          list.scrollIntoView({ block: 'center' });
          list.scrollTop = Math.floor(list.scrollHeight / 2);
          return true;
        })()`);
        const listMid = listScrolled && await waitUntil(
          evaluate,
          `(() => {
            const list = document.querySelector('#data .md-vlist:not(.md-vtable)');
            if (!list) return false;
            return Array.from(list.querySelectorAll('.md-vlist__row')).some((row) => {
              const pos = Number(row.getAttribute('aria-posinset') || '0');
              return pos > 50 && pos < 150;
            });
          })()`,
          5000,
        );
        const listEnded = listMid && await evaluate(`(() => {
          const list = document.querySelector('#data .md-vlist:not(.md-vtable)');
          if (!list) return false;
          list.scrollTop = list.scrollHeight;
          return true;
        })()`);
        const listLastShown = listEnded && await waitUntil(
          evaluate,
          `(() => {
            const list = document.querySelector('#data .md-vlist:not(.md-vtable)');
            if (!list) return false;
            const box = list.getBoundingClientRect();
            return Array.from(list.querySelectorAll('.md-vlist__row')).some((row) => {
              if (!row.textContent.includes('Row 200 of 200')) return false;
              const r = row.getBoundingClientRect();
              return r.height > 0 && r.top >= box.top - 1 && r.bottom <= box.bottom + 1;
            });
          })()`,
          5000,
        );
        check(
          prefix + 'a scroll to the end shows the last list row',
          listLastShown,
          JSON.stringify(await evaluate(listScript)),
        );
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
