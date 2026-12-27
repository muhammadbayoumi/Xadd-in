import { test, equal, until, open, click, mouse, press, browser } from './run.js';

// The menu alone, and the placing it shares with other boxes, on a page of their own. Every colour is made up, so a colour that is seen here came from the
// role it is named for.
const roles = { popover: 'rgb(1, 1, 1)', accent: 'rgb(2, 2, 2)', border: 'rgb(3, 3, 3)', foreground: 'rgb(4, 4, 4)', ring: 'rgb(5, 5, 5)',
  'muted-foreground': 'rgb(6, 6, 6)', 'tertiary-foreground': 'rgb(7, 7, 7)', 'destructive-600': 'rgb(8, 8, 8)' };
const sent = { '--window-shadow': 'rgb(9, 9, 9)', '--window-stop-hover': 'rgb(10, 10, 10)' };
const clear = 'rgba(0, 0, 0, 0)';

async function openMenus(look = 'clay.light', width = 800, height = 600) {
  const page = await open('/tests/menu.html', width, height);
  const root = page.document.documentElement;
  root.dataset.theme = look;
  for (const [role, colour] of Object.entries(roles)) root.style.setProperty('--color-' + role, colour);
  for (const [name, colour] of Object.entries(sent)) root.style.setProperty(name, colour);
  await mouse('mouseMoved', 790, 590);
  const modules = await page.eval("Promise.all(['button', 'menu', 'place'].map((name) => import(`/source/controls/${name}.js`)))");
  const [{ stopPressesWhenOff }, { putMenuOn, openMenu }, { place: putAt, watchToClose }] = modules;
  stopPressesWhenOff(page.document);
  const get = (id) => page.document.getElementById(id);
  const style = (id) => page.getComputedStyle(get(id));
  const place = (id) => { const at = get(id).getBoundingClientRect(); return { left: at.left, top: at.top, right: at.right, bottom: at.bottom }; };
  const isOpen = (id) => get(id).matches(':popover-open');
  const focus = () => page.document.activeElement.id;
  // One move of the pointer to the middle of a row, from a place beside it.
  const over = async (id) => {
    const at = place(id), x = (at.left + at.right) / 2, y = (at.top + at.bottom) / 2;
    await mouse('mouseMoved', x - 3, y);
    await mouse('mouseMoved', x, y);
  };
  // What the browser makes of one of Windows' own colours.
  const system = (name) => {
    const probe = page.document.createElement('i');
    probe.style.color = name;
    page.document.body.append(probe);
    const seen = page.getComputedStyle(probe).color;
    probe.remove();
    return seen;
  };
  const fill = (id, count, role) => {
    for (let at = 1; at <= count; at++) {
      const row = page.document.createElement('button');
      row.id = `${id}-${at}`;
      row.tabIndex = -1;
      row.setAttribute('role', role);
      const words = page.document.createElement('span');
      words.textContent = `Row ${at}`;
      row.append(words);
      get(id).append(row);
    }
  };
  return { page, get, style, place, isOpen, focus, over, system, fill, putMenuOn, openMenu, putAt, watchToClose };
}

// A menu that has just opened is placed once more by itself. What a case changes after this is all that can place it again.
const settled = (page) => new Promise((resolve) => page.setTimeout(resolve, 100));

// Where a row's words and its icon start, from the menu's own edge.
const starts = (get, menu, row) => ['svg', 'span'].map((part) => {
  const found = get(row).querySelector(part);
  return found && Math.round(found.getBoundingClientRect().left - get(menu).getBoundingClientRect().left);
});

test('Rows have their size and their words line up', async () => {
  const { get, style, putMenuOn, focus } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  putMenuOn(get('other'), get('plain'));
  await click(get('account'));
  equal([focus(), get('settings').offsetHeight, get('menu').offsetWidth >= 200], ['menu', 28, true]);
  equal([starts(get, 'menu', 'settings'), starts(get, 'menu', 'send')], [[16, 43], [null, 43]]);
  equal([style('checked').backgroundColor, getComputedStyle(get('checked').firstElementChild).visibility, getComputedStyle(get('unchecked').firstElementChild).visibility],
    [clear, 'visible', 'hidden']);
  equal([get('line').offsetHeight, get('who').offsetHeight, style('who').color], [1, 24, roles['tertiary-foreground']]);
  await click(get('other'));
  equal([starts(get, 'plain', 'pdf'), starts(get, 'plain', 'cad')], [[null, 16], [null, 16]]);
  equal([style('plain').backgroundColor, style('plain').borderTopColor, style('plain').boxShadow], [roles.popover, roles.border, 'rgb(9, 9, 9) 0px 8px 24px 0px']);
});

test('A shortcut has 24 pixels before it', async () => {
  const { page, get, openMenu } = await openMenus();
  openMenu(get('menu'), get('account'));
  equal(page.getComputedStyle(get('settings').querySelector('kbd')).paddingInlineStart, '24px');
});

test('The divider has margins of 4 and 10 pixels', async () => {
  const { get, style, openMenu } = await openMenus();
  openMenu(get('menu'), get('account'));
  const line = style('line');
  equal([line.marginTop, line.marginBottom, line.marginLeft, line.marginRight], ['4px', '4px', '10px', '10px']);
});

