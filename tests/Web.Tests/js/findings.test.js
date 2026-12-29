import { keyTimes } from './speed.js';
import { click, equal, press, test, until } from './run.js';
import { openPage } from './page.js';
import { frame } from './frame.data.js';
import { findings } from './findings.data.js';
import { pane } from './pane.data.js';
import { wheel } from './drawing.js';

const message = { ...findings, project: frame.open.project };
const issues = { ...frame, open: { ...frame.open, tab: message.tab } };
const rows = count => Array.from({ length: count }, (_, i) => ({ ...message.rows[0], id: i + 1,
  name: 'Issue ' + (i + 1), kind: ['error', 'warning', 'info'][i % 3], go: i !== 1 }));
const failed = { text: 'Checks failed.', again: 'Check again', off: null };
const checking = { name: 'Checking', slow: 'Still checking', after: 100 };

async function open(count = 3) {
  const page = await openPage(1100, 640), doc = page.document;
  page.say({ t: 'widths', v: 1, sidebar: { width: 0, over: false, edge: null },
    pane: { width: 332, expanded: false, left: false, edge: null } });
  page.say(issues);
  const show = change => page.say({ ...message, rows: rows(count), ...change });
  show({});
  const get = selector => doc.querySelector('.pane ' + selector);
  const row = i => get('li:nth-child(' + i + ') button');
  const sent = () => page.sent.filter(m => m.t === 'choose');
  return { page, doc, show, get, row, sent };
}

test('Guided cards keep the note and go to the field', async () => {
  const { show, get, row, sent, doc } = await open();
  const notice = '1 warning is turned off in Settings.';
  const guided = { ...rows(2)[1], go: true, action: 'Go to setting', place: 'Settings · Stock · Length',
    title: 'Check the length.', lines: ['The unit is missing.', 'Settings · Stock · Length'] };
  show({ rows: [rows(1)[0], guided], notice, note: 'The selected row is missing.', at: 2 });
  equal(doc.activeElement === row(2), true);
  equal(row(2).textContent.includes('Review required'), true);
  equal(row(2).textContent.includes(guided.place), true);
  equal(row(2).textContent.includes(guided.lines[0]), true);
  equal(row(2).textContent.includes(guided.action), true);
  equal(get('.findings').textContent.includes(notice), true);
  await press('Enter');
  equal(sent().at(-1).value, '2');
  show({ rows: [], empty: 'No issues.', notice });
  equal(get('.findings').textContent.includes(notice), true);
  equal(get('.findings li'), null);
});

test('All words and signs fit a narrow pane', async () => {
  const { show, row, get } = await open();
  const text = '<img src=x onerror=alert(1)>', title = 'W'.repeat(300) + text;
  show({ rows: [{ ...rows(1)[0], title, lines: [text], last: [text] }, ...rows(3).slice(1)], note: text });
  const panel = get('[role=tabpanel]:not([hidden])'), first = row(1);
  equal([panel.ariaLabel, get('[role=tablist]').closest('.pane').offsetWidth, panel.querySelector('img')], ['Issues', 332, null]);
  equal([first.textContent, get('.banner p').textContent], [title + text + text, text]);
  equal([first.scrollWidth, first.clientHeight > 200, first.ariaLabel, first.ariaDescription, first.dataset.tip],
    [first.clientWidth, true, 'Issue 1', message.rows[0].spoken, '']);
  equal([1, 2, 3].map(i => row(i).querySelectorAll('svg').length), [2, 1, 2]);
  equal(first.querySelector('svg').getBoundingClientRect().top - first.getBoundingClientRect().top, 12);
});

test('One tab stop visits all rows', async () => {
  const { page, doc, row, sent } = await open();
  row(1).focus();
  await press('ArrowDown');
  equal([doc.activeElement === row(2), row(2).ariaDisabled], [true, 'true']);
  await press('Enter', { times: 3 });
  row(2).click();
  await press('ArrowDown');
  await press('Enter', { times: 3 });
  equal(sent(), [{ t: 'choose', v: 1, project: message.project, tab: message.tab, what: 'finding', value: '3' }]);
  const repeat = new page.KeyboardEvent('keydown', { key: 'Enter', repeat: true, bubbles: true, cancelable: true });
  equal(row(3).dispatchEvent(repeat), false);
  await press(' ');
  await click(row(1));
  equal(sent().map(m => m.value), ['3', '3', '1']);
  equal([1, 2, 3].map(i => row(i).tabIndex), [0, -1, -1]);
});

