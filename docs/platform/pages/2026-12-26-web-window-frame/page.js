const BASE = { w: 1100, h: 640, look: 'clay', theme: 'light', places: 'used', head: 'segoe', labels: 'keep', tint: 'on', side: true, sideOver: false, pane: 'drawing', activity: false, left: false, page: 'types', type: 'P1', menu: '', dialog: '', section: 'Appearance', zoom: 1, project: 'Tower A', projects: ['Bridge piers', 'Ramp', 'Tower A'], open: ['Tower A'], shutPiles: [], past: [], next: [], expanded: false };
const $ = q => document.querySelector(q);

// ---- pictures: the same frame, not pressable
const shown = [];
function picture(host, change, name, note = '') {
  const s = { ...BASE, still: true, ...change }, fig = document.createElement('div');
  fig.innerHTML = `<h3>${name}</h3>${note ? `<p class="soft">${note}</p>` : ''}<div class="stage"><div class="fit" inert></div></div>`;
  $(host).append(fig);
  const fit = fig.querySelector('.fit'), one = { fit, s }; fit.innerHTML = frame(s); shown.push(one);
  const st = fit.parentNode; st.tabIndex = 0; st.setAttribute('role', 'button'); st.setAttribute('aria-label', 'كبّر الصورة أو صغّرها'); st.style.cursor = 'zoom-in';
  const turn = () => { one.big = !one.big; st.style.cursor = one.big ? 'zoom-out' : 'zoom-in'; scale(one); }; st.onclick = turn; st.onkeydown = e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); turn(); } };
}
function scale({ fit, s, big }) {
  const k = big ? 1 : Math.min(1, fit.parentNode.clientWidth / s.w), win = fit.firstElementChild;
  fit.style.cssText = `width:${s.w * k}px;height:${s.h * k}px`; win.style.transform = `scale(${k})`;
  finish(win, s, k);
}

