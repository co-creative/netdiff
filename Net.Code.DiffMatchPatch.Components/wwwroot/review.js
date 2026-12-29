// The review: the cards beside their changes, the way to a change, and the keyboard. The page has the text in ".document",
// the cards in ".margin" and the reasons in ".reasons".

// Starts it. "page" gets "Move" for Alt+Down and Alt+Up; "bar" selects what covers the top of the window.
export function start(page, bar) {
  const stopped = new AbortController(), signal = stopped.signal;
  const reduced = matchMedia("(prefers-reduced-motion: reduce)");
  // Without a margin, the chosen card is at the bottom of the window (the same width as in review.css).
  const phone = matchMedia("(max-width: 700px)");

  const gap = 8;
  let pad = 0, moving = 0;
  const pieceOf = id => document.getElementById("piece-" + id);
  // The part of the page that scrolls: an element around the text, or the page itself. It can change with the width.
  const scrollerOf = element => {
    for (let e = element?.parentElement; e && e !== document.body; e = e.parentElement) {
      if (/auto|scroll/.test(getComputedStyle(e).overflowY) && e.scrollHeight > e.clientHeight) return e;
    }
    return document.scrollingElement;
  };
  const topOf = element => (element.getClientRects()[0] ?? element.getBoundingClientRect()).top;

  // Puts the chosen card at the height of its change, and every other as near to its own as the cards between them
  // allow. All places are read before any is set.
  function place() {
    const margin = document.querySelector(".margin");
    if (!document.querySelector(".document")) return;
    if (!margin || phone.matches) {
      makeRoom(0);
      return;
    }
    const cards = [...margin.children].map(card => ({ card, piece: pieceOf(card.dataset.change) })).filter(({ piece }) => piece);
    if (cards.length === 0) {
      makeRoom(0);
      return;
    }
    const start = margin.getBoundingClientRect().top;
    const wanted = cards.map(({ piece }) => topOf(piece) - start - 9);
    const heights = cards.map(({ card }) => card.offsetHeight + gap);
    const chosen = Math.max(0, cards.findIndex(({ card }) => card.classList.contains("on")));
    const tops = [];
    tops[chosen] = wanted[chosen];
    for (let i = chosen + 1; i < cards.length; i++) tops[i] = Math.max(wanted[i], tops[i - 1] + heights[i - 1]);
    for (let i = chosen - 1; i >= 0; i--) tops[i] = Math.min(wanted[i], tops[i + 1] - heights[i]);
    cards.forEach(({ card }, i) => { card.style.top = tops[i] + "px"; });
    margin.style.minHeight = tops.at(-1) + heights.at(-1) + "px";
    makeRoom(Math.max(0, -tops[0]));
  }

  // Cards that do not fit above the first lines get room there. The text stays where it is on the screen: the page
  // scrolls by the same distance, and gives room back only as far as it can, and not while it scrolls to a change: that
  // would stop there.
  function makeRoom(needed) {
    if (moving && needed <= pad) return;
    const text = document.querySelector(".document");
    if (needed === 0 && pad === 0) return;
    const scroller = scrollerOf(text);
    const next = Math.ceil(Math.max(needed, pad - scroller.scrollTop));
    if (next === pad && document.querySelector(".margin")?.style.marginTop === text.style.marginTop) return;
    const before = text.getBoundingClientRect().top;
    pad = next;
    for (const column of document.querySelectorAll(".document, .margin")) column.style.marginTop = pad + "px";
    scrollerOf(text).scrollBy({ top: text.getBoundingClientRect().top - before, behavior: "instant" });
  }

  // The part of the window where the text can be seen.
  function visible(scroller) {
    const box = scroller === document.scrollingElement ? { top: 0, bottom: innerHeight } : scroller.getBoundingClientRect();
    const card = phone.matches ? document.querySelector(".card.on") : null;
    const top = Math.max(box.top, document.querySelector(bar)?.getBoundingClientRect().bottom ?? 0);
    return { top, height: Math.min(box.bottom, card ? card.getBoundingClientRect().top : innerHeight) - top };
  }

  // Shows a change: a third from the top when asked to scroll, else only when it is not well in view.
  function show(id, scroll, focus) {
    place();
    const piece = pieceOf(id), card = document.getElementById("card-" + id);
    if (focus === "change") piece?.focus({ preventScroll: true });
    if (focus === "card") card?.focus({ preventScroll: true });
    const reasons = document.querySelector(".reasons"), reason = reasons?.querySelector(".reason.on");
    if (reason && reasons.scrollHeight > reasons.clientHeight) {
      const list = reasons.getBoundingClientRect(), box = reason.getBoundingClientRect();
      if (box.bottom > list.bottom) reasons.scrollTop += Math.min(box.bottom - list.bottom, box.top - list.top);
      if (box.top < list.top) reasons.scrollTop -= list.top - box.top;
    }
    if (!piece) return;
    const scroller = scrollerOf(document.querySelector(".document")), top = topOf(piece), window = visible(scroller);
    if (scroll || top < window.top + window.height / 8 || top > window.top + window.height * 0.75) {
      // The room above the text is for cards: do not go there for a change.
      const target = Math.max(pad, Math.min(scroller.scrollTop + top - window.top - window.height / 3, scroller.scrollHeight - scroller.clientHeight));
      if (Math.abs(target - scroller.scrollTop) < 1) return;
      if (!reduced.matches) {
        clearTimeout(moving);
        moving = setTimeout(arrived, 2000);
      }
      scroller.scrollTo({ top: target, behavior: reduced.matches ? "instant" : "smooth" });
    }
  }

  function arrived() {
    if (!moving) return;
    clearTimeout(moving);
    moving = 0;
    place();
  }
  // It does not bubble from an element, but it can be caught on its way there.
  document.addEventListener("scrollend", arrived, { capture: true, signal });

  // After a decision, the button that had the focus is gone: stay in the card.
  function keep(id) {
    if (!document.activeElement || document.activeElement === document.body) document.getElementById("card-" + id)?.focus({ preventScroll: true });
  }

  addEventListener("keydown", event => {
    if (event.defaultPrevented || event.ctrlKey || event.shiftKey || event.metaKey) return;
    if (event.key === "Escape" && !event.altKey) {
      const card = event.target.closest?.(".card");
      if (card) pieceOf(card.dataset.change)?.focus({ preventScroll: true });
      return;
    }
    const step = event.key === "ArrowDown" ? 1 : event.key === "ArrowUp" ? -1 : 0;
    // Without cards there is nothing to go through: the keys are for what has the focus, such as an editor.
    if (!event.altKey || step === 0 || !document.querySelector(".margin")) return;
    event.preventDefault();
    page.invokeMethodAsync("Move", step);
  }, { signal });

  // The cards follow every change of the page: another version or choice, and another height of the text or a card.
  const sizes = new ResizeObserver(place);
  let watched = [];
  function changed() {
    const now = [document.querySelector(bar), document.querySelector(".document"), document.querySelector(".card.on")].filter(Boolean);
    if (now.length !== watched.length || now.some((element, i) => element !== watched[i])) {
      sizes.disconnect();
      now.forEach(element => sizes.observe(element));
      watched = now;
    }
    place();
  }

  const changes = new MutationObserver(changed);
  changes.observe(document.body, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ["class", "open"] });
  changed();

  function stop() {
    stopped.abort();
    changes.disconnect();
    sizes.disconnect();
    clearTimeout(moving);
  }

  return { show, keep, stop };
}
