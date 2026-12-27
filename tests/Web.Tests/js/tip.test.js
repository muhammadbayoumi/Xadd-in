import { test, equal, until, open, click, mouse, press } from './run.js';

// The tooltip alone, on a page of its own, with the button and the menu it stands beside. Its colours are made up.
const sent = { '--window-tip': 'rgb(1, 1, 1)', '--window-tip-words': 'rgb(2, 2, 2)', '--window-tip-quiet': 'rgb(3, 3, 3)', '--window-tip-edge': 'rgb(4, 4, 4)' };
const wait = (time) => new Promise((resolve) => setTimeout(resolve, time));

async function openTips(width = 800, height = 600) {
  const page = await open('/tests/tip.html', width, height);
  for (const [name, colour] of Object.entries(sent)) page.document.documentElement.style.setProperty(name, colour);
  await mouse('mouseMoved', width - 20, height - 20);
  const [{ stopPressesWhenOff }, { putMenuOn }, { showTips }] = await page.eval("Promise.all(['button', 'menu', 'tip'].map((name) => import(`/source/controls/${name}.js`)))");
  stopPressesWhenOff(page.document);
  const takeBack = showTips(page.document);
  const get = (id) => page.document.getElementById(id);
  const tip = () => page.document.querySelector('.tip');
  // What it says, each part on its own: the name, the shortcut, the reason.
  const says = () => tip() && [...tip().children].filter((part) => !part.hidden).map((part) => part.textContent);
  const over = (id) => { const at = get(id).getBoundingClientRect(); return mouse('mouseMoved', at.left + at.width / 2, at.top + at.height / 2); };
  const away = () => mouse('mouseMoved', width - 20, height - 20);
  const comes = () => until(() => tip() !== null);
  const goes = () => until(() => tip() === null);
  // What a screen reader hears beside the name.
  const described = (id) => (get(id).getAttribute('aria-describedby') ?? '').split(' ').filter(Boolean).map((each) => get(each).textContent);
  return { page, get, tip, says, over, away, comes, goes, described, putMenuOn, takeBack };
}

test('It comes after the pointer has rested', async () => {
  const { page, get, says, over, comes, away, goes } = await openTips();
  let came = 0, seen = 0;
  get('back').addEventListener('pointerover', () => { came = page.performance.now(); });
  new page.MutationObserver(() => { seen ||= page.performance.now(); }).observe(page.document.body, { childList: true });
  await over('back');
  await comes();
  equal([says(), seen - came >= 245], [['Back'], true]);
  await wait(600);
  equal(says(), ['Back']);
  await away();
  await goes();
});

test('The keyboard brings it, a press does not', async () => {
  const { page, get, tip, says, comes } = await openTips();
  await press('Tab');
  equal(page.document.activeElement.id, 'back');
  await comes();
  equal(says(), ['Back']);
  // Held down longer than the wait: the press has given the focus, and still none comes.
  const at = get('pane').getBoundingClientRect(), x = at.left + 14, y = at.top + 14;
  await mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount: 1 });
  await wait(400);
  equal([page.document.activeElement.id, tip()], ['pane', null]);
  await mouse('mouseReleased', x, y, { button: 'left', clickCount: 1 });
  await wait(400);
  equal(tip(), null);
});

test('The pointer can go onto it', async () => {
  const { tip, over, comes, away, goes } = await openTips();
  await over('back');
  await comes();
  const at = tip().getBoundingClientRect();
  await mouse('mouseMoved', at.left + at.width / 2, at.top + at.height / 2);
  await wait(600);
  equal(tip() !== null, true);
  await away();
  await goes();
});

test('It says what its control has, and ties the rest', async () => {
  const { get, tip, says, over, comes, away, goes, described } = await openTips();
  get('title').setAttribute('aria-describedby', 'cell');
  const wanted = { back: [['Back'], []], pane: [['Side pane', 'Ctrl+B'], ['Ctrl+B']], off: [['Export', 'Nothing is calculated yet.'], ['Nothing is calculated yet.']],
    title: [['Tower A / Piles'], ['']] };
  for (const [id, [texts, ties]] of Object.entries(wanted)) {
    await over(id);
    await comes();
    equal([id, says(), described(id)], [id, texts, ties]);
    // The reason stands on a line of its own.
    if (id === 'off') equal(tip().children[1].getBoundingClientRect().top >= tip().children[0].getBoundingClientRect().bottom, true);
    await away();
    await goes();
    equal([id, get(id).getAttribute('aria-describedby')], [id, id === 'title' ? 'cell' : null]);
  }
});

