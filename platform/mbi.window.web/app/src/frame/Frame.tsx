import type { ReactNode } from 'react';

// What stands round the page. It draws no element of its own yet.
export function Frame({ body, pane }: { body: ReactNode; pane: ReactNode }) {
  return <>{body}{pane}</>;
}
