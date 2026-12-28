import { useId, useLayoutEffect, useRef } from 'react';
import { ask } from '../controls/card.js';
import { post } from '../host';
import { place } from '../place';
import type { FrameButton, FrameToPage, WindowQuestion } from './messages';
import { focusRoom, showLine } from './PageRoom';

type Request = WindowQuestion & { button?: FrameButton };
let open: { request: Request; close: () => void } | null = null;
// The window's question answered last, by the first of its numbers, which never comes back. A frame written before its answer can come after it.
let answered = 0;

function Card({ request }: { request: Request }) {
  const card = useRef<HTMLDialogElement>(null), title = useId(), message = useId();
  const { title: asks, text, answers, button } = request;
  useLayoutEffect(() => {
    // The card leaves the page before the yes goes, so a double click is one yes.
    const close = ask(card.current!, (answer, returned) => {
      show({ request: null });
      if (!returned) focusRoom();
      if (button && answer !== 'action') return;
      if (!button) answered = answers[0].press;
      const choice = answers.find(each => each.answer === answer);
      if (choice) post('press', { button: choice.press, confirmed: !!button });
    });
    if (close !== null) open = { request, close };
    return () => {
      open = null;
      close?.();
    };
  }, []);
  return <dialog className="card" role="alertdialog" ref={card} aria-labelledby={title} aria-describedby={text === null ? undefined : message}
    onKeyDown={event => {
      // A native Escape can dismiss both dialogs when Settings lies underneath.
      if (button || event.key !== 'Escape' || event.nativeEvent.isComposing) return;
      event.preventDefault();
      event.currentTarget.querySelector<HTMLButtonElement>('[data-answer=cancel]')!.click();
    }}>
    <h2 id={title} dir="auto">{asks}</h2>
    {text !== null && <div className="card-message" id={message} dir="auto">{text}</div>}
    <div className="card-answers">
      {answers.map(({ answer, label }) => {
        const action = answer === 'action' ? button : undefined;
        const kind = answer === 'cancel' ? 'quiet' : answer === 'second' ? undefined : action?.emphasis === 'destructive' ? 'danger' : 'main';
        return <button key={answer} className="button" data-kind={kind} data-answer={answer} data-tip={action ? '' : undefined}
          aria-disabled={action?.on === false || undefined} aria-description={action?.why ?? undefined}><span dir="auto">{label}</span></button>;
      })}
    </div>
  </dialog>;
}

const [Part, show] = place<{ request: Request | null }>({ request: null }, ({ request }) =>
  request && <Card key={request.answers[0].press} request={request} />);
// It stands outside the page's column: an expanded pane hides that, and a dialog inside it with it.
export const Question = Part;

// Opens the card of a button that asks first. While one is open nothing behind it can be pressed, by a key too: shortcuts.ts.
export function askFirst(button: FrameButton) {
  showLine(null);
  showButton(button);
}

function showButton(button: FrameButton) {
  const { title, text, label } = button.confirm!;
  show({ request: { button, title, text, answers: [
    { answer: 'cancel', press: button.press, label: 'Cancel' }, { answer: 'action', press: button.press, label },
  ] } });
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
  if (frame.ask && frame.ask.answers[0].press === answered) return;
  if (frame.ask) {
    if (open?.request.button) open.close();
    showLine(null);
    return show({ request: frame.ask });
  }
  if (open === null) return;
  const { request: { button }, close } = open;
  const now = button && find(frame, button.press);
  if (now) return showButton(now);
  close();
  show({ request: null });
  if (document.activeElement === document.body) focusRoom();
  if (button) showLine(`“${button.label}” is no longer available, so its question was closed.`);
}
