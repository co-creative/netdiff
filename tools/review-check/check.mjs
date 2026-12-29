// Checks the page of an installed netdiff in headless Chrome (see README.md).
// Usage: node tools/review-check/check.mjs <netdiff executable> [folder for screenshots]
// Prints one line per check and exits with 1 when one fails.
import { spawn, spawnSync } from "node:child_process";
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { launch } from "../playground-check/cdp.mjs";

const [netdiff, screenshots] = process.argv.slice(2);
if (!netdiff) throw new Error("Give the path of the netdiff executable.");
const folder = mkdtempSync(join(tmpdir(), "review-check-"));
let failures = 0;
const running = [];

function report(ok, name, detail = "") {
  if (!ok) failures++;
  console.log(`${ok ? "ok  " : "FAIL"} ${name}${detail && !ok ? ": " + detail : ""}`);
}

// Starts a review and gives its address.
function review(...args) {
  const child = spawn(netdiff, ["review", ...args, "--no-open"], { cwd: folder });
  running.push(child);
  return new Promise((resolve, reject) => {
    let output = "";
    child.stdout.on("data", data => {
      output += data;
      const address = /http:\/\/127\.0\.0\.1:\d+\/[0-9a-f]+\//.exec(output);
      if (address) resolve(address[0]);
    });
    child.stderr.on("data", data => { output += data; });
    child.on("exit", code => reject(new Error(`netdiff ended with ${code}: ${output}`)));
    child.on("error", reject);
  });
}

const read = name => readFileSync(join(folder, name), "utf8");
const write = (name, text) => writeFileSync(join(folder, name), text);
const chrome = await launch({ port: 9343 });

async function open(address) {
  const page = await chrome.page();
  // What the browser itself reports, such as a file the content security policy blocks.
  page.problems = [];
  chrome.browser.on(message => {
    if (message.sessionId === page.sessionId && message.method === "Log.entryAdded") page.problems.push(message.params.entry.text);
  });
  await page.send("Log.enable");
  // The scenarios run side by side: a tab behind another one would not react to a change of the system's colours.
  await page.send("Emulation.setFocusEmulationEnabled", { enabled: true });
  await page.send("Emulation.setEmulatedMedia", { features: [{ name: "prefers-color-scheme", value: "light" }] });
  await page.open(address);
  await page.waitFor("document.querySelector('.progress') !== null", 20000);
  page.press = text => page.evaluate(`(() => { const b = [...document.querySelectorAll('button')].find(b => b.textContent.trim() === ${JSON.stringify(text)} && !b.disabled); b?.click(); return b !== undefined })()`);
  // Waits until nothing has moved for a moment, instead of for the longest time it can take.
  page.settle = () => page.evaluate(`new Promise(resolve => {
    let last = "", same = 0;
    const look = () => {
      const now = scrollY + "|" + [...document.querySelectorAll(".card.on, .focus")].map(e => e.getBoundingClientRect().top).join();
      same = now === last && document.getAnimations().length === 0 ? same + 1 : 0;
      last = now;
      if (same === 4) resolve(true); else setTimeout(look, 60);
    };
    look();
  })`);
  page.shot = async name => {
    if (!screenshots) return;
    mkdirSync(screenshots, { recursive: true });
    writeFileSync(join(screenshots, name + ".png"), Buffer.from((await page.send("Page.captureScreenshot", { format: "png" })).data, "base64"));
  };
  await page.send("Emulation.setDeviceMetricsOverride", { width: 1400, height: 850, deviceScaleFactor: 1, mobile: false });
  return page;
}

