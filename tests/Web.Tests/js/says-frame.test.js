import { test, equal, until, click, mouse, press, browser } from './run.js';
import { openPage, expectFailures } from './page.js';
import { resize } from './drawing.js';
import { full } from './frame.data.js';

// The questions, the banners, the start page and the loading of the built page. The test stands in for the window: it says each
// frame, the sample's with other fields.
const button = (press, label, more = {}) => ({ id: `b${press}`, press, label, glyph: null, emphasis: 'secondary', on: true, why: null, confirm: null, key: null, ...more });
const question = { title: 'Delete the zone?', text: 'Its ducts stay.', label: 'Delete' };
const asks = (press = 41, more = {}) => button(press, 'Delete zone', { confirm: question, emphasis: 'destructive', ...more });
const banner = (id, kind = 'info', more = {}) => ({ id, kind, text: `Words of ${id}`, actions: [], close: kind === 'stop' ? null : 500 + id.charCodeAt(0), ...more });
const startWith = (more = {}) => ({ title: 'What now?', text: null, notice: null, actions: [], choice: null, ...more });
const choice = (...items) => ({ id: 'pick', label: 'Pick one', glyph: null, emphasis: 'secondary', items });
const line = '“Delete zone” is no longer available, so its question was closed.';

// The sample with these fields of its page, and on top of them these of the message.
const made = (fields = {}, more = {}) => ({ ...full, ...more, page: { ...full.page, ...fields } });
const other = (fields = {}) => made(fields, { open: { project: 'project-1', page: 'losses', tab: null } });
const later = (time) => new Promise((resolve) => setTimeout(resolve, time));
// Two clicks of one pointer that stays where it is, and what comes between them.
async function twice(element, between = () => {}) {
  const at = element.getBoundingClientRect(), x = at.x + at.width / 2, y = at.y + at.height / 2;
  await mouse('mouseMoved', x, y);
  for (const clickCount of [1, 2]) {
    if (clickCount === 2) await between();
    await mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount });
    await mouse('mouseReleased', x, y, { button: 'left', clickCount });
  }
}
const covers = (element, other) => { const a = element.getBoundingClientRect(), b = other.getBoundingClientRect(), x = b.x + b.width / 2, y = b.y + b.height / 2; return a.left < x && x < a.right && a.top < y && y < a.bottom; };

