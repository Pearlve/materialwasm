// Checks that a form reset clears a FileField on both built demo sites in a
// headless browser.
//
//   node check-file-reset.mjs
//   node check-file-reset.mjs --chrome <path>
//
// It opens MaterialAotRazorSite/out and MaterialAOTSite/out in a headless
// Chrome, Chromium or Edge over the DevTools protocol, with no package. For
// each site it:
// - picks an audio file through the file input and confirms it is playing
// - clicks the form's Reset button and confirms the field is cleared, the
//   audio is stopped and the object URL is released
// - picks and plays the file again, calls form.reset() and checks the same three
//   results, so a native reset does the same work
//
// It needs Node 22 or later, for `fetch` and `WebSocket`. Build both sites
// first: bash MaterialAotRazorSite/build.sh and bash MaterialAOTSite/build.sh.

import { existsSync, mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { basePathOf, check, findBrowser, openBrowser, pause, removeFolder, repo, startServer, summary } from './browser-check.mjs';

const sites = [
  { name: 'Razor', page: 'MaterialAotRazorSite/out', port: 8198, formLabel: 'Attach a voice note' },
  { name: 'C#', page: 'MaterialAOTSite/out', port: 8199, formLabel: 'Attach a brief' },
];

const tempDir = mkdtempSync(join(tmpdir(), 'material-file-reset-'));
const wavPath = join(tempDir, 'tone.wav');

// A 2 second 8 kHz mono 16-bit 440 Hz WAV file.
function writeWav(path) {
  const sampleRate = 8000;
  const samples = sampleRate * 2;
  const data = Buffer.alloc(samples * 2);
  for (let i = 0; i < samples; i++) {
    data.writeInt16LE(Math.round(Math.sin((2 * Math.PI * 440 * i) / sampleRate) * 12000), i * 2);
  }
  const header = Buffer.alloc(44);
  header.write('RIFF', 0);
  header.writeUInt32LE(36 + data.length, 4);
  header.write('WAVE', 8);
  header.write('fmt ', 12);
  header.writeUInt32LE(16, 16);
  header.writeUInt16LE(1, 20);
  header.writeUInt16LE(1, 22);
  header.writeUInt32LE(sampleRate, 24);
  header.writeUInt32LE(sampleRate * 2, 28);
  header.writeUInt16LE(2, 32);
  header.writeUInt16LE(16, 34);
  header.write('data', 36);
  header.writeUInt32LE(data.length, 40);
  writeFileSync(path, Buffer.concat([header, data]));
}

async function waitUntil(evaluate, expression, timeout = 10000) {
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

async function clickReal(send, evaluate, expression) {
  await evaluate(`(() => { const el = ${expression}; if (el) el.scrollIntoView({ block: 'center', inline: 'center', behavior: 'instant' }); return Boolean(el); })()`);
  await pause(150);
  const point = await evaluate(`(() => {
    const el = ${expression};
    if (!el) return null;
    const r = el.getBoundingClientRect();
    const x = r.x + r.width / 2;
    const y = r.y + r.height / 2;
    const hit = document.elementFromPoint(x, y);
    return { x, y, hit: Boolean(hit && (hit === el || el.contains(hit))) };
  })()`);
  if (!point || !point.hit) return false;
  await send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: point.x, y: point.y, button: 'none' });
  await send('Input.dispatchMouseEvent', { type: 'mousePressed', x: point.x, y: point.y, button: 'left', buttons: 1, clickCount: 1 });
  await send('Input.dispatchMouseEvent', { type: 'mouseReleased', x: point.x, y: point.y, button: 'left', buttons: 0, clickCount: 1 });
  return true;
}

function stateScript(formExpr) {
  return `(() => {
    const f = ${formExpr};
    const input = f.querySelector('.md-upload__input');
    const audio = f.querySelector('audio');
    const actions = f.querySelector('.md-upload__actions');
    const controls = f.querySelector('.md-upload__audio-controls');
    const log = window.__resetCheck;
    return {
      name: f.querySelector('.md-upload__name')?.textContent || '',
      files: input ? input.files.length : -1,
      actionsHidden: actions ? actions.hidden : null,
      audioControlsHidden: controls ? controls.hidden : null,
      paused: audio ? audio.paused : null,
      currentTime: audio ? Number(audio.currentTime.toFixed(3)) : null,
      src: audio ? audio.src : null,
      objectUrl: audio ? audio.__mdObjectUrl || null : null,
      created: log ? log.created : null,
      revoked: log ? log.revoked.slice() : [],
    };
  })()`;
}

