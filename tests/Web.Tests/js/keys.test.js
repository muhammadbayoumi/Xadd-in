import { test, equal, until, open, press, hold, type, insert, compose, setClipboard, clipboardText, click } from './run.js';

const nothing = 'Nothing that takes text has the focus.';

// The message an action failed with, or null when it did not.
async function refusal(action) {
  try {
    await action();
    return null;
  } catch (error) {
    return error.message;
  }
}

// keys.html with the focus on the element of that id, and nothing seen yet.
async function keys(id, value = '') {
  const page = await open('keys.html');
  const element = page.document.getElementById(id);
  if (value) element.value = value;
  element.focus();
  page.seen.length = 0;
  return { page, element };
}

// The kept events of those types, each as the fields asked for.
const kept = (page, types, ...fields) => page.seen.filter((event) => types.includes(event.type)).map((event) => fields.map((field) => event[field]));

test('An opened page has the keyboard', async () => {
  const page = await open('keys.html');
  await press('Escape');
  equal(kept(page, ['keydown', 'keyup'], 'type', 'what'), [['keydown', 'Escape'], ['keyup', 'Escape']]);
});

test('Every key of the table arrives by its name', async () => {
  const { page } = await keys('box');
  // Tab would leave the box and F10 or the menu key the page, so nothing of them happens here: only the key is looked at.
  page.addEventListener('keydown', (event) => event.preventDefault());
  page.addEventListener('contextmenu', (event) => event.preventDefault());
  const named = { Backspace: 8, Tab: 9, Enter: 13, Escape: 27, PageUp: 33, PageDown: 34, End: 35, Home: 36, ArrowLeft: 37, ArrowUp: 38,
    ArrowRight: 39, ArrowDown: 40, Delete: 46, ContextMenu: 93, F2: 113, F4: 115, F6: 117, F10: 121 };
  const expected = Object.entries(named).map(([key, number]) => [key, key, number]);
  equal(expected.length, 18);
  for (const [key] of expected) await press(key);
  for (const key of ['a', '1', ' ', '(']) await press(key);
  expected.push(['a', 'KeyA', 65], ['1', 'Digit1', 49], [' ', 'Space', 32], ['(', '', 0]);
  equal(kept(page, ['keydown'], 'what', 'code', 'number'), expected);
  equal(kept(page, ['keyup'], 'what', 'code', 'number'), expected);
});

test('A held key goes down first and up last', async () => {
  const { page, element } = await keys('box');
  await press('Ctrl+Shift+z');
  equal(kept(page, ['keydown', 'keyup'], 'type', 'what', 'code', 'number', 'place', 'held'), [
    ['keydown', 'Control', 'ControlLeft', 17, 1, 'ctrl'],
    ['keydown', 'Shift', 'ShiftLeft', 16, 1, 'ctrl+shift'],
    ['keydown', 'Z', 'KeyZ', 90, 0, 'ctrl+shift'],
    ['keyup', 'Z', 'KeyZ', 90, 0, 'ctrl+shift'],
    ['keyup', 'Shift', 'ShiftLeft', 16, 1, 'ctrl'],
    ['keyup', 'Control', 'ControlLeft', 17, 1, ''],
  ]);
  await press('Shift+a');
  equal(element.value, 'A');
  page.seen.length = 0;
  await press('Alt+Home');
  equal(kept(page, ['keydown', 'keyup'], 'type', 'what', 'code', 'number', 'place', 'held'), [
    ['keydown', 'Alt', 'AltLeft', 18, 1, 'alt'],
    ['keydown', 'Home', 'Home', 36, 0, 'alt'],
    ['keyup', 'Home', 'Home', 36, 0, 'alt'],
    ['keyup', 'Alt', 'AltLeft', 18, 1, ''],
  ]);
});

test('Hold keeps a key down for keys and clicks', async () => {
  const { page, element } = await keys('box', 'abc');
  element.setSelectionRange(3, 3);
  const given = await hold('Shift', async () => {
    await press('ArrowLeft');
    await press('ArrowLeft');
    await press('Shift+ArrowLeft');
    equal([element.selectionStart, element.selectionEnd], [0, 3]);
    await click(page.document.getElementById('cell'));
    return 'given';
  });
  equal(given, 'given');
  equal(kept(page, ['keydown', 'keyup'], 'type', 'what').filter(([, key]) => key === 'Shift'), [['keydown', 'Shift'], ['keyup', 'Shift']]);
  equal(await refusal(() => hold('Shift', () => { throw new Error('Stop'); })), 'Stop');
  await click(page.document.getElementById('cell'));
  equal(kept(page, ['click'], 'held'), [['shift'], ['']]);
  page.seen.length = 0;
  equal(await refusal(() => hold('Control', () => {})), 'No such key: Control');
  equal(page.seen, []);
});

test('A key held down repeats, and comes up once', async () => {
  const { page, element } = await keys('box');
  await press('x', { times: 3 });
  equal(element.value, 'xxx');
  equal(kept(page, ['keydown', 'keyup'], 'type', 'repeat'), [['keydown', false], ['keydown', true], ['keydown', true], ['keyup', false]]);
});