// Two versions of a contract, with markup in the text and a long part that stays.
async function twoFiles() {
  const middle = Array.from({ length: 30 }, (_, i) => `${i + 3}. This clause stays as it is.`);
  const first = ["# Contract <script>alert(1)</script>", "1. The Buyer pays within 30 days.", "2. <img src=x onerror=alert(2)> Delivery is free.", ...middle, "Signed in Ghent.", ""];
  const second = [first[0], "1. The Customer pays within 60 days.", first[2], ...middle.slice(0, 15), "New clause A.", "New clause B.", "New clause C.", ...middle.slice(15), "Signed in Bruges.", ""];
  write("two.md", first.join("\r\n"));
  write("back.md", second.join("\r\n"));
  const page = await open(await review("two.md", "back.md", "--as", "ann", "--format", "text"));

  report(await page.evaluate("document.querySelector('.side-by-side') !== null"), "two files open side by side");
  report(await page.evaluate("document.querySelector('.side-by-side').textContent.includes('<script>alert(1)</script>') && document.querySelector('.document script, .document img') === null"), "markup in the document is text");
  const rows = "[...document.querySelectorAll('.side-by-side .row:not(.head):not(.fold)')].map(r => [...r.querySelectorAll('.line')].map(l => l.classList.contains('empty') ? '-' : l.textContent))";
  const added = await page.evaluate(`JSON.stringify(${rows}.filter(r => r[0] === '-'))`);
  report(added === JSON.stringify([["-", "New clause A."], ["-", "New clause B."], ["-", "New clause C."]]), "added lines have an empty space on the left", added);
  report(await page.evaluate(`${rows}.filter(r => r[0].includes('stays')).every(r => r[0] === r[1])`), "unchanged lines are next to each other");
  report(await page.evaluate("document.querySelectorAll('.fold').length === 2"), "long unchanged parts are folded");
  await page.shot("side-by-side-light");
  await page.evaluate("document.querySelector('.fold button').click()");
  report(await page.waitFor("document.querySelectorAll('.fold').length === 1", 5000).catch(() => false), "a folded part opens");

  // The keyboard: Alt+Down goes to the first change, and on; Alt+Up back; Enter opens the card.
  const focused = "(document.activeElement?.id ?? '')";
  await page.key("ArrowDown", "ArrowDown", 1, 40);
  const one = await page.waitFor(`${focused}.startsWith('piece-') ? ${focused} : null`, 5000).catch(() => null);
  await page.key("ArrowDown", "ArrowDown", 1, 40);
  const two = await page.waitFor(`${focused}.startsWith('piece-') && ${focused} !== ${JSON.stringify(one)} ? ${focused} : null`, 5000).catch(() => null);
  await page.key("ArrowUp", "ArrowUp", 1, 38);
  const back = await page.waitFor(`${focused} === ${JSON.stringify(one)}`, 5000).catch(() => false);
  report(one === "piece-c1" && two === "piece-c2" && back, "Alt+Down and Alt+Up go through the changes", `${one}, ${two}, ${back}`);
  await page.key("Enter", "Enter", 0, 13);
  report(await page.waitFor(`${focused} === 'card-c1'`, 5000).catch(() => false), "Enter goes from a change to its card");
  await page.key("Escape", "Escape", 0, 27);
  report(await page.evaluate(`${focused} === 'piece-c1'`), "Escape goes back to the change");
  await page.key("Enter", "Enter", 0, 13);
  await page.waitFor(`${focused} === 'card-c1'`, 5000).catch(() => null);
  await page.key("Tab", "Tab", 0, 9);
  await page.key("Tab", "Tab", 0, 9);
  report(await page.evaluate("document.activeElement.dataset.action") === "Accept", "Tab goes from the card to its buttons");

  // Reject side by side: the right side shows the base, and the view in place agrees.
  await page.evaluate("document.querySelector('#card-c1 [data-action=Reject]').click()");
  const kept = await page.waitFor(`(() => { const r = ${rows}.find(r => r[0].startsWith('1. ')); return r[1].includes('The Buyer') ? r[1] : null })()`, 5000).catch(() => null);
  report(kept === "1. The Buyer pays within 60 days.", "a rejected change shows the base on the right", kept);
  await page.press("In place");
  report(await page.waitFor("document.querySelector('.in-place #piece-c1.kept.rejected') !== null", 5000).catch(() => false), "it is rejected in place too");
  const stored = JSON.parse(read("two.md.proposal.json"));
  report(JSON.stringify(stored).includes('"ann"'), "the stored decision names the person");
  await page.press("Undo");
  report(await page.waitFor("document.querySelector('.in-place #piece-c1.pending') !== null", 5000).catch(() => false), "undo reopens it");
  await page.shot("in-place-light");

  report(await page.evaluate("document.documentElement.dataset.theme === 'light'"), "the page follows a light system");
  await page.send("Emulation.setEmulatedMedia", { features: [{ name: "prefers-color-scheme", value: "dark" }] });
  report(await page.waitFor("document.documentElement.dataset.theme === 'dark'", 5000).catch(() => false), "the page follows a dark system");
  await page.shot("in-place-dark");
  await page.press("Side by side");
  await page.waitFor("document.querySelector('.side-by-side') !== null", 5000);
  await page.shot("side-by-side-dark");

  // Accept everything and apply: the document is the second file, byte for byte.
  report(await page.evaluate("document.querySelector('#apply').disabled"), "nothing accepted: apply is disabled");
  await page.evaluate("document.querySelector('.reason.unexplained .reason-head').click()");
  await page.waitFor("document.querySelector('[data-action=AcceptUnexplained]') !== null", 5000);
  await page.evaluate("document.querySelector('[data-action=AcceptUnexplained]').click()");
  await page.waitFor("!document.querySelector('#apply').disabled", 5000);
  report(read("two.md") === first.join("\r\n"), "deciding does not change the document");
  await page.evaluate("document.querySelector('#apply').click()");
  await page.waitFor("document.querySelector('#apply-now') !== null", 5000);
  await page.evaluate("document.querySelector('#apply-now').click()");
  await page.waitFor("document.querySelector('#document-changed')?.textContent.includes('This review is done')", 5000).catch(() => null);
  report(read("two.md") === second.join("\r\n"), "applying writes the accepted text");
  const foreign = [...page.transfers.values()].filter(t => !t.url.startsWith("http://127.0.0.1:") && !t.url.startsWith("data:"));
  report(foreign.length === 0, "nothing is loaded from the network", foreign.map(t => t.url).join(", "));
  const problems = [...page.problems, ...page.console.filter(line => !line.includes("Information:"))];
  report(problems.length === 0, "the browser reports no problem", problems.join(" | "));
}

