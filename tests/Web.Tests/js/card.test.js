import { test, equal, until, open, click, mouse, press, browser } from './run.js';

// The card alone, on a page of its own. Every colour is made up, so a colour that is seen here came from the role it is named for.
const roles = { card: 'rgb(1, 1, 1)', background: 'rgb(2, 2, 2)', border: 'rgb(3, 3, 3)', foreground: 'rgb(4, 4, 4)', accent: 'rgb(5, 5, 5)', ring: 'rgb(6, 6, 6)',
  'muted-foreground': 'rgb(7, 7, 7)', 'tertiary-foreground': 'rgb(8, 8, 8)', 'destructive-300': 'rgb(9, 9, 9)', 'destructive-400': 'rgb(10, 10, 10)',
  'destructive-600': 'rgb(11, 11, 11)', 'border-destructive': 'rgb(12, 12, 12)', 'border-control-hover': 'rgb(13, 13, 13)' };

async function openCards(look = 'clay.light', width = 1100, height = 640) {
  const page = await open('/tests/card.html', width, height);
  const root = page.document.documentElement;
  root.dataset.theme = look;
  for (const [role, colour] of Object.entries(roles)) root.style.setProperty('--color-' + role, colour);
  root.style.setProperty('--window-dim', 'rgb(14, 14, 14)');
  await mouse('mouseMoved', 1, 300);
  const { ask } = await page.eval("import('/source/controls/card.js')");
  const get = (id) => page.document.getElementById(id);
  const style = (id, layer) => page.getComputedStyle(get(id), layer);
  const focus = () => page.document.activeElement.id;
  const answers = [];
  // Asks from the opener, and keeps each answer with where the focus is then and whether the card is still open.
  const asks = () => {
    get('opener').focus();
    return ask(get('card'), (answer, returned) => answers.push([answer, returned, focus(), get('card').open]));
  };
  return { page, get, style, focus, ask, asks, answers };
}

const place = (element) => { const at = element.getBoundingClientRect(); return [at.left, at.top, at.right, at.bottom].map(Math.round); };

test('It has its look in Clay and in Mint', async () => {
  const wanted = { 'clay.light': [400, '12px', roles.card, roles['tertiary-foreground'], '0px'], 'supabase.dark': [384, '8px', roles.background, roles['muted-foreground'], '1px'] };
  for (const [look, seen] of Object.entries(wanted)) {
    const { get, style, asks } = await openCards(look);
    asks();
    equal([look, get('card').offsetWidth, style('card').borderTopLeftRadius, style('card').backgroundColor, style('message').color, style('title').borderBottomWidth], [look, ...seen]);
    equal([style('card', '::backdrop').backgroundColor, style('card').borderTopColor, style('title').fontSize], ['rgb(14, 14, 14)', roles.border, '16px']);
    const [left, top, right, bottom] = place(get('card'));
    equal([Math.abs(left - (1100 - right)) <= 1, Math.abs(top - (640 - bottom)) <= 1], [true, true]);
    equal([get('cancel').offsetHeight, get('cancel').offsetWidth, style('cancel').fontSize, style('cancel').paddingLeft], [28, 84, '13px', '10px']);
  }
});

test('Cancel has the focus, and Tab goes round', async () => {
  const { page, focus, asks, answers } = await openCards();
  asks();
  const seen = [focus()];
  for (const key of ['Tab', 'Tab', 'Tab', 'Shift+Tab', 'Shift+Tab']) {
    await press(key);
    seen.push(focus());
  }
  equal(seen, ['cancel', 'second', 'action', 'cancel', 'action', 'second']);
  let reached = 0;
  page.document.getElementById('behind').addEventListener('click', () => reached++);
  await click(page.document.getElementById('behind'));
  equal([reached, focus(), page.document.getElementById('card').open, answers], [0, 'second', true, []]);
});

test('Each way out gives its answer, once', async () => {
  const { get, asks, answers } = await openCards();
  for (const [way, answer] of [[() => click(get('cancel')), 'cancel'], [() => click(get('second')), 'second'], [() => click(get('action')), 'action'],
    [() => press('Enter'), 'cancel'], [() => press('Escape'), 'cancel']]) {
    asks();
    await way();
    equal(answers.splice(0), [[answer, true, 'opener', false]]);
  }
  await press('Escape');
  equal(answers, []);
});

test('It says when what opened it has gone', async () => {
  const { get, asks, answers } = await openCards();
  asks();
  get('opener').remove();
  await press('Escape');
  equal(answers, [['cancel', false, '', false]]);
});

