import { say as draw } from './drawing.js';
import { browser, test, equal, until } from './run.js';
import { openPage, expectFailures } from './page.js';

// The built page, as a test sees it: every call that gives a promise is awaited, the last line's too. Colours come back from
// getComputedStyle as rgb(1, 2, 3), and "the root" is the page's documentElement.

test('The page says it is ready once, with the protocol', async () => {
  const page = await openPage();
  equal(page.sent, [{ t: 'ready', v: 1, protocol: 1 }]);
  equal(page.document.querySelector('#words').textContent, '');
});

test('A theme sets its values as variables', async () => {
  const page = await openPage();
  page.say({ t: 'theme', v: 1, id: 'one', dark: true, contrast: false, values: { '--color-background': 'rgb(1, 2, 3)', '--color-foreground': 'rgb(4, 5, 6)' } });
  const root = page.getComputedStyle(page.document.documentElement);
  equal([root.backgroundColor, root.color, root.colorScheme], ['rgb(1, 2, 3)', 'rgb(4, 5, 6)', 'dark']);
  equal(page.document.documentElement.dataset.theme, 'one');
});

test('A second theme leaves nothing of the first', async () => {
  const page = await openPage();
  page.say({ t: 'theme', v: 1, id: 'one', dark: true, contrast: false, values: { '--color-background': 'rgb(1, 2, 3)', '--old': '1' } });
  page.say({ t: 'theme', v: 1, id: 'two', dark: false, contrast: false, values: { '--color-background': 'rgb(4, 5, 6)' } });
  const root = page.getComputedStyle(page.document.documentElement);
  equal([root.backgroundColor, root.colorScheme, page.document.documentElement.dataset.theme], ['rgb(4, 5, 6)', 'light', 'two']);
  equal(page.document.documentElement.style.getPropertyValue('--old'), '');
});

test('High contrast does not recolour the page', async () => {
  const page = await openPage();
  equal(page.getComputedStyle(page.document.documentElement).forcedColorAdjust, 'none');
});

test('Words are shown as text, in the middle', async () => {
  const page = await openPage(800, 600);
  page.say({ t: 'words', v: 1, text: 'No <b>sheet</b> yet.' });
  const words = page.document.getElementById('words');
  equal([words.textContent, words.children.length, words.getAttribute('role')], ['No <b>sheet</b> yet.', 0, 'status']);
  const range = page.document.createRange();
  range.selectNodeContents(words);
  const place = range.getBoundingClientRect();
  equal([Math.round(place.x + place.width / 2), Math.round(place.y + place.height / 2)], [400, 300]);
  // One line fills the paragraph, so it is in the middle even when the text is not centred. Words that wrap show it: the
  // middle of each line.
  page.say({ t: 'words', v: 1, text: 'No sheet yet. Choose a type in the workbook. '.repeat(4) });
  const lines = [...range.getClientRects()].map((line) => line.x + line.width / 2);
  if (lines.length < 2 || lines.some((middle) => Math.abs(middle - 400) > 1)) throw new Error(`Got: ${lines}`);
  page.say({ t: 'words', v: 1, text: '' });
  equal(words.textContent, '');
});

test('An unknown message is reported and changes nothing', async () => {
  const page = await openPage();
  page.say({ t: 'other', v: 1 });
  equal(page.sent, [
    { t: 'ready', v: 1, protocol: 1 },
    { t: 'failed', v: 1, text: "The page knows no message named 'other'.", at: 'host.ts' },
  ]);
});

test('A failure is reported with its place', async () => {
  const page = await openPage();
  expectFailures(page);
  page.say({ t: 'theme', v: 1 });
  equal(page.sent.length, 2);
  const failed = page.sent[1];
  equal(failed.t, 'failed');
  if (!failed.text.startsWith('Uncaught TypeError: ')) throw new Error(`Got: ${failed.text}`);
  if (!/^https:.*\/main\.js:\d+:\d+$/.test(failed.at)) throw new Error(`Got: ${failed.at}`);
});

