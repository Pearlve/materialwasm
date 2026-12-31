// Checks the ARIA state of the popup controls on both built demo sites in a
// headless browser.
//
//   node check-popups.mjs
//   node check-popups.mjs --chrome <path>
//
// It opens MaterialAotRazorSite/out and MaterialAOTSite/out in a headless
// Chrome, Chromium or Edge over the DevTools protocol, with no package. It
// checks:
// - Menu triggers start with aria-haspopup="menu" and aria-expanded="false",
//   and the state follows open, outside click, Escape and item click
// - Popover anchors publish the same expanded state through open and close
// - Split button toggles publish aria-haspopup and the open state
// - Speed dial toggles clear aria-expanded and their open state after an
//   outside click, Escape, and open again on the next click
// - single Autocomplete closes with no stale aria-expanded or
//   aria-activedescendant after Escape and an outside click
// - single SelectField stays a native select with no popup ARIA state before
//   or after focus and a change
//
// It needs Node 22 or later, for `fetch` and `WebSocket`. Build both sites
// first: bash MaterialAotRazorSite/build.sh and bash MaterialAOTSite/build.sh.

import { existsSync } from 'node:fs';
import { join } from 'node:path';
import { basePathOf, check as report, findBrowser, openBrowser, pause, repo, startServer, summary } from './browser-check.mjs';

const check = (name, ok, detail) => report(name, ok, ok ? undefined : detail);

const sites = [
  { name: 'Razor', page: 'MaterialAotRazorSite/out', port: 8196, selectLabel: 'Region', autoLabel: 'Team', autoQuery: 'De' },
  { name: 'C#', page: 'MaterialAOTSite/out', port: 8197, selectLabel: 'Plan', autoLabel: 'Find a component', autoQuery: 'Ca' },
];

const HELPERS = `
  const scope = document.querySelector('.md-doc-page--active') || document;
  const visible = (el) => {
    if (!el) return false;
    const r = el.getBoundingClientRect();
    if (r.width <= 0 || r.height <= 0) return false;
    const style = getComputedStyle(el);
    return style.display !== 'none' && style.visibility !== 'hidden';
  };
  const outsidePointer = () => {
    const target = scope.querySelector('h1, h2, p') || document.body;
    target.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, cancelable: true }));
    target.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true }));
  };
`;

const page = (body) => `(() => { ${HELPERS}; ${body} })()`;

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
  await pause(220);
}

async function until(evaluate, expression, timeout = 30000) {
  const limit = Date.now() + timeout;
  while (Date.now() < limit) {
    try {
      if (await evaluate(expression)) return true;
    } catch {
      // The page can replace its execution context while it loads.
    }
    await pause(150);
  }
  return false;
}

async function openRoute(send, evaluate, url, readyExpression) {
  await send('Page.navigate', { url });
  const ready = await until(evaluate, readyExpression, 30000);
  await pause(500);
  return ready;
}

async function state(evaluate, expression) {
  await pause(260);
  return evaluate(page(expression));
}

async function checkMenu(site, send, evaluate) {
  const prefix = site.name + ': ';
  const read = `
    const anchor = scope.querySelector('.md-menu-anchor');
    const trigger = anchor?.querySelector('button');
    const menu = anchor?.querySelector('.md-menu');
    return anchor && trigger && menu ? {
      haspopup: trigger.getAttribute('aria-haspopup') || '',
      expanded: trigger.getAttribute('aria-expanded') || '',
      open: menu.classList.contains('md-menu--open'),
      role: menu.getAttribute('role') || '',
    } : null;`;
  const initial = await state(evaluate, read);
  check(
    prefix + 'Menu trigger starts closed and names its menu',
    !!initial && initial.haspopup === 'menu' && initial.expanded === 'false' && !initial.open && initial.role === 'menu',
    JSON.stringify(initial),
  );

  await evaluate(page(`scope.querySelector('.md-menu-anchor button')?.click();`));
  const opened = await state(evaluate, read);
  check(
    prefix + 'Menu trigger reports open',
    !!opened && opened.expanded === 'true' && opened.open,
    JSON.stringify(opened),
  );

  await evaluate(page(`outsidePointer();`));
  const outside = await state(evaluate, read);
  check(
    prefix + 'Menu clears aria-expanded after an outside click',
    !!outside && outside.expanded === 'false' && !outside.open,
    JSON.stringify(outside),
  );

  await evaluate(page(`scope.querySelector('.md-menu-anchor button')?.click();`));
  await pause(220);
  await pressKey(send, 'Escape', 'Escape', 27);
  const escaped = await state(evaluate, read);
  check(
    prefix + 'Menu clears aria-expanded after Escape',
    !!escaped && escaped.expanded === 'false' && !escaped.open,
    JSON.stringify(escaped),
  );

  await evaluate(page(`scope.querySelector('.md-menu-anchor button')?.click();`));
  await pause(220);
  await evaluate(page(`scope.querySelector('.md-menu-anchor .md-menu__item')?.click();`));
  const picked = await state(evaluate, read);
  check(
    prefix + 'Menu clears aria-expanded after an item pick',
    !!picked && picked.expanded === 'false' && !picked.open,
    JSON.stringify(picked),
  );
}

