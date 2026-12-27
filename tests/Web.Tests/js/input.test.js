import { test, equal, until, open, click, mouse, press, setClipboard, clipboardText } from './run.js';

// The input box alone: its style sheet and its looks, on a page of their own. Every colour is made up, so a colour that is seen
// here came from the role it is named for.
const roles = { field: 'rgb(1, 1, 1)', input: 'rgb(2, 2, 2)', 'border-control-hover': 'rgb(3, 3, 3)', border: 'rgb(4, 4, 4)', foreground: 'rgb(5, 5, 5)',
  'muted-foreground': 'rgb(6, 6, 6)', 'tertiary-foreground': 'rgb(7, 7, 7)', 'border-destructive': 'rgb(8, 8, 8)', 'destructive-600': 'rgb(9, 9, 9)',
  ring: 'rgb(10, 10, 10)', muted: 'rgb(11, 11, 11)' };
const clear = 'rgba(0, 0, 0, 0)';
const looks = ['clay.light', 'clay.dark', 'supabase.light', 'supabase.dark'];

async function openInputs(look = 'clay.light') {
  const page = await open('/tests/input.html');
  const root = page.document.documentElement;
  root.dataset.theme = look;
  for (const [role, colour] of Object.entries(roles)) root.style.setProperty('--color-' + role, colour);
  await mouse('mouseMoved', 1, 1);
  const get = (id) => page.document.getElementById(id);
  const box = (id) => get(id).parentElement;
  const style = (element, layer) => page.getComputedStyle(element, layer);
  const over = (id) => { const at = box(id).getBoundingClientRect(); return mouse('mouseMoved', at.x + 3, at.y + 3); };
  // What a page does for a value the product refuses: the message and the mark together, and both away again.
  const wrong = (id, reason) => {
    get(id + '-wrong').innerHTML = reason && '<svg viewBox="0 0 24 24" stroke="currentColor"></svg>';
    get(id + '-wrong').append(reason);
    if (reason) get(id).setAttribute('aria-invalid', 'true');
    else get(id).removeAttribute('aria-invalid');
  };
  // What the browser makes of one of Windows' own colours.
  const system = (name) => {
    const probe = page.document.createElement('i');
    probe.style.color = name;
    page.document.body.append(probe);
    const seen = style(probe).color;
    probe.remove();
    return seen;
  };
  return { page, get, box, style, over, wrong, system };
}

// Where the text of an input ends or starts, from a caret put there: the place of the text itself is nowhere in the page.
// An empty copy with the same style is measured, so what is read is the browser's own layout.
function textWidth(page, input) {
  const copy = page.document.createElement('span');
  const style = page.getComputedStyle(input);
  copy.style.cssText = `position: absolute; white-space: pre; font: ${style.font}; font-variant-numeric: ${style.fontVariantNumeric}`;
  copy.textContent = input.value;
  page.document.body.append(copy);
  const width = copy.getBoundingClientRect().width;
  copy.remove();
  return width;
}

test('The box has its size, ground and words', async () => {
  const { get, box, style } = await openInputs();
  const seen = style(box('text'));
  equal([box('text').offsetHeight, seen.paddingLeft, seen.paddingRight, seen.borderTopWidth, seen.fontSize], [30, '8px', '8px', '1px', '13px']);
  equal([seen.backgroundColor, seen.borderTopColor, style(get('text')).color], [roles.field, roles.input, roles.foreground]);
  equal([style(get('text'), '::placeholder').color, style(get('text'), '::placeholder').opacity], [roles['tertiary-foreground'], '1']);
  equal(style(box('number').lastElementChild).color, roles['muted-foreground']);
  box('text').style.setProperty('--input-height', '28px');
  equal(box('text').offsetHeight, 28);
});

test('The corner and the edge follow the look', async () => {
  const seen = [];
  for (const look of looks) {
    const { box, style } = await openInputs(look);
    seen.push([style(box('text')).borderTopLeftRadius, style(box('text')).borderTopColor]);
  }
  const dark = roles['border-control-hover'];
  equal(seen, [['8px', roles.input], ['8px', dark], ['6px', roles.input], ['6px', dark]]);
});

test('A number stays as it is typed', async () => {
  const { get, box } = await openInputs();
  await click(get('number'));
  for (const key of '512,343.80') await press(key);
  equal(get('number').value, '512,343.80');
  const at = box('number').getBoundingClientRect();
  let turned = 0;
  box('number').addEventListener('wheel', () => { turned += 1; });
  await mouse('mouseWheel', at.x + 40, at.y + 15, { deltaX: 0, deltaY: 100 });
  await until(() => turned === 1);
  equal(get('number').value, '512,343.80');
});