test('A failure of React is told, the next words show', async () => {
  const page = await openPage();
  expectFailures(page);
  page.say({ t: 'words', v: 1, text: { a: 1 } });
  equal([page.sent.length, page.sent[1]?.t], [2, 'failed']);
  if (!page.sent[1].text.includes('React error #31')) throw new Error(`Got: ${page.sent[1].text}`);
  page.say({ t: 'words', v: 1, text: 'Again' });
  equal(page.document.getElementById('words').textContent, 'Again');
});

test('A refused promise is reported', async () => {
  const page = await openPage();
  expectFailures(page);
  page.Promise.reject(new page.Error('Later'));
  await until(() => page.sent.length === 2);
  equal(page.sent[1], { t: 'failed', v: 1, text: 'Later', at: '' });
  page.Promise.reject('Only text');
  await until(() => page.sent.length === 3);
  equal(page.sent[2], { t: 'failed', v: 1, text: 'Only text', at: '' });
});

test('The policy is in force', async () => {
  const page = await openPage();
  const refused = [];
  page.document.addEventListener('securitypolicyviolation', (event) => refused.push(event.effectiveDirective));
  const script = page.document.createElement('script');
  script.textContent = 'window.ran = true;';
  page.document.head.appendChild(script);
  await page.fetch('/tests/run.html').catch(() => {});
  await until(() => refused.length === 2);
  equal([page.ran, refused], [undefined, ['script-src-elem', 'connect-src']]);
});

// These failures happen before openPage can give us the window for expectFailures.
const failsFirst = (source) => browser('Page.addScriptToEvaluateOnNewDocument', { source: `window.addEventListener('error', (event) => event.preventDefault()); ${source}` });

test('A module that fails while it loads is told', async () => {
  await failsFirst("Symbol.for = () => { throw new Error('Too old.'); };");
  const page = await openPage();
  equal(page.sent.map(({ t, text }) => [t, text]), [['failed', 'Uncaught Error: Too old.']]);
});

test('A start that fails is told', async () => {
  await failsFirst('document.getElementById = () => null;');
  const page = await openPage();
  equal(page.sent.map(({ t, text }) => [t, text]), [['failed', 'Uncaught Error: The document has no element to draw the page in.']]);
});

test('A word longer than the page is wrapped', async () => {
  const page = await openPage(600, 400);
  page.say({ t: 'words', v: 1, text: 'P'.repeat(80) });
  const { left, right } = page.document.getElementById('words').getBoundingClientRect();
  equal(left >= 16 && right <= 584, true);
});

test('A failed body draws again, and the theme goes on', async () => {
  const page = await openPage();
  expectFailures(page);
  page.say({ t: 'words', v: 1, text: { a: 1 } });
  equal([page.sent.filter((each) => each.t === 'failed').length, page.document.querySelector('#words')], [1, null]);
  page.say({ t: 'theme', v: 1, id: 'one', dark: false, contrast: false, values: { '--color-background': 'rgb(1, 2, 3)' } });
  equal(page.getComputedStyle(page.document.documentElement).backgroundColor, 'rgb(1, 2, 3)');
  draw(page, 'One', '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10"></svg>');
  equal([page.document.querySelector('.drawing') !== null, page.document.querySelector('#words').textContent], [true, '']);
});

test('Half a character reaches the window whole', async () => {
  const page = await openPage();
  expectFailures(page);
  page.Promise.reject(new page.Error('a\ud83d\nb'));
  await until(() => page.sent.length > 1);
  equal(page.sent.at(-1).text, 'a\ufffd\nb');
});

test('No parts clears the drawing', async () => {
  const page = await openPage();
  draw(page, 'Plan', '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10"></svg>');
  equal(page.document.querySelectorAll('.pane .drawing svg').length, 1);
  page.say({ t: 'drawing', v: 1, parts: [] });
  equal(page.document.querySelector('.drawing'), null);
});
