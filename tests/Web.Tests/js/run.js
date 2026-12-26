// What a page test has. Browser.cs imports this module and calls run(); everything a test does to the tab goes through the
// browser, one command at a time.
const tests = [];
const asked = new Map();
let waiting = 0;
const pending = () => waiting + asked.size;

// test(name, body): keeps the test under its name.
export const test = (name, body) => {
  tests.push({ name, body });
};

// Called by Browser.cs: runs the one test of the file, and gives its promise.
export async function run(file, name) {
  await import('./' + file);
  const found = tests.find((each) => each.name === name);
  if (!found) throw new Error(`${file} has no test named '${name}'.`);
  await found.body();
  // A key can finish during the wait, and a helper can start its own wait one turn late.
  const atEnd = pending();
  // A promise that nobody awaited is reported by the browser a turn later. Without this one, a check whose await was
  // forgotten on the last line passes.
  await new Promise((resolve) => setTimeout(resolve, 10));
  const afterWait = pending();
  if (atEnd > 0 || afterWait > 0) {
    throw new Error('The test ended before what it started. An await is missing.');
  }
}

// JSON gives {} for an element, a Set, a Map and a promise, and nothing for a function, so any two would look the same: refuse a value that is or
// holds an object that is neither an array nor a plain one. Plain is no prototype, or one that has none itself: an object of
// the page's frame has the frame's own Object.
function comparable(value) {
  if (value === null || (typeof value !== 'object' && typeof value !== 'function')) return;
  const prototype = Object.getPrototypeOf(value);
  if (!Array.isArray(value) && prototype !== null && Object.getPrototypeOf(prototype) !== null) {
    throw new Error(`equal cannot compare ${Object.prototype.toString.call(value)}`);
  }
  Object.values(value).forEach(comparable);
}

// Compares the two JSON texts, so 1 and '1' are not the same.
export function equal(actual, expected) {
  const got = JSON.stringify(actual), want = JSON.stringify(expected);
  comparable(actual);
  comparable(expected);
  if (got !== want) throw new Error(`got ${got}, expected ${want}`);
}

// Looks every 10 ms until condition() is true. Past the limit it says which condition never came.
// The condition is awaited. Without that one that gives a promise is taken for true at once: a promise itself is true.
export async function until(condition, limit = 5000) {
  const end = Date.now() + limit;
  waiting++;
  try {
    while (!await condition()) {
      if (Date.now() > end) throw new Error(`Never true: ${condition.toString()}`);
      await new Promise((resolve) => setTimeout(resolve, 10));
    }
  } finally {
    waiting--;
  }
}

// Puts the page at address in the body in place of whatever was there, and gives its window once it has loaded.
export function open(address, width = 800, height = 600) {
  const frame = document.createElement('iframe');
  frame.src = address;
  frame.style.cssText = `display: block; border: 0; width: ${width}px; height: ${height}px;`;
  document.body.replaceChildren(frame);
  return new Promise((resolve) => frame.addEventListener('load', () => resolve(frame.contentWindow)));
}

let nextId = 0;

// Browser.cs evaluates this once it has done what was asked. refusal is null, or the message of Edge's error.
globalThis.fromBrowser = (id, refusal) => {
  const { resolve, reject } = asked.get(id);
  asked.delete(id);
  if (refusal === null) resolve();
  else reject(new Error(refusal));
};

// browser(method, fields): one command to the page's own tab, as a promise that refuses with Edge's message.
export const browser = (method, fields = {}) => new Promise((resolve, reject) => {
  const id = nextId++;
  asked.set(id, { resolve, reject });
  globalThis.toBrowser(JSON.stringify({ id, method, fields }));
});

// The number Windows gives each named key.
const codes = { Backspace: 8, Tab: 9, Enter: 13, Escape: 27, PageUp: 33, PageDown: 34, End: 35, Home: 36,
  ArrowLeft: 37, ArrowUp: 38, ArrowRight: 39, ArrowDown: 40, Delete: 46, F2: 113, F4: 115 };
const heldKeys = { Alt: 1, Ctrl: 2, Shift: 8 };

export async function press(keyPress) {
  const parts = keyPress.split(/\+(?=.)/);
  const key = parts.pop();
  let modifiers = 0;
  for (const held of parts) {
    if (!(held in heldKeys)) throw new Error(`No such key: ${keyPress}`);
    modifiers += heldKeys[held];
  }
  // The trap: the code of another character is the number of another key. The code of '.' is 46, which is Delete, and the
  // code of '(' is 40, which is ArrowDown. With 0, Edge types the character from text.
  const code = codes[key] !== undefined ? codes[key]
    : key.length === 1 && (/[a-z0-9]/i.test(key) || key === ' ') ? key.toUpperCase().charCodeAt(0)
    : key.length === 1 ? 0 : null;
  if (code === null) throw new Error(`No such key: ${keyPress}`);
  // The first event carries the character when the key types something. Without that text, Enter does not press a button.
  const text = modifiers & 3 ? null : key.length === 1 ? key : key === 'Enter' ? '\r' : null;
  const event = { key, modifiers, windowsVirtualKeyCode: code };
  await browser('Input.dispatchKeyEvent', text === null ? { type: 'rawKeyDown', ...event } : { type: 'keyDown', text, ...event });
  await browser('Input.dispatchKeyEvent', { type: 'keyUp', ...event });
}

export const mouse = (type, x, y, more = {}) => browser('Input.dispatchMouseEvent', { type, x, y, ...more });

// Clicks the middle of the element.
export async function click(element) {
  const place = element.getBoundingClientRect();
  const x = place.x + place.width / 2, y = place.y + place.height / 2;
  await mouse('mouseMoved', x, y);
  await mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseReleased', x, y, { button: 'left', clickCount: 1 });
}
