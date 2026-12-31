// Writes a .br file beside each static web file in a folder.
//
//   node brotli-folder.mjs <folder>
//
// The publish target MaterialAOTWasmBrotliCompress runs this script. The
// parameters are fixed, so every machine writes the same bytes and the size
// docs match the real .br files that a static host sends.

import { existsSync, readdirSync, readFileSync, unlinkSync, writeFileSync } from 'node:fs';
import { extname, join } from 'node:path';
import { brotliCompressSync, constants } from 'node:zlib';

// Static web files that compress well. Images, fonts and archives already
// carry compressed data and stay as they are.
const extensions = new Set([
  '.wasm', '.js', '.mjs', '.css', '.html', '.htm', '.json', '.webmanifest',
  '.svg', '.xml', '.txt', '.rdlc',
]);

function files(folder) {
  const list = [];
  for (const entry of readdirSync(folder, { withFileTypes: true })) {
    const path = join(folder, entry.name);
    if (entry.isDirectory()) list.push(...files(path));
    else if (entry.isFile()) list.push(path);
  }
  return list;
}

const folder = process.argv[2];
if (!folder) {
  console.error('brotli-folder.mjs: pass a folder path');
  process.exit(2);
}
if (!existsSync(folder)) {
  console.error(`brotli-folder.mjs: folder does not exist: ${folder}`);
  process.exit(1);
}

for (const path of files(folder)) {
  if (!extensions.has(extname(path).toLowerCase())) continue;

  const target = path + '.br';
  const source = readFileSync(path);
  if (source.length === 0) {
    if (existsSync(target)) unlinkSync(target);
    continue;
  }

  const params = {};
  params[constants.BROTLI_PARAM_MODE] = constants.BROTLI_MODE_GENERIC;
  params[constants.BROTLI_PARAM_QUALITY] = 11;
  params[constants.BROTLI_PARAM_LGWIN] = 22;
  params[constants.BROTLI_PARAM_SIZE_HINT] = source.length;
  const compressed = brotliCompressSync(source, { params });

  // A tiny file can grow, and a host that checks the size keeps the raw file.
  if (compressed.length >= source.length) {
    if (existsSync(target)) unlinkSync(target);
  } else {
    writeFileSync(target, compressed);
  }
}
