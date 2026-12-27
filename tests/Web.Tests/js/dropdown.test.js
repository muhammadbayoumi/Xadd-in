import { test, equal, until, open, browser, click, mouse, press, type, setClipboard, clipboardText } from './run.js';

// The two forms over the list, on a page of their own. Every colour is made up, so a colour that is seen here came from the role
// it is named for.
const roles = { popover: 'rgb(1, 1, 1)', accent: 'rgb(2, 2, 2)', border: 'rgb(3, 3, 3)', foreground: 'rgb(4, 4, 4)', ring: 'rgb(5, 5, 5)', muted: 'rgb(6, 6, 6)',
  card: 'rgb(7, 7, 7)', 'border-control-hover': 'rgb(8, 8, 8)', 'tertiary-foreground': 'rgb(9, 9, 9)', 'border-destructive': 'rgb(10, 10, 10)',
  'destructive-600': 'rgb(11, 11, 11)', input: 'rgb(12, 12, 12)', field: 'rgb(13, 13, 13)' };
const clear = 'rgba(0, 0, 0, 0)';
const three = ['Bored', 'Auger', 'Barrette'];
const numbered = (count) => Array.from({ length: count }, (_, index) => `P${index + 1}`);

async function openForms({ texts = three, value = '', look = 'clay.light' } = {}) {
  const page = await open('/tests/dropdown.html', 800, 600);
  const root = page.document.documentElement;
  root.dataset.theme = look;
  for (const [role, colour] of Object.entries(roles)) root.style.setProperty('--color-' + role, colour);
  await mouse('mouseMoved', 790, 590);
  const { putDropDownOn, putListOnBox } = await page.eval("import('/source/controls/dropdown.js')");
  const get = (id) => page.document.getElementById(id);
  const button = get('button'), popup = get('list'), chosen = [], state = { texts, value };
  button.firstElementChild.textContent = value;
  const words = { search: 'Search', none: 'No matches', left: (count) => `${count} left` };
  // As a page does: it keeps the value, and writes it on the button when it hears of a choice.
  const takeOff = putDropDownOn(button, popup, { read: () => state, words, choose: (text) => {
    chosen.push(text);
    state.value = text;
    button.firstElementChild.textContent = text;
  } });
  button.focus();
  const isOpen = () => popup.matches(':popover-open');
  const rows = () => [...popup.querySelectorAll('[role="option"]')].filter((each) => each.getClientRects().length > 0);
  const current = () => popup.querySelector('[data-current]')?.textContent ?? null;
  const focus = () => page.document.activeElement;
  const search = () => popup.querySelector('input'), note = () => popup.querySelector('[role="status"]');
  const seen = (element) => element.getClientRects().length > 0;
  const style = (element) => page.getComputedStyle(element);
  return { page, get, button, popup, chosen, state, takeOff, isOpen, rows, current, focus, search, note, seen, style, putListOnBox };
}

test('Six keys open the button on its value', async () => {
  const { button, isOpen, current, focus, chosen } = await openForms({ value: 'Auger' });
  for (const key of ['Enter', ' ', 'ArrowDown', 'ArrowUp', 'Alt+ArrowDown', 'F4']) {
    await press(key);
    equal([key, isOpen(), current(), focus() === button], [key, true, 'Auger', true]);
    await press('Escape');
    equal([key, isOpen(), chosen], [key, false, []]);
  }
  equal(button.getAttribute('aria-expanded'), 'false');
});

test('Keys move in the open list, and take a row', async () => {
  const { button, isOpen, current, focus, chosen } = await openForms({ value: 'Bored' });
  await press('Enter');
  const seen = [];
  for (const key of ['ArrowUp', 'ArrowDown', 'End', 'ArrowDown', 'Home']) {
    await press(key);
    seen.push(current());
  }
  equal(seen, ['Bored', 'Auger', 'Barrette', 'Barrette', 'Bored']);
  await press('Escape');
  for (const [key, text] of [['Enter', 'Auger'], [' ', 'Barrette'], ['F4', 'Bored'], ['Alt+ArrowUp', 'Auger']]) {
    await press('F4');
    await press('Home');
    for (let down = three.indexOf(text); down > 0; down--) await press('ArrowDown');
    await press(key);
    equal([key, isOpen(), chosen.at(-1), focus() === button], [key, false, text, true]);
  }
});

