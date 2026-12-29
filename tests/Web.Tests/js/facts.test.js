import { equal, mouse, press, test, until } from './run.js';
import { openPage } from './page.js';
import { frame } from './frame.data.js';
import { values, words, guide } from './facts.data.js';

const details = { ...frame, open: { ...frame.open, tab: 'details' },
  tabs: [...frame.tabs, { id: 'details', title: 'Details' }, { id: 'help', title: 'Help' }] };
const rows = n => Array.from({ length: n }, (_, i) => ({ name: 'Name ' + i, value: String(i), now: false }));
const section = { title: null, card: false, note: null, words: false, sketches: [], facts: rows(11) };
const facts = { t: 'facts', v: 1, project: frame.open.project, tab: 'details', title: 'Dimensions',
  none: null, sections: [section] };
const panel = page => page.document.querySelector('.pane [role=tabpanel]:not([hidden])');

async function open(width = 332) {
  const page = await openPage(1100, 640);
  page.say({ t: 'widths', v: 1, sidebar: { width: 0, over: false, edge: null },
    pane: { width, expanded: false, left: false, edge: null } });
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
  page.say({ ...facts, tab: 'help', sections: [
    { ...section, words: true, card: true, facts: [list[2]] }, { ...section, words: true, title: 'Columns', facts: list }] });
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
  const about = name => ({ ...facts, tab: 'help', title: 'About Type',
    sections: [{ ...section, words: true, facts: rows(80).map(fact => ({ ...fact, name: name + fact.name })) }] });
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
  equal([box.querySelector('section').dataset.words, box.querySelector('dt').textContent, box.querySelector('dd').textContent, box.querySelector('h3')], ['true', 'Type', 'Choose a type.', null]);
});

const sketch = guide.sections[0].sketches[0];

// Oxygen background, foreground, muted foreground, drawing structure, border and raised control.
const looks = {
  'clay.light': ['#faf9f5', '#141413', '#3d3d3a', '#2b2b2b', '#1f1e1d26', '#ffffff'],
  'clay.dark': ['#262624', '#faf9f5', '#c2c0b6', '#faf9f5', '#dedcd126', '#30302e'],
  'supabase.light': ['#fdfdfd', '#030303', '#464646', '#2b2b2b', '#03030315', '#ffffff04'],
  'supabase.dark': ['#131413', '#edefee', '#bcbdbc', '#edefee', '#eeefee13', '#ffffff05'],
  contrast: ['Canvas', 'CanvasText', 'CanvasText', 'CanvasText', 'CanvasText', 'Canvas'],
};

function showGuide(page, id) {
  const [ground, ink, muted, edge, border, raised] = looks[id];
  page.say({ t: 'theme', v: 1, id, dark: id.endsWith('.dark'), contrast: id === 'contrast', values: {
    '--color-background': ground, '--color-foreground': ink, '--color-muted-foreground': muted,
    '--drawing-structure': edge, '--color-border': border, '--color-control-raised': raised } });
  page.say({ ...guide, project: frame.open.project, tab: 'details' });
}

test('Guide contrast in each look', async () => {
  const page = await open();
  function luminance(rgb) {
    const [r, g, b] = rgb.match(/\d+/g).map(n => n / 255).map(v => v <= .04045 ? v / 12.92 : ((v + .055) / 1.055) ** 2.4);
    return .2126 * r + .7152 * g + .0722 * b;
  }
  for (const id of Object.keys(looks)) {
    showGuide(page, id);
    const style = selector => page.getComputedStyle(panel(page).querySelector(selector));
    const ground = luminance(page.getComputedStyle(page.document.documentElement).backgroundColor);
    const ratio = colour => (Math.max(ground, luminance(colour)) + .05) / (Math.min(ground, luminance(colour)) + .05);
    const line = style('path');
    equal([id, ratio(style('figcaption').color) >= 4.5, ratio(style('text').fill) >= 4.5,
      ratio(line.stroke) >= 3, Math.round(parseFloat(line.strokeWidth) * 96 / 25.4 * 10)], [id, true, true, true, 9]);
  }
});

