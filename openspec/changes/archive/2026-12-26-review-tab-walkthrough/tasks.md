## 1. View model (tests first)

- [x] 1.1 Steps for corrections, a new base and a second agent (`ReviewViewTests`)
- [x] 1.2 Text with changes in place, whole words (`ReviewViewTests`)
- [x] 1.3 C# program that gives the same text (`ReviewCodeTests`)
- [x] 1.4 Scenarios (`ReviewScenarioTests`, `SamplesTests`) and links (`PlaygroundLinkTests`)

## 2. Tab

- [x] 2.1 Import `json` in `js/editor.js`; check every import against its use (`PlaygroundEditorBundleTests`)
- [x] 2.2 The new Review tab and its styles
- [x] 2.3 `tools/playground-check`: the agent's document is visible, a scenario from start to end, mobile width

## 3. Docs and checks

- [x] 3.1 `docs/PLAYGROUND.md`, `docs/RELEASE_NOTES.md`
- [x] 3.2 `dotnet test --solution Net.Code.DiffMatchPatch.slnx -c Release` and `bash tools/ci-extra.sh`
