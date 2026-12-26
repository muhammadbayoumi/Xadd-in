// The frame as one function of its state, so that a picture and the live window are the same code.
// Widths: the rules approved on oxygen#5 -7550606294 (600 x 400, the page's floor of 320, the pane down to 280 when the window
// narrows, the sidebar hidden at 700), and the two limits that study left open, from the owner's two pictures of 2026-12-26:
// dragged, the sidebar stops at 216 and at 420, and the side pane at 332.
const WIDTH = { side: 320, sideMin: 216, sideMax: 420, pane: 332, paneMin: 332, paneNarrow: 280, activityW: 320, page: 320, hideSide: 700, activity: 1040 };

function shares(s) {
  const right = s.activity && s.w >= WIDTH.activity ? 'activity' : s.page === 'projects' || s.page === 'start' ? null : s.pane, least = right === 'activity' ? WIDTH.activityW : WIDTH.paneMin;
  let side = Math.min(WIDTH.sideMax, Math.max(WIDTH.sideMin, s.sideW || WIDTH.side));
  // a pane dragged wide gives way first, then the sidebar narrows, then it hides, and last the pane goes down to 280
  const room = s.w - WIDTH.page, fits = s.w > WIDTH.hideSide && room - (right ? least : 0) >= WIDTH.sideMin, beside = fits && s.side;
  let pane = !right ? 0 : right === 'activity' ? least : Math.max(WIDTH.paneNarrow, Math.min(Math.max(least, s.paneW || WIDTH.pane), beside ? Math.max(least, room - side) : room));
  if (beside) side = Math.min(side, room - pane);
  const expanded = !!s.expanded && !!right && right !== 'activity';
  if (expanded) pane = s.w - (beside ? side : 0);
  return { right, pane, side, beside: fits, expanded, sideShown: fits ? s.side : !!s.sideOver, most: room - (beside ? side : 0) };
}

const esc = t => String(t).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
const icon = n => `<svg class="i" viewBox="0 0 24 24" aria-hidden="true">${ICONS[n]}</svg>`;
const chev = open => icon(open ? 'chevron-down' : 'chevron-right').replace('"i"', '"i chev"');
// data-do is what a press does, data-id the control's own name, so that focus finds it again. off: the reason it is inactive.
const ib = (id, ic, name, o = {}) => `<button class="ib" data-do="${id}" data-id="${o.id || id}" aria-label="${name}" data-tip="${name}${o.off ? '\n' + o.off : ''}" ${o.key ? `data-key="${o.key}"` : ''} ${o.off ? `aria-disabled="true" aria-description="${o.off}"` : ''} ${o.on != null ? `aria-pressed="${!!o.on}"` : ''} ${o.menu ? `aria-haspopup="menu" aria-expanded="${!!o.open}"` : ''}>${icon(ic)}</button>`;
const cap = d => `<svg viewBox="0 0 10 10" aria-hidden="true">${d}</svg>`;
const LATER = 'Not available yet';
const typesOf = s => s.project === 'New project' ? [] : DATA.types, barsOf = s => s.project === 'New project' ? [] : DATA.bars;

