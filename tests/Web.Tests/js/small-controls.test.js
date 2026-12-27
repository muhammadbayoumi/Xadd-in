import { test, equal, click, press, open, mouse } from './run.js';

const looks = ['clay.light', 'clay.dark', 'supabase.light', 'supabase.dark', 'contrast'];
async function controls(look = looks[0]) {
  const page = await open('/tests/small-controls.html');
  await mouse('mouseMoved', 1, 1);
  const doc = page.document, root = doc.documentElement;
  root.dataset.theme = look;
  const roles = ['background', 'foreground', 'border', 'ring', 'muted', 'control-raised', 'accent', 'tertiary',
    'primary', 'primary-foreground', 'border-control-hover', 'tertiary-foreground', 'brand-400', 'brand-500', 'brand-fill-foreground'];
  roles.forEach((key, i) => root.style.setProperty('--color-' + key, 'rgb(' + (10 + i) + ', 20, 30)'));
  if (look === 'contrast') {
    for (const key of ['accent', 'tertiary']) root.style.setProperty('--color-' + key, 'Highlight');
    root.style.setProperty('--color-foreground', 'CanvasText');
    root.style.setProperty('--color-muted', 'Canvas');
  }
  const { smallControls, setCount } = await page.eval("import('/source/controls/small-controls.js')");
  const changes = [];
  const dispose = smallControls(doc);
  doc.addEventListener('change', e => changes.push(e.target.id));
  const get = id => doc.getElementById(id);
  const state = id => get(id).getAttribute(get(id).role === 'tab' ? 'aria-selected' : 'aria-checked');
  const focuses = () => doc.activeElement.id;
  return { get, state, focuses, changes, setCount, dispose, page };
}

test('Click and Space change a named switch once', async () => {
  const { get, state, changes, dispose } = await controls();
  equal([get('motion').role, get('motion').textContent, state('motion')], ['switch', 'Motion', 'false']);
  await click(get('motion'));
  equal(state('motion'), 'true');
  await press(' ');
  equal(state('motion'), 'false');
  equal(changes, ['motion', 'motion']);
  dispose();
  await click(get('motion'));
  equal(state('motion'), 'false');
});

test('Clicking the label sets a mixed check box', async () => {
  const { get, state, changes } = await controls();
  equal([get('names').role, state('names')], ['checkbox', 'mixed']);
  await click(get('names').firstElementChild);
  equal(state('names'), 'true');
  await press(' ');
  equal(state('names'), 'false');
  await click(get('names'));
  equal([state('names'), changes], ['true', ['names', 'names', 'names']]);
});

test('An inactive choice keeps its name and reason', async () => {
  const { get, state, changes, focuses } = await controls();
  for (const id of ['locked', 'fixed', 'light', 'notes', 'issues']) {
    const button = get(id);
    button.setAttribute('aria-disabled', 'true');
    const before = state(id);
    let clicks = 0;
    button.addEventListener('click', () => clicks++);
    await click(button);
    button.focus();
    await press(' ');
    await press('Enter');
    equal([id, focuses(), state(id), clicks], [id, id, before, 0]);
  }
  equal([get('locked').ariaDescription, changes], ['Set by Windows', []]);
});

test('Arrows and clicks choose one labelled icon', async () => {
  const { get, state, changes, focuses } = await controls();
  const ids = ['system', 'light', 'dark'];
  equal(ids.map(id => get(id).ariaLabel), ['Same as Windows', 'Light', 'Dark']);
  equal(ids.map(id => get(id).tabIndex), [0, -1, -1]);
  get('system').focus();
  await press('ArrowLeft');
  equal([focuses(), ids.map(state)], ['dark', ['false', 'false', 'true']]);
  await press('ArrowDown');
  equal(focuses(), 'system');
  await click(get('light').firstElementChild);
  await click(get('light'));
  equal([ids.map(state), changes], [['false', 'true', 'false'], ['dark', 'system', 'light']]);
  equal(ids.map(id => get(id).tabIndex), [-1, 0, -1]);
});

