import { expectFailures } from './page.js';
import { box, drag, resize, say, sees, SHEET, shown, wheel } from './drawing.js';
import { browser, equal, mouse, press, test, until } from './run.js';

const theme = values => ({ t: 'theme', v: 1, id: 'one', dark: true, contrast: false, values });
const words = page => page.document.getElementById('words').textContent;

test('A drawing opens fitted by its width', async () => sees(await shown(), 2, -8, -58));

test('A drawing opens fitted by its height', async () => sees(await shown(SHEET, 832, 232), 1, -216, -16));

test('A small drawing is fitted at 20 px a millimetre', async () => {
  sees(await shown('<svg xmlns="http://www.w3.org/2000/svg" viewBox="5 5 10 10"/>'), 20, 10 - 20.8, 10 - 15.8);
});

test('A notch zooms by 1.2 about the pointer', async () => {
  const page = await shown();
  await wheel(page, 1, 216, 316);     // over the millimetre (100, 100)
  sees(page, 2.4, 100 - 216 / 2.4, 100 - 316 / 2.4);
  equal(page.turned, [true]);
});

test('A notch is 1.2 with Ctrl, and at any line setting', async () => {
  const page = await shown();
  await wheel(page, 1, 416, 316, { modifiers: 2 });
  sees(page, 2.4, 200 - 416 / 2.4, 100 - 316 / 2.4);
  await wheel(page, 1, 416, 316, { deltaY: -20 });    // still one notch in wheelDeltaY
  sees(page, 2.88, 200 - 416 / 2.88, 100 - 316 / 2.88);
});

test('Zooming in stops at 20 px a millimetre', async () => {
  const page = await shown();
  await wheel(page, 13, 216, 316);    // 1.2 times itself 13 times is 10.7: past the ten times that are left
  sees(page, 20, 100 - 216 / 20, 100 - 316 / 20);
  await wheel(page, 1, 0, 0);
  sees(page, 20, 100 - 216 / 20, 100 - 316 / 20);
});

test('Zooming out stops at the fit, centred', async () => {
  const page = await shown(SHEET, 732, 632);    // 1.75 px a millimetre: 1.75 * 1.2 / 1.2 is a little over 1.75
  await wheel(page, 1, 0, 0);
  await wheel(page, -1, 700, 600);
  sees(page, 1.75, 200 - 366 / 1.75, 100 - 316 / 1.75);
  await wheel(page, 1, 0, 0);
  await wheel(page, -2, 700, 600);
  sees(page, 1.75, 200 - 366 / 1.75, 100 - 316 / 1.75);
});

test('Two fingers zoom by as much as they spread', async () => {
  const page = await shown();
  await browser('Input.synthesizePinchGesture', { x: 416, y: 316, scaleFactor: 1.5, gestureSourceType: 'mouse' });
  await until(() => box(page).firstElementChild.getScreenCTM().a > 2.99);
  sees(page, 3, 200 - 416 / 3, 100 - 316 / 3);
});