function rows(s) {
  const all = s.places === 'all';
  const top = [['new', 'plus', 'New', 0, 'Ctrl+N'], ['search', 'search', 'Search', 1], ['projects', 'archive', 'Projects', 0], ['artifacts', 'layers-2', 'Artifacts', 1], ['plugins', 'unplug', 'Plugins', 1], ['more', 'ellipsis', 'More', 1]].filter(r => all || !r[3]);
  const lead = top.map(([id, ic, t, off, key]) => `<button class="row" data-do="${id}" data-id="${id}" ${off ? `aria-disabled="true" aria-description="${LATER}" data-tip="${t}\n${LATER}"` : ''} ${key ? `data-tip="${t}" data-key="${key}"` : ''} ${s.page === id ? 'aria-current="page"' : ''}>${icon(ic)}<span class="cut">${t}</span></button>`).join('');
  const tree = s.projects.map(p => {
    const open = s.open.includes(p), here = p === s.project && s.page !== 'projects', shut = s.shutPiles.includes(p), fresh = p === 'New project';
    const leaf = (id, t, n) => `<button class="row lv2" data-do="page:${id}:${esc(p)}" data-id="page:${id}:${esc(p)}" ${here && s.page === id ? 'aria-current="page"' : ''}><span class="cut">${t}</span>${n && !fresh ? `<span class="n">${n}</span>` : ''}</button>`;
    return `<button class="row" data-do="fold:${esc(p)}" data-id="fold:${esc(p)}" aria-expanded="${open}">${icon('rebarx')}<span class="cut">${esc(p)}</span>${chev(open)}</button>` + (!open ? '' :
      `<button class="row lv1" data-do="piles:${esc(p)}" data-id="piles:${esc(p)}" aria-expanded="${!shut}"><span class="cut">Piles</span>${chev(!shut)}</button>` + (shut ? '' : `<div class="group">Input</div>${leaf('types', 'Pile types', 3)}${leaf('cage', 'Cage')}${leaf('piles', 'Piles', 10)}${leaf('caps', 'Pile caps', 1)}<div class="group">Output</div>${leaf('schedule', 'Bar schedule', DATA.bars.length)}<div class="gap"></div>${leaf('settings', 'Settings')}`));
  }).join('');
  return `<nav aria-label="Pages">${lead}${tree ? '<div class="gap"></div>' + tree : ''}</nav><button class="foot" data-do="menu:account" data-id="menu:account" aria-haspopup="menu" aria-expanded="${s.menu === 'account'}"><span class="avatar">S</span><span class="cut">Sample user <span class="muted">· Premium</span></span><span class="grow"></span>${icon('chevron-down')}</button>`;
}

const TITLES = { types: 'Pile types', schedule: 'Bar schedule', projects: 'Projects', start: 'Projects', cage: 'Cage', piles: 'Piles', caps: 'Pile caps', settings: 'Settings' };
const fmt = (n, d = 0) => n == null ? '' : n.toFixed(d);
const grid = (heads, left, rows) => `<div class="grid"><table><thead><tr>${heads.map((t, i) => `<th scope="col" class="${i < left ? 't' : ''}">${t}</th>`).join('')}</tr></thead><tbody>${rows}</tbody></table></div>`;

function table(s) {
  if (s.page === 'schedule') return grid(['Bar mark', 'Type and size', 'No. of members', 'No. in each', 'Total no.', 'Length (mm)', 'Shape code', 'Mass (kg)'], 2, barsOf(s).map(b => `<tr>${b.map((v, i) => `<td class="${i < 2 ? 't' : ''}">${i === 7 ? fmt(v, 1) : v}</td>`).join('')}</tr>`).join('') || '<tr><td class="t muted" colspan="8">Calculate fills this table.</td></tr>');
  return `<div class="kinds"><span>Typed</span><span class="muted">·</span><em>Inherited ↓</em><span class="muted">·</span><em>Derived</em><button class="btn add" data-do="none" data-id="add">${icon('plus')}Add pile type</button></div>` +
    grid(['Type', 'Diameter (mm)', 'Cover (mm)', 'Cage length (mm)', 'Pile count', 'Mass per pile (kg)', 'Mass (kg)'], 1, typesOf(s).map(t => `<tr class="${t.mark === s.type ? 'now' : ''}" data-do="type:${t.mark}"><td class="t">${t.mark}</td><td>${t.diameter}</td><td><em>${t.cover} ↓</em></td><td>${t.cage}</td><td><em>${t.piles}</em></td><td><em>${fmt(t.each, 1)}</em></td><td><em>${fmt(t.mass, 1)}</em></td></tr>`).join('') + '<tr><td class="t muted" colspan="7">* New pile type</td></tr>');
}