// A stored proposal with reasons, and a document that changes while the page is open.
async function reasons() {
  write("reasons.md", "The Buyer pays the Seller.\nThe Buyer signs.\nPay within 30 days.\n");
  write("reasons.md.proposal.json", JSON.stringify(proposal));
  const page = await open(await review("reasons.md"));

  report(await page.evaluate("document.querySelector('.in-place') !== null"), "a stored proposal opens in place");
  const listed = await page.evaluate("[...document.querySelectorAll('.reason')].map(a => a.querySelector('strong').textContent + ' ' + a.querySelector('.where').textContent).join('|')");
  report(listed === "No reason given 1 change|Rename the Buyer 2 changes", "reasons come with their number of changes, what has none first", listed);
  report(await page.evaluate("document.querySelector('[aria-label=\"Needs attention\"] .reason').textContent.includes('No reason given')"), "an unexplained change needs attention");
  // Go through a reason: first, second, and the first again; the others of the reason are pointed out.
  const went = [];
  for (let i = 0; i < 3; i++) {
    const before = await page.evaluate("document.querySelector('.card.on')?.id ?? ''");
    await page.evaluate("document.querySelector('[data-reason=i1] .reason-head').click()");
    await page.waitFor(`(document.querySelector('.card.on')?.id ?? '') !== ${JSON.stringify(before)}`, 5000);
    went.push(await page.evaluate("document.querySelector('.card.on').id + ' ' + document.querySelector('[data-reason=i1] .where').textContent"));
  }
  report(went.join("|") === "card-c1 1 of 2|card-c2 2 of 2|card-c1 1 of 2", "each click on a reason goes to its next change", went.join("|"));
  report(await page.evaluate("document.querySelectorAll('.in-place .inserted.focus').length === 1 && document.querySelectorAll('.in-place .inserted.related').length === 1"), "the other changes of the reason are pointed out");
  report(await page.evaluate("document.querySelector('#card-c1 [data-action=Accept]') === null && document.querySelector('#card-c1').textContent.includes('decided together')"), "part of an atomic reason cannot be decided, and the page says why");
  await page.evaluate("document.querySelector('[data-action=AcceptIntent]').click()");
  await page.waitFor("document.querySelectorAll('[data-reason=i1] .mark.accepted').length === 2", 5000);
  await page.shot("reasons");

  write("reasons.md", "Preamble.\nThe Buyer pays the Seller.\nThe Buyer signs.\nPay when you can.\n");
  report(await page.waitFor("document.querySelector('#document-changed') !== null", 8000).catch(() => false), "a changed document is reported without a reload");
  report(await page.evaluate("document.querySelector('#apply') === null && document.querySelector('[data-outcome=Stale]') !== null"), "applying is not possible, and what is out of date is listed");
  await page.shot("document-changed");
  await page.evaluate("document.querySelector('#rebase').click()");
  report(await page.waitFor("document.querySelector('#document-changed') === null && document.querySelector('#apply') !== null", 5000).catch(() => false), "after a rebase it can be applied");
  await page.evaluate("document.querySelector('#apply').click()");
  await page.waitFor("document.querySelector('#apply-now') !== null", 5000);
  await page.evaluate("document.querySelector('#apply-now').click()");
  await page.waitFor("document.querySelector('.outcome')?.textContent.includes('Wrote')", 5000).catch(() => null);
  report(read("reasons.md") === "Preamble.\nThe Customer pays the Seller.\nThe Customer signs.\nPay when you can.\n", "the result has the decisions on the new text", read("reasons.md"));

  await page.send("Emulation.setDeviceMetricsOverride", { width: 390, height: 844, deviceScaleFactor: 2, mobile: true });
  report(await page.evaluate("document.documentElement.scrollWidth") <= 390, "a narrow window fits");
}

