## Context

`ReviewTab` has a head with the scenarios, a section with the text in five views (Changes, Result, Input, C#, Stored) and a
section with `ReviewPanel`. The playground fills the window: its sections scroll, the page does not. In the tool the page
scrolls, and `app.js` assumes that: it reads `scrollY`, calls `scrollTo` and listens on the window. `ChangeCard`, `ReasonList`
and `RevisionForm` are in the tool; the buttons, the forms, the icons and `ReviewGroup` are already shared.

## Goals / Non-Goals

**Goals:** the playground shows what the tool does, from the same code; the tool does not change for its users.

**Non-Goals:** every feature of the tool in the playground.

## Decisions

- **D1 The same order as the tool:** reasons, text, cards. The other choice, reasons on the right as now, would put the cards
  between the text and the reasons, and people who go from the playground to the tool would have to look again.
- **D2 The script finds the element that scrolls.** The placing moves to `review.js`. It looks for the nearest element around
  the text that scrolls, and else takes the page. In the playground that differs with the width: an element around the text
  and the cards, or the page when there is no room for three columns. The caller only says what covers the top of the window.
  Letting the whole playground scroll would be simpler, but the header, the tabs and the scenarios would then go out of view,
  and the other tabs would behave differently.
- **D3 It can stop.** The playground leaves the tab without loading another page, so the function returns something that
  removes its observers and listeners. The tool never needed that.
- **D4 `app.js` keeps what is the tool's:** light and dark, and the height of the bar.
- **D5 Asking for a revision is an option of the card and the list,** off in the playground. A request that nobody answers
  would look broken. "Next round" shows the later steps there.
- **D6 `ReviewPanel` goes away.** Two layouts of the same review would have to be kept equal in rules and words.
- **D7 No cards where there are no changes to choose:** Result, Input, C# and Stored use the width of the margin. The reasons
  stay, and a click on one goes to Changes, as it goes to In place in the tool.
- **D8 Styles.** Those of the card, the list and the margin move to `review.css`. They use the variables that the site and the
  tool both have; the playground defines the few that the site lacks.
- **D9 The tool first.** The move is done and checked with the tool before the playground uses it, so that a failure shows
  which of the two steps caused it.
- **D10 The choice is shared too.** Which change is chosen, going through a reason, and what happens to the choice when the
  review changes are rules, not layout. `ReviewChoice` has them, with tests of its own, and `ReviewMargin` draws the cards.

## Risks / Trade-offs

- [The playground has less room: the head is about 200 pixels high] → A third from the top is a third of the scrolling element,
  not of the window. On a phone the page scrolls as now, and the card is fixed at the bottom of the window.
- [Moving the script breaks the tool] → D9, and `tools/review-check` measures every card in all views and three widths.
- [Alt+Up and Alt+Down in an editor under Input move a line] → The script leaves keys alone that something else handled, and
  all of them when no cards are shown.
- [Styles of the site and of the card have the same class names, such as `.card`] → The names of the shared styles are limited
  to the review, and the check looks at the cards in the published playground.

## Measured

The first load of the playground went from 4.69 MB to 4.70 MB, both in 81 requests. The pictures of the tool's page were the
same, byte for byte, before and after the move; one of the six varied between runs of one build too. After that,
the icon of an item that needs attention moved beside its text, in the tool as well.

## Open Questions

None.
