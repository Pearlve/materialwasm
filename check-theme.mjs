// Checks the theme in the built .razor site in a browser.
// It clicks each accent button in the theming section and checks that the
// selected button, the pill text and the page accent follow MaterialTheme. It
// also checks that the Light and Dark buttons and the scheme pill follow the
// scheme from MaterialTheme, including after a top bar theme toggle.
// A ThemeProvider sets its own scheme and accent on its element, so both the
// light and the dark example must keep their accent in a light page and in a
// dark page. The check compares their tokens and control colors with the
// expected accent, so a missing light token block or a stale accent fails.
// It also computes the contrast of the main token pairs in both schemes for
// each accent and fails when a pair drops below the WCAG AA text minimum.
//
//   node check-theme.mjs
//   node check-theme.mjs --chrome <path>
//
// It needs Node 22 or later, for `fetch` and `WebSocket`, and a browser of its
// own: Chromium, Chrome or Edge. It speaks to that browser over the DevTools
// protocol, so no package is installed. It serves the built page with
// serve.js and opens it at its <base href>:
//   MaterialAotRazorSite/out/
// Build the site first: bash MaterialAotRazorSite/build.sh

import { spawn } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const repo = dirname(fileURLToPath(import.meta.url));
const serveScript = resolve(repo, 'MaterialAOTWasm', 'buildTransitive', 'serve.js');
const page = 'MaterialAotRazorSite/out';
const pageSchemes = ['light', 'dark'];
const accentNames = ['Violet', 'Blue', 'Green', 'Orange', 'Rose', 'Teal', 'Indigo', 'Lime'];
const accentColors = {
  violet: '#6750a4',
  blue: '#0061a4',
  green: '#006c4c',
  orange: '#8b5000',
  rose: '#9a4058',
  teal: '#006a6a',
  indigo: '#4355b9',
  lime: '#4c6b00',
};
// The token pairs a user reads together, checked against the WCAG AA text minimum.
const minimumContrast = 4.5;
const contrastPairs = [
  ['primary', '--md-primary', '--md-on-primary'],
  ['primary container', '--md-primary-container', '--md-on-primary-container'],
  ['secondary container', '--md-secondary-container', '--md-on-secondary-container'],
  ['tertiary container', '--md-tertiary-container', '--md-on-tertiary-container'],
  ['surface', '--md-surface', '--md-on-surface'],
  ['surface variant', '--md-surface-container-highest', '--md-on-surface-variant'],
  ['error', '--md-error', '--md-on-error'],
  ['error container', '--md-error-container', '--md-on-error-container'],
];
const surfaceContainerNames = [
  '--md-surface-container-lowest',
  '--md-surface-container-low',
  '--md-surface-container',
  '--md-surface-container-high',
  '--md-surface-container-highest',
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
function basePathOf() {
  const html = readFileSync(join(repo, page, 'index.html'), 'utf8');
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

// The page reports the tokens and control colors of both ThemeProvider
// examples, with the expected colors resolved by the same browser.
const snapshotScript = `(() => {
  const resolve = (color) => {
    const probe = document.createElement('span');
    probe.style.backgroundColor = color;
    document.body.appendChild(probe);
    const value = getComputedStyle(probe).backgroundColor;
    probe.remove();
    return value;
  };
  const describe = (selector) => {
    const el = document.querySelector(selector);
    if (!el) return null;
    const style = getComputedStyle(el);
    const token = (name) => style.getPropertyValue(name).trim();
    const filled = el.querySelector('.md-button--filled');
    const outlined = el.querySelector('.md-button--outlined');
    const text = el.querySelector('.md-button--text');
    return {
      scheme: style.colorScheme,
      accent: token('--md-accent'),
      primary: token('--md-primary'),
      primaryContainer: token('--md-primary-container'),
      secondaryContainer: token('--md-secondary-container'),
      tertiary: token('--md-tertiary'),
      surface: token('--md-surface'),
      onSurface: token('--md-on-surface'),
      filledBg: filled ? getComputedStyle(filled).backgroundColor : '',
      outlinedColor: outlined ? getComputedStyle(outlined).color : '',
      textColor: text ? getComputedStyle(text).color : '',
    };
  };
  return {
    pageTheme: document.documentElement.dataset.theme || '',
    light: describe('.md-theme[data-theme="light"][data-accent="rose"]'),
    dark: describe('.md-theme[data-theme="dark"][data-accent="blue"]'),
    expected: {
      lightFilled: resolve('#9a4058'),
      darkFilled: resolve('color-mix(in srgb, #0061a4 55%, #ffffff)'),
    },
  };
})()`;

// The theming section reports its scheme buttons, its scheme pill and the
// scheme the page shows.
const schemeStateScript = `(() => {
  const section = document.querySelector('#theming');
  if (!section) return null;
  const names = ['Light', 'Dark'];
  const buttons = {};
  for (const name of names) {
    const button = Array.from(section.querySelectorAll('button')).find((el) => el.textContent.trim() === name);
    buttons[name] = button ? {
      filled: button.classList.contains('md-button--filled'),
      outlined: button.classList.contains('md-button--outlined'),
    } : null;
  }
  const pills = Array.from(section.querySelectorAll('.md-pill')).map((el) => el.textContent.trim());
  const schemePill = pills.find((text) => /^(light|dark) scheme$/.test(text)) || '';
  return {
    pageTheme: document.documentElement.dataset.theme || '',
    onSurface: getComputedStyle(document.documentElement).getPropertyValue('--md-on-surface').trim(),
    buttons,
    schemePill,
  };
})()`;

function schemeOk(state, scheme) {
  if (!state) return false;
  const title = scheme === 'dark' ? 'Dark' : 'Light';
  const other = title === 'Dark' ? 'Light' : 'Dark';
  const onSurface = scheme === 'dark' ? '#e6e0e9' : '#1d1b20';
  return state.pageTheme === scheme
    && state.schemePill === scheme + ' scheme'
    && state.onSurface === onSurface
    && state.buttons[title]?.filled === true
    && state.buttons[title]?.outlined === false
    && state.buttons[other]?.filled === false
    && state.buttons[other]?.outlined === true;
}

// The theming section reports its accent buttons, its accent pill and the
// page accent that MaterialTheme wrote. The surface-container tokens in both
// schemes must follow that accent.
const accentStateScript = `(() => {
  const section = document.querySelector('#theming');
  if (!section) return null;
  const names = ${JSON.stringify(accentNames)};
  const buttons = {};
  for (const name of names) {
    const button = Array.from(section.querySelectorAll('button')).find((el) => el.textContent.trim() === name);
    buttons[name] = button ? {
      filled: button.classList.contains('md-button--filled'),
      outlined: button.classList.contains('md-button--outlined'),
    } : null;
  }
  const pills = Array.from(section.querySelectorAll('.md-pill')).map((el) => el.textContent.trim());
  const accentPill = pills.find((text) => /^[a-z]+ accent$/.test(text)) || '';
  return {
    documentAccent: document.documentElement.dataset.accent || '',
    primary: getComputedStyle(document.documentElement).getPropertyValue('--md-primary').trim(),
    buttons,
    accentPill,
  };
})()`;

function accentOk(state, name) {
  if (!state) return false;
  const key = name.toLowerCase();
  return state.documentAccent === key
    && state.accentPill === key + ' accent'
    && state.primary.toLowerCase() === accentColors[key]
    && state.buttons[name]?.filled === true
    && state.buttons[name]?.outlined === false
    && accentNames
      .filter((other) => other !== name)
      .every((other) => state.buttons[other]?.filled === false && state.buttons[other]?.outlined === true);
}

// The page reports the surface-container tokens for the current accent in both
// schemes, with each color resolved by the same browser.
const surfaceContainerScript = `(() => {
  const root = document.documentElement;
  const names = ${JSON.stringify(surfaceContainerNames)};
  const resolve = (color) => {
    const probe = document.createElement('span');
    probe.style.backgroundColor = color;
    document.body.appendChild(probe);
    const value = getComputedStyle(probe).backgroundColor;
    probe.remove();
    return value;
  };
  const originalTheme = root.dataset.theme || '';
  const read = (scheme) => {
    root.dataset.theme = scheme;
    const style = getComputedStyle(root);
    const values = {};
    for (const name of names) {
      const token = style.getPropertyValue(name).trim();
      values[name] = { token, color: resolve(token) };
    }
    return values;
  };
  try {
    return { light: read('light'), dark: read('dark') };
  } finally {
    root.dataset.theme = originalTheme;
  }
})()`;

// The contrast ratio of each token pair for both schemes and every accent, with
// each color resolved to sRGB by the browser.
const contrastScript = `(() => {
  const root = document.documentElement;
  const pairs = ${JSON.stringify(contrastPairs)};
  const accents = ${JSON.stringify(accentNames.map((name) => name.toLowerCase()))};
  const probe = document.createElement('span');
  probe.style.position = 'absolute';
  document.body.appendChild(probe);
  const resolve = (color) => {
    probe.style.color = '';
    probe.style.color = color;
    return getComputedStyle(probe).color;
  };
  const channels = (text) => {
    const value = String(text);
    if (value.indexOf('rgb') === 0) {
      const open = value.indexOf('(');
      const close = value.indexOf(')', open);
      return value.slice(open + 1, close).split(',').join(' ').split('/').join(' ').split(' ').filter(Boolean).slice(0, 3).map(Number);
    }
    if (value.indexOf('color(') === 0) {
      const body = value.slice(6, value.length - 1).trim();
      return body.split(' ').filter(Boolean).map(Number).filter(Number.isFinite).slice(0, 3).map((part) => part * 255);
    }
    return null;
  };
  const luminance = (rgb) => {
    const linear = (value) => {
      const v = value / 255;
      return v <= 0.03928 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4);
    };
    return 0.2126 * linear(rgb[0]) + 0.7152 * linear(rgb[1]) + 0.0722 * linear(rgb[2]);
  };
  const ratio = (one, two) => {
    const a = luminance(one);
    const b = luminance(two);
    return (Math.max(a, b) + 0.05) / (Math.min(a, b) + 0.05);
  };
  const originalTheme = root.dataset.theme || '';
  const originalAccent = root.dataset.accent || '';
  const results = {};
  try {
    for (const scheme of ['light', 'dark']) {
      root.dataset.theme = scheme;
      for (const accent of accents) {
        root.dataset.accent = accent;
        const style = getComputedStyle(root);
        const row = {};
        for (const [label, foregroundToken, backgroundToken] of pairs) {
          const foreground = channels(resolve(style.getPropertyValue(foregroundToken).trim()));
          const background = channels(resolve(style.getPropertyValue(backgroundToken).trim()));
          row[label] = foreground && background ? Math.round(ratio(foreground, background) * 100) / 100 : -1;
        }
        results[scheme + '-' + accent] = row;
      }
    }
  } finally {
    root.dataset.theme = originalTheme;
    root.dataset.accent = originalAccent;
    probe.remove();
  }
  return results;
})()`;

function lightOk(value, expected) {
  return !!value
    && value.scheme === 'light'
    && value.onSurface === '#1d1b20'
    && value.accent === '#9a4058'
    && value.primary === '#9a4058'
    && value.primaryContainer.includes('#9a4058')
    && value.primaryContainer.includes('#ffffff')
    && value.secondaryContainer.includes('#9a4058')
    && value.tertiary.includes('#9a4058')
    && value.surface.includes('#9a4058')
    && value.filledBg === expected.lightFilled
    && value.outlinedColor === expected.lightFilled
    && value.textColor === expected.lightFilled;
}

function darkOk(value, expected) {
  return !!value
    && value.scheme === 'dark'
    && value.onSurface === '#e6e0e9'
    && value.accent === '#0061a4'
    && value.primary.includes('#0061a4')
    && value.primary.includes('55%')
    && value.primaryContainer.includes('#0061a4')
    && value.primaryContainer.includes('42%')
    && value.secondaryContainer.includes('#0061a4')
    && value.tertiary.includes('#0061a4')
    && value.surface.includes('#0061a4')
    && value.filledBg === expected.darkFilled
    && value.outlinedColor === expected.darkFilled
    && value.textColor === expected.darkFilled;
}

// The theme playground reports its density, shape, direction, seed, locale and
// token snippet, with the computed tokens of the page.
const playgroundStateScript = `(() => {
  const root = document.documentElement;
  const section = document.querySelector('#theming');
  if (!section) return null;
  const buttons = {};
  for (const button of section.querySelectorAll('button')) {
    const text = button.textContent.trim();
    if (!text) continue;
    buttons[text] = {
      filled: button.classList.contains('md-button--filled'),
      outlined: button.classList.contains('md-button--outlined'),
      height: getComputedStyle(button).height,
    };
  }
  const probe = section.querySelector('.md-button');
  const style = getComputedStyle(root);
  const main = document.querySelector('.md-main');
  return {
    density: root.dataset.density || '',
    shape: root.dataset.shape || '',
    direction: root.dir || '',
    lang: root.lang || '',
    accentInline: root.style.getPropertyValue('--md-accent').trim(),
    accent: style.getPropertyValue('--md-accent').trim(),
    shapeMd: style.getPropertyValue('--md-shape-md').trim(),
    buttonHeight: probe ? getComputedStyle(probe).height : '',
    buttons,
    pills: Array.from(section.querySelectorAll('.md-pill')).map((el) => el.textContent.trim()),
    seedStatus: (section.querySelector('[data-seed-status]')?.textContent || '').trim(),
    localeSample: (section.querySelector('[data-locale-sample]')?.textContent || '').trim(),
    tokens: section.querySelector('[data-theme-tokens]')?.textContent || '',
    bodyDirection: getComputedStyle(document.body).direction,
    mainMarginLeft: main ? getComputedStyle(main).marginLeft : '',
    mainMarginRight: main ? getComputedStyle(main).marginRight : '',
  };
})()`;

async function main() {
  if (!existsSync(join(repo, page, 'index.html'))) {
    console.error('No page in ' + join(repo, page) + '. Build the site first: bash MaterialAotRazorSite/build.sh');
    process.exit(2);
  }

  const browserPath = findBrowser();
  if (!browserPath) {
    console.error('No Chrome, Chromium or Edge found. Pass one with --chrome <path>.');
    process.exit(2);
  }

  // A profile of its own on every run, so nothing a run leaves can change the
  // answer of the next one.
  const profile = mkdtempSync(join(tmpdir(), 'material-theme-'));
  let server = null;
  let browser = null;
  let socket = null;
  let send = null;

  try {
    const basePath = basePathOf();
    const started = await startServer(page, 8150, basePath);
    server = started.server;
    const base = started.base.replace(/\/$/, '') + basePath;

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
    await send('Page.navigate', { url: base });

    const ready = await waitUntil(
      evaluate,
      "!!document.querySelector('.md-theme[data-theme=\"light\"][data-accent=\"rose\"]')"
        + " && !!document.querySelector('.md-theme[data-theme=\"dark\"][data-accent=\"blue\"]')"
        + " && document.querySelectorAll('#app button').length >= 500",
      30000,
    );
    check('Razor site loads with the ThemeProvider examples', ready);
    if (!ready) return;

    // Turn transitions off, so a token change is read at once.
    await evaluate(`(() => {
      const style = document.createElement('style');
      style.textContent = '*{transition:none!important;animation:none!important}';
      document.head.appendChild(style);
    })()`);

    // The scheme buttons and pill in the theming section must follow
    // MaterialTheme, including when the page scheme changes elsewhere.
    let schemeState = await evaluate(schemeStateScript);
    check(
      'theming section starts with the MaterialTheme scheme',
      schemeOk(schemeState, 'light'),
      JSON.stringify(schemeState),
    );

    const waitForScheme = async (scheme) => {
      const until = Date.now() + 5000;
      let state = null;
      while (Date.now() < until) {
        state = await evaluate(schemeStateScript);
        if (schemeOk(state, scheme)) break;
        await pause(100);
      }
      return state;
    };

    const checkSchemeClick = async (label, clickExpression, scheme) => {
      const clicked = await evaluate(clickExpression);
      if (!clicked) {
        check(label, false, 'scheme button not found');
        return;
      }
      const state = await waitForScheme(scheme);
      check(label, schemeOk(state, scheme), JSON.stringify(state));
    };

    await checkSchemeClick(
      'top bar theme toggle updates the theming scheme buttons and pill',
      `(() => {
        const button = document.querySelector('.md-app-bar button[aria-label="Switch to dark theme"]');
        if (!button) return false;
        button.click();
        return true;
      })()`,
      'dark',
    );
    await checkSchemeClick(
      'clicking Light updates the scheme button, pill and page',
      `(() => {
        const section = document.querySelector('#theming');
        if (!section) return false;
        const button = Array.from(section.querySelectorAll('button'))
          .find((el) => el.textContent.trim() === 'Light');
        if (!button) return false;
        button.click();
        return true;
      })()`,
      'light',
    );
    await checkSchemeClick(
      'clicking Dark updates the scheme button, pill and page',
      `(() => {
        const section = document.querySelector('#theming');
        if (!section) return false;
        const button = Array.from(section.querySelectorAll('button'))
          .find((el) => el.textContent.trim() === 'Dark');
        if (!button) return false;
        button.click();
        return true;
      })()`,
      'dark',
    );
    await checkSchemeClick(
      'clicking Light returns the page to the light scheme',
      `(() => {
        const section = document.querySelector('#theming');
        if (!section) return false;
        const button = Array.from(section.querySelectorAll('button'))
          .find((el) => el.textContent.trim() === 'Light');
        if (!button) return false;
        button.click();
        return true;
      })()`,
      'light',
    );

    // The accent buttons in the theming section must follow MaterialTheme:
    // the clicked button is filled, the others are outlined, and the pill names
    // the same accent that MaterialTheme writes on the page.
    await evaluate('document.documentElement.dataset.theme = "light"');
    const initial = await evaluate(accentStateScript);
    check(
      'theming section starts with the MaterialTheme accent',
      accentOk(initial, 'Violet'),
      JSON.stringify(initial),
    );
    const containersByAccent = {};

    for (const name of ['Blue', 'Green', 'Orange', 'Rose', 'Teal', 'Indigo', 'Lime', 'Violet']) {
      const clicked = await evaluate(`(() => {
        const section = document.querySelector('#theming');
        if (!section) return false;
        const button = Array.from(section.querySelectorAll('button'))
          .find((el) => el.textContent.trim() === ${JSON.stringify(name)});
        if (!button) return false;
        button.click();
        return true;
      })()`);
      if (!clicked) {
        check('clicking ' + name + ' updates the theming controls', false, 'no accent button found');
        continue;
      }

      let state = null;
      const until = Date.now() + 5000;
      while (Date.now() < until) {
        state = await evaluate(accentStateScript);
        if (accentOk(state, name)) break;
        await pause(100);
      }
      check(
        'clicking ' + name + ' updates the accent button and pill from MaterialTheme',
        accentOk(state, name),
        JSON.stringify(state),
      );
      containersByAccent[name.toLowerCase()] = await evaluate(surfaceContainerScript);
    }

    // Every surface-container token must resolve to a different color for each
    // accent in both schemes. A hard-coded neutral or violet surface fails.
    for (const scheme of pageSchemes) {
      const values = {};
      const missing = [];
      const repeated = [];
      for (const token of surfaceContainerNames) {
        const colors = {};
        for (const name of accentNames) {
          colors[name.toLowerCase()] =
            containersByAccent[name.toLowerCase()]?.[scheme]?.[token]?.color || '';
        }
        values[token] = colors;
        const list = Object.values(colors);
        if (list.some((color) => !color)) missing.push(token);
        else if (new Set(list).size !== list.length) repeated.push(token);
      }
      check(
        scheme + ' surface-container tokens change with the accent',
        missing.length === 0 && repeated.length === 0,
        JSON.stringify({ missing, repeated, values }),
      );
    }

    for (const pageScheme of pageSchemes) {
      await evaluate('document.documentElement.dataset.theme = ' + JSON.stringify(pageScheme));
      await pause(300);
      const snapshot = await evaluate(snapshotScript);
      const prefix = pageScheme + ' page: ';

      check(
        prefix + 'page uses the ' + pageScheme + ' scheme',
        snapshot.pageTheme === pageScheme,
        JSON.stringify({ pageTheme: snapshot.pageTheme }),
      );
      check(
        prefix + 'light ThemeProvider keeps its rose accent',
        lightOk(snapshot.light, snapshot.expected),
        JSON.stringify(snapshot.light),
      );
      check(
        prefix + 'dark ThemeProvider keeps its blue accent',
        darkOk(snapshot.dark, snapshot.expected),
        JSON.stringify(snapshot.dark),
      );
    }

    // The theme playground: density, shape, direction, seed color and locale.
    const clickThemingButton = async (label) => evaluate(`(() => {
      const section = document.querySelector('#theming');
      if (!section) return false;
      const button = Array.from(section.querySelectorAll('button'))
        .find((el) => el.textContent.trim() === ${JSON.stringify(label)});
      if (!button) return false;
      button.click();
      return true;
    })()`);

    const waitForPlayground = async (predicate, timeout = 5000) => {
      const until = Date.now() + timeout;
      let state = null;
      while (Date.now() < until) {
        state = await evaluate(playgroundStateScript);
        if (state && predicate(state)) break;
        await pause(100);
      }
      return state;
    };

    const initialPlayground = await evaluate(playgroundStateScript);
    check(
      'theme playground starts at standard density and default shape',
      !!initialPlayground && initialPlayground.density === '' && initialPlayground.shape === ''
        && initialPlayground.shapeMd === '12px' && parseFloat(initialPlayground.buttonHeight) === 40,
      JSON.stringify(initialPlayground),
    );

    let clicked = await clickThemingButton('Compact');
    let playground = clicked ? await waitForPlayground((state) =>
      state.density === 'compact' && state.buttons.Compact?.filled === true) : null;
    check(
      'Compact density changes the attribute, selection and control height',
      !!playground && playground.density === 'compact'
        && playground.buttons.Compact?.filled === true
        && playground.buttons.Compact?.outlined === false
        && playground.buttons.Standard?.filled === false
        && parseFloat(playground.buttonHeight) === 34,
      JSON.stringify({ clicked, playground }),
    );

    clicked = await clickThemingButton('Comfortable');
    playground = clicked ? await waitForPlayground((state) =>
      state.density === 'comfortable' && state.buttons.Comfortable?.filled === true) : null;
    check(
      'Comfortable density changes the attribute, selection and control height',
      !!playground && playground.density === 'comfortable'
        && playground.buttons.Comfortable?.filled === true
        && parseFloat(playground.buttonHeight) === 46,
      JSON.stringify({ clicked, playground }),
    );

    clicked = await clickThemingButton('Standard');
    playground = clicked ? await waitForPlayground((state) =>
      state.density === 'standard' && state.buttons.Standard?.filled === true) : null;
    check(
      'Standard density returns the selected control to its normal height',
      !!playground && playground.density === 'standard'
        && playground.buttons.Standard?.filled === true
        && parseFloat(playground.buttonHeight) === 40,
      JSON.stringify({ clicked, playground }),
    );

    clicked = await clickThemingButton('Small');
    playground = clicked ? await waitForPlayground((state) =>
      state.shape === 'small' && state.buttons.Small?.filled === true) : null;
    check(
      'Small shape changes the data-shape attribute and the corner tokens',
      !!playground && playground.shape === 'small'
        && playground.shapeMd === '6px'
        && playground.buttons.Small?.filled === true,
      JSON.stringify({ clicked, playground }),
    );

    clicked = await clickThemingButton('Large');
    playground = clicked ? await waitForPlayground((state) =>
      state.shape === 'large' && state.buttons.Large?.filled === true) : null;
    check(
      'Large shape changes the corner tokens',
      !!playground && playground.shape === 'large'
        && playground.shapeMd === '18px'
        && playground.buttons.Large?.filled === true,
      JSON.stringify({ clicked, playground }),
    );

    clicked = await clickThemingButton('Default');
    playground = clicked ? await waitForPlayground((state) =>
      state.shape === 'default' && state.buttons.Default?.filled === true) : null;
    check(
      'Default shape restores the Material 3 corner tokens',
      !!playground && playground.shape === 'default'
        && playground.shapeMd === '12px'
        && playground.buttons.Default?.filled === true,
      JSON.stringify({ clicked, playground }),
    );

    clicked = await clickThemingButton('RTL');
    playground = clicked ? await waitForPlayground((state) =>
      state.direction === 'rtl' && state.buttons.RTL?.filled === true) : null;
    check(
      'RTL direction flips the body and the main margin',
      !!playground && playground.direction === 'rtl'
        && playground.bodyDirection === 'rtl'
        && playground.mainMarginLeft === '0px'
        && parseFloat(playground.mainMarginRight) > 0
        && playground.buttons.RTL?.filled === true
        && playground.pills.includes('rtl direction'),
      JSON.stringify({ clicked, playground }),
    );

    clicked = await clickThemingButton('LTR');
    playground = clicked ? await waitForPlayground((state) =>
      state.direction === 'ltr' && state.buttons.LTR?.filled === true) : null;
    check(
      'LTR direction restores the left-to-right layout',
      !!playground && playground.direction === 'ltr'
        && playground.bodyDirection === 'ltr'
        && parseFloat(playground.mainMarginLeft) > 0
        && playground.mainMarginRight === '0px'
        && playground.buttons.LTR?.filled === true
        && playground.pills.includes('ltr direction'),
      JSON.stringify({ clicked, playground }),
    );

    const setSeedInput = async (text) => evaluate(`(() => {
      const input = document.querySelector('#theming input.md-field__input');
      if (!input) return false;
      input.value = ${JSON.stringify(text)};
      input.dispatchEvent(new Event('input', { bubbles: true }));
      return true;
    })()`);

    await setSeedInput('#006c4c');
    await pause(150);
    clicked = await clickThemingButton('Apply seed');
    playground = clicked ? await waitForPlayground((state) =>
      state.seedStatus.includes('Seed applied: #006c4c')) : null;
    check(
      'Apply seed sets the accent tokens and updates the copied CSS',
      !!playground && playground.accentInline === '#006c4c'
        && playground.accent === '#006c4c'
        && playground.seedStatus.includes('Seed applied: #006c4c')
        && playground.pills.includes('#006c4c seed')
        && playground.tokens.includes('--md-accent: #006c4c')
        && playground.tokens.includes('density: standard')
        && playground.tokens.includes('shape: default')
        && playground.tokens.includes('direction: ltr'),
      JSON.stringify({ clicked, playground }),
    );

    await setSeedInput('#xyz');
    await pause(150);
    clicked = await clickThemingButton('Apply seed');
    playground = clicked ? await waitForPlayground((state) =>
      state.seedStatus.includes('Use #rgb')) : null;
    check(
      'Apply seed refuses an invalid color and keeps the current seed',
      !!playground && playground.seedStatus.includes('Use #rgb')
        && playground.accentInline === '#006c4c',
      JSON.stringify({ clicked, playground }),
    );

    clicked = await clickThemingButton('Clear seed');
    playground = clicked ? await waitForPlayground((state) =>
      state.seedStatus.startsWith('No custom seed') && state.accentInline === '') : null;
    check(
      'Clear seed returns to the accent palette',
      !!playground && playground.accentInline === ''
        && playground.accent === '#6750a4'
        && !playground.pills.includes('#006c4c seed')
        && playground.tokens.includes('--md-accent: #6750a4'),
      JSON.stringify({ clicked, playground }),
    );

    // Every text pair stays readable in both schemes for every accent.
    const contrast = await evaluate(contrastScript);
    for (const [label] of contrastPairs) {
      const low = [];
      for (const scheme of pageSchemes) {
        for (const name of accentNames) {
          const key = scheme + '-' + name.toLowerCase();
          const value = contrast?.[key]?.[label];
          if (!(typeof value === 'number' && value >= minimumContrast)) low.push(key + ' ' + value);
        }
      }
      check(
        'contrast of ' + label + ' meets ' + minimumContrast + ':1 in both schemes and all accents',
        low.length === 0,
        low.length ? low.join(', ') : '',
      );
    }

    clicked = await clickThemingButton('Deutsch');
    playground = clicked ? await waitForPlayground((state) =>
      state.lang === 'de-DE' && state.buttons.Deutsch?.filled === true) : null;
    check(
      'German locale formats the number and date and keeps the LTR layout',
      !!playground && playground.lang === 'de-DE'
        && playground.localeSample.includes('1.234,50')
        && playground.localeSample.includes('20.12.2026')
        && playground.localeSample.includes('de-DE (LTR)')
        && playground.direction === 'ltr'
        && playground.buttons.Deutsch?.filled === true,
      JSON.stringify({ clicked, playground }),
    );

    clicked = await clickThemingButton('العربية');
    playground = clicked ? await waitForPlayground((state) =>
      state.lang === 'ar-EG' && state.buttons['العربية']?.filled === true) : null;
    check(
      'Arabic locale uses right-to-left layout and Arabic digits',
      !!playground && playground.lang === 'ar-EG'
        && playground.direction === 'rtl'
        && playground.bodyDirection === 'rtl'
        && playground.localeSample.includes('١٬٢٣٤٫٥٠')
        && playground.localeSample.includes('٢٠/١٢/٢٠٢٦')
        && playground.localeSample.includes('ar-EG (RTL)')
        && parseFloat(playground.mainMarginRight) > 0
        && playground.buttons['العربية']?.filled === true
        && playground.pills.includes('rtl direction'),
      JSON.stringify({ clicked, playground }),
    );

    clicked = await clickThemingButton('English (US)');
    playground = clicked ? await waitForPlayground((state) =>
      state.lang === 'en-US' && state.buttons['English (US)']?.filled === true) : null;
    check(
      'English locale restores LTR and the en-US formats',
      !!playground && playground.lang === 'en-US'
        && playground.direction === 'ltr'
        && playground.bodyDirection === 'ltr'
        && playground.localeSample.includes('1,234.50')
        && playground.localeSample.includes('12/20/2026')
        && playground.localeSample.includes('en-US (LTR)'),
      JSON.stringify({ clicked, playground }),
    );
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

    if (server) server.kill();
  }

  const failed = checks.filter((entry) => !entry.ok);
  console.log('');
  console.log(checks.length - failed.length + ' of ' + checks.length + ' checks passed.');
  if (failed.length) process.exit(1);
}

await main();
