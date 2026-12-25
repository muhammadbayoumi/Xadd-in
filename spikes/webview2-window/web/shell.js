// The shell. It knows a title, buttons, a side list, a page area and a host to talk to. It knows no product:
// a product is a module that exports { title, start(shell) }, and the host names the one to load.
const host = window.chrome?.webview;
const post = m => host?.postMessage(m);
const handlers = {};
const $ = id => document.getElementById(id);

export const shell = {
  post,
  on(type, fn) { handlers[type] = fn; },
  title(text) { document.title = text; $('title').textContent = text; },
  actions(list) {
    $('actions').replaceChildren(...list.map(a => {
      const b = document.createElement('button');
      b.textContent = a.text; b.dataset.test = a.id; b.onclick = a.run;
      if (a.primary) b.className = 'primary';
      return b;
    }));
    rects();
  },
  side(groups) {
    $('side').replaceChildren(...groups.flatMap(g => {
      const h = document.createElement('h2'); h.textContent = g.title;
      return [h, ...g.items.map(i => {
        const b = document.createElement('button');
        b.className = 'item'; b.dataset.test = i.id; b.onclick = i.run; b.textContent = i.text;
        b.setAttribute('aria-current', !!i.current);
        if (i.note) { const s = document.createElement('small'); s.textContent = i.note; b.append(s); }
        return b;
      })];
    }));
    rects();
  },
  content: $('content'),
  status(text) { $('status').textContent = text; },
  notice(text) { $('notice').hidden = !text; $('notice').textContent = text || ''; rects(); },
  rects,
};

// For the test only: where each named control is, and every key the page receives, so a driver outside can press real
// keys and compare. A product would not ship this.
let rectsQueued = false;
function rects() {
  if (rectsQueued) return;
  rectsQueued = true;
  requestAnimationFrame(() => {
    rectsQueued = false;
    const items = {};
    for (const e of document.querySelectorAll('[data-test]')) {
      const r = e.getBoundingClientRect();
      items[e.dataset.test] = [r.x, r.y, r.width, r.height].map(v => Math.round(v * devicePixelRatio));
    }
    post({ t: 'rects', items });
  });
}
addEventListener('resize', rects);
document.addEventListener('scroll', rects, true);
for (const type of ['keydown', 'keyup'])
  document.addEventListener(type, e => post({ t: 'key', type, key: e.key, code: e.code, alt: e.altKey, ctrl: e.ctrlKey, shift: e.shiftKey, repeat: e.repeat }), true);
addEventListener('focus', () => post({ t: 'focus', on: true }));
addEventListener('blur', () => post({ t: 'focus', on: false }));

host?.addEventListener('message', e => handlers[e.data.t]?.(e.data));

const name = new URLSearchParams(location.search).get('product');
if (/^[a-z]+$/.test(name || '')) {
  const { default: product } = await import(`./products/${name}.js`);
  shell.title(product.title);
  product.start(shell);
  post({ t: 'ready' });
}
