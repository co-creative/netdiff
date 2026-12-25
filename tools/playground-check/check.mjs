// Checks the published playground in headless Chrome (add-playground task 6.1). Build the site first
// (dotnet dnx CoCreative.LibraryKit --yes -- site _site), then: node tools/playground-check/check.mjs _site
//
// - The Visual mode loads without the compiler (design D3) and shows the Diff tab's sample.
// - Every "Try it" link of the site opens its sample in the Code mode, runs it, and prints what its page states.
// - Ctrl+Enter runs an edit, and the address then holds the edited code.
// - Each Visual tab's spec scenarios, and a share link per tab that restores its state.
// Prints one line per check and exits with 1 when one fails.
import { readFileSync, readdirSync } from "node:fs";
import { join } from "node:path";
import { inflateRawSync, deflateRawSync } from "node:zlib";
import { launch } from "./cdp.mjs";
import { serve } from "./serve.mjs";

const site = process.argv[2] ?? "_site";
const base = "http://127.0.0.1:8765/netdiff/";
const playground = base + "playground/";
let failures = 0;

function report(ok, name, detail = "") {
  if (!ok) failures++;
  console.log(`${ok ? "ok  " : "FAIL"} ${name}${detail ? ": " + detail : ""}`);
}

const decode = text => inflateRawSync(Buffer.from(text.replace(/-/g, "+").replace(/_/g, "/"), "base64")).toString("utf8");
const encode = text => deflateRawSync(Buffer.from(text, "utf8"), { level: 9 }).toString("base64").replace(/=+$/, "").replace(/\+/g, "-").replace(/\//g, "_");

// DocumentationExample.ExpectedOutput, as the playground and the tests apply it.
function expectedOutput(code) {
  const lines = code.replace(/\r\n/g, "\n").split("\n");
  const expected = [];
  for (let i = 0; i < lines.length; i++) {
    const inline = /^\s*Console\.Write(Line)?\(.*\);\s*\/\/\s*(?<output>.+)$/.exec(lines[i]);
    if (inline) { expected.push(inline.groups.output.trim()); continue; }
    const previous = lines[i].trim();
    if (previous === "}" || /^Console\.Write(Line)?\(.*\);$/.test(previous)) {
      let output;
      while (i + 1 < lines.length && (output = /^\s*\/\/\s?(?<output>.*)$/.exec(lines[i + 1]))) {
        expected.push(output.groups.output.trim());
        i++;
      }
    }
  }
  return expected;
}

function tryItLinks() {
  const links = [];
  for (const file of readdirSync(site, { recursive: true })) {
    if (!String(file).endsWith(".html") || String(file).startsWith("playground")) continue;
    const html = readFileSync(join(site, String(file)), "utf8");
    for (const match of html.matchAll(/<a class="try" href="([^"]+)"/g)) {
      links.push({ page: String(file), href: match[1].replace(/&amp;/g, "&") });
    }
  }
  return links;
}