async function checkPopover(site, send, evaluate) {
  const prefix = site.name + ': ';
  const read = `
    const anchor = scope.querySelector('.md-popover-anchor');
    const trigger = anchor?.querySelector('button');
    const panel = anchor?.querySelector('.md-popover');
    return anchor && trigger ? {
      expanded: trigger.getAttribute('aria-expanded') || '',
      open: !!panel && panel.classList.contains('md-menu--open') && visible(panel),
    } : null;`;
  const initial = await state(evaluate, read);
  check(
    prefix + 'Popover anchor starts closed',
    !!initial && initial.expanded === 'false' && !initial.open,
    JSON.stringify(initial),
  );

  await evaluate(page(`scope.querySelector('.md-popover-anchor button')?.click();`));
  const opened = await state(evaluate, read);
  check(
    prefix + 'Popover anchor reports open',
    !!opened && opened.expanded === 'true' && opened.open,
    JSON.stringify(opened),
  );

  await evaluate(page(`outsidePointer();`));
  const outside = await state(evaluate, read);
  check(
    prefix + 'Popover clears aria-expanded after an outside click',
    !!outside && outside.expanded === 'false' && !outside.open,
    JSON.stringify(outside),
  );

  await evaluate(page(`scope.querySelector('.md-popover-anchor button')?.click();`));
  await pause(220);
  await pressKey(send, 'Escape', 'Escape', 27);
  const escaped = await state(evaluate, read);
  check(
    prefix + 'Popover clears aria-expanded after Escape',
    !!escaped && escaped.expanded === 'false' && !escaped.open,
    JSON.stringify(escaped),
  );
}

async function checkSplitButton(site, send, evaluate) {
  const prefix = site.name + ': ';
  const read = `
    const root = scope.querySelector('.md-split');
    const toggle = root?.querySelector('.md-split__toggle');
    const menu = root?.querySelector('.md-menu');
    return root && toggle ? {
      haspopup: toggle.getAttribute('aria-haspopup') || '',
      expanded: toggle.getAttribute('aria-expanded') || '',
      open: !!menu && menu.classList.contains('md-menu--open'),
    } : null;`;
  const click = () => evaluate(page(`scope.querySelector('.md-split__toggle')?.click();`));

  const initial = await state(evaluate, read);
  check(
    prefix + 'Split button toggle starts closed and names its menu',
    !!initial && initial.haspopup === 'menu' && initial.expanded === 'false' && !initial.open,
    JSON.stringify(initial),
  );

  await click();
  const opened = await state(evaluate, read);
  check(prefix + 'Split button toggle reports open', !!opened && opened.expanded === 'true' && opened.open, JSON.stringify(opened));

  await evaluate(page(`outsidePointer();`));
  const outside = await state(evaluate, read);
  check(
    prefix + 'Split button clears aria-expanded after an outside click',
    !!outside && outside.expanded === 'false' && !outside.open,
    JSON.stringify(outside),
  );

  await click();
  await pause(220);
  await pressKey(send, 'Escape', 'Escape', 27);
  const escaped = await state(evaluate, read);
  check(prefix + 'Split button clears aria-expanded after Escape', !!escaped && escaped.expanded === 'false' && !escaped.open, JSON.stringify(escaped));

  await click();
  const reopened = await state(evaluate, read);
  check(prefix + 'Split button opens again on the next click', !!reopened && reopened.expanded === 'true' && reopened.open, JSON.stringify(reopened));
  await evaluate(page(`outsidePointer();`));
  await pause(220);
}