function body(s) {
  if (s.page === 'start') return `<div class="empty"><h2>Start or open a project</h2><p>Each project is saved as one .xlsx file. Anything else you add to that file is not kept.</p><div><button class="btn" data-do="none" data-id="open">Open ${icon('chevron-down')}</button><button class="btn main" data-do="new" data-id="start-new">New project</button></div></div>`;
  if (s.page === 'projects') return `<div class="kinds"><button class="btn add" data-do="new" data-id="add">${icon('plus')}New project</button></div>` + grid(['Project', 'Product', 'File', 'State'], 4, s.projects.map(p => `<tr data-do="page:types:${esc(p)}"><td class="t">${esc(p)}</td><td class="t">RebarX</td><td class="t">${p === 'New project' ? '' : esc(p) + '.xlsx'}</td><td class="t">${p === 'New project' ? 'Not saved yet' : p === 'Tower A' ? 'Unsaved changes' : 'Saved'}</td></tr>`).join(''));
  if (s.loading) return `<div class="grid" role="status" aria-label="Loading"><div class="bones">${'<i></i>'.repeat(6)}</div></div>`;
  const b = s.banner === 'stop' ? `<div class="banner stop" role="alert">${icon('circle-x')}<p>Tower A.xlsx is open in Excel, so it cannot be saved. Close it in Excel, then save again.</p><button class="btn" data-do="none" data-id="again">Save again</button></div>`
    : s.banner === 'warn' ? `<div class="banner warn" role="status">${icon('triangle-alert')}<p>The bar schedule does not hold your last changes.</p><button class="btn" data-do="none" data-id="again">Calculate</button></div>` : '';
  return b + (s.page === 'types' || s.page === 'schedule' ? table(s) : `<div class="empty"><p>This page is drawn with its own task.</p></div>`);
}

function pane(s, sh) {
  const edge = sh.expanded ? '' : `<div class="edge" role="separator" tabindex="0" aria-orientation="vertical" aria-label="Side pane width" aria-valuemin="${Math.min(WIDTH.paneMin, sh.pane)}" aria-valuemax="${Math.max(sh.pane, sh.most)}" aria-valuenow="${sh.pane}" data-edge="pane"></div>`;
  if (sh.right === 'activity') return `<aside class="pane" aria-label="Activity"><div class="tabs"><h2 style="padding-left:4px">Activity</h2></div>
    <div class="run"><div><span class="cut">Export PDF · P1 - Sheet 2</span><span class="grow"></span>${ib('none', 'external-link', 'Open the file', { id: 'open-file' })}</div><span class="muted">Done</span></div></aside>`;
  const tab = (id, t) => `<button class="tab" role="tab" aria-selected="${s.pane === id}" tabindex="${s.pane === id ? 0 : -1}" data-do="tab:${id}" data-id="tab:${id}">${t}</button>`;
  const types = typesOf(s), inside = s.pane === 'issues' ? `<div class="empty"><p>No issues.</p><div><button class="btn" data-do="none" data-id="check">Check again</button></div></div>`
    : !types.length ? '<div class="empty"><p>Add a pile type to see its drawing.</p></div>'
    : `<div class="tools"><div class="seg" role="radiogroup" aria-label="Pile type">${types.map(t => `<button role="radio" aria-checked="${t.mark === s.type}" tabindex="${t.mark === s.type ? 0 : -1}" data-do="type:${t.mark}" data-id="type:${t.mark}">${t.mark}</button>`).join('')}</div><span class="grow"></span><button class="tb" data-do="fit" data-id="fit">Fit</button></div><div class="draw" data-type="${s.type}" tabindex="0" role="img" aria-label="Elevation of pile type ${s.type}"></div>`;
  return `<aside class="pane" aria-label="Side pane">${edge}<div class="tabs"><div role="tablist" aria-label="Side pane" style="display:flex;gap:4px">${tab('drawing', 'Drawing')}${tab('issues', 'Issues')}</div><span class="grow"></span>${s.places === 'all' ? ib('menu:add', 'plus', 'Open a tab', { menu: 1, open: s.menu === 'add' }) : ''}${ib('menu:move', 'maximize-2', 'Move', { menu: 1, open: s.menu === 'move' })}</div><div role="tabpanel" aria-label="${s.pane === 'issues' ? 'Issues' : 'Drawing'}" style="flex:1;min-height:0;display:flex;flex-direction:column">${inside}</div></aside>`;
}