const CHOICES = [
  ['1. الأماكن اللي لسه ملهاش استخدام', 'Search وArtifacts وPlugins وMore في القائمة، وزرار Menu فوق، وزرار + جنب التابات.',
    [{ places: 'used' }, 'مش موجودة لحد ما يبقى ليها شغل', 'مفيش مكان محجوز لحاجة لسه مش موجودة. ده بيغيّر قرارك يوم 7 ديسمبر إن الزرار اللي ملوش استخدام يفضل باهت في مكانه.'],
    [{ places: 'all' }, 'موجودة باهتة', 'قرارك القديم: 5 أماكن باهتة بتقول Not available yet، وزرار + بيفتح قائمة أغلبها باهت. ومعاهم Pin وRename وNew window و4 أقسام في Settings.']],
  ['2. خط العناوين في Clay', 'عنوان الصفحة وعناوين الرسائل وSettings.',
    [{ head: 'segoe', dialog: 'close' }, 'Segoe UI', 'نفس خط باقي النافذة، ونفس الخط الظاهر في نافذة كلود على جهازك. مفيش ملف خط يتشحن.'],
    [{ head: 'poppins', dialog: 'close' }, 'Poppins', 'اختيارك يوم 7 ديسمبر. شكله أعرض، وملفه يتشحن مع البرنامج.']],
  ['3. كلام اللوحة لما تكبّرها', 'اللوحة هنا متكبّرة 3 مرات على نفس المكان.',
    [{ labels: 'keep', zoom: 3, at: [150, 340], paneW: 560, sideW: 216 }, 'الكلام مقاسه ثابت', 'زي النافذة الحالية. بيتقري من أول ما تفتح، ومش بيغطي الحديد لما تكبّر.'],
    [{ labels: 'grow', zoom: 3, at: [150, 340], paneW: 560, sideW: 216 }, 'الكلام بيكبر مع الرسم', 'زي الورقة المطبوعة. وانت شايف الخازوق كله، الكلام بيبقى أصغر من إنه يتقري.'],
    [{ labels: 'grow' }, 'نفس الاختيار التاني، قبل التكبير']],
  ['4. لون القائمة الجانبية', 'نافذة كلود لون القائمة فيها أغمق سنة من الصفحة.',
    [{ tint: 'on' }, 'أغمق سنة من الصفحة', 'زي كلود. القائمة بتبان جزء لوحده.'],
    [{ tint: 'off' }, 'نفس لون الصفحة', 'زي النافذة الحالية. الخط بس هو اللي بيفصل.']],
];
CHOICES.forEach(([t, p, a, b, c], i) => {
  const id = 'choice-' + (i + 1), d = document.createElement('div');
  d.style.marginTop = '30px'; d.innerHTML = `<h3 style="font-size:20px">${t}</h3><p>${p}</p><div class="two" id="${id}"></div>`; $('#choices').append(d);
  picture('#' + id, a[0], `${a[1]} <span class="rec">(الأفضل)</span>`, a[2]); picture('#' + id, b[0], b[1], b[2]); if (c) picture('#' + id, ...c);
});
const LOOKS = [['clay', 'light', 'Clay فاتح'], ['clay', 'dark', 'Clay غامق'], ['mint', 'light', 'Mint فاتح'], ['mint', 'dark', 'Mint غامق']];
for (const [look, theme, n] of LOOKS) picture('#looks', { look, theme }, n);
picture('#smalls', { w: 600, h: 400, pane: null }, 'الصفحة لوحدها');
picture('#smalls', { w: 600, h: 400, pane: null, sideOver: true, look: 'mint' }, 'القائمة مفتوحة فوق الصفحة');
picture('#smalls', { w: 600, h: 400, look: 'clay', theme: 'dark' }, 'مع اللوحة: 320 للصفحة و280 للوحة');
picture('#smalls', { w: 600, h: 400, pane: null, dialog: 'settings', look: 'mint', theme: 'dark' }, 'Settings');
picture('#states', { menu: 'account' }, 'قائمة الحساب');
picture('#states', { menu: 'title', pane: null }, 'قائمة الصفحة: الأوامر اللي مش ظاهرة فوق');
picture('#states', { menu: 'export', theme: 'dark' }, 'Export');
picture('#states', { menu: 'move', look: 'mint' }, 'نقل اللوحة، وتكبيرها على مكان الصفحة');
picture('#states', { dialog: 'settings' }, 'Settings: الشكل والألوان');
picture('#states', { dialog: 'close', look: 'mint' }, 'سؤال قبل القفل، بزرار Mint الأساسي');
picture('#states', { banner: 'stop', pane: null }, 'رسالة بتوقف الشغل');
picture('#states', { page: 'start', pane: null, projects: [] }, 'أول ما تفتح النافذة، قبل أي مشروع');
picture('#states', { page: 'projects', pane: null, theme: 'dark' }, 'صفحة المشاريع');
picture('#states', { banner: 'warn', pane: null, look: 'mint' }, 'رسالة تنبيه بألوان Mint');
picture('#states', { expanded: true, look: 'mint', theme: 'dark' }, 'اللوحة متكبّرة على مكان الصفحة');
picture('#states', { loading: true, theme: 'dark' }, 'الصفحة وهي بتحمّل');
picture('#states', { activity: true, page: 'schedule' }, 'لوحة Activity مكان اللوحة الجانبية');
picture('#states', { tip: 'pane', pane: 'issues', look: 'mint', theme: 'dark' }, 'اسم الزرار لما تقف عليه');
picture('#states', { left: true, sideW: 216, w: 900 }, 'نافذة 900، واللوحة على الشمال، والقائمة على أقل عرض');
picture('#states', { left: true, side: false }, 'اللوحة على الشمال والقائمة مقفولة');

$('#widths').innerHTML = ['<b>القائمة الجانبية:</b> بتفتح على 320، وتتسحب من 216 لحد 420. الرقمين من صورتينك، وكانوا ناقصين في الدراسة القديمة.', '<b>اللوحة الجانبية:</b> كانت بتفتح على 320 في اللي اعتمدته، وبقت 332 عشان ده أقل عرض للسحب في صورتك الأولى.', '<b>الصفحة:</b> عمرها ما تقل عن 320. ده اللي اعتمدته قبل كده، وصورتك التانية طلعت نفس الرقم.', '<b>لما النافذة نفسها تصغر:</b> القائمة تضيق لحد 216، وبعدها تستخبى، وبعدها اللوحة تضيق لحد 280. الجديد إن القائمة بتضيق قبل ما تستخبى. مثال على نافذة 900 مع اللوحة: قبل كده القائمة مستخبية والصفحة 580، ودلوقتي القائمة 248 والصفحة 320.', '<b>السحب نفسه</b> راجع زي كلود. كان متلغي من 15 ديسمبر عشان القياس مكانش موجود.'].map(t => `<li>${t}</li>`).join('');
$('#changes').innerHTML = ['<b>الصف اللي فوق</b> بقى جزئين زي ما طلبت: جزء فوق القائمة وجزء فوق الصفحة، والخط اللي بينهم نازل من فوق لتحت.', '<b>زرار واحد ⋯</b> جنب عنوان الصفحة بدل سهم العنوان وزرار ⋯ اللي على اليمين. الاتنين كانوا بيفتحوا أوامر نفس الصفحة، ونافذة كلود فيها واحد بس.', '<b>أركان الأزرار والصفوف</b> 8 في Clay، مقاسة من نافذة كلود، و6 في Mint زي Supabase.', '<b>الصفحة المفتوحة</b> في القائمة لونها أوضح من لون الوقوف عليها بالماوس، والأيقونات بلون الكلام. الاتنين زي كلود.', '<b>كلمة Drawing</b> اللي كانت متكررة تحت التابات راحت، ومكانها اختيار الخازوق P1 وP2 وP3.', '<b>سطر الحالة</b> لما مكانه يضيق، جملة No errors or warnings بتستخبى وعلامتها بتفضل، والكلام بيظهر لما تقف عليها.', '<b>زرار اللوحة المفتوحة</b> بلون كلود المقاس، من غير الخط اللي كان حواليه.', '<b>عدد الصفوف</b> في القائمة بلون هادي وخط عادي زي كلود، بدل الأسود التقيل.', '<b>سهم قائمة التاب</b> بيظهر بس لو التاب فيه أوامر أكتر من زرار واحد.'].map(t => `<li>${t}</li>`).join('');