test('A description it does not show is kept', async () => {
  const { get, says, over, comes, described } = await openTips();
  get('pane').setAttribute('aria-description', 'Shows the drawing.');
  await over('pane');
  await comes();
  equal([says(), described('pane')], [['Side pane', 'Ctrl+B'], ['Ctrl+B', 'Shows the drawing.']]);
});

test('Words that are cut are shown whole', async () => {
  const { get, tip, says, over, away, comes, goes } = await openTips();
  await over('words');
  await wait(400);
  equal(tip(), null);
  await away();
  get('words').style.width = '40px';
  await over('words');
  await comes();
  equal(says(), ['Recognize again']);
  await away();
  await goes();
  get('words').style.width = '';
  await over('words');
  await wait(400);
  equal(tip(), null);
});

test('A folding row shows cut words open or closed', async () => {
  const { get, says, over, away, comes, goes, tip } = await openTips();
  const row = get('words');
  row.style.width = '80px';
  row.textContent = 'A long title that does not fit';
  for (const expanded of ['false', 'true']) {
    row.setAttribute('aria-expanded', expanded);
    await over('words');
    await comes();
    equal(says(), [row.textContent]);
    await away();
    await goes();
  }
  row.setAttribute('aria-controls', 'menu');
  await over('words');
  await wait(400);
  equal(tip(), null);
});

test('The title of a picture is no word', async () => {
  const { get, says, over, comes } = await openTips();
  get('back').innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><title>Arrow</title></svg>';
  await over('back');
  await comes();
  equal(says(), ['Back']);
});

test('A name is text, never markup', async () => {
  const { page, get, tip, says, over, comes } = await openTips();
  get('back').setAttribute('aria-label', '<img src=x onerror="window.ran = 1">');
  await over('back');
  await comes();
  equal([says(), tip().querySelector('img'), page.ran === undefined], [['<img src=x onerror="window.ran = 1">'], null, true]);
});

test('Escape puts it away, and is used once', async () => {
  const { page, get, tip, over, comes } = await openTips();
  const heard = [];
  page.addEventListener('keydown', (event) => heard.push([event.key, event.target.id, event.defaultPrevented]));
  await press('Tab');
  await comes();
  heard.length = 0;                          // whether the page hears the Tab that enters it depends on the browser
  await press('Escape');
  equal([tip(), page.document.activeElement.id, heard], [null, 'back', []]);
  await press('Escape');
  equal(heard, [['Escape', 'back', false]]);
  get('cell').focus();
  await over('back');
  await comes();
  await press('Escape');
  equal([tip(), page.document.activeElement.id, heard.at(-1)], [null, 'cell', ['Escape', 'cell', false]]);
  await wait(400);
  equal(tip(), null);
});

test('Escape leaves what it stands in open', async () => {
  const { page, get, tip, comes } = await openTips();
  const card = page.document.createElement('div');
  card.popover = 'auto';
  card.append(get('pane'));
  page.document.body.append(card);
  card.showPopover();
  await press('Tab');
  get('pane').focus();
  await comes();
  await press('Escape');
  equal([tip(), card.matches(':popover-open')], [null, true]);
  await press('Escape');
  equal(card.matches(':popover-open'), false);
});

test('What moved last has it', async () => {
  const { page, get, says, over, comes } = await openTips();
  await over('words');                       // a button that shows its words has none, and holds none back
  await press('Tab');
  equal(page.document.activeElement.id, 'back');
  await comes();
  equal(says(), ['Back']);
  // The pointer goes on to a control with none: the keyboard's stays.
  await over('title');
  await until(() => says()?.[0] === 'Tower A / Piles');
  await over('words');
  await until(() => says()?.[0] === 'Back');
  await over('off');
  await until(() => says()?.[0] === 'Export');
  await press('Tab');
  await until(() => says()?.[0] === 'Side pane');
  equal(page.document.activeElement.id, 'pane');
});

