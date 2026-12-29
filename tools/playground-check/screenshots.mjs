// Makes the pictures of the Review tab for the documentation (see README.md).
// Usage: node tools/playground-check/screenshots.mjs <built site> [folder, docs/images by default]
import { mkdirSync, writeFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { launch } from "./cdp.mjs";
import { serve } from "./serve.mjs";

const [site, images = join(dirname(fileURLToPath(import.meta.url)), "../../docs/images")] = process.argv.slice(2);
if (!site) throw new Error("Give the folder of the built site.");
mkdirSync(images, { recursive: true });
const server = await serve(site, 8767);
const chrome = await launch({ port: 9349 });
try {
  const page = await chrome.page();
  await page.send("Emulation.setScrollbarsHidden", { hidden: true });
  await page.send("Emulation.setDeviceMetricsOverride", { width: 1300, height: 960, deviceScaleFactor: 1.5, mobile: false });
  await page.send("Emulation.setEmulatedMedia", { features: [{ name: "prefers-reduced-motion", value: "reduce" }] });
  await page.open("http://127.0.0.1:8767/netdiff/playground/?tab=review");
  await page.waitFor("document.querySelector('.card') !== null", 60000);
  // The second change of the first reason.
  for (const place of ["1 of 3", "2 of 3"]) {
    await page.evaluate("document.querySelector('.reason-head').click()");
    await page.waitFor(`document.querySelector('.reason.on .where')?.textContent === '${place}'`, 5000);
  }
  // Without the header: it has the menu of the site and the version.
  const clip = await page.evaluate("(() => { const y = document.querySelector('.site-header').offsetHeight; return { x: 0, y, width: innerWidth, height: innerHeight - y, scale: 1 } })()");
  for (const theme of ["light", "dark"]) {
    await page.evaluate(`document.documentElement.dataset.theme = "${theme}"`);
    await new Promise(resolve => setTimeout(resolve, 500));
    const picture = await page.send("Page.captureScreenshot", { format: "png", clip });
    writeFileSync(join(images, `playground-review-${theme}.png`), Buffer.from(picture.data, "base64"));
  }
} finally {
  await chrome.close();
  server.close();
}
