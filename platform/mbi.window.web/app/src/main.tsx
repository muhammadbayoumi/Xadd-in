import './failures';
import { flushSync } from 'react-dom';
import { createRoot } from 'react-dom/client';
import { on, post, protocol } from './host';
import { App } from './App';
import './base.css';

const element = document.getElementById('root');
if (element === null) throw new Error('The document has no element to draw the page in.');
// An error that a part of the page catches is one React keeps to itself, so it is reported by hand.
const root = createRoot(element, { onCaughtError: (error) => reportError(error) });

// Every variable that the last theme set is taken away first, so a theme leaves nothing behind.
const sheet = new CSSStyleSheet();
document.adoptedStyleSheets.push(sheet);
let variables: string[] = [];
on('theme', ({ id, dark, values }) => {
  const style = document.documentElement.style;
  for (const name of variables) style.removeProperty(name);
  variables = [];
  // The white sheet takes the light drawing roles. The pane inherits the window theme.
  // A sketch that explains keeps the standard colours, whatever the user chose for the drawing.
  sheet.replaceSync('.drawing-body .sheet {} .guides {}');
  const [paper, guides] = [...sheet.cssRules].map((rule) => (rule as CSSStyleRule).style);
  for (const [name, value] of Object.entries(values)) {
    if (name.startsWith('--sheet-')) {
      paper.setProperty(name.replace('--sheet-', '--drawing-'), value);
      continue;
    }
    if (name.startsWith('--standard-')) guides.setProperty(name.replace('--standard-', '--drawing-'), value);
    style.setProperty(name, value);
    variables.push(name);
  }
  style.colorScheme = dark ? 'dark' : 'light';
  document.documentElement.dataset.theme = id;
});

on('pageBar', ({ shown }) => {
  const { dataset } = document.documentElement;
  if (shown) dataset.pageMark = '';
  else delete dataset.pageMark;
});

flushSync(() => root.render(<App />));
post('ready', { protocol });
