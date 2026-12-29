Test first for every task with behaviour.

## 1. Render

- [ ] 1.1 Recognise the format and `--format` (D1). Tests: each scenario of `command-line-tool`; the stored proposal is the
      same with either format
- [ ] 1.2 Markdig in the tool: from text to blocks with positions (D3, D12). Tests: each kind of element with LF and CRLF, nested
      lists and emphasis, front matter; the fallback (D7)
- [ ] 1.3 Decide for each change: in the text, as a whole or as source (D3, D4). Tests: each scenario of the spec, an opened
      code fence, a joined change over a mark; for random edits, every change has one place and its old and new text are shown

## 2. The page

- [ ] 2.1 The rendered view in place, with selecting, focus and the marks for new and decided changes (D5, D6). Tests: hostile
      documents; the elements and attributes that can occur
- [ ] 2.2 Side by side (D10). Tests: a row more, folding
- [ ] 2.3 Result, with which change wrote a part (D11). Test: an accepted change of the formatting
- [ ] 2.4 The choice between Rendered and Source (D2), and the styles, light and dark. `tools/review-check`: a table with a
      changed cell, a phrase that becomes bold, a hostile document that requests nothing, switching keeps the change in view

## 3. Finish

- [ ] 3.1 `CLI.md` and `## Unreleased` in `docs/RELEASE_NOTES.md`
- [ ] 3.2 Try the page with a large document; record the result here
- [ ] 3.3 `dotnet test --solution Net.Code.DiffMatchPatch.slnx -c Release`, `bash tools/ci-extra.sh` and `tools/review-check`
