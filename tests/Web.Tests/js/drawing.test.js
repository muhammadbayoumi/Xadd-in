import { browser, equal, mouse, press, test, until } from './run.js';
import { expectFailures } from './page.js';
import { box, drag, resize, say, sees, SHEET, shown, wheel } from './drawing.js';

const centred = (page, scale) => sees(page, scale, 200 - 416 / scale, 100 - 316 / scale);
const zoomed = (page, scale) => sees(page, scale, 100 - 216 / scale, 100 - 316 / scale);
const theme = (page, values) => page.say({ t: 'theme', v: 1, id: 'one', dark: false, contrast: false, values });
const insert = (content) => SHEET.replace('</svg>', content + '</svg>');

test('A drawing opens fitted by its width', async () => {
  sees(await shown(), 2, -8, -58);
});

test('A drawing opens fitted by its height', async () => {
  sees(await shown(SHEET, 832, 232), 1, -216, -16);
});

test('A small drawing is fitted at 20 px a millimetre', async () => {
  const page = await shown('<svg xmlns="http://www.w3.org/2000/svg" viewBox="5 5 10 10"/>');
  sees(page, 20, 10 - 20.8, 10 - 15.8);
});

test('A notch zooms by 1.2 about the pointer', async () => {
  const page = await shown();
  await wheel(page, 1, 216, 316);
  zoomed(page, 2.4);
  equal(page.turned, [true]);
});

test('A notch is 1.2 with Ctrl, and at any line setting', async () => {
  const page = await shown();
  await wheel(page, 1, 416, 316, { modifiers: 2 });
  centred(page, 2.4);
  await wheel(page, 1, 416, 316, { deltaY: -20 });
  centred(page, 2.88);
  equal(page.turned, [true, true]);
});

test('Zooming in stops at 20 px a millimetre', async () => {
  const page = await shown();
  await wheel(page, 13, 216, 316);
  zoomed(page, 20);
  await wheel(page, 1, 0, 0);
  zoomed(page, 20);
});

test('Zooming out stops at the fit, centred', async () => {
  const page = await shown(SHEET, 732, 632);
  for (const down of [1, 2]) {
    await wheel(page, 1, 0, 0);
    await wheel(page, -down, 700, 600);
    sees(page, 1.75, 200 - 366 / 1.75, 100 - 316 / 1.75);
  }
});

test('Two fingers zoom by as much as they spread', async () => {
  const page = await shown();
  await browser('Input.synthesizePinchGesture', { x: 416, y: 316, scaleFactor: 1.5, gestureSourceType: 'mouse' });
  await until(() => box(page).querySelector('svg').getScreenCTM().a > 2.99);
  centred(page, 3);
});

test('Dragging pans, also outside the page', async () => {
  const page = await shown();
  await drag([[400, 300], [410, 305], [440, 280]]);
  sees(page, 2, -28, -48);
  await drag([[400, 300], [900, 300]]);
  sees(page, 2, -278, -48);
  await mouse('mouseMoved', 500, 300);
  sees(page, 2, -278, -48);
  // A sideways wheel or swipe zooms nothing, so it does not centre the drawing again.
  await wheel(page, 1, 416, 316, { deltaX: 100, deltaY: 0 });
  sees(page, 2, -278, -48);
  const down = await shown();
  await drag([[400, 300], [400, 340]]);
  sees(down, 2, -8, -78);
  const slow = await shown();
  await drag([[400, 300], [410, 300], [412, 300]]);
  sees(slow, 2, -14, -58);
  const close = await shown();
  await wheel(close, 1, 416, 316);
  await drag([[400, 300], [448, 300]]);
  sees(close, 2.4, 200 - 416 / 2.4 - 20, 100 - 316 / 2.4);
});

test('A press that moves less than 4 px does not pan', async () => {
  const page = await shown();
  await drag([[400, 300], [403, 300]]);
  sees(page, 2, -8, -58);
  await drag([[400, 300], [404, 300]]);
  sees(page, 2, -10, -58);
});

