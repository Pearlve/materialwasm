// Checks the Razor Dialog close options on the built .razor site in a browser.
// It opens the dialog control page and checks that:
// - the default dialog closes on Escape, on a click behind it and on its
//   DialogAction
// - a dialog with CloseOnEscape=false stays open on Escape and still closes on
//   outside click and on its DialogAction
// - a dialog with CloseOnOutsideClick=false stays open on outside click and
//   still closes on Escape and on its DialogAction
// - a dialog with both false stays open on Escape and outside click, and closes
//   on its DialogAction
// - FixedHeader and FixedFooter keep the title and actions in view while the
//   dialog body scrolls
// - Header and Footer templates replace the title and actions markup, and the
//   dialog, custom header heading and footer action keep accessible names
// - a dialog moves focus inside on open and returns focus to its opener when it
//   closes
// - DialogHost passes FixedHeader and FixedFooter to its service dialog, and
//   Show overrides them per call when given
// - DialogHost.Show returns the picked action, runs each action handler before
//   it closes, waits for async handlers, and returns null on Escape
// - DialogHost.Show renders custom body markup and reads a form field
// - DialogHost.Show overrides Size, CloseOnEscape and CloseOnOutsideClick for one call
// - SnackbarHost.Show runs its action handler and uses its per-call duration
// - SnackbarHost.Show awaits an async action handler before the message closes
// - a second SnackbarHost.Show replaces an open snackbar and its new timer
//   outlives the old timer
// - in the dark scheme the dialog stays white, and its title, body and action
//   label meet the WCAG AA text contrast ratio
//
//   node check-dialog.mjs
//   node check-dialog.mjs --chrome <path>
//
// It needs Node 22 or later, for `fetch` and `WebSocket`, and a browser of its
// own: Chromium, Chrome or Edge. It speaks to that browser over the DevTools
// protocol, so no package is installed. It serves the built page with serve.js:
//   MaterialAotRazorSite/out/
// Build the page first: bash MaterialAotRazorSite/build.sh.

import { existsSync } from 'node:fs';
import { join } from 'node:path';
import { basePathOf, check, findBrowser, openBrowser, pause, repo, startServer, summary } from './browser-check.mjs';

const pageDir = join(repo, 'MaterialAotRazorSite', 'out');
const route = 'components/dialog';
const minimumContrast = 4.5;

const parseRgb = (text) => (String(text).match(/[\d.]+/g) || []).slice(0, 3).map(Number);
const luminance = (rgb) => {
  const channels = rgb.map((value) => {
    const part = value / 255;
    return part <= 0.04045 ? part / 12.92 : Math.pow((part + 0.055) / 1.055, 2.4);
  });
  return 0.2126 * channels[0] + 0.7152 * channels[1] + 0.0722 * channels[2];
};
const contrast = (foreground, background) => {
  const a = luminance(parseRgb(foreground));
  const b = luminance(parseRgb(background));
  const high = Math.max(a, b);
  const low = Math.min(a, b);
  return (high + 0.05) / (low + 0.05);
};

