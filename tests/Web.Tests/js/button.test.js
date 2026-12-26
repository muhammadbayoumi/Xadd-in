import { test, equal, open, click, mouse, press } from './run.js';

// The button alone: its style sheet, its script and the looks' variables, on a page of their own. Every colour is made up, so
// a colour that is seen here came from the role it is named for.
const roles = { card: 'rgb(1, 1, 1)', accent: 'rgb(2, 2, 2)', tertiary: 'rgb(3, 3, 3)', muted: 'rgb(4, 4, 4)', foreground: 'rgb(5, 5, 5)',
  'muted-foreground': 'rgb(6, 6, 6)', 'tertiary-foreground': 'rgb(7, 7, 7)', primary: 'rgb(8, 8, 8)', 'brand-fill-foreground': 'rgb(9, 9, 9)',
  'brand-400': 'rgb(10, 10, 10)', 'brand-500': 'rgb(11, 11, 11)', 'brand-600': 'rgb(12, 12, 12)', 'brand-default': 'rgb(13, 13, 13)',
  'border-control-hover': 'rgb(14, 14, 14)', ring: 'rgb(15, 15, 15)', border: 'rgb(16, 16, 16)' };
const clear = 'rgba(0, 0, 0, 0)';

async function openButtons(look = 'clay.light') {
  const page = await open('/tests/button.html');
  const root = page.document.documentElement;
  root.dataset.theme = look;
  for (const [role, colour] of Object.entries(roles)) root.style.setProperty('--color-' + role, colour);
  await mouse('mouseMoved', 1, 1);
  const get = (id) => page.document.getElementById(id);
  const style = (id, layer) => page.getComputedStyle(get(id), layer);
  // Off to one side of the middle, so that a press by click() afterwards still moves the pointer.
  const over = (id) => { const at = get(id).getBoundingClientRect(); return mouse('mouseMoved', at.x + 4, at.y + 4); };
  // What the browser makes of one of Windows' own colours.
  page.system = (name) => {
    const probe = page.document.createElement('i');
    probe.style.color = name;
    page.document.body.append(probe);
    const seen = page.getComputedStyle(probe).color;
    probe.remove();
    return seen;
  };
  return { page, get, style, over };
}

test('Each kind has its size, plate and words', async () => {
  const { get, style } = await openButtons();
  const seen = ['page', 'icon', 'quiet', 'add', 'plain'].map((id) => [id, get(id).offsetHeight, style(id).backgroundColor, style(id).color, style(id).borderTopColor]);
  equal(seen, [['page', 30, roles.card, roles.foreground, roles['border-control-hover']], ['icon', 28, clear, roles.foreground, roles.foreground],
    ['quiet', 30, roles.muted, roles.foreground, clear], ['add', 26, clear, roles['muted-foreground'], clear], ['plain', 28, clear, roles.foreground, roles.foreground]]);
  equal([get('icon').offsetWidth, get('icon').firstElementChild.getBoundingClientRect().width], [28, 16]);
});

test('The corner follows the look', async () => {
  const wanted = { 'clay.light': '8px', 'clay.dark': '8px', 'supabase.light': '6px', 'supabase.dark': '6px' };
  for (const [look, corner] of Object.entries(wanted)) equal([look, (await openButtons(look)).style('page').borderTopLeftRadius], [look, corner]);
});

test('The pointer lights each kind', async () => {
  const { style, over } = await openButtons();
  await over('page');
  equal([style('page').backgroundImage, style('page').backgroundColor], [`linear-gradient(${roles.accent}, ${roles.accent})`, roles.card]);
  for (const id of ['icon', 'quiet', 'add', 'plain']) {
    await over(id);
    equal([id, style(id).backgroundColor, style(id).color], [id, roles.accent, id === 'add' ? roles['muted-foreground'] : roles.foreground]);
  }
});

test('An open panel is stronger than the pointer', async () => {
  const { get, style, over } = await openButtons();
  get('icon').setAttribute('aria-pressed', 'true');
  await over('icon');
  equal(style('icon').backgroundColor, roles.tertiary);
  get('icon').setAttribute('aria-pressed', 'false');
  get('icon').setAttribute('aria-expanded', 'true');
  await mouse('mouseMoved', 1, 1);
  equal(style('icon').backgroundColor, roles.accent);
});

test('The main button has its colours in each look', async () => {
  const wanted = {
    'clay.light': [roles.primary, roles['brand-fill-foreground'], clear, '1', roles.primary, '0.9', clear, '0.8'],
    'clay.dark': [roles.primary, roles['brand-fill-foreground'], clear, '1', roles.primary, '0.9', clear, '0.9'],
    'supabase.light': [roles['brand-400'], roles.foreground, roles['brand-500'], '0.75', roles['brand-default'], '0.8', roles['brand-600'], '0.8'],
    'supabase.dark': [roles['brand-500'], roles.foreground, roles['brand-default'], '0.3', roles['brand-default'], '0.5', roles['brand-default'], '0.5'],
  };
  for (const [look, colours] of Object.entries(wanted)) {
    const { get, style, over } = await openButtons(look);
    const fill = style('main', '::before'), edge = style('main', '::after');
    const seen = [fill.backgroundColor, style('main').color, edge.borderTopColor, edge.opacity];
    await over('main');
    seen.push(fill.backgroundColor, fill.opacity, edge.borderTopColor);
    const at = get('main').getBoundingClientRect();
    await mouse('mousePressed', at.x + 4, at.y + 4, { button: 'left', buttons: 1, clickCount: 1 });
    seen.push(fill.opacity);
    await mouse('mouseReleased', at.x + 4, at.y + 4, { button: 'left', clickCount: 1 });
    equal([look, ...seen], [look, ...colours]);
  }
});

