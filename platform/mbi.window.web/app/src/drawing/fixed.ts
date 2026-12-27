// What keeps its size on the screen while a drawing is zoomed: a label with its words, or a mark. The window writes each
// as a group with its point, <g data-anchor="x y">, at its true size in millimetres (SceneSvg.cs).
import type { Measured } from './crowd';

const pixels = 96 / 25.4; // CSS px in a millimetre.
const margin = 16; // Free pixels on each side of the fitted drawing.
const leastShare = 0.5; // The words shrink the shapes to half of their own fit at most.
const rounds = 4;
const ascent = 2210 / 2048, descent = 514 / 2048; // Segoe UI's, in parts of the font's size.
const leastSize = 10; // A label with smaller letters, in pixels, is not drawn.

export type Place = { scale: number; x: number; y: number }; // Pixels per millimetre, and the millimetres at the centre.
export type Words = { x: number; y: number; left: number; top: number; right: number; bottom: number }; // Pixels from (x, y).
// words is null for a mark and for a label that is not drawn, and scale is the one the group is drawn at now.
export type Fixed = Measured & { group: SVGElement; x: number; y: number; words: Words | null; scale: number };

export function fixedIn(root: SVGElement): Fixed[] {
  return [...root.querySelectorAll<SVGElement>('g[data-anchor]')].map(group => {
    const [x, y] = group.dataset.anchor!.split(' ').map(Number);
    return { group, x: x!, y: y!, words: wordsOf(group, x!, y!), scale: 0 };
  });
}

export function keepSize(fixed: Fixed[], scale: number): void {
  for (const each of fixed) {
    if (each.scale === scale) continue; // The browser lays a group out again for the same text too.
    const { group, x, y } = each;
    group.setAttribute('transform', `translate(${x} ${y}) scale(${pixels / scale}) translate(${-x} ${-y})`);
    each.scale = scale;
  }
}

// The box round a label's words. A line runs from its x by its textLength, and is turned about its start.
function wordsOf(group: SVGElement, x: number, y: number): Words | null {
  const lines = [...group.querySelectorAll('text')];
  if (!lines.length) return null;
  const number = (line: Element, name: string) => Number(line.getAttribute(name));
  if (number(lines[0]!, 'font-size') * pixels < leastSize) {
    group.style.display = 'none';
    return null;
  }
  const corners = lines.flatMap(line => {
    const size = number(line, 'font-size'), length = number(line, 'textLength');
    const turn = Number(/^rotate\((\S+) /.exec(line.getAttribute('transform') ?? '')?.[1] ?? 0) * Math.PI / 180;
    return [[0, -ascent * size], [length, -ascent * size], [0, descent * size], [length, descent * size]].map(([across, down]) => ({
      x: (number(line, 'x') - x + across! * Math.cos(turn) - down! * Math.sin(turn)) * pixels,
      y: (number(line, 'y') - y + across! * Math.sin(turn) + down! * Math.cos(turn)) * pixels,
    }));
  });
  const xs = corners.map(corner => corner.x), ys = corners.map(corner => corner.y);
  return { x, y, left: Math.min(...xs), top: Math.min(...ys), right: Math.max(...xs), bottom: Math.max(...ys) };
}

// The view that shows the paper and all its words. It is the rule of LabelledFit.cs, which the page has a copy of so that a
// dragged edge never waits for the window. fixed.test.js and LabelledFitTests.cs hold both to the same numbers.
export function fit(paper: DOMRect, words: Words[], width: number, height: number, most: number): Place {
  const across = Math.max(1, width - 2 * margin), down = Math.max(1, height - 2 * margin);
  const first = Math.min(most, across / paper.width, down / paper.height);
  let place = { scale: first, x: paper.x + paper.width / 2, y: paper.y + paper.height / 2 };
  if (!words.length || across <= 1 || down <= 1) return place;
  // What is drawn at a scale, in pixels from the paper's own (0, 0).
  const drawn = (scale: number) => {
    let left = paper.left * scale, right = paper.right * scale, top = paper.top * scale, bottom = paper.bottom * scale;
    for (const word of words) {
      left = Math.min(left, word.x * scale + word.left);
      right = Math.max(right, word.x * scale + word.right);
      top = Math.min(top, word.y * scale + word.top);
      bottom = Math.max(bottom, word.y * scale + word.bottom);
    }
    return { left, right, top, bottom };
  };
  for (let round = 0; round < rounds; round++) {
    // The words stand out of the shapes by pixels that do not shrink: the shapes get what is left.
    const old = place.scale, all = drawn(old);
    const byWidth = (across - (all.right - all.left - paper.width * old)) / (paper.width * old);
    const byHeight = (down - (all.bottom - all.top - paper.height * old)) / (paper.height * old);
    const scale = Math.max(leastShare * first, Math.min(first, old * Math.min(byWidth, byHeight)));
    const now = drawn(scale);
    place = { scale, x: (now.left + now.right) / 2 / scale, y: (now.top + now.bottom) / 2 / scale };
  }
  return place;
}
