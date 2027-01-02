import type { BodyToPage, BodyToWindow } from './body/messages';
import type { FrameToPage, FrameToWindow } from './frame/messages';
import type { PaneToPage, PaneToWindow } from './pane/messages';

// The one door between the page and the window, and the only file that touches the object WebView2 gives the page. A
// message is one object: { t: <name>, v: 1, ...its own fields }. The page posts the object itself, never a JSON text.
declare global {
  interface Window {
    chrome: { webview: WebView };
  }

  interface WebView {
    postMessage(message: object): void;
    addEventListener(type: 'message', listener: (event: MessageEvent) => void): void;
  }
}

export const protocol = 1;
export const toWindow = [
  'ready', 'failed', 'picked', 'press', 'open', 'topic', 'drag', 'setting', 'select', 'draft',
  'typed', 'switch', 'add', 'delete', 'paste', 'fill', 'clear', 'undo', 'redo', 'choose', 'finished', 'detach', 'pin', 'itemCommand', 'projectSetup',
] as const;
export const toPage = [
  'theme', 'drawing', 'words', 'frame', 'widths', 'settings', 'record', 'topic', 'table', 'rows', 'answer',
  'go', 'pane', 'marked', 'caption', 'finish', 'findings', 'facts', 'pressed', 'standalone', 'pageBar', 'sketch', 'itemList',
] as const;
// Each lane writes the fields of its own messages in its own folder.
export interface ToWindow extends FrameToWindow, BodyToWindow, PaneToWindow {
  ready: { protocol: number };
  failed: { text: string; at: string };
}
export interface ToPage extends FrameToPage, BodyToPage, PaneToPage {
  pane: PaneToPage['pane'] & { firstGroup?: string };
  drawing: {
    room: PaneToPage['drawing']['room'];
    parts: (PaneToPage['drawing']['parts'][number] & {
      groupId?: string; groupTitle?: string; secondColumn?: boolean; main?: boolean; words?: string; ratio?: string;
    })[];
  };
  theme: { id: string; dark: boolean; contrast: boolean; values: Record<string, string> };
  words: { text: string };
}

/** A message of the window, whole as it came. */
export type Message = { [Name in keyof ToPage]: ToPage[Name] & { t: Name } }[keyof ToPage];

export function post<Name extends (typeof toWindow)[number]>(name: Name, fields: ToWindow[Name]): void {
  // Half a character, such as Excel's LEFT leaves of an emoji, can make the window refuse the whole message as no JSON text.
  const whole = Object.entries(fields).map(([field, value]) => [field, typeof value === 'string' ? value.toWellFormed() : value]);
  window.chrome.webview.postMessage({ t: name, v: protocol, ...Object.fromEntries(whole) });
}

// Each handler of a name, kept for the one listener below.
type Handler = (message: unknown) => void;
const handlers = new Map<string, Handler>();
let listening = false;

// What waits for the user to leave a cell, in its order: the page hears it then, as if the window had been later.
const held: Message[] = [];
// The look, the window's own buttons, the regions' places and a card that was asked for take nothing from an open cell.
// Finish itself closes the cell that holds the queue.
const passing = ['theme', 'caption', 'widths', 'settings', 'pageBar', 'finish'];
let mustWait: (message: Message) => boolean = () => false;
let typing = () => false;

/** From the first message that must wait on, all but those wait until no cell is open. */
export function holdBack(must: typeof mustWait, open: typeof typing) {
  mustWait = must;
  typing = open;
}

/** A cell was closed: what waited is heard with the next picture, after the cell's text has gone to the window. */
export const cellClosed = () => { if (held.length > 0) requestAnimationFrame(release); };

function release() {
  // A quick hand has opened the next one, which will be closed too.
  if (typing()) return;
  for (const message of held.splice(0)) {
    // One that fails keeps none of the others back, as where each comes by itself.
    try {
      hear(message);
    } catch (error) {
      reportError(error);
    }
  }
}

function hear(message: Message) {
  const handler = handlers.get(message.t);
  if (handler) handler(message);
  else post('failed', { text: `The page knows no message named '${message.t}'.`, at: 'host.ts' });
}

export function on<Name extends (typeof toPage)[number]>(name: Name, handler: (message: ToPage[Name]) => void): void {
  handlers.set(name, handler as Handler);
  if (listening) return;
  listening = true;
  // One listener for every name. A message goes to the handler of its name, whole as it came. One with no handler is
  // told to the window, which writes it to its log.
  window.chrome.webview.addEventListener('message', ({ data }) => {
    if (passing.includes(data.t) || (held.length === 0 && !mustWait(data))) return hear(data);
    held.push(data);
  });
}
