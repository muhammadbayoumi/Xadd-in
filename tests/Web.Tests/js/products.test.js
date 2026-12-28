import { click, equal, test, until } from './run.js';
import { openPage } from './page.js';
import { steps } from './products.data.js';

async function open() {
  const page = await openPage(1100, 640);
  const show = name => steps[name].forEach(page.say);
  const all = selector => [...page.document.querySelectorAll(selector)];
  const tables = () => all('.tables table');
  const press = async () => {
    page.sent.length = 0;
    await click(tables().at(-1).querySelector('tr[data-row="1"] [data-at="0"]'));
    await until(() => page.sent.some(message => message.t === 'select'));
    return page.sent.find(message => message.t === 'select');
  };
  show('ducts');
  return { show, all, tables, press };
}

test('Each product shows its own', async () => {
  const { all, tables, show } = await open();
  function check(title, tabs, heads, shapes) {
    equal(all('.top-title')[0].innerText.replace(/\s+/g, ' '), title);
    equal(all('[role=tab]').map(tab => tab.textContent), tabs);
    equal(tables().map(table => table.querySelector('th').textContent), heads);
    equal(all('.drawing [data-entity]').filter(shape => shape.checkVisibility()).map(shape => shape.dataset.entity), shapes);
  }
  const ducts = () => check('Level 3 ducts / Ducts', ['Drawing', 'Issues'], ['Mark', 'Size'],
    ['row:ducts/D-01', 'row:ducts/D-01', 'row:ducts/D-02', 'row:ducts/D-02']);
  ducts();
  show('pumps');
  check('West station / Pumps', ['Layout', 'Faults'], ['Pump'], ['row:sizes/P-1', 'row:sizes/P-2', 'row:sizes/P-3']);
  show('checked');
  equal(all('.tables [data-sign]').map(sign => sign.closest('td').dataset.tip), ['Error: Pump P-2 has no flow.']);
  show('ducts');
  ducts();
});

test('A press names its own project', async () => {
  const { press, show } = await open();
  equal((await press()).page, '9:project-1ducts');
  show('pumps');
  equal(await press(), { t: 'select', v: 1, page: '9:project-2pumps', table: 'sizes', row: 1, column: 'Pump', here: false });
});

test('The two elements called station fold separately', async () => {
  const { all } = await open();
  const projects = all('[data-project] > .nav-fold .nav-row');
  equal(projects.map(row => row.querySelector('svg path').getAttribute('d').split(' ')[0]), ['m16.02', 'm12', 'm16.02']);
  await click(projects[1]);
  const rows = () => all('[data-project="project-2"] .nav-row .fade').map(row => row.textContent);
  equal(rows(), ['West station', 'Pumping station', 'Pumps', 'Lists', 'Pumps by flow', 'Sheet']);
  await click(all('[data-project="project-2"] .nav-row')[1]);
  equal(rows(), ['West station', 'Pumping station', 'Lists', 'Pumps by flow', 'Sheet']);
});

test('The choice stands above Fittings alone', async () => {
  const { show, all, tables } = await open();
  show('pumps');
  show('fittings');
  const choice = all('.page [role=radiogroup]')[0];
  equal(choice.querySelector('[aria-checked=true]').textContent, 'D-01');
  equal(choice.getBoundingClientRect().bottom <= tables()[0].getBoundingClientRect().top, true);
  show('pumps');
  equal(all('.page [role=radiogroup]').length, 0);
});

test('The other project has fresh tables and cursors', async () => {
  const { show, all, tables } = await open();
  const first = tables();
  const rows = () => all('.tables [data-cursor]').map(cell => cell.parentElement.dataset.row);
  await click(first[1].querySelector('tr[data-row="2"] [data-at="0"]'));
  equal(rows(), ['1', '2']);
  const cursors = all('.tables [data-cursor]').map(cell => cell.id);
  show('other');
  equal(tables().map(table => first.includes(table)), [false, false]);
  equal(rows(), ['1', '1']);
  equal(all('.tables [data-cursor]').some(cell => cursors.includes(cell.id)), false);
});
