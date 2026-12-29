The tool comes first: after group 1 its page works and looks as before.

## 1. Shared parts

- [ ] 1.1 Move `ChangeCard`, `ReasonList`, `RevisionForm` and their styles to `Net.Code.DiffMatchPatch.Components`, with asking for a
      revision as an option (D5, D8). Tests: `ReviewLayoutTests`, and no questions when the option is off
- [ ] 1.2 Move the placing and the scrolling to `review.js`, with the element that scrolls and a way to stop (D2, D3, D4). The tool
      uses it. `tools/review-check` passes unchanged, and the pictures of `screenshots.mjs` stay the same

## 2. The Review tab

- [ ] 2.1 The three columns, "Next round" above the reasons, and the views without cards (D1, D7); remove `ReviewPanel` (D6). Tests:
      each view, and a link that restores decisions
- [ ] 2.2 The keyboard, and an editor that keeps its own keys. `tools/playground-check`
- [ ] 2.3 Narrow windows. `tools/playground-check` at 1400, 1000 and 390 pixels: cards beside their changes, no overlaps, nothing
      that scrolls sideways, and the same after leaving the tab and coming back

## 3. Finish

- [ ] 3.1 `PLAYGROUND.md` with a picture, `## Unreleased` in `docs/RELEASE_NOTES.md`, and the check's README
- [ ] 3.2 The size of the first load before and after; record it in the design
- [ ] 3.3 `dotnet test --solution Net.Code.DiffMatchPatch.slnx -c Release`, `bash tools/ci-extra.sh`, `tools/review-check` and
      `tools/playground-check`
