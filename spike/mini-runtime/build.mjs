// Assembles runtime.wat into runtime.wasm.
import { readFileSync, writeFileSync } from 'node:fs';
import wabtFactory from 'wabt';

const wabt = await wabtFactory();
const source = readFileSync(new URL('./runtime.wat', import.meta.url), 'utf8');
const module = wabt.parseWat('runtime.wat', source);
const { buffer } = module.toBinary({});
writeFileSync(new URL('./runtime.wasm', import.meta.url), Buffer.from(buffer));
module.destroy();
console.log(`runtime.wasm: ${buffer.length} bytes`);
