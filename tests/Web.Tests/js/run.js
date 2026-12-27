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

// Puts the page at address in the body in place of whatever was there, and gives its window once it has loaded. The page has
// the focus then: without it a key goes to this document, with no error and no trace in the page.
export function open(address, width = 800, height = 600) {
  const frame = document.createElement('iframe');
  frame.src = address;
  frame.style.cssText = `display: block; border: 0; width: ${width}px; height: ${height}px;`;
  document.body.replaceChildren(frame);
  return new Promise((resolve) => frame.addEventListener('load', () => {
    frame.contentWindow.focus();
    resolve(frame.contentWindow);
  }));
}

let nextId = 0;

// Browser.cs evaluates this once it has done what was asked. refusal is null, or the message of Edge's error.
globalThis.fromBrowser = (id, refusal, result) => {
  const { resolve, reject } = asked.get(id);
  asked.delete(id);
  if (refusal === null) resolve(result);
  else reject(new Error(refusal));
};

// browser(method, fields): one command to the page's own tab, as a promise that refuses with Edge's message.
export const browser = (method, fields = {}) => new Promise((resolve, reject) => {
  const id = nextId++;
  asked.set(id, { resolve, reject });
  globalThis.toBrowser(JSON.stringify({ id, method, fields }));
});

// The number Windows gives each named key.
const codes = { Backspace: 8, Tab: 9, Enter: 13, Escape: 27, PageUp: 33, PageDown: 34, End: 35, Home: 36, ArrowLeft: 37, ArrowUp: 38,
  ArrowRight: 39, ArrowDown: 40, Insert: 45, Delete: 46, ContextMenu: 93, Numpad0: 96, F2: 113, F4: 115, F6: 117, F10: 121 };
const heldKeys = {
  Alt: { bit: 1, key: 'Alt', code: 'AltLeft', windowsVirtualKeyCode: 18 },
  Ctrl: { bit: 2, key: 'Control', code: 'ControlLeft', windowsVirtualKeyCode: 17 },
  Shift: { bit: 8, key: 'Shift', code: 'ShiftLeft', windowsVirtualKeyCode: 16 },
};
// What is down now, as Edge writes it. Edge itself remembers no held key: every event has to say it.
let down = 0;

const keyEvent = (type, fields) => browser('Input.dispatchKeyEvent', { type, modifiers: down, ...fields });

// The names of held keys, or an error that says what was asked for.
function known(names, asked) {
  if (!names.every((name) => Object.hasOwn(heldKeys, name))) throw new Error(`No such key: ${asked}`);
  return names;
}

// Runs body with the keys down, and lets them up again in the other order, also when body fails.
async function keepDown(names, body) {
  const mine = [];
  // Counted as waiting: between two commands, as while body waits for a timer, nothing else tells of a forgotten await.
  waiting++;
  try {
    for (const name of names) {
      const { bit, ...key } = heldKeys[name];
      if (down & bit) continue;
      down |= bit;
      mine.unshift({ bit, key });
      await keyEvent('rawKeyDown', { ...key, location: 1 });
    }
    return await body();
  } finally {
    try {
      for (const { bit, key } of mine) {
        down &= ~bit;
        await keyEvent('keyUp', { ...key, location: 1 });
      }
    } finally {
      waiting--;
    }
  }
}

// hold('Shift', body): keeps one key or more ('Ctrl+Shift') down for every press, mouse and click of body, and gives what
// body gives.
export const hold = async (keys, body) => keepDown(known(keys.split('+'), keys), body);

// The code of the place a key has on the keyboard. A sign has none: its place is another one on each layout.
const placeOf = (key) => key.length > 1 ? key : /[a-z]/i.test(key) ? 'Key' + key.toUpperCase()
  : /[0-9]/.test(key) ? 'Digit' + key : key === ' ' ? 'Space' : '';

