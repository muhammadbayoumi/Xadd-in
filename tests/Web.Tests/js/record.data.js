export const settings = {
  t: 'record', v: 1, page: '1:psettings', id: 'settings', of: { project: 'p', page: 'settings' },
  opening: 'a', undo: false, redo: false,
  topics: ['a', 'b'].map(id => ({ id, group: 'Group', title: id, icon: [], own: 0, rows: [] })),
};

export const literal = '<img src=x onerror=alert(1)>';
const rows = Array.from({ length: 24 }, (_, i) => ({
  id: String(i), column: 'C' + i, name: i === 1 ? literal : 'Field ' + i,
  control: 'text', blank: 'FALSE', own: false,
}));
export const form = { ...settings, topics: [
  { ...settings.topics[0], title: literal, rows: [
    { ...rows[0], unit: 'mm' }, rows[1],
    { id: 'fixed', name: 'Fixed', value: 'TRUE', control: 'words', blank: 'Auto', own: false },
  ] },
  { ...settings.topics[1], rows: rows.slice(2) },
] };
export const values = {
  t: 'table', v: 1, page: form.page, id: form.id, tables: [form.id], last: 0, lowest: 0,
  head: { columns: rows.map(({ column: name }) => ({ name, title: name, kind: 'typed', side: 'left' })) },
  rows: [{ id: 7, texts: rows.map((_, i) => i === 1 ? literal : String(i)),
    more: [{ at: 1, mark: 'error', note: literal }] }],
};