async function pickAndPlay(send, evaluate, formExpr) {
  const inputExpr = `(${formExpr}).querySelector('.md-upload__input')`;
  const object = await send('Runtime.evaluate', { expression: inputExpr, returnByValue: false });
  if (!object.result || !object.result.objectId) throw new Error('File input not found');
  await send('DOM.setFileInputFiles', { files: [wavPath], objectId: object.result.objectId });

  await waitUntil(evaluate, `(() => {
    const f = ${formExpr};
    const controls = f.querySelector('.md-upload__audio-controls');
    return Boolean(controls && !controls.hidden && (f.querySelector('.md-upload__name')?.textContent || '') === 'tone.wav');
  })()`, 10000);

  const playButton = `(${formExpr}).querySelector('button[aria-label="Play audio"]')`;
  if (!await clickReal(send, evaluate, playButton)) throw new Error('Play button is not at its click point');

  await waitUntil(evaluate, `(() => {
    const audio = (${formExpr}).querySelector('audio');
    return Boolean(audio && !audio.paused && audio.currentTime > 0);
  })()`, 5000);
}

async function checkReset(send, evaluate, site, scenario, formExpr, reset) {
  const prefix = site.name + ': ' + scenario + ' ';

  await evaluate(`(() => {
    if (!window.__resetCheck) {
      window.__resetCheck = { created: null, revoked: [] };
      const create = URL.createObjectURL.bind(URL);
      const revoke = URL.revokeObjectURL.bind(URL);
      URL.createObjectURL = (blob) => {
        const url = create(blob);
        window.__resetCheck.created = url;
        return url;
      };
      URL.revokeObjectURL = (url) => {
        window.__resetCheck.revoked.push(url);
        return revoke(url);
      };
    }
    window.__resetCheck.created = null;
    window.__resetCheck.revoked = [];
    return true;
  })()`);

  await pickAndPlay(send, evaluate, formExpr);
  const before = await evaluate(stateScript(formExpr));
  check(
    prefix + 'picks an audio file and plays it',
    before.name === 'tone.wav'
      && before.files === 1
      && before.actionsHidden === false
      && before.audioControlsHidden === false
      && before.paused === false
      && before.currentTime > 0
      && typeof before.src === 'string' && before.src.startsWith('blob:')
      && typeof before.created === 'string' && before.created.startsWith('blob:')
      && before.created === before.src
      && before.objectUrl === before.created,
    JSON.stringify(before),
  );

  const resetDone = await reset();
  if (!resetDone) {
    check(prefix + 'reset action reached the page', false);
    return;
  }

  await waitUntil(evaluate, `(() => {
    const s = ${stateScript(formExpr)};
    return s.files === 0 && s.paused === true && s.currentTime === 0;
  })()`, 5000);
  const after = await evaluate(stateScript(formExpr));

  check(
    prefix + 'reset clears the field',
    after.name === 'No file selected'
      && after.files === 0
      && after.actionsHidden === true
      && after.audioControlsHidden === true,
    JSON.stringify(after),
  );
  check(
    prefix + 'reset stops the audio',
    after.paused === true
      && after.currentTime === 0
      && after.src === ''
      && after.objectUrl === null,
    JSON.stringify(after),
  );
  check(
    prefix + 'reset releases the object URL',
    typeof before.created === 'string'
      && before.created.length > 0
      && after.revoked.includes(before.created),
    JSON.stringify({ created: before.created, revoked: after.revoked }),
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

  writeWav(wavPath);
  const browser = await openBrowser(browserPath, 'material-file-reset-');
  const { send, evaluate } = browser;
  await send('DOM.enable');

  try {
    for (const site of sites) {
      const basePath = basePathOf(site.page);
      const started = await startServer(site.page, site.port, basePath);
      const base = started.base.replace(/\/$/, '') + basePath;
      try {
        await send('Page.navigate', { url: base + 'forms' });
        const formExpr = `Array.from(document.querySelectorAll('form')).find(f => f.textContent.includes(${JSON.stringify(site.formLabel)}))`;
        const ready = await waitUntil(evaluate, `(() => {
          const f = ${formExpr};
          return Boolean(f && f.querySelector('.md-upload__input') && f.querySelector('.md-upload__audio-controls'));
        })()`, 30000);
        if (!ready) {
          check(site.name + ': forms page loads with the FileField', false);
          continue;
        }
        check(site.name + ': forms page loads with the FileField', true);

        const resetButton = `Array.from((${formExpr}).querySelectorAll('button')).find(b => b.textContent.trim() === 'Reset')`;
        await checkReset(send, evaluate, site, 'Reset button', formExpr, () =>
          clickReal(send, evaluate, resetButton));

        await checkReset(send, evaluate, site, 'native form.reset()', formExpr, () =>
          evaluate(`(() => { (${formExpr}).reset(); return true; })()`));
      } finally {
        started.server.kill();
      }
    }
  } finally {
    await browser.close();
    await removeFolder(tempDir, 'audio file');
  }

  summary();
}

try {
  await main();
} catch (error) {
  console.error('FAIL ' + (error?.stack || error));
  process.exitCode = 1;
  try { await removeFolder(tempDir, 'audio file'); } catch {}
}
