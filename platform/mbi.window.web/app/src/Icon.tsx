import { createElement } from 'react';
import { shapes } from './lucide';

// One of the window's icons, in the colour of the words around it. It says nothing to a screen reader: the button names itself.
export function Icon({ name }: { name: string }) {
  const parts = shapes[name];
  if (parts === undefined) throw new Error(`The window has no icon named '${name}'.`);
  return (
    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={1.5} strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      {parts.map(({ tag, fields }, index) => createElement(tag, { key: index, ...fields }))}
    </svg>
  );
}
