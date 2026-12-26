const BASE = { w: 1100, h: 640, look: 'clay', theme: 'light', places: 'used', head: 'segoe', labels: 'keep', tint: 'on', side: true, sideOver: false, pane: 'drawing', activity: false, left: false, page: 'types', type: 'P1', menu: '', dialog: '', zoom: 1 };
const $ = q => document.querySelector(q);

// ---- pictures: the same frame, not pressable
const shown = [];
function picture(host, change, name, note = '') {
  const s = { ...BASE, ...change }, fig = document.createElement('div');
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
    [{ places: 'used' }, 'مش موجودة لحد ما يبقى ليها شغل', 'النافذة أهدى، وكل زرار فيها بيعمل حاجة. ده معنى كلامك إن مربع الشات ملوش داعي.'],
    [{ places: 'all' }, 'موجودة باهتة', 'زي النافذة الحالية: 6 أماكن مبتعملش حاجة، وبتقول Not available yet.']],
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
picture('#states', { menu: 'title', pane: null }, 'قائمة الصفحة: كل أوامرها في مكان واحد');
picture('#states', { menu: 'export', theme: 'dark' }, 'Export');
picture('#states', { menu: 'move', look: 'mint' }, 'نقل اللوحة يمين أو شمال');
picture('#states', { dialog: 'settings' }, 'Settings: الشكل والألوان');
picture('#states', { dialog: 'close', look: 'mint' }, 'سؤال قبل القفل، بزرار Mint الأساسي');
picture('#states', { banner: 'stop', pane: null }, 'رسالة بتوقف الشغل');
picture('#states', { page: 'start', pane: null }, 'أول ما تفتح النافذة');
picture('#states', { loading: true, theme: 'dark' }, 'الصفحة وهي بتحمّل');
picture('#states', { activity: true, page: 'schedule' }, 'لوحة Activity مكان اللوحة الجانبية');
picture('#states', { tip: 'pane', pane: 'issues', look: 'mint', theme: 'dark' }, 'اسم الزرار لما تقف عليه');
picture('#states', { left: true, sideW: 216, w: 900 }, 'نافذة 900، واللوحة على الشمال، والقائمة على أقل عرض');

$('#widths').innerHTML = ['<b>القائمة الجانبية:</b> بتفتح على 320، وتتسحب من 216 لحد 420. الرقمين من صورتينك، وكانوا ناقصين في الدراسة القديمة.', '<b>اللوحة الجانبية:</b> بتفتح على 332، وده أقل عرض للسحب في صورتك الأولى.', '<b>الصفحة:</b> عمرها ما تقل عن 320. ده اللي اعتمدته قبل كده، وصورتك التانية طلعت نفس الرقم.', '<b>لما النافذة نفسها تصغر:</b> القائمة تضيق لحد 216، وبعدها تستخبى، وبعدها اللوحة تضيق لحد 280. ده كان معتمد، والجديد بس إن القائمة بتضيق قبل ما تستخبى.', '<b>السحب نفسه</b> راجع زي كلود. كان متلغي من 15 ديسمبر عشان القياس مكانش موجود.'].map(t => `<li>${t}</li>`).join('');
$('#changes').innerHTML = ['<b>الصف اللي فوق</b> بقى جزئين زي ما طلبت: جزء فوق القائمة وجزء فوق الصفحة، والخط اللي بينهم نازل من فوق لتحت.', '<b>زرار واحد ⋯</b> جنب عنوان الصفحة بدل سهم العنوان وزرار ⋯ اللي على اليمين. الاتنين كانوا بيفتحوا أوامر نفس الصفحة، ونافذة كلود فيها واحد بس.', '<b>أركان الأزرار والصفوف</b> 8 في Clay، مقاسة من نافذة كلود، و6 في Mint زي Supabase.', '<b>الصفحة المفتوحة</b> في القائمة لونها أوضح من لون الوقوف عليها بالماوس، والأيقونات بلون الكلام. الاتنين زي كلود.', '<b>كلمة Drawing</b> اللي كانت متكررة تحت التابات راحت، ومكانها اختيار الخازوق P1 وP2 وP3.', '<b>سطر الحالة</b> لما مكانه يضيق، الكلام اللي بعد Calculate بيستخبى والعلامات بتفضل.'].map(t => `<li>${t}</li>`).join('');