async function openSays(frame = made(), width = 1100, height = 640) {
  await browser('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'reduce' }] });
  const page = await openPage(width, height);
  const get = (selector) => page.document.querySelector(selector), all = (selector) => [...page.document.querySelectorAll(selector)];
  const theme = (id) => page.say({ t: 'theme', v: 1, id, dark: false, contrast: false, values: { '--color-border': 'rgb(4, 4, 4)' } });
  theme('clay.light');
  const widths = (side, over = false, pane = {}) => page.say({ t: 'widths', v: 1, sidebar: { width: side, over, edge: null }, pane: { width: 0, left: false, expanded: false, edge: null, ...pane } });
  widths(0);
  // Each is sent whole and new, so what a test changes after it changes nothing that is drawn.
  const say = (next) => page.say(structuredClone(next));
  say(frame);
  page.sent.length = 0;
  const box = (what) => (typeof what === 'string' ? get(what) : what).getBoundingClientRect();
  const active = () => page.document.activeElement;
  const find = (label) => all('button').find((each) => each.checkVisibility() && (each.getAttribute('aria-label') ?? each.textContent) === label);
  const presses = () => page.sent.splice(0).map(({ t, button: number, confirmed }) => (t === 'press' ? [number, confirmed] : t));
  const words = () => all('.banner p').map((each) => each.textContent);
  const said = () => get('.page-said').textContent;
  const inRoom = () => active() === get('.page-room');
  const cell = () => { const at = Object.assign(page.document.createElement('input'), { id: 'cell', value: '12' }); get('.page-body').append(at); at.focus(); return at; };
  return { page, get, all, theme, widths, say, box, active, find, presses, words, said, inRoom, cell };
}

const actions = (...buttons) => made({ start: startWith({ actions: buttons }) });

const save = (press = 801) => ({
  title: 'Save the changes to Tower A?', text: "If you don't save them, they are lost.",
  answers: [{ answer: 'cancel', press, label: 'Cancel' }, { answer: 'second', press: press + 1, label: "Don't save" },
    { answer: 'action', press: press + 2, label: 'Save' }],
});

test('Window question focuses Cancel and returns focus', async () => {
  const { say, active, all, presses, cell, get } = await openSays();
  const at = cell();
  for (const [number, key] of [[801, 'Escape'], [804, 'Enter']]) {
    say(made({}, { ask: save(number) }));
    equal(all('.card button').map(b => [b.textContent, b.dataset.kind]), [['Cancel', 'quiet'], ["Don't save", undefined], ['Save', 'main']]);
    equal(active().textContent, 'Cancel');
    await press(key);
    equal([presses(), active() === at, get('.card')], [[[number, false]], true, null]);
  }
});

test('Window question follows its first number', async () => {
  const { say, active, get, presses, inRoom, cell } = await openSays();
  const at = cell();
  say(made({}, { ask: save() }));
  const card = get('.card'), html = '<img src=x onerror=alert(1)>';
  await press('Tab');
  const second = active();
  equal(second.textContent, "Don't save");
  say(made({}, { ask: { ...save(), title: html, text: html } }));
  equal([get('.card') === card, active() === second, get('.card img'), get('.card h2').textContent, get('.card-message').textContent],
    [true, true, null, html, html]);
  await press('Tab');
  equal(active().textContent, 'Save');
  await press('Tab');
  equal(active().textContent, 'Cancel');
  say(made({}, { ask: save(804) }));
  equal([card.open, get('.card').matches(':modal'), presses()], [false, true, []]);
  at.remove();
  say(made());
  equal([get('.card'), presses(), inRoom()], [null, [], true]);
});

test('Window question replaces a button silently', async () => {
  const { say, find, get, all, presses, words, said } = await openSays(actions(asks()));
  await click(find('Delete zone'));
  say(made({}, { ask: save() }));
  equal([all('dialog:modal').length, get('.card h2')?.textContent, words(), said(), presses()], [1, save().title, [], '', []]);
  await click(get('[data-answer=second]'));
  equal(presses(), [[802, false]]);
});

test('Window question takes Escape above Settings', async () => {
  const { say, get, active, presses } = await openSays();
  say({ t: 'settings', v: 1, open: true, sections: [{ id: 'look', title: 'Look', glyph: 'check', note: null, rows: [] }] });
  const at = active();
  say(made({}, { ask: save() }));
  equal(active().textContent, 'Cancel');
  await press('Escape');
  equal([get('.settings').matches(':modal'), active() === at, presses()], [true, true, [[801, false]]]);
});

test('Window question takes one double click as one', async () => {
  const ask = save();
  ask.answers.splice(1, 1);
  const { get, all, presses } = await openSays(made({}, { ask: { ...ask, text: null } }));
  equal([all('.card button').length, get('.card-message')], [2, null]);
  await twice(get('[data-answer=action]'));
  equal(presses(), [[803, false]]);
});

test('A first frame with a question has its first stop', async () => {
  const page = await openPage(1100, 640), active = () => page.document.activeElement;
  page.say({ t: 'widths', v: 1, sidebar: { width: 0, over: false, edge: null }, pane: { width: 0, left: false, expanded: false, edge: null } });
  page.say(structuredClone(made({ start: startWith({ actions: [button(31, 'Run')] }) }, { ask: save() })));
  equal(active().textContent, 'Cancel');
  await press('Escape');
  equal(active().textContent, 'Run');
});

// The frame was written before the answer and comes after it. Another question comes as ever.
test('Window question does not open again once answered', async () => {
  const { say, get, presses } = await openSays();
  const asking = made({}, { ask: save() });
  say(asking);
  await click(get('[data-answer=action]'));
  say(asking);
  equal([get('.card'), presses()], [null, [[803, false]]]);
  say(made({}, { ask: save(804) }));
  equal(get('.card').matches(':modal'), true);
});

test('Settings under a window question hears its answer', async () => {
  const { say, get } = await openSays();
  const settings = (open, title) => ({ t: 'settings', v: 1, open, sections: [{ id: 'look', title, glyph: 'check', note: null, rows: [] }] });
  say(settings(true, 'Look'));
  say(made({}, { ask: save() }));
  say(settings(false, 'New words'));
  await press('Escape');
  equal([get('.settings').matches(':modal'), get('.settings').textContent.includes('New words')], [true, true]);
});

test('Window question takes the line over the page away', async () => {
  const { find, say, words } = await openSays(actions(asks()));
  await click(find('Delete zone'));
  say(other());
  equal(words(), [line]);
  say({ ...other(), ask: save() });
  equal(words(), []);
});

test('Window question scrolls twelve names', async () => {
  const text = Array.from({ length: 12 }, (_, i) => 'Tower ' + (i + 1)).join('\n');
  const { get, all, box } = await openSays(made({}, { ask: { ...save(), text } }), 600, 400);
  const message = get('.card-message');
  equal(message.scrollHeight > message.clientHeight, true);
  equal(all('.card button').map(b => box(b).top >= box(message).bottom && box(b).bottom <= 400), [true, true, true]);
});

test('A button presses once, and one that is off never', async () => {
  const { find, presses } = await openSays(actions(button(31, 'Run'), button(32, 'Off', { on: false, why: 'Not now.' })));
  await click(find('Run'));
  await click(find('Off'));
  equal(presses(), [[31, false]]);
  equal([find('Off').ariaDisabled, find('Off').getAttribute('aria-description')], ['true', 'Not now.']);
});

test('A button that asks opens its card, and yes sends', async () => {
  const { page, get, all, find, presses, active } = await openSays(actions(asks()));
  await click(find('Delete zone'));
  const card = get('.card');
  equal([card.matches(':modal'), card.role, page.document.getElementById(card.getAttribute('aria-labelledby')).textContent, page.document.getElementById(card.getAttribute('aria-describedby')).textContent],
    [true, 'alertdialog', 'Delete the zone?', 'Its ducts stay.']);
  equal([all('.card button').map((each) => [each.textContent, each.dataset.kind]), active().textContent, presses()], [[['Cancel', 'quiet'], ['Delete', 'danger']], 'Cancel', []]);
  // At the moment it is sent the card has left the page and the focus is back.
  const seen = [];
  const post = page.chrome.webview.postMessage;
  page.chrome.webview.postMessage = (message) => { seen.push([get('.card'), active().textContent]); post(message); };
  await click(find('Delete'));
  equal([presses(), seen], [[[41, true]], [[null, 'Delete zone']]]);
});

test('A double click on the yes is one yes', async () => {
  const { find, presses, box } = await openSays(actions(asks()));
  await click(find('Delete zone'));
  const at = box(find('Delete')), x = at.x + 10, y = at.y + 10;
  for (const clickCount of [1, 2]) {
    await mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount });
    await mouse('mouseReleased', x, y, { button: 'left', clickCount });
  }
  equal(presses(), [[41, true]]);
});

