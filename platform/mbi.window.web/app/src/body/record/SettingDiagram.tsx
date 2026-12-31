import { useRef, useState, type ReactNode } from 'react';
import type { More, RecordRow } from '../messages';
import { Icon } from '../../Icon';

const accent = 'var(--color-brand-link)';

export function Callout({ x, cy, r, mark }: { x: number; cy: number; r: number; mark: string }) {
  return <>
    <g className="side-note" stroke={accent} strokeWidth="1.1">
      <circle cx={x} cy={cy} r={r} strokeDasharray="4 3" />
      <path d={`M${x + r * Math.SQRT1_2} ${cy - r * Math.SQRT1_2} L${x + 47} 34 H233`} />
      <circle cx="245" cy="34" r="12" />
    </g>
    <text data-detail-mark="" x="245" y="39" fontSize="14" fill={accent}>{mark}</text>
  </>;
}

export type DiagramData = { rows: RecordRow[]; chosen?: string; cells: Map<string, More & { text: string }>;
  draft?: { column: string; before: string; text: string } };

// A separator can denote grouping. Show only unambiguous drafts in the host's decimal format.
export function previewNumber(text: string, decimal: string) {
  return text.length <= 9 && (!text.includes('.') || decimal === '.') &&
    /^[0-9]+(\.[0-9]+)?$/.test(text.replace(decimal, '.'));
}

type Props = { name: string; value: string; state: string; caption: string; children: ReactNode };

export function SettingDiagram({ name, value, state, caption, children }: Props) {
  const [hidden, hide] = useState(false);
  const dialog = useRef<HTMLDialogElement>(null);
  const group = useRef<HTMLDivElement>(null);
  const previous = useRef<(() => void) | null>(null);
  const words = <figcaption>{caption}</figcaption>;
  function enlarge() {
    const pane = group.current!.closest<HTMLElement>('.record')!;
    const row = pane.querySelector<HTMLElement>('tr[aria-current=true]');
    const el = row?.querySelector<HTMLElement>('.record-value :is(input,button)') ?? row ?? document.activeElement;
    const text = el instanceof HTMLInputElement ? el : null;
    const start = text?.selectionStart, end = text?.selectionEnd, scroll = pane.scrollTop;
    previous.current = () => {
      if (el instanceof HTMLElement && el.isConnected) el.focus({ preventScroll: true });
      if (text && start != null && end != null) text.setSelectionRange(start, end);
      pane.scrollTop = scroll;
    };
    dialog.current?.showModal();
  }
  return <div className="cover-detail" ref={group}>
    <figure>
      <div className="cover-tools">
        <span>{hidden ? 'Diagram' : <><b>{name}</b> · {state}Not to scale</>}</span>
        <button className="button" data-kind="quiet" aria-expanded={!hidden} onPointerDown={e => e.preventDefault()}
          onClick={() => hide(!hidden)}>{hidden ? 'Show diagram' : 'Hide diagram'}</button>
        {!hidden && <button className="button" data-kind="quiet" onPointerDown={e => e.preventDefault()}
          onClick={enlarge} aria-label="Enlarge diagram">
          <Icon name="maximize-2" />Enlarge</button>}
      </div>
      {!hidden && <>{children}{words}</>}
    </figure>
    <dialog ref={dialog} className="cover-enlarged" aria-label={name} onClose={() => {
      previous.current?.(); previous.current = null;
    }}>
      <div className="cover-tools"><b>{name} · {value}</b><span>{state}Not to scale</span>
        <button className="button" onClick={() => dialog.current?.close()}>Close diagram</button>
      </div>
      <figure>{children}{words}</figure>
    </dialog>
  </div>;
}
