import { open } from "./browser/MaterialSite.mjs";

// The settings load first, so Env has every value when the app starts.
await window.MaterialSettings.ready.catch(() => {});

const app = await open();
app.start();

window.addEventListener("pagehide", async () => {
  app.stop();
  await app.close();
});