test('Cancel and Escape send nothing', async () => {
  const { get, find, presses, active } = await openSays(actions(asks(41, { emphasis: 'primary' })));
  for (const end of [() => click(find('Cancel')), () => press('Escape'), () => press('Enter')]) {
    find('Delete zone').focus();
    await press('Enter');
    equal(find('Delete').dataset.kind, 'main');
    await end();
    equal([get('.card'), active().textContent, presses()], [null, 'Delete zone', []]);
  }
});

test('Held down, the Enter that asks answers nothing', async () => {
  const { get, find, presses, active } = await openSays(actions(asks()));
  find('Delete zone').focus();
  await press('Enter', { times: 5 });
  equal([active().textContent, presses()], ['Cancel', []]);
  // Held on the yes, one goes, and the card does not open again.
  await press('Tab');
  await press('Enter', { times: 5 });
  equal([get('.card'), presses()], [null, [[41, true]]]);
});

test('A shortcut that asks gives the focus back', async () => {
  const { get, presses, active, cell, say } = await openSays();
  say(made({ main: asks(41, { key: 'Ctrl+D' }) }));
  const at = cell();
  await press('Ctrl+d');
  equal([get('.card h2').textContent, presses()], ['Delete the zone?', []]);
  // No other shortcut works behind the card, and it is not opened twice.
  await press('Ctrl+s');
  await press('Ctrl+d');
  await press('Escape');
  equal([active() === at, at.value, get('.card'), presses()], [true, '12', null, []]);
});

test('A question without a message has its room', async () => {
  const { page, get, find, say, theme } = await openSays();
  say(actions(asks(41, { confirm: { ...question, text: null } })));
  const style = (what, name) => page.getComputedStyle(get(what))[name];
  for (const [look, under, over] of [['clay.light', '24px', '0px'], ['supabase.light', '12px', '1px']]) {
    theme(look);
    await click(find('Delete zone'));
    equal([get('.card-message'), get('.card').hasAttribute('aria-describedby')], [null, false]);
    equal([look, style('.card h2', 'paddingBottom'), style('.card h2', 'borderBottomWidth'), style('.card-answers', 'borderTopWidth')], [look, under, over, '0px']);
    await press('Escape');
  }
});

test('The open card follows its button', async () => {
  const { page, get, find, say, presses, active } = await openSays(actions(asks()));
  await click(find('Delete zone'));
  await press('Tab');
  const card = get('.card'), yes = active();
  say(actions(asks(41, { on: false, why: 'Busy' })));
  equal([get('.card') === card, card.matches(':modal'), active() === yes, yes.ariaDisabled, yes.getAttribute('aria-description')], [true, true, true, 'true', 'Busy']);
  await press('Enter');
  await click(yes);
  equal(presses(), []);
  await until(() => get('.tip') === null);
  await mouse('mouseMoved', 5, 5);
  await click(find('Cancel'));
  equal([get('.card'), presses()], [null, []]);
  await click(find('Delete zone'));
  equal(get('.card'), null);
  say(actions(asks()));
  await click(find('Delete zone'));
  say(actions(asks(41, { on: false, why: 'Busy' })));
  // It moved to another place of the message, and is on again.
  say(made({ more: [asks()] }));
  equal([get('.card').matches(':modal'), page.document.querySelector('.card [data-answer="action"]').ariaDisabled], [true, null]);
  await click(find('Delete'));
  equal(presses(), [[41, true]]);
});

test('A question whose button has gone closes', async () => {
  const { page, get, find, say, presses, words, said, inRoom, all } = await openSays(actions(asks()));
  // The same question under another number, another page, nothing open, and two frames in a row.
  for (const next of [[actions(asks(42))], [other()], [made({}, { open: null, page: null, projects: [] })], [actions(asks(41, { on: false, why: 'Busy' })), other(), other()]]) {
    say(actions(asks()));
    await click(find('Delete zone'));
    next.forEach(say);
    equal([get('.card'), presses(), words(), said(), inRoom()], [null, [], [line], line, true]);
    equal([all('.banner-scroll > .banner').length, get('.banner').dataset.kind, get('.banner').role], [1, 'info', 'status']);
  }
  // Its close is the page's own.
  await click(find('Close'));
  equal([words(), presses(), inRoom(), page.document.querySelector('dialog')], [[], [], true, null]);
});