test('Dragging pans, also outside the page', async () => {
  const page = await shown();
  await drag([[400, 300], [410, 305], [440, 280]]);
  sees(page, 2, -28, -48);
  await drag([[400, 300], [900, 300]]);
  sees(page, 2, -278, -48);
  await mouse('mouseMoved', 500, 300);
  sees(page, 2, -278, -48);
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
  await mouse('mousePressed', 400, 300, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseMoved', 450, 300);      // let go where the page did not hear it
  await mouse('mouseMoved', 460, 300, { button: 'left', buttons: 1 });
  sees(page, 2, -8, -58);
  for (let press = 0; press < 2; press++) {   // a double click with no move between its presses, then a drag
    await mouse('mouseReleased', 460, 300, { button: 'left', clickCount: 1 });
    await mouse('mousePressed', 460, 300, { button: 'left', buttons: 1, clickCount: 1 });
  }
  await mouse('mouseMoved', 470, 300, { button: 'left', buttons: 1 });
  sees(page, 2, -13, -58);
});

test('Tab reaches the drawing, and its caption names it', async () => {
  const page = await shown(), drawing = box(page), ring = () => page.getComputedStyle(drawing, '::after').borderTop;
  page.say(theme({ '--drawing-focus': 'rgb(1, 2, 3)', '--drawing-paper': 'rgb(4, 5, 6)' }));
  equal([drawing.getAttribute('role'), drawing.getAttribute('aria-label'), ring()], ['img', 'P1', '0px none rgb(0, 0, 0)']);
  await press('Tab');
  equal([page.document.activeElement === drawing, ring()], [true, '2px solid rgb(1, 2, 3)']);
  const { position, inset, boxShadow } = page.getComputedStyle(drawing, '::after');
  equal([position, inset, boxShadow, page.getComputedStyle(drawing).outlineStyle], ['absolute', '0px', 'rgb(4, 5, 6) 0px 0px 0px 2px inset', 'none']);
});

test('Plus and minus zoom about the centre, Home fits', async () => {
  const page = await shown();
  box(page).focus();
  for (const [key, scale] of [['+', 2.4], ['=', 2.88], ['-', 2.4], ['Home', 2]]) {
    await press(key);
    sees(page, scale, 200 - 416 / scale, 100 - 316 / scale);
  }
});

test('Ctrl and an arrow pans by 48 px, and Home centres', async () => {
  const page = await shown();
  box(page).focus();
  for (const [key, left, top] of [['Ctrl+ArrowRight', 16, -58], ['Ctrl+ArrowLeft', -8, -58], ['Ctrl+ArrowDown', -8, -34], ['Ctrl+ArrowUp', -8, -58], ['Ctrl+ArrowUp', -8, -82], ['Home', -8, -58]]) {
    await press(key);
    sees(page, 2, left, top);
  }
});

test('Other keys are left to the page', async () => {
  const page = await shown(), kept = [];
  page.addEventListener('keydown', e => kept.push(e.defaultPrevented));
  box(page).focus();
  for (const key of ['Home', 'ArrowRight', 'Ctrl++', 'Alt+Home', 'Alt+-']) await press(key);
  for (const type of ['rawKeyDown', 'keyUp']) await browser('Input.dispatchKeyEvent', { type, key: '-', modifiers: 4 });    // 4 is the Windows key
  equal(kept, [true, false, false, false, false, false]);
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
  await resize(page, 1632, 732);    // its fit is 3.5 px a millimetre now, past the zoom
  sees(page, 3.5, 200 - 816 / 3.5, 100 - 366 / 3.5);
});

test('The same caption keeps the place, another fits', async () => {
  const page = await shown();
  await wheel(page, 1, 216, 316);
  say(page, 'P1', SHEET.replace('0.5', '0.25'));
  sees(page, 2.4, 100 - 216 / 2.4, 100 - 316 / 2.4);
  say(page, 'P2', SHEET);
  sees(page, 2, -8, -58);
  equal([box(page).children.length, box(page).getAttribute('aria-label')], [1, 'P2']);
});

test('Words stand in its place, and its zoom is kept', async () => {
  const page = await shown();
  await wheel(page, 1, 216, 316);
  page.say({ t: 'words', v: 1, text: 'No sheet yet.' });
  equal([box(page).checkVisibility(), words(page)], [false, 'No sheet yet.']);
  say(page, 'P1', SHEET);
  equal([box(page).checkVisibility(), words(page)], [true, '']);
  sees(page, 2.4, 100 - 216 / 2.4, 100 - 316 / 2.4);
});

test('The drawing takes its colours from the window', async () => {
  const page = await shown(SHEET.replace('</svg>', '<text x="0" y="9" font-size="5">AV</text></svg>')), css = shape => page.getComputedStyle(shape);
  page.say(theme({ '--drawing-paper': 'rgb(1, 2, 3)', '--drawing-ink': 'rgb(4, 5, 6)' }));
  equal([css(box(page)).backgroundColor, css(box(page).querySelector('path')).stroke], ['rgb(1, 2, 3)', 'rgb(4, 5, 6)']);
  const text = css(box(page).querySelector('text'));
  equal([text.userSelect, text.fontKerning], ['none', 'none']);
});

const holding = part => SHEET.replace('</svg>', part + '</svg>');

test('What is not a drawing is refused, the next shows', async () => {
  for (const [svg, says] of [
    ['<p>No</p>', 'The drawing is not an <svg>.'],
    ['<svg viewBox="0 0 1 1"/>', 'The drawing is not an <svg>.'],
    ['<svg xmlns="http://www.w3.org/2000/svg"><g></svg>', 'The drawing is not an <svg>.'],
    [holding('<script>parent.ran = 1</script>'), 'A drawing may not hold <script>.'],
    [holding('<image href="none.png" onerror="parent.ran = 1"/>'), 'A drawing may not hold <image>.'],
    [holding('<path onclick="parent.ran = 1"/>'), 'A drawing may not hold onclick.'],
    [holding('<path ONCLICK="parent.ran = 1"/>'), 'A drawing may not hold ONCLICK.'],
    [SHEET.replace('<svg', '<svg onload="parent.ran = 1"'), 'A drawing may not hold onload.'],
  ]) {
    const page = await shown();
  expectFailures(page);
    await wheel(page, 1, 216, 316);
    say(page, 'P1', svg);
    equal([box(page).children.length, page.sent.slice(1).map(message => [message.t, message.text])], [0, [['failed', 'Uncaught Error: ' + says]]]);
    say(page, 'P1', SHEET);
    sees(page, 2, -8, -58);
  }
  equal(globalThis.ran === undefined, true);
});
