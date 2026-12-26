import { test, equal, until, open, click, mouse } from './run.js';

// The list alone, at an input that stands for a cell. Every colour is made up, so a colour that is seen here came from the role
// it is named for.
const roles = { popover: 'rgb(1, 1, 1)', accent: 'rgb(2, 2, 2)', border: 'rgb(3, 3, 3)', foreground: 'rgb(4, 4, 4)', ring: 'rgb(5, 5, 5)' };
const clear = 'rgba(0, 0, 0, 0)';

async function openList({ at = 'cell', count = 3, texts, chosen = -1, look = 'clay.light', closed } = {}) {
  const page = await open('/tests/list.html', 800, 600);
  const root = page.document.documentElement;
  root.dataset.theme = look;
  for (const [role, colour] of Object.entries(roles)) root.style.setProperty('--color-' + role, colour);
  root.style.setProperty('--window-shadow', 'rgb(9, 9, 9)');
  await mouse('mouseMoved', 790, 590);
  const { putListOn } = await page.eval("import('/source/controls/list.js')");
  const get = (id) => page.document.getElementById(id);
  const box = get(at), popup = get('list'), heard = [];
  const list = putListOn(box, popup, { pick: (index) => heard.push(index), closed });
  list.fill(texts ?? Array.from({ length: count }, (_, index) => `Row ${index + 1}`), chosen);
  box.focus();
  const rows = popup.firstElementChild, row = (index) => rows.children[index];
  const named = () => { const id = box.getAttribute('aria-activedescendant'); return id === null ? null : [...rows.children].findIndex((each) => each.id === id); };
  const place = (element) => element.getBoundingClientRect();
  const style = (element, layer) => page.getComputedStyle(element, layer);
  const over = async (index) => {
    const { x, y, width, height } = place(row(index));
    await mouse('mouseMoved', x + width / 2 - 3, y + height / 2);
    await mouse('mouseMoved', x + width / 2, y + height / 2);
  };
  const faded = () => [...rows.children].findIndex((each) => style(each).maskImage !== 'none');
  return { page, get, box, popup, rows, row, list, heard, named, place, style, over, faded };
}

test('A list leaves the focus in its box', async () => {
  const { page, box, popup, rows, list, heard, named, place, over, row } = await openList({ count: 12 });
  equal([box.getAttribute('aria-expanded'), box.getAttribute('aria-controls') === rows.id, rows.getAttribute('role')], ['false', true, 'listbox']);
  equal(list.open(0), true);
  equal([place(popup).top - place(box).bottom, popup.offsetWidth, rows.clientHeight, page.document.activeElement.id, named()], [0, 260, 224, 'cell', 0]);
  equal(box.getAttribute('aria-expanded'), 'true');
  list.move(9);
  equal([named(), list.current(), place(row(9)).bottom <= place(rows).bottom], [9, 9, true]);
  list.move(20);
  equal(named(), 11);
  list.move(-40);
  equal(named(), 0);
  await over(2);
  equal(named(), 2);
  await click(row(3));
  equal([heard, page.document.activeElement.id, list.isOpen()], [[3], 'cell', true]);
  list.close();
  equal([popup.matches(':popover-open'), box.getAttribute('aria-expanded'), named()], [false, 'false', null]);
});

test('A list opens on no row, and never empty', async () => {
  const { list, named } = await openList();
  equal([list.open(-1), list.current(), named()], [true, -1, null]);
  list.move(1);
  equal(list.current(), 0);
  list.close();
  list.open(-1);
  list.move(-1);
  equal(list.current(), 2);
  list.to(1);
  equal([list.current(), named()], [1, 1]);
  list.to(20);
  equal([list.current(), named()], [2, 2]);
  list.to(-1);
  equal([list.current(), named()], [-1, null]);
  list.fill([], -1);
  equal([list.isOpen(), list.open(-1), list.isOpen()], [false, false, false]);
});

