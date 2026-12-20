// Serves a built site under a path prefix, gzip-compressed as GitHub Pages serves it, for the playground's browser
// checks. Usage: node serve.mjs <site folder> [port, default 8765] [prefix, default /diff-match-patch/]
import { createServer } from "node:http";
import { readFile, stat } from "node:fs/promises";
import { extname, join, normalize } from "node:path";
import { gzipSync } from "node:zlib";

const types = {
  ".html": "text/html; charset=utf-8", ".js": "text/javascript", ".mjs": "text/javascript", ".css": "text/css",
  ".json": "application/json", ".wasm": "application/wasm", ".svg": "image/svg+xml", ".png": "image/png",
  ".txt": "text/plain; charset=utf-8", ".dat": "application/octet-stream", ".map": "application/json", ".ico": "image/x-icon",
};

export function serve(root, port = 8765, prefix = "/diff-match-patch/") {
  const server = createServer(async (request, response) => {
    const path = decodeURIComponent(new URL(request.url, "http://localhost").pathname);
    if (!path.startsWith(prefix)) {
      response.writeHead(404).end();
      return;
    }
    let file = normalize(join(root, path.slice(prefix.length)));
    if (!file.startsWith(normalize(root))) {
      response.writeHead(403).end();
      return;
    }
    try {
      if ((await stat(file)).isDirectory()) file = join(file, "index.html");
      const body = await readFile(file);
      const type = types[extname(file)] ?? "application/octet-stream";
      const gzip = /gzip/.test(request.headers["accept-encoding"] ?? "");
      response.writeHead(200, { "content-type": type, "cache-control": "no-store", ...(gzip ? { "content-encoding": "gzip" } : {}) });
      response.end(gzip ? gzipSync(body) : body);
    } catch {
      response.writeHead(404).end();
    }
  });
  return new Promise(resolve => server.listen(port, "127.0.0.1", () => resolve(server)));
}

if (process.argv[1]?.endsWith("serve.mjs")) {
  const [root, port = "8765", prefix = "/diff-match-patch/"] = process.argv.slice(2);
  await serve(root, Number(port), prefix);
  console.log(`Serving ${root} at http://127.0.0.1:${port}${prefix}`);
}