test('The account name is set at 12 pixels', async () => {
  const { get, style, openMenu } = await openMenus();
  openMenu(get('menu'), get('account'));
  equal(style('who').fontSize, '12px');
});

test('Keys open it on its first or its last row', async () => {
  const { get, focus, isOpen, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  equal([get('account').getAttribute('aria-haspopup'), get('account').getAttribute('aria-expanded')], ['menu', 'false']);
  for (const [key, row] of [['ArrowDown', 'settings'], ['Enter', 'settings'], [' ', 'settings'], ['ArrowUp', 'danger']]) {
    get('account').focus();
    await press(key);
    equal([key, isOpen('menu'), focus(), get('account').getAttribute('aria-expanded')], [key, true, row, 'true']);
    await press('Escape');
  }
});

test('A press lights no row, and Down goes to the first', async () => {
  const { get, focus, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  await click(get('account'));
  equal(focus(), 'menu');
  await press('ArrowDown');
  equal(focus(), 'off');
});

test('Up after a pointer press goes to the last row', async () => {
  const { get, focus, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  await click(get('account'));
  equal(focus(), 'menu');
  await press('ArrowUp');
  equal(focus(), 'danger');
});

test('A screen reader starts on the first active row', async () => {
  const { get, focus, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  get('account').click();  // click with no pointer and no preceding keydown
  equal(focus(), 'settings');
});

test('Alt with a letter does not search the words', async () => {
  const { get, focus, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  await click(get('account'));
  await press('Alt+s');
  equal(focus(), 'menu');
  await press('s');
  equal(focus(), 'settings');
});

test('F2 and Ctrl+C both pass through to the page', async () => {
  const { page, get, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  await click(get('account'));
  const heard = [];
  page.document.addEventListener('keydown', (event) => {
    if (event.key !== 'Control') heard.push([event.key, event.ctrlKey, event.defaultPrevented]);
  });
  await press('F2');
  await press('Ctrl+c');
  equal(heard, [['F2', false, false], ['c', true, false]]);
});

test('A search uses the Arabic letter on the key', async () => {
  const { get, focus, putMenuOn } = await openMenus();
  get('send').querySelector('span').textContent = 'سجل';
  putMenuOn(get('account'), get('menu'));
  await click(get('account'));
  await press('s', { as: 'س' });  // The same key would find Settings on an English keyboard.
  equal(focus(), 'send');
});

test('Arrows go round, and a letter finds its row', async () => {
  const { get, focus, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  get('account').focus();
  await press('ArrowUp');
  const seen = [];
  for (const key of ['ArrowDown', 'ArrowUp', 'Home', 'End', 's', 'S', 's', 'Ctrl+s', 'l', 'l', 'x']) {
    await press(key);
    seen.push(focus());
  }
  equal(seen, ['off', 'danger', 'off', 'danger', 'settings', 'send', 'settings', 'settings', 'checked', 'danger', 'danger']);
});

test('A row can have a key of its own', async () => {
  const { get, focus, isOpen, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  const keys = { settings: 'A', checked: 'B', danger: 'Backspace', off: 'P' }, presses = [];
  for (const [id, key] of Object.entries(keys)) get(id).setAttribute('aria-keyshortcuts', key);
  get('unchecked').setAttribute('aria-keyshortcuts', 'Ctrl+H');
  get('menu').addEventListener('click', (event) => presses.push(event.target.id));
  for (const [key, id] of [['a', 'settings'], ['B', 'checked'], ['Backspace', 'danger']]) {
    await click(get('account'));
    await press(key);
    equal([key, presses.pop(), presses.length, isOpen('menu'), focus()], [key, id, 0, false, 'account']);
    await press(key);
    equal([key, presses.length], [key, 0]);
  }
  await click(get('account'));
  // A letter that is no row's key, though Settings and Send feedback begin with it; a shortcut of the page; a key with Ctrl or Alt.
  for (const key of ['s', 'h', 'Ctrl+b', 'Alt+b']) await press(key);
  equal([presses, isOpen('menu'), focus()], [[], true, 'menu']);
  await press('p');
  equal([presses, isOpen('menu'), focus()], [[], true, 'off']);
  // The A key of a keyboard set to Arabic.
  await browser('Input.dispatchKeyEvent', { type: 'keyDown', key: 'ش', text: 'ش', code: 'KeyA', windowsVirtualKeyCode: 65 });
  await browser('Input.dispatchKeyEvent', { type: 'keyUp', key: 'ش', code: 'KeyA', windowsVirtualKeyCode: 65 });
  equal([presses, isOpen('menu')], [['settings'], false]);
});

// Which rows act on one keystroke, with the character that key types on another layout if given.
async function pressRowKey(keys, key, as) {
  const { get, putMenuOn } = await openMenus();
  for (const [id, shortcut] of Object.entries(keys)) get(id).setAttribute('aria-keyshortcuts', shortcut);
  const presses = [];
  get('menu').addEventListener('click', (event) => presses.push(event.target.id));
  putMenuOn(get('account'), get('menu'));
  await click(get('account'));
  await press(key, { as });
  return presses;
}

test('A digit presses the row that names it', async () => {
  equal(await pressRowKey({ send: '7' }, '7'), ['send']);
});

test('An Arabic digit works by its key position', async () => {
  equal(await pressRowKey({ send: '7' }, '7', '٧'), ['send']);
});

test('When two rows share a key only the first acts', async () => {
  equal(await pressRowKey({ settings: 'S', send: 'S' }, 's'), ['settings']);
});

test('A value stands where a shortcut does', async () => {
  const { page, get, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  const value = page.document.createElement('small');
  value.textContent = '7';
  get('send').append(value);
  get('account').focus();
  await press('ArrowDown');
  const key = get('settings').querySelector('kbd'), look = (part) => { const seen = page.getComputedStyle(part); return [seen.fontSize, seen.lineHeight, seen.paddingLeft, Math.round(part.getBoundingClientRect().right)]; };
  equal(look(value), look(key));
  equal(page.getComputedStyle(value).color, roles['tertiary-foreground']);
  await press('End');
  await press('ArrowUp');
  equal(page.getComputedStyle(value).color, roles['muted-foreground']);
});

test('Escape and Tab close it, and go no further', async () => {
  const { page, get, focus, isOpen, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  const heard = [];
  page.document.addEventListener('keydown', (event) => heard.push(event.key));
  for (const key of ['Escape', 'Tab']) {
    get('account').focus();
    await press('ArrowDown');
    await press(key);
    equal([key, isOpen('menu'), get('account').getAttribute('aria-expanded'), focus()], [key, false, 'false', 'account']);
  }
  equal(heard, ['ArrowDown', 'ArrowDown']);  // the button's own two, and neither of the menu's
});

test('Escape leaves a card behind it open', async () => {
  const { page, get, isOpen, openMenu } = await openMenus();
  const card = page.document.createElement('dialog');
  card.append(get('menu'));
  page.document.body.append(card);
  card.showModal();
  openMenu(get('menu'), { x: 50, y: 50 });
  await press('Escape');
  equal([isOpen('menu'), card.open], [false, true]);
});

test('A press outside closes it', async () => {
  const { page, get, focus, isOpen, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  putMenuOn(get('other'), get('plain'));
  await click(get('account'));
  await mouse('mousePressed', 700, 500, { button: 'left', buttons: 1, clickCount: 1 });
  equal([isOpen('menu'), focus()], [false, 'account']);
  await mouse('mouseReleased', 700, 500, { button: 'left', clickCount: 1 });
  await click(get('account'));
  await click(get('cell'));
  equal([isOpen('menu'), focus()], [false, 'cell']);
  await click(get('account'));
  // While its own button is held down the menu stays, with the focus.
  await mouse('mousePressed', 110, 30, { button: 'left', buttons: 1, clickCount: 1 });
  equal([isOpen('menu'), focus()], [true, 'menu']);
  await mouse('mouseReleased', 110, 30, { button: 'left', clickCount: 1 });
  equal([isOpen('menu'), focus()], [false, 'account']);
  await click(get('account'));
  await click(get('other'));
  equal([isOpen('menu'), isOpen('plain'), page.document.querySelectorAll(':popover-open').length], [false, true, 1]);
});

test('A press on the account name leaves the menu open', async () => {
  const { get, isOpen, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  await click(get('account'));
  await click(get('who'));
  equal(isOpen('menu'), true);
});

test('A press outside respects tabindex', async () => {
  const { get, focus, isOpen, putMenuOn } = await openMenus();
  const cell = get('scroller');
  cell.tabIndex = -1;
  putMenuOn(get('account'), get('menu'));
  await click(get('account'));
  await click(cell);
  equal([isOpen('menu'), focus()], [false, 'scroller']);
});

test('Stopping the outside press still closes the menu', async () => {
  const { get, isOpen, putMenuOn } = await openMenus();
  get('cell').addEventListener('mousedown', (event) => event.stopPropagation());
  putMenuOn(get('account'), get('menu'));
  await click(get('account'));
  await click(get('cell'));
  equal(isOpen('menu'), false);
});

test('A held Enter opens it and presses nothing', async () => {
  const { get, focus, isOpen, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  let presses = 0;
  get('menu').addEventListener('click', () => presses++);
  get('account').focus();
  const enter = { type: 'keyDown', key: 'Enter', text: '\r', windowsVirtualKeyCode: 13 };
  await browser('Input.dispatchKeyEvent', enter);
  await browser('Input.dispatchKeyEvent', { ...enter, autoRepeat: true });
  await browser('Input.dispatchKeyEvent', { ...enter, autoRepeat: true });
  equal([isOpen('menu'), focus(), presses], [true, 'settings', 0]);
  await press('Escape');
  await browser('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Enter', windowsVirtualKeyCode: 13 });
  // Space the same: the browser presses a button when Space comes up, if it went down on it.
  const space = { type: 'keyDown', key: ' ', text: ' ', windowsVirtualKeyCode: 32 };
  await browser('Input.dispatchKeyEvent', space);
  await browser('Input.dispatchKeyEvent', { ...space, autoRepeat: true });
  await browser('Input.dispatchKeyEvent', { type: 'keyUp', key: ' ', windowsVirtualKeyCode: 32 });
  equal([isOpen('menu'), focus(), presses], [true, 'settings', 0]);
  // Pressed anew it closes, and held on it does not open the menu again from the button.
  await browser('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Enter', windowsVirtualKeyCode: 13 });
  await browser('Input.dispatchKeyEvent', enter);
  await browser('Input.dispatchKeyEvent', { ...enter, autoRepeat: true });
  await browser('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Enter', windowsVirtualKeyCode: 13 });
  equal([isOpen('menu'), focus(), presses], [false, 'account', 1]);
});

test('A row acts after the menu has closed', async () => {
  const { get, focus, isOpen, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  const seen = [];
  get('settings').addEventListener('click', () => seen.push([focus(), isOpen('menu')]));
  await click(get('account'));
  await click(get('settings'));
  equal(seen, [['account', false]]);
});

test('A row that is off can be reached, not pressed', async () => {
  const { get, focus, isOpen, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  let presses = 0;
  get('off').addEventListener('click', () => presses++);
  await click(get('account'));
  await press('Home');
  await press('Enter');
  await click(get('off'));
  equal([isOpen('menu'), focus(), presses], [true, 'off', 0]);
});

test('It opens where there is room', async () => {
  const { page, get, place, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'), { side: 'under', line: 'end' });
  const at = async (style) => {
    get('account').style.cssText = style;
    await click(get('account'));
    const seen = [place('menu'), place('account')];
    await press('Escape');
    return seen;
  };
  let [menu, button] = await at('left: 300px; top: 20px');
  equal([menu.top - button.bottom, menu.right - button.right], [4, 0]);
  [menu, button] = await at('left: 300px; top: 560px');
  equal(button.top - menu.bottom, 4);
  [menu] = await at('left: 10px; top: 20px');
  equal(menu.left, 8);
  putMenuOn(get('other'), get('plain'));
  get('other').style.cssText = 'left: 720px; top: 20px';
  await click(get('other'));
  equal(800 - place('plain').right, 8);
  await press('Escape');
  putMenuOn(get('clipped'), get('plain'));
  await click(get('clipped'));
  const cad = place('cad');
  equal(page.document.elementFromPoint(cad.left + 150, cad.top + 14).closest('button').id, 'cad');
});

test('An end inset starts at the right edge', async () => {
  const { get, place, putMenuOn } = await openMenus();
  putMenuOn(get('other'), get('plain'), { line: 'end', inset: 12 });
  await click(get('other'));
  equal(place('other').right - place('plain').right, 12);
});

test('An open menu follows the row above its button', async () => {
  const { page, get, place, focus, putMenuOn, isOpen } = await openMenus();
  // A new row moves the button without resizing it or scrolling the page.
  const button = get('account'), above = page.document.createElement('div');
  button.style.position = 'static';
  button.before(above);
  putMenuOn(button, get('menu'));
  button.focus();
  await press('ArrowDown');
  await press('ArrowDown');
  const start = place('menu').top;
  above.style.height = '34px';
  await until(() => place('menu').top === start + 34);
  equal([place('menu').top - place('account').bottom, focus()], [4, 'checked']);
  above.remove();
  await until(() => place('menu').top === start);
  equal(focus(), 'checked');
  get('scroller').scrollTop = 40;
  await until(() => !isOpen('menu'));
});

test('A menu follows a button that is half out of sight', async () => {
  const { page, get, place, putMenuOn, isOpen } = await openMenus();
  const list = page.document.createElement('div'), above = page.document.createElement('div'), button = get('account');
  list.style.cssText = 'position: absolute; left: 20px; top: 100px; width: 300px; height: 100px; overflow: auto;';
  above.style.height = '80px';
  button.style.position = 'static';
  list.append(above, button);
  page.document.body.append(list);
  putMenuOn(button, get('menu'));
  await click(button);
  const below = () => place('menu').top - place('account').bottom, start = place('menu').top;
  equal([place('account').bottom > 200, below()], [true, 4]);
  above.style.height = '46px';
  await until(() => place('menu').top === start - 34);
  equal([isOpen('menu'), below()], [true, 4]);
});

test('A menu closes when its button is out of sight', async () => {
  const { page, get, focus, putMenuOn, isOpen } = await openMenus();
  const button = get('account'), above = page.document.createElement('div');
  button.style.position = 'static';
  button.before(above);
  putMenuOn(button, get('menu'));
  // Pushed below the window, and then hidden where it stands.
  for (const [property, value] of [['height', '700px'], ['display', 'none']]) {
    above.style.height = '';
    button.focus();
    await press('ArrowDown');
    equal([isOpen('menu'), focus()], [true, 'settings']);
    (property === 'height' ? above : button).style[property] = value;
    await until(() => !isOpen('menu'));
    equal(button.getAttribute('aria-expanded'), 'false');
  }
});

test('More rows leave the last one within reach', async () => {
  const { page, get, place, focus, fill, putMenuOn } = await openMenus('clay.light', 800, 600);
  const menu = get('long');
  fill('long', 40, 'menuitem');
  const more = [...menu.children].slice(2);
  for (const row of more) row.remove();
  putMenuOn(get('account'), menu);
  get('account').focus();
  await press('ArrowDown');
  await press('ArrowDown');
  await settled(page);
  menu.append(...more);
  await until(() => place('long').bottom <= 592 && menu.scrollHeight > menu.clientHeight);
  equal(focus(), 'long-2');
  await press('End');
  equal([focus(), place('long-40').bottom <= place('long').bottom], ['long-40', true]);
});

test('A long menu that moves shows the same rows', async () => {
  const { page, get, place, fill, focus, putMenuOn } = await openMenus();
  const button = get('account'), above = page.document.createElement('div'), menu = get('long');
  button.style.position = 'static';
  button.before(above);
  fill('long', 40, 'menuitem');
  putMenuOn(button, menu);
  const moveTo = async (high) => {
    above.style.height = `${high}px`;
    await until(() => place('long').top === place('account').bottom + 4);
  };
  // Opened with the pointer and scrolled with the wheel: it stays where it was scrolled to.
  await click(button);
  await settled(page);
  menu.scrollTop = 200;
  await moveTo(34);
  equal(menu.scrollTop, 200);
  // With the keys: the current row stays in sight as the menu gets less room.
  await press('End');
  await moveTo(100);
  equal([focus(), place('long-40').bottom <= place('long').bottom], ['long-40', true]);
});

test('A menu keeps the end of a button that grows', async () => {
  const { page, get, place, putMenuOn } = await openMenus();
  putMenuOn(get('other'), get('plain'), { line: 'end' });
  await click(get('other'));
  await settled(page);
  const start = place('other').right;
  get('other').textContent = 'Other, with more words';
  await until(() => place('plain').right === place('other').right);
  equal(place('other').right > start, true);
});

test('Longer words stay inside the right edge', async () => {
  const { page, get, place, focus, putMenuOn } = await openMenus();
  get('other').style.left = '570px';
  putMenuOn(get('other'), get('plain'));
  get('other').focus();
  await press('ArrowDown');
  await settled(page);
  const edge = place('plain').right;
  get('pdf').firstElementChild.firstChild.data = 'Export the whole project and all its drawings to a single PDF';
  await until(() => place('plain').right === 792);
  equal([edge < 792, focus()], [true, 'pdf']);
});

test('A second click cannot press the page behind', async () => {
  const { page, get, place, focus, putMenuOn } = await openMenus();
  const seen = [];
  get('settings').addEventListener('click', () => seen.push('settings'));
  get('other').addEventListener('click', () => seen.push('other'));
  putMenuOn(get('account'), get('menu'));
  await click(get('account'));
  const row = place('settings'), x = (row.left + row.right) / 2, y = (row.top + row.bottom) / 2;
  get('other').style.cssText = `left: ${x - 10}px; top: ${y - 10}px`;
  await click(get('settings'));
  equal(page.document.elementFromPoint(x, y).id, 'other');
  await mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount: 2 });
  await mouse('mouseReleased', x, y, { button: 'left', clickCount: 2 });
  equal([seen, focus()], [['settings'], 'account']);
  await click(get('other'));
  equal(seen, ['settings', 'other']);
});

test('The account menu stands over its button', async () => {
  const { get, place, putMenuOn } = await openMenus();
  get('account').style.cssText = 'left: 0; top: 560px; width: 320px; height: 40px';
  putMenuOn(get('account'), get('menu'), { side: 'over', line: 'start', inset: 8, width: () => get('account').offsetWidth - 16 });
  await click(get('account'));
  const menu = place('menu');
  equal([menu.left, menu.right, 560 - menu.bottom], [8, 312, 4]);
});

test('A menu opens at a point, and gives the focus back', async () => {
  const { get, place, focus, isOpen, openMenu } = await openMenus();
  get('cell').focus();
  const close = openMenu(get('plain'), { x: 333, y: 222 }, { row: 'first' });
  equal([place('plain').left, place('plain').top, focus()], [333, 222, 'pdf']);
  close();
  equal([isOpen('plain'), focus()], [false, 'cell']);
});

test('A point near the top leaves eight pixels above', async () => {
  const { get, openMenu, place } = await openMenus();
  for (const y of [0, 5, 8, 9]) {
    const close = openMenu(get('plain'), { x: 100, y });
    equal([y, place('plain').top], [y, Math.max(y, 8)]);
    close();
  }
});

test('A point near the bottom leaves eight pixels below', async () => {
  const { get, openMenu, place } = await openMenus();
  for (const y of [599, 597, 592, 591]) {
    const close = openMenu(get('plain'), { x: 100, y });
    equal([y, place('plain').bottom], [y, Math.min(y, 592)]);
    close();
  }
});

test('A tall point menu scrolls between both margins', async () => {
  const { get, openMenu, place, fill, focus } = await openMenus('clay.light', 600, 400);
  fill('long', 30, 'menuitem');
  for (const y of [3, 397]) {
    const close = openMenu(get('long'), { x: 100, y }, { row: 'first' });
    await press('End');
    const menu = place('long');
    equal([menu.top, menu.bottom, focus(), place('long-30').bottom <= menu.bottom], [8, 392, 'long-30', true]);
    await press('Home');
    equal([focus(), place('long-1').top >= menu.top], ['long-1', true]);
    close();
  }
});

test('A long menu stays in a small window', async () => {
  const { get, place, focus, fill, putMenuOn } = await openMenus('clay.light', 600, 400);
  fill('long', 30, 'menuitem');
  get('long-3').firstElementChild.textContent = 'Words that go on '.repeat(20);
  putMenuOn(get('account'), get('long'));
  get('account').focus();
  await press('ArrowDown');
  await press('End');
  const menu = place('long'), last = place('long-30');
  equal([focus(), menu.top >= 8, menu.bottom <= 392, menu.left >= 8, menu.right <= 592, last.bottom <= menu.bottom], ['long-30', true, true, true, true, true]);
  equal(get('long').scrollWidth <= get('long').clientWidth, true);
});

test('It takes the side with the more room', async () => {
  const { page, get, place, fill, putMenuOn } = await openMenus('clay.light', 600, 400);
  fill('long', 30, 'menuitem');
  // Neither side has room for 30 rows: over is the larger here, and the menu stays 8 from the top.
  get('account').style.cssText = 'left: 420px; top: 320px';
  const takeOff = putMenuOn(get('account'), get('long'));
  await click(get('account'));
  equal([place('long').top, place('account').top - place('long').bottom, get('long').dataset.side], [8, 4, 'over']);
  // In a taller window it is whole again.
  page.frameElement.style.height = '1200px';
  await until(() => page.innerHeight === 1200);
  get('account').style.cssText = 'left: 100px; top: 20px';
  await click(get('account'));
  equal([get('long').scrollHeight <= get('long').clientHeight, get('long').dataset.side], [true, 'under']);
  await press('Escape');
  takeOff();
  // One that prefers over goes under where there is no room over it.
  putMenuOn(get('account'), get('menu'), { side: 'over' });
  await click(get('account'));
  equal([place('menu').top - place('account').bottom, get('menu').dataset.side], [4, 'under']);
});

test('Closed, it leaves nothing behind', async () => {
  const { page, get, isOpen, openMenu, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  await click(get('account'));
  await press('Escape');
  let stopped = null;
  page.document.addEventListener('mousedown', (event) => { stopped = event.defaultPrevented; });
  await mouse('mousePressed', 700, 500, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseReleased', 700, 500, { button: 'left', clickCount: 1 });
  equal(stopped, false);
  // Two menus opened with no press between them: the first closes.
  openMenu(get('menu'), get('account'));
  openMenu(get('plain'), get('other'));
  equal([isOpen('menu'), isOpen('plain')], [false, true]);
  await press('Escape');
  // A scroll that closes it is not undone by the focus that goes back.
  const inside = Object.assign(page.document.createElement('button'), { id: 'inside', textContent: 'In' });
  get('scroller').prepend(inside);
  inside.focus();
  openMenu(get('plain'), { x: 20, y: 200 }, { row: 'first' });
  get('scroller').scrollTop = 200;
  await until(() => !isOpen('plain'));
  equal([page.document.activeElement.id, get('scroller').scrollTop], ['inside', 200]);
});

test('Taking the menu off its button closes it at once', async () => {
  const { get, focus, isOpen, putMenuOn } = await openMenus();
  const takeOff = putMenuOn(get('account'), get('menu'));
  await click(get('account'));
  equal(isOpen('menu'), true);
  takeOff();
  equal([isOpen('menu'), focus(), get('account').hasAttribute('aria-expanded')], [false, 'account', false]);
});

test('Removing the menu clears its expanded state', async () => {
  const { get, putMenuOn } = await openMenus();
  const button = get('account');
  putMenuOn(button, get('menu'));
  await click(button);
  equal(button.getAttribute('aria-expanded'), 'true');
  get('menu').remove();
  await until(() => button.getAttribute('aria-expanded') === 'false');
});

test('A late close cannot take focus from the next menu', async () => {
  const { get, focus, isOpen, openMenu } = await openMenus();
  const closeFirst = openMenu(get('menu'), get('account'), { button: get('account') });
  openMenu(get('plain'), get('other'), { button: get('other'), row: 'first' });
  closeFirst();
  equal([isOpen('plain'), focus()], [true, 'pdf']);
});

test('A button that is off opens nothing', async () => {
  const { get, isOpen, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  get('account').setAttribute('aria-disabled', 'true');
  for (const key of ['Enter', ' ', 'ArrowDown', 'ArrowUp']) {
    get('account').focus();
    await press(key);
    equal([key, isOpen('menu')], [key, false]);
  }
  await click(get('account'));
  equal(isOpen('menu'), false);
});

test('It moves in from its button, or not at all', async () => {
  const wanted = { 'clay.light': ['0.4s', 'cubic-bezier(0, 0, 0, 1)'], 'supabase.dark': ['0.3s', 'cubic-bezier(0.16, 1, 0.3, 1)'] };
  for (const [look, [time, curve]] of Object.entries(wanted)) {
    for (const motion of ['no-preference', 'reduce']) {
      const { page, get, style, putMenuOn } = await openMenus(look);
      await browser('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: motion }] });
      page.document.getElementById('still').remove();
      putMenuOn(get('account'), get('menu'));
      get('account').style.top = '560px';
      await click(get('account'));
      const seen = [style('menu').animationName, style('menu').animationDuration, style('menu').animationTimingFunction, style('menu').getPropertyValue('--menu-from')];
      equal([look, motion, ...seen], [look, motion, ...(motion === 'reduce' ? ['none', '0s', 'ease', ''] : ['menu-in', time, curve, '10px'])]);
    }
  }
});

test('A scroll elsewhere from before leaves it open', async () => {
  const { page, get, isOpen, putMenuOn } = await openMenus(), scroller = get('scroller');
  let told = 0;
  scroller.addEventListener('scroll', () => { told++; });
  const picture = () => new Promise((resolve) => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
  putMenuOn(get('account'), get('menu'));
  // What scrolls does not hold the menu's button. The browser tells of it with the next picture, when the menu is open.
  for (const top of [40, 0]) {
    scroller.scrollTop = top;
    get('account').dispatchEvent(new page.KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true, cancelable: true }));
    const before = told;
    await picture();
    equal([top, told - before, isOpen('menu')], [top, 1, true]);
    await press('Escape');
  }
});

test('It closes when what is round it changes', async () => {
  const { page, get, focus, isOpen, putMenuOn } = await openMenus();
  const takeOff = putMenuOn(get('account'), get('menu'));
  const again = async () => { get('account').focus(); await press('ArrowDown'); equal(isOpen('menu'), true); };
  await again();
  page.frameElement.style.width = '700px';
  await until(() => !isOpen('menu'));
  await again();
  get('scroller').scrollTop = 40;
  await until(() => !isOpen('menu'));
  await again();
  page.dispatchEvent(new page.Event('blur'));
  equal(isOpen('menu'), false);
  await again();
  get('settings').remove();
  await until(() => focus() === 'menu');
  equal(isOpen('menu'), true);
  await press('End');
  equal(focus(), 'danger');
  const button = get('account');
  button.remove();
  await until(() => !isOpen('menu'));
  page.document.body.append(button);
  takeOff();
  await click(button);
  equal([isOpen('menu'), button.hasAttribute('aria-haspopup'), button.hasAttribute('aria-expanded')], [false, false, false]);
});

test('One row is current, for the keys and the pointer', async () => {
  const { page, get, style, over, focus, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  get('account').focus();
  await press('ArrowDown');
  equal([style('settings').backgroundColor, style('settings').outlineColor, style('settings').outlineWidth, style('settings').outlineOffset, style('settings').outlineStyle],
    [roles.accent, roles.ring, '2px', '-2px', 'solid']);
  await over('send');
  const lit = [...page.document.querySelectorAll('#menu button')].filter((row) => page.getComputedStyle(row).backgroundColor !== clear).map((row) => row.id);
  equal([lit, focus(), style('send').outlineStyle], [['send'], 'send', 'none']);
  await press('ArrowDown');
  equal([focus(), style('danger').outlineStyle], ['danger', 'solid']);
});

test('Pointing at a partly seen row leaves it in place', async () => {
  const { get, fill, focus, place, putMenuOn } = await openMenus();
  fill('long', 30, 'menuitem');
  putMenuOn(get('account'), get('long'));
  await click(get('account'));
  const menu = get('long');
  menu.scrollTop = 20;
  const row = place('long-1'), top = place('long').top;
  equal(row.top < top && row.bottom > top, true);
  await mouse('mouseMoved', row.left + 10, (top + row.bottom) / 2);
  equal([focus(), menu.scrollTop], ['long-1', 20]);
});

test('Rows have their roles, at rest and current', async () => {
  const { page, get, style, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  const key = () => page.getComputedStyle(get('settings').querySelector('kbd')).color;
  get('account').focus();
  await press('ArrowUp');
  equal([key(), style('danger').color], [roles['tertiary-foreground'], sent['--window-stop-hover']]);
  await press('Home');
  equal([style('danger').color, style('off').color, style('off').backgroundColor, style('off').outlineStyle], [roles['destructive-600'], roles['tertiary-foreground'], clear, 'solid']);
  equal(page.getComputedStyle(get('off').firstElementChild).opacity, '0.5');
  await press('ArrowDown');
  equal([key(), style('settings').color], [roles['muted-foreground'], roles.foreground]);
});

test('A contrast theme keeps to its own pairs', async () => {
  const { page, get, style, system, putMenuOn } = await openMenus('contrast');
  putMenuOn(get('account'), get('menu'));
  get('account').focus();
  await press('ArrowDown');
  const light = system('HighlightText'), grey = system('GrayText');
  equal([style('settings').color, page.getComputedStyle(get('settings').querySelector('kbd')).color, style('settings').outlineColor, style('settings').outlineOffset], [light, light, light, '-4px']);
  equal([style('checked').backgroundColor, style('checked').color], [clear, roles.foreground]);
  await press('End');
  equal([style('danger').color, style('danger').outlineColor], [light, light]);
  await press('Home');
  equal([style('off').color, style('off').outlineColor, style('off').outlineOffset, page.getComputedStyle(get('off').firstElementChild).opacity], [grey, roles.ring, '-2px', '1']);
});

test('What is off has its shortcut in its own grey', async () => {
  for (const [look, wanted] of [['clay.light', () => roles['tertiary-foreground']], ['contrast', (system) => system('GrayText')]]) {
    const { page, get, focus, system, putMenuOn } = await openMenus(look);
    for (const tag of ['kbd', 'small']) get('off').append(Object.assign(page.document.createElement(tag), { textContent: '7' }));
    putMenuOn(get('account'), get('menu'));
    const seen = () => [...get('off').querySelectorAll('kbd, small')].map((part) => page.getComputedStyle(part).color), grey = wanted(system);
    get('account').focus();
    await press('ArrowDown');
    equal([look, focus(), seen()], [look, 'settings', [grey, grey]]);
    await press('Home');
    equal([look, focus(), seen()], [look, 'off', [grey, grey]]);
  }
});

test('A held key does not go on into what is behind', async () => {
  const { page, get, focus, isOpen, openMenu } = await openMenus();
  get('settings').setAttribute('aria-keyshortcuts', 'Backspace');
  const heard = [], hold = { type: 'rawKeyDown', key: 'Backspace', windowsVirtualKeyCode: 8 };
  page.document.addEventListener('keydown', (event) => heard.push(event.key));
  get('cell').value = '12345';
  get('cell').focus();
  openMenu(get('menu'), get('cell'));
  await browser('Input.dispatchKeyEvent', hold);
  for (let at = 0; at < 3; at++) await browser('Input.dispatchKeyEvent', { ...hold, autoRepeat: true });
  equal([isOpen('menu'), focus(), get('cell').value, heard], [false, 'cell', '12345', []]);
  await browser('Input.dispatchKeyEvent', { ...hold, type: 'keyUp' });
  // Pressed anew it is the box's, and held then it deletes as ever.
  await browser('Input.dispatchKeyEvent', hold);
  await browser('Input.dispatchKeyEvent', { ...hold, autoRepeat: true });
  await browser('Input.dispatchKeyEvent', { ...hold, type: 'keyUp' });
  equal(get('cell').value, '123');
});

test('The page behind hears no key of the menu', async () => {
  const { page, get, putMenuOn } = await openMenus();
  putMenuOn(get('account'), get('menu'));
  await click(get('account'));
  const heard = [];
  // Ctrl alone is a key of its own in some builds of Edge, and no key of the menu's.
  page.document.addEventListener('keydown', (event) => { if (event.key !== 'Control') heard.push(event.key); });
  for (const key of ['ArrowLeft', 'ArrowRight', 'ArrowDown', 'Enter', ' ', 'Ctrl+s']) await press(key);
  equal(heard, ['s']);
});

test('A long word that is no row ends in dots', async () => {
  const { get, style, putMenuOn } = await openMenus();
  get('who').textContent = 'x'.repeat(80);
  get('menu').style.setProperty('max-width', '244px');
  putMenuOn(get('account'), get('menu'));
  await click(get('account'));
  equal([style('who').overflowX, style('who').textOverflow, get('who').scrollWidth > get('who').clientWidth, get('menu').scrollWidth <= get('menu').clientWidth], ['hidden', 'ellipsis', true, true]);
});

test('The corners follow the look', async () => {
  for (const [look, box, row] of [['clay.light', '12px', '8px'], ['clay.dark', '12px', '8px'], ['supabase.light', '10px', '6px'], ['supabase.dark', '10px', '6px']]) {
    const { style } = await openMenus(look);
    equal([look, style('menu').borderTopLeftRadius, style('settings').borderTopLeftRadius], [look, box, row]);
  }
});

test('A box can stand close to its cell, as wide', async () => {
  const { get, place, putAt } = await openMenus();
  get('plain').popover = 'manual';
  get('plain').showPopover();
  putAt(get('plain'), get('cell'), { gap: 0, atLeast: 320 });
  equal([place('plain').top - place('cell').bottom, get('plain').offsetWidth, get('plain').dataset.side], [0, 320, 'under']);
  putAt(get('plain'), get('cell'), { gap: 0, side: 'over' });
  equal([place('cell').top - place('plain').bottom, get('plain').dataset.side], [0, 'over']);
});

test('A box hears once why it has to close', async () => {
  const { page, get, watchToClose } = await openMenus();
  const heard = [];
  const stop = watchToClose(get('plain'), get('cell'), (event) => heard.push(event ? event.type : 'other'));
  await click(get('cell'));                  // what the box stands at is no outside
  equal(heard, []);
  await click(get('other'));
  equal(heard, ['mousedown']);
  page.dispatchEvent(new page.Event('resize'));
  equal(heard, ['mousedown', 'other']);
  stop();
  await click(get('other'));
  get('cell').remove();
  await new Promise((resolve) => setTimeout(resolve, 20));
  equal(heard, ['mousedown', 'other']);
});
