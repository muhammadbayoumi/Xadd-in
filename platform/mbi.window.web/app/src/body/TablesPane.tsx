import { useLayoutEffect, useRef } from 'react';
import { on, post } from '../host';
import { Table } from './table/table';
import { openMenu } from '../controls/menu.js';
import { RowMenu } from './table/rows';
import '../controls/menu.css';
import '../looks/menu.css';
import '../controls/button.css';
import '../controls/input.css';
import '../looks/input.css';
import { putListOnBox } from '../controls/dropdown.js';
import '../controls/dropdown.css';
import '../controls/list.css';
import '../looks/list.css';
import './table/table.css';

// The tables of one page, each an empty element that a Table draws in. React only puts them there, in their order.
const open = new Map<string, Table>();
const rowMenu = new RowMenu(openMenu);

/** The table of that id that is on the page now. */
export const tableOf = (id: string) => open.get(id);

let hear: (table: string) => void = () => {};

/** Tells one listener of each table whose cursor went where a press on a drawing asked. */
export const onStayed = (listener: (table: string) => void) => { hear = listener; };

on('go', (place) => {
  const target = tableOf(place.table);
  if (!target || target.page !== place.page) return;
  for (const table of open.values()) table.cancelGo();
  const editor = [...open.values()].find(table => table.editing);
  (editor ?? target).requestGo(() => {
    if (tableOf(place.table) !== target) return;
    target.go(place.row, place.column, place.stay);
    if (place.stay) hear(place.table);
  }, place.stay);
});

on('answer', (answer) => tableOf(answer.id)?.change(answer));

function Place({ page, id }: { page: string; id: string }) {
  const element = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => {
    const address = { page, table: id };
    const table = new Table(element.current!, page, {
      delete: (edit, rows) => post('delete', { ...address, edit, rows }),
      add: () => post('add', address),
      select: (cell) => post('select', { ...address, ...cell }),
      typed: (cell, text, edit, back) => post('typed', { ...address, ...cell, text, edit, back }),
      draft: (cell, text, open) => post('draft', { ...address, ...cell, text, open }),
    }, putListOnBox, rowMenu);
    open.set(id, table);
    return () => {
      table.close();
      open.delete(id);
    };
  }, [page, id]);
  return <div ref={element} />;
}

export function TablesPane({ page, tables }: { page: string; tables: string[] }) {
  return <div className="tables">{tables.map((id) => <Place key={`${page}/${id}`} page={page} id={id} />)}</div>;
}
