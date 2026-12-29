// The review page of netdiff: light or dark as the system is, and the height of its bar. The cards beside their changes and
// the keyboard are in review.js (Net.Code.DiffMatchPatch.Components).
(() => {
  const dark = matchMedia("(prefers-color-scheme: dark)");
  const theme = () => { document.documentElement.dataset.theme = dark.matches ? "dark" : "light"; };
  theme();
  dark.addEventListener("change", theme);

  const height = new ResizeObserver(([bar]) => document.documentElement.style.setProperty("--top", bar.target.offsetHeight + "px"));
  // The bar comes when the page is connected.
  const waiting = new MutationObserver(() => {
    const bar = document.querySelector(".top");
    if (!bar) return;
    waiting.disconnect();
    height.observe(bar);
  });
  waiting.observe(document, { childList: true, subtree: true });
})();