test('The Enter that opened it answers nothing', async () => {
  const { page, get, ask, answers } = await openCards();
  get('opener').addEventListener('click', () => ask(get('card'), (answer) => answers.push(answer)));
  get('opener').focus();
  const enter = { type: 'keyDown', key: 'Enter', text: '\r', windowsVirtualKeyCode: 13 };
  await browser('Input.dispatchKeyEvent', enter);
  await browser('Input.dispatchKeyEvent', { ...enter, autoRepeat: true });
  equal([get('card').open, page.document.activeElement.id, answers], [true, 'cancel', []]);
  await browser('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Enter', windowsVirtualKeyCode: 13 });
});

test('The caller can close it, and only one asks', async () => {
  const { get, focus, ask, asks, answers } = await openCards();
  const close = asks();
  equal([ask(get('other'), () => answers.push('other')), get('other').open, get('card').open, focus()], [null, false, true, 'cancel']);
  close();
  equal([get('card').open, focus(), answers], [false, 'opener', []]);
  const other = ask(get('other'), () => {});
  equal([typeof other, get('other').open], ['function', true]);
  // One that left the page while it was open holds no other back.
  get('other').remove();
  equal(typeof asks(), 'function');
});

test('A card that left the page hears nothing more', async () => {
  const { page, get, ask, asks, answers } = await openCards();
  ask(get('other'), () => answers.push('other'));
  get('other').remove();
  asks();
  // Nor does it take the open card's place: no other opens over that one.
  const third = Object.assign(page.document.createElement('dialog'), { className: 'card' });
  page.document.body.append(third);
  await press('Tab');
  await press('Shift+Tab');
  equal([ask(third, () => {}), third.open], [null, false]);
  await press('Enter');
  equal([answers, get('card').open], [[['cancel', true, 'opener', false]], false]);
  // The same with no second card: the Enter is the page's.
  asks();
  get('card').remove();
  get('behind').addEventListener('click', () => answers.push('behind'));
  get('behind').focus();
  await press('Enter');
  equal(answers.slice(1), ['behind']);
});

test('An opener that is hidden now is no place', async () => {
  const { get, asks, answers } = await openCards();
  asks();
  get('opener').hidden = true;
  get('opener').style.display = 'none';
  await press('Escape');
  equal(answers, [['cancel', false, '', false]]);
});

test('A held Enter does not open it again', async () => {
  const { get, focus, ask, answers } = await openCards();
  get('opener').addEventListener('click', () => ask(get('card'), (answer) => answers.push(answer)));
  await click(get('opener'));
  const enter = { type: 'keyDown', key: 'Enter', text: '\r', windowsVirtualKeyCode: 13 };
  await browser('Input.dispatchKeyEvent', enter);
  await browser('Input.dispatchKeyEvent', { ...enter, autoRepeat: true });
  await browser('Input.dispatchKeyEvent', { ...enter, autoRepeat: true });
  equal([get('card').open, focus(), answers], [false, 'opener', ['cancel']]);
  await browser('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Enter', windowsVirtualKeyCode: 13 });
});

test('A label wider than the card takes more lines', async () => {
  const { get, asks } = await openCards('clay.light', 360, 420);
  for (const id of ['cancel', 'second', 'action']) get(id).textContent = 'W'.repeat(32);
  asks();
  for (const id of ['cancel', 'second', 'action']) {
    const words = get(id).ownerDocument.createRange(), button = get(id).getBoundingClientRect();
    words.selectNodeContents(get(id));
    const seen = words.getBoundingClientRect();
    equal([id, seen.left >= button.left, seen.right <= button.right, seen.bottom <= button.bottom, button.height > 28], [id, true, true, true, true]);
  }
});

test('A message that grows becomes a stop for Tab', async () => {
  const { get, focus, asks } = await openCards();
  asks();
  await press('Shift+Tab');
  equal(focus(), 'action');
  await press('Tab');
  get('message').textContent = Array.from({ length: 60 }, (_, at) => `Line ${at + 1}`).join('\n');
  await press('Shift+Tab');
  equal(focus(), 'message');
});

test('Long labels widen it, then go under each other', async () => {
  const { get, asks } = await openCards();
  for (const id of ['cancel', 'second', 'action']) get(id).textContent = 'A label of thirty-two characters';
  asks();
  equal(get('card').offsetWidth, 550);
  const wide = (id) => { const words = get(id).ownerDocument.createRange(); words.selectNodeContents(get(id)); return [words, get(id)].map((each) => each.getBoundingClientRect()); };
  const whole = ['cancel', 'second', 'action'].every((id) => { const [words, button] = wide(id); return words.left >= button.left + 10 && words.right <= button.right - 10; });
  equal([whole, place(get('action'))[3] > place(get('cancel'))[3]], [true, true]);
});