test('Only the left button drags', async () => {
  const page = await shown();
  await drag([[400, 300], [450, 300]], 'right');
  sees(page, 2, -8, -58);
});

test('A drag ends when its button is up', async () => {
  const page = await shown();
  const held = { button: 'left', buttons: 1 };
  await mouse('mousePressed', 400, 300, { ...held, clickCount: 1 });
  await mouse('mouseMoved', 450, 300);
  await mouse('mouseMoved', 460, 300, held);
  sees(page, 2, -8, -58);
  for (const clickCount of [1, 2]) {
    await mouse('mouseReleased', 460, 300, { button: 'left', clickCount });
    await mouse('mousePressed', 460, 300, { ...held, clickCount });
  }
  await mouse('mouseMoved', 470, 300, held);
  await mouse('mouseReleased', 470, 300, { button: 'left', clickCount: 2 });
  sees(page, 2, -13, -58);
  // A finger's press can end so, with no button let go.
  await mouse('mousePressed', 470, 300, { ...held, clickCount: 1 });
  page.dispatchEvent(new page.PointerEvent('pointercancel'));
  await mouse('mouseMoved', 520, 300, held);
  await mouse('mouseReleased', 520, 300, { button: 'left', clickCount: 1 });
  sees(page, 2, -13, -58);
});

test('Tab reaches the drawing, and its caption names it', async () => {
  const page = await shown();
  const element = box(page);
  equal([element.getAttribute('role'), element.getAttribute('aria-label')], ['img', 'P1']);
  theme(page, { '--drawing-focus': 'rgb(1, 2, 3)', '--drawing-paper': 'rgb(4, 5, 6)' });
  const ring = page.getComputedStyle(element, '::after');
  equal(ring.borderTop, '0px none rgb(0, 0, 0)');
  await press('Tab');
  equal(page.document.activeElement === element, true);
  equal(ring.borderTop, '2px solid rgb(1, 2, 3)');
  equal([ring.position, ring.inset, ring.boxShadow], ['absolute', '0px', 'rgb(4, 5, 6) 0px 0px 0px 2px inset']);
  equal(page.getComputedStyle(element).outlineStyle, 'none');
});

test('Plus and minus zoom about the centre, Home fits', async () => {
  const page = await shown();
  await press('Tab');
  for (const [key, scale] of [['+', 2.4], ['=', 2.88], ['-', 2.4], ['Home', 2]]) {
    await press(key);
    centred(page, scale);
  }
});

test('Ctrl and an arrow pans by 48 px, and Home centres', async () => {
  const page = await shown();
  await press('Tab');
  for (const [key, left, top] of [
    ['Ctrl+ArrowRight', 16, -58], ['Ctrl+ArrowLeft', -8, -58], ['Ctrl+ArrowDown', -8, -34],
    ['Ctrl+ArrowUp', -8, -58], ['Ctrl+ArrowUp', -8, -82], ['Home', -8, -58],
  ]) {
    await press(key);
    sees(page, 2, left, top);
  }
});

test('Other keys are left to the page', async () => {
  const page = await shown();
  await press('Tab');
  const stopped = [];
  page.addEventListener('keydown', (event) => stopped.push(event.defaultPrevented));
  for (const key of ['Home', 'ArrowRight', 'Ctrl++', 'Alt+Home', 'Alt+-']) await press(key);
  for (const type of ['rawKeyDown', 'keyUp']) await browser('Input.dispatchKeyEvent', { type, key: '-', modifiers: 4 });
  // Home alone is the drawing's. Ctrl and Alt go down as keys of their own, so they are here too.
  equal(stopped, [true, false, false, false, false, false, false, false, false]);
  sees(page, 2, -8, -58);
});

test('A fitted drawing follows the size of the window', async () => {
  const page = await shown();
  await resize(page, 432, 632);
  sees(page, 1, -16, 100 - 316);
});

