// The frame as one function of its state, so that a picture and the live window are the same code.
// Widths: the rules approved on oxygen#5 -7550606294 (600 x 400, the page's floor of 320, the pane down to 280 when the window
// narrows, the sidebar hidden at 700), and the two limits that study left open, from the owner's two pictures of 2026-12-26:
// dragged, the sidebar stops at 216 and at 420, and the side pane at 332.
const WIDTH = { side: 320, sideMin: 216, sideMax: 420, pane: 332, paneMin: 332, paneNarrow: 280, page: 320, hideSide: 700, activity: 1040 };

function shares(s) {
  const right = s.activity && s.w >= WIDTH.activity ? 'activity' : s.pane;
  let pane = right ? Math.max(WIDTH.paneMin, right !== 'activity' && s.paneW || WIDTH.pane) : 0;
  let side = Math.min(WIDTH.sideMax, Math.max(WIDTH.sideMin, s.sideW || WIDTH.side));
  // a pane dragged wide gives way first, then the sidebar narrows, then it hides, and last the pane goes down to 280
  const want = s.side && s.w > WIDTH.hideSide, room = s.w - WIDTH.page;
  const beside = want && room - (right ? WIDTH.paneMin : 0) >= WIDTH.sideMin;
  if (right) pane = Math.max(WIDTH.paneNarrow, Math.min(pane, room - (beside ? WIDTH.sideMin : 0)));
  if (beside) side = Math.min(side, room - pane);
  const fits = s.w > WIDTH.hideSide && room - (right ? WIDTH.paneMin : 0) >= WIDTH.sideMin;
  return { right, pane, side, beside: fits, sideShown: fits ? s.side : !!s.sideOver };
}

const esc = t => String(t).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
const icon = n => `<svg class="i" viewBox="0 0 24 24" aria-hidden="true">${ICONS[n]}</svg>`;
const ib = (id, ic, name, o = {}) => `<button class="ib" data-do="${id}" aria-label="${name}" data-tip="${name}${o.off ? '\nNot available yet' : ''}" ${o.key ? `data-key="${o.key}"` : ''} ${o.off ? 'aria-disabled="true"' : ''} ${o.on != null ? `aria-pressed="${!!o.on}"` : ''} ${o.menu ? `aria-haspopup="menu" aria-expanded="${!!o.open}"` : ''}>${icon(ic)}</button>`;
const cap = d => `<svg viewBox="0 0 10 10" aria-hidden="true">${d}</svg>`;

function rows(s) {
  const all = s.places === 'all';
  const top = [['new', 'plus', 'New', 0, 'Ctrl+N'], ['search', 'search', 'Search', 1], ['projects', 'archive', 'Projects', 0], ['artifacts', 'layers-2', 'Artifacts', 1], ['plugins', 'unplug', 'Plugins', 1], ['more', 'ellipsis', 'More', 1]].filter(r => all || !r[3]);
  const lead = top.map(([id, ic, t, off, key]) => `<button class="row" data-do="${id}" ${off ? 'aria-disabled="true" data-tip="' + t + '\nNot available yet"' : ''} ${key ? `data-tip="${t}" data-key="${key}"` : ''} ${s.page === id ? 'aria-current="page"' : ''}>${icon(ic)}<span class="cut">${t}</span></button>`).join('');
  const fold = (t, open, id) => `<button class="row" data-do="${id}" aria-expanded="${open}">${icon('rebarx')}<span class="cut">${t}</span>${icon(open ? 'chevron-down' : 'chevron-right').replace('"i"', '"i chev"')}</button>`;
  const leaf = (id, t, n) => `<button class="row lv2" data-do="page:${id}" ${s.page === id ? 'aria-current="page"' : ''}><span class="cut">${t}</span>${n ? `<span class="n">${n}</span>` : ''}</button>`;
  const tree = s.page === 'start' ? '' : `<div class="gap"></div>${fold('Bridge piers', false, 'none')}${fold('Ramp', false, 'none')}${fold('Tower A', !s.shut, 'fold')}` + (s.shut ? '' :
    `<button class="row lv1" data-do="none" aria-expanded="true"><span class="cut">Piles</span>${icon('chevron-down').replace('"i"', '"i chev"')}</button><div class="group">Input</div>${leaf('types', 'Pile types', 3)}${leaf('cage', 'Cage')}${leaf('piles', 'Piles', 10)}${leaf('caps', 'Pile caps', 1)}<div class="group">Output</div>${leaf('schedule', 'Bar schedule', DATA.bars.length)}<div class="gap"></div>${leaf('settings', 'Settings')}`);
  return `<nav aria-label="Pages">${lead}${tree}</nav><button class="foot" data-do="menu:account" aria-haspopup="menu" aria-expanded="${s.menu === 'account'}"><span class="avatar">S</span><span class="cut">Sample user <span class="muted">· Premium</span></span><span class="grow"></span>${icon('chevron-down')}</button>`;
}

