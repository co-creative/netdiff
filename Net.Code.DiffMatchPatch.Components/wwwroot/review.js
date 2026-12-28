// Scrolls to a change in the text ("piece-c1") or to its card ("card-c1"), and moves the keyboard focus there when asked.
export function reveal(id, focus) {
  const element = document.getElementById(id);
  if (!element) return;
  const reduced = matchMedia("(prefers-reduced-motion: reduce)").matches;
  if (focus) element.focus({ preventScroll: true });
  element.scrollIntoView({ block: "nearest", behavior: reduced ? "auto" : "smooth" });
}