// ---- the live window
let s = structuredClone(BASE), full = false;
try { full = localStorage.getItem('frame-full') === '1'; } catch {}
const stage = $('#live'), box = document.createElement('div'); box.className = 'fit'; stage.append(box);
let k = 1, was = {}, opener = '', back = '', key = false;
const find = id => id && [...box.querySelectorAll('[data-id]')].find(e => e.dataset.id === id);
function show(to) {
  const f = document.activeElement?.closest?.('#live [data-id], #live [data-edge], #live .draw'), id = f?.dataset.id, edge = f?.dataset.edge, drawn = f?.classList.contains('draw');
  const same = was.page === s.page && was.project === s.project, hold = [['.side nav', true], ['.grid', same], ['.body', same]].map(([q, yes]) => { const e = yes && box.querySelector(q); return e && [q, e.scrollLeft, e.scrollTop]; }).filter(Boolean);
  s.still = was.menu === s.menu && was.dialog === s.dialog && was.sideOver === s.sideOver;
  box.innerHTML = frame(s); was = { page: s.page, project: s.project, menu: s.menu, dialog: s.dialog, sideOver: s.sideOver, opened: s.dialog && was.dialog === s.dialog };
  k = full ? 1 : Math.min(1, stage.clientWidth / s.w);
  box.style.cssText = `width:${s.w * k}px;height:${s.h * k}px`; box.firstElementChild.style.transform = `scale(${k})`;
  for (const [q, l, t] of hold) { const e = box.querySelector(q); if (e) { e.scrollLeft = l; e.scrollTop = t; } }
  finish(box.firstElementChild, s, k);
  const inside = s.dialog ? '.dim ' : s.menu ? '.menu ' : '';
  let go = inside ? (id && was.opened && find(id)?.closest('.dim') ? find(id) : box.querySelector(inside + (s.menu ? '[role=menuitem]:not([aria-disabled=true])' : '.btn, .dim [aria-current]'))) : find(to) || find(id) || (edge && box.querySelector(`[data-edge="${edge}"]`)) || (drawn && box.querySelector('.draw')) || (f && find('side'));
  go?.focus({ preventScroll: true, focusVisible: key });
  bar();
}
const BAR = [['الألوان', 'look', [['clay', 'Clay'], ['mint', 'Mint']]], ['', 'theme', [['light', 'فاتح'], ['dark', 'غامق']]], ['المقاس', 'w', [[1100, '1100 × 640'], [900, '900 × 640'], [600, '600 × 400']]], ['جرّب الاختيارات', 'places', [['used', 'أماكن ليها شغل'], ['all', 'كل الأماكن']]], ['', 'head', [['segoe', 'Segoe UI'], ['poppins', 'Poppins']]], ['', 'labels', [['keep', 'كلام ثابت'], ['grow', 'كلام بيكبر']]], ['', 'tint', [['on', 'قائمة أغمق'], ['off', 'نفس اللون']]]];
function bar() {
  const f = document.activeElement?.closest?.('#live-bar button')?.dataset.set;
  $('#live-bar').innerHTML = BAR.map(([t, n, o]) => `${t ? `<span>${t}</span>` : ''}<div>${o.map(([v, w]) => `<button data-set="${n}:${v}" aria-pressed="${String(n === 'theme' && s.theme === 'office' ? 'light' : s[n]) === String(v)}"><bdi>${w}</bdi></button>`).join('')}</div>`).join('') + `<div><button data-set="full" aria-pressed="${full}">الحجم الحقيقي</button><button data-set="again">من الأول</button></div>`;
  if (f) $(`#live-bar [data-set="${f}"]`)?.focus({ preventScroll: true });
}
$('#live-bar').addEventListener('click', e => {
  const b = e.target.closest('button'); if (!b) return;
  if (b.dataset.set === 'full') { full = !full; try { localStorage.setItem('frame-full', full ? '1' : '0'); } catch {} return show(); }
  if (b.dataset.set === 'again') { s = structuredClone(BASE); return show(); }
  const [n, v] = b.dataset.set.split(':');
  if (n === 'w') Object.assign(s, { w: +v, h: +v === 600 ? 400 : 640, sideOver: false, pane: +v === 600 ? null : s.pane || 'drawing' }); else s[n] = v;
  show();
});
const place = () => ({ page: s.page, project: s.project });
function visit(page, project = s.project) {
  if (page === s.page && project === s.project) return;
  s.past.push(place()); s.next = []; s.page = page; s.project = project; s.sideOver = false; s.expanded = false;
}
function act(id, from) {
  const [a, b, c] = id.split(':'), sh = shares(s), menu = s.menu; let to = menu ? back : '';
  if (a !== 'menu') s.menu = '';
  if (a === 'menu') { back = from; s.menu = menu === b ? '' : b; to = from; }
  else if (a === 'side') { if (sh.beside) s.side = !s.side; else s.sideOver = !s.sideOver; to = 'side'; }
  else if (a === 'pane') { if (sh.right === 'activity') { s.activity = false; s.pane ||= 'drawing'; } else { s.pane = s.pane ? null : 'drawing'; s.activity = false; } s.expanded = false; }
  else if (a === 'activity') { s.activity = sh.right !== 'activity'; s.expanded = false; }
  else if (a === 'tab') { s.pane = b; s.activity = false; }
  else if (a === 'type') { s.type = b; s.zoom = 1; s.at = null; }
  else if (a === 'page') visit(b, c || s.project);
  else if (a === 'projects') visit('projects');
  else if (a === 'new') { if (!s.projects.includes('New project')) s.projects.push('New project'); if (!s.open.includes('New project')) s.open.push('New project'); visit('types', 'New project'); to = 'page:types:New project'; }
  else if (a === 'back' || a === 'forward') { const [one, two] = a === 'back' ? [s.past, s.next] : [s.next, s.past], p = one.pop(); if (p) { two.push(place()); Object.assign(s, p); } }
  else if (a === 'fold') s.open = s.open.includes(b) ? s.open.filter(p => p !== b) : [...s.open, b];
  else if (a === 'piles') s.shutPiles = s.shutPiles.includes(b) ? s.shutPiles.filter(p => p !== b) : [...s.shutPiles, b];
  else if (a === 'move') { s.left = b === 'left'; s.expanded = false; }
  else if (a === 'expand') s.expanded = !s.expanded;
  else if (a === 'dialog') { if (b) { opener = menu ? back : from; s.dialog = b; s.section = 'Appearance'; } else { s.dialog = ''; to = opener; } }
  else if (a === 'section') s.section = b;
  else if (a === 'closed') { const p = s.project; s.dialog = ''; s.projects = s.projects.filter(x => x !== p); s.past = s.past.filter(x => x.project !== p); s.next = []; s.page = s.projects.length ? 'projects' : 'start'; s.project = s.projects.at(-1) || ''; s.expanded = false; to = 'projects'; }
  else if (a === 'set') s[b] = b === 'left' ? c === 'true' : c;
  else if (a === 'fit') { s.zoom = 1; s.at = null; }
  show(to);
}
stage.addEventListener('click', e => {
  if (e.target.matches('.dim.below')) return act('dialog:');
  const b = e.target.closest('[data-do]');
  if (!b) { if (s.menu) { s.menu = ''; show(back); } return; }
  if (b.getAttribute('aria-disabled') !== 'true') act(b.dataset.do, b.dataset.id);
});
addEventListener('keydown', () => { key = true; }, true); addEventListener('pointerdown', () => { key = false; }, true);
stage.addEventListener('keydown', e => {
  const t = e.target, edge = t.dataset?.edge, side = { ArrowRight: 1, ArrowLeft: -1 }[e.key], step = side || { ArrowDown: 1, ArrowUp: -1 }[e.key], stop = () => e.preventDefault();
  const ring = (all, i) => { stop(); const n = all[(i + all.length) % all.length]; n?.focus({ focusVisible: true }); return n; };
  if (e.key === 'Escape') { if (untip(box.firstElementChild)) return; if (s.menu) { s.menu = ''; show(back); } else if (s.dialog) act('dialog:'); else if (s.sideOver) act('side'); return; }
  if (e.ctrlKey && e.shiftKey && e.code === 'Backslash' && s.pane) { stop(); return act('expand'); }
  if (edge && side) { stop(); return drag(edge, shares(s)[edge] + side * 16 * (edge === 'pane' && !s.left ? -1 : 1)); }
  if (s.menu) {
    const all = [...box.querySelectorAll('.menu [role=menuitem]')];
    if (e.key === 'Tab') { stop(); s.menu = ''; show(back); } else if (e.key === 'Home') ring(all, 0); else if (e.key === 'End') ring(all, -1); else if (!side && step) ring(all, all.indexOf(t) + step);
    return;
  }
  const role = t.getAttribute('role');
  if ((role === 'radio' && step) || (role === 'tab' && side)) { const all = [...t.parentNode.querySelectorAll(`[role=${role}]`)]; const n = ring(all, all.indexOf(t) + step); act(n.dataset.do, n.dataset.id); return; }
  if (s.dialog === 'close' && e.key === 'Tab') { const all = [...box.querySelectorAll('.dim button')]; ring(all, all.indexOf(t) + (e.shiftKey ? -1 : 1)); }
});
// an edge stops where the page would fall under 320; it does not push the other edge
function drag(edge, v) {
  const sh = shares(s), other = edge === 'side' ? (sh.right ? sh.pane : 0) : (sh.beside && s.side ? sh.side : 0), least = edge === 'side' ? WIDTH.sideMin : WIDTH.paneMin;
  s[edge + 'W'] = Math.round(Math.max(least, Math.min(v, edge === 'side' ? WIDTH.sideMax : Infinity, s.w - WIDTH.page - other))); show();
}
stage.addEventListener('dblclick', e => { const n = e.target.dataset?.edge; if (n) { s[n + 'W'] = 0; show(); } });
stage.addEventListener('pointerdown', e => {
  const n = e.target.dataset?.edge, d = e.target.closest('.draw'); if (!n && !d) return;
  const x = e.clientX, y = e.clientY, start = n && shares(s)[n], svg = d?.firstElementChild, v = svg?.getAttribute('viewBox').split(' ').map(Number), mm = d && v[2] / d.clientWidth / k;
  const move = m => {
    if (n) return drag(n, start + (m.clientX - x) / k * (n === 'pane' && !s.left ? -1 : 1));
    if ((s.zoom || 1) === 1) s.zoom = 1.0001;
    s.at = [v[0] + v[2] / 2 - (m.clientX - x) * mm, v[1] + v[3] / 2 - (m.clientY - y) * mm]; draw(box.querySelector('.draw'), s);
  };
  const up = () => { removeEventListener('pointermove', move); removeEventListener('pointerup', up); };
  addEventListener('pointermove', move); addEventListener('pointerup', up); if (n) e.preventDefault();
});
stage.addEventListener('wheel', e => {
  const d = e.target.closest('.draw'); if (!d) return; e.preventDefault();
  const r = d.getBoundingClientRect(), v = d.firstElementChild.getAttribute('viewBox').split(' ').map(Number), fx = (e.clientX - r.left) / r.width, fy = (e.clientY - r.top) / r.height;
  const z = Math.min(20, Math.max(1, (s.zoom || 1) * Math.exp(-e.deltaY / 500))), q = (s.zoom || 1) / z, X = v[0] + fx * v[2], Y = v[1] + fy * v[3];
  s.zoom = z === 1 ? 1 : z; s.at = z === 1 ? null : [X + (v[0] + v[2] / 2 - X) * q, Y + (v[1] + v[3] / 2 - Y) * q]; draw(d, s);
}, { passive: false });
let wait;
const over = e => { clearTimeout(wait); const b = e.target.closest?.('[data-tip]'); wait = setTimeout(() => { if (!b) untip(box.firstElementChild); else if (b.isConnected) tip(box.firstElementChild, b, k); }, 250); };
stage.addEventListener('pointerover', over); stage.addEventListener('focusin', e => { if (key) over(e); }); stage.addEventListener('pointerleave', () => { clearTimeout(wait); untip(box.firstElementChild); });

const all = () => { show(); shown.forEach(scale); };
all(); document.fonts?.ready.then(all);
let w0 = innerWidth; addEventListener('resize', () => { if (innerWidth !== w0) { w0 = innerWidth; all(); } });