test('Numbers of a column end at one place', async () => {
  const { page, get, box, style } = await openInputs();
  equal([style(get('number')).textAlign, style(get('number')).fontVariantNumeric], ['right', 'tabular-nums']);
  get('number').value = '1111';
  const ones = textWidth(page, get('number'));
  get('number').value = '8888';
  equal(textWidth(page, get('number')), ones);
  // With a unit, with a unit of another width, and with none.
  const ends = () => ['number', 'off', 'bare'].map((id) => box(id).getBoundingClientRect().right - get(id).getBoundingClientRect().right);
  if (new Set(ends()).size === 1) throw new Error('The units are of one width by themselves: the next check would prove nothing.');
  page.document.body.style.setProperty('--input-unit-width', '24px');
  equal(ends(), [39, 39, 39]);
});

test('The unit is no part of the value', async () => {
  const { page, get, box, style } = await openInputs();
  get('number').value = '1200';
  const unit = box('number').lastElementChild;
  await click(unit);
  equal(page.document.activeElement.id, 'number');
  await press('Ctrl+a');
  equal([get('number').value, page.getSelection().toString(), style(unit).userSelect], ['1200', '1200', 'none']);
  // Both labels name the input, in this order: "Easting mm".
  equal([...get('number').labels].map((label) => label.textContent), ['Easting', 'mm']);
});

test('A text starts at the side of its own direction', async () => {
  const { page, get, style } = await openInputs();
  const side = (value) => {
    get('text').value = value;
    return [style(get('text')).direction, style(get('text')).textAlign];
  };
  equal([side('P1'), side('شركة')], [['ltr', 'start'], ['rtl', 'start']]);
  // The caret goes where a press at the far left lands: before the P, and after the last Arabic letter.
  const caret = async (value) => {
    get('text').value = value;
    page.document.activeElement.blur();
    const at = get('text').getBoundingClientRect();
    for (const type of ['mousePressed', 'mouseReleased']) await mouse(type, at.x + 1, at.y + 8, { button: 'left', clickCount: 1 });
    return get('text').selectionStart;
  };
  equal([await caret('P1'), await caret('شركة')], [0, 4]);
});

test('The pointer and the focus light the edge', async () => {
  const { page, get, box, style, over } = await openInputs();
  const lit = roles['border-control-hover'];
  await over('text');
  equal([style(box('text')).borderTopColor, style(box('text')).outlineStyle], [lit, 'none']);
  await mouse('mouseMoved', 1, 1);
  get('text').focus();
  const seen = style(box('text'));
  equal([seen.borderTopColor, seen.outlineColor, seen.outlineStyle, seen.outlineWidth, seen.outlineOffset], [lit, roles.ring, 'solid', '1px', '2px']);
  equal(style(get('text')).outlineStyle, 'none');
  page.document.body.style.setProperty('--input-ring', '0px');
  equal(style(box('text')).outlineWidth, '0px');
});

test('The quiet kind is a ground with no edge', async () => {
  const { get, box, style, over } = await openInputs();
  const seen = () => [style(box('search')).backgroundColor, style(box('search')).borderTopColor];
  equal([...seen(), style(get('search'), '::placeholder').color, box('search').offsetHeight], [roles.muted, clear, roles['muted-foreground'], 30]);
  await over('search');
  equal(seen(), [roles.muted, roles['border-control-hover']]);
  await mouse('mouseMoved', 1, 1);
  get('search').focus();
  equal([...seen(), style(box('search')).outlineStyle], [roles.muted, roles['border-control-hover'], 'solid']);
  get('search').setAttribute('aria-invalid', 'true');
  equal(seen(), [roles.muted, roles['border-destructive']]);
  get('search').removeAttribute('aria-invalid');
  get('search').readOnly = true;
  equal(seen(), [clear, roles.border]);
  get('search').setAttribute('aria-disabled', 'true');
  equal([...seen(), style(get('search'), '::placeholder').color], [roles.muted, clear, roles['tertiary-foreground']]);
});

test('In Mint the quiet kind has a thin edge', async () => {
  const seen = [];
  for (const look of looks) {
    const { get, box, style, over } = await openInputs(look);
    const edges = [style(box('search')).borderTopColor];
    await over('search');
    edges.push(style(box('search')).borderTopColor);
    get('search').readOnly = true;
    get('search').setAttribute('aria-disabled', 'true');
    seen.push([...edges, style(box('search')).borderTopColor]);
  }
  const lit = roles['border-control-hover'], clay = [clear, lit, clear], mint = [roles.border, lit, roles.border];
  equal(seen, [clay, clay, mint, mint]);
});

