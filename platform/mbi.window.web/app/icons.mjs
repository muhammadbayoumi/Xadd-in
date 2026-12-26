// The window's icons for the page, read from today's window's own list, LucideIcons.cs, while the page is built.
import { readFile } from 'node:fs/promises';
import { join } from 'node:path';

// What the numbers of each kind of shape are, in the order LucideIcons.cs writes them.
const fields = { line: ['x1', 'y1', 'x2', 'y2'], circle: ['cx', 'cy', 'r'], rect: ['x', 'y', 'width', 'height', 'rx'] };

function shape(text) {
  const [, tag, rest] = /^(\w+) (.+)$/.exec(text);
  if (tag === 'path') return { tag, fields: { d: rest } };
  if (tag === 'polyline') return { tag, fields: { points: rest } };
  const values = rest.split(' ');
  if (!(tag in fields) || values.length > fields[tag].length) throw new Error(`LucideIcons.cs has a shape the page cannot draw: ${text}`);
  return { tag, fields: Object.fromEntries(values.map((value, index) => [fields[tag][index], value])) };
}

// A product's own mark is in that list too. The window sends it with the product's content, since no page file names a product.
const marks = ['rebarx'];

// Every icon of the window by its name, each with its shapes.
export async function readShapes() {
  const source = await readFile(join(import.meta.dirname, '..', '..', 'mbi.platform', 'Window', 'LucideIcons.cs'), 'utf8');
  const rows = [...source.matchAll(/^\s*\{ "([a-z0-9-]+)", new\[\] \{ (.+) \} \},/gm)];
  return Object.fromEntries(rows.filter(([, name]) => !marks.includes(name)).map(([, name, texts]) => [name, [...texts.matchAll(/"([^"]+)"/g)].map(([, text]) => shape(text))]));
}

// 'lucide' beside the sources is no file, from whatever folder it is named: it is written here from today's window's own list of icons, so that there is one list.
export const icons = {
  name: 'icons',
  setup({ onResolve, onLoad }) {
    onResolve({ filter: /^\.\.?\/(\.\.\/)*lucide$/ }, () => ({ path: 'lucide', namespace: 'icons' }));
    onLoad({ filter: /.*/, namespace: 'icons' }, async () => ({ contents: `export const shapes = ${JSON.stringify(await readShapes())};` }));
  },
};
