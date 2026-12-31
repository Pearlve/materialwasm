// Reports the size of the built demo sites, with compressed sizes.
//
//   node scripts/size-report.mjs
//   node scripts/size-report.mjs --site razor
//   node scripts/size-report.mjs --json
//   node scripts/size-report.mjs --check-docs
//   node scripts/size-report.mjs --update-docs
//   node scripts/size-report.mjs --check-budget
//   node scripts/size-report.mjs --update-budget
//
// It reads MaterialAotRazorSite/out and MaterialAOTSite/out. Build a site first:
//   bash MaterialAotRazorSite/build.sh
//   bash MaterialAOTSite/build.sh
//
// No package is needed. Node 18 or later has zlib, which measures gzip sizes.
// The brotli size is the size of the .br file that publish writes beside the
// source file.

import { existsSync, readdirSync, readFileSync, statSync, writeFileSync } from 'node:fs';
import { dirname, extname, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gzipSync } from 'node:zlib';

const repo = dirname(dirname(fileURLToPath(import.meta.url)));

// Compressed bytes can differ a little between SDK and zlib versions on
// different machines. Raw bytes must match exactly.
const COMPRESSED_TOLERANCE = 0.005;

const SITES = [
  {
    id: 'razor',
    name: '.razor site',
    dir: 'MaterialAotRazorSite/out',
    core: [
      { role: 'wasm', file: 'materialaotrazorsite.wasm' },
      { role: 'js', file: 'materialaotrazorsite.js' },
      { role: 'css', file: 'material.css' },
    ],
    extras: ['index.html', 'site-router.js', 'site-routes.js'],
  },
  {
    id: 'aot',
    name: 'C# site',
    dir: 'MaterialAOTSite/out',
    core: [
      { role: 'wasm', file: 'MaterialAOTSite.wasm' },
      { role: 'js', file: 'MaterialAOTSite.js' },
      { role: 'css', file: 'material.css' },
    ],
    extras: ['index.html', 'site-router.js', 'site-routes.js'],
  },
];

function flag(name, fallback) {
  const index = process.argv.indexOf('--' + name);
  return index > 0 && process.argv[index + 1] ? process.argv[index + 1] : fallback;
}

function hasFlag(name) {
  return process.argv.includes('--' + name);
}

export function comma(value) {
  return value.toLocaleString('en-US');
}

export function bytes(value) {
  return comma(value) + ' B';
}

export function human(value) {
  if (value === null) return 'missing';
  if (value < 1024) return value + ' B';
  if (value < 1024 * 1024) return (value / 1024).toFixed(1) + ' KB';
  return (value / (1024 * 1024)).toFixed(2) + ' MB';
}

function compressedClose(actual, expected) {
  return Math.abs(actual - expected) <= Math.max(1, Math.ceil(expected * COMPRESSED_TOLERANCE));
}

function parseHuman(text) {
  const match = /^(\d+(?:\.\d+)?) (B|KB|MB)$/.exec(text.trim());
  if (!match) return null;
  const value = Number(match[1]);
  if (match[2] === 'KB') return value * 1024;
  if (match[2] === 'MB') return value * 1024 * 1024;
  return value;
}

function humanClose(text, expected) {
  const actual = parseHuman(text);
  if (actual === null) return false;
  const unit = text.trim().endsWith('MB') ? 1024 * 1024 * 0.01 : text.trim().endsWith('KB') ? 1024 * 0.1 : 1;
  return Math.abs(actual - expected) <= expected * COMPRESSED_TOLERANCE + unit / 2;
}

function measure(path) {
  const data = readFileSync(path);
  const brotliPath = path + '.br';
  return {
    raw: data.length,
    gzip: gzipSync(data, { level: 9 }).length,
    brotli: existsSync(brotliPath) ? statSync(brotliPath).size : null,
  };
}

