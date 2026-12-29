Test first for every task with behaviour. After each group the page works as a whole.

## 1. Shared parts

- [ ] 1.1 Split `ReviewPanel` into the buttons of a change, the form to rewrite and the form to ask (D11). Tests: the panel gives
      the same elements as before; the playground check
- [ ] 1.2 Going through the changes of a reason (D5), in the tool and the playground. Tests: each scenario of the spec; a
      change that is decided or gone

## 2. The page

- [ ] 2.1 The bar at the top, the list of reasons with what needs attention and the history (D7, D10). Tests: an atomic
      reason, a choice, changes out of date, edits without a place, a new reason and its earlier one
- [ ] 2.2 The margin with the cards (D3, D4, D8). Tests: what a small and a chosen card show; a revision that arrives while a
      form is open
- [ ] 2.3 The script that places the cards, and scrolling (D1, D2, D6). Tests in `tools/review-check`: every card beside its
      change in all views, no overlaps, another width, going through a reason, no scrolling at a decision
- [ ] 2.4 The keyboard and the focus (D9). `tools/review-check`: a whole review without a mouse
- [ ] 2.5 Narrow windows (D12). `tools/review-check`: 1000 and 390 pixels

## 3. Finish

- [ ] 3.1 `CLI.md`, `PLAYGROUND.md` and `## Unreleased` in `docs/RELEASE_NOTES.md`
- [ ] 3.2 Try the page with a large document with 100 changes; record the result in the design
- [ ] 3.3 `dotnet test --solution Net.Code.DiffMatchPatch.slnx -c Release`, `bash tools/ci-extra.sh`, `tools/review-check` and
      `tools/playground-check`
