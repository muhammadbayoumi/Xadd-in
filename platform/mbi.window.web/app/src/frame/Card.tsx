import { useId, useLayoutEffect, useRef } from 'react';
import { ask } from '../controls/card.js';
import { post } from '../host';
import { place } from '../place';
import type { FrameButton, FrameToPage } from './messages';
import { focusRoom, showLine } from './PageRoom';

// The card that is open: its button, and what closes it with no answer.
let open: { button: FrameButton; close: () => void } | null = null;

function Card({ button }: { button: FrameButton }) {
  const card = useRef<HTMLDialogElement>(null), title = useId(), message = useId();
  useLayoutEffect(() => {
    // The card leaves the page before the yes goes, so a double click is one yes.
    const close = ask(card.current!, (answer, returned) => {
      show({ button: null });
      if (!returned) focusRoom();
      if (answer === 'action') post('press', { button: button.press, confirmed: true });
    });
    if (close !== null) open = { button, close };
    return () => {
      open = null;
      close?.();
    };
  }, []);
  const { title: asks, text, label } = button.confirm!;
  return <dialog className="card" role="alertdialog" ref={card} aria-labelledby={title} aria-describedby={text === null ? undefined : message}>
    <h2 id={title} dir="auto">{asks}</h2>
    {text !== null && <div className="card-message" id={message} dir="auto">{text}</div>}
    <div className="card-answers">
      <button className="button" data-kind="quiet" data-answer="cancel">Cancel</button>
      <button className="button" data-kind={button.emphasis === 'destructive' ? 'danger' : 'main'} data-answer="action" data-tip=""
        aria-disabled={!button.on || undefined} aria-description={button.why ?? undefined}><span dir="auto">{label}</span></button>
    </div>
  </dialog>;
}

const [Part, show] = place<{ button: FrameButton | null }>({ button: null }, ({ button }) => button && <Card key={button.press} button={button} />);
// It stands outside the page's column: an expanded pane hides that, and a dialog inside it with it.
export const Question = Part;

// Opens the card of a button that asks first. While one is open nothing behind it can be pressed, by a key too: shortcuts.ts.
export function askFirst(button: FrameButton) {
  showLine(null);
  show({ button });
}

// The button of that number, wherever in the message it stands: so a place that comes later counts by itself.
function find(part: unknown, press: number): FrameButton | null {
  if (typeof part !== 'object' || part === null) return null;
  if ('press' in part && part.press === press) return part as FrameButton;
  for (const each of Object.values(part)) {
    const found = find(each, press);
    if (found !== null) return found;
  }
  return null;
}

// A new frame, after everything else has drawn it. The card stays while its button is there, on or off. A number that has gone
// never comes back, so the same words under another number are another question.
export function tellCard(frame: FrameToPage['frame']) {
  if (open === null) return;
  const { button, close } = open, now = find(frame, button.press);
  if (now !== null) return show({ button: now });
  close();
  show({ button: null });
  if (document.activeElement === document.body) focusRoom();
  showLine(`“${button.label}” is no longer available, so its question was closed.`);
}
