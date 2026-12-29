import { Fragment, useEffectEvent, useLayoutEffect, useRef } from 'react';
import { putChoiceOn } from './controls/choice.js';
import { Icon } from './Icon';
import type { Choice as Row } from './pane/messages';
import './controls/list.css';
import './controls/dropdown.css';
import './looks/list.css';
import './looks/choice-row.css';

interface Options {
  label: string;
  items: { text: string; id?: string; error?: string | null }[];
  chosen: string;
  choose: (value: string) => void;
  wait?: boolean;
  again?: boolean; // Whether the list may choose what is chosen already.
}

export function Choice({ label, items, chosen, choose, wait = false, again = false }: Options) {
  const host = useRef<HTMLDivElement>(null), row = useRef<HTMLDivElement>(null);
  const button = useRef<HTMLButtonElement>(null), list = useRef<HTMLDivElement>(null);
  const mark = () => {
    for (const item of row.current!.querySelectorAll('button')) {
      item.ariaChecked = String(item.value === chosen);
      item.tabIndex = item.value === chosen ? 0 : -1;
    }
  };
  // A new frame can change the destination while the user searches the same list.
  const take = useEffectEvent((value: string) => {
    if (wait) mark();
    choose(value);
  });
  const identity = JSON.stringify([label, chosen, items.map(({ id, text, error }) => [id, text, error])]);
  // A pane answer may reject a press and repeat its old mark. Restore it even when React sees no change.
  useLayoutEffect(() => {
    mark();
    if (wait && row.current!.contains(document.activeElement)) {
      row.current!.querySelector<HTMLButtonElement>('button[tabindex="0"]')?.focus();
    }
  }, [identity, choose, wait]);
  useLayoutEffect(() => putChoiceOn(host.current!, row.current!, button.current!, list.current!, take, again), [identity]);
  const current = items.find(item => (item.id ?? item.text) === chosen);
  return <div className="pane-choice" ref={host}>
    <div className="choice" role="radiogroup" aria-label={label} ref={row}>
      {items.map(({ id, text, error }) => <button className="button" role="radio" key={id ?? text} value={id ?? text}
        aria-checked={(id ?? text) === chosen} data-tip={error ?? undefined} aria-description={error ?? undefined}>
        {error && <Icon name="triangle-alert" />}{text}
      </button>)}
    </div>
    <button ref={button} className="button dropdown" aria-label={label} data-tip={current?.error ?? undefined} hidden>
      {current?.error && <Icon name="triangle-alert" />}<span dir="auto">{current?.text}</span><Icon name="chevron-down" />
    </button>
    <div ref={list} className="list" aria-label={label} />
  </div>;
}

// The pane marks a press immediately. Over the tables the mark waits for the next frame.
export function ChoiceRow({ choice, choose, wait = false }: {
  choice: Row; choose: (value: string) => void; wait?: boolean;
}) {
  const { label, items, chosen, line } = choice;
  return <div className="choice-row">
    <div className="choice-items">
      {wait && <span className="choice-label">{label}</span>}
      <Choice label={label} items={items} chosen={chosen} choose={choose} wait={wait} />
    </div>
    {line.length > 0 && <div className="choice-line">
      {line.map(({ words, value, kind, says }, i) => <Fragment key={i}>
        {i > 0 && ' · '}{words}{value && <span data-kind={kind} data-tip={says ?? undefined}
          aria-description={says ?? undefined}>{value}{kind === 'inherited' && ' ↓'}</span>}
      </Fragment>)}
    </div>}
  </div>;
}
