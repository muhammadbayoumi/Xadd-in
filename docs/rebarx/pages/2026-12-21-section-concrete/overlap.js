// The layout check (mbi-ask's overlap pass, adapted): the drawings here are pictures the project's renderer made, not
// SVG text, so the pass checks each figure instead. A picture or a caption that runs past the edge of its figure, two
// figures that overlap, or a picture that did not load is reported, in #layout-check and on the console.
// `checkLayout()` runs the pass again and returns its report.
function checkLayout() {
  const found = [];
  const cells = [...document.querySelectorAll("figure.cell")];
  const inside = (b, e) => b.left >= e.left - 0.5 && b.right <= e.right + 0.5 && b.top >= e.top - 0.5 && b.bottom <= e.bottom + 0.5;
  cells.forEach((cell, n) => {
    const edge = cell.getBoundingClientRect();
    const name = `${cell.closest("section").id} / ${cell.querySelector(".mode").textContent}`;
    cell.querySelectorAll("img, p, figcaption").forEach((el) => {
      if (el.tagName === "IMG" && !(el.complete && el.naturalWidth > 0)) found.push(`${name}: ${el.getAttribute("src")} did not load`);
      if (!inside(el.getBoundingClientRect(), edge)) found.push(`${name}: ${el.tagName.toLowerCase()} runs past the edge of its figure`);
    });
    cells.slice(n + 1).forEach((other) => {
      const b = other.getBoundingClientRect();
      const across = Math.min(edge.right, b.right) - Math.max(edge.left, b.left);
      const down = Math.min(edge.bottom, b.bottom) - Math.max(edge.top, b.top);
      if (across > 1 && down > 1) found.push(`${name} overlaps ${other.closest("section").id} / ${other.querySelector(".mode").textContent}`);
    });
  });
  if (!cells.length) found.push("no figure on the page to check");
  const report = found.length ? `layout: ${found.length} to fix in ${cells.length} figures\n${found.join("\n")}` : `layout: clean, ${cells.length} figures`;
  const out = document.getElementById("layout-check");
  if (out) { out.textContent = report; out.hidden = found.length === 0; }
  document.documentElement.dataset.layout = found.length ? "to-fix" : "clean";
  (found.length ? console.warn : console.info)(report);
  return report;
}

window.addEventListener("load", () => {
  (document.fonts ? document.fonts.ready : Promise.resolve()).then(checkLayout);
});