// The loop with an agent: it proposes, the person asks for a revision, and the answer arrives in the open page.
async function loop() {
  write("loop.md", "The Buyer pays within 30 days.\nThe Buyer signs.\n");
  const agent = (command, edits) => spawnSync(netdiff, [command, "loop.md", "--as", "drafter"], { cwd: folder, input: JSON.stringify(edits) });
  agent("propose", {
    intents: [{ id: "i1", description: "Rename", cohesion: "atomic" }, { id: "i2", description: "Shorter term" }],
    edits: [{ intentId: "i1", find: "Buyer", replace: "Customer", occurrence: "all" }, { intentId: "i2", find: "30 days", replace: "14 days" }],
  });
  const page = await open(await review("loop.md", "--as", "ann"));
  report(await page.evaluate("[...document.querySelectorAll('.producer')].filter(p => p.textContent.includes('drafter')).length === 2"), "the page shows who proposed");
  const reason = id => page.evaluate(`document.querySelector('[data-reason=${id}] .reason-head').click()`);
  await reason("i1");
  await page.waitFor("document.querySelector('[data-action=AcceptIntent]') !== null", 5000);
  await page.evaluate("document.querySelector('[data-action=AcceptIntent]').click()");
  await page.waitFor("document.querySelector('[data-reason=i1] .mark.accepted') !== null", 5000);

  await reason("i2");
  await page.waitFor("document.querySelector('[data-ask=i2]') !== null", 5000);
  await page.evaluate("document.querySelector('[data-ask=i2]').click()");
  await page.waitFor("document.querySelector('#ask-i2') !== null", 5000);
  await page.evaluate("(() => { const t = document.querySelector('#ask-i2'); t.value = 'Softer wording'; t.dispatchEvent(new Event('change', { bubbles: true })); })()");
  await page.evaluate("document.querySelector('[data-action=RequestRevision]').click()");
  report(await page.waitFor("document.querySelector('[data-request=i2]')?.textContent.includes('Softer wording') && document.querySelector('[data-reason=i2] .mark.waiting') !== null", 5000).catch(() => false), "a request shows the reason as waiting for the agent");
  report(JSON.parse(read("loop.md.proposal.json")).revisionRequests?.[0]?.comment === "Softer wording", "the request is saved");
  await page.shot("request");

  const revised = agent("revise", { intents: [{ id: "i2", description: "Reasonable term", rationale: "As asked." }], edits: [{ intentId: "i2", find: "30 days", replace: "a reasonable period" }] });
  report(revised.status === 0, "the agent answers", String(revised.stderr));
  report(await page.waitFor("document.querySelectorAll('.card .badge.new').length === 1 && document.querySelector('.in-place .inserted.new')?.textContent.includes('reasonable')", 8000).catch(() => false), "the answer arrives without a reload, marked as new");
  report(await page.evaluate("document.querySelector('[data-reason=i2] .badge.new')?.textContent === 'New reason' && document.querySelector('.reason[aria-label=\"Reasonable term\"]') !== null"), "the new reason is marked");
  report(await page.evaluate("document.querySelector('[data-reason=i1] .mark.accepted') !== null && document.querySelector('[data-request]') === null"), "the other decision stays and the request is gone");
  await page.shot("revision");
  await reason("i2");
  report(await page.waitFor("document.querySelector('.earlier')?.textContent.includes('Shorter term')", 5000).catch(() => false), "the reason has the earlier one");
  report(await page.waitFor("document.querySelector('.badge.new') === null && document.querySelector('.in-place .new') === null", 5000).catch(() => false), "a change that was looked at is no longer new");
  report(read("loop.md") === "The Buyer pays within 30 days.\nThe Buyer signs.\n", "the document did not change");
}

