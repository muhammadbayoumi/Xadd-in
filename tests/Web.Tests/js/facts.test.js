import { equal, test } from './run.js';
import { openPage } from './page.js';
import { frame } from './frame.data.js';

const details = { ...frame, open: { ...frame.open, tab: 'details' },
  tabs: [...frame.tabs, { id: 'details', title: 'Details' }, { id: 'help', title: 'Help' }] };
const rows = n => Array.from({ length: n }, (_, i) => ({ name: 'Name ' + i, value: String(i), now: false }));
const section = { title: null, card: false, note: null, facts: rows(11) };
const facts = { t: 'facts', v: 1, project: frame.open.project, tab: 'details', title: 'Dimensions',
  none: null, words: false, sections: [section] };
const panel = page => page.document.querySelector('.pane [role=tabpanel]:not([hidden])');

async function open() {
  const page = await openPage(1100, 640);
  page.say({ t: 'widths', v: 1, sidebar: { width: 0, over: false, edge: null },
    pane: { width: 332, expanded: false, left: false, edge: null } });
  page.say(details);
  return page;
}

test('Eleven values line up and a long one wraps', async () => {
  const page = await open();
  page.say(facts);
  const box = panel(page), values = [...box.querySelectorAll('dl dd')];
  equal(values.length, 11);
  equal(values.every(v => v.getBoundingClientRect().right === values[0].getBoundingClientRect().right &&
    page.getComputedStyle(v).textAlign === 'end'), true);
  equal([box.scrollHeight, box.scrollWidth], [box.clientHeight, box.clientWidth]);
  const height = values[0].offsetHeight;
  page.say({ ...facts, sections: [{ ...section, facts: [{ ...rows(1)[0], value: 'W'.repeat(60) }] }] });
  equal([box.querySelector('dd').offsetHeight > height, box.scrollWidth], [true, box.clientWidth]);
});

test('Help marks the third of nine under the card', async () => {
  const page = await open(), list = rows(9);
  list[2].now = true;
  page.say({ ...facts, tab: 'help', words: true, sections: [
    { ...section, card: true, facts: [list[2]] }, { ...section, title: 'Columns', facts: list }] });
  equal(panel(page), null);
  page.say({ ...details, open: { ...details.open, tab: 'help' } });
  const box = panel(page), [card, all] = box.querySelectorAll('dl'), names = all.querySelectorAll('dt');
  equal([page.getComputedStyle(card).borderTopWidth, box.querySelector('h3').textContent, names.length], ['1px', 'Columns', 9]);
  equal(all.querySelector('[aria-current=true] dt') === names[2], true);
  equal(names[2].nextElementSibling.getBoundingClientRect().top >= names[2].getBoundingClientRect().bottom, true);
});

test('Updates keep scroll and focus until a new title', async () => {
  const page = await open(), list = rows(80), tab = page.document.querySelector('.pane [aria-selected=true]');
  tab.focus();
  const send = title => page.say({ ...facts, title, sections: [{ ...section, facts: list }] });
  send('First');
  const box = panel(page);
  equal(box.tabIndex, 0);
  box.scrollTop = 100;
  list[0].value = 'Changed';
  send('First');
  equal([panel(page).scrollTop, panel(page).querySelector('dd').textContent], [100, 'Changed']);
  send('Second');
  equal([panel(page).scrollTop, page.document.activeElement === tab], [0, true]);
});

test('Only the open project shows its empty message', async () => {
  const page = await open();
  page.say({ ...facts, project: 'other' });
  equal(panel(page), null);
  page.say({ ...facts, none: 'Choose a row', sections: [] });
  const box = panel(page);
  equal([box.querySelector('h2').textContent, box.querySelector('.empty p').textContent], [facts.title, 'Choose a row']);
});

test('All fact fields are plain text', async () => {
  const page = await open(), text = '<img src=x onerror=alert(1)>';
  page.say({ ...facts, title: text, sections: [{ ...section, note: text, facts: [{ name: text, value: text, now: false }] }] });
  equal([panel(page).querySelector('img'), panel(page).textContent], [null, text.repeat(4)]);
});
