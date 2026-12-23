// The layout check, inlined by build.py and run once the page and its pictures have loaded: every picture loaded,
// no caption over its picture, no two figures over each other, and nothing that makes the page scroll sideways. It
// reports as text, in #layout-check (shown only when there is something to fix) and on the console; a session reads
// it through the browser's JavaScript tool, where checkLayout() runs the pass again and returns it.
function checkLayout() {
  const found = [];
  const pictures = [...document.querySelectorAll("img")];
  pictures.forEach((img) => {
    if (!(img.complete && img.naturalWidth > 0)) found.push(`not loaded: ${img.getAttribute("src")}`);
  });
  const figures = [...document.querySelectorAll("figure")].map((f) => ({ f, box: f.getBoundingClientRect() }));
  const over = (a, b) => Math.min(a.right, b.right) - Math.max(a.left, b.left) > 1 && Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top) > 1;
  figures.forEach(({ f }) => {
    const cap = f.querySelector("figcaption"), img = f.querySelector("img");
    if (cap && img && over(cap.getBoundingClientRect(), img.getBoundingClientRect())) found.push(`caption over its picture: ${cap.textContent.trim()}`);
  });
  figures.forEach((a, i) => figures.slice(i + 1).forEach((b) => {
    if (over(a.box, b.box)) found.push(`figures over each other: ${a.f.textContent.trim()} / ${b.f.textContent.trim()}`);
  }));
  const root = document.documentElement;
  if (root.scrollWidth > root.clientWidth + 1) found.push(`the page scrolls sideways: ${root.scrollWidth} > ${root.clientWidth}`);
  if (!pictures.length) found.push("no picture on the page to check");
  const report = found.length
    ? `layout: ${found.length} to fix in ${pictures.length} pictures\n${found.join("\n")}`
    : `layout: clean, ${pictures.length} pictures loaded, nothing overlaps, no sideways scroll`;
  const out = document.getElementById("layout-check");
  if (out) { out.textContent = report; out.hidden = found.length === 0; }
  root.dataset.layout = found.length ? "to-fix" : "clean";
  (found.length ? console.warn : console.info)(report);
  return report;
}

window.addEventListener("load", checkLayout);
