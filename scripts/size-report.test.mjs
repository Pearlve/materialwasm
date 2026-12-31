// Tests the size checks and the SIZE.md block parser.
//
//   node --test scripts/size-report.test.mjs
//
// The tests use synthetic reports, so they need no built site.

import assert from 'node:assert/strict';
import test from 'node:test';
import {
  applyInlineMarkers,
  applySitesBlock,
  budgetFromReports,
  checkBudget,
  docFacts,
  docReportText,
  human,
  sitesBlockMatches,
} from './size-report.mjs';

function siteReport(id, name, dir, wasmFile) {
  const core = [
    { role: 'wasm', file: wasmFile, raw: 2_000_000, gzip: 900_000, brotli: 650_000 },
    { role: 'js', file: 'site.js', raw: 120_000, gzip: 32_000, brotli: 28_000 },
    { role: 'css', file: 'material.css', raw: 188_000, gzip: 32_000, brotli: 25_000 },
  ];
  const total = core.reduce(
    (sum, file) => ({
      raw: sum.raw + file.raw,
      gzip: sum.gzip + file.gzip,
      brotli: sum.brotli + file.brotli,
    }),
    { raw: 0, gzip: 0, brotli: 0 },
  );
  return {
    id,
    name,
    dir,
    built: true,
    missing: [],
    core,
    extras: [],
    total,
    buildTotal: total.raw + 1000,
    fileCount: 10,
  };
}

function reports() {
  return [
    siteReport('razor', '.razor site', 'MaterialAotRazorSite/out', 'materialaotrazorsite.wasm'),
    siteReport('aot', 'C# site', 'MaterialAOTSite/out', 'MaterialAOTSite.wasm'),
  ];
}

function sizeBlock(reportList) {
  return '\n' + docReportText(reportList) + '\n';
}

function sizeDoc(reportList) {
  return (
    '<!-- size-report:sites:start -->' +
    sizeBlock(reportList) +
    '<!-- size-report:sites:end -->'
  );
}

function changeRowValue(body, report, file, metric, value) {
  const lines = body.split('\n');
  const start = `  ${file.file.padEnd(28)} ${file.role.padEnd(5)}`;
  const index = lines.findIndex((line) => line.startsWith(start));
  assert.notEqual(index, -1, `missing row for ${file.file}`);
  lines[index] = lines[index].replace(human(file[metric]), human(value));
  return lines.join('\n');
}

function quietBudget(reportList, budget) {
  const lines = [];
  const output = (...values) => lines.push(values.join(' '));
  const passed = checkBudget(reportList, budget, output, output);
  return { passed, text: lines.join('\n') };
}

test('inline markers accept exact raw and compressed values', () => {
  const facts = docFacts(reports());
  const text =
    'wasm <!-- size-report:razor.wasm.raw -->2,000,000<!-- /size-report --> bytes, ' +
    'brotli <!-- size-report:razor.wasm.brotli -->650,000<!-- /size-report --> bytes.';
  const problems = [];

  assert.equal(applyInlineMarkers('note.md', text, facts, false, problems), text);
  assert.deepEqual(problems, []);
});

test('inline markers reject a raw value changed by one byte', () => {
  const facts = docFacts(reports());
  const text = 'raw <!-- size-report:razor.wasm.raw -->1,999,999<!-- /size-report --> bytes.';
  const problems = [];

  applyInlineMarkers('note.md', text, facts, false, problems);

  assert.equal(problems.length, 1);
  assert.match(problems[0], /razor\.wasm\.raw/);
});

test('compressed markers allow 0.5% tolerance and reject larger differences', () => {
  const facts = { 'razor.wasm.brotli': '650,000' };
  const marker = (value) =>
    `<!-- size-report:razor.wasm.brotli -->${value}<!-- /size-report -->`;

  for (const value of ['649,000', '650,001']) {
    const problems = [];
    applyInlineMarkers('note.md', marker(value), facts, false, problems);
    assert.deepEqual(problems, [], `value ${value} must pass`);
  }
  for (const value of ['646,000', '640,000']) {
    const problems = [];
    applyInlineMarkers('note.md', marker(value), facts, false, problems);
    assert.equal(problems.length, 1, `value ${value} must not pass`);
    assert.match(problems[0], /razor\.wasm\.brotli/);
  }
});