test('Focus follows the id, its replacement and the tab', async () => {
  const { doc, row, get, show } = await open(30);
  const said = get('[aria-live=polite]'), second = row(2), list = rows(30);
  second.focus();
  list.splice(4, 0, ...list.splice(1, 1));
  show({ rows: list });
  equal([row(5) === second, doc.activeElement === second], [true, true]);
  show({ rows: list.filter(r => r.id !== 2) });
  equal(doc.activeElement === row(5), true);
  for (let i = 0; i < 2; i++) {
    show({ at: 30 });
    equal([doc.activeElement === row(30), row(30).getBoundingClientRect().bottom <= 640], [true, true]);
    row(1).focus();
  }
  show({ rows: [], empty: 'No issues.' });
  equal([doc.activeElement === get('[aria-selected=true]'), said.textContent, get('.empty').textContent], [true, 'No issues.', 'No issues.']);
});

test('A failed retry announces again and yields focus', async () => {
  const { doc, show, get, row, sent } = await open();
  row(1).focus();
  show({ rows: [], failed });
  const retry = () => get('.banner-actions button');
  equal(doc.activeElement === retry(), true);
  await click(retry());
  show({ failed: { ...failed, off: 'Checking again' } });
  equal([retry().ariaDisabled, retry().ariaDescription, doc.activeElement === row(1)], ['true', 'Checking again', true]);
  retry().click();
  equal(sent().map(m => [m.what, m.value]), [['again', '']]);
  const words = get('[role=alert] p');
  show({ failed });
  equal(get('[role=alert] p') !== words, true);
  show({ note: 'Note' });
  await click(get('.banner button'));
  equal(sent().at(-1).what, 'close');
});

test('Only a new check restarts the slow notice', async () => {
  const { show, get } = await open(0);
  show({ checking });
  equal([get('.loading').ariaLabel, get('.loading i:nth-child(6)') !== null, get('.banner')], [checking.name, true, null]);
  show({ checking: { ...checking, after: 10000 } });
  await until(() => get('.banner p')?.textContent === checking.slow);
  await click(get('.banner button'));
  show({ checking });
  equal([get('.banner'), !!get('.loading')], [null, true]);
  show({ empty: 'No issues.' });
  show({ checking });
  await until(() => get('.banner'));
});

test('Tabs keep list position and drawing zoom', async () => {
  const { page, row, get, show } = await open(30);
  page.turned = [];
  page.addEventListener('wheel', event => page.turned.push(event.defaultPrevented));
  row(30).focus();
  const top = row(30).getBoundingClientRect().top;
  page.say(frame);
  page.say(pane);
  page.say({ t: 'drawing', v: 1, room: 'side', parts: [{ caption: '', height: 0, hidden: '',
    svg: '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 60 40" data-most="20000" data-at="0 -40"><path d="M0 0h10"/></svg>' }] });
  const scale = () => get('.drawing > svg').getScreenCTM().a, before = scale();
  await wheel(page, 2, 930, 300);
  const zoom = scale();
  equal(zoom > before, true);
  page.say(issues);
  equal(row(30).getBoundingClientRect().top, top);
  page.say(frame);
  equal(scale(), zoom);
  page.say(issues);
  show({ project: 'other' });
  equal(!!get('[role=tabpanel]:not([hidden]) li'), false);
});

test('Each key paints within 50 ms for 1000 rows', async () => {
  const { doc, row, page } = await open(1000);
  row(1).focus();
  const keys = ['PageDown', 'PageUp', 'End', 'ArrowUp', 'Home'], rounds = [];
  for (let i = 0; i < 3; i++) rounds.push(await keyTimes(page, keys));
  equal(keys.filter((_, i) => Math.min(...rounds.map(times => times[i])) >= 50), []);
  equal(doc.activeElement === row(1), true);
});

test('Contrast follows the pointer for words and signs', async () => {
  const { page, row, doc } = await open();
  page.say({ t: 'theme', v: 1, id: 'contrast', contrast: true, dark: false, values: {} });
  const probe = doc.createElement('span');
  doc.body.append(probe);
  const check = color => {
    probe.style.color = color;
    equal([...row(1).querySelectorAll('span, svg')].every(e => page.getComputedStyle(e).color === page.getComputedStyle(probe).color), true);
  };
  check('CanvasText');
  await click(row(1));
  check('HighlightText');
});

test('Mint light keeps the hovered warning legible', async () => {
  const { page, row } = await open();
  page.say({ t: 'theme', v: 1, id: 'supabase.light', contrast: false, dark: false,
    values: { '--color-warning': '#c08100', '--color-foreground': '#111111' } });
  const warning = row(2).querySelector('svg');
  equal(page.getComputedStyle(warning).color, 'rgb(192, 129, 0)');
  await click(row(2));
  equal(page.getComputedStyle(warning).color, page.getComputedStyle(row(2)).color);
});

test('Scrolled results keep the top issue by id', async () => {
  const { row, show, get } = await open(40);
  const anchor = row(15), list = rows(40);
  anchor.scrollIntoView();
  get('[aria-selected=true]').focus();
  const top = anchor.getBoundingClientRect().top;
  list.splice(25, 0, ...list.splice(14, 1));
  show({ rows: list });
  equal(anchor.getBoundingClientRect().top, top);
});