// [icon, words, shortcut, flags]: o inactive, d what it does. A string is a line of words; 0 is a divider.
function menu(s) {
  const all = s.places === 'all', off = (...r) => all ? r : [], o = { o: 1 };
  const M = {
    account: ['Sample user · Premium', ['settings', 'Settings', 'Ctrl+,', { d: 'dialog:settings' }], ['globe', 'Language'], ['circle-help', 'Help'], ['message-circle', 'Send feedback'], 0, ['log-out', 'Log out']],
    title: [...(s.w < 1000 ? [['external-link', 'Open in Excel']] : []), ...(s.w < 760 ? [['arrow-down-to-line', 'Save', 'Ctrl+S']] : []), ['copy', 'Save as…'], ['rotate-cw', 'Recognize again'], ...off(['pin', 'Pin', '', o], ['pencil', 'Rename', '', o]), 0, ['x', 'Close project', '', { d: 'dialog:close' }]],
    export: [['', 'Export PDF'], ['', 'Export CAD']],
    add: [['check', 'Drawing', '', { d: 'tab:drawing' }], ['', 'Issues', '', { d: 'tab:issues' }], 0, ['diff', 'Changes', '', o], ['globe', 'Browser', '', o], ['folder', 'Files', '', o], ['terminal', 'Terminal', '', o]],
    move: ['Move to', [s.left ? 'check' : '', 'Left', '', { d: 'move:left' }], [s.left ? '' : 'check', 'Right', '', { d: 'move:right' }], ...off(['', 'Top', '', o], ['', 'Bottom', '', o]), 0, [s.expanded ? 'check' : '', 'Expand', 'Ctrl+Shift+\\', { d: 'expand' }], ...off(['', 'New window', '', o])],
  }[s.menu];
  if (!M) return '';
  return `<div class="menu ${s.menu === 'account' ? 'up' : ''}" role="menu" aria-label="${{ account: 'Account', title: 'This page', export: 'Export', add: 'Open a tab', move: 'Move' }[s.menu]}" data-for="menu:${s.menu}">${M.map((m, i) => m === 0 ? '<hr>' : typeof m === 'string' ? `<div class="say">${m}</div>` : `<button role="menuitem" tabindex="-1" data-do="${(m[3] || {}).d || 'none'}" data-id="item:${i}" ${(m[3] || {}).o ? `aria-disabled="true" aria-description="${LATER}"` : ''}>${m[0] ? icon(m[0]) : s.menu === 'export' ? '' : '<span style="width:27px"></span>'}<span>${m[1]}</span>${m[2] ? `<kbd>${m[2]}</kbd>` : ''}</button>`).join('')}</div>`;
}

