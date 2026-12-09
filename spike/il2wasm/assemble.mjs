// Assembles the generated sample.wat into sample.wasm.
import { readFileSync, writeFileSync } from 'node:fs';
import wabtFactory from 'wabt';

const wabt = await wabtFactory();
const source = readFileSync(new URL('./sample.wat', import.meta.url), 'utf8');
const module = wabt.parseWat('sample.wat', source);
const { buffer } = module.toBinary({});
writeFileSync(new URL('./sample.wasm', import.meta.url), Buffer.from(buffer));
module.destroy();
console.log(`sample.wasm: ${buffer.length} bytes`);
