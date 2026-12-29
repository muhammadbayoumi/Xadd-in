import { Component, createRef, memo, useLayoutEffect, useState } from 'react';
import type { KeyboardEvent } from 'react';
import { Icon } from '../Icon';
import { post } from '../host';
import type { ToPage } from '../host';
import './findings.css';

type Data = ToPage['findings'];
type Props = { data: Data; title: string; hidden: boolean };
const signs = { error: 'circle-x', warning: 'triangle-alert', info: 'info' };

const Row = memo(function Row({ row }: { row: Data['rows'][number] }) {
  const { id, kind, name, spoken, go, title, lines, last, action, place } = row;
  const status = kind === 'info' ? 'Information' : 'Review required';
  return <li className={action ? 'guided' : undefined}>
    <button data-kind={kind} data-row={id} data-tip="" aria-label={action ? status + '. ' + name + ' ' + action : name}
      aria-description={spoken} aria-disabled={!go || undefined} tabIndex={-1}>
      <Icon name={signs[kind]} />
      <span>
        {action && <><strong>{status}</strong><span className="finding-place" dir="auto">{place}</span></>}
        <span dir="auto">{title}</span>
        {lines.map((line, i) => action && line === place ? null : <span className="detail" key={i} dir="auto">{line}</span>)}
        {last.map((line, i) => <span key={i} dir="auto">{line}</span>)}
        {action && <span className="finding-action">{action}<Icon name="chevron-right" /></span>}
      </span>
      {go && !action && <Icon name="chevron-right" className="detail" />}
    </button>
  </li>;
}, (a, b) => JSON.stringify(a.row) === JSON.stringify(b.row));

function move(event: KeyboardEvent<HTMLUListElement>) {
  const list = event.currentTarget, item = (event.target as HTMLElement).parentElement!;
  let to: Element | null = item;
  switch (event.key) {
    case 'Home': to = list.firstElementChild; break;
    case 'End': to = list.lastElementChild; break;
    case 'ArrowUp': to = item.previousElementSibling; break;
    case 'ArrowDown': to = item.nextElementSibling; break;
    case 'PageUp':
    case 'PageDown': {
      const step = event.key === 'PageUp' ? 'previousElementSibling' : 'nextElementSibling';
      const top = item.getBoundingClientRect().top;
      while (to?.[step] && Math.abs(to.getBoundingClientRect().top - top) < list.clientHeight) to = to[step];
      break;
    }
    default: return;
  }
  event.preventDefault();
  (to?.firstElementChild as HTMLElement | undefined)?.focus();
}

function Notice({ text, close, kind }: { text: string; close: () => void; kind: 'info' | 'warning' }) {
  return <div className="banner" data-kind={kind} role="status">
    <Icon name={signs[kind]} />
    <div className="banner-content"><p dir="auto">{text}</p></div>
    <button className="button" data-kind="icon" data-id="" aria-label="Close" onClick={close}><Icon name="x" /></button>
  </div>;
}

// Mounted for one uninterrupted check, even if the window sends its progress again.
function Checking({ checking, leave }: { checking: NonNullable<Data['checking']>; leave: () => void }) {
  const [slow, show] = useState(false);
  useLayoutEffect(() => {
    const timer = setTimeout(() => show(true), checking.after);
    return () => clearTimeout(timer);
  }, []);
  return <>
    {slow && <Notice kind="info" text={checking.slow} close={() => { show(false); leave(); }} />}
    <div className="loading" role="status" aria-label={checking.name}>{Array.from({ length: 6 }, (_, i) => <i key={i} />)}</div>
  </>;
}

export class Findings extends Component<Props> {
  private panel = createRef<HTMLDivElement>();
  private stop?: HTMLElement;

  private choose(what: string, value = '') {
    const { project, tab } = this.props.data;
    post('choose', { project, tab, what, value });
  }

  private tab = () => this.panel.current!.parentElement!.querySelector<HTMLElement>('[role=tab][aria-selected=true]')?.focus();