const server = await serve(site);
const chrome = await launch();
try {
  // The Visual mode: no compiler on the first load.
  let page = await chrome.page();
  await page.open(playground);
  await page.waitFor("document.querySelector('.marked span') !== null", 120000);
  const roslyn = [...page.transfers.values()].filter(t => /CodeAnalysis|Playground\.Compiler/.test(t.url));
  report(roslyn.length === 0, "the Visual mode loads without the compiler", roslyn.map(t => t.url).join(", "));
  const bytes = [...page.transfers.values()].reduce((sum, t) => sum + t.bytes, 0);
  console.log(`     first load: ${(bytes / 1048576).toFixed(2)} MB in ${page.transfers.size} requests`);
  report(await page.evaluate("location.search") === "", "the default page has no query");

  // Response time (design D7): the timing program, run in the Code mode on the same runtime.
  if (process.env.TIMING) {
    await page.open(playground + "?code=" + encode(readFileSync(process.env.TIMING, "utf8")));
    const timing = await page.waitFor("(() => { const s = document.querySelector('#status')?.textContent ?? ''; return /ran|failed|Not compiled/.test(s) ? s + '\\n' + document.querySelector('#output').textContent : null })()", 600000);
    console.log(timing);
  }

  // Every "Try it" link: opens its sample in the Code mode and prints what the page says.
  const links = tryItLinks();
  report(links.length > 0, `the site has ${links.length} "Try it" links`);
  // Four pages at a time: every link starts the runtime and the compiler afresh.
  const queue = [...links];
  const checkLinks = async page => { for (let link; (link = queue.shift());) {
    const url = new URL(link.href, base + link.page.replace(/\\/g, "/"));
    const code = decode(url.searchParams.get("code"));
    await page.open(url.toString());
    const result = await page.waitFor(`(() => {
      const status = document.querySelector('#status')?.textContent ?? '';
      if (!/ran|failed|Not compiled/.test(status)) return null;
      return { status, output: document.querySelector('#output').textContent, sample: document.querySelector('#sample')?.value ?? '',
               exception: document.querySelector('#exception')?.textContent ?? '' };
    })()`, 180000);
    const actual = result.output.replace(/\r\n/g, "\n").replace(/\n+$/, "").split("\n").map(line => line.trim());
    const expected = expectedOutput(code);
    const same = actual.length === expected.length && actual.every((line, i) => line === expected[i]);
    report(same && result.sample !== "" && result.exception === "", `${link.page}: ${result.sample || "(no sample)"}`,
      same ? "" : `prints ${JSON.stringify(actual)}, the page says ${JSON.stringify(expected)} ${result.exception}`);
  } };
  await Promise.all([page, ...await Promise.all([1, 2, 3].map(() => chrome.page()))].map(checkLinks));

  // Ctrl+Enter runs an edit, and the address holds it.
  await page.open(playground + "?mode=code");
  await page.waitFor("document.querySelector('#code-editor .cm-content') !== null && /ran/.test(document.querySelector('#status').textContent)", 180000);
  await page.evaluate("document.querySelector('#code-editor .cm-content').focus()");
  await page.key("End", "End", 2, 35); // Ctrl+End: the end of the code
  await page.type('\nConsole.WriteLine("edited " + (6 * 7));');
  await page.key("Enter", "Enter", 2, 13); // Ctrl+Enter
  const edited = await page.waitFor("(() => { const o = document.querySelector('#output').textContent; return o.includes('edited 42') ? o : null })()", 60000).catch(() => null);
  report(edited !== null, "Ctrl+Enter runs an edit");
  const query = await page.waitFor("(() => location.search.includes('code=') ? location.search : null)()", 10000).catch(() => "");
  report(query && decode(new URLSearchParams(query).get("code")).includes('Console.WriteLine("edited " + (6 * 7));'), "the address holds the edited code");

  // A compile error: marked, listed, and Run does not run.
  await page.open(playground + "?code=" + encode('Console.WriteLine("x");\nint x = "text";\n'));
  const diagnostics = await page.waitFor("(() => { const d = [...document.querySelectorAll('#diagnostics li')].map(x => x.textContent).join('|'); return d.includes('CS0029') ? d : null })()", 120000).catch(() => "");
  report(diagnostics.includes("Line 2") && await page.evaluate("document.querySelector('#output').textContent === ''"), "a compile error is listed and nothing runs", diagnostics);

  // The program throws: the output before it, and the exception.
  await page.open(playground + "?code=" + encode('using Net.Code.DiffMatchPatch;\nConsole.WriteLine("before");\nDiffList.FromDelta("abc", "not a delta");\n'));
  const thrown = await page.waitFor("(() => { const e = document.querySelector('#exception')?.textContent; return e ? e + ' | ' + document.querySelector('#output').textContent : null })()", 120000).catch(() => "");
  report(thrown.includes("ArgumentException") && thrown.includes("before"), "an exception shows the output before it", thrown);

  // Visual tabs: spec scenarios through share links (which also checks that links restore the state).
  const visual = async (query, ready) => {
    await page.open(playground + query);
    return page.waitFor(ready, 60000).catch(() => null);
  };
  const diff = await visual(`?a=${encode("The cat sat.")}&b=${encode("The dog sat.")}&g=word`,
    "(() => { const s = [...document.querySelectorAll('.marked span')]; return s.length ? s.map(x => x.className + ':' + x.textContent).join('|') : null })()");
  report(diff === "eq:The |del:cat|ins:dog|eq: sat.", "Diff: word granularity, from a link", diff);

  const patch = await visual(`?tab=patch&a=${encode("The quick brown fox jumps over the lazy dog.")}&b=${encode("That quick brown fox jumped over a lazy dog.")}&t=${encode("The quick red rabbit jumps over the tired tiger.")}`,
    "(() => { const m = document.querySelector('.results .marked'); const rows = [...document.querySelectorAll('.outcomes tbody tr')]; return m && rows.length ? m.textContent + '|' + rows.map(r => r.children[1].textContent).join(',') : null })()");
  report(patch === "That quick red rabbit jumped over a tired tiger.|Fuzzy,Fuzzy", "Patch: the original's fuzzy example", patch);

  const merge = await visual(`?tab=merge&base=${encode("a\nb\nc\n")}&ours=${encode("a\nB1\nc\n")}&theirs=${encode("a\nB2\nc\n")}`,
    "(() => document.querySelector('.region.conflict') ? document.querySelectorAll('.region.conflict').length + '|' + (document.querySelector('.results > pre.output')?.textContent ?? 'none') : null)()");
  report(merge === "1|none", "Merge: one conflict, no merged text", merge);
  await page.evaluate("[...document.querySelectorAll('.choices label')].find(l => l.textContent.trim() === 'Theirs').querySelector('input').click()");
  const resolved = await page.waitFor("document.querySelector('.results > pre.output')?.textContent ?? null", 10000).catch(() => null);
  report(resolved === "a\nB2\nc\n", "Merge: resolved with theirs", JSON.stringify(resolved));
  const mergeLink = await page.evaluate("location.search");
  report(mergeLink.includes("r=0%3At") || mergeLink.includes("r=0:t"), "Merge: the resolution is in the address", mergeLink);

  const review = await visual(`?tab=review&base=${encode("one x two x three")}&edits=${encode('{"intents":[{"id":"i1","description":"d"}],"edits":[{"intentId":"i1","find":"x","replace":"X"}]}')}`,
    "(() => { const i = document.querySelector('.report .item'); return i ? i.textContent : null })()");
  report(review?.includes("without a place") && review?.includes("e1"), "Review: an ambiguous edit needs attention", review);
  const invalid = await visual(`?tab=review&base=${encode("text")}&edits=${encode("not json")}`, "document.querySelector('.results .error')?.textContent ?? null");
  report(invalid?.includes("errors"), "Review: invalid JSON shows the error", invalid);

  // The Review tab as a reader uses it (review-tab-walkthrough): buttons by their text.
  const press = text => page.evaluate(`(() => { const b = [...document.querySelectorAll('.playground button')].find(b => b.textContent.trim() === ${JSON.stringify(text)} && !b.disabled); b?.click(); return b !== undefined })()`);
  const inPlace = "[...document.querySelectorAll('.in-place [role=button]')].map(x => x.className + ':' + x.textContent).join('|')";
  const scenarioText = await visual("?tab=review", `(() => document.querySelector('.in-place') ? ${inPlace} : null)()`);
  report(scenarioText?.startsWith("deleted pending:Buyer|inserted pending:Customer"), "Review: opens on a scenario with its changes in place", scenarioText);
  report(await page.evaluate("document.querySelector('#tab-review').getAttribute('aria-selected') + document.querySelector('#tab-diff').getAttribute('aria-selected')") === "truefalse", "the selected tab is marked");
  await press("Accept all 3");
  await page.waitFor("document.querySelector('.change.accepted') !== null", 10000);
  const decidedLink = await page.evaluate("location.search");
  const restored = await visual(decidedLink, `(() => document.querySelector('.change.accepted') ? ${inPlace} : null)()`);
  report(decidedLink.includes("d=") && restored?.includes("inserted accepted:Customer"), "Review: a link restores the decisions", decidedLink);
  await press("Input");
  const json = await page.waitFor("(() => { const e = document.querySelector('#review-edits .cm-content'); return e?.textContent.includes('intents') ? 'shown' : null })()", 10000).catch(() => null);
  report(json === "shown", "Review: the agent's document is shown");
  for (const [scenario, action, expected] of [["correct", "Send the correction", "every edit now has its place"], ["text-changed", "Use this text", "1 change out of date"], ["two-agents", "Add this answer", "1 conflict"]]) {
    await visual("?tab=review&sample=" + scenario, "document.querySelector('.step') !== null || null");
    await press(action);
    const outcome = await page.waitFor("document.querySelector('.outcome, .results .error')?.textContent ?? null", 10000).catch(() => null);
    report(outcome?.includes(expected), `Review: ${scenario}`, outcome);
  }
  await press("C#");
  const program = await page.waitFor("document.querySelector('.document .run')?.href ?? null", 10000).catch(() => null);
  await page.open(program);
  const ran = await page.waitFor("(() => /ran/.test(document.querySelector('#status')?.textContent ?? '') ? document.querySelector('#output').textContent : null)()", 180000).catch(() => null);
  report(ran?.startsWith("SERVICES AGREEMENT"), "Review: the C# program runs in the Code mode");

  // Offline after load (task 6.2): every request went to the site itself, and with the network off the Visual
  // mode still recomputes.
  await page.open(playground + "?tab=diff");
  await page.waitFor("document.querySelector('.marked span') !== null", 60000);
  const foreign = [...page.transfers.values()].filter(t => !t.url.startsWith("http://127.0.0.1:8765/") && !t.url.startsWith("data:"));
  report(foreign.length === 0, "every request goes to the site", foreign.map(t => t.url).join(", "));
  await page.send("Network.emulateNetworkConditions", { offline: true, latency: 0, downloadThroughput: -1, uploadThroughput: -1 });
  await page.waitFor("document.querySelector('#diff-b .cm-content') !== null", 10000);
  await page.evaluate("document.querySelector('#diff-b .cm-content').focus()");
  await page.key("End", "End", 2, 35);
  await page.type(" offline");
  const offline = await page.waitFor("(() => { const s = [...document.querySelectorAll('.marked span.ins')].map(x => x.textContent).join(''); return s.includes('offline') ? s : null })()", 10000).catch(() => null);
  report(offline !== null, "the Visual mode works offline after load");
  await page.send("Network.emulateNetworkConditions", { offline: false, latency: 0, downloadThroughput: -1, uploadThroughput: -1 });

  // Keyboard only (task 6.2): Tab reaches the tab bar, and Enter on a tab opens it.
  await page.open(playground);
  await page.waitFor("document.querySelector('.marked span') !== null", 60000);
  let reached = null;
  for (let i = 0; i < 40 && !reached; i++) {
    await page.key("Tab", "Tab", 0, 9);
    reached = await page.evaluate("(() => { const e = document.activeElement; return e && e.closest('.visual-tabs') && e.textContent.trim() === 'Merge' ? e.textContent.trim() : null })()");
  }
  if (reached) {
    await page.send("Input.dispatchKeyEvent", { type: "keyDown", key: "Enter", code: "Enter", text: "\r", windowsVirtualKeyCode: 13 });
    await page.send("Input.dispatchKeyEvent", { type: "keyUp", key: "Enter", code: "Enter", windowsVirtualKeyCode: 13 });
  }
  const opened = await page.waitFor("(() => location.search.includes('tab=merge') ? location.search : null)()", 10000).catch(() => null);
  report(reached !== null && opened !== null, "keyboard: Tab reaches the Merge tab and Enter opens it");

  // Mobile width (task 6.2): nothing wider than the screen.
  await page.send("Emulation.setDeviceMetricsOverride", { width: 390, height: 844, deviceScaleFactor: 3, mobile: true });
  for (const tab of ["diff", "patch", "merge", "review"]) {
    await page.open(playground + "?tab=" + tab);
    await page.waitFor("document.querySelector('.results') !== null", 60000);
    const width = await page.evaluate("document.documentElement.scrollWidth");
    report(width <= 390, `mobile width: the ${tab} tab fits`, `${width}px`);
  }
  await page.send("Emulation.clearDeviceMetricsOverride");

  // Unknown parameters are ignored; a broken code link opens the default sample.
  const broken = await visual("?mode=code&code=***&utm=1", "(() => /ran/.test(document.querySelector('#status')?.textContent ?? '') ? document.querySelector('#sample').value : null)()");
  report(broken?.startsWith("quickstart"), "a broken code link opens the default sample", broken);
} finally {
  await chrome.close();
  server.close();
}
console.log(failures === 0 ? "All checks passed." : `${failures} checks failed.`);
process.exit(failures === 0 ? 0 : 1);