test('A part of the page can have them alone', async () => {
  const { page, get, tip, says, over, away, comes, goes, takeBack } = await openTips();
  takeBack();
  const part = page.document.createElement('div');
  part.append(get('back'));
  page.document.body.append(part);
  const { showTips } = await page.eval("import('/source/controls/tip.js')");
  showTips(part);
  await over('pane');
  await wait(400);
  equal(tip(), null);
  await over('back');
  await comes();
  get('cell').focus();
  await press('Escape');
  equal(tip(), null);
  await away();
  await over('back');
  await comes();
  equal(says(), ['Back']);
  await over('words');
  await goes();
});

test('A press by a key puts it away too', async () => {
  const { page, get, tip, comes } = await openTips();
  for (const key of ['Enter', ' ']) {
    get('cell').focus();
    await press('Shift+Tab');
    await press('Shift+Tab');
    equal(page.document.activeElement.id, 'off');
    await comes();
    await press(key);
    equal([key, tip()], [key, null]);
  }
});

test('Put away, it does not come back by itself', async () => {
  const { get, tip, over, comes, away } = await openTips();
  for (const put of [() => click(get('back')), () => press('Escape')]) {
    await away();
    await over('back');
    await comes();
    await put();
    equal(tip(), null);
    // The pointer rests on it still. What is typed and pressed elsewhere does not bring it back.
    get('cell').focus();
    await press('5');
    await press('Enter');
    get('words').focus();
    await wait(400);
    equal(tip(), null);
  }
});

test('It never stands for a row that is not seen', async () => {
  const { get, tip, over, comes, goes, putMenuOn } = await openTips();
  putMenuOn(get('opens'), get('menu'));
  // By the pointer, which rests where the row was.
  await click(get('opens'));
  await over('row-off');
  await wait(100);
  await press('Escape');
  for (let at = 0; at < 20; at++) {
    await wait(20);
    equal(tip(), null);
  }
  for (const time of [100, 0]) {
    get('opens').focus();
    await press('ArrowUp');
    await press('End');                      // the row that is off
    if (time) await wait(time); else await comes();
    await press('Tab');
    equal(get('menu').matches(':popover-open'), false);
    await wait(60);
    equal([time, tip()], [time, null]);
    await wait(400);
    equal([time, tip()], [time, null]);
  }
  await goes();
});

test('A description it has already stays beside it', async () => {
  const { get, over, comes, away, goes } = await openTips();
  get('words').firstChild.before(Object.assign(get('words').ownerDocument.createElement('i'), { id: 'more' }));
  get('pane').setAttribute('aria-describedby', 'more');
  await over('pane');
  await comes();
  equal([get('pane').getAttribute('aria-describedby').split(' ')[0], get('pane').getAttribute('aria-describedby').split(' ').length], ['more', 2]);
  await away();
  await goes();
  equal(get('pane').getAttribute('aria-describedby'), 'more');
});

test('A scroll takes it, open or on its way', async () => {
  const { page, get, tip, over, comes, away } = await openTips();
  const long = Object.assign(page.document.createElement('div'), { innerHTML: '<p style="height: 900px"></p>' });
  long.style.cssText = 'position: absolute; top: 450px; height: 50px; width: 50px; overflow: auto';
  page.document.body.append(long);
  await over('back');
  await comes();
  long.scrollTop = 20;
  await until(() => tip() === null);
  await away();
  await over('back');
  await wait(100);
  long.scrollTop = 40;
  await wait(400);
  equal([tip(), get('back').isConnected], [null, true]);
});

test('In a dialog it is part of the dialog', async () => {
  const { page, get, tip, over, comes } = await openTips();
  const card = page.document.createElement('dialog');
  get('off').style.position = 'static';
  card.append(get('off'));
  page.document.body.append(card);
  card.showModal();
  await over('off');
  await comes();
  equal(card.contains(tip()), true);
});

test('One on its way is stopped by a new size', async () => {
  const { page, tip, over } = await openTips();
  await over('back');
  await wait(100);
  page.dispatchEvent(new page.Event('resize'));
  await wait(400);
  equal(tip(), null);
});

test('A text taller than the window stays inside it', async () => {
  const { get, tip, over, comes } = await openTips();
  get('title').dataset.tip = Array.from({ length: 60 }, (_, at) => `Line ${at + 1}`).join('\n');
  await over('title');
  await comes();
  const at = tip().getBoundingClientRect();
  equal([at.top >= 8, at.bottom <= 592, tip().scrollHeight > tip().clientHeight], [true, true, true]);
});

