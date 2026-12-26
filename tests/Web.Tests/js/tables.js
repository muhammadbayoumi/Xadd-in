// Messages of tables for the page's tests, as the window writes them: a cell says only what a reader would not take without it.

// DuctX's Ducts as they open, word for word what the window writes for them.
export const ducts = { t: 'table', v: 1, page: 'ducts', tables: ['ducts', 'sizes'], id: 'ducts', last: 0,
  head: { caption: 'Ducts', add: 'Add duct', newRow: 'New duct', empty: 'No ducts yet.', numbered: false, columns: [
    { name: 'Mark', title: 'Mark', side: 'left', kind: 'typed' },
    { name: 'Size', title: 'Size', side: 'left', kind: 'typed', list: ['A', 'B'] },
    { name: 'Length', title: 'Length (mm)', side: 'right', kind: 'typed' },
    { name: 'Volume', title: 'Volume (m\u00b3)', side: 'right', kind: 'derived', says: "The size's area by the length." }] },
  rows: [{ id: 1, texts: ['D-01', 'A', '4200', '0.756'] }, { id: 2, texts: ['D-02', '', '3100', ''] }] };

export const sizes = { t: 'table', v: 1, page: 'ducts', tables: ['ducts', 'sizes'], id: 'sizes', last: 0,
  head: { caption: 'Duct sizes', add: 'Add size', newRow: 'New size', empty: 'No sizes yet.', numbered: false, columns: [
    { name: 'Size', title: 'Size', side: 'left', kind: 'typed' }, { name: 'Width', title: 'Width (mm)', side: 'right', kind: 'typed' }] },
  rows: [] };

// A table of its own page: `count` rows of `columns` columns, the first a name and the others numbers. more(row, at) gives what a
// cell says besides its text.
export function tableOf(count, columns = 4, { head = {}, name = (row) => `N-${String(row).padStart(4, '0')}`, text = (row, at) => `${row * at}.25`, rows = {} } = {}) {
  return { t: 'table', v: 1, page: 'made', tables: ['made'], id: 'made', last: 0,
    head: { caption: 'Made up', add: 'Add', newRow: 'New one', empty: 'None yet.', numbered: false, ...head, columns: Array.from({ length: columns }, (_, at) => ({
      name: `C${at}`, title: at === 0 ? 'Name' : `Column ${at}`, side: at === 0 ? 'left' : 'right', kind: 'typed', ...head.columns?.[at] })) },
    rows: Array.from({ length: count }, (_, index) => ({ id: index + 1, texts: Array.from({ length: columns }, (__, at) => (at === 0 ? name(index + 1) : text(index + 1, at))), ...rows[index + 1] })) };
}

export const changed = (fields) => ({ t: 'rows', v: 1, id: 'made', cells: [], ...fields });
