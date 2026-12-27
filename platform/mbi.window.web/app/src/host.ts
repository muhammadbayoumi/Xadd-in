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
  'ready', 'failed', 'picked', 'press', 'open', 'drag', 'setting', 'select', 'draft',
  'typed', 'add', 'delete', 'paste', 'fill', 'clear', 'undo', 'redo', 'choose',
] as const;
export const toPage = [
  'theme', 'drawing', 'words', 'frame', 'widths', 'settings', 'table', 'rows', 'answer',
  'go', 'pane', 'marked', 'caption',
] as const;
// Each lane writes the fields of its own messages in its own folder.
export interface ToWindow extends FrameToWindow, BodyToWindow, PaneToWindow {
  ready: { protocol: number };
  failed: { text: string; at: string };
}
export interface ToPage extends FrameToPage, BodyToPage, PaneToPage {
  theme: { id: string; dark: boolean; contrast: boolean; values: Record<string, string> };
  words: { text: string };
}

export function post<Name extends (typeof toWindow)[number]>(name: Name, fields: ToWindow[Name]): void {
  // Half a character, such as Excel's LEFT leaves of an emoji, can make the window refuse the whole message as no JSON text.
  const whole = Object.entries(fields).map(([field, value]) => [field, typeof value === 'string' ? value.toWellFormed() : value]);
  window.chrome.webview.postMessage({ t: name, v: protocol, ...Object.fromEntries(whole) });
}

// Each handler of a name, kept for the one listener below.
type Handler = (message: unknown) => void;
const handlers = new Map<string, Handler>();
let listening = false;

export function on<Name extends (typeof toPage)[number]>(name: Name, handler: (message: ToPage[Name]) => void): void {
  handlers.set(name, handler as Handler);
  if (listening) return;
  listening = true;
  // One listener for every name. A message goes to the handler of its name, whole as it came. One with no handler is
  // told to the window, which writes it to its log.
  window.chrome.webview.addEventListener('message', ({ data }) => {
    const handler = handlers.get(data.t);
    if (handler) handler(data);
    else post('failed', { text: `The page knows no message named '${data.t}'.`, at: 'host.ts' });
  });
}