// Every file under a folder, without debug symbols. Size totals use this.
function allFiles(folder, base = folder) {
  const files = [];
  for (const entry of readdirSync(folder, { withFileTypes: true })) {
    const path = join(folder, entry.name);
    if (entry.isDirectory()) files.push(...allFiles(path, base));
    else if (!entry.name.endsWith('.pdb') && !entry.name.endsWith('.map')) {
      files.push({ path, relative: path.slice(base.length + 1).replaceAll('\\', '/'), size: statSync(path).size });
    }
  }
  return files;
}

function siteReport(site) {
  const folder = resolve(repo, site.dir);
  if (!existsSync(folder)) {
    return { ...site, folder, built: false, message: 'not built: ' + site.dir + ' does not exist' };
  }

  const core = [];
  const missing = [];
  for (const entry of site.core) {
    const path = join(folder, entry.file);
    if (!existsSync(path)) {
      missing.push(entry.file);
      continue;
    }
    core.push({ ...entry, ...measure(path), path });
  }

  const extras = [];
  for (const file of site.extras) {
    const path = join(folder, file);
    if (existsSync(path)) extras.push({ role: extname(file).slice(1) || 'file', file, ...measure(path), path });
  }

  const total = { raw: 0, gzip: 0, brotli: 0 };
  for (const file of core) {
    total.raw += file.raw;
    total.gzip += file.gzip;
    total.brotli = total.brotli === null || file.brotli === null ? null : total.brotli + file.brotli;
  }

  const all = allFiles(folder);
  const buildTotal = all.reduce((sum, file) => sum + file.size, 0);

  return {
    ...site,
    folder,
    built: true,
    missing,
    core,
    extras,
    total,
    buildTotal,
    fileCount: all.length,
  };
}

function printSite(site) {
  if (!site.built) {
    console.log(`\n${site.name} (${site.dir})`);
    console.log(`  ${site.message}`);
    return;
  }

  console.log(`\n${site.name} (${site.dir})`);
  console.log(`  ${'file'.padEnd(28)} ${'role'.padEnd(5)} ${'raw'.padStart(10)} ${'gzip'.padStart(10)} ${'brotli'.padStart(10)}`);
  for (const file of [...site.core, ...site.extras]) {
    console.log(
      `  ${file.file.padEnd(28)} ${file.role.padEnd(5)} ${human(file.raw).padStart(10)} ${human(file.gzip).padStart(10)} ${human(file.brotli).padStart(10)}`,
    );
  }
  console.log(`  ${'-'.repeat(68)}`);
  console.log(
    `  ${'core total (wasm + js + css)'.padEnd(34)} ${human(site.total.raw).padStart(10)} ${human(site.total.gzip).padStart(10)} ${human(site.total.brotli).padStart(10)}`,
  );
  console.log(`  raw bytes: ${bytes(site.total.raw)} core; ${bytes(site.buildTotal)} in ${site.fileCount} build files (no .pdb/.map)`);
  if (site.missing.length > 0) {
    console.log(`  missing core files: ${site.missing.join(', ')}`);
  }
}

const DOC_FILES = {
  readme: 'README.md',
  size: 'SIZE.md',
  aotReadme: 'MaterialAOTSite/README.md',
  siteInfo: 'MaterialAotRazorSite/Sections/SiteInfo.razor',
};

const REQUIRED_MARKERS = {
  [DOC_FILES.readme]: {
    'razor.wasm.human': 2,
    'razor.wasm.raw': 1,
    'aot.wasm.raw': 1,
    'aot.wasm.mb1': 1,
    'razor.css.raw': 1,
    'razor.css.kb0': 1,
    'razor.wasm.brotli': 1,
    'aot.wasm.brotli': 1,
    'razor.css.brotli': 1,
  },
  [DOC_FILES.aotReadme]: {
    'aot.wasm.raw': 1,
    'aot.wasm.brotli': 1,
    'aot.js.raw': 1,
    'aot.js.brotli': 1,
    'aot.css.raw': 1,
    'aot.css.brotli': 1,
    'aot.total.brotli': 1,
    'aot.core.count': 1,
  },
};