// ---- the live window
let s = { ...BASE }, full = false;
try { full = localStorage.getItem('frame-full') === '1'; } catch {}
const stage = $('#live'), box = document.createElement('div'); box.className = 'fit'; stage.append(box);
let k = 1;
function show(keep) {
  const f = keep && document.activeElement?.closest('#live [data-do], #live [data-edge]'), mark = f && (f.dataset.do ? `[data-do="${f.dataset.do}"]` : `[data-edge="${f.dataset.edge}"]`);
  const scroll = box.querySelector('.side nav')?.scrollTop || 0;
  box.innerHTML = frame(s);
  k = full ? 1 : Math.min(1, stage.clientWidth / s.w);
  box.style.cssText = `width:${s.w * k}px;height:${s.h * k}px`; box.firstElementChild.style.transform = `scale(${k})`;
  const nav = box.querySelector('.side nav'); if (nav) nav.scrollTop = scroll;
  finish(box.firstElementChild, s, k);
  const first = s.dialog ? box.querySelector('.dim .btn, .dim .ib') : s.menu ? box.querySelector('.menu [role=menuitem]:not([aria-disabled=true])') : mark && box.querySelector(mark);
  first?.focus({ preventScroll: true, focusVisible: !!key });
  bar();
}
const BAR = [['الألوان', 'look', [['clay', 'Clay'], ['mint', 'Mint']]], ['', 'theme', [['light', 'فاتح'], ['dark', 'غامق']]], ['المقاس', 'w', [[1100, '1100 × 640'], [900, '900 × 640'], [600, '600 × 400']]], ['جرّب الاختيارات', 'places', [['used', 'أماكن ليها شغل'], ['all', 'كل الأماكن']]], ['', 'head', [['segoe', 'Segoe UI'], ['poppins', 'Poppins']]], ['', 'labels', [['keep', 'كلام ثابت'], ['grow', 'كلام بيكبر']]], ['', 'tint', [['on', 'قائمة أغمق'], ['off', 'نفس اللون']]]];
function bar() {
  const f = document.activeElement?.closest('#live-bar button')?.dataset.set;
  $('#live-bar').innerHTML = BAR.map(([t, key, o]) => `${t ? `<span>${t}</span>` : ''}<div>${o.map(([v, n]) => `<button data-set="${key}:${v}" aria-pressed="${String(key === 'theme' && s.theme === 'office' ? 'light' : s[key]) === String(v)}"><bdi>${n}</bdi></button>`).join('')}</div>`).join('') + `<div><button data-set="full" aria-pressed="${full}">الحجم الحقيقي</button></div>`;
  if (f) $(`#live-bar [data-set="${f}"]`)?.focus({ preventScroll: true });
}
$('#live-bar').addEventListener('click', e => {
  const b = e.target.closest('button'); if (!b) return;
  if (b.dataset.set === 'full') { full = !full; try { localStorage.setItem('frame-full', full ? '1' : '0'); } catch {} return show(); }
  const [n, v] = b.dataset.set.split(':');
  if (n === 'w') Object.assign(s, { w: +v, h: +v === 600 ? 400 : 640, sideOver: false, pane: +v === 600 ? null : s.pane || 'drawing' }); else s[n] = v;
  show();
});
let back = '', key = false;
function act(id) {
  const [a, b, c] = id.split(':'), sh = shares(s), was = s.menu;
  if (a !== 'menu') s.menu = '';
  if (a === 'menu') { back = id; s.menu = was === b ? '' : b; }
  else if (a === 'side') { if (sh.beside) s.side = !s.side; else s.sideOver = !s.sideOver; }
  else if (a === 'pane') { if (s.activity) { s.activity = false; s.pane ||= 'drawing'; } else s.pane = s.pane ? null : 'drawing'; }
  else if (a === 'activity') { if (s.w >= WIDTH.activity) s.activity = !s.activity; }
  else if (a === 'tab') { s.pane = b; s.activity = false; }
  else if (a === 'type') { s.type = b; s.zoom = 1; s.at = null; }
  else if (a === 'page') { s.page = b; s.sideOver = false; }
  else if (a === 'new' || a === 'projects') { s.page = 'start'; s.pane = null; s.activity = false; s.sideOver = false; }
  else if (a === 'fold') s.shut = !s.shut;
  else if (a === 'move') s.left = b === 'left';
  else if (a === 'dialog') s.dialog = b || '';
  else if (a === 'set') s[b] = c;
  else if (a === 'fit') { s.zoom = 1; s.at = null; }
  show(true);
}
stage.addEventListener('click', e => {
  const b = e.target.closest('[data-do]');
  if (!b) { if (s.menu) { s.menu = ''; show(); } return; }
  if (b.getAttribute('aria-disabled') === 'true') return;
  act(b.dataset.do);
});
addEventListener('keydown', () => { key = true; }, true); addEventListener('pointerdown', () => { key = false; }, true);
stage.addEventListener('keydown', e => {
  const edge = e.target.dataset?.edge;
  if (edge && /^Arrow(Left|Right)$/.test(e.key)) { e.preventDefault(); const d = (e.key === 'ArrowRight' ? 16 : -16) * (edge === 'pane' && !s.left ? -1 : 1), sh = shares(s); drag(edge, sh[edge] + d); return; }
  if (e.key === 'Escape') { if (s.menu) { const b = back; s.menu = ''; show(); box.querySelector(`[data-do="${b}"]`)?.focus({ focusVisible: true }); } else if (s.dialog || s.sideOver) { s.dialog = ''; s.sideOver = false; show(true); } return; }
  if (s.menu && /^Arrow(Up|Down)$/.test(e.key)) { e.preventDefault(); const all = [...box.querySelectorAll('.menu [role=menuitem]')], i = all.indexOf(document.activeElement); all[(i + (e.key === 'ArrowDown' ? 1 : -1) + all.length) % all.length]?.focus({ focusVisible: true }); return; }
  if (s.menu && e.key === 'Tab') { e.preventDefault(); s.menu = ''; show(); box.querySelector(`[data-do="${back}"]`)?.focus({ focusVisible: true }); return; }
  if (s.dialog && e.key === 'Tab') { const all = [...box.querySelectorAll('.dim button')], i = all.indexOf(document.activeElement); e.preventDefault(); all[(i + (e.shiftKey ? -1 : 1) + all.length) % all.length].focus({ focusVisible: true }); }
});
function drag(edge, v) {
  s[edge + 'W'] = Math.round(edge === 'side' ? Math.min(WIDTH.sideMax, Math.max(WIDTH.sideMin, v)) : Math.max(WIDTH.paneMin, v));
  // an edge stops where the page would fall under 320; it does not push the other edge
  const o = edge === 'side' ? 'pane' : 'side', n = shares(s), rest = s.w - WIDTH.page - (o === 'side' ? (n.beside && s.side ? Math.min(WIDTH.sideMax, s.sideW || WIDTH.side) : 0) : n.right ? Math.max(WIDTH.paneMin, n.right === 'activity' ? 0 : s.paneW || 0) : 0);
  s[edge + 'W'] = Math.max(edge === 'side' ? WIDTH.sideMin : WIDTH.paneMin, Math.min(s[edge + 'W'], rest)); show(true);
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
const over = e => { clearTimeout(wait); const b = e.target.closest?.('[data-tip]'); wait = setTimeout(() => { if (!b) box.querySelector('.tip')?.remove(); else if (b.isConnected) tip(box.firstElementChild, b, k); }, 250); };
stage.addEventListener('pointerover', over); stage.addEventListener('focusin', e => { if (key) over(e); }); stage.addEventListener('pointerleave', () => { clearTimeout(wait); box.querySelector('.tip')?.remove(); });

const all = () => { show(); shown.forEach(scale); };
all(); document.fonts?.ready.then(all);
let w0 = innerWidth; addEventListener('resize', () => { if (innerWidth !== w0) { w0 = innerWidth; all(); } });
