// Writes src-tauri/icons/icon.png (256x256) and icon.ico (a 32x32 PNG inside an
// ICO container), so tauri-build can make the Windows resource file.
// No package: a PNG is a few chunks with a CRC.
import { deflateSync } from "node:zlib";
import { writeFileSync, mkdirSync } from "node:fs";

const PURPLE = [0x67, 0x50, 0xa4, 0xff];

function crc32(buf) {
  let table = crc32.table;
  if (!table) {
    table = crc32.table = new Int32Array(256);
    for (let i = 0; i < 256; i++) {
      let c = i;
      for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
      table[i] = c;
    }
  }
  let crc = -1;
  for (const b of buf) crc = table[(crc ^ b) & 0xff] ^ (crc >>> 8);
  return (crc ^ -1) >>> 0;
}

function chunk(type, data) {
  const len = Buffer.alloc(4);
  len.writeUInt32BE(data.length);
  const body = Buffer.concat([Buffer.from(type, "ascii"), data]);
  const crc = Buffer.alloc(4);
  crc.writeUInt32BE(crc32(body));
  return Buffer.concat([len, body, crc]);
}

function png(size) {
  const header = Buffer.alloc(13);
  header.writeUInt32BE(size, 0);
  header.writeUInt32BE(size, 4);
  header[8] = 8; // bit depth
  header[9] = 6; // RGBA
  const rows = [];
  for (let y = 0; y < size; y++) {
    const row = Buffer.alloc(1 + size * 4);
    for (let x = 0; x < size; x++) {
      // A white "3" bar looks like a control; keep it simple: a white dot.
      const inDot = x > size * 0.35 && x < size * 0.65 && y > size * 0.35 && y < size * 0.65;
      const [r, g, b, a] = inDot ? [255, 255, 255, 255] : PURPLE;
      row.writeUInt32BE(((r << 24) | (g << 16) | (b << 8) | a) >>> 0, 1 + x * 4);
    }
    rows.push(row);
  }
  return Buffer.concat([
    Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]),
    chunk("IHDR", header),
    chunk("IDAT", deflateSync(Buffer.concat(rows))),
    chunk("IEND", Buffer.alloc(0)),
  ]);
}

function ico(pngBytes, size) {
  const head = Buffer.alloc(6);
  head.writeUInt16LE(0, 0);
  head.writeUInt16LE(1, 2);
  head.writeUInt16LE(1, 4);
  const entry = Buffer.alloc(16);
  entry[0] = size >= 256 ? 0 : size;
  entry[1] = size >= 256 ? 0 : size;
  entry.writeUInt16LE(1, 4);
  entry.writeUInt16LE(32, 6);
  entry.writeUInt32LE(pngBytes.length, 8);
  entry.writeUInt32LE(22, 12);
  return Buffer.concat([head, entry, pngBytes]);
}

mkdirSync(new URL("./src-tauri/icons", import.meta.url), { recursive: true });
const big = png(256);
writeFileSync(new URL("./src-tauri/icons/icon.png", import.meta.url), big);
writeFileSync(new URL("./src-tauri/icons/icon.ico", import.meta.url), ico(png(32), 32));
console.log("wrote src-tauri/icons/icon.png and icon.ico");
