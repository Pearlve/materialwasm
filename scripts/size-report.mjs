// Reports the size of the built demo sites, with compressed sizes.
//
//   node scripts/size-report.mjs
//   node scripts/size-report.mjs --site razor
//   node scripts/size-report.mjs --json
//
// It reads MaterialAotRazorSite/out and MaterialAOTSite/out. Build a site first:
//   bash MaterialAotRazorSite/build.sh
//   bash MaterialAOTSite/build.sh
//
// No package is needed. Node 18 or later has zlib, which measures gzip sizes.
// The brotli size is the size of the .br file that publish writes beside the
// source file.

import { existsSync, readdirSync, readFileSync, statSync } from 'node:fs';
import { dirname, extname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gzipSync } from 'node:zlib';

const repo = dirname(dirname(fileURLToPath(import.meta.url)));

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

function bytes(value) {
  return value.toLocaleString('en-US') + ' B';
}

function human(value) {
  if (value === null) return 'missing';
  if (value < 1024) return value + ' B';
  if (value < 1024 * 1024) return (value / 1024).toFixed(1) + ' KB';
  return (value / (1024 * 1024)).toFixed(2) + ' MB';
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

function main() {
  const selected = flag('site', null);
  const sites = selected ? SITES.filter((site) => site.id === selected) : SITES;
  if (sites.length === 0) {
    console.error('Unknown site "' + selected + '". Use razor or aot.');
    process.exitCode = 2;
    return;
  }

  const reports = sites.map(siteReport);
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

main();