test('A list closes when its box is left', async () => {
  let closed = 0;
  const { page, get, box, list, rows, place } = await openList({ count: 30, closed: () => { closed += 1; } });
  const leaves = {
    focus: () => get('low').focus(),
    press: () => mouse('mousePressed', 600, 500, { button: 'left', clickCount: 1 }),
    scroll: () => { get('scroller').scrollTop = 40; },
    size: () => { page.frameElement.style.width = '790px'; },
  };
  for (const [index, [name, leave]] of Object.entries(leaves).entries()) {
    box.focus();
    list.open(0);
    await leave();
    await until(() => !list.isOpen());
    equal([name, closed, box.getAttribute('aria-expanded')], [name, index + 1, 'false']);
  }
  await mouse('mouseReleased', 600, 500, { button: 'left', clickCount: 1 });
  // Its box, its own scrollbar and its own scrolling are no way out. An Edge with no window draws no scrollbar but one of a style.
  const drawn = page.document.createElement('style');
  drawn.textContent = '.list-rows { scrollbar-width: auto; scrollbar-color: auto; } .list-rows::-webkit-scrollbar { width: 14px; }';
  page.document.head.append(drawn);
  box.focus();
  list.open(0);
  rows.scrollTop = 60;
  await until(() => rows.scrollTop === 60);
  equal(rows.offsetWidth - rows.clientWidth, 14);
  const at = place(rows);
  // Pressed until it answers: on a busy computer the browser can still have the picture without the scrollbar.
  await until(async () => {
    for (const type of ['mousePressed', 'mouseReleased']) await mouse(type, at.right - 7, at.bottom - 20, { button: 'left', clickCount: 1 });
    return rows.scrollTop > 60;
  });
  equal([list.isOpen(), page.document.activeElement.id], [true, 'cell']);
  await click(box);
  equal([list.isOpen(), page.document.activeElement.id, closed], [true, 'cell', 4]);
});

test('A list opens over its box, and stays inside', async () => {
  const low = await openList({ at: 'low', count: 100 });
  low.list.open(99);
  equal([low.place(low.box).top - low.place(low.popup).bottom, low.rows.clientHeight, low.named()], [0, 224, 99]);
  equal(low.place(low.row(99)).bottom <= low.place(low.rows).bottom, true);
  const side = await openList({ at: 'side', texts: ['A name that is wider than its box'] });
  side.list.open(0);
  equal([Math.round(side.place(side.popup).right), side.popup.offsetWidth > 90], [792, true]);
});

test('Text goes in as text, from its own side', async () => {
  const { page, list, row, style, rows } = await openList({ texts: ['<img src=x onerror="window.ran = 1">', 'شركة', 'P1'] });
  list.open(0);
  equal([rows.querySelectorAll('img').length, row(0).textContent, page.ran === undefined], [0, '<img src=x onerror="window.ran = 1">', true]);
  equal([0, 1, 2].map((index) => style(row(index).firstElementChild).direction), ['ltr', 'rtl', 'ltr']);
});

test('The chosen row has its check at the end', async () => {
  const { list, row, style, place, rows } = await openList({ chosen: 1 });
  list.open(0);
  equal([...rows.children].map((each) => each.getAttribute('aria-selected')), ['false', 'true', 'false']);
  equal([0, 1].map((index) => style(row(index), '::after').content === 'none'), [true, false]);
  // Two legs that are drawn, after the words, which take all the room before it. At 100 % the browser draws 1.5 as 1.
  const check = style(row(1), '::after');
  equal([check.borderRightWidth, check.borderBottomWidth, check.borderRightStyle, check.width, check.height, check.borderRightColor], ['1px', '1px', 'solid', '5.5px', '11px', roles.foreground]);
  equal(place(row(1)).right - place(row(1).firstElementChild).right, 10 + 4 + 5.5 + 24);
  // The words of every row start at one place, with the check or without it.
  equal(new Set([...rows.children].map((each) => place(each.firstElementChild).left)).size, 1);
  list.fill(['Row 1', 'Row 2'], 0);
  equal([...rows.children].map((each) => each.getAttribute('aria-selected')), ['true', 'false']);
});