function dialog(s) {
  if (s.dialog === 'close') return `<div class="dim"><div class="card" role="alertdialog" aria-modal="true" aria-labelledby="card-title" aria-describedby="card-words"><h2 id="card-title">Save changes to ${esc(s.project)}?</h2><p id="card-words">Your changes are lost if you close it without saving.</p><div class="ends"><button class="btn quiet" data-do="dialog:" data-id="cancel">Cancel</button><button class="btn" data-do="closed" data-id="dont">Don't save</button><button class="btn main" data-do="closed" data-id="save">Save</button></div></div></div>`;
  if (s.dialog !== 'settings') return '';
  const seg = (k, name, opts) => `<div class="seg" role="radiogroup" aria-label="${name}">${opts.map(([v, t]) => `<button role="radio" aria-checked="${String(s[k]) === v}" tabindex="${String(s[k]) === v ? 0 : -1}" data-do="set:${k}:${v}" data-id="set:${k}:${v}">${t}</button>`).join('')}</div>`;
  const set = (t, d, c) => `<div class="set"><span>${t}<small>${d}</small></span>${c}</div>`;
  const nav = [['palette', 'Appearance'], ['app-window', 'Window'], ['info', 'About']];
  if (s.places === 'all') nav.push(...[['user', 'Account'], ['credit-card', 'Billing'], ['bell', 'Notifications'], ['shield', 'Privacy']].map(x => [...x, 1]));
  const inside = { Appearance: set('Look', 'The colours of the window.', seg('look', 'Look', [['clay', 'Clay'], ['mint', 'Mint']])) + set('Theme', 'The same as Office, until you choose.', seg('theme', 'Theme', [['office', 'Same as Office'], ['light', 'Light'], ['dark', 'Dark']])),
    Window: set('Side pane', 'Where the drawing and the issues open.', seg('left', 'Side pane', [['true', 'Left'], ['false', 'Right']])), About: set('RebarX', 'This sheet is drawn, not built.', '') }[s.section];
  return `<div class="dim below"><div class="sheet" role="dialog" aria-labelledby="sheet-title"><header><h2 id="sheet-title">Settings</h2>${ib('dialog:', 'x', 'Close', { key: 'Esc', id: 'x' })}</header><nav aria-label="Settings">${nav.map(([ic, t, off]) => `<button class="row" ${t === s.section ? 'aria-current="page"' : ''} ${off ? `aria-disabled="true" aria-description="${LATER}" data-tip="${t}\n${LATER}"` : ''} data-do="section:${t}" data-id="section:${t}">${icon(ic)}${t}</button>`).join('')}</nav><div class="cols">${inside}</div></div></div>`;
}

function frame(s) {
  const sh = shares(s), small = s.w < 760, start = s.page === 'start' || s.page === 'projects';
  const mode = s.theme === 'office' ? 'light' : s.theme, pack = PACKS[`${s.look}.${mode}`];
  const over = !sh.beside && sh.sideShown, still = s.dialog ? 'inert' : '', head = s.dialog === 'close' ? 'inert' : '';
  const cls = [sh.beside && sh.sideShown ? '' : 'no-side', over ? 'over' : '', s.left ? 'left' : '', sh.expanded ? 'expanded' : '', small ? 'small' : '', s.still ? 'still' : ''].join(' ');
  const name = start ? '<b>Projects</b>' : (small ? '' : `<span class="cut">${esc(s.project)}</span>`) + `<b>${small ? '' : ' / '}${TITLES[s.page]}</b>`;
  const wide = s.w >= WIDTH.activity;
  return `<div class="win ${cls}" data-look="${s.look}" data-mode="${mode}" data-head="${s.head}" data-tint="${s.tint}" style="color-scheme:${mode};width:${s.w}px;height:${s.h}px;--side-w:${sh.side}px;--pane-w:${sh.pane}px;${pack}">
  <div class="nav-head" ${head}>${s.places === 'all' ? ib('app', 'menu', 'Menu', { off: LATER }) : ''}${ib('side', 'panel-left', sh.sideShown ? 'Collapse navigation' : 'Expand navigation')}${ib('back', 'chevron-left', 'Back', s.past.length ? {} : { off: 'No page before this one' })}${ib('forward', 'chevron-right', 'Forward', s.next.length ? {} : { off: 'No page after this one' })}</div>
  <header class="page-head" ${head}><h1 class="title" style="margin:0" data-tip="${start ? 'Projects' : esc(s.project) + ' / ' + TITLES[s.page]}">${name}</h1>${start ? '' : ib('menu:title', 'ellipsis', 'More for this page', { menu: 1, open: s.menu === 'title' })}<span class="drag"></span>
    ${start || s.w < 1000 ? '' : '<button class="tb" data-do="none" data-id="excel">Open in Excel</button>'}${start || small ? '' : '<button class="tb" data-do="none" data-id="save-top" data-tip="Save" data-key="Ctrl+S">Save</button>'}
    ${start ? '' : `<div class="split"><button data-do="none" data-id="export">Export PDF</button><button data-do="menu:export" data-id="menu:export" aria-label="Other exports" aria-haspopup="menu" aria-expanded="${s.menu === 'export'}">${icon('chevron-down')}</button></div>`}
    ${ib('activity', 'list', 'Activity', wide ? { on: sh.right === 'activity' } : { off: 'Widen the window to open it' })}${start ? '' : ib('pane', 'panel-right', 'Side pane', { on: !!sh.right && sh.right !== 'activity' })}
    <span class="caps"><button data-do="none" data-id="min" aria-label="Minimize">${cap('<path d="M0 5.5h10"/>')}</button><button data-do="none" data-id="max" aria-label="Maximize">${cap('<path d="M.5.5h9v9h-9z"/>')}</button><button data-do="${start ? 'none' : 'dialog:close'}" data-id="close" aria-label="Close">${cap('<path d="M0 0l10 10M10 0L0 10"/>')}</button></span></header>
  ${sh.sideShown ? `<aside class="side" aria-label="Navigation" ${still}>${rows(s)}${over ? '' : `<div class="edge" role="separator" tabindex="0" aria-orientation="vertical" aria-label="Navigation width" aria-valuemin="${WIDTH.sideMin}" aria-valuemax="${Math.min(WIDTH.sideMax, s.w - WIDTH.page - (sh.expanded ? 0 : sh.pane))}" aria-valuenow="${sh.side}" data-edge="side"></div>`}</aside>${over ? '<div class="over-press" data-do="side"></div>' : ''}` : ''}
  <main class="page" ${still}><div class="body">${body(s)}</div><div class="status">${start ? '' : `<button class="first" data-do="none" data-id="unsaved"><span class="warn">${icon('triangle-alert')}</span><span class="cut">${small ? esc(s.project) + ' · ' : ''}Unsaved changes</span></button><button data-do="none" data-id="calculate" aria-label="Calculate, inputs changed" data-tip="Calculate · inputs changed"><i class="dot"></i><span>Calculate<span class="why"> · inputs changed</span></span></button><button data-do="tab:issues" data-id="issues" aria-label="No errors or warnings" data-tip="No errors or warnings"><span class="good">${icon('circle-check')}</span><span class="clean">No errors or warnings</span></button>`}</div></main>
  ${sh.right ? pane(s, sh).replace('<aside class="pane"', `<aside class="pane" ${still}`) : ''}${menu(s)}${dialog(s)}</div>`;
}

