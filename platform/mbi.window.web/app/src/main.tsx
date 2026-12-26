import { flushSync } from 'react-dom';
import { createRoot } from 'react-dom/client';
import { on, post, protocol } from './host';
import { App } from './App';
import type { View } from './App';
import './base.css';

// First, so that whatever fails after them is told. An error that React meets while it draws comes here by itself.
window.addEventListener('error', (event) => {
  post('failed', { text: event.message, at: `${event.filename}:${event.lineno}:${event.colno}` });
});
window.addEventListener('unhandledrejection', (event) => {
  // The reason's message when it has one, and the reason itself as text when it has none.
  const reason: unknown = event.reason;
  const message = typeof reason === 'object' && reason !== null && 'message' in reason ? reason.message : undefined;
  post('failed', { text: typeof message === 'string' ? message : String(reason), at: '' });
});

const element = document.getElementById('root');
if (element === null) throw new Error('The document has no element to draw the page in.');
const root = createRoot(element);
let view: View = { words: '' };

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
on('words', ({ text }) => show({ words: text }));

show({});
post('ready', { protocol });
