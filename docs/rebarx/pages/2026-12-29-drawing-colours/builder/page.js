// Draws the pane's own SVGs in each option's variables. fit and keepSize are the window's (fixed.ts, put in above by build.py).
const $ = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; };
const NS = 'http://www.w3.org/2000/svg';
const source = name => new DOMParser().parseFromString(document.getElementById('svg-' + name).textContent, 'image/svg+xml').documentElement;
const cache = new Map();
const copyOf = name => { if (!cache.has(name)) cache.set(name, source(name)); return document.importNode(cache.get(name), true); };

function colours(box, look, option, sheet) {
  const roles = DATA.looks[look].options[option];
  for (const [role, [value]] of Object.entries(roles)) box.style.setProperty('--drawing-' + role, value);
  box.dataset.option = option;
}

// One drawing. kind: fit (as the pane fits it), top (its first three metres), section.
function drawing(name, kind, look, option, width, height) {
  const box = $('div', 'drawing');
  colours(box, look, option);
  box.style.width = width + 'px';
  box.style.height = height + 'px';
  const [pile, part] = name.split('.'), facts = DATA.facts[pile];
  const svg = copyOf(name);
  box.append(svg);
  // The concrete's area is a role of its own; the window fills it with the outline's role today (#1273).
  for (const p of svg.querySelectorAll('path[fill^="var(--drawing-concrete,"]')) p.setAttribute('fill', 'var(--drawing-concrete-area)');
  if (part === 'elevation') {
    const zone = facts.spiral[0], band = document.createElementNS(NS, 'path');
    const y = m => facts.top + facts.perMetre * m / 1000;
    band.setAttribute('d', `M${facts.left} ${y(zone.from)}H${facts.right}V${y(zone.to)}H${facts.left}Z`);
    band.setAttribute('class', 'band');
    band.setAttribute('fill', DATA.looks[look].band);
    band.setAttribute('fill-opacity', DATA.band);
    // Over the spiral and a lap, under the rings and the main bars.
    const next = svg.querySelector('path[stroke^="var(--drawing-ring"], path[stroke^="var(--drawing-bar"]');
    next.before(band);
  }
  const paper = DOMRect.fromRect(svg.viewBox.baseVal), fixed = fixedIn(svg);
  let place = fit(paper, fixed.flatMap(f => f.words ?? []), width, height, Number(svg.dataset.most));
  if (kind === 'top') {
    const deep = 3 * facts.perMetre, across = facts.right - facts.left;
    const scale = Math.min((height - 50) / deep, (width - 60) / across);
    place = { scale, x: (facts.left + facts.right) / 2, y: facts.top + height / 2 / scale - 34 / scale };
  }
  const w = width / place.scale, h = height / place.scale;
  svg.setAttribute('viewBox', `${place.x - w / 2} ${place.y - h / 2} ${w} ${h}`);
  svg.setAttribute('width', width);
  svg.setAttribute('height', height);
  keepSize(fixed, place.scale);
  box.dataset.scale = place.scale;
  // An enlargement cuts the drawing at its frame: a name that would be cut is not shown.
  if (kind === 'top') for (const f of fixed) {
    const x = (f.x - place.x) * place.scale + width / 2, y = (f.y - place.y) * place.scale + height / 2;
    if (f.words && (x + f.words.left < 0 || x + f.words.right > width || y + f.words.top < 0 || y + f.words.bottom > height)) f.group.remove();
  }
  return box;
}

// Sheet 2 on the page Drawing: white paper, its texts black, its bars in the look's own drawing colours (body.css, .sheet).
function sheet(pile, look, option, view, width, height) {
  const box = $('div', 'drawing sheet');
  colours(box, look, option);
  for (const role of ['ink', 'annotation', 'structure', 'section-cut']) box.style.setProperty('--drawing-' + role, '#000000');
  box.style.setProperty('--drawing-paper', '#ffffff');
  box.style.width = width + 'px';
  box.style.height = height + 'px';
  const svg = copyOf(pile + '.sheet2');
  svg.setAttribute('viewBox', view);
  svg.setAttribute('width', width);
  svg.setAttribute('height', height);
  box.append(svg);
  return box;
}

const OPTIONS = ['today', 'A', 'B', 'C'];
const head = (option, look) => { const h = $('div', 'head'); h.append($('b', '', DATA.looks[look].titles[option][0]), $('span', '', DATA.looks[look].titles[option][1])); return h; };

function row(name, kind, look, height, options = OPTIONS, heads = true) {
  const r = $('div', 'row');
  for (const option of options) {
    const c = $('div', 'cell');
    if (heads) c.append(head(option, look));
    c.append(drawing(name, kind, look, option, DATA.width, height));
    r.append(c);
  }
  return r;
}

const caption = text => $('p', 'caption', text);

function board(look, title, parts) {
  const b = $('section', 'board');
  paint(b, look);
  b.append($('h2', '', title), ...parts);
  return b;
}

function paint(e, look) {
  const l = DATA.looks[look];
  for (const [name, value] of Object.entries(l.page)) e.style.setProperty(name, value);
}