const TITLES = { types: 'Pile types', schedule: 'Bar schedule', projects: 'Projects', start: 'Projects', cage: 'Cage', piles: 'Piles', caps: 'Pile caps', settings: 'Settings' };
const fmt = (n, d = 0) => n == null ? '' : n.toFixed(d);

function table(s) {
  if (s.page === 'schedule') {
    const h = ['Bar mark', 'Type and size', 'No. of members', 'No. in each', 'Total no.', 'Length (mm)', 'Shape code', 'Mass (kg)'];
    return `<div class="grid"><table><thead><tr>${h.map((t, i) => `<th scope="col" class="${i < 2 ? 't' : ''}">${t}</th>`).join('')}</tr></thead><tbody>${DATA.bars.map(b => `<tr>${b.map((v, i) => `<td class="${i < 2 ? 't' : ''}">${i === 7 ? fmt(v, 1) : v}</td>`).join('')}</tr>`).join('')}</tbody></table></div>`;
  }
  const h = ['Type', 'Diameter (mm)', 'Cover (mm)', 'Cage length (mm)', 'Pile count', 'Mass per pile (kg)', 'Mass (kg)'];
  return `<div class="kinds"><span>Typed</span><span class="muted">·</span><em>Inherited ↓</em><span class="muted">·</span><em>Derived</em><button class="btn add" data-do="none">${icon('plus')}Add pile type</button></div>
  <div class="grid"><table><thead><tr>${h.map((t, i) => `<th scope="col" class="${i ? '' : 't'}">${t}</th>`).join('')}</tr></thead><tbody>${DATA.types.map(t => `<tr class="${t.mark === s.type ? 'now' : ''}" data-do="type:${t.mark}"><td class="t">${t.mark}</td><td>${t.diameter}</td><td><em>${t.cover} ↓</em></td><td>${t.cage}</td><td><em>${t.piles}</em></td><td><em>${fmt(t.each, 1)}</em></td><td><em>${fmt(t.mass, 1)}</em></td></tr>`).join('')}<tr><td class="t muted" colspan="7">* New pile type</td></tr></tbody></table></div>`;
}

function body(s) {
  if (s.page === 'start') return `<div class="empty"><h2>Start or open a project</h2><p>Each project is saved as one .xlsx file. Anything else you add to that file is not kept.</p><div><button class="btn" data-do="none">Open ${icon('chevron-down')}</button><button class="btn main" data-do="none">New project</button></div></div>`;
  if (s.loading) return `<div class="grid" role="status" aria-label="Loading"><div class="bones">${'<i></i>'.repeat(6)}</div></div>`;
  const b = s.banner === 'stop' ? `<div class="banner stop" role="alert">${icon('circle-x')}<p>Tower A.xlsx is open in Excel, so it cannot be saved. Close it in Excel, then save again.</p><button class="btn" data-do="none">Save again</button></div>`
    : s.banner === 'warn' ? `<div class="banner warn" role="status">${icon('triangle-alert')}<p>The bar schedule does not hold your last changes.</p><button class="btn" data-do="none">Calculate</button></div>` : '';
  return b + (s.page === 'types' || s.page === 'schedule' ? table(s) : `<div class="empty"><p>This page is drawn with its own task.</p></div>`);
}

