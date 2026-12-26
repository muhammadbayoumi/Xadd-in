// The shapes of the window's icons, by their Lucide names. build.mjs writes the module from today's window's own list,
// LucideIcons.cs, so there is one list and nothing to keep in step.
export interface Shape {
  tag: 'path' | 'line' | 'circle' | 'rect' | 'polyline';
  fields: Record<string, string>;
}
export const shapes: Record<string, Shape[]>;
