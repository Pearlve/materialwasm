// Reports and guards the wasm code size of each control in both built sites.
//
//   node scripts/check-control-sizes.mjs
//   node scripts/check-control-sizes.mjs --top 20
//   node scripts/check-control-sizes.mjs --site razor
//   node scripts/check-control-sizes.mjs --json
//   node scripts/check-control-sizes.mjs --update-baseline
//
// Build the sites first:
//   bash MaterialAotRazorSite/build.sh
//   bash MaterialAOTSite/build.sh
//
// The script reads the wasm object files that publish writes under each site's
// obj/Release/net10.0/browser-wasm/native folder and runs the pinned
// toolchain's llvm-nm --print-size. The size of a control is the sum of the
// function bytes whose symbols belong to its type (nested types, lambdas and
// closures included). Shared runtime, BCL and site code are not included, and
// link-time trimming is not included.

import { execFileSync, spawnSync } from 'node:child_process';
import { appendFileSync, existsSync, readFileSync, readdirSync, statSync, writeFileSync } from 'node:fs';
import { homedir } from 'node:os';
import { dirname, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const repo = dirname(dirname(fileURLToPath(import.meta.url)));
const baselinePath = join(repo, 'scripts', 'control-size-baseline.json');
const EMSCRIPTEN_MAJOR = '3.1.56';
const MIN_ALLOWANCE_BYTES = 64;
const ALLOWANCE_RATE = 0.01;
const SUMMARY_TOP = 15;

const SITES = [
  {
    id: 'razor',
    name: '.razor site',
    project: 'MaterialAotRazorSite',
    objectDir: 'MaterialAotRazorSite/obj/Release/net10.0/browser-wasm/native',
    objectPattern: /^materialaotrazorsite(?:\.\d+)?\.o$/,
    symbolPrefix: 'materialaotrazorsite_MaterialRazorSite_Components_Material_',
    sourceKind: 'razor',
    sourceDir: 'MaterialAOTWasm.Web/Razor',
    wasmFile: 'MaterialAotRazorSite/out/materialaotrazorsite.wasm',
  },
  {
    id: 'aot',
    name: 'C# site',
    project: 'MaterialAOTSite',
    objectDir: 'MaterialAOTSite/obj/Release/net10.0/browser-wasm/native',
    objectPattern: /^MaterialAOTSite(?:\.\d+)?\.o$/,
    symbolPrefix: 'MaterialAOTWasm_MaterialWasm_',
    sourceKind: 'cs',
    sourceDir: 'MaterialWasm/Components',
    wasmFile: 'MaterialAOTSite/out/MaterialAOTSite.wasm',
  },
];

class CliError extends Error {
  constructor(message, exitCode = 2) {
    super(message);
    this.exitCode = exitCode;
  }
}

function hasFlag(name) {
  return process.argv.includes('--' + name);
}

function flag(name, fallback) {
  const index = process.argv.indexOf('--' + name);
  if (index < 0) return fallback;
  const value = process.argv[index + 1];
  if (!value || value.startsWith('--')) throw new CliError(`--${name} needs a value.`);
  return value;
}

function comma(value) {
  return value.toLocaleString('en-US');
}

function human(value) {
  if (value === null || value === undefined) return '-';
  if (value < 1024) return value + ' B';
  if (value < 1024 * 1024) return (value / 1024).toFixed(1) + ' KB';
  return (value / (1024 * 1024)).toFixed(2) + ' MB';
}

function signed(value) {
  return (value > 0 ? '+' : '') + comma(value);
}

function executableName(name) {
  return process.platform === 'win32' ? name + '.exe' : name;
}

function isFile(path) {
  try {
    return statSync(path).isFile();
  } catch {
    return false;
  }
}

function compareVersions(left, right) {
  const a = left.split(/[.-]/).map((part) => Number.parseInt(part, 10) || 0);
  const b = right.split(/[.-]/).map((part) => Number.parseInt(part, 10) || 0);
  for (let i = 0; i < Math.max(a.length, b.length); i++) {
    const delta = (a[i] || 0) - (b[i] || 0);
    if (delta !== 0) return delta;
  }
  return left.localeCompare(right);
}

function newestVersions(folder) {
  if (!existsSync(folder)) return [];
  return readdirSync(folder, { withFileTypes: true })
    .filter((entry) => entry.isDirectory())
    .map((entry) => entry.name)
    .sort(compareVersions)
    .reverse();
}

function runtimeIdentifier() {
  const arch = process.arch === 'ia32' ? 'x86' : process.arch;
  if (process.platform === 'win32') return `win-${arch}`;
  if (process.platform === 'darwin') return `osx-${arch}`;
  return `linux-${arch}`;
}

function dotnetRoots() {
  const roots = new Set();
  for (const key of ['DOTNET_ROOT', 'DOTNET_ROOT_X64', 'DOTNET_ROOT_X86']) {
    if (process.env[key]) roots.add(process.env[key]);
  }
  const which = spawnSync(process.platform === 'win32' ? 'where' : 'which', ['dotnet'], { encoding: 'utf8' });
  if (which.status === 0) {
    for (const line of which.stdout.split(/\r?\n/)) {
      const path = line.trim();
      if (path) roots.add(dirname(path));
    }
  }
  if (process.platform === 'win32') {
    if (process.env.ProgramFiles) roots.add(join(process.env.ProgramFiles, 'dotnet'));
  } else {
    roots.add('/usr/share/dotnet');
    roots.add('/usr/local/share/dotnet');
    roots.add(join(homedir(), '.dotnet'));
  }
  return [...roots];
}

function nugetRoots() {
  const roots = new Set();
  if (process.env.NUGET_PACKAGES) roots.add(process.env.NUGET_PACKAGES);
  const locals = spawnSync('dotnet', ['nuget', 'locals', 'global-packages', '--list'], { encoding: 'utf8' });
  if (locals.status === 0) {
    const line = locals.stdout.split(/\r?\n/).find((text) => text.trim());
    if (line) {
      const colon = line.indexOf(':');
      const path = (colon >= 0 ? line.slice(colon + 1) : line).trim();
      if (path) roots.add(path);
    }
  }
  roots.add(join(homedir(), '.nuget', 'packages'));
  return [...roots];
}

function findLlvmNm() {
  const override = process.env.MATERIAL_LLVM_NM || process.env.LLVM_NM;
  if (override) {
    if (!isFile(override)) throw new CliError(`MATERIAL_LLVM_NM does not point to a file: ${override}`);
    return override;
  }

  const binary = executableName('llvm-nm');
  const llvmRoot = process.env.DOTNET_EMSCRIPTEN_LLVM_ROOT;
  if (llvmRoot) {
    const candidate = join(llvmRoot, binary);
    if (isFile(candidate)) return candidate;
  }

  const rid = runtimeIdentifier();
  for (const root of dotnetRoots()) {
    const base = join(root, 'packs', `Microsoft.NET.Runtime.Emscripten.${EMSCRIPTEN_MAJOR}.Sdk.${rid}`);
    for (const version of newestVersions(base)) {
      const candidate = join(base, version, 'tools', 'bin', binary);
      if (isFile(candidate)) return candidate;
    }
  }

  for (const root of nugetRoots()) {
    const base = join(root, `microsoft.net.runtime.emscripten.${EMSCRIPTEN_MAJOR}.sdk.${rid}`);
    for (const version of newestVersions(base)) {
      const candidate = join(base, version, 'tools', 'bin', binary);
      if (isFile(candidate)) return candidate;
    }
  }

  const onPath = spawnSync(binary, ['--version'], { encoding: 'utf8' });
  if (onPath.status === 0) return binary;

  throw new CliError(
    `Cannot find ${binary}. Build a site first, or set MATERIAL_LLVM_NM to the llvm-nm path.`,
  );
}

function listControls(site) {
  const folder = join(repo, site.sourceDir);
  if (!existsSync(folder)) throw new CliError(`${site.sourceDir} does not exist.`);
  const names = new Set();
  if (site.sourceKind === 'razor') {
    for (const entry of readdirSync(folder)) {
      if (entry.endsWith('.razor') && !entry.startsWith('_')) names.add(entry.slice(0, -'.razor'.length));
    }
  } else {
    for (const entry of readdirSync(folder)) {
      if (!entry.endsWith('.cs')) continue;
      const text = readFileSync(join(folder, entry), 'utf8');
      const pattern = /^public\s+(?:(?:sealed|static|abstract|partial)\s+)*class\s+([A-Za-z_][A-Za-z0-9_]*)/gm;
      for (const match of text.matchAll(pattern)) names.add(match[1]);
    }
  }
  if (names.size === 0) throw new CliError(`${site.sourceDir} holds no controls.`);
  return [...names].sort();
}

function measureSite(site, controls, llvmNm) {
  const folder = join(repo, site.objectDir);
  if (!existsSync(folder)) {
    throw new CliError(`${site.objectDir} does not exist. Build first: bash ${site.project}/build.sh`);
  }
  const files = readdirSync(folder)
    .filter((entry) => site.objectPattern.test(entry))
    .sort()
    .map((entry) => join(folder, entry));
  if (files.length === 0) {
    throw new CliError(`${site.objectDir} holds no wasm object files. Build first: bash ${site.project}/build.sh`);
  }

  let output;
  try {
    output = execFileSync(llvmNm, ['--defined-only', '--print-size', ...files], {
      encoding: 'utf8',
      maxBuffer: 128 * 1024 * 1024,
      windowsHide: true,
    });
  } catch (error) {
    throw new CliError(`llvm-nm failed for ${site.name}: ${error.message}`);
  }

  const totals = new Map(controls.map((name) => [name, 0]));
  const counts = new Map(controls.map((name) => [name, 0]));
  const seen = new Set();
  let allFunctionBytes = 0;
  let duplicateSymbols = 0;

  for (const raw of output.split(/\r?\n/)) {
    const line = raw.match(/^[0-9a-fA-F]+\s+([0-9a-fA-F]+)\s+[Tt]\s+(.+)$/);
    if (!line) continue;
    const size = Number.parseInt(line[1], 16);
    const symbol = line[2];
    if (seen.has(symbol)) {
      duplicateSymbols++;
      continue;
    }
    seen.add(symbol);
    allFunctionBytes += size;
    for (const name of controls) {
      if (symbol.startsWith(site.symbolPrefix + name + '_')) {
        totals.set(name, totals.get(name) + size);
        counts.set(name, counts.get(name) + 1);
        break;
      }
    }
  }

  const wasmPath = join(repo, site.wasmFile);
  const rows = controls
    .map((name) => ({ name, bytes: totals.get(name), functions: counts.get(name), control: name }))
    .sort((left, right) => right.bytes - left.bytes || left.name.localeCompare(right.name));

  return {
    id: site.id,
    name: site.name,
    module: site.wasmFile,
    wasmBytes: existsSync(wasmPath) ? statSync(wasmPath).size : null,
    objectDir: site.objectDir,
    objectFiles: files.length,
    symbolPrefix: site.symbolPrefix,
    functionSymbols: seen.size,
    duplicateSymbols,
    allFunctionBytes,
    totalControlBytes: rows.reduce((sum, row) => sum + row.bytes, 0),
    activeControls: rows.filter((row) => row.bytes > 0).length,
    controls: rows,
  };
}

function readBaseline() {
  if (!existsSync(baselinePath)) return null;
  let baseline;
  try {
    baseline = JSON.parse(readFileSync(baselinePath, 'utf8'));
  } catch (error) {
    throw new CliError(`Cannot read the baseline ${relative(repo, baselinePath)}: ${error.message}`);
  }
  if (!baseline || baseline.schema !== 1 || typeof baseline.sites !== 'object' || baseline.sites === null) {
    throw new CliError(`${relative(repo, baselinePath)} has an unknown format.`);
  }
  for (const [siteId, site] of Object.entries(baseline.sites)) {
    if (!site || typeof site.controls !== 'object' || site.controls === null) {
      throw new CliError(`${relative(repo, baselinePath)} has no controls map for ${siteId}.`);
    }
    for (const [name, bytes] of Object.entries(site.controls)) {
      if (!Number.isInteger(bytes) || bytes < 0) {
        throw new CliError(`${relative(repo, baselinePath)} has a bad size for ${siteId}/${name}: ${bytes}`);
      }
    }
  }
  return baseline;
}

function allowanceFor(baseline) {
  if (baseline === 0) return 0;
  return Math.max(MIN_ALLOWANCE_BYTES, Math.ceil(baseline * ALLOWANCE_RATE));
}

function compareSite(measured, baselineControls) {
  const controls = measured.controls.map((row) => {
    const baseline = baselineControls[row.name];
    if (baseline === undefined) {
      return { ...row, baseline: null, allowance: 0, delta: null, status: 'new' };
    }
    const allowance = allowanceFor(baseline);
    const delta = row.bytes - baseline;
    return {
      ...row,
      baseline,
      allowance,
      delta,
      status: delta > allowance ? 'over' : 'ok',
    };
  });
  const names = new Set(measured.controls.map((row) => row.name));
  const stale = Object.keys(baselineControls)
    .filter((name) => !names.has(name))
    .sort();
  const failures = controls.filter((row) => row.status === 'new' || row.status === 'over');
  return { ...measured, controls, stale, failures };
}

function writeBaseline(sites, measured) {
  const existing = readBaseline();
  const baseline = existing || {
    schema: 1,
    note: 'Per-control wasm code budgets in bytes. Update after review with: node scripts/check-control-sizes.mjs --update-baseline',
    sites: {},
  };
  for (const report of measured) {
    const controls = {};
    for (const row of [...report.controls].sort((left, right) => left.name.localeCompare(right.name))) {
      controls[row.name] = row.bytes;
    }
    const site = SITES.find((entry) => entry.id === report.id);
    baseline.sites[report.id] = {
      name: report.name,
      objectDir: report.objectDir,
      module: report.module,
      source: site ? site.sourceDir : undefined,
      controls,
    };
  }
  writeFileSync(baselinePath, JSON.stringify(baseline, null, 2) + '\n');
}

function printSite(site, top) {
  console.log(`\n${site.name} (${site.module})`);
  const moduleText = site.wasmBytes === null ? 'module not found' : `module ${human(site.wasmBytes)} (${comma(site.wasmBytes)} B)`;
  console.log(
    `  ${moduleText}; controls ${human(site.totalControlBytes)} (${comma(site.totalControlBytes)} B) in ${site.activeControls} active types; all functions ${human(site.allFunctionBytes)}; ${site.objectFiles} object files`,
  );
  const nameWidth = Math.max(24, ...site.controls.map((row) => row.name.length));
  console.log(`  ${'control'.padEnd(nameWidth)} ${'bytes'.padStart(10)} ${'baseline'.padStart(10)} ${'change'.padStart(10)}  status`);
  const active = site.controls.filter((row) => row.bytes > 0);
  const shown = top > 0 ? active.slice(0, top) : active;
  for (const row of shown) {
    const baseline = row.baseline === null ? '-' : comma(row.baseline).padStart(10);
    const change = row.delta === null ? '-' : signed(row.delta).padStart(10);
    console.log(
      `  ${row.name.padEnd(nameWidth)} ${comma(row.bytes).padStart(10)} ${baseline} ${change}  ${row.status === 'ok' ? 'ok' : row.status.toUpperCase()}`,
    );
  }
  const hidden = active.length - shown.length;
  if (hidden > 0) console.log(`  ... ${hidden} more active controls (use --json for all rows)`);
  const zero = site.controls.length - active.length;
  if (zero > 0) console.log(`  ${zero} controls have 0 wasm code bytes in this site.`);
  if (site.stale.length > 0) console.log(`  stale baseline entries: ${site.stale.join(', ')}`);
}

function printReport(results, top) {
  console.log('MaterialWasm per-control wasm size check');
  console.log('Sizes are function bytes from the built wasm object files (llvm-nm --print-size), before link-time trimming.');
  console.log('Each control includes its nested types, lambdas and closures. Shared runtime, BCL and site code are not included.');
  for (const site of results) printSite(site, top);
  console.log(
    `\nAllowance for a guard failure: +${MIN_ALLOWANCE_BYTES} B or ${Math.round(ALLOWANCE_RATE * 100)}% of the baseline (0 B for an inactive control).`,
  );
}

function markdownTable(site, limit) {
  const lines = ['| Control | Bytes | Baseline | Change | Status |', '| --- | ---: | ---: | ---: | --- |'];
  const active = site.controls.filter((row) => row.bytes > 0);
  const shown = limit > 0 ? active.slice(0, limit) : active;
  for (const row of shown) {
    const baseline = row.baseline === null ? '-' : comma(row.baseline);
    const change = row.delta === null ? '-' : signed(row.delta);
    lines.push(`| ${row.name} | ${comma(row.bytes)} | ${baseline} | ${change} | ${row.status === 'ok' ? 'ok' : row.status.toUpperCase()} |`);
  }
  if (active.length > shown.length) {
    lines.push('', `Top ${shown.length} shown. The full table is in the step log.`);
  }
  return lines;
}

function writeStepSummary(results) {
  const summaryPath = process.env.GITHUB_STEP_SUMMARY;
  if (!summaryPath) return;
  const lines = [
    '## Per-control wasm sizes',
    '',
    'Function bytes from the built wasm object files (`llvm-nm --print-size`), before link-time trimming. Shared runtime, BCL and site code are not included.',
    '',
  ];
  for (const site of results) {
    lines.push(`### ${site.name} (${site.module})`, '');
    if (site.wasmBytes !== null) {
      lines.push(`Module: ${human(site.wasmBytes)} (${comma(site.wasmBytes)} B); controls: ${human(site.totalControlBytes)} (${comma(site.totalControlBytes)} B) in ${site.activeControls} active types.`, '');
    }
    lines.push(...markdownTable(site, SUMMARY_TOP), '');
  }
  const failures = results.flatMap((site) => site.failures.map((row) => ({ site: site.name, row })));
  if (failures.length > 0) {
    lines.push('### Guard failures', '');
    for (const { site, row } of failures) {
      if (row.status === 'new') {
        lines.push(`- ${site} / ${row.name}: ${comma(row.bytes)} B has no baseline entry.`);
      } else {
        lines.push(
          `- ${site} / ${row.name}: ${comma(row.bytes)} B is ${comma(row.delta)} B over the baseline ${comma(row.baseline)} B (limit ${comma(row.baseline + row.allowance)} B).`,
        );
      }
    }
    lines.push('');
  }
  appendFileSync(summaryPath, lines.join('\n') + '\n');
}

function cleanResults(results) {
  return {
    generatedBy: 'scripts/check-control-sizes.mjs',
    sites: results.map((site) => ({
      id: site.id,
      name: site.name,
      module: site.module,
      wasmBytes: site.wasmBytes,
      objectDir: site.objectDir,
      objectFiles: site.objectFiles,
      functionSymbols: site.functionSymbols,
      allFunctionBytes: site.allFunctionBytes,
      totalControlBytes: site.totalControlBytes,
      activeControls: site.activeControls,
      controls: site.controls.map((row) => ({
        name: row.name,
        bytes: row.bytes,
        functions: row.functions,
        baseline: row.baseline,
        allowance: row.allowance,
        delta: row.delta,
        status: row.status,
      })),
      stale: site.stale,
      failures: site.failures.map((row) => row.name),
    })),
  };
}

function printFailures(results) {
  const failures = results.flatMap((site) => site.failures.map((row) => ({ site: site.name, row })));
  if (failures.length === 0) return;
  console.error('\nPer-control wasm size guard failed:');
  for (const { site, row } of failures) {
    if (row.status === 'new') {
      console.error(`  ${site} / ${row.name}: ${comma(row.bytes)} B is not in the baseline.`);
    } else {
      console.error(
        `  ${site} / ${row.name}: ${comma(row.bytes)} B is ${comma(row.delta)} B over the baseline ${comma(row.baseline)} B (limit ${comma(row.baseline + row.allowance)} B).`,
      );
    }
  }
  console.error('Review the change, then update scripts/control-size-baseline.json with:');
  console.error('  node scripts/check-control-sizes.mjs --update-baseline');
}

function printHelp() {
  console.log(`usage: node scripts/check-control-sizes.mjs [options]

Build both sites before you run the check.

Options:
  --site razor|aot     Check only one site.
  --top N              Show only the N largest active controls per site. 0 shows all (default).
  --json               Print a machine-readable report.
  --update-baseline    Write the measured bytes to scripts/control-size-baseline.json.
  --help               Show this text.

The guard fails when a control grows by more than 64 B or 1% of its baseline
(0 B for an inactive control), or when a source control has no baseline entry.`);
}

function main() {
  if (hasFlag('help')) {
    printHelp();
    return;
  }

  const selected = flag('site', null);
  const siteList = selected ? SITES.filter((site) => site.id === selected) : SITES;
  if (siteList.length === 0) throw new CliError(`Unknown site "${selected}". Use razor or aot.`);
  const topText = flag('top', '0');
  const top = Number(topText);
  if (!Number.isInteger(top) || top < 0) throw new CliError(`--top needs a whole number of 0 or more, not "${topText}".`);
  const update = hasFlag('update-baseline');
  const json = hasFlag('json');

  const existingBaseline = readBaseline();
  if (!update && existingBaseline === null) {
    throw new CliError(
      `Baseline file scripts/control-size-baseline.json does not exist. Run:\n  node scripts/check-control-sizes.mjs --update-baseline`,
    );
  }

  const llvmNm = findLlvmNm();
  const measured = siteList.map((site) => measureSite(site, listControls(site), llvmNm));

  if (update) {
    writeBaseline(siteList, measured);
    console.log(`Wrote ${relative(repo, baselinePath)}.`);
  }

  const baseline = update ? readBaseline() : existingBaseline;
  const results = measured.map((report) => {
    const siteBaseline = baseline.sites[report.id];
    if (!siteBaseline) {
      throw new CliError(
        `scripts/control-size-baseline.json has no ${report.id} site. Run:\n  node scripts/check-control-sizes.mjs --update-baseline`,
      );
    }
    return compareSite(report, siteBaseline.controls);
  });

  if (json) console.log(JSON.stringify(cleanResults(results), null, 2));
  else printReport(results, top);

  if (!json) writeStepSummary(results);

  if (!update && results.some((site) => site.failures.length > 0)) {
    printFailures(results);
    process.exitCode = 1;
  }
}

try {
  main();
} catch (error) {
  if (error instanceof CliError) {
    console.error(error.message);
    process.exitCode = error.exitCode;
  } else {
    console.error(error?.stack || error);
    process.exitCode = 2;
  }
}
