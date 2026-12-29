# Review page browser check

Checks the page of `netdiff review` in headless Chrome or Edge (task 4.6 of `openspec/changes/archive/2026-12-28-add-review-app`): both
views, decisions, the keyboard, light and dark, a document with markup in it, a document that changes, applying,
a rendered Markdown document, the cards beside their changes at three widths,
and the loop with an agent: a request for a revision, and its answer in the open page.
Needs Node 22 or later and no packages; the browser client is the one of `tools/playground-check`.

```bash
dotnet pack Net.Code.DiffMatchPatch.Tool -c Release -o <feed>
dotnet tool install Net.Code.DiffMatchPatch.Tool --tool-path <folder> --source <feed> --prerelease
node tools/review-check/check.mjs <folder>/netdiff [folder for screenshots]
```

Set `CHROME` to the browser's path when it is not in a usual place.

## The pictures in the documentation

`screenshots.mjs` makes the pictures of the page in `docs/images`, light and dark, from the contract in `sample/`. Run it
after a change of the page that shows in them:

```bash
node tools/review-check/screenshots.mjs <folder>/netdiff
```
