# playground Specification

## Purpose
TBD - created by archiving change add-playground. Update Purpose after archive.

## Requirements

### Requirement: Runs in the browser only
The site SHALL offer a playground at `/playground/`, a Blazor WebAssembly app that computes everything in the browser
with the library built from the same commit. It SHALL NOT send any text the reader types or opens to a server, and
SHALL keep working when the network goes away after it has loaded.

#### Scenario: No upload
- **WHEN** the reader types two texts in the Diff tab
- **THEN** the browser makes no network request that carries them

#### Scenario: Offline after load
- **WHEN** the playground has loaded, the Code mode has been opened once, and the network then goes away
- **THEN** editing, compiling, running and every Visual tab keep working

### Requirement: Two modes
The playground SHALL have a Code mode and a Visual mode, switched in a bar above the Visual mode's tabs or the Code
mode, next to the button that copies a link to what is shown. The Visual mode SHALL have the tabs Diff, Patch, Merge
and Review. Opening the playground without parameters SHALL show the Visual mode's Diff tab with its sample. When the
Code mode needs assemblies that are not yet loaded, the page SHALL say what is loading.

#### Scenario: Switch modes
- **WHEN** the reader switches from the Code mode to the Visual mode and back
- **THEN** the code they edited is still in the editor

### Requirement: Compile and run C# in the browser
In the Code mode the reader SHALL edit a C# console program that uses Net.Code.DiffMatchPatch. The playground SHALL
compile it in the browser with the same settings as `DocumentationSnippetTests` (the implicit usings of a console
project, nullable enabled, the preview language version, DMP0001 suppressed) and SHALL run it on Run or Ctrl+Enter, in
the invariant culture, showing what it printed. When the program throws, the playground SHALL show what it printed
before and the exception's type and message, and keep the page usable.

#### Scenario: Run the quick start
- **WHEN** the reader switches to the Code mode without a sample in the address
- **THEN** the editor shows the quick start example, and after it ran the output is the output its page states

#### Scenario: Run an edit
- **WHEN** the reader changes the edited text in the quick start and presses Ctrl+Enter
- **THEN** the output shows what the changed program printed, and the address holds the changed code

#### Scenario: The program throws
- **WHEN** the program prints a line and then calls `DiffList.FromDelta("abc", "not a delta")`
- **THEN** the output shows the line, and the page shows `ArgumentException` and its message

#### Scenario: Experimental API
- **WHEN** a program uses a type of `Net.Code.DiffMatchPatch.Review`
- **THEN** it compiles without a DMP0001 diagnostic

### Requirement: Errors and warnings while typing
After a short pause in typing, the Code mode SHALL compile the code and show its errors and warnings as markers at
their place in the editor and as a list with line, severity, identifier and message; choosing an entry SHALL move the
cursor to it. Errors SHALL prevent running; warnings SHALL NOT.

#### Scenario: A compile error
- **WHEN** the reader types `int x = "text";`
- **THEN** that line is marked with error CS0029, the list shows it, and Run shows the error instead of running

### Requirement: Samples from the documentation
The Code mode SHALL offer as samples exactly the C# examples of `docs/*.md` that are not marked `fragment` and state
what they print, which are the examples `DocumentationSnippetTests` runs, named after their page and the heading above
them (with `-2`, `-3` for further examples under the same heading). Every sample SHALL compile without errors with the playground's references and print what its page states.

#### Scenario: Pick a sample
- **WHEN** the reader picks the conflict example of the merge page from the sample list
- **THEN** the editor shows that example, and after it ran the output is the output its page states

#### Scenario: A fragment is not a sample
- **WHEN** a page has a block marked `csharp fragment`
- **THEN** the sample list does not contain it

### Requirement: Diff tab
The Diff tab SHALL compute the diff of two texts with `Diff.Compute` at the granularity (Character, Word or Line) and
cleanup the reader chooses, and SHALL show it as text with insertions and deletions marked, as the `UnifiedDiff` model
with hunks, line numbers and inline changes at the chosen granularity (Word when the granularity is Line, which the
model does not take for inline changes), and as the delta, the patch text and the
unified diff text the library writes. It SHALL recompute after a pause in typing.

#### Scenario: Word granularity
- **WHEN** text 1 is `The cat sat.`, text 2 is `The dog sat.` and the granularity is Word
- **THEN** the marked text shows `cat` deleted and `dog` inserted as whole words

#### Scenario: Texts as the library writes them
- **WHEN** the reader opens the delta view
- **THEN** it shows the text `ToDelta` returns for the shown diff, and the patch and unified diff views show `ToText`
  of the patches and of the `UnifiedDiff`

#### Scenario: Large input
- **WHEN** a text is larger than the input limit
- **THEN** the tab says so and does not compute

### Requirement: Patch tab
The Patch tab SHALL make patches from text 1 to text 2 (with `Patch.Compute` at Character granularity, and from a
diff at the chosen granularity with `Patch.FromDiffs` for Word and Line) and apply them with `PatchList.Apply` to text 3, which starts as
a copy of text 1 for the reader to edit, with the match and delete thresholds the reader sets. It SHALL show the
resulting text with the result range of each patch marked, and per patch its status, failure reason, expected and
actual start, drift, match score and edit distance as `PatchApplyResult` reports them.