// A Markdown document: rendered with its changes, a change of the formatting as source, and nothing that runs or loads.
async function markdown() {
  const clauses = Array.from({ length: 40 }, (_, i) => `${i + 1}.1 This clause stays as it is.\n`);
  const first = ["# Agreement\n", "<script>window.hacked = 1</script> [free](javascript:window.hacked=2) ![logo](https://example.com/logo.png)\n", "The **Buyer** pays in 30 days.\n", ...clauses,
    "| Priority | Response |\n|---|--:|\n| 1 | 4 hours |\n| 2 | 8 hours |\n", "Notice of 5 days.\n", ...clauses].join("\n");
  const second = first.replace("**Buyer**", "**Customer**").replace("4 hours", "1 hour").replace("| 2 | 8 hours |\n", "| 2 | 8 hours |\n| 3 | 2 days |\n").replace("5 days", "**6 weeks**");
  write("rendered.md", first);
  write("rendered-back.md", second);
  const page = await open(await review("rendered.md", "rendered-back.md"));
  report(await page.evaluate("document.querySelectorAll('.rendered table').length === 2 && document.querySelectorAll('.side-by-side').length === 0"), "Markdown opens rendered, side by side");
  await page.shot("rendered-side-by-side");
  await page.press("In place");
  await page.waitFor("document.querySelector('.rendered.in-place') !== null", 5000);
  report(await page.evaluate("[...document.querySelectorAll('.rendered [role=heading]')].some(h => h.textContent === 'Agreement') && document.querySelector('.rendered strong .inserted, .rendered .inserted strong')?.textContent === 'Customer'"), "headings and bold text have no marks");
  report(await page.evaluate("(() => { const c = document.querySelector('.rendered td .inserted')?.closest('td'); return c?.textContent === '4 hours1 hour' && c.classList.contains('right') })()"), "a change is in its cell");
  report(await page.evaluate("document.querySelector('.rendered tr.block-added')?.textContent === '32 days'"), "a new row is an added row");
  report(await page.evaluate("document.querySelectorAll('.as-source').length === 1 && document.querySelector('.as-source').textContent.includes('**6 weeks**')"), "a change of the formatting shows its source");
  report(await page.evaluate("window.hacked === undefined && document.querySelector('.document script, .document img, .document a') === null && document.querySelector('.rendered').textContent.includes('<script>window.hacked = 1</script>')"), "a hostile document runs nothing");

  // Every change comes well into view, also after switching between rendered and source.
  const place = "(() => { const e = document.activeElement, b = e.getBoundingClientRect(), s = document.querySelector('.top').getBoundingClientRect(); return e.id.startsWith('piece-') ? [e.id, (b.top - s.bottom) / (innerHeight - s.bottom)] : null })()";
  const places = [];
  for (let i = 0; i < 4; i++) {
    const before = places.at(-1)?.[0] ?? "";
    await page.key("ArrowDown", "ArrowDown", 1, 40);
    await page.waitFor(`document.activeElement?.id.startsWith('piece-') && document.activeElement.id !== ${JSON.stringify(before)}`, 5000);
    // With several pages open, the browser starts to scroll late in those that are not in front.
    if (i > 0) await page.waitFor(`(p => p[1] > 0.2 && p[1] < 0.5)(${place})`, 5000).catch(() => null);
    await page.settle();
    places.push(await page.evaluate(place));
  }
  report(new Set(places.map(p => p[0])).size === 4 && places.slice(1).every(p => p[1] > 0.2 && p[1] < 0.5), "the next change is about a third from the top", JSON.stringify(places));
  await page.shot("rendered-in-place");
  await page.evaluate("document.querySelector('#source').click()");
  await page.waitFor("document.querySelector('pre.in-place') !== null", 5000);
  // It scrolls there, which can start late (see above); then it has to stay there.
  const inView = "(() => { const b = document.querySelector('.in-place .focus').getBoundingClientRect(); return b.top > 0 && b.bottom < innerHeight })()";
  const asked = Date.now();
  await page.waitFor(inView, 5000).catch(() => null);
  if (process.env.TRACE) console.log("in view after", Date.now() - asked, "ms");
  await page.settle();
  const visible = await page.evaluate(inView);
  report(visible, "the change stays in view in the source");
  await page.evaluate("document.querySelector('#rendered').click()");
  await page.waitFor("document.querySelector('.rendered.in-place') !== null", 5000);

  await page.waitFor("document.querySelector('[data-action=AcceptUnexplained]') !== null", 5000);
  await page.evaluate("document.querySelector('[data-action=AcceptUnexplained]').click()");
  await page.waitFor("!document.querySelector('#apply').disabled", 5000);
  await page.press("Result");
  report(await page.waitFor("document.querySelector('.marked-result mark strong')?.textContent.includes('Customer') && document.querySelector('.marked-result .as-source') === null && document.querySelectorAll('.marked-result tr').length === 4", 5000).catch(() => false), "the result is rendered, with what was accepted marked");
  await page.shot("rendered-result");
  await page.send("Emulation.setDeviceMetricsOverride", { width: 390, height: 844, deviceScaleFactor: 2, mobile: true });
  report(await page.evaluate("document.documentElement.scrollWidth") <= 390, "a narrow window fits a rendered document");
  const foreign = [...page.transfers.values()].filter(t => !t.url.startsWith("http://127.0.0.1:") && !t.url.startsWith("data:"));
  report(foreign.length === 0 && page.problems.length === 0, "nothing is loaded and the browser reports no problem", [...foreign.map(t => t.url), ...page.problems].join(" | "));
}