export function docReportText(reports) {
  const lines = [];
  reports.forEach((site, index) => {
    if (index > 0) lines.push('');
    lines.push(`${site.name} (${site.dir})`);
    lines.push(`  ${'file'.padEnd(28)} ${'role'.padEnd(5)} ${'raw'.padStart(10)} ${'gzip'.padStart(10)} ${'brotli'.padStart(10)}`);
    for (const file of site.core) {
      lines.push(
        `  ${file.file.padEnd(28)} ${file.role.padEnd(5)} ${human(file.raw).padStart(10)} ${human(file.gzip).padStart(10)} ${human(file.brotli).padStart(10)}`,
      );
    }
    lines.push('  ...');
    lines.push(
      `  ${'core total (wasm + js + css)'.padEnd(34)} ${human(site.total.raw).padStart(10)} ${human(site.total.gzip).padStart(10)} ${human(site.total.brotli).padStart(10)}`,
    );
    lines.push(`  raw bytes: ${bytes(site.total.raw)} core; ${site.fileCount} build files (no .pdb/.map)`);
  });
  return ['```text', ...lines, '```'].join('\n');
}

export function docFacts(reports) {
  const facts = {};
  for (const report of reports) {
    const core = (role) => {
      const entry = report.core.find((file) => file.role === role);
      if (!entry) throw new Error(`${report.name} has no ${role} core file.`);
      return entry;
    };
    const wasm = core('wasm');
    const js = core('js');
    const css = core('css');
    facts[`${report.id}.wasm.raw`] = comma(wasm.raw);
    facts[`${report.id}.wasm.brotli`] = comma(wasm.brotli);
    facts[`${report.id}.wasm.human`] = human(wasm.raw);
    facts[`${report.id}.wasm.mb1`] = (wasm.raw / (1024 * 1024)).toFixed(1) + ' MB';
    facts[`${report.id}.js.raw`] = comma(js.raw);
    facts[`${report.id}.js.brotli`] = comma(js.brotli);
    facts[`${report.id}.css.raw`] = comma(css.raw);
    facts[`${report.id}.css.brotli`] = comma(css.brotli);
    facts[`${report.id}.css.kb0`] = Math.round(css.raw / 1024) + ' KB';
    facts[`${report.id}.total.brotli`] = comma(report.total.brotli);
    facts[`${report.id}.core.count`] = String(report.core.length);
  }
  return facts;
}

function buildsReady(reports, purpose) {
  if (reports.length !== SITES.length || !SITES.every((site) => reports.some((report) => report.id === site.id))) {
    console.error(`${purpose} needs both sites. Do not use --site with it.`);
    return false;
  }
  for (const report of reports) {
    if (!report.built) {
      console.error(`${report.message}. Build both sites first.`);
      return false;
    }
    if (report.missing.length > 0) {
      console.error(`${report.name} is missing core files: ${report.missing.join(', ')}.`);
      return false;
    }
    if (report.total.brotli === null) {
      console.error(`${report.name} has no .br file for a core file. Build the site first.`);
      return false;
    }
  }
  return true;
}

export function applyInlineMarkers(file, text, facts, update, problems) {
  const seen = {};
  const marker = /<!-- size-report:([a-z0-9.-]+) -->([^<]*)<!-- \/size-report -->/g;
  const next = text.replace(marker, (whole, id, value) => {
    seen[id] = (seen[id] || 0) + 1;
    if (!(id in facts)) {
      problems.push(`${file}: unknown size value "${id}".`);
      return whole;
    }
    const expected = facts[id];
    if (value === expected) return whole;
    if (!update && (id.endsWith('.brotli') || id.endsWith('.gzip'))) {
      const actualNumber = Number(value.replaceAll(',', ''));
      const expectedNumber = Number(expected.replaceAll(',', ''));
      if (Number.isFinite(actualNumber) && Number.isFinite(expectedNumber) && compressedClose(actualNumber, expectedNumber)) {
        return whole;
      }
    }
    if (update) return `<!-- size-report:${id} -->${expected}<!-- /size-report -->`;
    problems.push(`${file}: ${id} is "${value}", report says "${expected}".`);
    return whole;
  });
  for (const [id, count] of Object.entries(REQUIRED_MARKERS[file] || {})) {
    if ((seen[id] || 0) !== count) {
      problems.push(`${file}: expected ${count} size value(s) for ${id}, found ${seen[id] || 0}.`);
    }
  }
  return next;
}