#### Scenario: The original's fuzzy example
- **WHEN** the granularity is Character, text 1 is `The quick brown fox jumps over the lazy dog.`, text 2 is `That quick brown fox jumped over a lazy dog.`
  and text 3 is `The quick red rabbit jumps over the tired tiger.`
- **THEN** the result is `That quick red rabbit jumped over a tired tiger.` and both patches show status `Fuzzy`

#### Scenario: A patch that does not apply
- **WHEN** text 3 has nothing in common with text 1
- **THEN** each patch shows status `Failed` with its failure reason, and no result range is marked for it

### Requirement: Merge tab
The Merge tab SHALL merge three texts (base, ours, theirs) with `Merge.Compute` and the options the reader sets, SHALL
list the regions in base order with their kind and mark the conflicts, and SHALL let the reader resolve each conflict
with ours, theirs, both in either order, or their own text, showing the merged text from `MergeResult.Resolve`. While a
conflict is unresolved the merged text SHALL NOT be shown as final.

#### Scenario: A conflict
- **WHEN** base is `a\nb\nc\n`, ours is `a\nB1\nc\n` and theirs is `a\nB2\nc\n`
- **THEN** the tab shows one conflict region with `B1` and `B2`, and no merged text

#### Scenario: Resolve with theirs
- **WHEN** the reader resolves that conflict with theirs
- **THEN** the merged text is `a\nB2\nc\n`

### Requirement: Review tab
The Review tab SHALL read a base text and an agent edit document in JSON with `AgentEditJson.Parse`, anchor the edits
with `Proposal.FromEdits` and the anchor options the reader sets, and show: the parse errors with their JSON path; the
text with each change in place, its deleted and inserted text widened to whole words; the items of `Proposal.Review()`
that need attention, before the changes; the changes grouped by intent with their state; and the text as decided, with
each span marked by its origin. The reader SHALL be able to accept, reject, modify and reopen changes and intents, split
an atomic intent, and choose in choice groups; an action SHALL be enabled only when the library's corresponding check
allows it, and a refused action SHALL show the library's reason.

#### Scenario: Unanchored edit
- **WHEN** the agent document has an edit whose `Find` occurs twice in the base and has no `Occurrence`
- **THEN** the tab lists it among the items that need attention, ahead of the changes, and the feedback text names its
  id and both places

#### Scenario: Accept an atomic intent
- **WHEN** an intent is `Atomic` and the reader tries to accept one of its changes alone
- **THEN** the action is refused with the library's reason, accepting the intent accepts all its changes, and after
  Split the change can be accepted alone

#### Scenario: Whole words
- **WHEN** an edit replaces `Buyer` by `Customer`
- **THEN** the text shows `Buyer` deleted and `Customer` inserted

#### Scenario: Provenance
- **WHEN** the reader accepts change `c1` and shows the result
- **THEN** the text that came from `c1` is marked with `c1` and its intent, and the rest is marked as base

#### Scenario: Invalid JSON
- **WHEN** the agent document is not JSON
- **THEN** the tab shows the parse error and no proposal, and the page stays usable

#### Scenario: The agent's document is shown
- **WHEN** the reader opens the input view
- **THEN** the base text and the agent's JSON are each shown in an editor

### Requirement: Share links
The playground SHALL keep its state in the address: the mode (`mode=code` for the Code mode) and the tab; the sample's name while the input is an
unchanged sample; else the texts, each UTF-8, deflated and base64url-encoded, and the options that differ from their
defaults, including merge resolutions and review decisions. Opening such an address SHALL restore that state. Unknown
parameters SHALL be ignored, and a sample that does not exist or a text that cannot be decoded SHALL open the default
of its mode. The page SHALL warn when the link is longer than 8 000 characters.

#### Scenario: Copy a link to an edited diff
- **WHEN** the reader types two texts in the Diff tab, sets the granularity to Line and copies the link
- **THEN** opening the link shows the Diff tab with the same texts and granularity

#### Scenario: Copy a link with decisions
- **WHEN** the reader opens a Review sample, accepts one change, rejects another and copies the link
- **THEN** opening the link shows the same proposal with the same two decisions

#### Scenario: Broken link
- **WHEN** the address has `code=` with text that is not valid base64url
- **THEN** the Code mode opens with the default sample

### Requirement: Try it links on the site
The documentation site SHALL show a Playground tab, and each C# example on the site that is a Code mode sample SHALL
have a "Try it" link that opens it in the Code mode, selected as its sample. The examples with a link, the samples and
the examples `DocumentationSnippetTests` runs SHALL be the same set. A site build without the playground SHALL still
pass its link check.

#### Scenario: Try an example
- **WHEN** the reader clicks "Try it" on the first example of the quick start page
- **THEN** the playground opens in the Code mode with that example selected and runs it

#### Scenario: Site built without the playground
- **WHEN** the site is built from `docs/` without publishing the playground
- **THEN** the build passes, and the Playground tab and "Try it" links point to `playground/`