test('The line of a question goes with the next thing', async () => {
  const { find, say, words, get, said } = await openSays(actions(asks()));
  const gone = async () => {
    say(actions(asks()));
    await click(find('Delete zone'));
    say(made({ banners: [banner('a'), banner('b', 'stop')], more: [asks(44)] }));
    equal(words(), ['Words of b', line, 'Words of a']);
    // What came with the same frame is said too.
    equal(said(), line + 'Words of a');
  };
  await gone();
  say(made({ banners: [banner('a')] }));
  equal(words(), [line, 'Words of a']);
  say(other());
  equal(words(), []);
  await gone();
  say(actions(asks(45)));
  equal(words(), [line]);
  await click(find('Delete zone'));
  equal([words(), get('.card') !== null], [[], true]);
});

test('The focus goes back when its opener is still there', async () => {
  const { find, say, words, active, page } = await openSays(actions(asks()));
  const menu = structuredClone(full.projects);
  menu[0].menu = [{ buttons: [{ ...asks(), from: 0 }, { ...button(8, 'Close'), from: 0 }] }];
  say(made({}, { projects: menu }));
  await click(find('More for this page'));
  await click([...page.document.querySelectorAll('.menu:popover-open [role="menuitem"]')].find((each) => each.textContent === 'Delete zone'));
  say(made());
  equal([words(), active().getAttribute('aria-label')], [[line], 'More for this page']);
});

test('A row of the choice asks', async () => {
  const { get, find, presses, active } = await openSays(made({ start: startWith({ choice: choice(button(51, 'Model A'), asks()) }) }));
  const opener = find('Pick one');
  opener.focus();
  await press('Enter');
  equal([get('.menu:popover-open').ariaLabel, active().textContent], ['Pick one', 'Model A']);
  await press('ArrowDown');
  await press('Enter');
  equal([get('.menu:popover-open'), get('.card').matches(':modal')], [null, true]);
  await press('Escape');
  equal([active() === opener, presses()], [true, []]);
  await press('Enter');
  await press('Enter');
  equal(presses(), [[51, false]]);
});