function pane(s, sh) {
  const edge = `<div class="edge" role="separator" tabindex="0" aria-orientation="vertical" aria-label="Side pane width" aria-valuemin="${WIDTH.paneMin}" aria-valuenow="${sh.pane}" data-edge="pane"></div>`;
  if (sh.right === 'activity') return `<aside class="pane" aria-label="Activity">${edge}<div class="tabs"><h2 style="padding-left:4px">Activity</h2></div>
    <div class="run"><div><span class="cut">Export PDF · P1 - Sheet 2</span><span class="grow"></span>${ib('none', 'external-link', 'Open the file')}</div><span class="muted">Done</span></div></aside>`;
  const tab = (id, t) => `<button class="tab" role="tab" aria-selected="${s.pane === id}" data-do="tab:${id}">${t}</button>`;
  const inside = s.pane === 'issues' ? `<div class="empty"><p>No issues.</p><div><button class="btn" data-do="none">Check again</button></div></div>`
    : `<div class="tools"><div class="seg" role="radiogroup" aria-label="Pile type">${DATA.types.map(t => `<button role="radio" aria-checked="${t.mark === s.type}" data-do="type:${t.mark}">${t.mark}</button>`).join('')}</div><span class="grow"></span><button class="tb" data-do="fit">Fit</button></div><div class="draw" data-type="${s.type}" tabindex="0" role="img" aria-label="Elevation of pile type ${s.type}"></div>`;
  return `<aside class="pane" aria-label="Side pane">${edge}<div class="tabs" role="tablist">${tab('drawing', 'Drawing')}${tab('issues', 'Issues')}<span class="grow"></span>${s.places === 'all' ? ib('menu:add', 'plus', 'Open a tab', { menu: 1, open: s.menu === 'add' }) : ''}${ib('menu:move', 'maximize-2', 'Move', { menu: 1, open: s.menu === 'move' })}</div>${inside}</aside>`;
}

// [icon, words, shortcut, flags]: o inactive, r red, c checked, d what it does. A string is a line of words; 0 is a divider.
function menu(s) {
  const all = s.places === 'all', off = r => all ? [r] : [];
  const M = {
    account: ['Sample user · Premium', ['settings', 'Settings', 'Ctrl+,', { d: 'dialog:settings' }], ['globe', 'Language'], ['circle-help', 'Help'], ['message-circle', 'Send feedback'], 0, ['log-out', 'Log out']],
    title: [...(s.w < 1000 ? [['external-link', 'Open in Excel']] : []), ...(s.w < 760 ? [['arrow-down-to-line', 'Save', 'Ctrl+S']] : []), ['copy', 'Save as…'], ['rotate-cw', 'Recognize again'], ...off(['pin', 'Pin', '', { o: 1 }]), ...off(['pencil', 'Rename', '', { o: 1 }]), 0, ['x', 'Close project', '', { d: 'dialog:close' }]],
    export: [['', 'Export PDF'], ['', 'Export CAD']],
    add: [['check', 'Drawing'], ['', 'Issues'], 0, ['diff', 'Changes', '', { o: 1 }], ['globe', 'Browser', '', { o: 1 }], ['folder', 'Files', '', { o: 1 }], ['terminal', 'Terminal', '', { o: 1 }]],
    move: ['Move to', [s.left ? 'check' : '', 'Left', '', { d: 'move:left' }], [s.left ? '' : 'check', 'Right', '', { d: 'move:right' }], ...off(['', 'New window', '', { o: 1 }])],
    app: [['', 'File', '', { o: 1 }], ['', 'Edit', '', { o: 1 }], ['', 'View', '', { o: 1 }]],
  }[s.menu];
  if (!M) return '';
  return `<div class="menu" role="menu" data-for="menu:${s.menu}">${M.map(m => m === 0 ? '<hr>' : typeof m === 'string' ? `<div class="say">${m}</div>` : `<button role="menuitem" data-do="${(m[3] || {}).d || 'none'}" ${(m[3] || {}).o ? 'aria-disabled="true"' : ''}>${m[0] ? icon(m[0]) : s.menu === 'export' ? '' : '<span style="width:27px"></span>'}<span>${m[1]}</span>${m[2] ? `<kbd>${m[2]}</kbd>` : ''}</button>`).join('')}</div>`;
}

