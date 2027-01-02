import { useLayoutEffect, useRef } from 'react';
import { Fold } from '../frame/Sidebar';
import { place } from '../place';
import { read } from '../drawing/drawing-view';
import type { ToPage } from '../host';
import { cellClosed, holdBack, on, post, protocol } from '../host';
import { changesBody, showLine, shownProject } from '../frame/PageRoom';
import type { Answer } from './messages';
import { fits, isBeforeAdd, nextEdit, received } from './table/edits';
import { Table } from './table/table';
import { changedDraft, confirmRecord, record, recordCells, recordGo } from './record/record';
import { drawn, dropKeys, leaving, rowGo } from './rowPress';
import { openMenu } from '../controls/menu.js';
import { RowMenu } from './table/rows';
import { ignoreSecondClick } from '../controls/held.js';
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

const editor = () => [...open.values()].find(table => table.editing);

let last: Table | undefined;
export const cursorTable = () => [...open.values()].find(table => table.focused) ?? editor() ?? last ?? open.values().next().value;

export function confirmCell(event?: KeyboardEvent) {
  // Restored drafts can be open in more than one table while a button has focus.
  const editing = [...open.values()].filter(table => table.editing);
  for (const table of editing) table.confirmCell(event);
  return confirmRecord() || editing.length > 0;
}

on('finish', ({ turn }) => {
  confirmCell();
  post('finished', { turn });
});

// The last undo or redo with no answer yet: 0 for none. What it does to the page can take away a cell that the user opened since, and
// then it waits for that cell.
let step = 0;
// The one whose rows go later, once Excel can be read: 0 for none.
let late = 0;
// The project of both. Its last answers do not come while another one is open.
let project = '';
holdBack(message => {
  if (project !== shownProject()) step = late = 0;
  const typing = (step > 0 || late > 0) && editor();
  if (!typing) return false;
  // Another page and another choice begin with one of these, and never come late.
  if ((message.t === 'frame' && changesBody(message)) || message.t === 'words' ||
      ((message.t === 'record' || message.t === 'table') && message.page !== typing.page)) return step > 0;
  return (message.t === 'table' || message.t === 'rows' || message.t === 'answer') && typing.losesCell(message);
}, () => editor() !== undefined);

on('go', (place) => {
  if (recordGo(place)) return dropKeys();
  const target = tableOf(place.table);
  if (!target || target.page !== place.page) return rowGo(place);
  // The window answers in order, so while Add waits for its answer this one is older than the press: the cursor is where the user put it.
  // An undo has a second answer where Excel is long in reading, and that one can come after Add's.
  if ([...open.values()].some(table => table.adding) || isBeforeAdd(place.edit)) return place.turn === undefined ? undefined : dropKeys();
  for (const table of open.values()) table.cancelGo();
  const typing = editor();
  // With no cell to go to it only gives the keyboard, and an open cell has it already.
  if (!place.column && typing) return;
  (typing ?? target).requestGo(() => {
    // Asked when the wait ends: who has typed a value since the undo has gone on, and the cursor stays with them.
    if (tableOf(place.table) !== target || [...open.values()].some(table => table.typedSince(place.edit))) return false;
    if (rowGo(place)) drawn(target, place.table);
    else target.go(place.row, place.column, place.stay);
    if (place.stay) hear(place.table);
    return true;
  }, place.stay, place.edit !== undefined);
});

on('answer', (answer: Answer) => {
  // A page that was loaded again and shows no table hears the highest number so.
  received(answer.edit);
  // The window takes them in their order, so a later one's answer says that nothing more comes for this one.
  if (answer.edit >= step) step = 0;
  if ('goes' in answer) late = answer.edit;
  else if (answer.edit === late) late = 0;
  if ('id' in answer) return recordCells(answer) || tableOf(answer.id)?.change(answer);
  if (!answer.says || (answer.state && answer.state !== 'refused')) return;
  if (!open.size) return showLine(answer.says);
  const tables = [...open.values()].filter(table => table.page === answer.page);
  (tables.find(table => table.focused) ?? tables[0])?.notice(answer.says, answer.state === 'refused');
});

document.addEventListener('keydown', event => {
  const { ctrlKey, shiftKey, keyCode, target } = event;
  if (!ctrlKey || event.altKey || event.metaKey || event.isComposing || event.defaultPrevented) return;
  if (keyCode !== 90 && (keyCode !== 89 || shiftKey)) return;
  if (editor()) return;
  if (target instanceof HTMLElement && (target.isContentEditable || target.closest('input, textarea, [role="textbox"]')) &&
      (!target.closest('.record .input') || changedDraft())) return;
  if (document.querySelector('[role="menu"]:popover-open, :popover-open [role="listbox"], dialog[open]')) return;
  event.preventDefault();
  project = shownProject();
  step = nextEdit();
  post(keyCode === 89 || shiftKey ? 'redo' : 'undo', { page: [...open.values()][0]?.page ?? record()?.record.page ?? '', project, edit: step });
});

