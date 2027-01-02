// Checks that `material apply` switches token presets on a built page that keeps
// precompressed `.br` sidecars. It copies the built .razor page to a scratch
// folder, applies `default`, then switches to `forest` and back to `default`.
//
//   node check-presets.mjs
//   node check-presets.mjs --chrome <path>
//
// It needs Node 22 or later and a local Chromium, Chrome or Edge browser.
// Build the page and tool first:
//   bash MaterialAotRazorSite/build.sh
//   dotnet build MaterialAOTWasm.Cli -c Release

import { spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { cpSync, existsSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { brotliCompressSync, brotliDecompressSync } from 'node:zlib';
import { basePathOf, check, findBrowser, openBrowser, pause, removeFolder, repo, startServer, summary } from './browser-check.mjs';

const pageDir = join(repo, 'MaterialAotRazorSite', 'out');
const cliDll = join(repo, 'MaterialAOTWasm.Cli', 'bin', 'Release', 'net11.0', 'material.dll');
const shapes = ['xs', 'sm', 'md', 'lg', 'xl'];
const presets = {
  default: { accent: '#6750a4', shapes: ['4px', '8px', '12px', '16px', '28px'] },
  forest: { accent: '#006c4c', shapes: ['2px', '4px', '6px', '10px', '18px'] },
};

function sha256(path) {
  return createHash('sha256').update(readFileSync(path)).digest('hex');
}

function applyPreset(folder, name) {
  const result = spawnSync('dotnet', [cliDll, 'apply', name], { cwd: folder, encoding: 'utf8' });
  if (result.error) throw result.error;
  if (result.status !== 0) {
    throw new Error(`material apply ${name} failed: ${(result.stderr || result.stdout || '').trim()}`);
  }
}

function sidecarMatches(path) {
  try {
    return existsSync(path + '.br')
      && brotliDecompressSync(readFileSync(path + '.br')).equals(readFileSync(path));
  } catch {
    return false;
  }
}

function hasTokens(css, preset) {
  const token = (name) => (css.match(new RegExp(name + ':\\s*([^;]+);')) || [])[1]?.trim();
  return token('--md-accent') === preset.accent
    && shapes.every((name, index) => token('--md-shape-' + name) === preset.shapes[index]);
}

function snapshotMatches(snapshot, preset) {
  return !!snapshot && snapshot.ready
    && snapshot.accent === preset.accent
    && preset.shapes.every((value, index) => snapshot.shapes && snapshot.shapes[index] === value);
}

const snapshotScript = `(() => {
  const root = document.documentElement;
  const style = getComputedStyle(root);
  const token = (name) => style.getPropertyValue(name).trim();
  return {
    ready: !!document.querySelector('.md-hero__stat'),
    accent: token('--md-accent'),
    shapes: ${JSON.stringify(shapes)}.map((name) => token('--md-shape-' + name)),
    pageAccent: root.getAttribute('data-accent') || '',
    links: Array.from(document.querySelectorAll('link[rel="stylesheet"]')).map((link) => link.getAttribute('href') || ''),
  };
})()`;

async function main() {
  if (!existsSync(join(pageDir, 'index.html')) || !existsSync(join(pageDir, 'index.html.br'))) {
    console.error('No built .razor page with index.html.br in ' + pageDir + '. Build it first: bash MaterialAotRazorSite/build.sh');
    process.exit(2);
  }
  if (!existsSync(cliDll)) {
    console.error('No built material tool in ' + cliDll + '. Build it first: dotnet build MaterialAOTWasm.Cli -c Release');
    process.exit(2);
  }
  const browserPath = findBrowser();
  if (!browserPath) {
    console.error('No Chrome, Chromium or Edge found. Pass one with --chrome <path>.');
    process.exit(2);
  }

  const basePath = basePathOf(pageDir);
  const temp = mkdtempSync(join(tmpdir(), 'material-presets-page-'));
  let server = null;
  let browser = null;

  try {
    cpSync(pageDir, temp, { recursive: true });
    writeFileSync(join(temp, 'Demo.csproj'),
      '<Project Sdk="Microsoft.NET.Sdk">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n    <EnableDefaultContentItems>false</EnableDefaultContentItems>\n  </PropertyGroup>\n</Project>\n');

    const indexPath = join(temp, 'index.html');
    const cssPath = join(temp, 'material-preset.css');
    const wasmPath = join(temp, 'materialaotrazorsite.wasm');
    const originalWasm = sha256(wasmPath);

    applyPreset(temp, 'default');
    const initialPage = readFileSync(indexPath, 'utf8');
    check(
      'material apply default links the preset and refreshes index.html.br',
      existsSync(cssPath)
        && (initialPage.match(/material-preset\.css/g) || []).length === 1
        && sidecarMatches(indexPath),
    );
    writeFileSync(cssPath + '.br', brotliCompressSync(readFileSync(cssPath)));

    const started = await startServer(temp, 8156, basePath);
    server = started.server;
    const pageUrl = started.base.replace(/\/$/, '') + basePath;

    browser = await openBrowser(browserPath, 'material-presets-browser-');
    const { send, evaluate } = browser;

    const waitForPreset = async (preset) => {
      const until = Date.now() + 20000;
      let last = null;
      while (Date.now() < until) {
        try {
          last = await evaluate(snapshotScript);
        } catch {}
        if (snapshotMatches(last, preset)) return last;
        await pause(150);
      }
      return last;
    };

    applyPreset(temp, 'forest');
    const forestCss = readFileSync(cssPath, 'utf8');
    check('forest: material-preset.css holds the forest tokens', hasTokens(forestCss, presets.forest));
    check('forest: material-preset.css.br matches the new CSS', sidecarMatches(cssPath));
    const response = await fetch(pageUrl + 'material-preset.css', { headers: { 'accept-encoding': 'br' } });
    const encoding = response.headers.get('content-encoding') || '';
    const served = encoding === 'br' ? await response.text() : '';
    check(
      'forest: serve.js sends the CSS with content-encoding br',
      response.status === 200 && encoding === 'br' && served === forestCss,
      'status=' + response.status + ' encoding=' + encoding + ' matches=' + (served === forestCss),
    );
    await send('Page.navigate', { url: pageUrl });
    const forestSnapshot = await waitForPreset(presets.forest);
    check(
      'forest: browser shows the forest accent and shape scale',
      snapshotMatches(forestSnapshot, presets.forest),
      'accent=' + (forestSnapshot?.accent || '') + ' shapes=' + ((forestSnapshot?.shapes || []).join('/') || ''),
    );

    applyPreset(temp, 'default');
    const defaultCss = readFileSync(cssPath, 'utf8');
    check('default: material-preset.css holds the default tokens', hasTokens(defaultCss, presets.default));
    check('default: material-preset.css.br matches the CSS', sidecarMatches(cssPath));
    await send('Page.navigate', { url: pageUrl });
    const finalSnapshot = await waitForPreset(presets.default);
    check(
      'default: browser shows the default accent and shape scale',
      snapshotMatches(finalSnapshot, presets.default),
      'accent=' + (finalSnapshot?.accent || '') + ' shapes=' + ((finalSnapshot?.shapes || []).join('/') || ''),
    );

    const finalPage = readFileSync(indexPath, 'utf8');
    check(
      'page keeps data-accent=violet, one material-preset.css link and index.html.br',
      finalSnapshot?.pageAccent === 'violet'
        && Array.isArray(finalSnapshot.links)
        && finalSnapshot.links.filter((href) => href.endsWith('material-preset.css')).length === 1
        && (finalPage.match(/material-preset\.css/g) || []).length === 1
        && sidecarMatches(indexPath),
      'data-accent=' + (finalSnapshot?.pageAccent || '') + ' links=' + ((finalSnapshot?.links || []).join(',') || ''),
    );
    check('preset switches leave the wasm file unchanged', sha256(wasmPath) === originalWasm);
  } catch (error) {
    console.error('FAIL ' + (error?.message || error));
    process.exitCode = 1;
  } finally {
    if (browser) await browser.close();
    if (server) {
      server.kill();
      await pause(200);
    }
    await removeFolder(temp, 'scratch page');
  }

  summary();
}

await main();