test('SIZE.md block parser accepts the exact generated block', () => {
  const reportList = reports();
  const text = sizeDoc(reportList);
  const problems = [];

  assert.equal(sitesBlockMatches(sizeBlock(reportList), reportList), true);
  assert.equal(
    sitesBlockMatches(sizeBlock(reportList).replaceAll('\n', '\r\n'), reportList),
    true,
  );
  assert.equal(applySitesBlock('SIZE.md', text, reportList, false, problems), text);
  assert.deepEqual(problems, []);
});

test('SIZE.md block parser rejects a changed raw row', () => {
  const reportList = reports();
  const body = sizeBlock(reportList);
  const wasm = reportList[0].core[0];
  const changedHuman = changeRowValue(
    body,
    reportList[0],
    wasm,
    'raw',
    wasm.raw - 100_000,
  );

  assert.equal(sitesBlockMatches(changedHuman, reportList), false);

  const changedBytes = body.replace(
    `${reportList[0].total.raw.toLocaleString('en-US')} B core`,
    `${(reportList[0].total.raw - 1).toLocaleString('en-US')} B core`,
  );
  assert.notEqual(changedBytes, body);
  assert.equal(sitesBlockMatches(changedBytes, reportList), false);
});

test('SIZE.md block parser allows compressed tolerance and rejects larger differences', () => {
  const reportList = reports();
  const body = sizeBlock(reportList);
  const wasm = reportList[0].core[0];

  const close = changeRowValue(body, reportList[0], wasm, 'brotli', wasm.brotli - 1000);
  assert.equal(sitesBlockMatches(close, reportList), true);
  for (const delta of [4000, 10_000]) {
    const changed = changeRowValue(body, reportList[0], wasm, 'brotli', wasm.brotli - delta);
    assert.equal(sitesBlockMatches(changed, reportList), false, `delta ${delta} must fail`);
  }
});

test('SIZE.md block parser rejects a missing or extra block', () => {
  const reportList = reports();
  const text = sizeDoc(reportList);
  const problems = [];

  assert.equal(applySitesBlock('SIZE.md', 'no block here', reportList, false, problems), 'no block here');
  assert.equal(problems.length, 1);
  assert.match(problems[0], /expected one size-report:sites block/);

  const duplicated = text + text;
  problems.length = 0;
  applySitesBlock('SIZE.md', duplicated, reportList, false, problems);
  assert.equal(problems.length, 1);
  assert.match(problems[0], /found 2/);
});

test('budget check accepts exact raw and compressed values', () => {
  const reportList = reports();
  const budget = budgetFromReports(reportList);
  const result = quietBudget(reportList, budget);

  assert.equal(result.passed, true);
  assert.match(result.text, /Page sizes are within budget/);
});

test('budget check rejects a raw value one byte over budget', () => {
  const reportList = reports();
  const budget = budgetFromReports(reportList);
  reportList[0].core[0].raw += 1;
  reportList[0].total.raw += 1;
  const result = quietBudget(reportList, budget);

  assert.equal(result.passed, false);
  assert.match(result.text, /wasm\s+raw/);
  assert.match(result.text, /OVER/);
});

test('budget check allows compressed tolerance and rejects larger growth', () => {
  const within = reports();
  const withinBudget = budgetFromReports(within);
  within[0].core[0].brotli += 1000;
  within[0].total.brotli += 1000;
  assert.equal(quietBudget(within, withinBudget).passed, true);

  for (const delta of [4000, 10_000]) {
    const reportList = reports();
    const budget = budgetFromReports(reportList);
    reportList[0].core[0].brotli += delta;
    reportList[0].total.brotli += delta;
    const result = quietBudget(reportList, budget);

    assert.equal(result.passed, false, `delta ${delta} must fail`);
    assert.match(result.text, /wasm\s+brotli/);
    assert.match(result.text, /OVER/);
  }
});
