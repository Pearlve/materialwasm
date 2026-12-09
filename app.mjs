import { open } from "./browser/MaterialSite.mjs";

const app = await open();
app.start();

window.addEventListener("pagehide", async () => {
  app.stop();
  await app.close();
});
