import type { FrameButton, FrameToPage } from './messages';
import { pressButton } from './press';
import { confirmCell, focusedTable } from '../body/TablesPane';

// Every button of the frame that a key can press, wherever it stands. Of the projects, the open one's alone.
function buttonsOf(frame: FrameToPage['frame']): (FrameButton | null)[] {
  const { page, open } = frame, start = page?.start;
  return [
    ...(page ? [page.main, ...page.more, page.export, ...(page.export?.others ?? []), ...page.banners.flatMap(({ actions }) => actions)] : []),
    ...(start ? [...start.actions, ...(start.choice?.items ?? [])] : []),
    ...(page?.projects ? [page.projects.open, page.projects.add] : []),
    ...frame.status.map(({ action }) => action),
    ...(frame.projects.find(({ id }) => id === open?.project)?.menu ?? []).flatMap(({ buttons }) => buttons),
    ...frame.top, ...(frame.keys ?? []), ...(frame.account?.menu ?? []).flatMap(({ buttons }) => buttons),
    frame.back, frame.forward, frame.sidebar, frame.sidePane, ...(frame.move ?? []),
  ];
}

const places: Record<string, string> = { ',': 'Comma', '.': 'Period', '\\': 'Backslash' };

// Whether the event is this shortcut. A letter counts by what it types when that is a to z, and otherwise by its place on the
// keyboard, as in controls/menu.js: so it works where the key types an Arabic letter. A digit and a sign go by their place,
// since with Shift they type something else. AltGr comes as Ctrl and Alt, and is neither.
function isKey(event: KeyboardEvent, shortcut: string) {
  const held = shortcut.split(/\+(?=.)/), name = held.pop()!;
  // A row's own key is heard by its menu alone.
  if (held.length === 0 && (name.length === 1 || name === 'Backspace')) return false;
  if (event.ctrlKey !== held.includes('Ctrl') || event.shiftKey !== held.includes('Shift') || event.altKey !== held.includes('Alt')) return false;
  if (event.metaKey) return false;
  if (name === 'Enter' && event.code === 'NumpadEnter') return true;
  const letter = /^[a-z]$/i.test(name);
  if (letter && /^[a-z]$/i.test(event.key)) return event.key.toLowerCase() === name.toLowerCase();
  return event.code === (letter ? `Key${name.toUpperCase()}` : /^[0-9]$/.test(name) ? `Digit${name}` : places[name] ?? name);
}

// Hears the keys of the whole page, and presses the button of the last frame that has the key. A key that is a shortcut is
// always taken from the browser, which has a Ctrl+S of its own.
export function hearShortcuts(page: Document, last: () => FrameToPage['frame'] | null) {
  page.addEventListener('keydown', (event) => {
    const frame = last(), button = frame && buttonsOf(frame).find((each) => each !== null && each.key !== null && isKey(event, each.key));
    if (!button) return;
    event.preventDefault();
    const enter = button.key === 'Ctrl+Enter';
    if (enter) event.stopPropagation();
    if (event.repeat || event.isComposing || page.querySelector('.menu:popover-open, dialog[open]')) return;
    // The value can enable the action. The window checks the button again after answering the edit.
    const table = enter ? focusedTable() : undefined;
    const edited = enter && confirmCell(event);
    if (button.on || edited) {
      if (button.confirm === null) table?.waitForRowPress();
      pressButton(button, !!table || edited);
    }
  }, { capture: true });
}
