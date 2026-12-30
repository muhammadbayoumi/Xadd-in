import { test, equal, click, press } from './run.js';
import { openPage } from './page.js';
import { tableOf } from './tables.js';

test('Table sketch folds and leaves the editor intact', async () => {
  const page = await openPage(480, 600);
  const find = selector => page.document.querySelector(selector);
  const table = tableOf(60);
  page.say(table);
  const sketch = { caption: 'Overview', says: 'Rows in the tables below',
    svg: '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 480 100"><path data-entity="part" d="M10 10h120v50H10Z"/></svg>',
    links: [{ entity: 'part', table: 'made', row: 2, column: 'C0' }] };
  const show = value => page.say({ t: 'sketch', v: 1, sketch: value });
  show(sketch);
  const fold = () => find('.tables button[aria-expanded]');
  equal(fold()?.textContent, 'Overview');
  const image = () => find('.tables svg[role="img"]');
  equal(image().getAttribute('aria-label'), sketch.says);
  equal(image().querySelectorAll('[tabindex], [style]').length, 0);
  equal(image().getBoundingClientRect().width <= 480, true);
  await click(find('[data-entity="part"]'));
  equal(find('[data-cursor]').closest('tr')?.dataset.row, '2');
  const grid = find('[role="grid"]');
  await press('7');
  await press('8');
  await press('ArrowLeft');
  const input = page.document.activeElement;
  grid.parentElement.scrollTop = 40;
  show(null);
  equal(fold(), null);
  show(sketch);
  equal(grid === find('[role="grid"]'), true);
  equal(grid.parentElement.scrollTop, 40);
  equal([page.document.activeElement === input, input.value, input.selectionStart], [true, '78', 1]);
  await press('Escape');
  await click(fold());
  equal(image(), null);
  page.say({ t: 'words', v: 1, text: 'Elsewhere' });
  page.say({ ...table, page: 'another' });
  show({ ...sketch, caption: 'Another' });
  equal([fold().textContent, fold().getAttribute('aria-expanded'), image()], ['Another', 'false', null]);
});
