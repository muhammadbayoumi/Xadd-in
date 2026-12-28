import { on } from '../host';
import type { ToPage } from '../host';
import type { Table } from './table/table';
import type { Cell } from './table/selection';

type Destination = ToPage['go'];
interface Waiting {
  turn: number;
  button: number;
  source: Table;
  target?: Table;
  cell: Cell;
  keys: (KeyboardEvent | string)[];
  // A frame for this press can replace the source before the window names the cell.
  moving?: boolean;
  destination?: Destination;
}

let waiting: Waiting | undefined;
let turn = 0;

export function waitForRow(source: Table, button: number) {
  const cell = source.tellCursor();
  if (!cell) return;
  waiting = { turn: ++turn, source, button, cell, keys: [] };
  return turn;
}

export function rowFrame(frame: ToPage['frame'], changed: boolean) {
  if (!waiting) return;
  if (frame.rowTurn === waiting.turn) waiting.moving = true;
  else if (changed) waiting = undefined;
}

export function leaving(table: Table) {
  if (waiting?.target === table || (waiting?.source === table && !waiting.moving)) waiting = undefined;
}

/** Forgets the press and its keys, where no table can take them any more. */
export function dropKeys() { waiting = undefined; }

window.addEventListener('mousedown', dropKeys, true);
window.addEventListener('keydown', event => {
  if (!waiting || event.isComposing || event.altKey || event.metaKey) return;
  // A question that opened meanwhile has the keyboard, and no cell can get it.
  if (document.querySelector('dialog[open]')) return dropKeys();
  const { key, code, ctrlKey, shiftKey, keyCode, repeat } = event;
  // Let the browser deliver paste with the clipboard as it is now. Other frame shortcuts still work.
  if (ctrlKey && ![65, 89, 90].includes(keyCode) && !key.startsWith('Arrow') && key !== 'Enter') return;
  if (shiftKey && key === 'Insert') return;
  if ([...key].length !== 1 && !['Enter', 'Tab', 'Escape', 'Delete', 'Backspace', 'Home', 'End', 'PageUp', 'PageDown', 'F2', 'F4'].includes(key)
      && !key.startsWith('Arrow')) return;
  event.preventDefault();
  event.stopImmediatePropagation();
  // Native undo history belongs to the old input. Never apply it to the next one.
  if (ctrlKey && (key === 'Enter' || keyCode === 89 || keyCode === 90)) return;
  waiting.keys.push(new KeyboardEvent('keydown', { key, code, ctrlKey, shiftKey, keyCode, repeat, cancelable: true }));
}, true);

window.addEventListener('paste', event => {
  if (!waiting) return;
  event.preventDefault();
  event.stopImmediatePropagation();
  const text = event.clipboardData?.getData('text/plain');
  if (text && !/[\r\n\t]/.test(text) && text.length <= 32767) waiting.keys.push(text);
}, true);

function deliver(table: Table, cell: Cell) {
  if (!waiting || !table.atCell(cell.row, cell.column)) return;
  const { keys } = waiting;
  waiting = undefined;
  for (const key of keys) table.replay(key);
}

on('pressed', ({ button, turn }) => {
  if (!waiting || waiting.button !== button || (turn !== undefined && waiting.turn !== turn)) return;
  const { source, cell, keys } = waiting;
  if (!keys.length || !source.connected) { waiting = undefined; return; }
  waiting.target = source;
  if (!source.atCell(cell.row, cell.column)) source.go(cell.row, cell.column);
  deliver(source, cell);
});

// A go can arrive while the destination has only its empty place in the page.
export function rowGo(place: Destination) {
  if (!waiting || place.stay || place.edit !== undefined) return;
  if (place.turn !== undefined && place.turn !== waiting.turn) return;
  // The table alone gets the keyboard, so no cell takes the keys and nothing else ends the wait.
  if (!place.column) { waiting = undefined; return; }
  waiting.moving = true;
  waiting.destination = place;
  return true;
}

export function drawn(table: Table, id: string) {
  if (!waiting) return;
  const { destination, target, cell } = waiting;
  if (destination ? destination.page !== table.page || destination.table !== id : target !== table) return;
  const spot = destination ?? cell;
  // It says why it has no rows, or has no such column: the cell will not come, and every key would be held for good.
  if (table.lacks(spot.column)) return dropKeys();
  waiting.target = table;
  if (!table.atCell(spot.row, spot.column)) table.go(spot.row, spot.column);
  deliver(table, spot);
}
