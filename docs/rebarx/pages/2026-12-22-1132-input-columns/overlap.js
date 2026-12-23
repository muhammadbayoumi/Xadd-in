// The layout check, inlined into the page by build.py and run once the page, its fonts and its pictures have loaded.
// The skill's check measures the labels of drawn SVGs; this page has no SVG, its drawings are the product's own
// captures. So it measures what can go wrong with those: a picture that runs past its frame, a caption that overlaps
// its picture, a picture that never loaded, and a page wider than the window. It reports as text, in #layout-check
// (shown only when there is something to report) and on the console; a session reads it through the browser's
// JavaScript tool: `checkLayout()` runs the pass again and returns it.
function checkLayout() {
  const found = [];
  const figures = [...document.querySelectorAll("main figure")];
  figures.forEach((fig, n) => {
    const img = fig.querySelector("img");
    const name = (img && img.getAttribute("alt")) || `figure ${n + 1}`;
    const edge = fig.getBoundingClientRect();
    if (!img || !img.complete || img.naturalWidth === 0) { found.push(`${name}: the picture did not load`); return; }
    const box = img.getBoundingClientRect();
    if (box.left < edge.left - 0.5 || box.right > edge.right + 0.5) found.push(`${name}: the picture runs past its frame`);
    const cap = fig.querySelector("figcaption");
    if (cap) {
      const c = cap.getBoundingClientRect();
      if (Math.min(c.bottom, box.bottom) - Math.max(c.top, box.top) > 1) found.push(`${name}: the caption overlaps the picture`);
    }
  });
  const wide = document.documentElement.scrollWidth - document.documentElement.clientWidth;
  if (wide > 1) found.push(`the page is ${wide} px wider than the window`);
  if (!figures.length) found.push("no picture on the page to check");
  const counted = `${figures.length} picture${figures.length === 1 ? "" : "s"}`;
  const report = found.length
    ? `layout: ${found.length} to fix in ${counted}\n${found.join("\n")}`
    : `layout: clean, nothing overlaps in ${counted}`;
  const out = document.getElementById("layout-check");
  if (out) {
    out.textContent = report;
    out.hidden = found.length === 0;
  }
  document.documentElement.dataset.layout = found.length ? "to-fix" : "clean";
  (found.length ? console.warn : console.info)(report);
  return report;
}

window.addEventListener("load", () => {
  (document.fonts ? document.fonts.ready : Promise.resolve()).then(checkLayout);
});