### Requirement: Editor bundle
The editor code SHALL be served from the site itself (no CDN), as a prebuilt CodeMirror 6 bundle committed with the
licence files of the packages it contains, every one MIT, and the repository SHALL hold the pinned package list and
the script that rebuilds it.

#### Scenario: Licences checked
- **WHEN** the editor bundle is rebuilt with a package whose licence is not MIT
- **THEN** the bundle test fails and names the package

### Requirement: Site header
The playground SHALL show the documentation site's header: the same brand, tabs, project links, search and theme
toggle as the documentation pages, with the Playground tab marked as current. The header SHALL come from the site's
navigation (`docs/site.json`), so a change to the site's tabs reaches the playground without a change to the
playground. The site build SHALL fail when a published playground has no place for the header.

#### Scenario: Same menu as the documentation
- **WHEN** the site is built with the playground published under `playground/`
- **THEN** the playground's header lists the tabs of `docs/site.json` in their order, links them to the same pages as a documentation page does, and marks the Playground tab as current
- **AND** it has the GitHub and NuGet links, the search and the theme toggle of a documentation page

#### Scenario: A new tab
- **WHEN** a tab is added to `docs/site.json` and the site is built again
- **THEN** the playground shows the new tab, with no change to the playground

#### Scenario: Search and theme in the playground
- **WHEN** the reader presses `/` or chooses the theme toggle in the playground
- **THEN** the site's search opens, or the theme switches and is remembered for the documentation pages too

#### Scenario: No place for the header
- **WHEN** the published playground's page has no header block
- **THEN** the site build fails naming `playground/index.html`

### Requirement: Review scenarios
The Review tab SHALL open on a scenario and SHALL offer scenarios that show: deciding on changes, correcting edits that
did not anchor, a base that changed, the proposals of two agents, and a brief. The agent-edit corpus cases SHALL be
offered as samples in a list of their own.

#### Scenario: Open the tab
- **WHEN** the reader opens the Review tab without parameters
- **THEN** it shows the first scenario, with an atomic intent, an intent that requires it, and a choice

### Requirement: Later rounds of a review
The Review tab SHALL let the reader send corrected edits (`Proposal.Reanchor`), replace the base (`Proposal.Rebase`) and
add a second agent's document (`Proposal.Merge`), prefilled where the scenario has a text for it. Each SHALL be a step of
the review, after which the decisions the library keeps are kept, and the tab SHALL say what the step did. The tab SHALL
list the steps in order and undo the last one. A step the library refuses SHALL show the reason and change nothing.

#### Scenario: Corrected edits
- **WHEN** the reader sends the correction of the scenario with edits that did not anchor
- **THEN** no edit is unanchored, and the corrected changes are pending

#### Scenario: The base changed
- **WHEN** the reader applies the changed text of its scenario
- **THEN** the tab says which changes moved, which the text already has and which are stale

#### Scenario: Two agents
- **WHEN** the reader adds the second agent's answer of its scenario
- **THEN** a change both propose is there once, and changes that overlap are a choice

### Requirement: The review as code
The Review tab SHALL show the C# program that performs the shown review, with a link that opens it in the Code mode, and
the stored form of the proposal (`ProposalJson.Serialize`).

#### Scenario: Same result
- **WHEN** the program of any scenario, with its decisions and steps, is run
- **THEN** it prints the text the tab shows as the result

### Requirement: Changes beside their cards in the Review tab
The Review tab SHALL show the reasons, the text and a card beside each change in the text, as the page of `netdiff review`
does. The text and the cards SHALL scroll together. The chosen card SHALL be at the height of its change, with the reason and the
decisions the library allows; the other cards SHALL stay small and SHALL NOT overlap. Choosing a reason SHALL go to its next
change and, after the last, to its first. The tab SHALL NOT offer what needs an agent that answers.

#### Scenario: Choose a change
- **WHEN** the reader chooses a change in the text
- **THEN** its card is beside it with the reason and the decisions, and both are in view

#### Scenario: Go through a reason
- **WHEN** the reader clicks a reason with three changes a second time
- **THEN** its second change is chosen and in view, and the reason says "2 of 3"

#### Scenario: Decide
- **WHEN** the reader accepts the chosen change
- **THEN** it stays chosen, and the text does not move

#### Scenario: Leave the tab and come back
- **WHEN** the reader goes to another tab and back to Review
- **THEN** the cards are beside their changes

### Requirement: Room for the playground's own parts
The Review tab SHALL show the scenarios above the review and the next round above the reasons. In a view without changes to
choose it SHALL show no cards. In a window too narrow for three columns the reasons SHALL be above the text, and on a phone the
chosen card SHALL be at the bottom of the window.

#### Scenario: The input
- **WHEN** the reader opens Input
- **THEN** no cards are shown, and Alt+Up and Alt+Down in its editor stay with the editor

#### Scenario: A phone
- **WHEN** the reader chooses a change in a window 390 pixels wide
- **THEN** the change and the buttons of its card are both in view, and nothing scrolls sideways
