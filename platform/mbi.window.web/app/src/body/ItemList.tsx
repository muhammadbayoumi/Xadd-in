import { useLayoutEffect, useRef, useState } from 'react';
import { Icon } from '../Icon';
import { post } from '../host';
import { openMenu } from '../controls/menu.js';
import { ItemPicker } from './ItemPicker';
import type { Entry } from './catalogueSearch';
import './itemList.css';

export interface Line {
  descriptionKey: string;
  key: string;
  code: string;
  description: string;
  unit: string;
  rate: string;
  quantity: string;
  total: string;
  search: string;
  settings: string[];
  analysis: string[];
}

export interface ListData {
  catalogue: Entry[];
  pricing: string;
  preferredSource?: string;
  page: string;
  caption: string;
  items: Line[];
  library: Line[];
  favorites: Line[];
  fields: string[];
  selected: string;
  readOnly: string;
}

export type Send = (command: string, key?: string, values?: Record<string, string>) => void;
type Action = 'library' | 'favorites' | 'custom' | 'settings' | 'analysis' | 'replace';
type Popup = { action: Action; line?: Line; query?: string };
type Menu = { at: HTMLElement | { x: number; y: number }; line?: Line };

const titles = {
  library: 'Add from library', favorites: 'Add from favorites', custom: 'Create custom item',
  settings: 'Edit pricing settings', analysis: 'View rate analysis', replace: 'Replace item',
};

function matches(line: Line, search: string) {
  const text = [line.code, line.description, line.search].join(' ').toLocaleLowerCase();
  return search.trim().toLocaleLowerCase().split(/\s+/).every(word => text.includes(word));
}

function ItemMenu({ menu, close, choose, send, locked }: {
  menu: Menu; close: () => void; choose: (popup: Popup) => void; send: Send; locked: boolean;
}) {
  const ref = useRef<HTMLDivElement>(null);
  const { at, line } = menu;
  useLayoutEffect(() => openMenu(ref.current!, at, {
    row: 'first', line: 'end', button: at instanceof HTMLElement ? at : undefined,
    // The shared menu closes on native capture. Leave its target mounted through React's click.
    closed: () => window.setTimeout(close, 0),
  }), [menu]);
  function option(name: string, run: () => void, danger = false) {
    const off = locked && name !== titles.analysis;
    return <button role="menuitem" tabIndex={-1} data-kind={danger ? 'danger' : undefined}
      disabled={off} aria-disabled={off} onClick={run}><span>{name}</span></button>;
  }
  function open(action: Action) { return option(titles[action], () => choose({ action, line })); }
  return <div className="menu" ref={ref} role="menu" aria-label={line?.code ?? 'Add item'}>
    {line ? <>
      {open('settings')}{open('analysis')}<hr />
      {option('Duplicate item', () => send('duplicate', line.key))}
      {open('replace')}
      {option('Add to favorites', () => send('favorite', line.key))}
      <hr />{option('Remove item', () => send('remove', line.key), true)}
    </> : <>{open('library')}{open('custom')}{open('favorites')}</>}
  </div>;
}