// Cards beside their changes: many in one paragraph near the start of the text, others far apart.
async function beside() {
  const words = ["alpha", "bravo", "charlie", "delta", "echo", "foxtrot"];
  const filler = Array.from({ length: 60 }, (_, i) => `${i + 1}.1 This clause stays as it is, and it is long enough to break over two lines when the window is not very wide, so that places change.\n`);
  const first = [`A sentence with ${words.join(" and then ")} in it.\n`, ...filler.slice(0, 30), "The middle has zulu.\n", ...filler.slice(30), "The end has yankee.\n"].join("\n");
  const upper = [...words, "zulu", "yankee"].reduce((text, word) => text.replace(word, word.toUpperCase() + "X"), first);
  write("beside.md", first);
  write("beside-back.md", upper);
  const page = await open(await review("beside.md", "beside-back.md"));
  const settle = page.settle;
  // Places are measured without animations: a page that is not in front starts them late. The other scenarios have them.
  await page.send("Emulation.setEmulatedMedia", { features: [{ name: "prefers-color-scheme", value: "light" }, { name: "prefers-reduced-motion", value: "reduce" }] });
  // The distance of the chosen card to its change, the smallest space between two cards, and whether they are in order.
  const measure = () => page.evaluate(`(() => {
    const cards = [...document.querySelectorAll('.margin .card')], box = e => e.getBoundingClientRect(), on = document.querySelector('.card.on'), list = document.querySelector('.reasons');
    const piece = document.getElementById('piece-' + on.dataset.change);
    return { id: on.id, off: Math.abs((piece.getClientRects()[0].top - 9) - box(on).top), space: Math.min(...cards.slice(1).map((c, i) => box(c).top - box(cards[i]).bottom)), top: box(piece).top, covers: cards.some(c => box(c).left < box(list).right && box(c).top < box(list).bottom && getComputedStyle(list).position === 'static'), scroll: scrollY, first: box(cards[0]).top + scrollY };
  })()`);
  const good = m => m.off < 2 && m.space >= 0 && !m.covers;
  await page.press("In place");
  await page.waitFor("document.querySelector('.rendered.in-place') !== null", 5000);
  const choose = async id => { await page.evaluate(`document.getElementById('piece-${id}').click()`); await page.waitFor(`document.querySelector('.card.on')?.id === 'card-${id}'`, 5000); await settle(); };

  const before = await page.evaluate("document.getElementById('piece-c5').getBoundingClientRect().top");
  await choose("c5");
  const crowded = await measure();
  report(good(crowded) && Math.abs(crowded.top - before) < 2, "in a crowded paragraph the chosen card is beside its change, and the text stays", JSON.stringify([before, crowded]));
  report(crowded.first > 60, "the cards above it can be reached", JSON.stringify(crowded));
  await page.shot("beside-crowded");
  const views = [];
  for (const [view, source] of [["In place", false], ["In place", true], ["Side by side", true], ["Side by side", false]]) {
    await page.press(view);
    await page.evaluate(`document.querySelector('${source ? "#source" : "#rendered"}').click()`);
    // An element of the view before would take the click and be gone.
    await page.waitFor(`document.querySelector('.document .rendered') ${source ? "===" : "!=="} null && document.querySelector('.pairs, .side-by-side') ${view === "In place" ? "===" : "!=="} null`, 5000);
    for (const id of ["c1", "c6", "c7", "c8"]) {
      await choose(id);
      const m = await measure();
      if (!good(m)) views.push([view, source, m]);
    }
  }
  report(views.length === 0, "every chosen card is beside its change in every view, and no cards overlap", JSON.stringify(views));

  await page.press("In place");
  await choose("c7");
  await page.send("Emulation.setDeviceMetricsOverride", { width: 1000, height: 850, deviceScaleFactor: 1, mobile: false });
  await settle();
  report(good(await measure()), "the card follows its change to another width", JSON.stringify(await measure()));
  report(await page.evaluate("document.documentElement.scrollWidth") <= 1000, "a window of 1000 pixels fits");
  await page.shot("beside-1000");
  await choose("c7");
  const undecided = await measure();
  await page.evaluate("document.querySelector('.card.on [data-action=Accept]').click()");
  await page.waitFor("document.querySelector('.card.on.accepted') !== null", 5000);
  await settle();
  const decided = await measure();
  report(decided.id === undecided.id && decided.scroll === undecided.scroll && Math.abs(decided.top - undecided.top) < 2, "a decision does not scroll or change the choice", JSON.stringify([undecided, decided]));

  await page.send("Emulation.setDeviceMetricsOverride", { width: 390, height: 844, deviceScaleFactor: 2, mobile: true });
  await settle();
  await page.evaluate("document.querySelector('#next').click()");
  await page.waitFor("document.querySelector('.card.on')?.id === 'card-c8'", 5000);
  await settle();
  const phone = await page.evaluate("(() => { const p = document.querySelector('#piece-c8').getBoundingClientRect(), a = document.querySelector('.card.on [data-action=Accept]').getBoundingClientRect(), c = document.querySelector('.card.on').getBoundingClientRect(); return { piece: [p.top, p.bottom], accept: [a.top, a.bottom], card: [c.top, c.bottom], bar: document.querySelector('.top').getBoundingClientRect().bottom, width: document.documentElement.scrollWidth } })()");
  report(phone.piece[0] >= phone.bar && phone.piece[1] <= phone.card[0] && phone.accept[1] <= 844 && phone.card[1] <= 845 && phone.width <= 390, "on a phone the change and its buttons are both in view", JSON.stringify(phone));
  await page.shot("beside-phone");
}

