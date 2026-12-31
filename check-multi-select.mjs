// Checks multi-select SelectField, multi Autocomplete and Fieldset on both built
// demo sites in a headless browser.
//
//   node check-multi-select.mjs
//   node check-multi-select.mjs --chrome <path>
//
// It opens MaterialAotRazorSite/out and MaterialAOTSite/out in a headless
// Chrome, Chromium or Edge over the DevTools protocol, with no package. It
// checks:
// - SelectField multi has combobox, listbox, chip group, live status and
//   aria-multiselectable ARIA
// - a mouse pick adds a chip in pick order, and a chip remove drops it and
//   returns focus to the trigger
// - Arrow keys, Enter and Escape pick and close with aria-activedescendant
// - an outside pointer click closes the open panel and clears its ARIA state
// - the required multi field links its error with aria-required,
//   aria-invalid and aria-describedby
// - a disabled multi field marks its trigger aria-disabled, keeps it
//   focusable and disables its options and chip remove
// - Autocomplete multi keeps chips in order, honors Max, removes a chip with
//   focus and opens again, and picks with the keyboard
// - a query with no match shows the empty message and no option
// - a disabled multi Autocomplete cannot open or drop chips
// - Fieldset is a visible native fieldset with a legend and a body that groups
//   its fields
//
// It needs Node 22 or later, for `fetch` and `WebSocket`. Build both sites
// first: bash MaterialAotRazorSite/build.sh and bash MaterialAOTSite/build.sh.

import { existsSync } from 'node:fs';
import { join } from 'node:path';
import { basePathOf, check as report, findBrowser, openBrowser, pause, repo, startServer, summary } from './browser-check.mjs';

const same = (a, b) => JSON.stringify(a) === JSON.stringify(b);
const chipLabels = (chips) => chips.map((chip) => chip.label);
const check = (name, ok, detail) => report(name, ok, ok ? undefined : detail);