test('The current row is one, and the keyboard rings it', async () => {
  const { list, row, style, over, rows, popup } = await openList();
  list.open(0);
  const seen = () => [...rows.children].map((each) => [style(each).backgroundColor, style(each).outlineStyle]);
  equal(seen(), [[roles.accent, 'solid'], [clear, 'none'], [clear, 'none']]);
  equal([style(row(0)).outlineColor, style(row(0)).outlineWidth, style(row(0)).outlineOffset], [roles.ring, '2px', '-2px']);
  await over(1);
  equal(seen(), [[clear, 'none'], [roles.accent, 'none'], [clear, 'none']]);
  list.move(1);
  equal(seen(), [[clear, 'none'], [clear, 'none'], [roles.accent, 'solid']]);
  equal([style(popup).backgroundColor, style(popup).borderTopColor, style(popup).boxShadow, row(0).offsetHeight], [roles.popover, roles.border, 'rgb(9, 9, 9) 0px 8px 24px 0px', 28]);
});

test('The last row seen fades while more follow', async () => {
  const { list, rows, faded } = await openList({ count: 100 });
  list.open(0);
  equal(faded(), 7);
  list.to(7);
  equal(faded(), -1);
  list.to(3);
  equal(faded(), 7);
  list.to(99);
  await until(() => faded() === -1);
  rows.scrollTop = 0;
  await until(() => faded() === 7);
  const short = await openList({ count: 8 });
  short.list.open(0);
  equal([short.faded(), short.rows.scrollHeight === short.rows.clientHeight], [-1, true]);
});

test('The wheel scrolls the list and not the page', async () => {
  const { page, list, rows, place } = await openList({ count: 100 });
  page.document.body.style.cssText = 'height: 3000px; overflow: visible';
  list.open(0);
  const { x, y } = place(rows);
  // Twice at its end: a scroll that is over there must not go on to what is behind.
  rows.scrollTop = 1e6;
  await until(() => rows.scrollTop > 2000);
  const end = rows.scrollTop;
  await mouse('mouseWheel', x + 40, y + 40, { deltaX: 0, deltaY: 300 });
  await mouse('mouseWheel', x + 40, y + 40, { deltaX: 0, deltaY: -56 });
  await until(() => rows.scrollTop < end);
  equal([page.scrollY, list.isOpen()], [0, true]);
  // The page does scroll where there is no list, or the line above would prove nothing.
  await mouse('mouseWheel', 600, 500, { deltaX: 0, deltaY: 300 });
  await until(() => page.scrollY > 0);
});

test('The corner and a contrast theme follow the look', async () => {
  const corners = [];
  for (const look of ['clay.light', 'clay.dark', 'supabase.light', 'supabase.dark']) {
    const { list, popup, row, style } = await openList({ look });
    list.open(0);
    corners.push([style(popup).borderTopLeftRadius, style(row(0)).borderTopLeftRadius]);
  }
  equal(corners, [['12px', '8px'], ['12px', '8px'], ['10px', '6px'], ['10px', '6px']]);
  const { page, list, row, style, faded } = await openList({ look: 'contrast', count: 20, chosen: 0 });
  const probe = page.document.createElement('i');
  probe.style.color = 'HighlightText';
  page.document.body.append(probe);
  const on = style(probe).color;
  list.open(0);
  equal([style(row(0)).backgroundColor, style(row(0)).color, style(row(0)).outlineColor, style(row(0)).outlineOffset, style(row(0), '::after').borderRightColor, faded()], [roles.accent, on, on, '-4px', on, -1]);
});

test('A list is taken off its box', async () => {
  const { box, popup, list } = await openList();
  list.open(0);
  list.takeOff();
  equal([popup.matches(':popover-open'), popup.children.length], [false, 0]);
  equal(['aria-expanded', 'aria-controls', 'aria-activedescendant'].map((name) => box.hasAttribute(name)), [false, false, false]);
});
