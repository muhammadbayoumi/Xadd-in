export const settings = {
  t: 'record', v: 1, page: '1:psettings', id: 'settings', of: { project: 'p', page: 'settings' },
  opening: 'a', undo: false, redo: false,
  topics: ['a', 'b'].map(id => ({ id, group: 'Group', title: id, icon: [], own: 0, rows: [] })),
};
