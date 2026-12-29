## Context

The page builds the text from pieces: unchanged, deleted and inserted text, in order. Pieces without the inserted ones are
the base; pieces without the deleted ones are the proposed text. `ReviewInPlace` (shared with the playground),
`SideBySideView` and `ReviewResult` write each piece as text, never as markup, and `review-app` requires that. The review
beside the text lists the old and new text of every change as source.

## Goals / Non-Goals

**Goals:** a person reviews the document as they know it, and nothing about a change is hidden.

**Non-Goals:** a Markdown editor, or a diff of the Markdown structure.

## Decisions

- **D1 The file name decides.** Content is a poor guide: `#` starts a comment in many files. With two files, the document
  under review decides, not the other one. `--format` takes `markdown` or `text`. The format is not stored in the proposal:
  it is a way to look at it.
- **D2 Rendered first, source beside it.** Source with styled marks was the first idea, and the user who tried it in a mock-up
  preferred a rendered document. The choice between Rendered and Source holds for all three views and stays while the page is
  open.
- **D3 Render the structure, place the changes by position.** Markdig parses the base and the proposed text with precise source
  positions. Blocks that correspond are drawn once, with the pieces inside them at their positions. A change is drawn in one
  of three ways:
  1. **In the text:** its old and its new text are both plain text at the same place in the structure (the same paragraph,
     cell or bold phrase). The words are marked there.
  2. **As a whole:** it adds or removes complete blocks, list items or table rows. These are drawn as added or removed.
  3. **As source:** everything else. The smallest block that holds it (for a table, the table) shows its source with the
     change in it, and says why.
- **D4 In doubt, source.** The third way is the default; the first two must be proven. So a case nobody thought of is
  less pretty, never hidden. A change that alters what follows it, such as an opened code fence, puts every block whose kind
  differs in source.
- **D5 Every change has a place.** Each change has exactly one element to select and to scroll to, in Rendered as in Source.
  A test checks this for random edits.
- **D6 No HTML from the document.** The document may come from anyone, and the page around it can accept and apply. Changes
  must be clickable inside the text, so an isolated frame is not possible. Markdig is therefore only the parser: the page
  builds a fixed list of elements itself, and all text goes in as text. Its HTML output is not used; when tried with HTML
  turned off, it let a `javascript:` link and an external image through. HTML in the document is shown as text, a link as
  its text with the address in a tooltip, and an image as its description. No attribute has a value from the document
  except that tooltip.
- **D7 Problems fall back to source.** Markdig refuses text that is nested extremely deep (tried: 20,000 times `>`). The page
  then shows Source with a notice. A review never fails because of its appearance.
- **D8 The playground does not change.** The rendered view is a component of the tool, and so is Markdig. The shared components
  stay as they are.
- **D9 Parse once a version.** The blocks are made when the base or the proposed text changes, not at every drawing.
- **D10 Side by side** puts the corresponding blocks next to each other, base on the left, and folds long unchanged parts by
  paragraph. Line numbers are in Source only.
- **D11 Which change wrote it.** Result marks the parts a change wrote, as today, in Rendered too; accepted changes of
  the formatting are drawn formatted there, because there is nothing left to decide.
- **D12 Supported Markdown:** CommonMark, pipe tables and front matter (shown as code). Other extensions are shown as text.

## Risks / Trade-offs

- [The rendered text hides a detail of the source] → A change is never only visible in Rendered: the review lists its exact
  old and new text, D4 shows formatting as source, and Source is one click away.
- [This is more work than styled source] → The hard cases go to source, so the rules can start small and grow.
- [A new dependency in the tool] → One package without dependencies. An own parser would be smaller but wrong at the edges.
- [Accepting some of the changes gives broken Markdown] → Visible in Result before applying; no warning yet.
- [Slow on large documents] → The sample repeated to 650,000 characters parsed in 22 ms in one run, without a benchmark, so
  this is no claim. Measure the page with a large document (task 3.2).

## Tried before writing this

- Markdig 1.8.0 on a text with headings, nested lists, tables, code, links, front matter and an emoji: the positions of the
  elements shown by the page matched the source, with LF and with CRLF.
- A mock-up in the browser with a simple parser of its own, on the agreement of the trial with 16 changes: 14 in the text,
  one table row as a whole and one paragraph as source. Each change could be selected and scrolled to in every view.