async function checkSpeedDial(site, send, evaluate) {
  const prefix = site.name + ': ';
  const read = `
    const root = scope.querySelector('.md-speed-dial');
    const toggle = root?.querySelector('.md-speed-dial__toggle');
    return root && toggle ? {
      haspopup: toggle.getAttribute('aria-haspopup') || '',
      expanded: toggle.getAttribute('aria-expanded') || '',
      open: root.classList.contains('md-speed-dial--open'),
    } : null;`;
  const click = () => evaluate(page(`scope.querySelector('.md-speed-dial__toggle')?.click();`));

  const initial = await state(evaluate, read);
  check(
    prefix + 'Speed dial toggle starts closed',
    !!initial && initial.haspopup === 'true' && initial.expanded === 'false' && !initial.open,
    JSON.stringify(initial),
  );

  await click();
  const opened = await state(evaluate, read);
  check(prefix + 'Speed dial reports open', !!opened && opened.expanded === 'true' && opened.open, JSON.stringify(opened));

  await evaluate(page(`outsidePointer();`));
  const outside = await state(evaluate, read);
  check(
    prefix + 'Speed dial clears aria-expanded after an outside click',
    !!outside && outside.expanded === 'false' && !outside.open,
    JSON.stringify(outside),
  );

  await click();
  const reopened = await state(evaluate, read);
  check(prefix + 'Speed dial opens again on the first click after close', !!reopened && reopened.expanded === 'true' && reopened.open, JSON.stringify(reopened));

  await pressKey(send, 'Escape', 'Escape', 27);
  const escaped = await state(evaluate, read);
  check(
    prefix + 'Speed dial clears aria-expanded after Escape',
    !!escaped && escaped.expanded === 'false' && !escaped.open,
    JSON.stringify(escaped),
  );

  await click();
  const afterEscape = await state(evaluate, read);
  check(prefix + 'Speed dial opens again after Escape', !!afterEscape && afterEscape.expanded === 'true' && afterEscape.open, JSON.stringify(afterEscape));
  await evaluate(page(`outsidePointer();`));
  await pause(220);
}

async function checkSingleAutocomplete(site, send, evaluate) {
  const prefix = site.name + ': ';
  const label = JSON.stringify(site.autoLabel);
  const query = JSON.stringify(site.autoQuery);
  const read = `
    const root = Array.from(scope.querySelectorAll('.md-combo')).find((item) =>
      (item.querySelector('.md-field__label')?.textContent || '').trim() === ${label});
    const input = root?.querySelector('input.md-field__input');
    const active = input?.getAttribute('aria-activedescendant') || '';
    const option = active ? document.getElementById(active) : null;
    return root && input ? {
      role: input.getAttribute('role') || '',
      haspopup: input.getAttribute('aria-haspopup') || '',
      expanded: input.getAttribute('aria-expanded') || '',
      active,
      activeRole: option?.getAttribute('role') || '',
      activeVisible: visible(option),
      open: root.classList.contains('md-combo--open'),
    } : null;`;
  const typeQuery = () => evaluate(page(`
    const root = Array.from(scope.querySelectorAll('.md-combo')).find((item) =>
      (item.querySelector('.md-field__label')?.textContent || '').trim() === ${label});
    const input = root?.querySelector('input.md-field__input');
    if (!input) return;
    input.focus();
    const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set;
    setter.call(input, ${query});
    input.dispatchEvent(new Event('input', { bubbles: true }));`));

  const initial = await state(evaluate, read);
  check(
    prefix + 'Single Autocomplete input is a closed combobox',
    !!initial && initial.role === 'combobox' && initial.haspopup === 'listbox' && initial.expanded === 'false' && !initial.open && initial.active === '',
    JSON.stringify(initial),
  );

  await typeQuery();
  const typed = await state(evaluate, read);
  check(prefix + 'Single Autocomplete opens when the user types', !!typed && typed.expanded === 'true' && typed.open, JSON.stringify(typed));

  await pressKey(send, 'ArrowDown', 'ArrowDown', 40);
  const active = await state(evaluate, read);
  check(
    prefix + 'Single Autocomplete publishes an active option on ArrowDown',
    !!active && active.expanded === 'true' && active.active !== '' && active.activeRole === 'option' && active.activeVisible,
    JSON.stringify(active),
  );

  await pressKey(send, 'Escape', 'Escape', 27);
  const escaped = await state(evaluate, read);
  check(
    prefix + 'Single Autocomplete closes and clears active ARIA after Escape',
    !!escaped && escaped.expanded === 'false' && !escaped.open && escaped.active === '',
    JSON.stringify(escaped),
  );

  await typeQuery();
  await pause(220);
  await pressKey(send, 'ArrowDown', 'ArrowDown', 40);
  await evaluate(page(`outsidePointer();`));
  const outside = await state(evaluate, read);
  check(
    prefix + 'Single Autocomplete closes and clears active ARIA after an outside click',
    !!outside && outside.expanded === 'false' && !outside.open && outside.active === '',
    JSON.stringify(outside),
  );
}

