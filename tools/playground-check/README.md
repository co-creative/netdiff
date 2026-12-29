# Playground browser checks

Checks the published playground in headless Chrome or Edge (task 6.1 of `openspec/changes/add-playground`). Needs
Node 22 or later and no packages: `cdp.mjs` drives the browser over the DevTools protocol, and `serve.mjs` serves the
site under `/netdiff/` with gzip, as GitHub Pages does.

```bash
dotnet dnx CoCreative.LibraryKit --yes -- site _site
node tools/playground-check/check.mjs _site
```

Set `CHROME` to the browser's path when it is not in a usual place. Set `TIMING` to a C# file to run it in the Code
mode first and print its output (the response-time measurement of the spike).

## The picture in the documentation

`screenshots.mjs` makes the picture of the Review tab in `docs/images`, light and dark. Run it after a change of the tab
that shows in it:

```bash
node tools/playground-check/screenshots.mjs _site
```
