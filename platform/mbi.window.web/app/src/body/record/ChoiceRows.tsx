import { useId, useLayoutEffect, useRef } from 'react';
import { Icon } from '../../Icon';
import type { RecordChoices } from '../messages';
import type { Choice } from './filter';
import { List } from './RecordField';
import { choiceEdit, choose, leaveRow, selectGroup, switchChoice } from './record';
import './choices.css';

export function ChoiceGroups({ choices, group }: { choices: RecordChoices; group?: string }) {
  const names = [choices.all, ...new Set(choices.items.map(item => item.group))];
  const note = useId();
  return <div className="choice-groups">
    <List choices={names} value={group ?? choices.all} blank={false}
      said={{ 'aria-label': choices.all, 'aria-describedby': note }}
      select={name => selectGroup(name === choices.all ? undefined : name)} />
    <span>{choices.line}</span>
    <div id={note}>{choices.note}</div>
  </div>;
}

type Props = { row: Choice; current: boolean; locked: boolean; move: React.KeyboardEventHandler; title?: string };

export function ChoiceRow({ row, current, locked, move, title }: Props) {
  const { item, own } = row;
  const id = useId(), change = choiceEdit(row);
  const reason = change?.reason;
  const note = useRef<HTMLTableRowElement>(null);
  useLayoutEffect(() => {
    if (note.current?.previousElementSibling?.contains(document.activeElement))
      note.current.scrollIntoView({ block: 'nearest' });
  }, [reason]);
  const index = change && reason === undefined ? change.option : item.chosen;
  const said = {
    'aria-label': item.title, 'aria-describedby': id + (reason ? ' ' + id + '-error' : ''),
    'aria-invalid': !!reason, onFocus: () => choose(row, false),
  };
  return <>
    {title && <tr className="record-group"><th colSpan={3} dir="auto">{title}</th></tr>}
    <tr className="choice" data-own={own || undefined} aria-current={current} tabIndex={(locked || item.always) && current ? 0 : -1}
      onKeyDown={move} onClick={event => { if (!(event.target as Element).closest('button')) choose(row); }}
      onBlur={event => leaveRow(event, row.id)}>
      <th scope="row" dir="auto">
        {own && <span className="record-dot" role="img" aria-label="Project override" />}
        {item.title} <span>{item.id}{item.note && ' · ' + item.note}</span>
        <div>{item.words}</div>
      </th>
      <td className="record-value" data-state={change?.waiting ? 'waiting' : undefined}>
        {item.always !== undefined ? <><Icon name="lock" />{item.always}</> :
          locked ? item.options[item.chosen] : item.options.length === 2 ? <button className="checkbox" role="checkbox" {...said}
            aria-checked={index === 0} onClick={() => switchChoice(row, 1 - index)}>{item.options[index]}</button> :
            <List value={item.options[index]} choices={item.options} blank={false} said={said}
              select={text => { if (text !== item.options[index]) switchChoice(row, item.options.indexOf(text)); }} />}
      </td>
      <td className="record-blank">
        <span id={id}>{item.usual >= 0 && <><strong>{row.usual} · </strong>{item.options[item.usual]}</>}</span>
        {own && !locked && <button className="button" data-kind="quiet" onClick={() => {
          choose(row);
          switchChoice(row, item.usual);
        }}>Reset</button>}
      </td>
    </tr>
    {reason && <tr ref={note} className="record-note"><td id={id + '-error'} colSpan={3} data-tone="error">
      <Icon name="circle-x" />{reason}
    </td></tr>}
  </>;
}
