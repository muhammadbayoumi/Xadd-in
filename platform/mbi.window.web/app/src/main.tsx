import './failures';
import { flushSync } from 'react-dom';
import { createRoot } from 'react-dom/client';
import { on, post, protocol } from './host';
import { App } from './App';
import type { View } from './App';
import './base.css';

const element = document.getElementById('root');
if (element === null) throw new Error('The document has no element to draw the page in.');
const root = createRoot(element);
let view: View = { words: '', drawing: null, drawn: false };

// Draws at once. Without flushSync React draws later, and the page has not changed yet when the message has been handled.
function show(change: Partial<View>) {
  view = { ...view, ...change };
  flushSync(() => root.render(<App {...view} />));
}

// Every variable that the last theme set is taken away first, so a theme leaves nothing behind.
let variables: string[] = [];
on('theme', ({ id, dark, values }) => {
  const style = document.documentElement.style;
  for (const name of variables) style.removeProperty(name);
  variables = [];
  for (const [name, value] of Object.entries(values)) {
    style.setProperty(name, value);
    variables.push(name);
  }
  style.colorScheme = dark ? 'dark' : 'light';
  document.documentElement.dataset.theme = id;
});

// The text goes in as text, never as markup.
on('words', ({ text }) => show({ words: text, drawn: false }));
on('drawing', ({ caption, svg }) => show({ words: '', drawing: { caption, svg }, drawn: true }));

show({});
post('ready', { protocol });