function dialog(s) {
  if (s.dialog === 'close') return `<div class="dim"><div class="card" role="alertdialog" aria-modal="true" aria-label="Save changes to Tower A?"><h2>Save changes to Tower A?</h2><p>Your changes are lost if you close it without saving.</p><div class="ends"><button class="btn quiet" data-do="dialog:">Cancel</button><button class="btn" data-do="dialog:">Don't save</button><button class="btn main" data-do="dialog:">Save</button></div></div></div>`;
  if (s.dialog !== 'settings') return '';
  const seg = (k, o) => `<div class="seg" role="radiogroup">${o.map(([v, t]) => `<button role="radio" aria-checked="${s[k] === v}" data-do="set:${k}:${v}">${t}</button>`).join('')}</div>`;
  const nav = [['palette', 'Appearance', 1], ['app-window', 'Window'], ['info', 'About']];
  if (s.places === 'all') nav.push(['user', 'Account', 0, 1], ['credit-card', 'Billing', 0, 1], ['bell', 'Notifications', 0, 1], ['shield', 'Privacy', 0, 1]);
  return `<div class="dim below"><div class="sheet" role="dialog" aria-modal="true" aria-label="Settings"><header><h2>Settings</h2>${ib('dialog:', 'x', 'Close', { key: 'Esc' })}</header><nav aria-label="Settings">${nav.map(([ic, t, on, off]) => `<button class="row" ${on ? 'aria-current="page"' : ''} ${off ? 'aria-disabled="true"' : ''} data-do="none">${icon(ic)}${t}</button>`).join('')}</nav><div class="cols">
    <div class="set"><span>Look<small>The colours of the window.</small></span>${seg('look', [['clay', 'Clay'], ['mint', 'Mint']])}</div>
    <div class="set"><span>Theme<small>The same as Office, until you choose.</small></span>${seg('theme', [['office', 'Same as Office'], ['light', 'Light'], ['dark', 'Dark']])}</div></div></div></div>`;
}

function frame(s) {
  const sh = shares(s), small = s.w < 760, start = s.page === 'start' || s.page === 'projects';
  const mode = s.theme === 'office' ? 'light' : s.theme, pack = PACKS[`${s.look}.${mode}`];
  const over = !sh.beside && sh.sideShown;
  const cls = [sh.beside && sh.sideShown ? '' : 'no-side', over ? 'over' : '', s.left ? 'left' : '', small ? 'small' : ''].join(' ');
  const name = start ? 'Projects' : small ? TITLES[s.page] : `Tower A / ${TITLES[s.page]}`;
  return `<div class="win ${cls}" data-look="${s.look}" data-mode="${mode}" data-head="${s.head}" data-tint="${s.tint}" style="color-scheme:${mode};width:${s.w}px;height:${s.h}px;--side-w:${sh.side}px;--pane-w:${sh.pane}px;${pack}">
  <div class="nav-head">${s.places === 'all' ? ib('menu:app', 'menu', 'Menu', { off: 1 }) : ''}${ib('side', 'panel-left', sh.sideShown ? 'Collapse navigation' : 'Expand navigation')}${ib('none', 'chevron-left', 'Back')}${ib('none', 'chevron-right', 'Forward', { off: 0 })}</div>
  <header class="page-head"><span class="title cut" ${small ? '' : 'style="min-width:60px"'}>${name}</span>${start ? '' : ib('menu:title', 'ellipsis', 'More for this page', { menu: 1, open: s.menu === 'title' })}<span class="drag"></span>
    ${start || s.w < 1000 ? '' : '<button class="tb" data-do="none">Open in Excel</button>'}${start || small ? '' : '<button class="tb" data-do="none" data-tip="Save" data-key="Ctrl+S">Save</button>'}
    ${start ? '' : `<div class="split"><button data-do="none">Export PDF</button><button data-do="menu:export" aria-label="Other exports" aria-haspopup="menu" aria-expanded="${s.menu === 'export'}">${icon('chevron-down')}</button></div>`}
    ${ib('activity', 'list', 'Activity', { on: s.activity })}${start ? '' : ib('pane', 'panel-right', 'Side pane', { on: !!s.pane && !s.activity })}
    <span class="caps"><button data-do="none" aria-label="Minimize">${cap('<path d="M0 5.5h10"/>')}</button><button data-do="none" aria-label="Maximize">${cap('<path d="M.5.5h9v9h-9z"/>')}</button><button data-do="none" aria-label="Close">${cap('<path d="M0 0l10 10M10 0L0 10"/>')}</button></span></header>
  ${sh.sideShown ? `<aside class="side" aria-label="Navigation">${rows(s)}${over ? '' : `<div class="edge" role="separator" tabindex="0" aria-orientation="vertical" aria-label="Navigation width" aria-valuemin="${WIDTH.sideMin}" aria-valuemax="${WIDTH.sideMax}" aria-valuenow="${sh.side}" data-edge="side"></div>`}</aside>${over ? '<div class="over-press" data-do="side"></div>' : ''}` : ''}
  <main class="page"><div class="body">${body(s)}</div><div class="status">${start ? '' : `<button data-do="none"><span class="warn" style="display:flex">${icon('triangle-alert')}</span>${small ? 'Tower A · ' : ''}Unsaved changes</button><button data-do="none">Calculate<span class="more" style="margin-left:-3px"> · inputs changed</span></button><button data-do="tab:issues"><span class="good" style="display:flex">${icon('circle-check')}</span><span class="more">No errors or warnings</span></button>`}</div></main>
  ${sh.right ? pane(s, sh) : ''}${menu(s)}${dialog(s)}</div>`;
}