test('Over a menu it goes first, then the menu', async () => {
  const { get, tip, says, comes, described, putMenuOn } = await openTips();
  putMenuOn(get('opens'), get('menu'));
  get('opens').focus();
  await press('ArrowDown');
  await wait(400);
  equal(tip(), null);                        // a row that shows its words and its shortcut has none
  await press('ArrowDown');
  await comes();
  const at = tip().getBoundingClientRect(), menu = get('menu').getBoundingClientRect();
  equal([says(), described('row-off'), at.left - menu.right, get('menu').matches(':popover-open')], [['There is no project.'], ['There is no project.'], 6, true]);
  await press('Escape');
  equal([tip(), get('menu').matches(':popover-open')], [null, true]);
  await press('Escape');
  equal(get('menu').matches(':popover-open'), false);
});

test('A press puts it away until the pointer is back', async () => {
  const { page, get, tip, over, away, comes, putMenuOn } = await openTips();
  await over('back');
  await comes();
  await click(get('back'));
  equal(tip(), null);
  await wait(400);
  equal(tip(), null);
  await away();
  await over('back');
  await comes();
  get('opens').dataset.tip = 'More';
  putMenuOn(get('opens'), get('menu'));
  await click(get('opens'));
  await away();
  await over('opens');
  await wait(400);
  equal([get('menu').matches(':popover-open'), page.document.querySelector('.tip')], [true, null]);
});

test('It goes with what it says', async () => {
  const { page, get, tip, over, away, comes } = await openTips();
  const gone = async (id, change) => {
    await away();
    await over(id);
    await comes();
    change();
    await wait(30);
    equal([id, tip()], [id, null]);
  };
  await gone('off', () => get('off').removeAttribute('aria-disabled'));
  await gone('pane', () => get('pane').setAttribute('aria-label', 'Other'));
  get('pane').setAttribute('aria-pressed', 'false');
  await gone('pane', () => get('pane').setAttribute('aria-pressed', 'true'));
  await gone('back', () => get('back').remove());
  await gone('pane', () => page.dispatchEvent(new page.Event('resize')));
  await gone('pane', () => page.dispatchEvent(new page.Event('blur')));
});

test('It stands under its control, or where it can', async () => {
  const { get, tip, over, away, goes, comes } = await openTips();
  const at = async (style, name) => {
    get('back').style.cssText = style;
    if (name) get('back').setAttribute('aria-label', name);
    await over('back');
    await comes();
    const seen = [tip().getBoundingClientRect(), get('back').getBoundingClientRect()];
    await away();
    await goes();
    return seen;
  };
  let [box, button] = await at('left: 300px; top: 100px');
  equal([box.top - button.bottom, Math.abs((box.left + box.right) / 2 - (button.left + button.right) / 2) <= 1], [6, true]);
  [box, button] = await at('left: 300px; top: 565px');
  equal(button.top - box.bottom, 6);
  [box] = await at('left: 770px; top: 100px', 'A name that is long');
  equal(800 - box.right, 8);
  [box] = await at('left: 770px; top: 100px', 'x'.repeat(300));
  equal([box.width <= 320, box.left >= 8, box.right <= 792, box.height > 17 * 5], [true, true, true, true]);
});

test('It has its colours and its size', async () => {
  const { page, tip, over, comes } = await openTips();
  await over('pane');
  await comes();
  const seen = page.getComputedStyle(tip()), key = page.getComputedStyle(tip().children[1]);
  equal([seen.backgroundColor, seen.color, seen.boxShadow, seen.borderTopLeftRadius, seen.padding, tip().offsetHeight], ['rgb(1, 1, 1)', 'rgb(2, 2, 2)', 'rgb(4, 4, 4) 0px 0px 0px 1px', '6px', '4px 10px', 25]);
  equal([key.color, key.marginLeft], ['rgb(3, 3, 3)', '9px']);
});

test('Taken back, it comes no more', async () => {
  const { tip, over, comes, takeBack } = await openTips();
  await over('back');
  await comes();
  takeBack();
  equal(tip(), null);
  await over('pane');
  await wait(400);
  equal(tip(), null);
});

const words = 'Recognize the drawing again';