// What needs the finished layout: the menu's place, the tooltip of a picture, and the drawing.
function finish(win, s, k = 1) {
  const at = win.getBoundingClientRect(), box = e => { const r = e.getBoundingClientRect(); return { l: (r.left - at.left) / k, t: (r.top - at.top) / k, r: (r.right - at.left) / k, b: (r.bottom - at.top) / k }; };
  const m = win.querySelector('.menu');
  if (m) {
    const b = box(win.querySelector(`[data-id="${m.dataset.for}"]`)), w = m.offsetWidth;
    if (s.menu === 'account') { m.style.width = Math.max(200, b.r - b.l - 16) + 'px'; m.style.left = b.l + 8 + 'px'; m.style.bottom = s.h - b.t + 4 + 'px'; }
    else { const l = s.menu === 'title' ? b.l : b.r - w; m.style.left = Math.max(8, Math.min(l, s.w - w - 8)) + 'px'; m.style.top = b.b + 4 + 'px'; }
  }
  if (s.tip) tip(win, win.querySelector(`[data-id="${s.tip}"]`), k);
  const d = win.querySelector('.draw'); if (d) draw(d, s);
}

function untip(win) { const t = win.querySelector('.tip'); if (!t) return false; win.querySelector(`[aria-describedby="${t.id}"]`)?.removeAttribute('aria-describedby'); t.remove(); return true; }

function tip(win, e, k = 1) {
  untip(win);
  if (!e?.dataset.tip) return;
  const t = document.createElement('div'); t.className = 'tip'; t.setAttribute('role', 'tooltip'); t.id = 'tip-' + Math.random().toString(36).slice(2); e.setAttribute('aria-describedby', t.id); t.textContent = e.dataset.tip;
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