const fitHeight = pile => DATA.facts[pile].height;
const boards = {
  look: look => board(look, `${DATA.names[look]}: four sections, spiral at 100 and 150 mm`, [
    caption('As the side pane fits it at 1100 × 640. The band is the selected zone, Spiral 1, 0 to 3 m.'), row('dense.elevation', 'fit', look, fitHeight('dense')),
    caption('Section A'), row('dense.section-A', 'section', look, 200, OPTIONS, false)]),
  close: look => board(look, `${DATA.names[look]}: the first three metres, enlarged`, [
    caption('Spiral at 100 mm, 12 main bars, the band over the selected zone.'), row('dense.elevation', 'top', look, 380)]),
  small: look => board(look, `${DATA.names[look]}: Tower A, P1`, [
    caption('18 m, spiral at 100 and 150 mm, a lap from 9.5 to 11 m.'), row('small.elevation', 'fit', look, fitHeight('small')),
    caption('Section C, at the lap'), row('small.section-C', 'section', look, 200, OPTIONS, false)]),
  sizes: look => board(look, `${DATA.names[look]}: bundled bars, and bars of two and four sizes`, [
    caption('Bundled H32 bars in pairs, spiral H16 at 150 mm (case 16)'), row('bundled.elevation', 'fit', look, fitHeight('bundled')),
    caption('Two sizes: pairs of H32, then pairs of H25 (case 21). Under it, section D, in the H25 pairs.'), row('two-sizes.elevation', 'fit', look, fitHeight('two-sizes'), OPTIONS, false),
    row('two-sizes.section-D', 'section', look, 200, OPTIONS, false),
    caption('Four sizes: H32, H25, H20 and H16 down the pile (made for this study). Under it, section B: H32 beside H25 in a lap.'), row('four-sizes.elevation', 'fit', look, fitHeight('four-sizes'), OPTIONS, false),
    row('four-sizes.section-B', 'section', look, 200, OPTIONS, false)]),
  sheet: look => {
    const b = board(look, `${DATA.names[look]}: Sheet 2 on the page Drawing`, [caption('Case 11 in ' + DATA.names[look] + '. The sheet stays white in a dark look. Printed, every line is black: PDF, DWG and DXF do not change.')]);
    const r = $('div', 'row');
    for (const [option, from, words] of DATA.sheetShows) {
      const c = $('div', 'cell'), h = $('div', 'head');
      h.append($('b', '', words[0]), $('span', '', words[1]));
      c.append(h, option === 'print' ? printed() : sheet('dense', from === 'own' ? look : from, option, DATA.sheetView, DATA.width, 420));
      r.append(c);
    }
    b.append(r);
    return b;
  },
};

function printed() {
  const box = sheet('dense', 'clay.light', 'today', DATA.sheetView, DATA.width, 420);
  for (const [name, value] of Object.entries(DATA.print)) box.style.setProperty(name, value);
  box.style.setProperty('--drawing-concrete-area', '#000000');
  return box;
}

// The sheet is shown in part: a name that its frame would cut is not shown.
function trim() {
  for (const box of document.querySelectorAll('.drawing.sheet')) {
    const edge = box.getBoundingClientRect();
    for (const t of box.querySelectorAll('text')) {
      const r = t.getBoundingClientRect();
      if (r.left < edge.left || r.right > edge.right || r.top < edge.top || r.bottom > edge.bottom) t.remove();
    }
  }
}

// Every label against every other and against its drawing's edge, in screen pixels, and every head and cell against its box.
function checkLayout() {
  const faults = [];
  let drawings = 0, labels = 0;
  for (const box of document.querySelectorAll('.drawing')) {
    drawings++;
    const edge = box.getBoundingClientRect();
    const words = [...box.querySelectorAll('text')].filter(t => t.getClientRects().length && getComputedStyle(t.parentElement).display !== 'none').map(t => {
      const r = t.getBoundingClientRect(), size = r.height;      // A line's box holds room over and under its letters.
      return { text: t.textContent, left: r.left, right: r.right, top: r.top + size * .2, bottom: r.bottom - size * .2 };
    });
    labels += words.length;
    words.forEach((a, i) => {
      if (a.left < edge.left - .5 || a.right > edge.right + .5 || a.top < edge.top - .5 || a.bottom > edge.bottom + .5) faults.push(`cut: ${a.text}`);
      for (const b of words.slice(i + 1))
        if (a.left < b.right - .5 && b.left < a.right - .5 && a.top < b.bottom - .5 && b.top < a.bottom - .5) faults.push(`overlap: ${a.text} / ${b.text}`);
    });
  }
  for (const e of document.querySelectorAll('.head b, .head span, .caption, h1, h2, h3, td, th, .chip')) {
    if (e.scrollWidth > e.clientWidth + 1 && getComputedStyle(e).display !== 'inline') faults.push(`cut words: ${e.textContent.slice(0, 40)}`);
  }
  return { drawings, labels, faults: [...new Set(faults)] };
}
window.checkLayout = checkLayout;

function show(look) {
  paint(document.documentElement, look);
  document.documentElement.style.colorScheme = look.endsWith('dark') ? 'dark' : 'light';
  for (const b of document.querySelectorAll('[data-look]')) b.setAttribute('aria-pressed', b.dataset.look === look);
  for (const place of document.querySelectorAll('[data-board]')) place.replaceChildren(...[...boards[place.dataset.board](place.dataset.board === 'sheet' ? look.replace('light', 'dark') : look).children].slice(1));
  trim();
  for (const t of document.querySelectorAll('[data-for]')) t.hidden = t.dataset.for !== look;
}

const asked = new URLSearchParams(location.search);
if (asked.get('board')) {
  document.body.className = 'only';
  const looks = asked.get('look').split(',');
  paint(document.documentElement, looks[0]);
  document.body.replaceChildren(...looks.map(l => boards[asked.get('board')](l)));
  trim();
} else {
  for (const b of document.querySelectorAll('[data-look]')) b.addEventListener('click', () => show(b.dataset.look));
  show('clay.light');
}
