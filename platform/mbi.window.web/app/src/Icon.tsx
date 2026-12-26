import { createElement } from 'react';
import { shapes } from './lucide';
import type { Shape } from './lucide';

// Shapes drawn in the colour of the words around them: an icon of the window's, or a product's own mark, which comes with its
// project. They say nothing to a screen reader: the button names itself.
export function Picture({ parts, className }: { parts: Shape[]; className?: string }) {
  return (
    <svg className={className} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={1.5} strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      {parts.map(({ tag, fields }, index) => createElement(tag, { key: index, ...fields }))}
    </svg>
  );
}

// One of the window's icons. The name can come from the window as text, so one that is not there is an empty place: an error
// here would take the page away.
export function Icon({ name, className }: { name: string; className?: string }) {
  return <Picture parts={Object.hasOwn(shapes, name) ? shapes[name] : []} className={className} />;
}
