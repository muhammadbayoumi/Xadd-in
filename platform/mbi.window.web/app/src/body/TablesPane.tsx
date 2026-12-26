import { useLayoutEffect, useRef } from 'react';
import { Table } from './table/table';
import './table/table.css';

// The tables of one page, each an empty element that a Table draws in. React only puts them there, in their order.
const open = new Map<string, Table>();

/** The table of that id that is on the page now. */
export const tableOf = (id: string) => open.get(id);

function Place({ id }: { id: string }) {
  const element = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => {
    const table = new Table(element.current!);
    open.set(id, table);
    return () => {
      table.close();
      open.delete(id);
    };
  }, [id]);
  return <div ref={element} />;
}

export function TablesPane({ page, tables }: { page: string; tables: string[] }) {
  return <div className="tables">{tables.map((id) => <Place key={`${page}/${id}`} id={id} />)}</div>;
}