test('Tab takes the row and goes on, or only goes on', async () => {
  const { isOpen, focus, chosen } = await openForms({ value: 'Bored' });
  await press('Tab');
  equal([focus().id, chosen], ['other', []]);
  await press('Shift+Tab');
  await press('F4');
  await press('ArrowDown');
  await press('Tab');
  equal([isOpen(), focus().id, chosen], [false, 'other', ['Auger']]);
});

test('A held key presses nothing a second time', async () => {
  const { isOpen, chosen } = await openForms({ value: 'Bored' });
  await press('Enter', { times: 4 });
  equal([isOpen(), chosen], [true, []]);
  await press('ArrowDown');
  await press('Enter', { times: 4 });
  equal([isOpen(), chosen], [false, ['Auger']]);
  // Held down before the focus came here: it opens nothing.
  await browser('Input.dispatchKeyEvent', { type: 'rawKeyDown', key: 'F4', code: 'F4', windowsVirtualKeyCode: 115, autoRepeat: true });
  equal(isOpen(), false);
});

test('A held key does not reach what a choice opens', async () => {
  const { get, state, chosen } = await openForms({ value: 'Bored' });
  let presses = 0;
  get('other').addEventListener('click', () => { presses += 1; });
  // As a page whose choice puts the focus on another control.
  chosen.push = (text) => { state.value = text; get('other').focus(); };
  await press('F4');
  await press('ArrowDown');
  await press('Enter', { times: 4 });
  equal([state.value, get('other').ownerDocument.activeElement.id, presses], ['Auger', 'other', 0]);
});

test('A letter opens on the first row that begins so', async () => {
  for (const value of ['', 'Bored', 'Barrette']) {
    const { isOpen, current } = await openForms({ texts: ['Auger', 'Bored', 'Barrette', 'Bucket'], value });
    await press('b');
    equal([value, isOpen(), current()], [value, true, 'Bored']);
  }
});

test('A held key does not type in the search', async () => {
  for (const key of [' ', 'Enter', 'F4', 'ArrowDown']) {
    const { isOpen, search, rows, current } = await openForms({ texts: numbered(100), value: 'P40' });
    await press(key, { times: 4 });
    equal([key, isOpen(), search().value, rows().length, current()], [key, true, '', 100, 'P40']);
  }
});

test('Each key takes a row of a long list too', async () => {
  const { button, isOpen, chosen, focus, current } = await openForms({ texts: numbered(100), value: 'P2' });
  for (const [open, take] of [['Enter', 'F4'], [' ', 'Alt+ArrowUp'], ['ArrowUp', 'Enter'], ['Alt+ArrowDown', 'F4'], ['ArrowDown', 'Enter']]) {
    await press(open);
    const from = current();
    await press('ArrowDown');
    await press(take);
    equal([open, take, isOpen(), chosen.at(-1), focus() === button], [open, take, false, `P${Number(from.slice(1)) + 1}`, true]);
  }
  await press('F4');
  await press('ArrowUp');
  await press('Tab');
  equal([isOpen(), chosen.at(-1), focus().id], [false, 'P6', 'other']);
});

test('Letters go to a row of a short list', async () => {
  const { page, isOpen, current } = await openForms({ texts: ['Auger', 'Bored', 'Barrette', 'Bucket'] });
  const later = () => new Promise((resolve) => page.setTimeout(resolve, 600));
  await press('b');
  equal([isOpen(), current()], [true, 'Bored']);
  await press('b');
  equal(current(), 'Barrette');
  await later();
  await press('b');
  equal(current(), 'Bucket');
  await press('b');
  equal(current(), 'Bored');
  await later();
  // Together they are one beginning, and not two letters. Both keys come from the page's own clock, as fast as a user types.
  for (const key of ['b', 'u']) page.document.activeElement.dispatchEvent(new page.KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }));
  equal(current(), 'Bucket');
  await later();
  await press('z');
  equal(current(), 'Bucket');
});

test('Escape goes no further than the list', async () => {
  const { page, isOpen, state } = await openForms({ value: 'Bored' });
  const heard = [];
  page.document.body.addEventListener('keydown', ({ key }) => heard.push(key));
  await press('F4');
  await press('End');
  await press('Escape');
  equal([isOpen(), state.value, heard.includes('Escape')], [false, 'Bored', false]);
  await press('Escape');
  equal(heard.includes('Escape'), true);
});

