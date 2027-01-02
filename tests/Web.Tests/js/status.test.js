import { test, equal, until, click, mouse } from './run.js';
import { openPage } from './page.js';
import { resize } from './drawing.js';
import { full } from './frame.data.js';

// The status line of the built page. It has the window's width here, so a test says how wide the line is by the window.
const item = (id, text, tone = 'neutral', more = {}) => ({ id, text, tone, opensPage: null, opensTab: null, action: null, ...more });
const action = (press, more = {}) => ({ id: `a${press}`, press, label: 'Calculate', glyph: null, emphasis: 'secondary', on: true, why: null, confirm: null, key: null, ...more });

async function openStatus(items, width = 600) {
  const page = await openPage(width, 400);
  const get = (selector) => page.document.querySelector(selector), all = (selector) => [...page.document.querySelectorAll(selector)];
  const theme = (contrast) => page.say({ t: 'theme', v: 1, id: contrast ? 'contrast' : 'clay.light', dark: false, contrast, values: { '--color-muted-foreground': 'rgb(1, 1, 1)', '--color-info': 'rgb(2, 2, 2)',
    '--color-warning': 'rgb(3, 3, 3)', '--color-destructive-600': 'rgb(4, 4, 4)', '--color-success': 'rgb(5, 5, 5)', '--color-warning-500': 'rgb(6, 6, 6)', '--color-border': 'rgb(7, 7, 7)' } });
  theme(false);
  const say = (next) => page.say({ ...structuredClone(full), status: structuredClone(next) });
  say(items);
  page.sent.length = 0;
  const shown = () => all('.status-item').filter((each) => each.checkVisibility());
  const cut = (each) => { const words = each.querySelector('.cut'); return words.scrollWidth > words.clientWidth; };
  return { page, get, all, say, theme, shown, cut };
}

test('Each tone has its sign, and words of one colour', async () => {
  const tones = ['neutral', 'info', 'warning', 'error', 'success'];
  const { page, get, theme, shown } = await openStatus(tones.map((tone) => item(tone, tone, tone)), 900);
  const paints = () => shown().map((each) => [each.innerText, page.getComputedStyle(each.querySelector('.cut')).color, each.querySelector('svg') && page.getComputedStyle(each.querySelector('svg')).color]);
  const words = 'rgb(1, 1, 1)', signs = [null, 'rgb(2, 2, 2)', 'rgb(3, 3, 3)', 'rgb(4, 4, 4)', 'rgb(5, 5, 5)'];
  equal(paints(), tones.map((tone, at) => [tone, words, signs[at]]));
  equal(new Set(shown().slice(1).map((each) => each.querySelector('svg').innerHTML)).size, 4);
  theme(true);
  equal(paints(), tones.map((tone, at) => [tone, words, at === 0 ? null : words]));
  const line = get('.status'), at = line.getBoundingClientRect();
  equal(page.getComputedStyle(line).borderTopWidth, '0px');
  // Where the line stood is a pixel of room, so nothing moved with it.
  const first = shown()[0].getBoundingClientRect();
  equal(first.top + first.height / 2 - at.top, 20.5);
  equal([line.getAttribute('role'), line.ariaLabel, line.ariaLive, at.height, at.bottom, line.parentElement.className], ['group', 'Status', 'polite', 40, 400, 'page']);
  // At the end, in the message's order.
  equal(shown().at(-1).getBoundingClientRect().right, 892);
});

test('An item presses, opens, or is words', async () => {
  const { page, get, shown, say } = await openStatus([item('w', 'Words'), item('p', 'To a page', 'info', { opensPage: 'losses' }), item('t', 'To a tab', 'error', { opensTab: 'issues' }), item('a', 'Calculate · now', 'neutral', { action: action(31) })], 900);
  const [words, toPage, toTab, does] = shown();
  equal(shown().map((each) => [each.tagName, each.ariaLabel, each.dataset.tip]), [['SPAN', null, 'Words'], ['BUTTON', 'To a page', 'To a page'], ['BUTTON', 'To a tab', 'To a tab'], ['BUTTON', 'Calculate · now', 'Calculate · now']]);
  for (const each of [words, toPage, toTab, does]) await click(each);
  // The window takes a tab with no page beside it, and a page with no tab.
  equal(page.sent.splice(0), [{ t: 'open', v: 1, project: 'project-1', page: 'losses', tab: '' }, { t: 'open', v: 1, project: 'project-1', page: '', tab: 'issues' },
    { t: 'press', v: 1, button: 31, confirmed: false }]);
  say([item('a', 'Calculate', 'neutral', { action: action(31, { on: false, why: 'Nothing changed.' }) })]);
  await click(shown()[0]);
  equal([page.sent, shown()[0].ariaDisabled, shown()[0].getAttribute('aria-description')], [[], 'true', 'Nothing changed.']);
  await mouse('mouseMoved', 100, 100);
  await click(shown()[0]);
  await mouse('mouseMoved', 100, 100);
  await mouse('mouseMoved', 860, 380);
  await until(() => get('.tip') !== null);
  equal(get('.tip-reason').textContent, 'Nothing changed.');
});

