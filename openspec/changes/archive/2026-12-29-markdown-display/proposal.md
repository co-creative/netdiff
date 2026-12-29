## Why

The documents people review with `netdiff` are mostly Markdown, and the page shows them as bare source in a monospaced
font. In the agreement of the trial, headings do not stand out, every defined term has four asterisks around it, and the
service levels are rows of pipes. People want to review the document they know, not its source.

## What Changes

- **The page knows Markdown by the file name.** `.md` and `.markdown` are Markdown, everything else is plain text. An option
  covers the exceptions:

  ```
  netdiff review NOTES --format markdown
  netdiff review contract.md --format text
  ```

- **Markdown is rendered, with the changes in it:** real headings, lists and tables, and deleted and inserted words in the
  sentence or the cell they belong to. An added row, list item or paragraph is shown as one. This holds in place, side by
  side and in the result, and it is what a review opens with.
- **A change of the formatting itself is shown as source.** When a phrase becomes bold or a link gets another address, the
  paragraph around it shows its source, so that nothing is decided unseen.
- **A change comes into the middle of the view** when you go to it; it stopped at the edge.
- **Source is one click away:** a choice between Rendered and Source, in every view. Source is what the page shows today.

Not in this change:

- A diff that understands the structure of Markdown. The changes, their boundaries and the stored proposal stay the same.
- Guessing the format from the content, other formats (HTML is the likely next one), and colours in code blocks.
- Images and links that work; their description, text and address are shown.
- The playground, and the page layout with the cards beside the text, which is a change of its own.

## Capabilities

### Modified Capabilities

- `review-app`: Markdown is rendered with its changes; source stays available.
- `command-line-tool`: `netdiff review` recognises the format and takes `--format`.

## Impact

- **Library:** none. No public API, no different results, and no new dependency; targets, trimming and AOT stay as they are.
- **Tool:** a new dependency, Markdig (BSD-2-Clause, no dependencies of its own on `net10.0`), which this repository already
  uses in its tests. It ships in the package `netdiff` is installed from, not in the library's.
- **Version:** minor. Nothing breaks; a Markdown document opens rendered.
- **Security:** documents of others are shown as formatted text for the first time; see D6 of the design.
- **Docs:** `CLI.md`, release notes.
