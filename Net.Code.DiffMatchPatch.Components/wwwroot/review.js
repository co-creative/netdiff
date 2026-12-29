// Scrolls to a change in the text ("piece-c1") or to its card ("card-c1").
export function reveal(id) {
  const element = document.getElementById(id);
  if (!element) return;
  const reduced = matchMedia("(prefers-reduced-motion: reduce)").matches;
  element.scrollIntoView({ block: "center", behavior: reduced ? "auto" : "smooth" });
}