test('A narrow line keeps the signs and first words', async () => {
  const items = [item('ok', 'No errors', 'success', { opensTab: 'issues' }), item('saved', 'Saved', 'success'), item('a', 'Calculate · inputs changed · twice', 'neutral', { action: action(31) }),
    item('n', 'Run', 'neutral', { action: action(32) })];
  const { page, shown } = await openStatus(items, 520);
  const seen = () => shown().map((each) => {
    const words = each.querySelector('.cut'), dot = each.querySelector('.status-dot');
    return [words.getBoundingClientRect().width > 1 ? words.innerText : '', each.querySelector('svg')?.getBoundingClientRect().width ?? 0, dot?.checkVisibility() ? dot.getBoundingClientRect().width : 0];
  });
  const names = () => shown().map((each) => each.ariaLabel ?? each.querySelector('.cut').textContent);
  const whole = [['No errors', 16, 0], ['Saved', 16, 0], ['Calculate · inputs changed · twice', 0, 0], ['Run', 0, 0]];
  const signs = [['', 16, 0], ['', 16, 0], ...whole.slice(2)], short = [['', 16, 0], ['', 16, 0], ['Calculate', 0, 6], ['Run', 0, 0]];
  for (const [width, wanted] of [[520, whole], [519, signs], [420, signs], [419, short], [520, whole]]) {
    await resize(page, width, 400);
    equal([width, seen(), names()], [width, wanted, items.map(({ text }) => text)]);
  }
  await resize(page, 419, 400);
  const calculate = shown().at(-2), dot = calculate.querySelector('.status-dot');
  equal([page.getComputedStyle(dot).backgroundColor, dot.getBoundingClientRect().right < calculate.querySelector('.cut').getBoundingClientRect().left], ['rgb(6, 6, 6)', true]);
  // Its own width and not the window's: the pane takes the rest.
  await resize(page, 900, 400);
  page.say({ t: 'widths', v: 1, sidebar: { width: 0, over: false, edge: null }, pane: { width: 481, left: false, expanded: false, edge: null } });
  equal(seen(), short);
  page.say({ t: 'widths', v: 1, sidebar: { width: 0, over: false, edge: null }, pane: { width: 480, left: false, expanded: false, edge: null } });
  equal(seen(), signs);
});

test('Words give way before a button does', async () => {
  const { page, get, shown, cut } = await openStatus([item('c', 'Calculate · inputs changed', 'neutral', { action: action(31) }), item('e', '1 error · 2 warnings', 'error', { opensTab: 'issues' }), item('s', 'Saved Level 3 ducts - D-01 - Sheet 2.pdf.')]);
  for (const width of [600, 320]) {
    await resize(page, width, 400);
    const [calculate, errors, saved] = shown(), line = get('.status').getBoundingClientRect();
    equal([width, calculate.innerText.startsWith('Calculate'), calculate.getBoundingClientRect().left >= line.left + 8, saved.getBoundingClientRect().right <= line.right - 8], [width, true, true, true]);
    equal([width, cut(calculate), errors.innerText, cut(errors)], [width, false, '1 error · 2 warnings', false]);
    equal([width, cut(saved)], [width, width === 320]);
  }
  // A sign that is words is never cut away.
  equal(errorsSign(get), 16);
});
const errorsSign = (get) => get('[data-tone="error"] > svg').getBoundingClientRect().width;

test('Save, calculate and warnings fit beside a pane', async () => {
  const { shown, cut } = await openStatus([
    item('s', 'Unsaved changes', 'neutral', { action: action(30) }),
    item('c', 'Calculate · inputs changed', 'neutral', { action: action(31) }),
    item('w', '31 warnings', 'warning', { opensTab: 'issues' }),
  ], 320);
  equal(shown().map(cut), [false, false, false]);
});

test('Two long buttons share what is missing', async () => {
  const long = 'A very long state of the project that no window has room for';
  const { get, shown } = await openStatus([item('w', 'Words'), item('i', 'Words with a sign', 'info'), item('p', long, 'warning', { opensPage: 'losses' }), item('t', long, 'error', { opensTab: 'issues' })], 320);
  const line = get('.status').getBoundingClientRect(), [, words, page, tab] = shown();
  equal([words.getBoundingClientRect().width, Math.round(page.getBoundingClientRect().width - tab.getBoundingClientRect().width), tab.getBoundingClientRect().right <= line.right - 8, shown()[0].getBoundingClientRect().left >= line.left + 8], [32, 0, true, true]);
});

test('A new line leaves the body and the focus alone', async () => {
  const { page, get, say, shown } = await openStatus([item('a', 'Calculate', 'neutral', { action: action(31) })]);
  const cell = Object.assign(page.document.createElement('input'), { id: 'cell', value: '12' });
  get('.page-body').append(cell);
  cell.focus();
  let changes = 0;
  new page.MutationObserver((list) => { changes += list.length; }).observe(get('.page-body'), { subtree: true, childList: true, attributes: true, characterData: true });
  say([item('a', 'Calculate · inputs changed', 'neutral', { action: action(41) }), item('n', '1 error', 'error')]);
  await new Promise((resolve) => setTimeout(resolve, 0));
  equal([shown().slice(-2).map((each) => each.innerText), changes, page.document.activeElement === cell], [['Calculate · inputs changed', '1 error'], 0, true]);
  // The same item with a new number is the same button, and keeps the focus.
  const button = shown().at(-2);
  button.focus();
  say([item('a', 'Calculating', 'neutral', { action: action(51) })]);
  equal([page.document.activeElement === button, button.ariaLabel], [true, 'Calculating']);
  await click(button);
  equal(page.sent.map(({ button: number }) => number), [51]);
});