test('Editing keys work in a box', async () => {
  const { element } = await keys('box', 'one two');
  element.setSelectionRange(7, 7);
  const selected = [];
  for (const key of ['ArrowLeft', 'Home', 'ArrowRight', 'Shift+End', 'Ctrl+a']) {
    await press(key);
    selected.push([element.selectionStart, element.selectionEnd]);
  }
  equal(selected, [[6, 6], [0, 0], [1, 1], [1, 7], [0, 7]]);
  await press('Delete');
  equal(element.value, '');
  await press('Ctrl+z');
  equal(element.value, 'one two');
});

test('Tab leaves the page for one press', async () => {
  const { page } = await keys('cell');
  await press('Tab');
  equal(page.document.hasFocus(), false);
  await press('Tab');
  equal([page.document.hasFocus(), page.document.activeElement.id], [true, 'box']);
});

test('The key that opens a box types in it', async () => {
  const { page } = await keys('cell');
  await type('س12');
  equal([page.document.activeElement.id, page.document.activeElement.value], ['opened', 'س12']);
});

test('Type gives each character a key', async () => {
  const { page, element } = await keys('box');
  await type('P-01 خَازوق');
  equal(element.value, 'P-01 خَازوق');
  equal(kept(page, ['keydown'], 'what').flat(), [...'P-01 خَازوق']);
  equal(kept(page, ['keyup'], 'what').flat(), [...'P-01 خَازوق']);
  page.seen.length = 0;
  equal(await refusal(() => type('a\n')), 'No key types "\\n"');
  equal(await refusal(() => type('a👷')), 'No key types "👷"');
  equal(page.seen, []);
});

test('A shortcut by the letter of an Arabic keyboard', async () => {
  const { page } = await keys('box', 'a1');
  await press('Ctrl+a', { as: 'ش' });
  await press('Ctrl+c', { as: 'ؤ' });
  equal(kept(page, ['keydown'], 'what', 'code', 'number'), [
    ['Control', 'ControlLeft', 17], ['ش', 'KeyA', 65], ['Control', 'ControlLeft', 17], ['ؤ', 'KeyC', 67]]);
  equal(await clipboardText(), 'a1');
});

test('Insert gives text with no key', async () => {
  const { page, element } = await keys('box');
  await insert('سلام 👷');
  equal(element.value, 'سلام 👷');
  equal(page.seen.map((event) => event.type), ['input']);
  page.document.getElementById('cell').focus();
  equal(await refusal(() => insert('a')), nothing);
  equal(page.document.getElementById('cell').textContent, 'Cell');
});

test('Insert knows what takes text', async () => {
  const { page, element } = await keys('box');
  element.type = 'number';
  await insert('12');
  equal(element.value, '12');
  element.readOnly = true;
  equal(await refusal(() => insert('3')), nothing);
  equal(element.value, '12');
  const cell = page.document.getElementById('cell');
  cell.textContent = '';
  cell.contentEditable = 'true';
  cell.focus();
  await insert('3');
  equal(cell.textContent, '3');
});

test('A composed character is taken or given up', async () => {
  const { page, element } = await keys('box');
  await compose(['k', 'か']);
  equal(element.value, 'か');
  const composed = kept(page, ['compositionstart', 'compositionend'], 'type', 'what');
  equal(composed, [['compositionstart', ''], ['compositionend', 'か']]);
  equal(kept(page, ['keydown'], 'what'), []);
  page.seen.length = 0;
  await compose(['x'], false);
  equal(element.value, 'か');
  equal(kept(page, ['compositionstart', 'compositionend'], 'type', 'what'), [['compositionstart', ''], ['compositionend', '']]);
  page.document.getElementById('cell').focus();
  equal(await refusal(() => compose(['k'])), nothing);
});

test('The clipboard is filled unseen, and pasted', async () => {
  const { page } = await keys('box');
  await setClipboard({ 'text/plain': 'أ\t1\r\nb\t2', 'text/html': '<b>x</b>' });
  equal(page.document.activeElement.id, 'box');
  equal(page.document.hasFocus(), true);
  equal(page.seen, []);
  const pasted = [];
  page.addEventListener('paste', (event) => {
    pasted.push([event.isTrusted, event.clipboardData.getData('text/plain'), event.clipboardData.getData('text/html')]);
  });
  await press('Ctrl+v');
  equal(pasted.length, 1);
  equal(pasted[0].slice(0, 2), [true, 'أ\t1\r\nb\t2']);
  if (!pasted[0][2].includes('<b>x</b>')) throw new Error(`Got: ${pasted[0][2]}`);
});

test('What the page copies is read back', async () => {
  const { page, element } = await keys('cell');
  await setClipboard({ 'text/plain': 'old' });
  equal(await clipboardText(), 'old');
  page.addEventListener('copy', (event) => {
    event.clipboardData.setData('text/plain', 'أ\t1\r\nb\t2');
    event.preventDefault();
  });
  await press('Ctrl+c');
  equal(await clipboardText(), 'أ\t1\r\nb\t2');
  equal(page.document.activeElement === element, true);
});

test('The menu key asks for the menu of the focus', async () => {
  const { page } = await keys('cell');
  page.addEventListener('contextmenu', (event) => event.preventDefault());
  await press('Shift+F10');
  await until(() => kept(page, ['contextmenu'], 'target').length === 1);
  await press('ContextMenu');
  await until(() => kept(page, ['contextmenu'], 'target').length === 2);
  equal(kept(page, ['contextmenu'], 'target'), [['cell'], ['cell']]);
});
