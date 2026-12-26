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
export const toWindow = ['ready', 'failed', 'picked'] as const;
export const toPage = ['theme', 'drawing', 'words'] as const;
export interface ToWindow {
  ready: { protocol: number };
  failed: { text: string; at: string };
  picked: { entity: string };
}
export interface ToPage {
  theme: { id: string; dark: boolean; contrast: boolean; values: Record<string, string> };
  drawing: { caption: string; svg: string };
  words: { text: string };
}

export function post<Name extends (typeof toWindow)[number]>(name: Name, fields: ToWindow[Name]): void {
  window.chrome.webview.postMessage({ t: name, v: protocol, ...fields });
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