test('A wrong value has its edge and its message', async () => {
  const edges = [];
  for (const look of looks) {
    const { get, box, style, over, wrong } = await openInputs(look);
    const message = get('number-wrong');
    equal(style(message).display, 'none');
    wrong('number', 'Type a number.');
    await over('number');
    edges.push(style(box('number')).borderTopColor);
    get('number').focus();
    equal(style(box('number')).borderTopColor, edges.at(-1));
    equal([style(message).color, message.offsetHeight, get('number').getAttribute('aria-describedby')], [roles['destructive-600'], 16, message.id]);
    const sign = message.firstElementChild;
    equal([sign.getBoundingClientRect().width, sign.getBoundingClientRect().height, style(sign).stroke], [16, 16, roles['destructive-600']]);
    if (message.getBoundingClientRect().top < box('number').getBoundingClientRect().bottom) throw new Error('The message is not under the box.');
    wrong('number', '');
    equal([style(message).display, style(box('number')).borderTopColor], ['none', roles['border-control-hover']]);
  }
  const clay = roles['border-destructive'], mint = roles['destructive-600'];
  equal(edges, [clay, clay, mint, mint]);
});

test('A box to be read has no plate, and is copied', async () => {
  const { get, box, style, over } = await openInputs();
  await over('read');
  equal([style(box('read')).backgroundColor, style(box('read')).borderTopColor, style(get('read')).color], [clear, roles.border, roles.foreground]);
  await setClipboard({ 'text/plain': 'old' });
  get('read').focus();
  for (const key of ['5', 'Ctrl+a', 'Ctrl+c']) await press(key);
  equal([get('read').value, await clipboardText()], ['512,343.80', '512,343.80']);
});

test('A box that is off is reached, and stays', async () => {
  const { page, get, box, style, over } = await openInputs();
  await over('off');
  const seen = style(box('off'));
  equal([seen.backgroundColor, seen.borderTopColor, style(get('off')).color], [roles.field, roles.input, roles['tertiary-foreground']]);
  equal(style(box('off').lastElementChild).color, roles['tertiary-foreground']);
  get('read').focus();
  await press('Tab');
  equal(page.document.activeElement.id, 'off');
  for (const key of ['7', 'Delete', 'Backspace']) await press(key);
  equal([get('off').value, get('off').ariaDescription, style(box('off')).outlineStyle], ['25', 'Choose a type first.', 'solid']);
});

test('Every look rings the focus and bares what is read', async () => {
  for (const look of [...looks, 'contrast']) {
    const { get, box, style } = await openInputs(look);
    for (const id of ['text', 'search', 'read', 'off']) {
      get(id).focus();
      equal([look, id, style(box(id)).outlineStyle, style(box(id)).outlineColor, style(box(id)).outlineWidth], [look, id, 'solid', roles.ring, '1px']);
    }
    equal([look, ...['text', 'search', 'read', 'off'].map((id) => style(box(id)).backgroundColor)], [look, roles.field, roles.muted, clear, roles.field]);
    equal([look, style(box('read')).borderTopColor, style(get('read')).color, style(get('text')).color], [look, roles.border, roles.foreground, roles.foreground]);
  }
});

test('A contrast theme has Windows its own colours', async () => {
  const { get, box, style, over, wrong, system } = await openInputs('contrast');
  const words = system('CanvasText'), gray = system('GrayText');
  equal([style(box('number')).borderTopColor, style(box('search')).borderTopColor], [words, words]);
  await over('number');
  equal([style(box('number')).borderTopColor, style(box('number')).boxShadow.includes('1px')], [words, false]);
  const left = get('number').getBoundingClientRect().left;
  wrong('number', 'Type a number.');
  equal([style(box('number')).borderTopColor, style(box('number')).boxShadow], [words, `${words} 0px 0px 0px 1px inset`]);
  equal(get('number').getBoundingClientRect().left, left);
  equal([style(box('off')).borderTopColor, style(get('off')).color, style(get('off'), '::placeholder').color], [gray, gray, gray]);
});

test('A long text is cut, and can be found', async () => {
  const { get, style } = await openInputs();
  const cut = () => get('text').scrollWidth > get('text').clientWidth;
  get('text').value = 'P1';
  equal([cut(), style(get('text')).textOverflow], [false, 'ellipsis']);
  get('text').value = 'A name that is much longer than the box it stands in';
  equal(cut(), true);
  get('text').focus();
  await press('End');
  if (get('text').scrollLeft === 0) throw new Error('The end of the text is not brought into view.');
});