test('A long message scrolls, and keeps its buttons', async () => {
  const { get, focus, asks, answers } = await openCards('clay.light', 360, 300);
  get('message').textContent = Array.from({ length: 60 }, (_, at) => `Line ${at + 1}`).join('\n');
  asks();
  const [left, top, right, bottom] = place(get('card'));
  equal([left, top, right, bottom, place(get('action'))[3] < bottom], [16, 32, 344, 268, true]);
  equal(focus(), 'cancel');
  await press('Shift+Tab');
  equal(focus(), 'message');
  await press('End');
  await until(() => get('message').scrollTop > 0);
  await press('Enter');
  equal([answers, get('message').hasAttribute('tabindex')], [[['cancel', true, 'opener', false]], false]);
});

test('A title that fits is whole, with no scroll bar', async () => {
  const seen = [], wanted = [];
  // Windows' own scales. A page's zoom lays the letters out as those do, rounded to the pixels, and a device's scale here does not: at 125 % the
  // font needs 21.6 of the line's 20 (#2844).
  for (const zoom of [1, 1.25, 1.5, 1.75, 2]) {
    for (const look of ['clay.light', 'clay.dark', 'supabase.light', 'supabase.dark']) {
      const { page, get, style, asks } = await openCards(look, 1200, 800);
      page.document.documentElement.style.zoom = zoom;
      get('title').textContent = 'Save the changes to 2 projects?';
      asks();
      const title = get('title'), words = page.document.createRange();
      words.selectNodeContents(title);
      const under = words.getBoundingClientRect().bottom - title.getBoundingClientRect().bottom + title.offsetHeight * zoom - title.clientHeight * zoom;
      const line = (id) => get(id).offsetTop + parseFloat(style(id).paddingTop);
      seen.push([zoom, look, title.scrollHeight > title.clientHeight, title.offsetWidth - title.clientWidth, under > .5, Math.round(line('message') - line('title'))]);
      wanted.push([zoom, look, false, 0, false, look.startsWith('clay') ? 28 : 47]);
    }
  }
  equal(seen, wanted);
});

test('A title that just fits does not scroll', async () => {
  // 40 % of 310 is the room of five lines and the 24 over them.
  const { get, asks } = await openCards('clay.light', 360, 310);
  get('title').innerHTML = Array(5).fill('Tower g').join('<br>');
  asks();
  equal([get('title').scrollHeight > get('title').clientHeight, get('title').offsetWidth - get('title').clientWidth, get('message').offsetTop], [false, 0, get('title').offsetTop + 126]);
});

test('A long title scrolls inside the card', async () => {
  const { get, asks } = await openCards('clay.light', 360, 300);
  get('title').textContent = 'Delete ' + 'a long path '.repeat(30);
  asks();
  const [, top] = place(get('title')), [, cardTop, , bottom] = place(get('card'));
  // Its bar shows that there is more.
  equal([top >= cardTop, get('title').scrollHeight > get('title').clientHeight, get('title').offsetWidth > get('title').clientWidth, place(get('action'))[3] < bottom], [true, true, true, true]);
});

test('A card put back into the page can ask again', async () => {
  const { page, get, asks } = await openCards();
  asks();
  const card = get('card');
  card.remove();
  page.document.body.append(card);
  equal([typeof asks(), card.matches(':modal')], ['function', true]);
});

test('Words are text, and take their own direction', async () => {
  const { page, get, style, asks } = await openCards();
  get('title').textContent = 'Delete <b>x</b>.xlsx?';
  get('message').textContent = 'سيُحذف المشروع';
  asks();
  equal([get('title').children.length, style('title').direction, style('message').direction, page.getComputedStyle(get('cancel').parentElement).direction], [0, 'ltr', 'rtl', 'ltr']);
});

test('The button that destroys has its colours', async () => {
  const clear = 'rgba(0, 0, 0, 0)';
  const wanted = { 'clay.light': [roles['destructive-300'], clear, roles['destructive-600'], roles['destructive-600']], 'clay.dark': [roles['destructive-300'], clear, roles['destructive-600'], roles['destructive-600']],
    'supabase.light': [roles['destructive-300'], roles['border-destructive'], roles.foreground, roles.ring], 'supabase.dark': [roles['destructive-400'], roles['border-destructive'], roles.foreground, roles.ring] };
  for (const [look, seen] of Object.entries(wanted)) {
    const { get, style, asks } = await openCards(look);
    get('action').dataset.kind = 'danger';
    asks();
    equal([look, style('action').backgroundColor, style('action').borderTopColor, style('action').color], [look, ...seen.slice(0, 3)]);
    await press('Shift+Tab');
    equal([look, style('action').outlineColor], [look, seen[3]]);
    const [left, top] = place(get('action'));
    await mouse('mouseMoved', left + 8, top + 8);
    equal([look, style('action').backgroundImage, style('action').backgroundColor], [look, `linear-gradient(${roles.accent}, ${roles.accent})`, seen[0]]);
  }
  const { page, get, style, asks } = await openCards('contrast');
  const system = (name) => { const probe = page.document.createElement('i'); probe.style.color = name; page.document.body.append(probe); const seen = page.getComputedStyle(probe).color; probe.remove(); return seen; };
  get('action').dataset.kind = 'danger';
  asks();
  const seen = () => [style('action').backgroundColor, style('action').borderTopColor, style('action').color];
  equal(seen(), [system('Highlight'), roles.border, system('HighlightText')]);
  const [left, top] = place(get('action'));
  await mouse('mouseMoved', left + 8, top + 8);
  equal(seen(), [system('Highlight'), roles.border, system('HighlightText')]);
});

