import { useLayoutEffect, useRef } from 'react';
import type { MouseEvent, PointerEvent as Press } from 'react';
import { detachTab, dropTab } from './detach';

// Capturing on the pressed button keeps a release outside the window, even from a tab that is not selected.
// Let the normal click through until the pointer has travelled far enough to show a drag.
export function useTabDrag(project?: string) {
  const held = useRef<{ source: HTMLButtonElement; cancel: () => void } | null>(null);
  const dragged = useRef<HTMLButtonElement | null>(null);
  useLayoutEffect(() => () => held.current?.cancel(), [project]);
  useLayoutEffect(() => {
    if (held.current && !held.current.source.checkVisibility()) held.current.cancel();
  });

  return (tab: string) => ({
    onPointerDown(event: Press<HTMLButtonElement>) {
      if (!project || held.current || event.button !== 0 || !event.isPrimary) return;
      const { currentTarget: source, pointerId, clientX: x, clientY: y } = event;
      const top = document.querySelector<HTMLElement>('.top');
      const end = new AbortController(), { signal } = end;
      let ghost: HTMLElement | undefined;
      dragged.current = null;
      source.setPointerCapture(pointerId);
      function stop() {
        end.abort();
        held.current = null;
        ghost?.remove();
        top?.removeAttribute('data-tab-target');
        source.removeAttribute('data-dragging');
        if (source.hasPointerCapture(pointerId)) source.releasePointerCapture(pointerId);
      }
      function cancel() {
        dragged.current = source;
        stop();
      }
      function track(event: PointerEvent) {
        if (event.pointerId !== pointerId) return;
        const { clientX, clientY } = event;
        const up = event.type === 'pointerup';
        if (!ghost) {
          if (Math.hypot(clientX - x, clientY - y) < 6) {
            if (up) stop();
            return;
          }
          dragged.current = source;
          source.setAttribute('data-dragging', '');
          ghost = document.createElement('span');
          ghost.className = 'tab-ghost';
          ghost.dir = 'auto';
          ghost.setAttribute('aria-hidden', 'true');
          ghost.textContent = source.textContent;
          document.body.append(ghost);
        }
        const outside = clientX < 0 || clientY < 0 || clientX >= window.innerWidth || clientY >= window.innerHeight;
        const target = document.elementFromPoint(clientX, clientY);
        const title = target && top?.contains(target) && !target.closest('button, .caps');
        if (up) {
          stop();
          if (outside) detachTab(tab);
          else if (title) dropTab(tab);
          return;
        }
        if (top) top.dataset.tabTarget = title ? 'over' : 'ready';
        ghost.style.transform = 'translate(' + (clientX + 12) + 'px, ' + (clientY + 12) + 'px)';
      }
      held.current = { source, cancel };
      source.addEventListener('pointermove', track, { signal });
      source.addEventListener('pointerup', track, { signal });
      for (const name of ['pointercancel', 'lostpointercapture'] as const) {
        source.addEventListener(name, e => { if (e instanceof PointerEvent && e.pointerId === pointerId) cancel(); }, { signal });
      }
      window.addEventListener('blur', cancel, { signal });
      window.addEventListener('keydown', e => {
        if (e.key !== 'Escape') return;
        e.preventDefault();
        e.stopPropagation();
        cancel();
      }, { capture: true, signal });
    },
    // A pointer release can still send a click to the capturing button. A key press has no click count.
    onClickCapture(event: MouseEvent<HTMLButtonElement>) {
      if (event.detail === 0 || event.currentTarget !== dragged.current) return;
      dragged.current = null;
      event.stopPropagation();
      event.preventDefault();
    },
  });
}
