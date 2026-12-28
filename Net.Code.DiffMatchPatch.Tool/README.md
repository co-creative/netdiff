# netdiff

Review the changes an agent or a colleague proposes to a text file, reason by reason, in a page on your own machine.

```sh
dotnet tool install --global Net.Code.DiffMatchPatch.Tool

netdiff review contract.md                  # the stored proposal for contract.md
netdiff review contract.md returned.md      # two versions: every difference is a change to decide
netdiff show contract.md --json             # the review report, for scripts and CI
netdiff apply contract.md                   # write what was accepted
```

The page is served on the loopback address only, decisions are saved in `contract.md.proposal.json`, and the document
changes only when you apply the result. The [documentation](https://co-creative.github.io/netdiff/CLI.html) describes
every option.