test('A press on an answer that is off answers nothing', async () => {
  const { get, asks, answers } = await openCards();
  get('action').setAttribute('aria-disabled', 'true');
  asks();
  await click(get('action'));
  equal([get('card').open, answers], [true, []]);
  await press('Enter');                      // the focus is on that answer still
  equal([get('card').open, answers], [true, []]);
  await press('Escape');
  equal(answers, [['cancel', true, 'opener', false]]);
});

test('A smaller window makes the message a stop for Tab', async () => {
  const { page, get, focus, asks } = await openCards('clay.light', 1100, 900);
  get('message').textContent = Array.from({ length: 30 }, (_, at) => `Line ${at + 1}`).join('\n');
  asks();
  await press('Shift+Tab');
  equal(focus(), 'action');                  // the message is whole: no stop
  // Smaller: the message no longer fits, and Tab stops on it.
  page.frameElement.style.height = '420px';
  await until(() => get('message').hasAttribute('tabindex'));
  equal([page.innerHeight, get('message').scrollHeight > get('message').clientHeight], [420, true]);
  await press('Tab');
  equal(focus(), 'message');
  // Large again: no stop.
  page.frameElement.style.height = '900px';
  await until(() => !get('message').hasAttribute('tabindex'));
  await press('Tab');
  equal(focus(), 'cancel');
});

// Only card.html suppresses animation for the other tests.
async function movingCard(look, motion) {
  await browser('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: motion }] });
  const controls = await openCards(look);
  const sheet = controls.page.document.querySelector('style').sheet;
  const still = [...sheet.cssRules].findIndex((rule) => rule.selectorText === '.card');
  sheet.deleteRule(still);
  controls.asks();
  return controls;
}

async function entrance(look, name, duration, curve, from) {
  const { get, style } = await movingCard(look, 'no-preference');
  const card = style('card');
  equal([card.animationName, card.animationDuration, card.animationTimingFunction], [name, duration, curve]);
  const [move] = get('card').getAnimations();
  move.currentTime = 0;
  equal([card.transform, card.opacity], [from, '0']);
  move.finish();
  equal([card.transform, card.opacity], ['none', '1']);
}

test('Clay grows into place', () =>
  entrance('clay.light', 'card-grow', '0.25s', 'cubic-bezier(0, 0, 0, 1)', 'matrix(0.85, 0, 0, 0.85, 0, 0)'));

test('Mint moves down into place', () =>
  entrance('supabase.dark', 'card-down', '0.3s', 'cubic-bezier(0.16, 1, 0.3, 1)', 'matrix(1, 0, 0, 1, 0, -10)'));

test('With reduced motion neither look moves', async () => {
  for (const look of ['clay.light', 'supabase.dark']) {
    const { get, style } = await movingCard(look, 'reduce');
    equal([look, get('card').getAnimations().length, style('card').transform, style('card').opacity], [look, 0, 'none', '1']);
  }
});

test('Each look has its title, spacing and row end', async () => {
  const rooms = {
    'clay.light': ['24px 24px 2px', '6px 24px 24px', '0px 24px 24px', 25],
    'supabase.dark': ['12px 20px', '14px 20px 16px', '12px 20px', 21],
  };
  for (const [look, [title, message, answers, end]] of Object.entries(rooms)) {
    const { page, get, style, asks } = await openCards(look);
    asks();
    const row = page.getComputedStyle(get('cancel').parentElement);
    equal([look, style('title').fontWeight, style('title').padding, style('message').padding, row.padding, row.gap],
      [look, '600', title, message, answers, '8px']);
    const spaceAfter = (id) => place(get('card'))[2] - place(get(id))[2];
    equal(spaceAfter('action'), end);
    // The last button wraps onto a line of its own. Both lines end at the same inset.
    for (const id of ['cancel', 'second', 'action']) get(id).textContent = 'A label of thirty-two characters';
    equal([spaceAfter('second'), spaceAfter('action'), place(get('action'))[1] > place(get('second'))[1]], [end, end, true]);
  }
});
