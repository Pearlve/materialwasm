// Checks that a release is ready before the Publish workflow pushes packages.
//
//   node scripts/release-preflight.mjs
//   node scripts/release-preflight.mjs --skip-site-build
//
// Run this after `dotnet pack` writes the six release packages to nupkg/.
// It checks the clean tree, version, tag, changelog and packed packages, then
// builds both demo sites and checks the per-control wasm sizes, the size docs
// and the page size budget. Publish passes --skip-site-build after it builds
// both sites once for the per-control size check.

import { spawnSync } from 'node:child_process';
import { existsSync, readFileSync, readdirSync, statSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const repo = dirname(dirname(fileURLToPath(import.meta.url)));
const PACKAGES = [
  'MaterialAOTWasm',
  'MaterialAOTWasm.Web',
  'MaterialAOTWasm.Controls',
  'MaterialAOTWasm.Controls.Template',
  'MaterialAOTWasm.Cli',
  'MaterialAOTWasm.Templates',
];

function fail(message) {
  throw new Error(message);
}

function run(label, command, args) {
  console.log(`\n== ${label} ==`);
  const result = spawnSync(command, args, { cwd: repo, stdio: 'inherit' });
  if (result.error) fail(`${label} could not start: ${result.error.message}`);
  if (result.status !== 0) fail(`${label} failed with exit code ${result.status}.`);
}

function checkCleanTree() {
  const result = spawnSync('git', ['status', '--porcelain'], { cwd: repo, encoding: 'utf8' });
  if (result.error) fail(`git status could not start: ${result.error.message}`);
  if (result.status !== 0) fail(`git status failed: ${result.stderr.trim()}`);
  if (result.stdout.trim()) {
    fail(`The working tree is not clean. Commit or remove these changes first:\n${result.stdout.trimEnd()}`);
  }
  console.log('ok   clean tree');
}

function checkVersionAndChangelog() {
  const props = readFileSync(join(repo, 'Directory.Build.props'), 'utf8');
  const match = props.match(/<Version>\s*([^<\s]+)\s*<\/Version>/);
  if (!match) fail('Directory.Build.props has no <Version> value.');
  const version = match[1];

  const changelog = readFileSync(join(repo, 'CHANGELOG.md'), 'utf8').replace(/\r\n/g, '\n');
  if (!changelog.split('\n').includes(`## ${version}`)) {
    fail(`CHANGELOG.md has no section for ${version}.`);
  }
  if (/^\s*-\s*$/m.test(changelog)) {
    fail('CHANGELOG.md still has a placeholder line. Write the release notes before publishing.');
  }

  const refType = process.env.GITHUB_REF_TYPE || '';
  const refName = process.env.GITHUB_REF_NAME || '';
  if (refType === 'tag' && refName !== `v${version}`) {
    fail(`The release tag ${refName} does not match the project version v${version} in Directory.Build.props.`);
  }
  console.log(`ok   version ${version} matches CHANGELOG.md` + (refType === 'tag' ? ` and tag ${refName}` : ''));
  return version;
}

function checkPackages(version) {
  const folder = join(repo, 'nupkg');
  if (!existsSync(folder)) fail('nupkg/ does not exist. Run dotnet pack first.');
  const files = readdirSync(folder).filter((name) => name.endsWith('.nupkg')).sort();
  const expected = PACKAGES.map((id) => `${id}.${version}.nupkg`);
  const missing = expected.filter((name) => !files.includes(name));
  if (missing.length > 0) fail(`nupkg/ is missing packages for ${version}:\n  ${missing.join('\n  ')}`);
  const empty = expected.filter((name) => statSync(join(folder, name)).size === 0);
  if (empty.length > 0) fail(`nupkg/ has empty packages:\n  ${empty.join('\n  ')}`);
  const unexpected = files.filter((name) => !expected.includes(name));
  if (unexpected.length > 0) fail(`nupkg/ has unexpected packages:\n  ${unexpected.join('\n  ')}`);
  console.log(`ok   ${expected.length} packages for ${version} in nupkg/`);
}

function main() {
  checkCleanTree();
  const version = checkVersionAndChangelog();
  checkPackages(version);
  run('Test the size report checks', process.execPath, ['--test', 'scripts/size-report.test.mjs']);
  if (process.argv.includes('--skip-site-build')) {
    console.log('ok   use the demo sites already built');
  } else {
    run('Build the .razor control site', 'bash', ['MaterialAotRazorSite/build.sh']);
    run('Build the C# site', 'bash', ['MaterialAOTSite/build.sh']);
  }
  run('Check the per-control wasm sizes', process.execPath, ['scripts/check-control-sizes.mjs']);
  run('Check the size docs', process.execPath, ['scripts/size-report.mjs', '--check-docs']);
  run('Check the page size budget', process.execPath, ['scripts/size-report.mjs', '--check-budget']);
  console.log('\nRelease preflight passed.');
}

try {
  main();
} catch (error) {
  console.error('\nRelease preflight failed: ' + error.message);
  process.exitCode = 1;
}
