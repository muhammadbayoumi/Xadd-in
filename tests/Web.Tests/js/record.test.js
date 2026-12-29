import { equal, test } from './run.js';
import { openPage } from './page.js';
import { settings } from './record.data.js';
import { ducts } from './tables.js';

test('Topic history is silent and leaves the table open', async () => {
  const page = await openPage(800, 400);
  page.say(settings);
  page.say({ ...ducts, page: settings.page, id: settings.id, tables: [settings.id] });
  const table = page.document.querySelector('[role=grid]');
  equal(!!table, true);
  const topic = { t: 'topic', v: 1, page: settings.page, topic: 'b' };
  page.say(topic);
  page.say({ ...settings, undo: true });
  page.say({ ...topic, page: 'another' });
  page.say({ ...topic, topic: 'missing' });
  page.say({ ...settings, topics: settings.topics.slice(0, 1) });
  equal(page.document.querySelector('[role=grid]') === table, true);
  equal(page.sent.filter(m => m.t === 'topic' || m.t === 'failed'), []);
});
