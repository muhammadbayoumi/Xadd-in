// The quick look's page. It tells the window what happens in it, and shows what the window answers.
'use strict';
const $ = id => document.getElementById(id);
const host = window.chrome?.webview; // absent in an ordinary browser
const post = message => host?.postMessage(message);

// ---- The line of numbers
let ratio = devicePixelRatio;
function show() {
  if (devicePixelRatio !== ratio) {
    post({ t: 'ratio', from: ratio, to: devicePixelRatio });
    ratio = devicePixelRatio;
  }
  $('ratio').textContent = +ratio.toFixed(3);
  $('size').textContent = innerWidth + ' x ' + innerHeight;
}
// A change of ratio alone raises no resize event.
(function follow() {
  matchMedia(`(resolution: ${devicePixelRatio}dppx)`).addEventListener('change', () => { show(); follow(); }, { once: true });
})();
addEventListener('resize', show);
document.addEventListener('visibilitychange', () => post({ t: 'visible', value: document.visibilityState }));

function clicked(what, e) {
  $('last').textContent = what;
  $('cross').style.left = e.clientX + 'px';
  $('cross').style.top = e.clientY + 'px';
  $('cross').hidden = false;
  post({ t: 'click', what, x: e.clientX, y: e.clientY, ratio: devicePixelRatio });
}

// ---- The drawing: one transform on one group. A point of the sheet, in millimetres from its top left, is at k * mm + (x0, y0).
const SHEET = [0, 0, 841, 594], SECTION = [283, 180, 239, 128]; // left, top, width, height
const view = $('view'), paper = $('paper');
let k = 1, x0 = 0, y0 = 0, shown = SECTION, down = null;
function place() {
  paper.setAttribute('transform', `translate(${x0} ${y0}) scale(${k})`);
  $('cross').hidden = true; // it marks a click on what was there before
}
function fit(part) {
  const [left, top, width, height] = shown = part, w = view.clientWidth, h = view.clientHeight;
  k = 0.96 * Math.min(w / width, h / height);
  x0 = w / 2 - k * (left + width / 2);
  y0 = h / 2 - k * (top + height / 2);
  place();
}
new ResizeObserver(() => { if (shown) fit(shown); }).observe(view);

view.addEventListener('wheel', e => {
  e.preventDefault();
  const box = view.getBoundingClientRect(), x = e.clientX - box.left, y = e.clientY - box.top;
  const to = Math.min(60, Math.max(0.3, k * Math.exp(-e.deltaY * 0.0015)));
  // The point under the pointer stays there.
  x0 = x - (x - x0) * to / k;
  y0 = y - (y - y0) * to / k;
  k = to;
  shown = null;
  place();
}, { passive: false });
view.addEventListener('pointerdown', e => {
  if (e.button) return;
  view.setPointerCapture(e.pointerId);
  down = { x: e.clientX, y: e.clientY, x0, y0, moved: false };
});
view.addEventListener('pointermove', e => {
  if (!down) return;
  const dx = e.clientX - down.x, dy = e.clientY - down.y;
  if (!down.moved && Math.hypot(dx, dy) < 4) return;
  down.moved = true;
  shown = null;
  x0 = down.x0 + dx;
  y0 = down.y0 + dy;
  place();
});
view.addEventListener('pointerup', e => {
  if (down && !down.moved) clicked(shapeAt(e.clientX, e.clientY), e);
  down = null;
});
view.addEventListener('pointercancel', () => { down = null; });

// A thin line is hard to hit, so lines and texts are looked for up to 4 pixels around, before the grey areas.
const AROUND = [[0, 0], [2, 0], [-2, 0], [0, 2], [0, -2], [4, 0], [-4, 0], [0, 4], [0, -4]];
function shapeAt(x, y) {
  const at = (dx, dy, kinds) => { const e = document.elementFromPoint(x + dx, y + dy); return e?.matches(kinds) ? e : null; };
  let shape = null;
  for (const [dx, dy] of AROUND) shape ??= at(dx, dy, '.line, .dot, .text');
  shape ??= at(0, 0, '.area');
  paper.querySelector('.on')?.classList.remove('on');
  if (!shape) return 'empty paper';
  shape.classList.add('on');
  if (shape.matches('.text')) return `text "${shape.textContent}"`;
  return `${shape.dataset.e ?? 'sheet'}, ${shape.dataset.r.replace('drawing.', '')}`;
}

// ---- The table: 5 rows of 4 cells, named as in Excel
const FILLED = { A1: 'TP1', B1: '13 H32', C1: '12,000', D1: 'خازوق', A2: 'TP2', B2: 'H16 @150', C2: '4,725', D2: 'كانة حلزونية' };
$('head').innerHTML = '<th></th>' + [...'ABCD'].map(c => `<th>${c}</th>`).join('');
$('rows').innerHTML = [1, 2, 3, 4, 5].map(r => `<tr><th>${r}</th>` + [...'ABCD'].map(c => `<td><input id="${c + r}" dir="auto" autocomplete="off" spellcheck="false"></td>`).join('') + '</tr>').join('');
for (const id in FILLED) $(id).value = FILLED[id];
$('rows').addEventListener('pointerdown', e => { if (e.target.id) clicked('cell ' + e.target.id, e); });
$('rows').addEventListener('input', e => post({ t: 'cell', id: e.target.id, text: e.target.value }));
$('rows').addEventListener('change', e => post({ t: 'typed', id: e.target.id, text: e.target.value }));
$('rows').addEventListener('keydown', e => {
  if (e.key === 'Enter' && !e.isComposing) $(e.target.id[0] + (+e.target.id[1] % 5 + 1)).focus();
});

// ---- The bottom edge
$('list').addEventListener('change', e => post({ t: 'list', value: e.target.value }));
$('whole').addEventListener('click', () => fit(shown === SHEET ? SECTION : SHEET));
$('again').addEventListener('click', () => post({ t: 'again' }));
$('old').addEventListener('click', () => post({ t: 'old' }));
// The browser's own small menu is left on the cells only, to see where it opens.
addEventListener('contextmenu', e => { if (!e.target.matches('td input')) e.preventDefault(); });

// ---- What the window says
function verdict(kind, text) {
  $('check').className = kind;
  $('check').textContent = text;
}
host?.addEventListener('message', e => {
  const m = e.data;
  if (m.t === 'window') {
    $('screen').textContent = m.screen + ' %';
    $('dpi').textContent = m.dpi;
    document.body.classList.toggle('old', m.old);
    $('old').hidden = m.old;
    verdict('', 'Checking');
    show();
  } else if (m.t === 'check') verdict(m.ok ? 'ok' : 'wrong', m.say);
  else if (m.t === 'cells') for (const id in m.cells) $(id).value = m.cells[id];
});

show();
post({ t: 'ready', w: innerWidth, h: innerHeight, ratio });