// A press takes the text of an open cell, and the row that it makes moves what stands below. The browser then finds another element at
// the release, gives a button no click, and a second press lands on another row. Heard here before any table hears the press, so this
// is where the user saw what they pressed.
let pressed: { part: Element; seen: DOMRect } | undefined;
document.addEventListener('mousedown', ({ button: key, target }) => {
  const part = key === 0 && target instanceof Element && target.closest('.tables :is(button, td)');
  pressed = part ? { part, seen: part.getBoundingClientRect() } : undefined;
}, true);
// Whoever moves the page themself while they hold the button has left what they pressed.
document.addEventListener('wheel', () => { pressed = undefined; }, { capture: true, passive: true });
document.addEventListener('keydown', ({ key }) => {
  if (!['Shift', 'Control', 'Alt', 'Meta'].includes(key)) pressed = undefined;
}, true);
document.addEventListener('mouseup', ({ button: key, target, clientX, clientY, detail }) => {
  if (key !== 0 || !pressed) return;
  const { part, seen } = pressed, now = part.getBoundingClientRect();
  pressed = undefined;
  // A box can have come over the page since the press.
  if (!(target instanceof Element && target.closest('.tables'))) return;
  if (!part.isConnected || part.contains(target) || (now.top === seen.top && now.left === seen.left)) return;
  const inside = clientX >= seen.left && clientX < seen.right && clientY >= seen.top && clientY < seen.bottom;
  if (inside && part.matches('button')) part.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true, detail }));
  // The second press of a double one lands on what has come under the pointer.
  ignoreSecondClick(document);
}, true);

function Place({ page, id }: { page: string; id: string }) {
  const element = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => {
    const address = { page, table: id };
    const table = new Table(element.current!, page, {
      range: (name, rows, columns) => {
        const fields = { ...address, rows: rows.join(','), columns: columns.map(column => column.length + ':' + column).join('') };
        if (!fits(name, protocol, fields)) return false;
        post(name, { ...address, edit: nextEdit(), rows: fields.rows, columns: fields.columns });
        return true;
      },
      delete: rows => {
        const fields = { ...address, rows: rows.join(',') };
        if (!fits('delete', protocol, fields)) return false;
        post('delete', { ...address, edit: nextEdit(), rows: fields.rows });
        return true;
      },
      add: (row, edit) => post('add', { ...address, edit, row }),
      select: (cell) => {
        if (cell.here || cell.went) last = table;
        post('select', { ...address, ...cell });
      },
      typed: (cell, text, edit, back) => post('typed', { ...address, ...cell, text, edit, back }),
      draft: (cell, text, open) => post('draft', { ...address, ...cell, text, open }),
      closed: cellClosed,
      drawn: () => drawn(table, id),
      // The browser's clipboard is asked at each press, where the stand-in that a test puts in its place is taken: no test
      // reads, empties or fills the user's.
      copy: async text => { await navigator.clipboard.writeText(text); },
      line: showLine,
    }, putListOnBox, rowMenu);
    open.set(id, table);
    return () => {
      leaving(table);
      if (last === table) last = undefined;
      table.close();
      open.delete(id);
    };
  }, [page, id]);
  return <div ref={element} />;
}

// This place belongs to the window. Changing the page or replacing the picture keeps the fold.
type Overview = ToPage['sketch'] & { expanded: boolean };

function Picture({ sketch, expanded }: Overview) {
  const box = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => {
    if (!sketch || !box.current) return;
    const svg = read(sketch.svg);
    svg.setAttribute('role', 'img');
    svg.setAttribute('aria-label', sketch.says);
    box.current.replaceChildren(svg);
  }, [sketch, expanded]);
  if (!sketch) return null;
  return <section className="table-sketch">
    <Fold words={sketch.caption} open={expanded} onFold={() => update({ expanded: !expanded })} />
    {expanded && <div ref={box} onClick={({ target }) => {
      const part = target instanceof Element && target.closest('[data-entity]');
      if (!part) return;
      const link = sketch.links.find(item => item.entity === part.getAttribute('data-entity'));
      const table = link && tableOf(link.table);
      if (!table || !link) return;
      (editor() ?? table).requestGo(() => {
        if (tableOf(link.table) !== table) return false;
        table.go(link.row, link.column);
        return true;
      });
    }} />}
  </section>;
}

const [Sketch, update] = place<Overview>({ sketch: null, expanded: true }, Picture);
on('sketch', ({ sketch }) => update({ sketch }));

export function TablesPane({ page, tables }: { page: string; tables: string[] }) {
  return <div className="tables" onScroll={({ currentTarget }) => currentTarget.toggleAttribute('data-scrolled', currentTarget.scrollTop > 0)}>
    <Sketch />
    {tables.map((id) => <Place key={`${page}/${id}`} page={page} id={id} />)}
  </div>;
}
