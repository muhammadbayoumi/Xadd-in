import { browser, open } from './run.js';

// What a test of the built page has, beside what run.js gives. The page is the built one, with its real policy, and in place
// of the object WebView2 gives the page there is a stand-in that keeps what the page posts.

// A stand-in for the object WebView2 gives the page. It is sent as text and runs in the page before the page's own script, so
// it stands alone and keeps nothing from here.
function webview() {
  const sent = [];
  const port = new EventTarget();
  port.postMessage = (message) => {
    sent.push(JSON.parse(JSON.stringify(message)));
  };
  window.sent = sent;
  window.chrome = { webview: port };
  // A real EventTarget, as WebView2 is: an error in a handler then becomes the page's own error event, and is not thrown
  // into the test that spoke.
  window.say = (message) => port.dispatchEvent(new MessageEvent('message', { data: message }));
}

// Opens the built page, width by height, and gives its window. Each call opens a new page, with a new and empty sent.
export async function openPage(width, height) {
  await browser('Page.addScriptToEvaluateOnNewDocument', { source: `(${webview})()` });
  return open('/index.html', width, height);
}

// A test that makes the page fail on purpose calls this right after openPage, before the failure: the runner fails a test
// whenever the tab reports an error that nobody handled, the page's own errors too. The page's own two listeners still run.
export function expectFailures(page) {
  const handled = (event) => event.preventDefault();
  page.addEventListener('error', handled);
  page.addEventListener('unhandledrejection', handled);
}