test('A button that is off stays plain in every kind', async () => {
  const { get, style, over } = await openButtons();
  const plates = { page: roles.card, icon: clear, main: roles.card, quiet: roles.muted, add: clear, plain: clear };
  for (const [id, plate] of Object.entries(plates)) {
    get(id).setAttribute('aria-disabled', 'true');
    get(id).setAttribute('aria-pressed', 'true');
    await over(id);
    equal([id, style(id).backgroundColor, style(id).backgroundImage, style(id).color], [id, plate, 'none', roles['tertiary-foreground']]);
  }
  equal([style('main', '::before').content, style('main', '::after').content], ['none', 'none']);
});

test('A button that is off keeps the focus, not a press', async () => {
  const { page, get } = await openButtons();
  const { stopPressesWhenOff } = await page.eval("import('/source/controls/button.js')");
  const back = stopPressesWhenOff(page.document);
  let presses = [];
  for (const id of ['off', 'page']) get(id).addEventListener('click', () => presses.push(id));
  await click(get('off'));
  get('off').focus();
  await press('Enter');
  await press(' ');
  equal([presses, page.document.activeElement.id], [[], 'off']);
  await click(get('page'));
  equal(presses, ['page']);
  back();
  await click(get('off'));
  equal(presses, ['page', 'off']);
});

test('The keyboard shows its ring, a press does not', async () => {
  const { page, get, style } = await openButtons();
  await click(get('page'));
  equal(style('page').outlineStyle, 'none');
  await press('Tab');
  equal([page.document.activeElement.id, style('icon').outlineColor, style('icon').outlineWidth, style('icon').outlineOffset], ['icon', roles.ring, '2px', '-2px']);
  await press('Shift+Tab');
  equal([style('page').outlineColor, style('page').outlineWidth, style('page').outlineOffset], [roles.ring, '1px', '2px']);
});

test('The split button is one box with two halves', async () => {
  const { page, get, style, over } = await openButtons();
  const box = page.getComputedStyle(get('split'));
  equal([get('split').offsetHeight, box.borderTopWidth, box.borderTopColor, box.borderTopLeftRadius], [28, '1px', roles.border, '8px']);
  const seen = (id) => [get(id).offsetHeight, style(id).borderLeftWidth, style(id).borderTopLeftRadius, style(id).borderTopRightRadius, style(id).backgroundColor];
  equal([seen('first'), seen('second')], [[26, '0px', '7px', '0px', clear], [26, '1px', '0px', '7px', clear]]);
  equal([get('second').offsetWidth, style('second').borderLeftColor, style('first').paddingLeft], [27, roles.border, '10px']);
  await over('first');
  equal([style('first').backgroundColor, style('second').backgroundColor], [roles.accent, clear]);
  await over('second');
  equal([style('first').backgroundColor, style('second').backgroundColor], [clear, roles.accent]);
  await mouse('mouseMoved', 1, 1);
  for (const [open, other] of [['first', 'second'], ['second', 'first']]) {
    get(open).setAttribute('aria-expanded', 'true');
    equal([style(open).backgroundColor, style(other).backgroundColor], [roles.accent, clear]);
    get(open).setAttribute('aria-expanded', 'false');
  }
});

test('Plain and the split halves have the inner ring', async () => {
  const { page, get, style } = await openButtons();
  get('add').focus();
  for (const id of ['plain', 'first', 'second']) {
    await press('Tab');
    equal([page.document.activeElement.id, style(id).outlineColor, style(id).outlineWidth, style(id).outlineOffset], [id, roles.ring, '2px', '-2px']);
  }
});

test('Every button is at least 24 by 24', async () => {
  const { page } = await openButtons();
  const small = [...page.document.querySelectorAll('.button')].filter((button) => button.offsetWidth < 24 || button.offsetHeight < 24);
  equal(small.map((button) => button.id), []);
});

test('A contrast theme gives every button an edge', async () => {
  const { page, get, style, over } = await openButtons('contrast');
  const edge = (id) => id === 'main' && get(id).getAttribute('aria-disabled') !== 'true' ? style(id, '::after').borderTopColor : style(id).borderTopColor;
  for (const id of ['page', 'main', 'quiet', 'add']) {
    await mouse('mouseMoved', 1, 1);
    const rest = edge(id);
    await over(id);
    equal([id, rest, edge(id)], [id, roles.border, roles['border-control-hover']]);
    get(id).setAttribute('aria-disabled', 'true');
    equal([id, edge(id), style(id).color], [id, page.system('GrayText'), page.system('GrayText')]);
  }
});

test('A contrast theme keeps to Windows own pairs', async () => {
  const { page, get, style, over } = await openButtons('contrast');
  for (const id of ['page', 'icon', 'quiet', 'add', 'plain', 'first']) {
    await over(id);
    equal([id, style(id).color], [id, page.system('HighlightText')]);
  }
  equal([style('off').color, get('off').getAttribute('aria-description')], [page.system('GrayText'), 'Nothing to export yet.']);
});
