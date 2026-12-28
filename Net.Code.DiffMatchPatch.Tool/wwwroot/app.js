// The review page: light or dark as the system is, and Alt+Up and Alt+Down to go through the changes.
(() => {
  const dark = matchMedia("(prefers-color-scheme: dark)");
  const theme = () => { document.documentElement.dataset.theme = dark.matches ? "dark" : "light"; };
  theme();
  dark.addEventListener("change", theme);
  let page;
  addEventListener("keydown", event => {
    if (!page || !event.altKey || event.ctrlKey || event.shiftKey || event.metaKey) return;
    const step = event.key === "ArrowDown" ? 1 : event.key === "ArrowUp" ? -1 : 0;
    if (step === 0) return;
    event.preventDefault();
    page.invokeMethodAsync("Move", step);
  });
  window.netdiff = { keys(reference) { page = reference; } };
})();
