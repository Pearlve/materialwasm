// Replaces the checkout path in generated build files with a stable root.
// This keeps a build the same at any checkout path or drive.
//
//   node scripts/normalize-build-paths.mjs <stable-root> <path>...

import { existsSync, readFileSync, readdirSync, statSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const args = process.argv.slice(2);
if (args.length < 2) {
  console.error('Usage: node scripts/normalize-build-paths.mjs <stable-root> <path>...');
  process.exit(2);
}
const stableRoot = args.shift().replace(/[\\/]+$/, '') + '/';
const paths = args;

const repoRoot = resolve(dirname(fileURLToPath(import.meta.url)), '..').replace(/[\\/]+$/, '');
const escape = (text) => text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
const rootPattern = new RegExp(repoRoot.split(/[\\/]/).map(escape).join('[\\\\/]') + '[\\\\/]', 'gi');
const stablePattern = new RegExp(escape(stableRoot) + '[^"\\r\\n]*', 'g');

function normalize(file) {
  const before = readFileSync(file, 'utf8');
  const after = before
    .replace(rootPattern, stableRoot)
    .replace(stablePattern, (path) => path.replaceAll('\\', '/'));
  if (after !== before) writeFileSync(file, after, 'utf8');
}

function walk(folder) {
  for (const entry of readdirSync(folder, { withFileTypes: true })) {
    const path = join(folder, entry.name);
    if (entry.isDirectory()) walk(path);
    else if (entry.name.endsWith('.g.cs')) normalize(path);
  }
}

for (const path of paths) {
  if (!existsSync(path)) continue;
  if (statSync(path).isDirectory()) walk(path);
  else normalize(path);
}
