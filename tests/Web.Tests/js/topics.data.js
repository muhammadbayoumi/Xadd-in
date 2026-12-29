import { full } from './frame.data.js';
import { settings } from './record.data.js';

export const frame = structuredClone(full);
frame.projects[0].id = settings.of.project;
frame.projects[0].elements[0].title = 'RebarX';
frame.open = { ...settings.of, tab: '' };
frame.tabs = [];

const topic = (id, group, title, own = 0) => ({ id, group, title, own, icon: full.projects[0].mark, rows: [] });
export const record = {
  ...settings, topics: [
    topic('a', 'Materials', 'Concrete'),
    topic('b', 'Materials', 'Steel', 1),
    { ...topic('c', 'Detailing', 'Minimum reinforcement spacing', 2), fault: 'warning' },
  ],
};