// press('Ctrl+Shift+z'): what a keyboard sends for it. A sign is given as it is typed: '(', not 'Shift+9'.
// times: a key kept down, which comes that often and goes up once. as: the letter another layout has on that key, so
// press('Ctrl+c', { as: 'ؤ' }) is Ctrl+C on an Arabic keyboard.
export async function press(keys, { times = 1, as } = {}) {
  const names = keys.split(/\+(?=.)/);
  const name = names.pop();
  known(names, keys);
  // The trap: the code of another character is the number of another key. The code of '.' is 46, which is Delete, and the
  // code of '(' is 40, which is ArrowDown. With 0, Edge types the character from text.
  const number = Object.hasOwn(codes, name) ? codes[name]
    : name.length === 1 && (/[a-z0-9]/i.test(name) || name === ' ') ? name.toUpperCase().charCodeAt(0)
    : name.length === 1 ? 0 : null;
  if (number === null) throw new Error(`No such key: ${keys}`);
  await keepDown(names, async () => {
    const key = as ?? (down & heldKeys.Shift.bit && /^[a-z]$/.test(name) ? name.toUpperCase() : name);
    const event = { key, code: placeOf(name), windowsVirtualKeyCode: number };
    // The event carries the character when the key types something. Without that text, Enter does not press a button.
    const text = down & (heldKeys.Alt.bit | heldKeys.Ctrl.bit) ? null : name.length === 1 ? key : name === 'Enter' ? '\r' : null;
    for (let time = 0; time < times; time++) {
      await keyEvent(text === null ? 'rawKeyDown' : 'keyDown', { ...event, ...(text !== null && { text }), autoRepeat: time > 0 });
    }
    await keyEvent('keyUp', event);
  });
}

// type(text): a press for each character. What no key types is refused before the first one: a control character, and a sign
// of two UTF-16 units such as an emoji.
export async function type(text) {
  for (const sign of text) {
    if (sign.length > 1 || /[\p{Cc}\p{Cs}]/u.test(sign)) throw new Error(`No key types ${JSON.stringify(sign)}`);
  }
  for (const sign of text) await press(sign);
}

// Edge answers insertText and imeSetComposition with success where nothing takes text, and the text is lost. So the focused
// element is looked at first, through the frame. Its selectionStart says nothing: a number box has none.
function takesText() {
  let focused = document.activeElement;
  while (focused?.contentDocument) focused = focused.contentDocument.activeElement;
  if (!focused?.matches(':read-write')) throw new Error('Nothing that takes text has the focus.');
}

// insert(text): the text comes at once and with no key, as from the emoji panel of Windows. It does not stand for typing:
// on a cell that opens its box on a keydown, nothing would come.
export async function insert(text) {
  takesText();
  await browser('Input.insertText', { text });
}

// compose(['k', 'か']): a character made in steps, with no keydown. The last step is taken, or given up with taken = false.
export async function compose(steps, taken = true) {
  takesText();
  for (const text of steps) await browser('Input.imeSetComposition', { text, selectionStart: text.length, selectionEnd: text.length });
  if (taken) await browser('Input.insertText', { text: steps.at(-1) });
  else await browser('Input.imeSetComposition', { text: '', selectionStart: 0, selectionEnd: 0 });
}

// setClipboard({ 'text/plain': …, 'text/html': … }): fills the clipboard of this Edge, and not the computer's. The page sees
// nothing of it. The next test of the class still finds what the last one left there, so each test fills it first.
export async function setClipboard(texts) {
  let copied = false;
  const fill = (event) => {
    for (const [kind, text] of Object.entries(texts)) event.clipboardData.setData(kind, text);
    event.preventDefault();
    copied = true;
  };
  document.addEventListener('copy', fill, { once: true });
  try {
    // Without the user's gesture execCommand gives false, and copies nothing.
    await browser('Runtime.evaluate', { expression: "document.execCommand('copy')", userGesture: true });
  } finally {
    document.removeEventListener('copy', fill);
  }
  if (!copied) throw new Error('Edge did not copy.');
}

// The plain text of the clipboard. The page must have the focus.
export async function clipboardText() {
  waiting++;
  try {
    await browser('Browser.grantPermissions', { permissions: ['clipboardReadWrite'] });
    return await navigator.clipboard.readText();
  } finally {
    waiting--;
  }
}

// One event of the mouse, with the keys that hold keeps down. What more says wins.
export const mouse = (type, x, y, more = {}) => browser('Input.dispatchMouseEvent', { type, x, y, modifiers: down, ...more });

// Clicks the middle of the element.
export async function click(element) {
  const place = element.getBoundingClientRect();
  const x = place.x + place.width / 2, y = place.y + place.height / 2;
  await mouse('mouseMoved', x, y);
  await mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseReleased', x, y, { button: 'left', clickCount: 1 });
}