const sites = [
  {
    name: 'Razor',
    page: 'MaterialAotRazorSite/out',
    port: 8182,
    autocomplete: { initial: 'Design', disabledInitial: 'Design' },
  },
  {
    name: 'C#',
    page: 'MaterialAOTSite/out',
    port: 8183,
    autocomplete: { initial: 'Ada', disabledInitial: 'Ada' },
  },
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
  const labelOf = (root) => (root.querySelector('.md-field__label')?.textContent || '').trim();
  const comboByLabel = (label) => Array.from(scope.querySelectorAll('.md-combo')).find((root) => labelOf(root) === label) || null;
  const optionNodes = (root) => Array.from(root?.querySelectorAll('.md-combo__panel [role="option"]') || [])
    .filter((el) => !el.classList.contains('md-combo__item--hidden'));
  const optionText = (el) => (el?.querySelector('.md-combo__item-label')?.textContent || el?.textContent || '').trim();
  const shownOptions = (root) => optionNodes(root).filter(visible);
  const optionByText = (root, text) => optionNodes(root).find((el) => optionText(el) === text) || null;
  const chipState = (root) => Array.from(root?.querySelectorAll('.md-combo__chips .md-chip') || []).map((chip) => {
    const remove = chip.querySelector('.md-chip__remove');
    return {
      label: (chip.querySelector('.md-chip__label')?.textContent || '').trim(),
      removeLabel: remove?.getAttribute('aria-label') || '',
      removeDisabled: !!remove?.disabled,
    };
  });
  const inputOf = (root) => root?.querySelector('input.md-field__input') || null;
  const setInput = (input, value) => {
    const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set;
    setter.call(input, value);
    input.dispatchEvent(new Event('input', { bubbles: true }));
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
  await pause(140);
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

async function checkSelectField(site, send, evaluate) {
  const prefix = site.name + ': ';
  const initial = await evaluate(page(`
    const root = comboByLabel('Environments');
    const trigger = root?.querySelector('.md-select__trigger');
    const panel = root?.querySelector('.md-combo__panel');
    const group = root?.querySelector('.md-combo__chips');
    const status = root?.querySelector('.md-combo__status');
    const label = root?.querySelector('.md-field__label');
    return root && trigger && panel ? {
      rootClass: root.className,
      triggerRole: trigger.getAttribute('role'),
      triggerPopup: trigger.getAttribute('aria-haspopup'),
      triggerExpanded: trigger.getAttribute('aria-expanded'),
      triggerControls: trigger.getAttribute('aria-controls'),
      triggerLabelledby: trigger.getAttribute('aria-labelledby'),
      labelId: label?.id || '',
      labelText: (label?.textContent || '').trim(),
      panelId: panel.id,
      panelRole: panel.getAttribute('role'),
      panelMulti: panel.getAttribute('aria-multiselectable'),
      panelVisible: visible(panel),
      groupRole: group?.getAttribute('role') || '',
      groupLabel: group?.getAttribute('aria-label') || '',
      statusRole: status?.getAttribute('role') || '',
      statusLive: status?.getAttribute('aria-live') || '',
      statusText: (status?.textContent || '').trim(),
      chips: chipState(root),
      options: optionNodes(root).map((el) => ({
        id: el.id,
        text: optionText(el),
        selected: el.getAttribute('aria-selected'),
      })),
    } : null;`));
  check(
    prefix + 'SelectField multi publishes combobox, listbox, chip group and status ARIA',
    !!initial
      && initial.rootClass.includes('md-field--multi')
      && initial.triggerRole === 'combobox'
      && initial.triggerPopup === 'listbox'
      && initial.triggerExpanded === 'false'
      && !!initial.triggerControls
      && initial.triggerControls === initial.panelId
      && !!initial.triggerLabelledby
      && initial.triggerLabelledby === initial.labelId
      && initial.labelText === 'Environments'
      && initial.panelRole === 'listbox'
      && initial.panelMulti === 'true'
      && initial.groupRole === 'group'
      && initial.groupLabel.length > 0
      && initial.statusRole === 'status'
      && initial.statusLive === 'polite',
    JSON.stringify(initial),
  );
  const initialOptions = initial?.options || [];
  const initialLabels = (initial?.chips || []).map((chip) => chip.label);
  check(
    prefix + 'SelectField multi starts closed with its chip and option ARIA',
    !!initial
      && initial.panelVisible === false
      && same(initialLabels, ['Development'])
      && initial.chips[0].removeLabel === 'Remove Development'
      && initial.statusText === '1 selected'
      && initialOptions.length === 3
      && initialOptions.find((item) => item.text === 'Development')?.selected === 'true'
      && initialOptions.filter((item) => item.text !== 'Development').every((item) => item.selected === 'false'),
    JSON.stringify(initial),
  );

  await evaluate(page(`comboByLabel('Environments')?.querySelector('.md-select__trigger')?.click();`));
  await pause(180);
  const opened = await evaluate(page(`
    const root = comboByLabel('Environments');
    const trigger = root?.querySelector('.md-select__trigger');
    return {
      open: root?.classList.contains('md-combo--open') || false,
      expanded: trigger?.getAttribute('aria-expanded') || '',
      panelVisible: visible(root?.querySelector('.md-combo__panel')),
      chips: chipState(root),
    };`));
  check(
    prefix + 'mouse click opens SelectField multi and keeps the current chip',
    opened.open && opened.expanded === 'true' && opened.panelVisible && same(chipLabels(opened.chips), ['Development']),
    JSON.stringify(opened),
  );

  const clickedOption = await evaluate(page(`
    const root = comboByLabel('Environments');
    const option = optionByText(root, 'Staging');
    if (!option) return false;
    option.click();
    return true;`));
  await pause(180);
  const afterMousePick = await evaluate(page(`
    const root = comboByLabel('Environments');
    return {
      chips: chipState(root),
      statusText: (root?.querySelector('.md-combo__status')?.textContent || '').trim(),
      open: root?.classList.contains('md-combo--open') || false,
      selected: optionByText(root, 'Staging')?.getAttribute('aria-selected') || '',
    };`));
  check(
    prefix + 'mouse pick adds a chip in pick order and updates status and aria-selected',
    clickedOption
      && same(chipLabels(afterMousePick.chips), ['Development', 'Staging'])
      && afterMousePick.statusText === '2 selected'
      && afterMousePick.selected === 'true'
      && afterMousePick.chips[1].removeLabel === 'Remove Staging',
    JSON.stringify(afterMousePick),
  );

  const clickedRemove = await evaluate(page(`
    const root = comboByLabel('Environments');
    const remove = root?.querySelector('.md-chip__remove');
    if (!remove) return false;
    remove.click();
    return true;`));
  await pause(180);
  const afterRemove = await evaluate(page(`
    const root = comboByLabel('Environments');
    const trigger = root?.querySelector('.md-select__trigger');
    return {
      chips: chipState(root),
      statusText: (root?.querySelector('.md-combo__status')?.textContent || '').trim(),
      activeIsTrigger: document.activeElement === trigger,
      developmentSelected: optionByText(root, 'Development')?.getAttribute('aria-selected') || '',
    };`));
  check(
    prefix + 'chip remove drops the pick, updates status and returns focus to the trigger',
    clickedRemove
      && same(chipLabels(afterRemove.chips), ['Staging'])
      && afterRemove.statusText === '1 selected'
      && afterRemove.developmentSelected === 'false'
      && afterRemove.activeIsTrigger,
    JSON.stringify(afterRemove),
  );

  await evaluate(page(`comboByLabel('Environments')?.querySelector('.md-select__trigger')?.focus();`));
  await pressKey(send, 'Escape', 'Escape', 27);
  const afterEscape = await evaluate(page(`
    const root = comboByLabel('Environments');
    const trigger = root?.querySelector('.md-select__trigger');
    return {
      open: root?.classList.contains('md-combo--open') || false,
      expanded: trigger?.getAttribute('aria-expanded') || '',
      activeDescendant: trigger?.getAttribute('aria-activedescendant') || '',
      panelVisible: visible(root?.querySelector('.md-combo__panel')),
    };`));
  check(
    prefix + 'Escape closes SelectField multi and clears its active option',
    !afterEscape.open && afterEscape.expanded === 'false' && !afterEscape.panelVisible && !afterEscape.activeDescendant,
    JSON.stringify(afterEscape),
  );

  await pressKey(send, 'ArrowDown', 'ArrowDown', 40);
  const afterArrow = await evaluate(page(`
    const root = comboByLabel('Environments');
    const trigger = root?.querySelector('.md-select__trigger');
    const id = trigger?.getAttribute('aria-activedescendant') || '';
    const active = optionNodes(root).find((el) => el.id === id) || null;
    return {
      open: root?.classList.contains('md-combo--open') || false,
      expanded: trigger?.getAttribute('aria-expanded') || '',
      activeId: id,
      activeText: optionText(active),
      activeClass: active?.classList.contains('md-combo__item--active') || false,
      panelVisible: visible(root?.querySelector('.md-combo__panel')),
    };`));
  check(
    prefix + 'ArrowDown opens SelectField multi and marks the first option active',
    afterArrow.open
      && afterArrow.expanded === 'true'
      && afterArrow.panelVisible
      && !!afterArrow.activeId
      && afterArrow.activeText === 'Development'
      && afterArrow.activeClass,
    JSON.stringify(afterArrow),
  );

  await pressKey(send, 'ArrowDown', 'ArrowDown', 40);
  await pressKey(send, 'ArrowDown', 'ArrowDown', 40);
  const beforeEnter = await evaluate(page(`
    const root = comboByLabel('Environments');
    const trigger = root?.querySelector('.md-select__trigger');
    const active = optionNodes(root).find((el) => el.id === (trigger?.getAttribute('aria-activedescendant') || '')) || null;
    return { activeText: optionText(active), activeClass: active?.classList.contains('md-combo__item--active') || false };`));
  await pressKey(send, 'Enter', 'Enter', 13);
  await pause(180);
  const afterKeyboardPick = await evaluate(page(`
    const root = comboByLabel('Environments');
    return {
      chips: chipState(root),
      statusText: (root?.querySelector('.md-combo__status')?.textContent || '').trim(),
      productionSelected: optionByText(root, 'Production')?.getAttribute('aria-selected') || '',
    };`));
  check(
    prefix + 'Arrow keys and Enter pick a SelectField option',
    beforeEnter.activeText === 'Production'
      && beforeEnter.activeClass
      && same(chipLabels(afterKeyboardPick.chips), ['Staging', 'Production'])
      && afterKeyboardPick.statusText === '2 selected'
      && afterKeyboardPick.productionSelected === 'true',
    JSON.stringify({ beforeEnter, afterKeyboardPick }),
  );

  await pressKey(send, 'Escape', 'Escape', 27);
  await pause(120);
  await evaluate(page(`comboByLabel('Environments')?.querySelector('.md-select__trigger')?.click();`));
  await pause(180);
  const beforeOutside = await evaluate(page(`
    const root = comboByLabel('Environments');
    return { open: root?.classList.contains('md-combo--open') || false, expanded: root?.querySelector('.md-select__trigger')?.getAttribute('aria-expanded') || '' };`));
  await evaluate(page(`outsidePointer();`));
  const closedOutside = await until(evaluate, page(`
    const root = comboByLabel('Environments');
    const trigger = root?.querySelector('.md-select__trigger');
    return !!root && !root.classList.contains('md-combo--open') && trigger?.getAttribute('aria-expanded') === 'false';`), 3000);
  const afterOutside = await evaluate(page(`
    const root = comboByLabel('Environments');
    const trigger = root?.querySelector('.md-select__trigger');
    return {
      open: root?.classList.contains('md-combo--open') || false,
      expanded: trigger?.getAttribute('aria-expanded') || '',
      activeDescendant: trigger?.getAttribute('aria-activedescendant') || '',
      panelVisible: visible(root?.querySelector('.md-combo__panel')),
    };`));
  check(
    prefix + 'outside pointer click closes SelectField multi and clears its ARIA state',
    beforeOutside.open && beforeOutside.expanded === 'true' && closedOutside && !afterOutside.open && afterOutside.expanded === 'false' && !afterOutside.panelVisible && !afterOutside.activeDescendant,
    JSON.stringify({ beforeOutside, afterOutside }),
  );

  const required = await evaluate(page(`
    const root = comboByLabel('Required environments');
    const trigger = root?.querySelector('.md-select__trigger');
    const error = root?.querySelector('.md-field__support--error');
    const ids = (trigger?.getAttribute('aria-describedby') || '').split(/\\s+/).filter(Boolean);
    return root ? {
      rootClass: root.className,
      required: trigger?.getAttribute('aria-required') || '',
      invalid: trigger?.getAttribute('aria-invalid') || '',
      describedby: ids,
      errorId: error?.id || '',
      errorText: (error?.textContent || '').trim(),
      errorLive: error?.getAttribute('aria-live') || '',
      errorVisible: visible(error),
    } : null;`));
  check(
    prefix + 'required SelectField multi links its error with ARIA state',
    !!required
      && required.rootClass.includes('md-field--required')
      && required.rootClass.includes('md-field--error')
      && required.required === 'true'
      && required.invalid === 'true'
      && !!required.errorId
      && required.describedby.includes(required.errorId)
      && required.errorText === 'Choose at least one environment.'
      && required.errorLive === 'polite'
      && required.errorVisible,
    JSON.stringify(required),
  );

  const disabled = await evaluate(page(`
    const root = comboByLabel('Disabled environments');
    const trigger = root?.querySelector('.md-select__trigger');
    const inputState = {
      rootClass: root?.className || '',
      ariaDisabled: trigger?.getAttribute('aria-disabled') || '',
      triggerDisabled: !!trigger?.disabled,
      focused: false,
      options: optionNodes(root).map((el) => ({ text: optionText(el), disabled: !!el.disabled })),
      chips: chipState(root),
      statusText: (root?.querySelector('.md-combo__status')?.textContent || '').trim(),
      open: root?.classList.contains('md-combo--open') || false,
    };
    if (trigger) {
      trigger.focus();
      inputState.focused = document.activeElement === trigger;
      trigger.click();
    }
    optionNodes(root)[0]?.click();
    return inputState;`));
  await pressKey(send, 'ArrowDown', 'ArrowDown', 40);
  await pressKey(send, 'Enter', 'Enter', 13);
  await pause(160);
  const afterDisabled = await evaluate(page(`
    const root = comboByLabel('Disabled environments');
    const trigger = root?.querySelector('.md-select__trigger');
    return {
      open: root?.classList.contains('md-combo--open') || false,
      expanded: trigger?.getAttribute('aria-expanded') || '',
      chips: chipState(root),
      statusText: (root?.querySelector('.md-combo__status')?.textContent || '').trim(),
    };`));
  check(
    prefix + 'disabled SelectField multi marks its trigger aria-disabled, keeps focus and ignores pick attempts',
    disabled.rootClass.includes('md-field--disabled')
      && disabled.ariaDisabled === 'true'
      && disabled.triggerDisabled === false
      && disabled.focused
      && disabled.options.length === 3
      && disabled.options.every((option) => option.disabled)
      && disabled.chips.length === 1
      && disabled.chips[0].removeDisabled
      && !afterDisabled.open
      && afterDisabled.expanded === 'false'
      && same(chipLabels(afterDisabled.chips), ['Development'])
      && afterDisabled.statusText === '1 selected',
    JSON.stringify({ disabled, afterDisabled }),
  );
}

async function checkAutocomplete(site, send, evaluate) {
  const prefix = site.name + ': ';
  const ac = site.autocomplete;
  const initial = await evaluate(page(`
    const root = comboByLabel('Reviewers');
    const input = inputOf(root);
    const panel = root?.querySelector('.md-combo__panel');
    const group = root?.querySelector('.md-combo__chips');
    const status = root?.querySelector('.md-combo__status');
    const labelText = Array.from(input?.labels || []).map((label) => label.textContent || '').join(' ').trim()
      || input?.getAttribute('aria-label') || '';
    return root && input && panel ? {
      inputRole: input.getAttribute('role'),
      inputAutocomplete: input.getAttribute('aria-autocomplete'),
      inputPopup: input.getAttribute('aria-haspopup'),
      inputExpanded: input.getAttribute('aria-expanded'),
      inputControls: input.getAttribute('aria-controls'),
      panelId: panel.id,
      panelRole: panel.getAttribute('role'),
      panelMulti: panel.getAttribute('aria-multiselectable'),
      inputDisabled: !!input.disabled,
      labelText,
      groupRole: group?.getAttribute('role') || '',
      groupLabel: group?.getAttribute('aria-label') || '',
      statusRole: status?.getAttribute('role') || '',
      statusLive: status?.getAttribute('aria-live') || '',
      statusText: (status?.textContent || '').trim(),
      chips: chipState(root),
    } : null;`));
  check(
    prefix + 'Autocomplete multi publishes combobox, listbox, chip group and status ARIA',
    !!initial
      && initial.inputRole === 'combobox'
      && initial.inputAutocomplete === 'list'
      && initial.inputPopup === 'listbox'
      && initial.inputExpanded === 'false'
      && initial.inputDisabled === false
      && !!initial.inputControls
      && initial.inputControls === initial.panelId
      && initial.panelRole === 'listbox'
      && initial.panelMulti === 'true'
      && initial.labelText.includes('Reviewers')
      && initial.groupRole === 'group'
      && initial.groupLabel.length > 0
      && initial.statusRole === 'status'
      && initial.statusLive === 'polite'
      && same(chipLabels(initial.chips), [ac.initial])
      && initial.chips[0].removeLabel === 'Remove ' + ac.initial
      && initial.statusText === '1 selected',
    JSON.stringify(initial),
  );

  await evaluate(page(`
    const root = comboByLabel('Reviewers');
    const input = inputOf(root);
    input?.focus();
    if (input) setInput(input, 'zzz');`));
  await pause(220);
  const noMatch = await evaluate(page(`
    const root = comboByLabel('Reviewers');
    const input = inputOf(root);
    const empty = root?.querySelector('.md-combo__empty');
    return {
      open: root?.classList.contains('md-combo--open') || false,
      expanded: input?.getAttribute('aria-expanded') || '',
      emptyVisible: visible(empty),
      emptyText: (empty?.textContent || '').trim(),
      activeDescendant: input?.getAttribute('aria-activedescendant') || '',
      options: shownOptions(root).map(optionText),
      inputValue: input?.value || '',
    };`));
  check(
    prefix + 'Autocomplete no-match query shows the empty state with no option or active item',
    noMatch.open
      && noMatch.expanded === 'true'
      && noMatch.emptyVisible
      && noMatch.emptyText.length > 0
      && noMatch.options.length === 0
      && !noMatch.activeDescendant
      && noMatch.inputValue === 'zzz',
    JSON.stringify(noMatch),
  );

  await evaluate(page(`
    const root = comboByLabel('Reviewers');
    setInput(inputOf(root), '');`));
  await pause(220);
  const openList = await evaluate(page(`
    const root = comboByLabel('Reviewers');
    const input = inputOf(root);
    return {
      open: root?.classList.contains('md-combo--open') || false,
      expanded: input?.getAttribute('aria-expanded') || '',
      options: shownOptions(root).map((el) => ({
        id: el.id,
        role: el.getAttribute('role'),
        text: optionText(el),
        selected: el.getAttribute('aria-selected'),
      })),
    };`));
  check(
    prefix + 'Autocomplete open list exposes option roles and excludes picked values',
    openList.open
      && openList.expanded === 'true'
      && openList.options.length > 0
      && openList.options.every((option) => option.role === 'option' && !!option.id && option.selected === 'false')
      && openList.options.every((option) => option.text !== ac.initial),
    JSON.stringify(openList),
  );

  const mousePick = await evaluate(page(`
    const root = comboByLabel('Reviewers');
    const option = shownOptions(root)[0];
    if (!option) return '';
    const text = optionText(option);
    option.click();
    return text;`));
  await pause(220);
  const afterMousePick = await evaluate(page(`
    const root = comboByLabel('Reviewers');
    const input = inputOf(root);
    return {
      open: root?.classList.contains('md-combo--open') || false,
      expanded: input?.getAttribute('aria-expanded') || '',
      inputValue: input?.value || '',
      chips: chipState(root),
      statusText: (root?.querySelector('.md-combo__status')?.textContent || '').trim(),
      options: shownOptions(root).map(optionText),
    };`));
  check(
    prefix + 'mouse pick adds an Autocomplete chip in pick order and clears the query',
    !!mousePick
      && same(chipLabels(afterMousePick.chips), [ac.initial, mousePick])
      && afterMousePick.statusText === '2 selected'
      && afterMousePick.inputValue === ''
      && afterMousePick.open
      && afterMousePick.expanded === 'true'
      && !afterMousePick.options.includes(ac.initial)
      && !afterMousePick.options.includes(mousePick),
    JSON.stringify({ mousePick, afterMousePick }),
  );

  const blockedPick = await evaluate(page(`
    const root = comboByLabel('Reviewers');
    const option = shownOptions(root)[0];
    if (!option) return '';
    const text = optionText(option);
    option.click();
    return text;`));
  await pause(200);
  const afterMax = await evaluate(page(`
    const root = comboByLabel('Reviewers');
    return {
      chips: chipState(root),
      statusText: (root?.querySelector('.md-combo__status')?.textContent || '').trim(),
      open: root?.classList.contains('md-combo--open') || false,
    };`));
  check(
    prefix + 'Autocomplete Max ignores a pick beyond the limit',
    !!blockedPick
      && same(chipLabels(afterMax.chips), [ac.initial, mousePick])
      && afterMax.statusText === '2 selected'
      && afterMax.open,
    JSON.stringify({ blockedPick, afterMax }),
  );

  await evaluate(page(`
    const root = comboByLabel('Reviewers');
    const remove = root?.querySelector('.md-combo__chips .md-chip__remove');
    if (remove) remove.click();`));
  await pause(220);
  const afterRemove = await evaluate(page(`
    const root = comboByLabel('Reviewers');
    const input = inputOf(root);
    return {
      chips: chipState(root),
      statusText: (root?.querySelector('.md-combo__status')?.textContent || '').trim(),
      activeIsInput: document.activeElement === input,
      open: root?.classList.contains('md-combo--open') || false,
      expanded: input?.getAttribute('aria-expanded') || '',
      options: shownOptions(root).map(optionText),
    };`));
  check(
    prefix + 'chip remove drops an Autocomplete pick, returns focus and reopens the list with the removed value',
    same(chipLabels(afterRemove.chips), [mousePick])
      && afterRemove.statusText === '1 selected'
      && afterRemove.activeIsInput
      && afterRemove.open
      && afterRemove.expanded === 'true'
      && afterRemove.options.includes(ac.initial)
      && !afterRemove.options.includes(mousePick),
    JSON.stringify(afterRemove),
  );

  await pressKey(send, 'Escape', 'Escape', 27);
  const afterEscape = await evaluate(page(`
    const root = comboByLabel('Reviewers');
    const input = inputOf(root);
    return {
      open: root?.classList.contains('md-combo--open') || false,
      expanded: input?.getAttribute('aria-expanded') || '',
      activeDescendant: input?.getAttribute('aria-activedescendant') || '',
    };`));
  check(
    prefix + 'Escape closes Autocomplete and clears its active option',
    !afterEscape.open && afterEscape.expanded === 'false' && !afterEscape.activeDescendant,
    JSON.stringify(afterEscape),
  );

  await pressKey(send, 'ArrowDown', 'ArrowDown', 40);
  const afterArrow = await evaluate(page(`
    const root = comboByLabel('Reviewers');
    const input = inputOf(root);
    const id = input?.getAttribute('aria-activedescendant') || '';
    const active = optionNodes(root).find((el) => el.id === id) || null;
    return {
      open: root?.classList.contains('md-combo--open') || false,
      expanded: input?.getAttribute('aria-expanded') || '',
      activeId: id,
      activeText: optionText(active),
      activeClass: active?.classList.contains('md-combo__item--active') || false,
      options: shownOptions(root).map(optionText),
    };`));
  check(
    prefix + 'ArrowDown opens Autocomplete and marks an option with aria-activedescendant',
    afterArrow.open
      && afterArrow.expanded === 'true'
      && !!afterArrow.activeId
      && afterArrow.options.includes(afterArrow.activeText)
      && afterArrow.activeClass,
    JSON.stringify(afterArrow),
  );

  await pressKey(send, 'Enter', 'Enter', 13);
  await pause(220);
  const afterKeyboardPick = await evaluate(page(`
    const root = comboByLabel('Reviewers');
    return {
      chips: chipState(root),
      statusText: (root?.querySelector('.md-combo__status')?.textContent || '').trim(),
      open: root?.classList.contains('md-combo--open') || false,
    };`));
  check(
    prefix + 'Enter picks the active Autocomplete option',
    afterArrow.activeText !== ''
      && same(chipLabels(afterKeyboardPick.chips), [mousePick, afterArrow.activeText])
      && afterKeyboardPick.statusText === '2 selected'
      && afterKeyboardPick.open,
    JSON.stringify({ activeText: afterArrow.activeText, afterKeyboardPick }),
  );

  await pressKey(send, 'Escape', 'Escape', 27);
  await pause(140);
  await pressKey(send, 'ArrowDown', 'ArrowDown', 40);
  const beforeOutside = await evaluate(page(`
    const root = comboByLabel('Reviewers');
    return { open: root?.classList.contains('md-combo--open') || false, expanded: inputOf(root)?.getAttribute('aria-expanded') || '' };`));
  await evaluate(page(`outsidePointer();`));
  const closedOutside = await until(evaluate, page(`
    const root = comboByLabel('Reviewers');
    return !!root && !root.classList.contains('md-combo--open') && inputOf(root)?.getAttribute('aria-expanded') === 'false';`), 3000);
  const afterOutside = await evaluate(page(`
    const root = comboByLabel('Reviewers');
    const input = inputOf(root);
    return {
      open: root?.classList.contains('md-combo--open') || false,
      expanded: input?.getAttribute('aria-expanded') || '',
      activeDescendant: input?.getAttribute('aria-activedescendant') || '',
    };`));
  check(
    prefix + 'outside pointer click closes Autocomplete and clears its ARIA state',
    beforeOutside.open && beforeOutside.expanded === 'true' && closedOutside && !afterOutside.open && afterOutside.expanded === 'false' && !afterOutside.activeDescendant,
    JSON.stringify({ beforeOutside, afterOutside }),
  );

  const disabled = await evaluate(page(`
    const root = comboByLabel('Disabled reviewers');
    const input = inputOf(root);
    const remove = root?.querySelector('.md-chip__remove');
    const state = {
      rootClass: root?.className || '',
      inputDisabled: !!input?.disabled,
      expanded: input?.getAttribute('aria-expanded') || '',
      chips: chipState(root),
      statusText: (root?.querySelector('.md-combo__status')?.textContent || '').trim(),
      options: optionNodes(root).map((el) => ({ text: optionText(el), disabled: !!el.disabled })),
    };
    input?.focus();
    input?.click();
    remove?.click();
    return state;`));
  await pressKey(send, 'ArrowDown', 'ArrowDown', 40);
  await pressKey(send, 'Enter', 'Enter', 13);
  await pause(160);
  const afterDisabled = await evaluate(page(`
    const root = comboByLabel('Disabled reviewers');
    const input = inputOf(root);
    return {
      open: root?.classList.contains('md-combo--open') || false,
      expanded: input?.getAttribute('aria-expanded') || '',
      chips: chipState(root),
    };`));
  check(
    prefix + 'disabled Autocomplete blocks opening and keeps its chip',
    disabled.rootClass.includes('md-field--disabled')
      && disabled.inputDisabled
      && (disabled.options.length === 0 || disabled.options.every((option) => option.disabled))
      && same(chipLabels(disabled.chips), [ac.disabledInitial])
      && disabled.chips[0].removeDisabled
      && !afterDisabled.open
      && afterDisabled.expanded === 'false'
      && same(chipLabels(afterDisabled.chips), [ac.disabledInitial]),
    JSON.stringify({ disabled, afterDisabled }),
  );
}

async function checkFieldset(site, evaluate) {
  const prefix = site.name + ': ';
  const state = await evaluate(page(`
    const fieldset = scope.querySelector('fieldset.md-fieldset');
    const legend = fieldset?.querySelector(':scope > legend.md-fieldset__legend');
    const body = fieldset?.querySelector(':scope > .md-fieldset__body');
    const switches = Array.from(body?.querySelectorAll('input[type="checkbox"]') || []);
    const bodyText = (body?.textContent || '').replace(/\\s+/g, ' ').trim();
    return fieldset ? {
      tag: fieldset.tagName.toLowerCase(),
      fieldsetClass: fieldset.className,
      legendTag: legend?.tagName.toLowerCase() || '',
      legendClass: legend?.className || '',
      legendText: (legend?.textContent || '').trim(),
      legendFirst: fieldset.firstElementChild === legend,
      legendVisible: visible(legend),
      bodyTag: body?.tagName.toLowerCase() || '',
      bodyClass: body?.className || '',
      bodyDirectChild: !!body && body.parentElement === fieldset,
      switches: switches.length,
      hasEmailAlerts: bodyText.includes('Email alerts'),
      hasProductNews: bodyText.includes('Product news'),
      visible: visible(fieldset),
    } : null;`));
  check(
    prefix + 'Fieldset is a visible native fieldset with a legend that names it',
    !!state
      && state.tag === 'fieldset'
      && state.fieldsetClass.includes('md-fieldset')
      && state.visible
      && state.legendTag === 'legend'
      && state.legendClass.includes('md-fieldset__legend')
      && state.legendText === 'Notifications'
      && state.legendFirst
      && state.legendVisible,
    JSON.stringify(state),
  );
  check(
    prefix + 'Fieldset body groups its fields inside the fieldset',
    !!state
      && state.bodyTag === 'div'
      && state.bodyClass.includes('md-fieldset__body')
      && state.bodyDirectChild
      && state.switches >= 2
      && state.hasEmailAlerts
      && state.hasProductNews,
    JSON.stringify(state),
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

  const browser = await openBrowser(browserPath, 'material-multi-select-');
  const { send, evaluate } = browser;

  try {
    for (const site of sites) {
      const basePath = basePathOf(site.page);
      const started = await startServer(site.page, site.port, basePath);
      const base = started.base.replace(/\/$/, '') + basePath;
      try {
        const selectReady = await openRoute(send, evaluate, base + 'components/select-field', page(`
          if (!scope) return false;
          const labels = Array.from(scope.querySelectorAll('.md-combo')).map(labelOf);
          return labels.includes('Environments') && labels.includes('Required environments') && labels.includes('Disabled environments');`));
        if (!selectReady) check(site.name + ': SelectField page loads', false);
        else await checkSelectField(site, send, evaluate);

        const autoReady = await openRoute(send, evaluate, base + 'components/autocomplete', page(`
          if (!scope) return false;
          const multi = comboByLabel('Reviewers');
          return !!multi && !!inputOf(multi) && !!comboByLabel('Disabled reviewers');`));
        if (!autoReady) check(site.name + ': Autocomplete page loads', false);
        else await checkAutocomplete(site, send, evaluate);

        const fieldsetReady = await openRoute(send, evaluate, base + 'components/fieldset', page(`
          const fieldset = scope?.querySelector('fieldset.md-fieldset');
          return !!fieldset && (fieldset.querySelector(':scope > legend.md-fieldset__legend')?.textContent || '').trim() === 'Notifications';`));
        if (!fieldsetReady) check(site.name + ': Fieldset page loads', false);
        else await checkFieldset(site, evaluate);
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