  private mark(button?: HTMLElement) {
    if (this.stop) this.stop.tabIndex = -1;
    this.stop = button;
    if (button) button.tabIndex = 0;
  }

  override componentDidMount() { this.restore(); }

  // Save the first visible keyed item too. The user can scroll without moving the keyboard.
  override getSnapshotBeforeUpdate(previous: Props) {
    if (previous.data === this.props.data || previous.hidden) return null;
    const panel = this.panel.current!, list = panel.querySelector('ul');
    const held = panel.contains(document.activeElement) ? document.activeElement : null;
    if (!list?.scrollTop) return { held };
    const { left, top, width } = list.getBoundingClientRect();
    const item = document.elementFromPoint(left + width / 2, top + 1)?.closest('li');
    return item && list.contains(item) ? { held, anchor: { list, item, offset: item.offsetTop - list.scrollTop } } : { held };
  }

  override componentDidUpdate(previous: Props, _: unknown, snapshot: ReturnType<Findings['getSnapshotBeforeUpdate']>) {
    const anchor = snapshot?.anchor;
    if (anchor?.item.isConnected) anchor.list.scrollTop = anchor.item.offsetTop - anchor.offset;
    if (previous.data !== this.props.data) this.restore(previous.data, snapshot?.held);
  }

  private restore(previous?: Data, held?: Element | null) {
    const { data, hidden } = this.props, { at, rows, empty, failed } = data, panel = this.panel.current!;
    const list = panel.querySelector('ul');
    const wasRow = held && held === this.stop;
    if (!this.stop?.isConnected) {
      const index = previous?.rows.findIndex(row => String(row.id) === this.stop?.dataset.row) ?? 0;
      const item = list?.children[Math.min(Math.max(index, 0), rows.length - 1)];
      this.mark(item?.querySelector('button') ?? undefined);
    }
    const said = panel.querySelector('.page-said')!;
    if (!empty) said.textContent = '';
    else if (previous?.rows.length) said.textContent = empty;
    if (hidden) return;
    const target = at === null ? null : panel.querySelector<HTMLElement>('[data-row="' + at + '"]');
    const retry = panel.querySelector<HTMLElement>('.banner-actions button:not([aria-disabled])');
    if (target || wasRow || (held && (!held.isConnected || (held.closest('.banner-actions') && failed?.off)))) {
      const next = target ?? this.stop ?? retry;
      if (!next) return this.tab();
      next.focus({ preventScroll: true });
      next.scrollIntoView({ block: 'nearest' });
    }
  }

  override render() {
    const { data, title, hidden } = this.props, { rows, failed, note, checking, empty } = data;
    return <div ref={this.panel} className="pane-content findings" role="tabpanel" aria-label={title} hidden={hidden}
      onKeyDown={e => { if (e.key === 'Enter' && e.repeat) e.preventDefault(); }}>
      <div className="page-said" aria-live="polite" />
      {failed && <div className="banner" data-kind="stop" role="alert">
        <Icon name="circle-x" />
        <div className="banner-content">
          <p dir="auto" key={String(!!failed.off)}>{failed.text}</p>
          {failed.again && <div className="banner-actions">
            <button className="button" aria-disabled={!!failed.off || undefined} aria-description={failed.off ?? undefined}
              onClick={() => !failed.off && this.choose('again')}><span dir="auto">{failed.again}</span></button>
          </div>}
        </div>
      </div>}
      {note && <Notice kind="warning" text={note} close={() => this.choose('close')} />}
      {data.notice && <div className="finding-notice" role="status" dir="auto">{data.notice}</div>}
      {checking ? <Checking checking={checking} leave={this.tab} /> : empty ? <div className="empty"><p dir="auto">{empty}</p></div> :
        rows.length > 0 && <ul onKeyDown={move} onFocus={e => this.mark(e.target as HTMLElement)} onClick={e => {
          const button = (e.target as Element).closest('button');
          if (button && !button.ariaDisabled) this.choose('finding', button.dataset.row);
        }}>
          {rows.map(row => <Row key={row.id} row={row} />)}
        </ul>}
    </div>;
  }
}
