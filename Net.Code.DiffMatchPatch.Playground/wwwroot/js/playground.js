// Net.Code.DiffMatchPatch playground: keeps the address in step with the page and copies share links.
window.playground = {
  setQuery(query) {
    history.replaceState(null, "", location.pathname + query);
  },
  // Scrolls to a change in the text or to its card (the Review tab).
  reveal(id) {
    const reduced = matchMedia("(prefers-reduced-motion: reduce)").matches;
    document.getElementById(id)?.scrollIntoView({ block: "nearest", behavior: reduced ? "auto" : "smooth" });
  },
  copy(text) {
    return navigator.clipboard.writeText(text);
  },
};
