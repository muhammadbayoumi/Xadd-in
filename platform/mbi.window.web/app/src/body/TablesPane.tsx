import { useLayoutEffect, useRef } from 'react';
import { on, post } from '../host';
import { Table } from './table/table';
import '../controls/input.css';
import '../looks/input.css';
import { putListOnBox } from '../controls/dropdown.js';
import '../controls/dropdown.css';
import '../controls/list.css';
import '../looks/list.css';
import './table/table.css';

// The tables of one page, each an empty element that a Table draws in. React only puts them there, in their order.
const open = new Map<string, Table>();

/** The table of that id that is on the page now. */
export const tableOf = (id: string) => open.get(id);

on('answer', (answer) => tableOf(answer.id)?.change(answer));

function Place({ page, id }: { page: string; id: string }) {
  const element = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => {
    const address = { page, table: id };
    const table = new Table(element.current!, {
      select: (cell) => post('select', { ...address, ...cell }),
      typed: (cell, text, edit, back) => post('typed', { ...address, ...cell, text, edit, back }),
      draft: (cell, text, open) => post('draft', { ...address, ...cell, text, open }),
    }, putListOnBox);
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
