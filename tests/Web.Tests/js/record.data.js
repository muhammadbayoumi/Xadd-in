export const settings = {
  t: 'record', v: 1, page: '1:psettings', id: 'settings', of: { project: 'p', page: 'settings' },
  opening: 'a', undo: false, redo: false,
  topics: ['a', 'b'].map(id => ({ id, group: 'Group', title: id, icon: [], own: 0, rows: [] })),
};

export const literal = '<img src=x onerror=alert(1)>';
const rows = Array.from({ length: 24 }, (_, i) => ({
  id: String(i), column: 'C' + i, name: i === 1 ? literal : 'Field ' + i,
  control: 'words', blank: 'FALSE', own: false,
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

export const editing = { ...settings, topics: [{ ...settings.topics[0], rows: [
  { ...rows[0], name: 'Cover', control: 'text', unit: 'mm', unitColumn: 'C5', blank: '75 mm' },
  form.topics[0].rows[2],
  { ...rows[1], name: 'Length', control: 'text', unit: 'mm' },
  { ...rows[2], name: 'Round', control: 'box' },
  { ...rows[3], name: 'Joint', control: 'list' },
  { ...rows[4], name: 'Notes', control: 'lines' },
] }] };
export const inputs = { ...values, last: 9,
  head: { columns: values.head.columns.slice(0, 6).map((column, i) => ({
    ...column, side: i === 0 ? 'right' : 'left', list: i === 3 ? ['Lap', 'Tie'] : i === 5 ? ['mm', 'cm'] : undefined,
  })) },
  rows: [{ id: 7, texts: ['50.0', '', '', '', '', 'mm'], more: [{ at: 0, open: '50' }] }],
};

export const searchable = { ...settings, undo: true, topics: [
  { ...settings.topics[0], title: 'Loads', own: 1, rows: [
    { ...editing.topics[0].rows[0], name: 'Air density', own: true }, editing.topics[0].rows[4],
  ] },
  { ...settings.topics[1], title: 'Spacing', own: 1, rows: [
    { ...editing.topics[0].rows[2], name: 'Air gap', own: true },
  ] },
  { ...settings.topics[0], id: 'c', title: 'Heating', choices: {
    items: [{ id: 'H7', group: 'Warm', title: 'Rate', words: 'Flow', options: ['Low', 'High'], chosen: 0, usual: 0 }],
  } },
] };

const choice = { group: 'First', options: ['On', 'Off'], chosen: 0, usual: 0 };
export const choices = { ...settings, opening: 'b', topics: [
  searchable.topics[0],
  { ...settings.topics[1], title: 'Warnings', own: 1, choices: {
    name: 'Warning', value: 'Show', usual: 'Recommended', one: 'rule', all: 'All groups',
    note: 'These choices only affect what you see.', line: '1 off · 1 always on',
    items: [
      { ...choice, id: 'A-01', title: 'Air flow', words: 'The rate exceeds the limit.', note: 'Info' },
      { ...choice, id: 'A-02', title: 'Speed', words: 'The speed varies.', options: ['Low', 'Medium', 'High'], chosen: 1 },
      { ...choice, id: 'B-01', title: literal, words: literal, group: 'Second', always: 'Always on', options: [], chosen: -1, usual: -1 },
    ],
  } },
] };

export const locked = { ...inputs, head: { ...inputs.head, readOnly: 'The project is locked.' },
  rows: [{ id: 7, texts: ['50', '9', 'TRUE', 'Tie', 'Notes', 'mm'] }] };
export const unread = { ...inputs, rows: [], head: { columns: [],
  none: 'Settings are unavailable. The file is missing. Restore the file.' } };
