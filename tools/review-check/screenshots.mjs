// Makes the pictures of the review page for the documentation, from the contract in sample/ (see README.md).
// Usage: node tools/review-check/screenshots.mjs <netdiff executable> [folder, docs/images by default]
import { spawn, spawnSync } from "node:child_process";
import { copyFileSync, mkdirSync, mkdtempSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { launch } from "../playground-check/cdp.mjs";

const here = dirname(fileURLToPath(import.meta.url));
const [netdiff, images = join(here, "../../docs/images")] = process.argv.slice(2);
if (!netdiff) throw new Error("Give the path of the netdiff executable.");
const folder = mkdtempSync(join(tmpdir(), "review-screenshots-"));
copyFileSync(join(here, "sample/contract.md"), join(folder, "contract.md"));
const proposed = spawnSync(netdiff, ["propose", "contract.md", "--edits", join(here, "sample/edits.json"), "--as", "drafter"], { cwd: folder, encoding: "utf8" });
if (proposed.status !== 0) throw new Error(proposed.stdout + proposed.stderr);
mkdirSync(images, { recursive: true });

// A fixed name: the pictures must not show who made them.
const child = spawn(netdiff, ["review", "contract.md", "--no-open", "--as", "ann"], { cwd: folder });
const address = await new Promise((resolve, reject) => {
  let output = "";
  child.stdout.on("data", data => {
    output += data;
    const found = /http:\/\/127\.0\.0\.1:\d+\/[0-9a-f]+\//.exec(output);
    if (found) resolve(found[0]);
  });
  child.stderr.on("data", data => { output += data; });
  child.on("exit", code => reject(new Error(`netdiff ended with ${code}: ${output}`)));
});
const chrome = await launch({ port: 9347 });
try {
  const page = await chrome.page();
  const settle = () => new Promise(resolve => setTimeout(resolve, 400));
  const size = (width, height, mobile = false) => page.send("Emulation.setDeviceMetricsOverride", { width, height, deviceScaleFactor: 1.5, mobile });
  const click = selector => page.evaluate(`document.querySelector(${JSON.stringify(selector)}).click()`);
  const view = text => page.evaluate(`[...document.querySelectorAll(".view-switch button")].find(b => b.textContent.trim() === ${JSON.stringify(text)}).click()`);
  const theme = value => page.send("Emulation.setEmulatedMedia", { features: [{ name: "prefers-color-scheme", value }, { name: "prefers-reduced-motion", value: "reduce" }] });
  // Once light and once dark: the site shows the one of its own theme.
  const shot = async name => {
    for (const value of ["light", "dark"]) {
      await theme(value);
      await settle();
      const picture = await page.send("Page.captureScreenshot", { format: "png" });
      writeFileSync(join(images, `${name}-${value}.png`), Buffer.from(picture.data, "base64"));
    }
    await theme("light");
  };

  await page.send("Emulation.setScrollbarsHidden", { hidden: true });
  await theme("light");
  await size(1200, 760);
  await page.open(address);
  await page.waitFor("document.querySelector('.card') !== null", 20000);
  // A decided reason, and the next one chosen.
  await click("[data-reason=name] .reason-head");
  await page.waitFor("document.querySelector('[data-reason=name] [data-action=AcceptIntent]') !== null", 5000);
  await click("[data-reason=name] [data-action=AcceptIntent]");
  await page.waitFor("document.querySelector('.card.accepted') !== null", 5000);
  await click("[data-reason=response] .reason-head");
  await page.waitFor("document.querySelector('[data-reason=response].on') !== null", 5000);
  await shot("review");
  await view("Side by side");
  await page.waitFor("document.querySelector('.pairs') !== null", 5000);
  await click("[data-reason=payment] .reason-head");
  await shot("review-side-by-side");
  await view("In place");
  await page.waitFor("document.querySelector('.rendered.in-place') !== null", 5000);
  await size(390, 760, true);
  await settle();
  await click("#next");
  await shot("review-phone");
} finally {
  await chrome.close();
  child.kill();
  await new Promise(resolve => child.exitCode !== null || child.signalCode !== null ? resolve() : child.once("exit", resolve));
  rmSync(folder, { recursive: true, force: true });
}
