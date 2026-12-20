// A minimal Chrome DevTools Protocol client for the playground's browser checks (no packages: Node 22 has WebSocket).
// Starts headless Chrome, opens pages, evaluates script in them and records the network transfers.
import { spawn } from "node:child_process";
import { mkdtempSync, rmSync, existsSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";

const candidates = [
  process.env.CHROME,
  "C:/Program Files/Google/Chrome/Application/chrome.exe",
  "C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe",
  "/usr/bin/google-chrome",
  "/usr/bin/chromium",
  "/usr/bin/chromium-browser",
  "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
].filter(Boolean);

export async function launch({ port = 9333 } = {}) {
  const executable = candidates.find(path => existsSync(path));
  if (!executable) throw new Error("No Chrome or Edge found; set CHROME to its path.");
  const profile = mkdtempSync(join(tmpdir(), "playground-check-"));
  const chrome = spawn(executable, [
    "--headless=new", `--remote-debugging-port=${port}`, `--user-data-dir=${profile}`, "--no-first-run",
    "--no-default-browser-check", "--disable-extensions", "about:blank",
  ], { stdio: "ignore" });
  let version;
  for (let i = 0; i < 100 && !version; i++) {
    try {
      version = await (await fetch(`http://127.0.0.1:${port}/json/version`)).json();
    } catch {
      await new Promise(resolve => setTimeout(resolve, 100));
    }
  }
  if (!version) throw new Error("Chrome did not start.");
  const browser = await connect(version.webSocketDebuggerUrl);
  return {
    browser,
    async page() {
      const { targetId } = await browser.send("Target.createTarget", { url: "about:blank" });
      const { sessionId } = await browser.send("Target.attachToTarget", { targetId, flatten: true });
      return new Page(browser, sessionId);
    },
    async close() {
      try { await browser.send("Browser.close"); } catch { }
      chrome.kill();
      await new Promise(resolve => setTimeout(resolve, 300));
      try { rmSync(profile, { recursive: true, force: true }); } catch { }
    },
  };
}

async function connect(url) {
  const socket = new WebSocket(url);
  await new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
  let id = 0;
  const pending = new Map();
  const listeners = [];
  socket.onmessage = event => {
    const message = JSON.parse(event.data);
    if (message.id && pending.has(message.id)) {
      const { resolve, reject } = pending.get(message.id);
      pending.delete(message.id);
      message.error ? reject(new Error(message.error.message)) : resolve(message.result);
    } else if (message.method) {
      for (const listener of listeners) listener(message);
    }
  };
  return {
    send(method, params = {}, sessionId) {
      const message = { id: ++id, method, params, ...(sessionId ? { sessionId } : {}) };
      socket.send(JSON.stringify(message));
      return new Promise((resolve, reject) => pending.set(message.id, { resolve, reject }));
    },
    on(listener) { listeners.push(listener); },
  };
}

export class Page {
  constructor(browser, sessionId) {
    this.browser = browser;
    this.sessionId = sessionId;
    this.transfers = new Map();
    this.console = [];
    browser.on(message => {
      if (message.sessionId !== sessionId) return;
      if (message.method === "Network.responseReceived") {
        this.transfers.set(message.params.requestId, { url: message.params.response.url, status: message.params.response.status, bytes: 0 });
      } else if (message.method === "Network.loadingFinished") {
        const transfer = this.transfers.get(message.params.requestId);
        if (transfer) transfer.bytes = message.params.encodedDataLength;
      } else if (message.method === "Runtime.consoleAPICalled") {
        this.console.push(message.params.args.map(arg => arg.value ?? arg.description).join(" "));
      } else if (message.method === "Runtime.exceptionThrown") {
        this.console.push("exception: " + message.params.exceptionDetails.exception?.description);
      }
    });
  }

  send(method, params) { return this.browser.send(method, params, this.sessionId); }

  async open(url) {
    await this.send("Network.enable");
    await this.send("Runtime.enable");
    await this.send("Page.enable");
    await this.send("Page.navigate", { url });
  }

  /** Evaluates an expression (awaiting a promise) and returns its value. */
  async evaluate(expression) {
    const result = await this.send("Runtime.evaluate", { expression, awaitPromise: true, returnByValue: true });
    if (result.exceptionDetails) throw new Error(result.exceptionDetails.exception?.description ?? result.exceptionDetails.text);
    return result.result.value;
  }

  /** Waits until an expression is truthy, and returns its value. */
  async waitFor(expression, timeout = 60000) {
    const end = Date.now() + timeout;
    for (;;) {
      try {
        const value = await this.evaluate(expression);
        if (value) return value;
      } catch { }
      if (Date.now() > end) throw new Error(`Timed out waiting for ${expression}`);
      await new Promise(resolve => setTimeout(resolve, 100));
    }
  }

  /** Types into the focused element. */
  async type(text) {
    await this.send("Input.insertText", { text });
  }

  async key(key, code, modifiers = 0, windowsVirtualKeyCode = 0) {
    await this.send("Input.dispatchKeyEvent", { type: "keyDown", key, code, modifiers, windowsVirtualKeyCode });
    await this.send("Input.dispatchKeyEvent", { type: "keyUp", key, code, modifiers, windowsVirtualKeyCode });
  }
}
