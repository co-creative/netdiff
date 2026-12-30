<!-- Generated from docs/CLI.md by: dotnet run --project Net.Code.DiffMatchPatch.Site -- docs --skill plugins/netdiff/skills/netdiff/SKILL.md. Do not edit. -->

# The netdiff command

`netdiff` lets a person review the changes proposed to a text file: by an agent, as a stored proposal, or by a colleague, as a second version of the file. It opens a page on your own machine that lists the changes by reason, saves each decision, and writes the document only when you ask. It works on plain text, such as Markdown, source code or CSV, and not on Word files.

```bash
netdiff review contract.md                  # the stored proposal for contract.md
netdiff review contract.md returned.md      # two versions: every difference is a change to decide
netdiff show contract.md --json             # the review report, for scripts and CI
netdiff apply contract.md                   # write what was accepted
```

An agent makes and revises the proposal with [`propose`, `revise` and `explain`](#propose-revise-and-explain), or with the same operations of [the MCP server](MCP.md).

## Install

The command is a .NET tool. It needs the .NET SDK, version 10 or later:

```bash
dotnet tool install --global Net.Code.DiffMatchPatch.Tool
```

`dnx Net.Code.DiffMatchPatch.Tool review contract.md` runs it without installing it.

## The files

The proposal for `contract.md` is `contract.md.proposal.json`, in the same folder. It is what [`ProposalJson.Serialize`](REVIEW.md#storing-a-proposal) writes, so a program can make one from [an agent's edits](AGENT_EDITS.md) and leave the review to `netdiff`. [`netdiff propose`](#propose-revise-and-explain) does the same without a program:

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
| `--format <format>` | How the page shows the document: `markdown` or `text`. By default a name that ends in `.md` or `.markdown` is Markdown, and any other is plain text. |
| `--encoding <name>` | The encoding of the files, when they are not UTF-8. See [Encodings and line endings](#encodings-and-line-endings). |

### The page

<div class="screenshot">
<img class="light" src="images/review-light.png" width="1200" height="760" loading="lazy" alt="The review page: the reasons on the left, a contract with its changes marked in the middle, and a card beside each change. The card of the chosen change has its reason and the buttons Accept, Reject, Rewrite and Ask for a revision.">
<img class="dark" src="images/review-dark.png" width="1200" height="760" loading="lazy" alt="The review page: the reasons on the left, a contract with its changes marked in the middle, and a card beside each change. The card of the chosen change has its reason and the buttons Accept, Reject, Rewrite and Ask for a revision.">
</div>

- **Each change has its card beside it.** Choose a change in the text, or its card, and the card unfolds next to it, with the reason and the buttons to accept, reject or rewrite it. The other cards stay small and make room. A button you cannot use says why when you point at it.
- **Go through the reasons.** The left side lists what needs attention, with the changes nobody gave a reason for, and then the reasons. Each click on a reason goes to its next change, "2 of 3", and after the last to the first; the other changes with that reason get a dashed outline. The open reason has the buttons to decide all its changes at once. A mark shows the state of each change: to decide, accepted, rejected or waiting for the agent.
- **Ask for a revision** when a change is almost right. Your comment is saved for the agent, and the reason says it is waiting; you can withdraw the request, or decide after all. When the agent answers, the new version appears without a reload, and its changes are marked as new until you look at them. A reason that changed with it is marked too, and you can still read the earlier one. If you decide on a change at the moment its new version arrives, nothing is decided and the page says so.
- **Who proposed it** is shown with each reason, when the agent was given a name.
- **Three views of the text,** at the top of the page. *In place* shows deleted and inserted words where they are. *Side by side* shows the document on the left and the text with the changes on the right, with the long parts that stay the same folded; it opens first for two files. *Result* shows the text with what you accepted, without cards.
- **Markdown is rendered**, with headings, lists and tables, and with the changes in it: a changed number is marked in its cell, and a new row or paragraph is shown as one. A change of the formatting itself, such as a phrase that becomes bold or a link with another address, shows the source of the paragraph around it, so that you see what you decide on. *Source* shows the whole text as it is written.
- **Keyboard.** Alt+Down and Alt+Up go to the next and the previous change, Enter goes from a change to its card, and Escape goes back. In a card, Tab goes through the buttons. A decision does not move you: the change stays chosen, so that you see what it did.
- **Undo** takes back the decisions since the command started, one by one. The list of them is below the reasons, with a button to start over.
- **Narrow windows.** Side by side, and in a narrow window, the reasons are above the text. On a phone, the chosen card is at the bottom of the screen.
- **Apply** writes the accepted changes to the document, after you confirm.

Side by side:

<div class="screenshot">
<img class="light" src="images/review-side-by-side-light.png" width="1200" height="760" loading="lazy" alt="The same contract side by side: the document on the left, the text with the changes next to it, and the cards on the right.">
<img class="dark" src="images/review-side-by-side-dark.png" width="1200" height="760" loading="lazy" alt="The same contract side by side: the document on the left, the text with the changes next to it, and the cards on the right.">
</div>

On a phone:

<div class="screenshot phone">
<img class="light" src="images/review-phone-light.png" width="390" height="760" loading="lazy" alt="The review page on a phone: the text, with the card of the chosen change at the bottom of the screen.">
<img class="dark" src="images/review-phone-dark.png" width="390" height="760" loading="lazy" alt="The review page on a phone: the text, with the card of the chosen change at the bottom of the screen.">
</div>

When the document changes while you review, the page says so, and nothing can be applied until you rebase the proposal: it shows which changes stay in place, which moved, which the new text already has, and which are out of date. Your other decisions stay. After you apply a part of the changes, rebase to go on with the rest.

### Your text stays on your machine

The page is served on the loopback address (`127.0.0.1`) only, under a random address that changes every time, and refuses requests from other sites. It loads nothing from the network. The text of the document is shown as text: HTML in it does nothing. In a rendered Markdown document, links cannot be opened and images are not loaded; you see the text of the link, with its address when you point at it, and the description of the image.

## show

```bash
netdiff show contract.md
netdiff show contract.md --json
```

Prints the [review report](https://co-creative.github.io/netdiff/REVIEW_BRIEF.md#the-review-report), what needs attention first, then the reasons and the changes with their decisions, and says whether the document still matches the proposal. The exit code is 0 when nothing is pending and nothing requires attention, and 1 otherwise, so a build can wait for a review.

A difference that nobody gave a reason for no longer requires attention once you accept it, so a review of two files gives exit code 0 when everything is decided. It is still listed, under "Accepted without a reason". Other warnings, such as a change to a protected range of the [brief](https://co-creative.github.io/netdiff/REVIEW_BRIEF.md), keep counting after the change is accepted.

`--json` prints one object:

| Property | Meaning |
|---|---|
| `document`, `proposal` | The two files. |
| `documentStatus` | `matches`, `applied` (the document has the accepted changes) or `changed`. |
| `pending` | How many changes are still to decide. |
| `requiresAttention` | Whether an item needs more than a decision. |
| `items` | The report: `kind`, `message`, `changeIds`, `intentId`, `editId`. |
| `intents` | The reasons: `id`, `description`, `rationale`, `producer`, `requires`, `status`, `changes` (how many), and `earlierReasons` when a revision changed the reason: their `description` and `rationale`, oldest first. |
| `changes` | `id`, `intentId`, `state`, `line`, `old`, `new`, and `by`, `at` and `comment` of the decision. |
| `revisionRequests` | What the reviewer asked of the agent: `target`, `comment`, `by`, and the `changes` with their `line`, `column`, `old` and `new`. |
| `unanchoredEdits` | The edits without a place: `id`, `intentId`, `reason`, `candidates` and `fix`. |
| `unrealisedClaims` | After `explain`, the reasons that match no difference: `id`, `intentId`, `find`, `replace` and `reason`. |
| `stored` | Only for `propose`, `revise` and `explain`: whether the proposal was stored. |

Properties without a value are left out. The JSON follows the experimental review API, so it can change in a minor version.

## propose, revise and explain

The commands for an agent, or for a script that runs one. Each reads [intents and edits as JSON](AGENT_EDITS.md#reading-agent-output) from standard input or from `--edits <file>`, stores the proposal, and never changes the document.

```bash
my-agent "shorten the payment term" | netdiff propose contract.md --as drafter
netdiff show contract.md --json             # what the reviewer decided and asked
my-agent "answer the reviewer" | netdiff revise contract.md --as drafter
netdiff explain contract.md returned.md --edits reasons.json
```

- **`propose`** makes the proposal. It refuses to replace a stored one.
- **`revise`** answers everything that is open, in one step. An edit with the `id` of an edit without a place corrects it; an edit whose `intentId` is the `target` of a request answers that request. The edits for a request replace all its changes, so send all of them. The answer also needs the reason, so that it does not go out of date: `intents` has the `id` and `description` of each intent that is answered, and its `rationale`, new or the same. The reason of an intent stays when one of its changes is already decided. When an edit answers nothing or a reason is missing, nothing is changed.
- **`explain`** compares two files. A rewritten phrase is one change, and each line has changes of its own. The edits say which difference each intent covers; it reports the differences without a reason, and the reasons that match no difference.

| Option | Meaning |
|---|---|
| `--edits <file>` | The JSON with the intents and edits. By default standard input. |
| `--as <name>` | The name of the agent, shown to the reviewer. A `producer` in the JSON is ignored. |
| `--json` | Print the JSON of [`show`](#show). |
| `--force` | For `propose` and `explain`, replace the stored proposal and its decisions. |
| `--encoding <name>` | The encoding of the document, when it is not UTF-8. |

The exit code is 1 when an edit has no place or a reason matches no difference; the rest is stored, and the output says how to correct it.

When every line ending of the document is CRLF, a line feed in an edit is read as CRLF, because agents write `\n`.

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
| 0 | Done; for `show`, the review is finished; for `propose`, `revise` and `explain`, every edit has its place. |
| 1 | The review is not finished, or the document changed after the proposal was made: nothing was written. For `propose`, `revise` and `explain`: stored, but an edit was not placed. |
| 2 | A wrong argument, a missing or unreadable file, or an invalid proposal. |

Results go to standard output, and the message of a failure to standard error.