export function sitesBlockMatches(body, reports) {
  const normalized = body.replaceAll('\r\n', '\n');
  if (!normalized.startsWith('\n') || !normalized.endsWith('\n')) return false;
  const lines = normalized.slice(1, -1).split('\n');
  if (lines.length < 2 || lines[0] !== '```text' || lines[lines.length - 1] !== '```') return false;
  const content = lines.slice(1, -1);
  let index = 0;
  const next = () => (index < content.length ? content[index++] : null);
  const linePattern = /^  (\S+)\s+(\S+)\s+(\S+ \S+)\s+(\S+ \S+)\s+(\S+ \S+)$/;
  const totalPattern = /^  core total \(wasm \+ js \+ css\)\s+(\S+ \S+)\s+(\S+ \S+)\s+(\S+ \S+)$/;
  const bytesPattern = /^  raw bytes: ([\d,]+) B core; ([\d,]+) build files \(no \.pdb\/\.map\)$/;

  for (let siteIndex = 0; siteIndex < reports.length; siteIndex++) {
    const report = reports[siteIndex];
    if (siteIndex > 0 && next() !== '') return false;
    if (next() !== `${report.name} (${report.dir})`) return false;
    if (next() !== `  ${'file'.padEnd(28)} ${'role'.padEnd(5)} ${'raw'.padStart(10)} ${'gzip'.padStart(10)} ${'brotli'.padStart(10)}`) return false;
    for (const file of report.core) {
      const match = linePattern.exec(next() || '');
      if (!match) return false;
      if (match[1] !== file.file || match[2] !== file.role || match[3] !== human(file.raw)) return false;
      if (!humanClose(match[4], file.gzip) || !humanClose(match[5], file.brotli)) return false;
    }
    if (next() !== '  ...') return false;
    const total = totalPattern.exec(next() || '');
    if (!total) return false;
    if (total[1] !== human(report.total.raw)) return false;
    if (!humanClose(total[2], report.total.gzip) || !humanClose(total[3], report.total.brotli)) return false;
    const rawBytes = bytesPattern.exec(next() || '');
    if (!rawBytes) return false;
    if (rawBytes[1] !== comma(report.total.raw) || rawBytes[2] !== comma(report.fileCount)) return false;
  }
  return index === content.length;
}

export function applySitesBlock(file, text, reports, update, problems) {
  const pattern = /(<!-- size-report:sites:start -->)([\s\S]*?)(<!-- size-report:sites:end -->)/g;
  const matches = [...text.matchAll(pattern)];
  if (matches.length !== 1) {
    problems.push(`${file}: expected one size-report:sites block, found ${matches.length}.`);
    return text;
  }
  const newline = text.includes('\r\n') ? '\r\n' : '\n';
  const expected = newline + docReportText(reports).replaceAll('\n', newline) + newline;
  if (matches[0][2] === expected || (!update && sitesBlockMatches(matches[0][2], reports))) return text;
  if (update) return text.replace(pattern, (_, start, _body, end) => start + expected + end);
  problems.push(`${file}: the example size block does not match the report.`);
  return text;
}

function applyModuleSize(file, text, facts, update, problems) {
  const pattern = /(public const string ModuleSize = ")([^"]*)(";)/g;
  const matches = [...text.matchAll(pattern)];
  if (matches.length !== 1) {
    problems.push(`${file}: expected one ModuleSize value, found ${matches.length}.`);
    return text;
  }
  const expected = facts['razor.wasm.human'];
  if (matches[0][2] === expected) return text;
  if (update) return text.replace(pattern, (_, start, _value, end) => start + expected + end);
  problems.push(`${file}: ModuleSize is "${matches[0][2]}", report says "${expected}".`);
  return text;
}

