import { press } from './run.js';

// How long the page takes over a key: from the key's own time to the painted frame, on the page's own clock. The runner's
// document has another clock, and a key takes over 100 ms on its way through the runner.

const held = ['Shift', 'Control', 'Alt', 'Meta'];

// Presses each key and gives the milliseconds of each. A key is waited for before the next one: a slow one would be counted
// in the next one's time.
export async function keyTimes(page, keys) {
  const times = [];
  for (const key of keys) {
    let listen;
    const painted = new Promise((resolve) => {
      listen = (event) => {
        if (held.includes(event.key)) return;
        page.removeEventListener('keydown', listen, true);
        page.requestAnimationFrame(() => {
          // The message comes after the browser has worked out styles and places, and painted.
          const { port1, port2 } = new page.MessageChannel();
          port1.onmessage = () => {
            port1.close();
            resolve(page.performance.now() - event.timeStamp);
          };
          port2.postMessage(null);
        });
      };
      page.addEventListener('keydown', listen, true);
    });
    await press(key);
    times.push(await painted);
  }
  return times;
}

const times = (key, count) => Array.from({ length: count }, () => key);

// The 20 keys of a round, over the whole of a table.
export const round = ['Ctrl+Home', ...times('ArrowDown', 5), ...times('ArrowRight', 3), ...times('PageDown', 3), 'Ctrl+End', ...times('PageUp', 3),
  ...times('Shift+ArrowDown', 2), 'End', 'Home'];

// Three rounds, and the best of the three times of each key. A busy computer slows another key each time, and a slow table
// the same key in all three.
export async function bestTimes(page) {
  const rounds = [];
  for (let each = 0; each < 3; each++) rounds.push(await keyTimes(page, round));
  return { rounds, best: round.map((_, at) => Math.min(...rounds.map((one) => one[at]))) };
}
