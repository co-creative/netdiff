// Net.Code.DiffMatchPatch playground: keeps the address in step with the page and copies share links.
window.playground = {
  setQuery(query) {
    history.replaceState(null, "", location.pathname + query);
  },
  copy(text) {
    return navigator.clipboard.writeText(text);
  },
};