test('A press in the card leaves the sidebar open', async () => {
  const { get, all, find, say, widths, presses, active, page } = await openSays(made(), 600, 400);
  widths(320, true);
  const projects = structuredClone(full.projects);
  projects[0].menu = [{ buttons: [{ ...asks(), from: 0 }] }];
  say(made({}, { projects }));
  await click(find('More for Level 3 ducts'));
  await click(all('.menu:popover-open [role="menuitem"]')[0]);
  await click(get('.card-message'));
  // On the dark layer too.
  await mouse('mousePressed', 590, 390, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseReleased', 590, 390, { button: 'left', clickCount: 1 });
  equal([get('.card').matches(':modal'), presses()], [true, []]);
  await press('Escape');
  equal([get('.card'), presses(), active().getAttribute('aria-label')], [null, [], 'More for Level 3 ducts']);
  // Without a card the press outside still closes it.
  await mouse('mousePressed', 590, 200, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseReleased', 590, 200, { button: 'left', clickCount: 1 });
  equal([presses(), page.document.querySelector('.over-press') !== null], [[[5, false]], true]);
});

test('A card opens over an expanded pane', async () => {
  const { get, find, say, widths, box, active, page } = await openSays();
  widths(320, false, { width: 780, expanded: true });
  const projects = structuredClone(full.projects);
  projects[0].menu = [{ buttons: [{ ...asks(), from: 0 }] }];
  say(made({}, { projects }));
  await click(find('More for Level 3 ducts'));
  await click([...page.document.querySelectorAll('.menu:popover-open [role="menuitem"]')][0]);
  equal(box('.card').width > 300, true);
  // Its opener goes with it, and the page is not on the screen to take the focus.
  projects[0].menu = [];
  say(made({}, { projects }));
  equal([get('.card'), active().role], [null, 'tab']);
});

test('A stop stands first, then the others in order', async () => {
  const { get, all, words, box, say } = await openSays(made({ banners: [banner('a'), banner('b', 'stop'), banner('c', 'warning')] }));
  equal(words(), ['Words of b', 'Words of a', 'Words of c']);
  equal(all('.banner').map((each) => [each.dataset.kind, each.role, each.parentElement.className, each.querySelector('[aria-label="Close"]') !== null]),
    [['stop', 'alert', 'banner-pinned', false], ['info', 'status', 'banner-scroll', true], ['warning', 'status', 'banner-scroll', true]]);
  equal(new Set(all('.banner > svg').map((each) => each.innerHTML)).size, 3);
  const at = () => all('.banner').map((each) => [box(each).x, box(each).y - box('.page').y, box(each).right]);
  const step = box('.banner').height + 8;
  equal(at(), [0, 1, 2].map((row) => [14, 14 + row * step, 1086]));
  say(made({ banners: [banner('a')] }));
  equal(at(), [[14, 14, 1086]]);
  equal(box('.page-room').bottom, box('.status').top);
  equal(get('.page-body').getBoundingClientRect().bottom, box('.status').top);
});

test('A banner that stays keeps its buttons and focus', async () => {
  const again = (press, id = 'again') => button(press, 'Try again', { id });
  const { get, all, find, say, active, presses } = await openSays(made({ banners: [banner('a'), banner('b', 'warning', { actions: [again(61), button(62, 'Show')] })] }));
  const held = find('Try again');
  held.focus();
  say(made({ banners: [banner('b', 'warning', { text: 'Other words', close: 700, actions: [again(63), button(62, 'Show')] })] }));
  // Another number is another button, and it has the focus.
  equal([held.isConnected, active() === find('Try again'), all('.banner').length], [false, true, 1]);
  await press('Enter');
  equal(presses(), [[63, false]]);
  // The button alone goes: the next of the same banner has the focus.
  say(made({ banners: [banner('c'), banner('b', 'warning', { actions: [button(64, 'Off', { on: false, why: 'Not now.' }), button(62, 'Show')] })] }));
  equal(active().textContent, 'Show');
  // Another page's banner of the same id is another one.
  const last = get('.banner:last-child');
  say(other({ banners: [banner('c'), banner('b', 'warning')] }));
  equal([last.isConnected, all('.banner').length], [false, 2]);
});

test('When a banner goes the next has the focus', async () => {
  const both = made({ banners: [banner('a'), banner('b')] });
  const { page, all, say, active, presses, inRoom } = await openSays(both);
  const close = (at) => all('.banner [aria-label="Close"]')[at];
  await click(close(0));
  equal([presses(), all('.banner').length], [[[597, false]], 2]);
  say(made({ banners: [banner('b')] }));
  equal(active() === close(0), true);
  // The last one's: the one before it.
  say(both);
  close(1).focus();
  say(made({ banners: [banner('a')] }));
  equal(active() === close(0), true);
  // After a key a focus would show a ring.
  await press('Escape');
  say(made());
  equal([inRoom(), page.getComputedStyle(active()).outlineStyle], [true, 'none']);
  const first = Object.assign(page.document.createElement('button'), { id: 'first' });
  page.document.querySelector('.page-body').append(first);
  await press('Tab');
  equal(active() === first, true);
  // Out of a stop with nothing to press, to the page.
  say(both);
  close(0).focus();
  say(made({ banners: [banner('c', 'stop')] }));
  equal(inRoom(), true);
  // A focus elsewhere is left alone.
  say(both);
  first.focus();
  say(made());
  equal(active() === first, true);
});

test('Enter held on a close closes one', async () => {
  const { page, all, say, active, presses } = await openSays(made({ banners: [banner('a'), banner('b'), banner('c')] }));
  const post = page.chrome.webview.postMessage;
  // The window answers at once.
  page.chrome.webview.postMessage = (message) => { post(message); say(made({ banners: [banner('b'), banner('c')] })); };
  all('.banner [aria-label="Close"]')[0].focus();
  await press('Enter', { times: 6 });
  equal([presses(), active() === all('.banner [aria-label="Close"]')[0]], [[[597, false]], true]);
  await press('Enter');
  equal(presses(), [[598, false]]);
});

test('Enter held on the close of the line closes one', async () => {
  const { all, find, say, presses, words } = await openSays(actions(asks()));
  await click(find('Delete zone'));
  say(made({ banners: [banner('a')] }));
  all('.banner [aria-label="Close"]')[0].focus();
  await press('Enter', { times: 6 });
  equal([words(), presses()], [['Words of a'], []]);
});

test('A banner that comes is said, and one that was not', async () => {
  const { page, get, say, said } = await openSays(made({ banners: [banner('a')] }));
  const place = get('.page-said');
  let changes = 0;
  new page.MutationObserver((list) => { changes += list.length; }).observe(place, { childList: true, subtree: true, characterData: true });
  equal([said(), place.role, page.getComputedStyle(place).display, place.getBoundingClientRect().width], ['', 'status', 'block', 1]);
  say(made({ banners: [banner('a', 'info', { close: 800 }), banner('b', 'warning'), banner('c', 'stop')] }));
  equal(said(), 'Words of b');
  // It goes, and comes with the same words: said again.
  say(made({ banners: [banner('a')] }));
  await later(0);
  changes = 0;
  say(made({ banners: [banner('a'), banner('b', 'warning')] }));
  await later(0);
  equal([said(), changes > 0], ['Words of b', true]);
  say(made({ banners: [banner('a', 'info', { text: 'Other words' }), banner('b')] }));
  equal([...place.children].map((each) => each.textContent), ['Other words', 'Words of b']);
  await later(0);
  changes = 0;
  say(made({ banners: [banner('a', 'info', { text: 'Other words' }), banner('b')], more: [] }));
  await later(0);
  equal(changes, 0);
  say(other({ banners: [banner('a')] }));
  equal([said(), get('.page-said') === place], ['', true]);
});

test('A start page has its words and buttons in order', async () => {
  const { get, all, say, box, find } = await openSays(made({ start: startWith() }));
  equal([get('.empty h1, .empty h2'), get('.empty p').textContent, all('.empty button').length, get('.page-body').hidden], [null, 'What now?', 0, true]);
  say(made({ start: startWith({ title: null, text: 'Only words' }) }));
  equal(get('.empty').textContent, 'Only words');
  say(made({ state: 'empty', start: startWith({ text: 'First words', notice: 'Then these', actions: [button(31, 'Run', { emphasis: 'primary', glyph: 'plus' })], choice: choice(button(51, 'Model A')) }) }));
  equal([...get('.empty').children].map((each) => [each.tagName, each.tagName === 'DIV' ? all('.empty > div > button').map((one) => [one.textContent, one.dataset.kind ?? null, one.querySelectorAll('svg').length]) : each.textContent]),
    [['H2', 'What now?'], ['P', 'First words'], ['P', 'Then these'], ['DIV', [['Pick one', null, 1], ['Run', 'main', 1]]]]);
  // In the middle of the room between the row and the status line, and its two buttons are of one size.
  const room = box('.page-fill'), first = box('.empty h2'), last = box('.empty > div');
  equal([Math.abs(first.top - room.top - (room.bottom - last.bottom)) <= 1, box(find('Run')).height, box(find('Pick one')).height, box(find('Run')).top - box(find('Pick one')).top, box(find('Run')).left - box(find('Pick one')).right], [true, 30, 30, 0, 8]);
  // A banner stands over it.
  say(made({ start: startWith(), banners: [banner('a')] }));
  equal(box('.page-fill').top, box('.banner').bottom + 8);
  say(made());
  equal([get('.empty'), get('.page-body').hidden, get('.page-body').inert], [null, false, false]);
});

test('A choice is off when all of its rows are', async () => {
  const off = (press, why) => button(press, `Model ${press}`, { on: false, why });
  const { get, find, say } = await openSays(made({ start: startWith({ choice: choice(off(51, 'No model.'), off(52, 'Later.')) }) }));
  const pick = find('Pick one');
  equal([pick.ariaDisabled, pick.getAttribute('aria-description')], ['true', 'No model.']);
  await click(pick);
  pick.focus();
  await press('Enter');
  equal(get('.menu:popover-open'), null);
  say(made({ start: startWith({ choice: choice(off(51, 'No model.'), button(52, 'Model B')) }) }));
  equal([find('Pick one') === pick, pick.ariaDisabled, pick.getAttribute('aria-description')], [true, null, null]);
  await click(pick);
  equal(get('.menu:popover-open') !== null, true);
});

test('A start page that goes gives its focus on', async () => {
  const { page, get, say, find, active, inRoom, cell } = await openSays(actions(button(31, 'Run'), button(32, 'Read')));
  const read = find('Read');
  read.focus();
  say(actions(button(33, 'Read', { id: 'b32' })));
  equal([read.isConnected, active() === find('Read')], [false, true]);
  const again = active();
  say(other({ start: startWith({ actions: [button(33, 'Read', { id: 'b32' })] }) }));
  equal([inRoom(), again.isConnected], [true, false]);
  say(made({ start: startWith({ choice: choice(button(51, 'Model A')) }) }));
  await click(find('Pick one'));
  say(made());
  equal([inRoom(), get('.menu:popover-open')], [true, null]);
  // One that comes over a cell, and goes again.
  const at = cell();
  say(made({ start: startWith() }));
  equal([inRoom(), page.document.querySelector('#cell') === at], [true, true]);
  say(made());
  equal([active() === at, at.value], [true, '12']);
  // The focus is somewhere else by then, and stays there.
  say(made({ start: startWith() }));
  find('Side pane').focus();
  say(made());
  equal(active() === find('Side pane'), true);
});

test('A page read quickly shows no lines', async () => {
  const { page, get, say, active, inRoom, cell } = await openSays();
  const at = cell(), body = get('.page-body');
  at.setSelectionRange(1, 1);
  let lines = 0;
  new page.MutationObserver(() => { lines += page.document.querySelectorAll('.loading').length; }).observe(page.document, { childList: true, subtree: true });
  say(made({ state: 'loading' }));
  equal([body.inert, body.hidden, inRoom()], [true, false, true]);
  await press('5');
  say(made());
  equal([body.inert, active() === at], [false, true]);
  await later(500);
  equal([lines, active() === at, at.value, at.selectionStart], [0, true, '12', 1]);
});

test('Loading comes after a while, and the body back', async () => {
  const { page, get, say, active, inRoom, cell, said, box } = await openSays();
  const at = cell(), body = get('.page-body'), from = page.performance.now();
  say(made({ state: 'loading' }));
  // What else comes meanwhile does not begin the time again.
  const again = setInterval(() => say(made({ state: 'loading', banners: [] }, { status: [] })), 100);
  await until(() => get('.loading') !== null, 1000);
  clearInterval(again);
  const took = page.performance.now() - from;
  equal([took >= 290, took < 600], [true, true]);
  equal([body.hidden, at.isConnected, inRoom(), said(), get('.loading').childElementCount, get('.loading').ariaLabel], [true, true, true, 'Loading', 6, 'Loading']);
  equal([box('.loading').x, box('.loading').y - box('.page').y, box('.loading').right], [14, 14, 1086]);
  say(made({ state: 'loading', banners: [banner('a')] }));
  equal([get('.loading') !== null, box('.loading').y - box('.banner').bottom], [true, 8]);
  say(made());
  equal([get('.loading'), get('.page-body') === body, body.hidden, body.inert, active() === at, said()], [null, true, false, false, true, '']);
});

test('A page just opened shows an empty room at first', async () => {
  const { get, say, inRoom, cell } = await openSays();
  cell();
  const body = get('.page-body');
  say(other({ state: 'loading' }));
  equal([body.hidden, get('.loading'), get('.empty'), inRoom()], [true, null, null, true]);
  await until(() => get('.loading') !== null, 1000);
  // From one page that loads to another the time begins again.
  say(made({ state: 'loading' }));
  equal([body.hidden, get('.loading')], [true, null]);
  await until(() => get('.loading') !== null, 1000);
  // The cell is another page's, and does not take the focus.
  say(other());
  equal([body.hidden, inRoom()], [false, true]);
  // Under its start page there is no body of the page to show.
  say(other({ start: startWith() }));
  say(other({ state: 'loading' }));
  equal([body.hidden, get('.empty'), get('.loading')], [true, null, null]);
  say(other({ start: startWith() }));
  await later(400);
  equal([get('.empty') !== null, get('.loading')], [true, null]);
});

test('The row of choices is covered with the tables', async () => {
  const row = { label: 'Duct', chosen: 'D-01', items: ['D-01', 'D-02'].map((text) => ({ text, error: null })), line: [] };
  const { get, say, box, active, inRoom } = await openSays(made({ choice: row, banners: [banner('a')] }));
  const held = get('.page [role="radio"]');
  equal([box('.choice-items').top, box('.page-body > .body').bottom], [box('.banner').bottom + 8, box('.status').top]);
  held.focus();
  say(made({ state: 'loading', choice: null }));
  equal([held.isConnected, held.checkVisibility(), get('.page-body').inert, inRoom()], [true, true, true, true]);
  say(made({ choice: row }));
  equal(active() === held, true);
  say(made({ start: startWith() }));
  equal([get('.choice-row'), inRoom()], [null, true]);
});

test('A frame that fails leaves the body as it was', async () => {
  const { page, get, say, active, cell, words } = await openSays();
  expectFailures(page);
  const at = cell(), failed = () => page.sent.splice(0).filter(({ t }) => t === 'failed').length;
  at.value = 'half ty';
  say(made({ banners: [banner('a', 'info', { text: { x: 1 } })] }));
  equal([failed(), words(), active() === at, at.value], [1, [], true, 'half ty']);
  say(made({ banners: [banner('a')] }));
  equal([failed(), words()], [0, ['Words of a']]);
  // A start page that fails does not cover it, and a loading after it still ends.
  say(made({ start: startWith({ title: { x: 1 } }) }));
  equal([failed(), get('.page-body').hidden, get('.page-body').inert, active() === at], [1, false, false, true]);
  say(made({ state: 'loading' }));
  say(made({ start: startWith({ title: { x: 1 } }) }));
  say(made({ state: 'loading' }));
  await until(() => get('.loading') !== null, 1000);
  say(made());
  equal([get('.page-body').hidden, active() === at], [false, true]);
});

test('A question that fails to draw holds nothing', async () => {
  const { page, get, say, find, presses } = await openSays(actions(asks(41, { confirm: { ...question, title: { x: 1 } } })));
  expectFailures(page);
  await click(find('Delete zone'));
  equal([get('dialog'), presses()], [null, ['failed']]);
  say(actions(asks(43)));
  await click(find('Delete zone'));
  equal(get('.card').matches(':modal'), true);
});

test('Words are text, wherever they stand', async () => {
  const b = '<b>x</b>';
  const { get, all, find, words } = await openSays(made({ banners: [banner('a', 'info', { text: b })], start: startWith({ title: b, text: b, notice: b, choice: { ...choice(button(51, b)), label: b },
    actions: [button(31, b + b, { confirm: { title: b, text: b, label: b } })] }) }));
  await click(find(b + b));
  equal([all('.page b, .card b').length, words(), get('.card h2').textContent, get('.card-message').textContent, get('[data-answer="action"]').textContent, get('.empty h2').textContent], [0, [b], b, b, b, b]);
});

test('Long words and labels stay in a small window', async () => {
  const long = 'Open the project of the other building in Excel and read it again';
  const { page, get, all, box, say } = await openSays(made(), 600, 400);
  await resize(page, 320, 400);
  const frame = made({ banners: [banner('a', 'warning', { text: long, actions: [button(61, long, { emphasis: 'primary' })] })], start: startWith({ text: long, actions: [button(31, long)] }) });
  say(frame);
  equal(all('.banner button, .empty button').map((each) => [box(each).left >= 0, box(each).right <= 320, each.scrollWidth <= each.clientWidth + 1]), [[true, true, true], [true, true, true], [true, true, true]]);
  // The page keeps half of its room, and what is over that scrolls.
  say(made({ banners: [banner('z', 'stop'), ...Array.from('abcdefgh', (id) => banner(id))] }));
  equal([box('.page-fill').height >= box('.page-room').height / 2 - 1, box('.page-fill').bottom, box('.page-room').bottom], [true, box('.status').top, box('.status').top]);
  equal([get('.banner-scroll').scrollHeight > get('.banner-scroll').clientHeight, new Set(all('.banner').map((each) => box(each).right)).size, box('.banner').right], [true, 1, 306]);
});

test('A double click that asks does not answer', async () => {
  for (const side of [260, 320]) {
    const { get, find, widths, presses } = await openSays(made({ start: startWith({ text: 'It has its ducts.', actions: [asks()] }) }));
    widths(side);
    const opener = find('Delete zone');
    await twice(opener);
    equal([presses(), get('.card')?.matches(':modal')], [[], true]);
    equal(covers(find('Delete'), opener), true);
    // The next click is another one, and answers.
    await click(find('Delete'));
    equal([get('.card'), presses()], [null, [[41, true]]]);
  }
});

test('A double click on the yes presses nothing behind', async () => {
  const { get, find, widths, presses } = await openSays(made({ start: startWith({ text: 'It has its ducts.', actions: [asks(), button(31, 'Run it')] }) }));
  widths(200);
  await click(find('Delete zone'));
  const yes = find('Delete');
  equal(covers(find('Run it'), yes), true);
  await twice(yes);
  equal([get('.card'), presses()], [null, [[41, true]]]);
  await click(find('Run it'));
  equal(presses(), [[31, false]]);
});

test('A double click on a close closes one banner', async () => {
  const { find, say, words, presses } = await openSays(made({ banners: [banner('a'), banner('b')] }));
  await twice(find('Close'), () => say(made({ banners: [banner('b')] })));
  equal([words(), presses()], [['Words of b'], [[597, false]]]);
  await click(find('Close'));
  equal(presses(), [[598, false]]);
});

test('After a card a double click is two clicks again', async () => {
  const { page, get, find, presses, box } = await openSays(actions(asks(), button(31, 'Run it')));
  // Opened and closed by keys, with no click between.
  for (let time = 0; time < 3; time++) {
    find('Delete zone').focus();
    await press('Enter');
    await press('Escape');
  }
  await twice(find('Run it'));
  equal(presses(), [[31, false], [31, false]]);
  // A quick click elsewhere is a first one, and so is a finger's.
  await click(find('Delete zone'));
  await click(find('Delete'));
  equal(presses(), [[41, true]]);
  const tap = async (element) => {
    const at = box(element);
    await browser('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: at.x + at.width / 2, y: at.y + at.height / 2 }] });
    await browser('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  };
  await tap(find('Delete zone'));
  await until(() => get('.card') !== null);
  await tap(find('Delete'));
  await until(() => page.sent.length > 0);
  equal([get('.card'), presses()], [null, [[41, true]]]);
});

test('Enter held on a close spares its new words', async () => {
  const { page, find, say, words, active, presses } = await openSays(made({ banners: [banner('a', 'info', { actions: [button(61, 'Show')] })] }));
  const post = page.chrome.webview.postMessage;
  page.chrome.webview.postMessage = (message) => { post(message); say(made({ banners: [banner('a', 'info', { text: 'Other words', close: 700, actions: [button(61, 'Show')] })] })); };
  find('Close').focus();
  await press('Enter', { times: 6 });
  equal([words(), presses(), active() === find('Close')], [['Other words'], [[597, false]], true]);
  await press('Enter');
  equal(presses(), [[700, false]]);
});

test('A press never ends on a button that came since', async () => {
  const banners = (press) => made({ banners: [banner('a', 'info', { close: press + 1, actions: [button(press, 'Try again', { id: 'again' })] })] });
  const starts = (press) => actions(button(press, 'Try again', { id: 'again' }));
  for (const [frame, label] of [[banners, 'Try again'], [banners, 'Close'], [starts, 'Try again']]) {
    const { find, say, box, presses, active } = await openSays(frame(61));
    const at = box(find(label)), x = at.x + at.width / 2, y = at.y + at.height / 2;
    await mouse('mouseMoved', x, y);
    await mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount: 1 });
    say(frame(63));
    await mouse('mouseReleased', x, y, { button: 'left', clickCount: 1 });
    equal([label, presses(), active() === find(label)], [label, [], true]);
    await click(find(label));
    equal(presses(), [[label === 'Close' ? 64 : 63, false]]);
  }
});

test('New words are in one live region', async () => {
  const { get, all, say, said } = await openSays();
  say(made({ banners: [banner('a'), banner('b', 'stop'), banner('c', 'warning')] }));
  equal([said(), all('.banner').map((each) => [each.role, each.ariaLive])], ['Words of aWords of c', [['alert', null], ['status', 'off'], ['status', 'off']]]);
  say(made({ state: 'loading' }));
  await until(() => get('.loading') !== null, 1000);
  equal([said(), get('.loading').ariaLive], ['Loading', 'off']);
});

test('What was said goes after its banner has gone', async () => {
  const { get, all, say, said } = await openSays();
  say(made({ banners: [banner('a'), banner('b')] }));
  const kept = get('.page-said').children[1];
  say(made({ banners: [banner('b')] }));
  // Not at once: they were just said.
  equal(said(), 'Words of aWords of b');
  await until(() => said() === 'Words of b', 3000);
  equal(all('.page-said > p')[0] === kept, true);
  // Closed and shown again before that, it is said again and stays.
  say(made());
  say(made({ banners: [banner('b')] }));
  await later(1200);
  equal(said(), 'Words of b');
});

test('A page of another project is another page', async () => {
  const frame = (project, fields) => made(fields, { open: { ...full.open, project } });
  const { get, say, said } = await openSays(frame('project-1', { banners: [banner('a')] }));
  const first = get('.banner');
  say(frame('project-2', { state: 'loading', banners: [banner('a'), banner('b')] }));
  equal([first.isConnected, get('.page-body').hidden, said()], [false, true, '']);
});

test('An answer whose opener is covered goes to the page', async () => {
  const { get, say, presses, cell, inRoom } = await openSays();
  say(made({ main: asks(41, { key: 'Ctrl+D' }) }));
  cell();
  await press('Ctrl+d');
  say(made({ state: 'loading', main: asks(41, { key: 'Ctrl+D' }) }));
  await press('Escape');
  equal([get('.card'), presses(), inRoom()], [null, [], true]);
});