function ItemDialog({ popup, data, close, send }: {
  popup: Popup; data: ListData; close: () => void; send: Send;
}) {
  const ref = useRef<HTMLDialogElement>(null);
  const { action, line } = popup;
  const [query, search] = useState(popup.query ?? '');
  const [checked, check] = useState<string[]>([]);
  const picking = action === 'library' || action === 'favorites' || action === 'replace';
  const one = action === 'replace';
  const details = action === 'analysis';
  const choices = action === 'favorites' ? data.favorites : data.library;
  const visible = choices.filter(row => matches(row, query));
  const values = line?.settings.length ? line.settings : ['', '0', '0', '0', '0', '1'];
  useLayoutEffect(() => {
    const dialog = ref.current!;
    dialog.showModal();
    dialog.querySelector('input')?.focus();
    return () => dialog.close();
  }, []);

  function submit(form: HTMLFormElement) {
    if (picking) {
      const ids = checked.length ? checked : visible.length === 1 ? [visible[0].key] : [];
      if (!ids.length) return;
      send(one ? 'replace' : 'add', line?.key, { ids: ids.join('|') });
    } else if (!details) {
      const fields: Record<string, string> = {};
      for (const [name, value] of new FormData(form)) fields[name] = String(value).trim();
      send(action, line?.key, fields);
    }
    close();
  }

  function field(name: string, label: string, value = '', numeric = false) {
    return <div className="item-field" key={name}>
      <label htmlFor={'item-' + name}>{label}</label>
      <div className="input"><input id={'item-' + name} name={name} defaultValue={value} required maxLength={255}
        inputMode={numeric ? 'decimal' : 'text'} dir={numeric ? 'ltr' : 'auto'}
        onInput={e => e.currentTarget.setCustomValidity('')}
        onBlur={e => {
          const input = e.currentTarget;
          const text = input.value.trim();
          const valid = numeric ? /^\d*\.?\d+$/.test(text) && Number(text) <= 1e9 &&
            (name !== 'field5' || Number(text) >= 0.0001) : text.length > 0;
          input.setCustomValidity(valid ? '' : 'Check ' + label + '.');
        }} /></div>
    </div>;
  }

  return <dialog ref={ref} className="card item-dialog" aria-labelledby="item-title" onCancel={close}>
    <h2 id="item-title">{titles[action]}</h2>
    <form id="item-edit" className="card-message" onSubmit={e => { e.preventDefault(); submit(e.currentTarget); }}>
      {line && <p className="item-caption">{line.code} · {line.description} ({line.unit})</p>}
      {picking ? <>
        <label className="input" data-kind="quiet">
          <Icon name="search" />
          <input dir="auto" aria-label="Search items" placeholder="Search by code or description" value={query}
            onChange={e => search(e.target.value)} />
        </label>
        {action === 'favorites' && <p>Favorites saved in this project</p>}
        <div className="item-results">
          {visible.map(row => <label className="item-choice" key={row.key}>
            <input type={one ? 'radio' : 'checkbox'} name="pick" checked={checked.includes(row.key)}
              onChange={e => check(one ? [row.key] : e.target.checked ? [...checked, row.key] : checked.filter(id => id !== row.key))} />
            <span>{row.code}</span><span dir="auto">{row.description}</span>
            <span>{row.rate} / {row.unit}</span>
          </label>)}
          {!visible.length && <p>{choices.length ? 'No matches. Try another code or description.' :
            'Right-click an item and choose Add to favorites to save its pricing settings.'}</p>}
        </div>
      </> : details ? line?.analysis.map((step, i) => <p key={i} dir="auto">{step}</p>) :
        <div className="item-settings">
          {action === 'custom' && <>{field('code', 'Code')}{field('unit', 'Unit')}{field('description', 'Description')}</>}
          {data.fields.map((name, i) => field('field' + i, name, values[i], i > 0))}
        </div>}
    </form>
    <div className="card-answers">
      <button className="button" type="button" onClick={close}>{details ? 'Close' : 'Cancel'}</button>
      {!details && <button className="button" data-kind="main" type="submit" form="item-edit"
        disabled={picking && !checked.length && visible.length !== 1}>
        {one ? 'Replace item' : action === 'settings' ? 'Save changes' : checked.length > 1 ? 'Add ' + checked.length + ' items' : 'Add item'}
      </button>}
    </div>
  </dialog>;
}

function Quantity({ row, send, locked }: { row: Line; send: Send; locked: boolean }) {
  return <input className="item-cell" aria-label={'Quantity for ' + row.code} inputMode="decimal"
    key={row.quantity} defaultValue={row.quantity} readOnly={locked}
    onFocus={e => { e.currentTarget.select(); send('select', row.key); }}
    onBlur={e => {
      const quantity = e.currentTarget.value.trim();
      if (!locked && quantity !== row.quantity) send('quantity', row.key, { quantity });
      e.currentTarget.value = row.quantity;
    }}
    onKeyDown={e => {
      if (e.key === 'Escape') e.currentTarget.value = row.quantity;
      if (e.key === 'Escape' || e.key === 'Enter') e.currentTarget.blur();
    }} />;
}