async function openCutRow(id = 'row', text = words, position = {}) {
  const controls = await openTips();
  const { get, putMenuOn } = controls;
  Object.assign(get('opens').style, position);
  get('menu').style.maxWidth = '220px';
  const label = get(id).firstElementChild;
  label.textContent = text;
  const close = putMenuOn(get('opens'), get('menu'));
  await click(get('opens'));
  equal(label.scrollWidth > label.clientWidth, true);
  return { ...controls, close };
}

test('A menu closed during the wait brings no tooltip', async () => {
  // A hidden row has no width to measure, but the reason why it is off is still there.
  const { page, get, over, close } = await openCutRow('row-off', words.repeat(3));
  const seen = [];
  const observer = new page.MutationObserver((changes) => {
    for (const { addedNodes } of changes) for (const node of addedNodes) {
      if (node.matches?.('.tip')) seen.push(node.textContent);
    }
  });
  observer.observe(page.document.body, { childList: true });

  // Close just before the wait calls back, in the same turn so no pointer event can intervene.
  const schedule = page.setTimeout;
  let closed = false;
  page.setTimeout = (run, delay, ...args) => schedule.call(page, () => {
    if (delay === 250 && !closed) {
      page.setTimeout = schedule;
      close();
      closed = true;
    }
    run(...args);
  }, delay);
  await over('row-off');
  await until(() => closed);
  equal(get('menu').matches(':popover-open'), false);
  await wait(400);
  observer.disconnect();
  equal(seen, []);
});

test('The pointer leaving the window takes it', async () => {
  const { page, over, comes, goes } = await openTips();
  await over('back');
  await comes();
  await mouse('mouseMoved', page.frameElement.getBoundingClientRect().right + 20, 20);
  await goes();
});

test('The focus leaving to nothing takes it', async () => {
  const { page, get, comes, goes } = await openTips();
  await press('Tab');
  await comes();
  get('back').blur();
  equal(page.document.activeElement === page.document.body, true);
  await goes();
});

test('The cut words of a row stand beside the menu', async () => {
  const { get, tip, says, over, comes } = await openCutRow();
  await over('row');
  await comes();
  const box = tip().getBoundingClientRect(), row = get('row').getBoundingClientRect();
  equal([says(), box.left > get('menu').getBoundingClientRect().right, box.top < row.bottom && box.bottom > row.top], [[words], true, true]);
});

test('At the right edge it stands before the menu', async () => {
  const { page, get, tip, over, comes } = await openCutRow('row', words, { left: '700px' });
  await over('row');
  await comes();
  const box = tip().getBoundingClientRect(), menu = get('menu').getBoundingClientRect();
  equal([box.right < menu.left, box.left >= 0, box.top >= 0, box.bottom <= page.innerHeight], [true, true, true, true]);
});

test('Beside a menu at least 8 px stay under it', async () => {
  const { page, get, tip, over, comes } = await openCutRow('row-off', (words + ' ').repeat(10), { top: '480px' });
  await over('row-off');
  await comes();
  const box = tip().getBoundingClientRect(), row = get('row-off').getBoundingClientRect();
  // Centring it on this row would leave less than 8 px.
  equal((row.top + row.bottom + box.height) / 2 > page.innerHeight - 8, true);
  equal([box.left > get('menu').getBoundingClientRect().right, page.innerHeight - box.bottom >= 8], [true, true]);
});

test('In a window narrower than 336 it stays inside', async () => {
  const { page, get, tip, over, comes } = await openTips(300);
  get('back').style.left = '250px';
  get('back').setAttribute('aria-label', 'x'.repeat(300));
  await over('back');
  await comes();
  const box = tip().getBoundingClientRect();
  equal([box.left >= 0, box.right <= page.innerWidth, box.top >= 0, box.bottom <= page.innerHeight], [true, true, true, true]);
});

async function changed(name, value) {
  const { get, tip, over, comes } = await openTips();
  await over('pane');
  await comes();
  get('pane').setAttribute(name, value);
  await Promise.resolve();                  // let the mutation observer run
  equal(tip() === null, true);
}

test('A changed aria-description puts it away', () => changed('aria-description', 'Shows the drawing.'));

test('A changed aria-checked puts it away', () => changed('aria-checked', 'true'));

test('A changed aria-selected puts it away', () => changed('aria-selected', 'true'));
