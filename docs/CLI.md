# The netdiff command

`netdiff` lets a person review the changes proposed to a text file: by an agent, as a stored proposal, or by a colleague, as a second version of the file. It opens a page on your own machine that lists the changes by reason, saves each decision, and writes the document only when you ask. It works on plain text, such as Markdown, source code or CSV, and not on Word files.

```bash
netdiff review contract.md                  # the stored proposal for contract.md
netdiff review contract.md returned.md      # two versions: every difference is a change to decide
netdiff show contract.md --json             # the review report, for scripts and CI
netdiff apply contract.md                   # write what was accepted
```

## Install

The command is a .NET tool. It needs the .NET SDK, version 10 or later:

```bash
dotnet tool install --global Net.Code.DiffMatchPatch.Tool
```

`dnx Net.Code.DiffMatchPatch.Tool review contract.md` runs it without installing it.

## The files

The proposal for `contract.md` is `contract.md.proposal.json`, in the same folder. It is what [`ProposalJson.Serialize`](REVIEW.md#storing-a-proposal) writes, so a program can make one from [an agent's edits](AGENT_EDITS.md) and leave the review to `netdiff`:

```csharp
using Net.Code.DiffMatchPatch.Review;

var document = "The Buyer pays within 30 days.";
var proposal = Proposal.FromEdits(
    document,
    [new Intent("i1", "Use the defined term Customer")],
    [new AgentEdit("i1", "Buyer", "Customer")]);

var json = ProposalJson.Serialize(proposal); // store it as contract.md.proposal.json
Console.WriteLine(proposal.Preview()); // The Customer pays within 30 days.
```

The proposal holds the whole text it was made for, the changes and the decisions, with the name of the person who took each one and the time. Keep that in mind before you share the file or commit it.

## review

```bash
netdiff review contract.md
netdiff review contract.md returned.md --as ann
```

Prints the address of the page and opens it in your browser. The command runs until you press Ctrl+C; every decision is already saved by then, and the same command without the second file continues the review.

With two files, the first is the document and the second the version to compare it with. Every difference becomes a change without a reason, and accepting all of them gives the text of the second file. The command refuses to replace a stored proposal, because its decisions would be lost.

| Option | Meaning |
|---|---|
| `--as <name>` | The name stored with each decision. By default your user name on this computer. |
| `--no-open` | Print the address and don't open the browser. |
| `--force` | With two files, replace the stored proposal and its decisions. |
| `--encoding <name>` | The encoding of the files, when they are not UTF-8. See [Encodings and line endings](#encodings-and-line-endings). |

### The page

- **Reasons first.** The right side lists what needs attention, and then the changes by reason, with the changes nobody gave a reason for in a group of their own. Choose a reason to see its changes in the text. Accept, reject or rewrite a change, or decide a whole reason or the whole group at once. A button you cannot use says why when you point at it.
- **Three views of the text.** *In place* shows deleted and inserted words where they are. *Side by side* shows the document on the left and the text with the changes on the right, with the long parts that stay the same folded; it opens first for two files. *Result* shows the text with what you accepted.
- **Keyboard.** Alt+Down and Alt+Up go to the next and the previous change, and Enter goes from a change to its card.
- **Undo** takes back the decisions since the command started, one by one.
- **Apply** writes the accepted changes to the document, after you confirm.

When the document changes while you review, the page says so, and nothing can be applied until you rebase the proposal: it shows which changes stay in place, which moved, which the new text already has, and which are out of date. Your other decisions stay. After you apply a part of the changes, rebase to go on with the rest.

### Your text stays on your machine

The page is served on the loopback address (`127.0.0.1`) only, under a random address that changes every time, and refuses requests from other sites. It loads nothing from the network. The text of the document is shown as text: markup in it does nothing.

## show

```bash
netdiff show contract.md
netdiff show contract.md --json
```

Prints the [review report](REVIEW_BRIEF.md#the-review-report), what needs attention first, then the reasons and the changes with their decisions, and says whether the document still matches the proposal. The exit code is 0 when nothing is pending and nothing requires attention, and 1 otherwise, so a build can wait for a review.

A difference that nobody gave a reason for no longer requires attention once you accept it, so a review of two files gives exit code 0 when everything is decided. It is still listed, under "Accepted without a reason". Other warnings, such as a change to a protected range of the [brief](REVIEW_BRIEF.md), keep counting after the change is accepted.

`--json` prints one object:

| Property | Meaning |
|---|---|
| `document`, `proposal` | The two files. |
| `documentStatus` | `matches`, `applied` (the document has the accepted changes) or `changed`. |
| `pending` | How many changes are still to decide. |
| `requiresAttention` | Whether an item needs more than a decision. |
| `items` | The report: `kind`, `message`, `changeIds`, `intentId`, `editId`. |
| `intents` | The reasons: `id`, `description`, `rationale`, `producer`, `requires`, `status`, `changes` (how many). |
| `changes` | `id`, `intentId`, `state`, `line`, `old`, `new`, and `by` and `at` of the decision. |

Properties without a value are left out. The JSON follows the experimental review API, so it can change in a minor version.

## apply

```bash
netdiff apply contract.md
netdiff apply contract.md --output contract-final.md
```

Writes the document with the accepted changes. It refuses with exit code 1, and writes nothing, when changes are still pending or when the document is no longer the text the proposal was made for.

| Option | Meaning |
|---|---|
| `--output <file>`, `-o` | Write to this file and leave the document as it is. |
| `--partial` | Leave out the changes that are still pending. |
| `--encoding <name>` | The encoding of the document, when it is not UTF-8. |

The file is written whole or not at all: when writing fails, the old file is still there.

## Encodings and line endings

A document is read in the encoding of its byte order mark, or as UTF-8 when it has none. A file that is not valid UTF-8 is refused rather than damaged; name its encoding, on each command:

```bash
netdiff review letter.txt returned.txt --encoding windows-1252
```

Applying keeps the encoding, the byte order mark and the line endings: only the bytes of the accepted changes differ.

## Exit codes

| Code | Meaning |
|---|---|
| 0 | Done; for `show`, the review is finished. |
| 1 | The review is not finished, or the document changed after the proposal was made. Nothing was written. |
| 2 | A wrong argument, a missing or unreadable file, or an invalid proposal. |

Results go to standard output, and the message of a failure to standard error.