function runDocsMode(reports, facts, update) {
  const problems = [];
  const writes = [];
  const docs = [
    [DOC_FILES.readme, (file, text) => applyInlineMarkers(file, text, facts, update, problems)],
    [DOC_FILES.size, (file, text) => applySitesBlock(file, text, reports, update, problems)],
    [DOC_FILES.aotReadme, (file, text) => applyInlineMarkers(file, text, facts, update, problems)],
    [DOC_FILES.siteInfo, (file, text) => applyModuleSize(file, text, facts, update, problems)],
  ];
  for (const [file, apply] of docs) {
    const path = join(repo, file);
    const text = readFileSync(path, 'utf8');
    const next = apply(file, text);
    if (next !== text) writes.push([path, next]);
  }

  if (problems.length > 0) {
    console.error(update ? 'Cannot update the size docs:' : 'Size docs do not match the built sites:');
    for (const problem of problems) console.error('  ' + problem);
    process.exitCode = 1;
    return;
  }

  if (update) {
    for (const [path, content] of writes) writeFileSync(path, content, 'utf8');
    if (writes.length === 0) console.log('Size docs are already up to date.');
    else console.log('Updated ' + writes.map(([path]) => relative(repo, path).replaceAll('\\', '/')).join(', ') + '.');
  } else {
    console.log('Size docs match the built sites.');
  }
}

const BUDGET_PATH = join(repo, 'scripts', 'page-size-baseline.json');
const BUDGET_ROLES = ['wasm', 'js', 'css'];
const BUDGET_METRICS = ['raw', 'brotli'];

export function budgetFromReports(reports) {
  const sites = {};
  for (const report of reports) {
    const site = { name: report.name };
    for (const role of BUDGET_ROLES) {
      const file = report.core.find((entry) => entry.role === role);
      if (!file) throw new Error(`${report.name} has no ${role} core file.`);
      site[role] = { raw: file.raw, brotli: file.brotli };
    }
    site.total = { raw: report.total.raw, brotli: report.total.brotli };
    sites[report.id] = site;
  }
  return {
    schema: 1,
    note: 'Overall page size budgets in bytes for wasm, JS glue, CSS and the core total on both sites. Update after review with: node scripts/size-report.mjs --update-budget',
    sites,
  };
}

function readBudget() {
  const file = 'scripts/page-size-baseline.json';
  const fail = (message) => {
    console.error(message);
    return null;
  };
  if (!existsSync(BUDGET_PATH)) return fail(`${file} does not exist. Run:\n  node scripts/size-report.mjs --update-budget`);
  let budget;
  try {
    budget = JSON.parse(readFileSync(BUDGET_PATH, 'utf8'));
  } catch (error) {
    return fail(`Cannot read ${file}: ${error.message}`);
  }
  if (!budget || budget.schema !== 1 || typeof budget.sites !== 'object' || budget.sites === null) {
    return fail(`${file} has an unknown format.`);
  }
  for (const site of SITES) {
    for (const role of [...BUDGET_ROLES, 'total']) {
      for (const metric of BUDGET_METRICS) {
        const limit = budget.sites[site.id]?.[role]?.[metric];
        if (!Number.isInteger(limit) || limit < 0) {
          return fail(`${file} needs a whole number for ${site.id}/${role}/${metric}.`);
        }
      }
    }
  }
  return budget;
}