// A whole review without a mouse.
async function keyboard() {
  write("keys.txt", "One apple.\nTwo pears.\n");
  write("keys-back.txt", "One plum.\nTwo figs.\n");
  const page = await open(await review("keys.txt", "keys-back.txt"));
  const enter = async () => {
    const key = { key: "Enter", code: "Enter", windowsVirtualKeyCode: 13 };
    await page.send("Input.dispatchKeyEvent", { type: "keyDown", text: "\r", ...key });
    await page.send("Input.dispatchKeyEvent", { type: "keyUp", ...key });
  };
  const tabTo = async selector => {
    for (let i = 0; i < 40 && !await page.evaluate(`document.activeElement.matches(${JSON.stringify(selector)})`); i++) await page.key("Tab", "Tab", 0, 9);
  };
  const stayed = [];
  for (const id of ["c1", "c2"]) {
    await page.key("ArrowDown", "ArrowDown", 1, 40);
    await page.waitFor(`document.activeElement.id === 'piece-${id}'`, 5000);
    await page.key("Enter", "Enter", 0, 13);
    await page.waitFor(`document.activeElement.id === 'card-${id}'`, 5000);
    await tabTo("[data-action=Accept]");
    await enter();
    await page.waitFor(`document.querySelector('#card-${id}.accepted') !== null`, 5000);
    stayed.push(await page.waitFor(`document.activeElement.closest('.card')?.id === 'card-${id}'`, 5000).catch(() => false));
  }
  report(stayed.every(Boolean), "after a decision the keyboard is still in the card");
  await tabTo("#apply");
  await enter();
  await page.waitFor("document.querySelector('#apply-now') !== null", 5000);
  await tabTo("#apply-now");
  await enter();
  await page.waitFor("document.querySelector('.messages .outcome') !== null", 5000).catch(() => null);
  report(read("keys.txt") === read("keys-back.txt"), "a whole review works without a mouse", read("keys.txt"));
}

const proposal = JSON.parse(readFileSync(new URL("proposal.json", import.meta.url), "utf8"));
try {
  for (const result of await Promise.allSettled([twoFiles(), reasons(), loop(), markdown(), beside(), keyboard()])) {
    if (result.status === "rejected") report(false, "the check ran to its end", result.reason.stack);
  }
} finally {
  await chrome.close();
  for (const child of running) child.kill();
  await new Promise(resolve => setTimeout(resolve, 300));
  rmSync(folder, { recursive: true, force: true });
}
console.log(failures === 0 ? "All checks passed." : `${failures} checks failed.`);
process.exit(failures === 0 ? 0 : 1);