test('Two words form an independent radio group', async () => {
  const { get, state, focuses } = await controls();
  get('wide').focus();
  await press('ArrowUp');
  equal([state('auto'), state('wide'), state('system'), focuses()], ['true', 'false', 'true', 'auto']);
  await press('ArrowRight');
  equal([state('wide'), focuses()], ['true', 'wide']);
});

test('Tabs have one stop and show the selected panel', async () => {
  const { get, state, focuses, changes } = await controls();
  const tabs = ['view', 'notes', 'other'];
  const check = chosen => {
    equal(tabs.map(id => get(id).tabIndex), tabs.map(id => id === chosen ? 0 : -1));
    equal(tabs.map(state), tabs.map(id => String(id === chosen)));
    equal(tabs.map(id => get(get(id).getAttribute('aria-controls')).hidden), tabs.map(id => id !== chosen));
  };
  check('view');
  get('wide').focus();
  await press('Tab');
  for (const [key, id] of [['End', 'other'], ['Home', 'view'], ['ArrowRight', 'notes'], ['ArrowLeft', 'view']]) {
    await press(key);
    equal(focuses(), id);
    check(id);
  }
  await click(get('other'));
  check('other');
  await press('Tab');
  equal([focuses(), changes], ['issues', ['other', 'view', 'notes', 'view', 'other']]);
});

test('Arrows skip inactive options without looping', async () => {
  const { get, state, focuses } = await controls();
  for (const ids of [['view', 'notes', 'other'], ['system', 'light', 'dark']]) {
    get(ids[1]).setAttribute('aria-disabled', 'true');
    get(ids[0]).focus();
    await press('ArrowRight');
    equal([focuses(), state(ids[2])], [ids[2], 'true']);
    get(ids[0]).setAttribute('aria-disabled', 'true');
    await press('ArrowRight');
    equal(focuses(), ids[2]);
  }
});

test('The count hides zero and speaks the full number', async () => {
  const { get, setCount } = await controls();
  const badge = get('count');
  for (const [value, words] of [[1, '1'], [99, '99'], [100, '99+'], [376, '99+'], [0, '']]) {
    setCount(badge, value);
    equal([badge.textContent, badge.checkVisibility(), badge.tabIndex], [words, value > 0, -1]);
    equal(badge.ariaLabel, value ? String(value) : null);
  }
});

test('Every look keeps the focus and selection visible', async () => {
  for (const look of looks) {
    const { get, page, setCount } = await controls(look);
    setCount(get('count'), 7);
    for (const id of ['motion', 'locked', 'names', 'fixed', 'system', 'wide', 'view', 'issues']) {
      await press('Tab');
      const style = page.getComputedStyle(get(id));
      equal([look, page.document.activeElement.id, parseFloat(style.outlineWidth) > 0], [look, id, true]);
    }
    const style = (id, pseudo) => page.getComputedStyle(get(id), pseudo);
    equal(style('view').textDecorationLine, 'underline');
    equal(style('notes').textDecorationLine, 'none');
    equal(style('system').borderTopStyle, 'solid');
    equal(style('light').borderTopColor === style('system').borderTopColor, false);
    equal(style('count').display === 'none', false);
    if (look === 'contrast') {
      const probe = page.document.createElement('span');
      page.document.body.append(probe);
      probe.style.color = 'HighlightText';
      equal(style('system').color, page.getComputedStyle(probe).color);
      probe.style.color = 'GrayText';
      equal([style('locked').color, style('fixed').color], Array(2).fill(page.getComputedStyle(probe).color));
    }
    const at = get('motion').getBoundingClientRect();
    const fill = () => style('motion', '::before').backgroundColor;
    const rest = fill();
    await mouse('mouseMoved', at.x + 5, at.y + 5);
    const hover = fill();
    await mouse('mousePressed', at.x + 5, at.y + 5, { button: 'left', buttons: 1, clickCount: 1 });
    equal([look, rest !== hover, fill() !== hover || style('motion', '::before').borderTopStyle === 'double'], [look, true, true]);
    await mouse('mouseReleased', at.x + 5, at.y + 5, { button: 'left', clickCount: 1 });
    if (look !== 'contrast') {
      const checked = fill();
      await mouse('mouseMoved', 1, 1);
      equal([look, checked !== hover, fill() !== rest], [look, true, true]);
    }
  }
});