test('A press opens, takes a row and closes', async () => {
  const { button, isOpen, focus, chosen, rows, current, get } = await openForms({ value: 'Auger' });
  await click(button);
  equal([isOpen(), current(), focus() === button], [true, 'Auger', true]);
  await click(button);
  equal([isOpen(), chosen], [false, []]);
  await click(button);
  await click(rows()[2]);
  equal([isOpen(), chosen, focus() === button], [false, ['Barrette'], true]);
  await click(button);
  await click(get('other'));
  equal([isOpen(), focus().id, chosen.length], [false, 'other', 1]);
});

test('A value off the list is shown, on no row', async () => {
  const { button, current, chosen, isOpen } = await openForms({ texts: ['P1', 'P2'], value: 'P9' });
  await press('Enter');
  equal([button.textContent, current()], ['P9', null]);
  await press('Enter');
  equal([isOpen(), chosen], [true, []]);
  await press('ArrowDown');
  equal(current(), 'P1');
});

test('A long list is searched', async () => {
  const { button, popup, isOpen, rows, current, focus, chosen, search, note, seen } = await openForms({ texts: numbered(9).concat('Q2'), value: 'P5' });
  await press('Enter');
  equal([focus() === search(), current(), rows().length, search().getAttribute('aria-activedescendant') === rows()[4].id], [true, 'P5', 10, true]);
  const before = popup.getBoundingClientRect();
  await type('2');
  equal([rows().map((each) => each.textContent), current(), note().textContent], [['P2', 'Q2'], 'P2', '2 left']);
  await press('ArrowDown');
  await press('ArrowDown');
  equal(current(), 'Q2');
  const after = popup.getBoundingClientRect();
  equal([after.width, after.top, seen(search())], [before.width, before.top, true]);
  await press('Enter');
  equal([isOpen(), chosen, focus() === button, button.textContent], [false, ['Q2'], true, 'Q2']);
  await press('F4');
  equal([rows().length, search().value, current()], [10, '', 'Q2']);
});

test('A search with no match says so', async () => {
  const { isOpen, rows, current, chosen, note, state, search, button, focus } = await openForms({ texts: numbered(9), value: 'P5' });
  await press('z');
  await press('z');
  equal([isOpen(), search().value, rows().length, current(), note().textContent, note().offsetHeight], [true, 'zz', 0, null, 'No matches', 28]);
  await press('ArrowDown');
  await press('Enter');
  equal([isOpen(), chosen], [true, []]);
  await press('Backspace');
  await press('Backspace');
  equal([rows().length, current()], [9, 'P5']);
  await press('Escape');
  equal([isOpen(), state.value, focus() === button], [false, 'P5', true]);
  await press('Enter');
  equal(rows().length, 9);
});

test('The search keeps the keys of a text', async () => {
  const { isOpen, search, current } = await openForms({ texts: ['A b', 'A c', ...numbered(9)] });
  await press('a');
  await press(' ');
  await press('B');
  equal([isOpen(), search().value, current()], [true, 'a B', 'A b']);
  await press('Home');
  equal([search().selectionStart, current()], [0, 'A b']);
  await press('End');
  equal(search().selectionStart, 3);
});

test('Eight rows have no search, nine have one', async () => {
  for (const [count, there] of [[8, false], [9, true]]) {
    const { search, seen, focus, button } = await openForms({ texts: numbered(count) });
    await press('F4');
    equal([count, seen(search()), focus() === button], [count, there, !there]);
  }
});

test('A press in the search keeps the list', async () => {
  const { page, button, popup, isOpen, search, focus, rows, chosen, get } = await openForms({ texts: numbered(30), value: 'P1' });
  await press('P');
  equal(search().selectionStart, 1);
  // A press puts the caret, as in any box: here before the letter.
  const text = search().getBoundingClientRect();
  for (const type of ['mousePressed', 'mouseReleased']) await mouse(type, text.left + 1, text.top + 8, { button: 'left', clickCount: 1 });
  equal([isOpen(), focus() === search(), search().selectionStart], [true, true, 0]);
  const drawn = page.document.createElement('style');
  drawn.textContent = '.list-rows { scrollbar-width: auto; scrollbar-color: auto; } .list-rows::-webkit-scrollbar { width: 14px; }';
  page.document.head.append(drawn);
  const list = popup.querySelector('.list-rows');
  // Its edge, then its scrollbar until that answers.
  for (const from of ['left', 'right']) {
    await until(async () => {
      const at = list.getBoundingClientRect(), x = from === 'left' ? at.left - 3 : at.right - 7;
      for (const type of ['mousePressed', 'mouseReleased']) await mouse(type, x, at.bottom - 20, { button: 'left', clickCount: 1 });
      return from === 'left' || list.scrollTop > 0;
    });
    equal([from, isOpen(), focus() === search()], [from, true, true]);
  }
  // The browser may still be scrolling: a row is pressed once it stands still.
  await until(async () => {
    list.scrollTop = 0;
    await new Promise((resolve) => page.setTimeout(resolve, 100));
    return list.scrollTop === 0;
  });
  await click(rows()[1]);
  equal([isOpen(), chosen, focus() === button], [false, ['P2'], true]);
  await press('F4');
  await click(get('other'));
  equal([isOpen(), page.document.activeElement.id], [false, 'other']);
});