async function checkSingleSelectField(site, evaluate) {
  const prefix = site.name + ': ';
  const label = JSON.stringify(site.selectLabel);
  const read = `
    const field = Array.from(scope.querySelectorAll('.md-field')).find((item) =>
      (item.querySelector('.md-field__label')?.textContent || '').trim() === ${label});
    const select = field?.querySelector('select.md-field__input');
    return field && select ? {
      tag: select.tagName.toLowerCase(),
      visible: visible(select),
      expanded: select.getAttribute('aria-expanded') || '',
      active: select.getAttribute('aria-activedescendant') || '',
      role: select.getAttribute('role') || '',
      combo: field.classList.contains('md-combo'),
      hasExpanded: select.hasAttribute('aria-expanded'),
      hasActive: select.hasAttribute('aria-activedescendant'),
    } : null;`;
  const clean = (state) =>
    !!state && state.tag === 'select' && state.visible && !state.combo
    && !state.hasExpanded && !state.hasActive && state.expanded === '' && state.active === '' && state.role === '';
  const initial = await evaluate(page(read));

  await evaluate(page(`
    const field = Array.from(scope.querySelectorAll('.md-field')).find((item) =>
      (item.querySelector('.md-field__label')?.textContent || '').trim() === ${label});
    const select = field?.querySelector('select.md-field__input');
    select?.focus();
    if (select && select.options.length > 0) {
      select.selectedIndex = Math.min(1, select.options.length - 1);
      select.dispatchEvent(new Event('change', { bubbles: true }));
    }
    select?.blur();`));
  const after = await state(evaluate, read);
  check(
    prefix + 'Single SelectField is a native select with no popup ARIA state before or after focus and change',
    clean(initial) && clean(after),
    JSON.stringify({ initial, after }),
  );
}

async function main() {
  for (const site of sites) {
    if (!existsSync(join(repo, site.page, 'index.html'))) {
      console.error('No built page in ' + join(repo, site.page) + '. Build both sites first.');
      process.exit(2);
    }
  }

  const browserPath = findBrowser();
  if (!browserPath) {
    console.error('No Chrome, Chromium or Edge found. Pass one with --chrome <path>.');
    process.exit(2);
  }

  const browser = await openBrowser(browserPath, 'material-popups-');
  const { send, evaluate } = browser;

  try {
    for (const site of sites) {
      const basePath = basePathOf(site.page);
      const started = await startServer(site.page, site.port, basePath);
      const base = started.base.replace(/\/$/, '') + basePath;
      try {
        const menuReady = await openRoute(send, evaluate, base + 'components/menu', page(`
          return !!scope?.querySelector('.md-menu-anchor .md-menu[role="menu"]');`));
        if (!menuReady) check(site.name + ': Menu page loads', false);
        else await checkMenu(site, send, evaluate);

        const popoverReady = await openRoute(send, evaluate, base + 'components/popover', page(`
          return !!scope?.querySelector('.md-popover-anchor button');`));
        if (!popoverReady) check(site.name + ': Popover page loads', false);
        else await checkPopover(site, send, evaluate);

        const splitReady = await openRoute(send, evaluate, base + 'components/split-button', page(`
          return !!scope?.querySelector('.md-split .md-split__toggle');`));
        if (!splitReady) check(site.name + ': Split button page loads', false);
        else await checkSplitButton(site, send, evaluate);

        const dialReady = await openRoute(send, evaluate, base + 'components/speed-dial', page(`
          return !!scope?.querySelector('.md-speed-dial .md-speed-dial__toggle');`));
        if (!dialReady) check(site.name + ': Speed dial page loads', false);
        else await checkSpeedDial(site, send, evaluate);

        const autoReady = await openRoute(send, evaluate, base + 'components/autocomplete', page(`
          const label = ${JSON.stringify(site.autoLabel)};
          return Array.from(scope?.querySelectorAll('.md-combo') || []).some((item) =>
            (item.querySelector('.md-field__label')?.textContent || '').trim() === label);`));
        if (!autoReady) check(site.name + ': Autocomplete page loads', false);
        else await checkSingleAutocomplete(site, send, evaluate);

        const selectReady = await openRoute(send, evaluate, base + 'components/select-field', page(`
          const label = ${JSON.stringify(site.selectLabel)};
          return Array.from(scope?.querySelectorAll('.md-field') || []).some((item) =>
            (item.querySelector('.md-field__label')?.textContent || '').trim() === label);`));
        if (!selectReady) check(site.name + ': SelectField page loads', false);
        else await checkSingleSelectField(site, evaluate);
      } finally {
        started.server.kill();
      }
    }
  } finally {
    await browser.close();
  }

  summary();
}

try {
  await main();
} catch (error) {
  console.error('FAIL ' + (error?.stack || error));
  process.exitCode = 1;
}
