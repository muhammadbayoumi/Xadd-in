import { equal, mouse, press, test, until } from './run.js';
import { openPage } from './page.js';
import { frame } from './frame.data.js';
import { values, words } from './facts.data.js';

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

test('Help keeps its place until its list is another', async () => {
  const page = await open(), help = { ...details, open: { ...details.open, tab: 'help' } };
  const about = name => ({ ...facts, tab: 'help', title: 'About Type', words: true,
    sections: [{ ...section, facts: rows(80).map(fact => ({ ...fact, name: name + fact.name })) }] });
  page.say(help);
  page.say(about('Bar '));
  panel(page).scrollTop = 200;
  page.say(frame);
  equal(panel(page), null);
  page.say(help);
  page.say(about('Bar '));
  equal([panel(page).scrollTop, panel(page).ariaLabel], [200, 'Help']);
  page.say(about('Spiral '));
  equal(panel(page).scrollTop, 0);
});

test('The scrollbar takes no focus and Tab shows a ring', async () => {
  const page = await open(), tab = page.document.querySelector('.pane [aria-selected=true]');
  page.say({ ...facts, sections: [{ ...section, facts: rows(80) }] });
  tab.focus();
  const box = panel(page), { right, bottom } = box.getBoundingClientRect(), x = right - 4;
  // Pressed until it answers: on a busy computer the browser can still have the picture without the scrollbar.
  await until(async () => {
    for (const type of ['mousePressed', 'mouseReleased']) await mouse(type, x, bottom - 24, { button: 'left', clickCount: 1 });
    return box.scrollTop > 0;
  });
  equal([box.clientWidth < box.offsetWidth, page.document.activeElement === tab], [true, true]);
  page.document.documentElement.style.setProperty('--color-ring', 'rgb(1, 2, 3)');
  await press('Tab');
  const { outlineWidth, outlineStyle, outlineColor } = page.getComputedStyle(box);
  equal([page.document.activeElement === box, outlineWidth, outlineStyle, outlineColor], [true, '2px', 'solid', 'rgb(1, 2, 3)']);
});

test('The messages that the window sends are drawn', async () => {
  const page = await open(), { project } = frame.open;
  page.say({ ...values, project, tab: 'details' });
  const box = panel(page);
  equal([box.querySelector('h2').textContent, box.querySelector('h3').textContent, box.querySelector('[data-card] [aria-current] dd').textContent,
    box.querySelector('section > p').textContent], ['Details', 'Pile', '<b>P1</b>', 'Selected row.']);
  page.say({ ...words, project, tab: 'details' });
  equal([box.dataset.words, box.querySelector('dt').textContent, box.querySelector('dd').textContent, box.querySelector('h3')], ['true', 'Type', 'Choose a type.', null]);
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