test('The search opens upwards and stays there', async () => {
  const { button, popup, focus } = await openForms({ texts: numbered(40) });
  // No room under it for the whole list, and room enough for the few rows a search leaves: it stays where it is all the same.
  button.parentElement.style.top = '400px';
  button.focus();
  await press('F4');
  const gap = () => button.getBoundingClientRect().top - popup.getBoundingClientRect().bottom;
  equal([popup.dataset.side, gap()], ['over', 0]);
  await type('39');
  equal([popup.dataset.side, gap(), focus().value], ['over', 0, '39']);
  // The words that say so have a height of their own, and it comes and goes.
  for (const key of ['z', 'Backspace', 'Backspace', 'Backspace']) {
    await press(key);
    equal([key, focus().value, popup.dataset.side, gap()], [key, focus().value, 'over', 0]);
  }
  equal(focus().value, '');
});

test('What is off or to be read does not open', async () => {
  const { button, isOpen, search, seen, focus } = await openForms();
  for (const name of ['aria-disabled', 'aria-readonly']) {
    button.setAttribute(name, 'true');
    for (const key of ['Enter', ' ', 'ArrowDown', 'F4', 'b']) {
      await press(key);
      equal([name, key, isOpen()], [name, key, false]);
    }
    await click(button);
    equal([name, isOpen(), seen(search()), focus() === button], [name, false, false, true]);
    button.removeAttribute(name);
  }
  await press('F4');
  equal(isOpen(), true);
});

test('A screen reader is told of both', async () => {
  const { button, popup, search, takeOff } = await openForms({ texts: numbered(9) });
  const rows = popup.querySelector('[role="listbox"]');
  const told = (element) => ['role', 'aria-haspopup', 'aria-expanded', 'aria-controls', 'aria-labelledby', 'aria-label'].map((name) => element.getAttribute(name));
  equal(told(button), ['combobox', 'listbox', 'false', rows.id, 'name', null]);
  await press('F4');
  equal(told(search()), ['combobox', 'listbox', 'true', rows.id, 'name', null]);
  await press('Escape');
  // The page can name the button anew while the list is on it.
  button.setAttribute('aria-label', 'Client');
  button.removeAttribute('aria-labelledby');
  popup.setAttribute('aria-label', 'Client');
  await press('F4');
  equal([told(search()).slice(4), rows.getAttribute('aria-label')], [[null, 'Client'], 'Client']);
  await press('Escape');
  button.setAttribute('aria-labelledby', 'name');
  button.removeAttribute('aria-label');
  takeOff();
  equal([told(button), popup.children.length], [[null, null, null, null, 'name', null], 0]);
});

test('Each look of the button has its plate', async () => {
  const { button, style } = await openForms({ value: 'A value that is much longer than the room the button has' });
  const seen = (kind) => {
    if (kind) button.dataset.kind = kind;
    return [button.offsetHeight, style(button).backgroundColor, style(button).borderTopWidth, style(button).borderTopColor];
  };
  equal(seen(), [30, roles.card, '1px', roles['border-control-hover']]);
  equal(seen('quiet'), [30, roles.muted, '1px', clear]);
  equal(seen('plain').slice(0, 3), [28, clear, '0px']);
  const [words, chevron] = button.children;
  equal([style(words).textOverflow, words.scrollWidth > words.clientWidth, style(words).textAlign], ['ellipsis', true, 'start']);
  equal(chevron.getBoundingClientRect().width, 16);
  delete button.dataset.kind;
  button.setAttribute('aria-readonly', 'true');
  equal(seen(), [30, clear, '1px', roles.border]);
  button.setAttribute('aria-invalid', 'true');
  equal(seen()[3], roles['border-destructive']);
});