// What needs the finished layout: the menu's place, the tooltip of a picture, and the drawing.
function finish(win, s, k = 1) {
  const at = win.getBoundingClientRect(), box = e => { const r = e.getBoundingClientRect(); return { l: (r.left - at.left) / k, t: (r.top - at.top) / k, r: (r.right - at.left) / k, b: (r.bottom - at.top) / k }; };
  const m = win.querySelector('.menu');
  if (m) {
    const b = box(win.querySelector(`[data-do="${m.dataset.for}"]`)), w = m.offsetWidth;
    if (s.menu === 'account') { m.style.width = Math.max(200, b.r - b.l - 16) + 'px'; m.style.left = b.l + 8 + 'px'; m.style.bottom = s.h - b.t + 4 + 'px'; }
    else { const l = s.menu === 'title' ? b.l : b.r - w; m.style.left = Math.max(8, Math.min(l, s.w - w - 8)) + 'px'; m.style.top = b.b + 4 + 'px'; }
  }
  if (s.tip) tip(win, win.querySelector(`[data-do="${s.tip}"]`), k);
  const d = win.querySelector('.draw'); if (d) draw(d, s);
}

function tip(win, e, k = 1) {
  win.querySelector('.tip')?.remove();
  if (!e?.dataset.tip) return;
  const t = document.createElement('div'); t.className = 'tip'; t.setAttribute('role', 'tooltip'); t.textContent = e.dataset.tip;
  if (e.dataset.key) { const x = document.createElement('span'); x.textContent = e.dataset.key; t.append(x); }
  win.append(t);
  const a = win.getBoundingClientRect(), b = e.getBoundingClientRect(), l = (b.left + b.width / 2 - a.left) / k - t.offsetWidth / 2, top = (b.bottom - a.top) / k + 6;
  t.style.left = Math.max(8, Math.min(l, a.width / k - t.offsetWidth - 8)) + 'px';
  t.style.top = (top + t.offsetHeight > a.height / k ? (b.top - a.top) / k - t.offsetHeight - 6 : top) + 'px';
}

// The elevation: the sheet's own SVG. Labels keep 11 px on the screen (today's way), or grow with the drawing (the sheet's way).
function draw(d, s) {
  if (d.dataset.now !== s.type) { d.innerHTML = DRAWINGS[s.type]; d.dataset.now = s.type; }
  const svg = d.firstElementChild, [x, y, w, h] = VIEW[s.type], W = d.clientWidth, H = d.clientHeight, z = s.zoom || 1, keep = s.labels === 'keep';
  const fit = Math.min((W - (keep ? 150 : 16)) / (keep ? 62 : w), (H - (keep ? 44 : 24)) / h), px = fit * z, [cx, cy] = z === 1 ? [keep ? 139 : x + w / 2, y + h / 2] : s.at;
  svg.setAttribute('viewBox', `${cx - W / px / 2} ${cy - H / px / 2} ${W / px} ${H / px}`);
  const g = 11 / px / 5, seen = [];
  for (const t of svg.querySelectorAll('text')) {
    if (!keep) { t.removeAttribute('transform'); continue; }
    const f = t.dataset, len = +t.getAttribute('textLength') * g, x0 = +t.getAttribute('x'), y0 = +t.getAttribute('y');
    let [px0, py0] = f.put ? f.put.split(' ').map(Number) : [+f.x + (x0 - f.x) * g, +f.y + (y0 - f.y) * g];
    if (f.put) py0 += 5.5 * g;
    seen.push({ t, x0, y0, l: px0, r: px0 + len, y: py0 });
  }
  // a label that would lie on another goes under it
  seen.sort((a, b) => a.y - b.y).forEach((a, i) => {
    for (const b of seen.slice(0, i)) if (a.l < b.r && b.l < a.r && a.y - b.y < 5.4 * g) a.y = b.y + 5.4 * g;
    a.t.setAttribute('transform', `translate(${a.l} ${a.y}) scale(${g}) translate(${-a.x0} ${-a.y0})`);
  });
}
