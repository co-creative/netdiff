## Context

`ReviewPage` shows the text (`ReviewInPlace`, `SideBySideView`, `ReviewResult`, and `RenderedView` for Markdown) and
`ReviewPanel`, each in a section that scrolls. Every change has one element `piece-<id>` in the text and a row `card-<id>` in
the panel. The playground uses `ReviewPanel` too. The page's security policy forbids `style` attributes, not styles set by its
own script.

A clickable mock-up of this layout, with the agreement of the trial and 16 changes, was tried by the user before this was
written. In it every card was beside its change after going to it, in both views, and no cards overlapped.

## Goals / Non-Goals

**Goals:** a change and what you can do with it are seen together; one scroll; a reason leads through all its changes.

**Non-Goals:** a discussion about the text, or a layout people can arrange.

## Decisions

- **D1 The script places the cards.** Only the browser knows where a line ends up. After each drawing, and when the width, a
  font or the height of a card changes, the script reads the place of each `piece-<id>` and sets the place of its card. The
  server does not know places. Without the script the cards are a list in the order of the text.
- **D2 The chosen card wins.** It is at the height of its change. From there, down and up, each card is as near to its change
  as the one before it allows. Linear in the number of cards; all places are read before any is set.
- **D3 Small until chosen.** A card shows the reason, two lines of the change and its state. The buttons and the forms are only
  in the chosen card. This keeps cards close to their changes, and pages with many changes light.
- **D4 One choice.** One change is chosen at a time, and its reason with it. `Session` keeps no choice: two open pages can look
  at different changes.
- **D5 Going through a reason.** A click on a reason chooses the change after the chosen one in the order of the text, and the
  first when the chosen one has another reason. After the last comes the first. Decided changes are not skipped: the person
  asked for the changes of the reason, and "2 of 3" would not be true otherwise.
- **D6 Where it scrolls to.** Reasons, Previous and Next put the change a third from the top, because the card unfolds
  downwards. Choosing a change or a card scrolls only when the change is in the top eighth or the lowest quarter of the
  window, so that the text does not jump under the mouse.
- **D7 Changes without a place in the text,** such as those that are out of date, and edits that were not placed, are in the
  list under "Needs attention", with their buttons. A card without a change next to it would be misleading.
- **D8 Decide without losing the place.** A decision keeps the choice and does not scroll. It does not go on to the next change
  by itself: people look at the effect first.
- **D9 The keyboard.** Alt+Down and Alt+Up as now. Enter on a change goes into its card, and Escape goes back to the change.
  The cards are after the text in the order of Tab; only the chosen one has buttons to stop at.
- **D10 Result has no cards:** it has no changes to decide. The list stays; a reason leads back to the view that was open.
- **D11 Shared parts.** `ReviewPanel` is split: the buttons of a change, the form to rewrite and the form to ask become
  components that the panel, the margin and the list use. The rules, such as "decided together" and why a button is
  disabled, stay in one place.
- **D12 A phone.** Below 700 pixels there is no margin. The chosen card is fixed at the bottom of the window, with at most half
  its height. The mock-up put all cards below the text, which lost the connection again.

## Risks / Trade-offs

- [The left list scrolls by itself when it is higher than the window] → Accepted in the mock-up; the chosen reason stays in view.
- [Many changes in one line push cards away from their change] → The chosen one is always right; an outline shows which.
- [Hundreds of cards are slow] → D3, and a measurement with the large document of `markdown-display` (task 3.2). If it is slow,
  only the cards around the window are drawn.
- [The page jumps when a card unfolds] → Cards are placed on top of the margin and do not change the height of the text.

## Open Questions

None.