test('A value reads from its own side', async () => {
  const { button, style } = await openForms({ value: 'قاعدة 12 (أ)' });
  const [words, chevron] = button.children;
  equal([style(words).direction, words.getBoundingClientRect().right <= chevron.getBoundingClientRect().left], ['rtl', true]);
  // It has all the room up to the chevron.
  equal(chevron.getBoundingClientRect().left - words.getBoundingClientRect().right, 6);
  // At the side its text begins from, as in the input box.
  const range = words.ownerDocument.createRange();
  range.selectNodeContents(words);
  equal(Math.round(range.getBoundingClientRect().right), Math.round(words.getBoundingClientRect().right));
});

test('Every kind shows its states in every look', async () => {
  for (const look of ['clay.light', 'clay.dark', 'supabase.light', 'supabase.dark', 'contrast']) {
    const { page, button, style } = await openForms({ value: 'Bored', look });
    const probe = page.document.createElement('i');
    probe.style.color = 'HighlightText';
    page.document.body.append(probe);
    const contrast = look === 'contrast', on = contrast ? style(probe).color : roles.foreground, at = button.getBoundingClientRect();
    const wrong = style(button).getPropertyValue('--input-wrong-edge') === '' ? roles['border-destructive'] : contrast ? null : roles['destructive-600'];
    for (const kind of ['', 'quiet', 'plain']) {
      if (kind) button.dataset.kind = kind;
      // The keyboard's ring, at rest and under the pointer.
      await press('Shift+Tab');
      await press('Tab');
      if (page.document.activeElement !== button) button.focus({ focusVisible: true });
      equal([look, kind, style(button).outlineStyle, style(button).outlineColor], [look, kind, 'solid', roles.ring]);
      await mouse('mouseMoved', at.left + 20, at.top + 10);
      equal([look, kind, style(button).color, `${style(button).backgroundImage} ${style(button).backgroundColor}`.includes(roles.accent)], [look, kind, on, true]);
      // To be read: nothing lights, and the ring keeps the colour that is seen on the page.
      button.setAttribute('aria-readonly', 'true');
      equal([look, kind, style(button).color, style(button).backgroundColor, style(button).backgroundImage, style(button).outlineColor], [look, kind, roles.foreground, clear, 'none', roles.ring]);
      button.removeAttribute('aria-readonly');
      button.setAttribute('aria-invalid', 'true');
      equal([look, kind, style(button).borderTopWidth, style(button).borderTopStyle], [look, kind, '1px', 'solid']);
      if (wrong) equal([look, kind, style(button).borderTopColor], [look, kind, wrong]);
      button.removeAttribute('aria-invalid');
      await mouse('mouseMoved', 790, 590);
    }
  }
});

test('The box takes any text, and its chevron opens', async () => {
  const { get, putListOnBox, page } = await openForms();
  const box = get('box'), popup = get('box-list'), picked = [];
  const list = putListOnBox(box, get('chevron'), popup, { read: () => numbered(100), pick: (text) => picked.push(text) });
  const isOpen = () => popup.matches(':popover-open');
  box.focus();
  await type('P9');
  equal([box.value, isOpen()], ['P9', false]);
  get('other').focus();
  await click(get('chevron'));
  equal([isOpen(), box.value, page.document.activeElement.id, popup.querySelector('[data-current]').textContent, popup.querySelector('input')], [true, 'P9', 'box', 'P9', null]);
  list.move(1);
  equal([box.value, box.getAttribute('aria-activedescendant') === popup.querySelector('[data-current]').id], ['P9', true]);
  await click(popup.querySelector('[data-current]'));
  equal([picked, box.value, isOpen()], [['P10'], 'P9', false]);
  await click(get('chevron'));
  await click(get('chevron'));
  equal(isOpen(), false);
  equal([get('chevron').offsetWidth, get('chevron').getBoundingClientRect().right, box.getAttribute('role')], [28, box.parentElement.getBoundingClientRect().right - 1, 'combobox']);
  // Its text is its own: it is selected and copied while the list is open.
  await click(get('chevron'));
  await setClipboard({ 'text/plain': 'old' });
  await press('Ctrl+a');
  await press('Ctrl+c');
  equal([await clipboardText(), isOpen()], ['P9', true]);
  box.readOnly = true;
  list.close();
  await click(get('chevron'));
  equal(isOpen(), false);
});

test('The list opens on its text, whatever its case', async () => {
  const { get, putListOnBox } = await openForms();
  const box = get('box'), popup = get('box-list');
  const list = putListOnBox(box, get('chevron'), popup, { read: () => [' P9 ', 'P9', 'p9'], pick() {} });
  for (const value of ['p9', ' P9 ']) {
    box.value = value;
    list.show();
    equal([list.current(), box.value], [1, value]);
  }
});
