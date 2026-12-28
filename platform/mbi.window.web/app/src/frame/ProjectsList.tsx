import { useId, useLayoutEffect, useRef, useState } from 'react';
import type { KeyboardEvent } from 'react';
import { Icon } from '../Icon';
import { post } from '../host';
import type { FrameToPage } from './messages';
import { pressButton } from './press';
import './projects.css';

type Projects = NonNullable<NonNullable<FrameToPage['frame']['page']>['projects']>;

export function ProjectsList({ projects: { add, headers, rows }, title }: { projects: Projects; title?: string }) {
  const grid = useRef<HTMLTableElement>(null), id = useId();
  const [place, select] = useState(0);
  const at = Math.min(place, rows.length - 1);
  useLayoutEffect(() => {
    if (place !== at) select(at);
    grid.current?.querySelector('[data-current]')?.scrollIntoView({ block: 'nearest' });
  }, [place, at]);

  function act(index: number, close: boolean) {
    select(index);
    grid.current?.focus({ preventScroll: true });
    const row = rows[index];
    if (!close) post('press', { button: row.show, confirmed: false });
    else if (row.close.on) pressButton(row.close);
  }

  function move(event: KeyboardEvent) {
    if (event.altKey || event.ctrlKey || event.metaKey || event.shiftKey || event.nativeEvent.isComposing || event.defaultPrevented) return;
    const { key } = event;
    if (!['ArrowUp', 'ArrowDown', 'Home', 'End', 'Enter', 'Delete'].includes(key)) return;
    event.preventDefault();
    if (event.repeat) return;
    switch (key) {
      case 'ArrowUp': select(Math.max(0, at - 1)); break;
      case 'ArrowDown': select(Math.min(rows.length - 1, at + 1)); break;
      case 'Home': select(0); break;
      case 'End': select(rows.length - 1); break;
      default: act(at, key === 'Delete');
    }
  }

  return <div className="table">
    <div className="table-caption">
      <button key={add.press} className="button" data-kind="add" data-key={add.key ?? undefined}
        aria-disabled={!add.on || undefined} aria-description={add.why ?? undefined} onClick={() => pressButton(add)}>
        <Icon name="plus" />{add.label}
      </button>
    </div>
    <div className="table-card">
      <table className="table-grid" role="grid" aria-label={title} tabIndex={0} aria-activedescendant={id + at} ref={grid} onKeyDown={move}>
        <thead><tr>{headers.map((word, i) => <th key={i}><span className="cut" data-tip={word}>{word}</span></th>)}</tr></thead>
        <tbody>{rows.map(({ id: key, cells, close }, index) =>
          <tr key={key} id={id + index} data-current={index === at || undefined} aria-selected={index === at} onClick={() => act(index, false)}>
            {cells.map((word, i) => <td key={i} data-at={i}>
              <span className="cut" dir="auto" data-tip={word}>{word}</span>
              {i === cells.length - 1 && <button className="button" data-kind="icon" tabIndex={-1} aria-label={close.label}
                aria-description={cells[0]} aria-disabled={!close.on || undefined}
                onClick={(event) => { event.stopPropagation(); act(index, true); }}><Icon name="x" /></button>}
            </td>)}
          </tr>)}</tbody>
      </table>
    </div>
  </div>;
}