export function checkBudget(reports, budget, log = console.log, logError = console.error) {
  log('MaterialWasm page size budget check');
  log('Budgets limit the raw and brotli bytes for wasm, JS glue, CSS and the core total on both sites.');
  log('Brotli budgets allow a 0.5% difference for compressor versions on different machines.');
  const failures = [];
  for (const report of reports) {
    const limits = budget.sites[report.id];
    log(`\n${report.name} (${report.dir})`);
    log(`  ${'role'.padEnd(7)} ${'metric'.padEnd(6)} ${'actual'.padStart(12)} ${'budget'.padStart(12)}  status`);
    const rows = BUDGET_ROLES.map((role) => [role, report.core.find((entry) => entry.role === role)]);
    rows.push(['total', report.total]);
    for (const [role, values] of rows) {
      for (const metric of BUDGET_METRICS) {
        const actual = values[metric];
        const limit = limits[role][metric];
        const allowed = metric === 'brotli' ? Math.floor(limit * (1 + COMPRESSED_TOLERANCE)) : limit;
        const over = actual > allowed;
        if (over) failures.push({ site: report.name, role, metric, actual, limit, allowed });
        const status = over ? 'OVER' : actual > limit ? 'ok (tolerance)' : 'ok';
        log(`  ${role.padEnd(7)} ${metric.padEnd(6)} ${comma(actual).padStart(12)} ${comma(limit).padStart(12)}  ${status}`);
      }
    }
  }
  if (failures.length === 0) {
    log('\nPage sizes are within budget.');
    return true;
  }
  logError('\nPage size budget exceeded:');
  for (const failure of failures) {
    logError(
      `  ${failure.site} / ${failure.role} / ${failure.metric}: ${comma(failure.actual)} B is ${comma(failure.actual - failure.allowed)} B over the allowed budget ${comma(failure.allowed)} B (baseline ${comma(failure.limit)} B).`,
    );
  }
  logError('Review the change. If the growth is intended, update scripts/page-size-baseline.json with:');
  logError('  node scripts/size-report.mjs --update-budget');
  return false;
}

function runBudgetMode(reports, update) {
  if (update) {
    writeFileSync(BUDGET_PATH, JSON.stringify(budgetFromReports(reports), null, 2) + '\n');
    console.log('Wrote ' + relative(repo, BUDGET_PATH).replaceAll('\\', '/') + '.');
    return;
  }
  const budget = readBudget();
  if (budget === null) {
    process.exitCode = 1;
    return;
  }
  if (!checkBudget(reports, budget)) process.exitCode = 1;
}

function main() {
  const selected = flag('site', null);
  const updateDocs = hasFlag('update-docs');
  const checkDocs = hasFlag('check-docs');
  const updateBudget = hasFlag('update-budget');
  const checkBudget = hasFlag('check-budget');
  const modeCount = [updateDocs, checkDocs, updateBudget, checkBudget].filter(Boolean).length;
  if (modeCount > 1) {
    console.error('Use only one of --update-docs, --check-docs, --update-budget or --check-budget.');
    process.exitCode = 2;
    return;
  }
  if (modeCount > 0 && selected) {
    console.error('These options need both sites. Do not use --site with them.');
    process.exitCode = 2;
    return;
  }
  const sites = selected ? SITES.filter((site) => site.id === selected) : SITES;
  if (sites.length === 0) {
    console.error('Unknown site "' + selected + '". Use razor or aot.');
    process.exitCode = 2;
    return;
  }

  const reports = sites.map(siteReport);
  if (updateDocs || checkDocs) {
    if (!buildsReady(reports, 'The size docs mode')) {
      process.exitCode = 1;
      return;
    }
    runDocsMode(reports, docFacts(reports), updateDocs);
    return;
  }
  if (updateBudget || checkBudget) {
    if (!buildsReady(reports, 'The page budget mode')) {
      process.exitCode = 1;
      return;
    }
    runBudgetMode(reports, updateBudget);
    return;
  }
  if (hasFlag('json')) {
    const clean = reports.map((report) => ({
      ...report,
      folder: undefined,
      core: report.core?.map(({ path, ...file }) => file),
      extras: report.extras?.map(({ path, ...file }) => file),
    }));
    console.log(JSON.stringify(clean, null, 2));
  } else {
    console.log('MaterialWasm size report');
    console.log('Core total is the payload a browser downloads for the page: wasm, JS glue and CSS.');
    for (const report of reports) printSite(report);
    if (reports.every((report) => !report.built)) {
      console.log('\nNo built site was found. Run bash MaterialAotRazorSite/build.sh or bash MaterialAOTSite/build.sh.');
    }
  }

  const broken = reports.some((report) => report.built && report.missing.length > 0);
  if (broken) process.exitCode = 1;
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) main();