test('A guide keeps the standard colours', async () => {
  const page = await open();
  page.say({ t: 'theme', v: 1, id: 'clay.light', dark: false, contrast: false, values: { '--drawing-structure': 'rgb(1, 1, 1)', '--standard-structure': 'rgb(2, 2, 2)' } });
  page.say({ ...guide, project: frame.open.project, tab: 'details' });
  const line = () => page.getComputedStyle(panel(page).querySelector('.guides path')).stroke;
  equal([line(), page.getComputedStyle(panel(page)).getPropertyValue('--drawing-structure')], ['rgb(2, 2, 2)', 'rgb(1, 1, 1)']);
  // Each part of the steel that a user can colour, on the sketch and beside it.
  const steel = ['bar', 'bar-1', 'bar-2', 'bar-3', 'bar-4', 'spiral', 'ring'];
  const values = Object.fromEntries(steel.flatMap((role) => [['--drawing-' + role, 'chosen'], ['--standard-' + role, 'own-' + role]]));
  page.say({ t: 'theme', v: 1, id: 'clay.light', dark: false, contrast: false, values });
  const on = (element, role) => page.getComputedStyle(element).getPropertyValue('--drawing-' + role);
  for (const role of steel) equal([on(panel(page).querySelector('.guides'), role), on(panel(page), role)], ['own-' + role, 'chosen']);
  // The next look leaves nothing of it.
  page.say({ t: 'theme', v: 1, id: 'clay.light', dark: false, contrast: false, values: { '--drawing-structure': 'rgb(3, 3, 3)' } });
  equal(line(), 'rgb(3, 3, 3)');
});

test('A guide alone and two looks in order', async () => {
  const page = await open();
  page.say({ ...facts, sections: [...guide.sections, { ...section, title: 'Size', sketches: [sketch], note: 'Note' }] });
  const [alone, help, mixed] = panel(page).querySelectorAll('section');
  equal([alone.querySelector('dl'), alone.querySelector('figcaption').textContent], [null, sketch.caption]);
  equal([...mixed.children].map(e => e.tagName), ['H3', 'DIV', 'DL', 'P']);
  equal(page.getComputedStyle(mixed.querySelector('dd')).textAlign, 'end');
  equal(help.querySelector('dd').offsetTop > help.querySelector('dt').offsetTop, true);
});

test('A guide starts where the words start', async () => {
  const page = await open(332);
  page.say({ ...guide, project: frame.open.project, tab: 'details' });
  const box = panel(page), left = e => box.querySelector(e).getBoundingClientRect().left;
  equal([left('figcaption'), left('svg')], [left('h2'), left('h2')]);
});

test('Fixed guides wrap without sideways scroll', async () => {
  for (const width of [560, 300, 280]) {
    const page = await open(width);
    page.say({ ...facts, sections: [{ ...section, sketches: [sketch, sketch], facts: rows(80) }] });
    const box = panel(page), [a, b] = [...box.querySelectorAll('svg')].map(e => e.getBoundingClientRect());
    equal([a.width, a.height, a.top === b.top, box.scrollWidth], [240, 128, width === 560, box.clientWidth]);
  }
});

test('The widest guide fits the narrowest pane', async () => {
  const page = await open(280);
  const wide = { ...sketch, width: 280, svg: sketch.svg.replace('0 0 63.5 ', '0 0 74.083 ') };
  page.say({ ...facts, sections: [{ ...section, sketches: [wide], facts: rows(80) }] });
  const box = panel(page), bounds = box.getBoundingClientRect(), svg = box.querySelector('svg').getBoundingClientRect();
  equal([svg.width, svg.left >= bounds.left + box.clientLeft, svg.right <= bounds.left + box.clientLeft + box.clientWidth,
    box.scrollWidth], [280, true, true, box.clientWidth]);
  box.scrollTop = 100;
  equal(box.scrollTop, 100);
});

test('Guide text changes in place and takes no input', async () => {
  const page = await open(), label = 'عرض <b>';
  const show = item => page.say({ ...facts, sections: [{ ...section, sketches: [item], facts: rows(80) }] });
  show(sketch);
  const box = panel(page);
  box.scrollTop = 100;
  show({ ...sketch, caption: label, svg: sketch.svg.replace('Width', 'عرض &lt;b&gt;') });
  const svg = box.querySelector('figure svg[role=img]');
  equal([box.scrollTop, box.querySelector('figcaption').textContent, svg.querySelector('text').textContent], [100, label, label]);
  equal([svg.getAttribute('aria-label'), page.getComputedStyle(svg).pointerEvents], [sketch.says, 'none']);
  box.focus();
  await press('Tab');
  equal(box.querySelector('figure').contains(page.document.activeElement), false);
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

test('A cut tab says its name to pointer and keys', async () => {
  const page = await open(280), title = 'Details of the current selection and its measurements';
  page.say({ ...details, tabs: [{ id: 'details', title }] });
  const tab = page.document.querySelector('.pane [role=tab]');
  equal(tab.firstElementChild.scrollWidth > tab.firstElementChild.clientWidth, true);
  const tip = () => page.document.querySelector('[role=tooltip]:popover-open')?.textContent ?? '';
  const box = tab.getBoundingClientRect();
  await mouse('mouseMoved', box.x + box.width / 2, box.y + box.height / 2);
  await until(() => tip() === title);
  await mouse('mouseMoved', 5, 600);
  await until(() => tip() === '');
  await press('Tab');
  tab.focus();
  await until(() => tip() === title);
});
