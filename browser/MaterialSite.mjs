const startup = Object.freeze({
  buildFingerprint: "88e3e1fc7fcc18443de2b141f63d8a72ff934ac513e1d36809d1a882b9f6d390",
  manifestSha256: "a5e1c77ffb994d169309249f11b3dd8627a75017c522e109986ccf809ca4457e",
});
const exports = Object.freeze(["start","stop"]);
const page = import("./netwasm.page.mjs");
page.catch(() => {});
if (typeof document !== "undefined" && document.head !== null) {
  for (const path of ["./netwasm.page.mjs","./netwasm.runtime.BtsZq8ua.mjs","./netwasm.runtime.C_zQd_o6.mjs","./netwasm.runtime.DFloXpyi.mjs","./netwasm.runtime.DOOVqDDl.mjs","./netwasm.runtime.DqTgN-QX.mjs","./netwasm.runtime.filesystem.Sa93wYYc.mjs","./netwasm.runtime.lqDkKBc_.mjs","./netwasm.runtime.page.B1ZktpGW.mjs"]) {
    const link = document.createElement("link");
    link.rel = "modulepreload";
    link.href = new URL(path, import.meta.url).href;
    document.head.append(link);
  }
}
const prefetched = new Map();
for (const path of ["deployment.json","MaterialSite.wasm","MaterialSite.raw-adapter.mjs","runtime-layout.json","interop.json","MaterialSite.wasm.type-symbols"]) {
  const url = new URL(path, import.meta.url).href;
  const response = fetch(url);
  response.catch(() => {});
  prefetched.set(url, response);
}
let loaded = null;
page.then(module => { loaded = module; }, () => {});
export async function mount(guestPath, source) {
  return (await page).mount(guestPath, source);
}
export async function sync(guestPath) {
  return (await page).sync(guestPath);
}
export function unmount(guestPath) {
  if (loaded === null) throw new TypeError(`'${guestPath}' is not mounted`);
  return loaded.unmount(guestPath);
}
export function open(options) {
  return page.then(({ openPage }) => openPage(Object.freeze({ exports, options, prefetched, startup })));
}