async function main() {
  if (!existsSync(join(pageDir, 'index.html'))) {
    console.error('No built .razor page in ' + pageDir + '. Build it first: bash MaterialAotRazorSite/build.sh');
    process.exit(2);
  }
  const browserPath = findBrowser();
  if (!browserPath) {
    console.error('No Chrome, Chromium or Edge found. Pass one with --chrome <path>.');
    process.exit(2);
  }

  const basePath = basePathOf(pageDir);
  const started = await startServer(pageDir, 8157, basePath);
  const server = started.server;
  const siteRoot = started.base.replace(/\/$/, '') + basePath;
  const pageUrl = siteRoot + route;
  let browser = null;

  try {
    browser = await openBrowser(browserPath, 'material-dialog-');
    const { send, evaluate } = browser;
    await send('DOM.enable');
    await send('Accessibility.enable');

    const until = async (expression, timeout = 30000) => {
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
    };

    const activeDialog = (title) => `Array.from(document.querySelectorAll('dialog.md-dialog[data-open][open]')).find(d => d.getBoundingClientRect().width > 0 && d.getAttribute('aria-label') === ${JSON.stringify(title)})`;

    const openDialog = async (buttonText, title) => {
      const clicked = await evaluate(`(() => {
        const button = Array.from(document.querySelectorAll('button')).find(b => b.textContent.trim() === ${JSON.stringify(buttonText)} && b.getBoundingClientRect().width > 0);
        if (!button) return false;
        button.click();
        return true;
      })()`);
      if (!clicked) return false;
      return until(`!!(${activeDialog(title)})`);
    };

    const isOpen = (title) => evaluate(`!!(${activeDialog(title)})`);
    const waitClosed = (title) => until(`!(${activeDialog(title)})`);

    const clickButton = (buttonText) => evaluate(`(() => {
      const button = Array.from(document.querySelectorAll('button')).find(b => b.textContent.trim() === ${JSON.stringify(buttonText)} && b.getBoundingClientRect().width > 0);
      if (!button) return false;
      button.click();
      return true;
    })()`);

    const clickRealButton = async (buttonText) => {
      const point = await evaluate(`(() => {
        const button = Array.from(document.querySelectorAll('button')).find(b => b.textContent.trim() === ${JSON.stringify(buttonText)} && b.getBoundingClientRect().width > 0);
        if (!button) return null;
        window.__clickedButton = button;
        button.scrollIntoView({ block: 'center', inline: 'center' });
        const rect = button.getBoundingClientRect();
        if (rect.width <= 0 || rect.height <= 0) return null;
        return { x: rect.left + rect.width / 2, y: rect.top + rect.height / 2 };
      })()`);
      if (!point) return false;
      await send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: point.x, y: point.y });
      await send('Input.dispatchMouseEvent', { type: 'mousePressed', x: point.x, y: point.y, button: 'left', buttons: 1, clickCount: 1 });
      await send('Input.dispatchMouseEvent', { type: 'mouseReleased', x: point.x, y: point.y, button: 'left', buttons: 0, clickCount: 1 });
      return true;
    };

    const axName = async (selector, role) => {
      const { root } = await send('DOM.getDocument', { depth: 0 });
      const { nodeId } = await send('DOM.querySelector', { nodeId: root.nodeId, selector });
      if (!nodeId) return null;
      const { nodes } = await send('Accessibility.getPartialAXTree', { nodeId, fetchRelatives: false });
      const pick = nodes.find((node) => !node.ignored && node.role && node.role.value === role)
        || nodes.find((node) => !node.ignored)
        || nodes[0];
      return pick ? { role: pick.role?.value || '', name: pick.name?.value || '', ignored: !!pick.ignored } : null;
    };

    const activeFocus = () => evaluate(`(() => {
      const active = document.activeElement;
      const opener = window.__clickedButton;
      return {
        ok: !!active && !!opener && active === opener,
        active: active ? active.tagName.toLowerCase() + (typeof active.className === 'string' && active.className ? '.' + active.className.split(/\\s+/)[0] : '') : 'none',
        opener: opener ? opener.tagName.toLowerCase() : 'none',
      };
    })()`);

    const snackbar = (message) => `Array.from((document.querySelector('#feedback') || document).querySelectorAll('.md-snackbar')).find(s => s.querySelector('.md-snackbar__message')?.textContent.trim() === ${JSON.stringify(message)})`;
    const snackbarOpen = (message) => `(() => {
      const bar = ${snackbar(message)};
      return !!bar && bar.classList.contains('md-snackbar--open');
    })()`;

    const closeByAction = async (title) => {
      const clicked = await evaluate(`(() => {
        const dialog = ${activeDialog(title)};
        if (!dialog) return false;
        const action = Array.from(dialog.querySelectorAll('.md-dialog__actions button')).find(b => b.textContent.trim() === 'Close');
        if (!action) return false;
        action.click();
        return true;
      })()`);
      if (!clicked) return false;
      return waitClosed(title);
    };

    const attributes = (title) => evaluate(`(() => {
      const dialog = ${activeDialog(title)};
      if (!dialog) return null;
      return {
        escape: dialog.getAttribute('data-close-on-escape'),
        outside: dialog.getAttribute('data-close-on-outside-click'),
        closedby: dialog.getAttribute('closedby'),
        fixedHeader: dialog.classList.contains('md-dialog--fixed-header'),
        fixedFooter: dialog.classList.contains('md-dialog--fixed-footer'),
      };
    })()`);

    const pressEscape = async () => {
      await send('Input.dispatchKeyEvent', { type: 'rawKeyDown', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 });
      await send('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 });
      await pause(500);
    };

    const clickOutside = async () => {
      await send('Input.dispatchMouseEvent', { type: 'mousePressed', x: 12, y: 12, button: 'left', buttons: 1, clickCount: 1 });
      await send('Input.dispatchMouseEvent', { type: 'mouseReleased', x: 12, y: 12, button: 'left', buttons: 0, clickCount: 1 });
      await pause(500);
    };

    await send('Page.navigate', { url: pageUrl });
    const ready = await until("Array.from(document.querySelectorAll('button')).some(b => b.textContent.trim() === 'Open the dialog' && b.getBoundingClientRect().width > 0)");
    check('dialog control page is ready', ready);
    if (!ready) return;

    // Default: Escape, outside click and the dialog action all close it.
    const defaultTitle = 'Rename the file';
    check('default dialog opens', await clickRealButton('Open the dialog') && await until(`!!(${activeDialog(defaultTitle)})`));
    const openFocus = await evaluate(`(() => {
      const dialog = ${activeDialog(defaultTitle)};
      const active = document.activeElement;
      return {
        inside: !!dialog && !!active && dialog.contains(active),
        active: active ? active.tagName.toLowerCase() + (typeof active.className === 'string' && active.className ? '.' + active.className.split(/\\s+/)[0] : '') : 'none',
      };
    })()`);
    check('dialog moves focus inside on open', openFocus && openFocus.inside, JSON.stringify(openFocus));
    const defaults = await attributes(defaultTitle);
    check(
      'default dialog allows Escape and outside click',
      defaults && defaults.escape === 'true' && defaults.outside === 'true' && defaults.closedby === null
        && defaults.fixedHeader === false && defaults.fixedFooter === false,
      JSON.stringify(defaults),
    );
    await pressEscape();
    check('default: Escape closes the dialog', await waitClosed(defaultTitle));
    await until('(() => { const active = document.activeElement; return !!active && active === window.__clickedButton; })()', 3000);
    const escapeFocus = await activeFocus();
    check('focus returns to the opener after Escape', escapeFocus.ok, JSON.stringify(escapeFocus));

    check('default dialog opens again', await openDialog('Open the dialog', defaultTitle));
    await clickOutside();
    check('default: outside click closes the dialog', await waitClosed(defaultTitle));

    check('default dialog opens for its action', await clickRealButton('Open the dialog') && await until(`!!(${activeDialog(defaultTitle)})`));
    check('default: DialogAction closes the dialog', await closeByAction(defaultTitle));
    await until('(() => { const active = document.activeElement; return !!active && active === window.__clickedButton; })()', 3000);
    const actionFocus = await activeFocus();
    check('focus returns to the opener after DialogAction', actionFocus.ok, JSON.stringify(actionFocus));

    // CloseOnEscape=false: Escape holds it open, outside click and the action close it.
    const escapeTitle = 'Holds on Escape';
    check('Escape-held dialog opens', await openDialog('Open Escape-held dialog', escapeTitle));
    const escapeAttrs = await attributes(escapeTitle);
    check(
      'CloseOnEscape=false renders closedby none',
      escapeAttrs && escapeAttrs.escape === 'false' && escapeAttrs.outside === 'true' && escapeAttrs.closedby === 'none',
      JSON.stringify(escapeAttrs),
    );
    await pressEscape();
    check('CloseOnEscape=false: Escape keeps the dialog open', await isOpen(escapeTitle));
    await clickOutside();
    check('CloseOnEscape=false: outside click closes the dialog', await waitClosed(escapeTitle));

    check('Escape-held dialog opens again', await openDialog('Open Escape-held dialog', escapeTitle));
    check('CloseOnEscape=false: DialogAction closes the dialog', await closeByAction(escapeTitle));

    // CloseOnOutsideClick=false: outside click holds it open, Escape and the action close it.
    const clickTitle = 'Holds on outside click';
    check('click-held dialog opens', await openDialog('Open click-held dialog', clickTitle));
    const clickAttrs = await attributes(clickTitle);
    check(
      'CloseOnOutsideClick=false keeps Escape enabled',
      clickAttrs && clickAttrs.escape === 'true' && clickAttrs.outside === 'false' && clickAttrs.closedby === null,
      JSON.stringify(clickAttrs),
    );
    await clickOutside();
    check('CloseOnOutsideClick=false: outside click keeps the dialog open', await isOpen(clickTitle));
    await pressEscape();
    check('CloseOnOutsideClick=false: Escape closes the dialog', await waitClosed(clickTitle));

    check('click-held dialog opens again', await openDialog('Open click-held dialog', clickTitle));
    check('CloseOnOutsideClick=false: DialogAction closes the dialog', await closeByAction(clickTitle));

    // Both false: Escape and outside click hold it open, the action closes it.
    const bothTitle = 'Holds on both';
    check('both-held dialog opens', await openDialog('Open both-held dialog', bothTitle));
    const bothAttrs = await attributes(bothTitle);
    check(
      'both options false render the matching flags',
      bothAttrs && bothAttrs.escape === 'false' && bothAttrs.outside === 'false' && bothAttrs.closedby === 'none',
      JSON.stringify(bothAttrs),
    );
    await pressEscape();
    check('both false: Escape keeps the dialog open', await isOpen(bothTitle));
    await clickOutside();
    check('both false: outside click keeps the dialog open', await isOpen(bothTitle));
    check('both false: DialogAction closes the dialog', await closeByAction(bothTitle));

    // FixedHeader and FixedFooter: title and actions stay in view while the body scrolls.
    const fixedTitle = 'Fixed header and footer';
    check('fixed dialog opens', await openDialog('Open fixed dialog', fixedTitle));
    await pause(300);
    const fixed = await evaluate(`(() => {
      const dialog = ${activeDialog(fixedTitle)};
      if (!dialog) return null;
      const header = dialog.querySelector('.md-dialog__header');
      const title = dialog.querySelector('.md-dialog__title');
      const actions = dialog.querySelector('.md-dialog__actions');
      const titleBefore = title.getBoundingClientRect().top;
      const actionsBefore = actions.getBoundingClientRect().bottom;
      const scrollable = dialog.scrollHeight > dialog.clientHeight;
      dialog.scrollTop = dialog.scrollHeight;
      return {
        headerClass: dialog.classList.contains('md-dialog--fixed-header'),
        footerClass: dialog.classList.contains('md-dialog--fixed-footer'),
        headerPosition: getComputedStyle(header).position,
        actionsPosition: getComputedStyle(actions).position,
        modal: dialog.matches(':modal'),
        beforeContent: getComputedStyle(dialog, '::before').content,
        headerLeftGap: Math.abs(header.getBoundingClientRect().left - dialog.getBoundingClientRect().left),
        headerWidthGap: Math.abs(header.getBoundingClientRect().width - dialog.clientWidth),
        scrollable,
        scrollTop: dialog.scrollTop,
        titleShift: Math.abs(title.getBoundingClientRect().top - titleBefore),
        actionsShift: Math.abs(actions.getBoundingClientRect().bottom - actionsBefore),
      };
    })()`);
    check(
      'FixedHeader and FixedFooter mark the header and actions sticky',
      fixed && fixed.headerClass && fixed.footerClass && fixed.headerPosition === 'sticky' && fixed.actionsPosition === 'sticky',
      JSON.stringify(fixed),
    );
    check(
      'modal dialog uses the native backdrop and no ::before overlay',
      fixed && fixed.modal && fixed.beforeContent === 'none',
      JSON.stringify(fixed),
    );
    check(
      'fixed dialog header spans the full dialog width',
      fixed && fixed.headerLeftGap <= 1 && fixed.headerWidthGap <= 1,
      JSON.stringify(fixed),
    );
    check(
      'fixed dialog body scrolls while the title and actions stay in view',
      fixed && fixed.scrollable && fixed.scrollTop > 0 && fixed.titleShift <= 1 && fixed.actionsShift <= 1,
      JSON.stringify(fixed),
    );
    check('fixed dialog: DialogAction closes the dialog', await closeByAction(fixedTitle));

    // Header and Footer templates replace the title heading and actions row.
    const templateTitle = 'Template dialog';
    check('template dialog opens', await openDialog('Open template dialog', templateTitle));
    const template = await evaluate(`(() => {
      const dialog = ${activeDialog(templateTitle)};
      if (!dialog) return null;
      const header = dialog.querySelector('.md-dialog__header');
      const footer = dialog.querySelector('.md-dialog__actions');
      const titles = Array.from(dialog.querySelectorAll('.md-dialog__title'));
      return {
        headerText: header ? header.textContent.trim() : '',
        footerText: footer ? footer.textContent.trim() : '',
        headerInHeader: !!(header && header.querySelector('.md-dialog__title')),
        titleCount: titles.length,
        titleText: titles.map((title) => title.textContent.trim()).join('|'),
        bodyText: (dialog.querySelector('.md-dialog__body')?.textContent || '').trim(),
      };
    })()`);
    check(
      'Header template replaces the Title heading',
      template && template.headerInHeader && template.titleCount === 1 && template.titleText === 'Template header' && template.headerText === 'Template header',
      JSON.stringify(template),
    );
    check(
      'Footer template replaces the Actions row and keeps the body',
      template && template.footerText.includes('Any footer markup') && template.footerText.includes('Close') && template.bodyText.includes('header and footer templates'),
      JSON.stringify(template),
    );
    const templateNames = {
      dialog: await axName(`dialog.md-dialog[aria-label="${templateTitle}"]`, 'dialog'),
      heading: await axName(`dialog.md-dialog[aria-label="${templateTitle}"] .md-dialog__header h2`, 'heading'),
      action: await axName(`dialog.md-dialog[aria-label="${templateTitle}"] .md-dialog__actions button`, 'button'),
    };
    check('template dialog keeps an accessible name from Title', templateNames.dialog && templateNames.dialog.name === templateTitle, JSON.stringify(templateNames.dialog));
    check('template header heading has an accessible name', templateNames.heading && templateNames.heading.name === 'Template header', JSON.stringify(templateNames.heading));
    check('template footer action has an accessible name', templateNames.action && templateNames.action.name === 'Close', JSON.stringify(templateNames.action));
    check('template dialog: footer click closes the dialog', await closeByAction(templateTitle));

    // Dark scheme: the dialog stays white and its text meets WCAG AA contrast.
    const themeButton = await evaluate(`(() => {
      const button = document.querySelector('.md-app-bar button[aria-label="Switch to dark theme"]');
      if (!button) return false;
      button.click();
      return true;
    })()`);
    check('dark scheme switch is available', themeButton && await until('document.documentElement.dataset.theme === "dark"'));
    check('dark scheme dialog opens', await openDialog('Open the dialog', defaultTitle));
    const dark = await evaluate(`(() => {
      const dialog = ${activeDialog(defaultTitle)};
      if (!dialog) return null;
      const title = dialog.querySelector('.md-dialog__title');
      const body = dialog.querySelector('.md-dialog__body');
      const action = dialog.querySelector('.md-dialog__actions button');
      const style = getComputedStyle(dialog);
      return {
        scheme: document.documentElement.dataset.theme || '',
        colorScheme: style.colorScheme,
        background: style.backgroundColor,
        titleColor: title ? getComputedStyle(title).color : '',
        bodyColor: body ? getComputedStyle(body).color : '',
        actionColor: action ? getComputedStyle(action).color : '',
        actionBackground: action ? getComputedStyle(action).backgroundColor : '',
      };
    })()`);
    check('dark scheme keeps the dialog background white', !!dark && dark.scheme === 'dark' && dark.colorScheme === 'light' && dark.background === 'rgb(255, 255, 255)', JSON.stringify(dark));
    const titleRatio = dark ? contrast(dark.titleColor, dark.background) : 0;
    const bodyRatio = dark ? contrast(dark.bodyColor, dark.background) : 0;
    const actionRatio = dark ? contrast(dark.actionColor, dark.actionBackground) : 0;
    check('dark scheme title contrast meets AA', titleRatio >= minimumContrast, titleRatio.toFixed(2) + ':1 ' + JSON.stringify(dark && dark.titleColor));
    check('dark scheme body contrast meets AA', bodyRatio >= minimumContrast, bodyRatio.toFixed(2) + ':1 ' + JSON.stringify(dark && dark.bodyColor));
    check('dark scheme action label contrast meets AA', actionRatio >= minimumContrast, actionRatio.toFixed(2) + ':1 ' + JSON.stringify(dark && dark.actionColor) + ' on ' + JSON.stringify(dark && dark.actionBackground));
    check('dark scheme DialogAction closes the dialog', await closeByAction(defaultTitle));

    // DialogHost passes FixedHeader and FixedFooter to its service dialog.
    await send('Page.navigate', { url: siteRoot + 'feedback' });
    const feedbackReady = await until("Array.from(document.querySelectorAll('button')).some(b => b.textContent.trim() === 'Open a dialog' && b.getBoundingClientRect().width > 0)");
    check('feedback page is ready for the service dialog', feedbackReady);
    if (feedbackReady) {
      const serviceTitle = 'Publish the site?';
      check('service dialog opens', await openDialog('Open a dialog', serviceTitle));
      const service = await evaluate(`(() => {
        const dialog = ${activeDialog(serviceTitle)};
        if (!dialog) return null;
        const header = dialog.querySelector('.md-dialog__header');
        const actions = dialog.querySelector('.md-dialog__actions');
        return {
          headerClass: dialog.classList.contains('md-dialog--fixed-header'),
          footerClass: dialog.classList.contains('md-dialog--fixed-footer'),
          headerPosition: header ? getComputedStyle(header).position : '',
          actionsPosition: actions ? getComputedStyle(actions).position : '',
        };
      })()`);
      check(
        'DialogHost applies FixedHeader and FixedFooter to service dialogs',
        service && service.headerClass && service.footerClass && service.headerPosition === 'sticky' && service.actionsPosition === 'sticky',
        JSON.stringify(service),
      );
      const serviceClosed = await evaluate(`(() => {
        const dialog = ${activeDialog(serviceTitle)};
        if (!dialog) return false;
        const action = dialog.querySelector('.md-dialog__actions button');
        if (!action) return false;
        action.click();
        return true;
      })()`);
      check('service dialog: footer action closes the dialog', serviceClosed && await waitClosed(serviceTitle));
      check('service dialog returns the picked action', await until("document.querySelector('#service-result')?.textContent === 'Publish'"));

      const plainTitle = 'Quick note';
      check('plain service dialog opens', await openDialog('Open a plain dialog', plainTitle));
      const plain = await evaluate(`(() => {
        const dialog = ${activeDialog(plainTitle)};
        if (!dialog) return null;
        const header = dialog.querySelector('.md-dialog__header');
        const actions = dialog.querySelector('.md-dialog__actions');
        return {
          headerClass: dialog.classList.contains('md-dialog--fixed-header'),
          footerClass: dialog.classList.contains('md-dialog--fixed-footer'),
          headerPosition: header ? getComputedStyle(header).position : '',
          actionsPosition: actions ? getComputedStyle(actions).position : '',
        };
      })()`);
      check(
        'Show overrides FixedHeader and FixedFooter for one service dialog',
        plain && !plain.headerClass && !plain.footerClass && plain.headerPosition === 'static' && plain.actionsPosition === 'static',
        JSON.stringify(plain),
      );
      const plainClosed = await evaluate(`(() => {
        const dialog = ${activeDialog(plainTitle)};
        if (!dialog) return false;
        const action = dialog.querySelector('.md-dialog__actions button');
        if (!action) return false;
        action.click();
        return true;
      })()`);
      check('plain service dialog: footer action closes the dialog', plainClosed && await waitClosed(plainTitle));
      check('plain service dialog returns the picked action', await until("document.querySelector('#service-result')?.textContent === 'Dismiss'"));

      const heldTitle = 'Short wait';
      check('held service dialog opens', await openDialog('Open a held dialog', heldTitle));
      const held = await evaluate(`(() => {
        const dialog = ${activeDialog(heldTitle)};
        if (!dialog) return null;
        return {
          escape: dialog.getAttribute('data-close-on-escape'),
          outside: dialog.getAttribute('data-close-on-outside-click'),
          closedby: dialog.getAttribute('closedby'),
          sizeLarge: dialog.classList.contains('md-size--large'),
        };
      })()`);
      check(
        'Show overrides Size, CloseOnEscape and CloseOnOutsideClick for one call',
        held && held.escape === 'false' && held.outside === 'false' && held.closedby === 'none' && held.sizeLarge,
        JSON.stringify(held),
      );
      await pressEscape();
      check('held service dialog ignores Escape', await isOpen(heldTitle));
      await clickOutside();
      check('held service dialog ignores outside click', await isOpen(heldTitle));
      const heldClosed = await evaluate(`(() => {
        const dialog = ${activeDialog(heldTitle)};
        if (!dialog) return false;
        const action = dialog.querySelector('.md-dialog__actions button');
        if (!action) return false;
        action.click();
        return true;
      })()`);
      check('held service dialog action closes the dialog', heldClosed && await waitClosed(heldTitle));
      check('held service dialog returns the picked action', await until("document.querySelector('#service-result')?.textContent === 'Dismiss'"));

      const choiceTitle = 'Choose an action';
      check('choice service dialog opens', await openDialog('Open a choice dialog', choiceTitle));
      const choiceLabels = await evaluate(`(() => {
        const dialog = ${activeDialog(choiceTitle)};
        if (!dialog) return null;
        return Array.from(dialog.querySelectorAll('.md-dialog__actions button')).map((button) => button.textContent.trim());
      })()`);
      check('choice service dialog shows both actions', choiceLabels && choiceLabels.join('|') === 'Cancel|Publish', JSON.stringify(choiceLabels));
      const choiceClicked = await evaluate(`(() => {
        const dialog = ${activeDialog(choiceTitle)};
        if (!dialog) return false;
        const action = Array.from(dialog.querySelectorAll('.md-dialog__actions button')).find((button) => button.textContent.trim() === 'Publish');
        if (!action) return false;
        action.click();
        return true;
      })()`);
      check('choice service dialog action starts its handler', choiceClicked && await until("document.querySelector('#service-handler')?.textContent === 'started'"));
      check('choice service dialog stays open while the async handler runs', await isOpen(choiceTitle));
      check('choice service dialog closes after the async handler', await waitClosed(choiceTitle));
      check('choice service dialog returns the picked action', await until("document.querySelector('#service-result')?.textContent === 'Publish'"));
      check('choice service dialog runs its action handler to the end', await until("document.querySelector('#service-handler')?.textContent === 'finished'"));

      check('choice service dialog opens again for Cancel', await openDialog('Open a choice dialog', choiceTitle));
      const cancelClicked = await evaluate(`(() => {
        const dialog = ${activeDialog(choiceTitle)};
        if (!dialog) return false;
        const action = Array.from(dialog.querySelectorAll('.md-dialog__actions button')).find((button) => button.textContent.trim() === 'Cancel');
        if (!action) return false;
        action.click();
        return true;
      })()`);
      check('choice service dialog Cancel closes the dialog', cancelClicked && await waitClosed(choiceTitle));
      check('choice service dialog Cancel returns without a handler', await until("document.querySelector('#service-result')?.textContent === 'Cancel' && document.querySelector('#service-handler')?.textContent === 'none'"));

      const formTitle = 'Project name';
      check('form service dialog opens', await openDialog('Open a form dialog', formTitle));
      const form = await evaluate(`(() => {
        const dialog = ${activeDialog(formTitle)};
        if (!dialog) return null;
        const body = dialog.querySelector('.md-dialog__body');
        const input = body ? body.querySelector('input') : null;
        return {
          text: body ? body.textContent.trim() : '',
          input: input ? input.value : '',
          actions: Array.from(dialog.querySelectorAll('.md-dialog__actions button')).map((button) => button.textContent.trim()),
        };
      })()`);
      check(
        'form service dialog shows custom markup and the field',
        form && form.text.includes('Type a project name.') && form.input === 'Apollo' && form.actions.join('|') === 'Cancel|Confirm',
        JSON.stringify(form),
      );
      const formCancelClicked = await evaluate(`(() => {
        const dialog = ${activeDialog(formTitle)};
        if (!dialog) return false;
        const action = Array.from(dialog.querySelectorAll('.md-dialog__actions button')).find((button) => button.textContent.trim() === 'Cancel');
        if (!action) return false;
        action.click();
        return true;
      })()`);
      check('form service dialog Cancel closes the dialog', formCancelClicked && await waitClosed(formTitle));
      check('form service dialog Cancel returns without a handler', await until("document.querySelector('#service-result')?.textContent === 'Cancel' && document.querySelector('#service-handler')?.textContent === 'none'"));

      check('form service dialog opens again for Confirm', await openDialog('Open a form dialog', formTitle));
      const formTyped = await evaluate(`(() => {
        const dialog = ${activeDialog(formTitle)};
        const input = dialog ? dialog.querySelector('.md-dialog__body input') : null;
        if (!input) return false;
        const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set;
        setter.call(input, 'Zephyr');
        input.dispatchEvent(new Event('input', { bubbles: true }));
        return true;
      })()`);
      check('form service dialog accepts field input', formTyped);
      await pause(150);
      const formConfirmClicked = await evaluate(`(() => {
        const dialog = ${activeDialog(formTitle)};
        if (!dialog) return false;
        const action = Array.from(dialog.querySelectorAll('.md-dialog__actions button')).find((button) => button.textContent.trim() === 'Confirm');
        if (!action) return false;
        action.click();
        return true;
      })()`);
      check('form service dialog Confirm closes the dialog', formConfirmClicked && await waitClosed(formTitle));
      check('form service dialog Confirm returns the action and reads the field', await until("document.querySelector('#service-result')?.textContent === 'Confirm' && document.querySelector('#service-handler')?.textContent === 'confirmed Zephyr'"));

      check('service dialog opens for Escape', await openDialog('Open a dialog', serviceTitle));
      await pressEscape();
      check('service dialog: Escape closes the dialog', await waitClosed(serviceTitle));
      check('service dialog returns null on Escape', await until("document.querySelector('#service-result')?.textContent === 'dismissed'"));

      const snackMessage = 'The site is published.';
      check('service snackbar opens', await clickButton('Show a snackbar') && await until(snackbarOpen(snackMessage)));
      const snackActionClicked = await evaluate(`(() => {
        const bar = ${snackbar(snackMessage)};
        if (!bar) return false;
        const action = bar.querySelector('.md-snackbar__action');
        if (!action || action.textContent.trim() !== 'Undo') return false;
        action.click();
        return true;
      })()`);
      check('service snackbar action runs its handler', snackActionClicked && await until("document.querySelector('#snackbar-result')?.textContent === 'Undo ran.'"));
      check('service snackbar action closes the snackbar', await until(`!(${snackbarOpen(snackMessage)})`));

      const shortMessage = 'This one leaves quickly.';
      const shortOpened = await clickButton('Show a short snackbar') && await until(snackbarOpen(shortMessage));
      check('short snackbar opens', shortOpened);
      if (shortOpened) {
        const startedAt = Date.now();
        const shortClosed = await until(`!(${snackbarOpen(shortMessage)})`, 3000);
        const elapsed = Date.now() - startedAt;
        check('short snackbar hides after its per-call duration', shortClosed && elapsed < 3000, elapsed + ' ms');
      }

      const replacementMessage = 'The replacement stays longer.';
      const firstReplacementOpened = await clickButton('Show a short snackbar') && await until(snackbarOpen(shortMessage));
      check('replacement starts with the short snackbar', firstReplacementOpened);
      if (firstReplacementOpened) {
        const replacedAt = Date.now();
        const secondClicked = await clickButton('Show a longer snackbar');
        const replaced = secondClicked && await until(`(() => {
          const oldBar = ${snackbar(shortMessage)};
          const newBar = ${snackbar(replacementMessage)};
          return !(oldBar && oldBar.classList.contains('md-snackbar--open')) && !!newBar && newBar.classList.contains('md-snackbar--open');
        })()`);
        check('second SnackbarHost.Show replaces the open snackbar', replaced);
        if (replaced) {
          await pause(1100);
          const stillOpen = await evaluate(snackbarOpen(replacementMessage));
          check('old snackbar timer does not close the replacement', stillOpen);
          const closed = await until(`!(${snackbarOpen(replacementMessage)})`, 4000);
          const elapsed = Date.now() - replacedAt;
          check('replacement snackbar uses the new duration', closed && elapsed >= 1100 && elapsed < 4000, elapsed + ' ms');
        }
      }

      const asyncMessage = 'This waits for async undo.';
      check('async snackbar opens', await clickButton('Show an async snackbar') && await until(snackbarOpen(asyncMessage)));
      const asyncActionClicked = await evaluate(`(() => {
        const bar = ${snackbar(asyncMessage)};
        if (!bar) return false;
        const action = bar.querySelector('.md-snackbar__action');
        if (!action || action.textContent.trim() !== 'Undo') return false;
        action.click();
        return true;
      })()`);
      check('async snackbar action starts its handler', asyncActionClicked && await until("document.querySelector('#snackbar-result')?.textContent === 'Undo started'"));
      check('async snackbar stays open while its handler runs', await evaluate(snackbarOpen(asyncMessage)));
      check('async snackbar closes after its handler', await until(`!(${snackbarOpen(asyncMessage)})`));
      check('async snackbar handler runs to the end', await until("document.querySelector('#snackbar-result')?.textContent === 'Undo finished'"));
    }
  } finally {
    if (browser) await browser.close();
    server.kill();
  }
}

try {
  await main();
} catch (error) {
  console.error('FAIL ' + (error && error.message ? error.message : error));
  process.exitCode = 1;
}

summary();
