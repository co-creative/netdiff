// The review page: light or dark as the system is, the keyboard, and the cards beside their changes.
(() => {
  const dark = matchMedia("(prefers-color-scheme: dark)");
  const reduced = matchMedia("(prefers-reduced-motion: reduce)");
  // Without a margin, the chosen card is at the bottom of the window (the same width as in app.css).
  const phone = matchMedia("(max-width: 700px)");
  const theme = () => { document.documentElement.dataset.theme = dark.matches ? "dark" : "light"; };
  theme();
  dark.addEventListener("change", theme);

  const gap = 8;
  let page, pad = 0, moving = 0;
  const pieceOf = id => document.getElementById("piece-" + id);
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
    const next = Math.ceil(Math.max(needed, pad - scrollY));
    if (next === pad && document.querySelector(".margin")?.style.marginTop === text.style.marginTop) return;
    const before = text.getBoundingClientRect().top;
    pad = next;
    for (const column of document.querySelectorAll(".document, .margin")) column.style.marginTop = pad + "px";
    scrollBy({ top: text.getBoundingClientRect().top - before, behavior: "instant" });
  }

  // The part of the window where the text can be seen.
  function visible() {
    const top = document.querySelector(".top").getBoundingClientRect().bottom;
    const card = phone.matches ? document.querySelector(".card.on") : null;
    return { top, height: (card ? card.getBoundingClientRect().top : innerHeight) - top };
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
    const top = topOf(piece), window = visible();
    if (scroll || top < window.top + window.height / 8 || top > window.top + window.height * 0.75) {
      // The room above the text is for cards: do not go there for a change.
      const target = Math.max(pad, Math.min(scrollY + top - window.top - window.height / 3, document.documentElement.scrollHeight - innerHeight));
      if (Math.abs(target - scrollY) < 1) return;
      if (!reduced.matches) {
        clearTimeout(moving);
        moving = setTimeout(arrived, 2000);
      }
      scrollTo({ top: target, behavior: reduced.matches ? "instant" : "smooth" });
    }
  }

  function arrived() {
    if (!moving) return;
    clearTimeout(moving);
    moving = 0;
    place();
  }
  addEventListener("scrollend", arrived);

  // After a decision, the button that had the focus is gone: stay in the card.
  function keep(id) {
    if (!document.activeElement || document.activeElement === document.body) document.getElementById("card-" + id)?.focus({ preventScroll: true });
  }

  addEventListener("keydown", event => {
    if (event.ctrlKey || event.shiftKey || event.metaKey) return;
    if (event.key === "Escape" && !event.altKey) {
      const card = event.target.closest?.(".card");
      if (card) pieceOf(card.dataset.change)?.focus({ preventScroll: true });
      return;
    }
    const step = event.key === "ArrowDown" ? 1 : event.key === "ArrowUp" ? -1 : 0;
    if (!page || !event.altKey || step === 0) return;
    event.preventDefault();
    page.invokeMethodAsync("Move", step);
  });

  // The cards follow every change of the page: another version or choice, and another height of the text or a card.
  const sizes = new ResizeObserver(() => {
    const bar = document.querySelector(".top");
    if (bar) document.documentElement.style.setProperty("--top", bar.offsetHeight + "px");
    place();
  });
  let watched = [];
  function changed() {
    const now = [document.querySelector(".top"), document.querySelector(".document"), document.querySelector(".card.on")].filter(Boolean);
    if (now.length !== watched.length || now.some((element, i) => element !== watched[i])) {
      sizes.disconnect();
      now.forEach(element => sizes.observe(element));
      watched = now;
    }
    place();
  }

  window.netdiff = {
    start(reference) {
      page = reference;
      new MutationObserver(changed).observe(document.body, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ["class", "open"] });
      changed();
    },
    show,
    keep,
  };
})();