test('A zoomed drawing keeps its scale and its middle', async () => {
  const page = await shown();
  await wheel(page, 2, 416, 316);
  await resize(page, 632, 632);
  sees(page, 2.88, 200 - 316 / 2.88, 100 - 316 / 2.88);
  await resize(page, 1632, 732);
  sees(page, 3.5, 200 - 816 / 3.5, 100 - 366 / 3.5);
});

test('The same caption keeps the place, another fits', async () => {
  const page = await shown();
  await wheel(page, 1, 216, 316);
  say(page, 'P1', SHEET.replace('0.5', '1'));
  zoomed(page, 2.4);
  equal(box(page).querySelector('path').getAttribute('stroke-width'), '1');
  say(page, 'P2', SHEET.replace('0.5', '1'));
  sees(page, 2, -8, -58);
  equal([box(page).children.length, box(page).getAttribute('aria-label')], [1, 'P2']);
});

test('Words stand in its place, and its zoom is kept', async () => {
  const page = await shown();
  await wheel(page, 1, 216, 316);
  page.say({ t: 'words', v: 1, text: 'No sheet yet.' });
  const words = page.document.getElementById('words');
  equal([box(page).checkVisibility(), words.textContent], [false, 'No sheet yet.']);
  say(page, 'P1', SHEET);
  equal([box(page).checkVisibility(), words.textContent], [true, '']);
  zoomed(page, 2.4);
});

test('The drawing takes its colours from the window', async () => {
  const page = await shown(insert('<text>Words</text>'));
  theme(page, { '--drawing-paper': 'rgb(1, 2, 3)', '--drawing-ink': 'rgb(4, 5, 6)' });
  equal(page.getComputedStyle(box(page)).backgroundColor, 'rgb(1, 2, 3)');
  equal(page.getComputedStyle(box(page).querySelector('path')).stroke, 'rgb(4, 5, 6)');
  const words = page.getComputedStyle(box(page).querySelector('text'));
  equal([words.userSelect, words.fontKerning, words.fontVariantLigatures], ['none', 'none', 'none']);
});

test('What is not a drawing is refused, the next shows', async () => {
  const invalid = 'The drawing is not an <svg>.';
  for (const [svg, reason] of [
    ['<p>No</p>', invalid], ['<svg viewBox="0 0 1 1"/>', invalid],
    ['<svg xmlns="http://www.w3.org/2000/svg"><g></svg>', invalid],
    [insert('<g><script>parent.ran = 1</script></g>'), 'A drawing may not hold <script>.'],
    [insert('<image href="none.png" onerror="parent.ran = 1"/>'), 'A drawing may not hold <image>.'],
    [insert('<path onclick="parent.ran = 1"/>'), 'A drawing may not hold onclick.'],
    [insert('<path ONCLICK="parent.ran = 1"/>'), 'A drawing may not hold ONCLICK.'],
    [SHEET.replace('<svg', '<svg onload="parent.ran = 1"'), 'A drawing may not hold onload.'],
  ]) {
    const page = await shown();
    expectFailures(page);
    await wheel(page, 1, 216, 316);
    say(page, 'P1', svg);
    equal(box(page).childNodes.length, 0);
    equal(page.sent[0], { t: 'ready', v: 1, protocol: 1 });
    equal(page.sent.length, 2);
    const failed = page.sent[1];
    equal([failed.t, failed.text], ['failed', 'Uncaught Error: ' + reason]);
    const words = page.document.querySelector('.drawing-failed');
    equal([words.textContent, words.role], ["Couldn't show this drawing. The log has the cause.", 'status']);
    equal([words.offsetWidth, words.offsetHeight], [box(page).offsetWidth, box(page).offsetHeight]);
    say(page, 'P1', SHEET);
    equal([words.textContent, words.offsetHeight], ['', 0]);
    sees(page, 2, -8, -58);
  }
  equal(globalThis.ran, undefined);
});