export function ItemList({ data }: { data: ListData }) {
  const [menu, setMenu] = useState<Menu>();
  const [popup, setPopup] = useState<Popup>();
  const [query, search] = useState('');
  const [column, setColumn] = useState('code');
  const [cursor, move] = useState(0);
  const locked = Boolean(data.readOnly);
  const results = query.trim() ? data.library.filter(row => matches(row, query)) : [];
  const send: Send = (command, key = '', values = {}) => {
    if (command === 'select' && key === data.selected) return;
    post('itemCommand', { page: data.page, command, key, ...values });
  };
  const add = (row: Line) => {
    send('add', '', { ids: row.key });
    search('');
    move(0);
  };
  function newCell(name: string, placeholder: string) {
    return <td><input className="item-cell" aria-label={'New item ' + name} placeholder={placeholder} dir="auto"
      value={column === name ? query : ''} onChange={e => { setColumn(name); search(e.target.value); move(0); }}
      onKeyDown={e => {
        if (e.key === 'Escape') search('');
        if (e.key === 'Enter' && results[cursor]) add(results[cursor]);
        if (results.length && (e.key === 'ArrowDown' || e.key === 'ArrowUp')) {
          e.preventDefault();
          move((cursor + (e.key === 'ArrowDown' ? 1 : -1) + results.length) % results.length);
        }
      }} /></td>;
  }

  return <div className="body">
    <div className="tables"><div className="table item-list">
      <div className="table-caption">{data.caption}
        <button className="button" data-kind="add" disabled={locked} onClick={() => setPopup({ action: 'library' })}>
          <Icon name="plus" />Add item</button>
        <button className="button item-more" data-kind="add" aria-label="More ways to add items" aria-haspopup="menu"
          disabled={locked} onClick={e => setMenu({ at: e.currentTarget })}><Icon name="chevron-down" /></button>
      </div>
      {locked && <div className="table-lines">{data.readOnly}</div>}
      <div className="table-card">
        <table className="table-grid" aria-label="Items">
          <colgroup><col /><col /><col /><col /><col /><col /><col /></colgroup>
          <thead><tr>{['Code', 'Description', 'Unit', 'Rate', 'Quantity', 'Total'].map((label, i) =>
            <th scope="col" key={label} data-side={i >= 3 ? 'right' : undefined}><span>{label}</span></th>)}
            <th className="table-action" aria-label="Actions" /></tr></thead>
          <tbody>
            {data.items.map(row => <tr key={row.key} data-current={row.key === data.selected || undefined}
              onClick={e => { if (!(e.target instanceof HTMLInputElement)) send('select', row.key); }}
              onContextMenu={e => {
                e.preventDefault();
                send('select', row.key);
                setMenu({ at: { x: e.clientX, y: e.clientY }, line: row });
              }}>
              {[row.code, row.description].map((text, i) => <td key={i}
                title={text} tabIndex={locked ? undefined : 0}
                onDoubleClick={() => !locked && setPopup({ action: 'replace', line: row })}
                onKeyDown={e => {
                  if (locked || e.ctrlKey || e.altKey || e.metaKey) return;
                  if (e.key === 'Enter' || e.key.length === 1) {
                    e.preventDefault();
                    setPopup({ action: 'replace', line: row, query: e.key.length === 1 ? e.key : '' });
                  }
                }}><span dir="auto">{text}</span></td>)}
              <td data-kind="derived"><span>{row.unit}</span></td>
              <td data-side="right" data-kind="derived" title={row.rate}><span>{row.rate}</span></td>
              <td data-side="right"><Quantity row={row} locked={locked} send={send} /></td>
              <td data-side="right" data-kind="derived" title={row.total}><span>{row.total}</span></td>
              <td className="table-action"><button className="button" data-kind="icon" aria-label={'Actions for ' + row.code}
                aria-haspopup="menu" onClick={e => setMenu({ at: e.currentTarget, line: row })}>
                <Icon name="ellipsis" /></button></td>
            </tr>)}
            {!locked && <tr className="table-new">
              {newCell('code', 'New item')}{newCell('description', 'Description')}<td colSpan={5} />
            </tr>}
            {!locked && query.trim() && <tr><td colSpan={7}>
              {results.map((row, i) => <button className="item-match" key={row.key} data-picked={cursor === i || undefined}
                onClick={() => add(row)}>{row.code} · {row.description} · {row.rate} / {row.unit}</button>)}
              {!results.length && <span>No matching item</span>}
            </td></tr>}
          </tbody>
        </table>
      </div>
    </div></div>
    {menu && <ItemMenu menu={menu} close={() => setMenu(current => current === menu ? undefined : current)} choose={setPopup} send={send} locked={locked} />}
    {popup && (data.catalogue.length && (popup.action === 'library' || popup.action === 'favorites')
      ? <ItemPicker data={data} favorites={popup.action === 'favorites'} close={() => setPopup(undefined)} send={send} />
      : <ItemDialog popup={popup} data={data} close={() => setPopup(undefined)} send={send} />)}
  </div>;
}
