import { fit, fixedIn, keepSize } from './fixed';
import type { Fixed, Place, Words } from './fixed';
import { crowd } from './crowd';

export interface Band {
  x: string;
  y: string;
  width: string;
  height: string;
}

const step = 1.2; // Magnification per notch or key press.
const panStep = 48; // Pixels moved by Ctrl and an arrow.
const maximum = 20; // Most pixels per millimetre of a sheet. Any other drawing says its own.
const dragDistance = 4; // Pixels from the press before a drag starts.
const reach = 4; // Pixels from a shape's ink that still pick it.
const notch = 120; // wheelDeltaY of one notch, independent of the lines per notch.
const many = 500; // The most groups that are put in the page at once. More of them wait for the next frame.

type Shape = SVGPathElement | SVGTextElement;
const shapes = (svg: SVGSVGElement) => svg.querySelectorAll<Shape>('path[data-entity], text[data-entity]');

// Check the whole drawing while it is still in a detached XML document.
export function read(text: string): SVGSVGElement {
  const svg = new DOMParser().parseFromString(text, 'image/svg+xml').documentElement;
  if (!(svg instanceof SVGSVGElement)) throw new Error('The drawing is not an <svg>.');
  const allowed = ['svg', 'g', 'clipPath', 'path', 'text'];
  for (const node of [svg, ...svg.querySelectorAll('*')]) {
    if (node.namespaceURI !== svg.namespaceURI || !allowed.includes(node.localName)) {
      throw new Error(`A drawing may not hold <${node.localName}>.`);
    }
    for (const name of node.getAttributeNames()) {
      if (/^on/i.test(name)) throw new Error(`A drawing may not hold ${name}.`);
    }
  }
  return svg;
}

// The text cut before each group that keeps its size and before its end, and whether a piece is such a group and no more: one <g
// and one </g>, at its two ends.
const cut = (text: string) => text.split(/(?=<g data-anchor=|<\/svg>$)/);
const whole = (piece: string) => piece.lastIndexOf('<g') === 0 && piece.indexOf('</g>') === piece.length - 4;

// Measure in the shape's own coordinates, including when the text is turned.
function distance(shape: Shape, point: DOMPoint, px: number, width: number, filled: boolean): number {
  const local = point.matrixTransform(shape.getScreenCTM()!.inverse());
  if (shape instanceof SVGTextElement) {
    const box = shape.getBBox();
    const dx = Math.max(box.x - local.x, 0, local.x - box.x - box.width);
    const dy = Math.max(box.y - local.y, 0, local.y - box.y - box.height);
    return Math.ceil(Math.hypot(dx, dy) / px);
  }
  if (filled && shape.isPointInFill(local)) return 0;
  // A fill with no line of its own is as near as its edge. Count the gaps in a dashed line. Restore the original before
  // the next paint.
  try {
    shape.style.strokeDasharray = 'none';
    for (let by = 0; by <= reach; by++) {
      shape.style.strokeWidth = `${width + 2 * by * px}px`;
      if (shape.isPointInStroke(local)) return by;
    }
    return Infinity;
  } finally {
    shape.removeAttribute('style');
  }
}

function entityAt(svg: SVGSVGElement, point: DOMPoint): string {
  let highest = -Infinity, nearest = Infinity, entity = '';
  for (const shape of shapes(svg)) {
    const style = getComputedStyle(shape);
    const width = style.stroke === 'none' ? 0 : parseFloat(style.strokeWidth);
    const filled = style.fill !== 'none';
    if (!width && !filled) continue;
    const rect = shape.getBoundingClientRect();
    if (!rect.width && !rect.height) continue; // A label that is not drawn.
    // A pixel in the shape's own coordinates. What keeps its size has its own, and a turned text shares it between a and b.
    const { a, b } = shape.getScreenCTM()!;
    const px = 1 / Math.hypot(a, b);
    const extra = reach + width / (2 * px);
    if (point.x < rect.left - extra || point.x > rect.right + extra ||
        point.y < rect.top - extra || point.y > rect.bottom + extra) continue;
    const by = distance(shape, point, px, width, filled);
    if (by > reach) continue;
    // The layer the window put first wins. In one layer every line beats a wash, and at equal distances the last shape is
    // on top.
    const hit = Number(shape.dataset.hit ?? 0);
    const rank = filled && Number(style.fillOpacity) < 1 ? by + reach + 1 : by;
    if (hit > highest || (hit === highest && rank <= nearest)) {
      highest = hit;
      nearest = rank;
      entity = shape.dataset.entity!;
    }
  }
  return entity;
}

// The room of a stroke that lies across the page, to the nearest one that lies over or under it. The turns of a spiral meet at
// their ends, so it is measured between their centres, the dashed returns among them. A spiral's last turn can be a short one.
// Read the geometry together once, before either copy enters the drawing.
function spacing(selected: Shape[]): Map<Shape, number> {
  const lines: { shape: Shape, centre: number, left: number, right: number }[] = [];
  const gaps = new Map<Shape, number>();
  for (const shape of selected) {
    if (!(shape instanceof SVGPathElement) || !shape.hasAttribute('stroke') || shape.closest('[data-anchor]')) continue;
    const { x, y, width, height } = shape.getBBox();
    if (width <= height) continue;
    lines.push({ shape, centre: y + height / 2, left: x, right: x + width });
  }
  lines.sort((a, b) => a.centre - b.centre);
  lines.forEach((line, i) => {
    let over = i - 1;
    while (over >= 0 && (lines[over]!.left >= line.right || line.left >= lines[over]!.right)) over--;
    const above = lines[over];
    if (!above) return;
    const gap = line.centre - above.centre;
    gaps.set(above.shape, Math.min(gaps.get(above.shape) ?? Infinity, gap));
    gaps.set(line.shape, gap);
  });
  return gaps;
}

function mark(svg: SVGSVGElement, selected: Shape[], layer: 'halo' | 'ink', gaps: Map<Shape, number>): SVGElement {
  const group = document.createElementNS(svg.namespaceURI, 'g') as SVGGElement;
  group.setAttribute('class', 'mark ' + layer);
  // Share the copies of the enclosing groups, including their clipping paths.
  const groups = new Map<Element, Element>([[svg, group]]);
  function copyGroup(original: Element): Element {
    const existing = groups.get(original);
    if (existing) return existing;
    const copy = original.cloneNode(false) as Element;
    copyGroup(original.parentElement!).append(copy);
    groups.set(original, copy);
    return copy;
  }
  for (const shape of selected) {
    if (shape.getAttribute('fill') === 'var(--drawing-paper)') continue;
    if (layer === 'halo' && shape instanceof SVGTextElement && !shape.parentElement!.dataset.short) continue;
    const copy = shape.cloneNode(true) as Shape;
    copy.removeAttribute('data-entity');
    const style = getComputedStyle(shape);
    copy.style.setProperty('--own', style.stroke === 'none' ? '0px' : style.strokeWidth);
    const gap = gaps.get(shape);
    if (gap !== undefined) {
      copy.classList.add('spaced');
      copy.style.setProperty('--gap', `${gap}px`);
    }
    if (style.fill !== 'none' && Number(style.fillOpacity) === 1) copy.classList.add('solid');
    copyGroup(shape.parentElement!).append(copy);
  }
  return group;
}

export class DrawingView {
  private svg: SVGSVGElement | null = null;
  private paper = new DOMRect();
  private most = maximum;
  private words: Words[] = [];
  private pieces: string[] = []; // Of the drawing's text, as cut has them.
  private originals: Fixed[] = []; // One for each piece but the first and the last.
  private fixed: Fixed[] = []; // With the copies in the marks.
  private place: Place | null = null; // Millimetres at the centre, or null for fit.
  private scale = 1; // Drawn now.

  private arrange: ReturnType<typeof crowd> = null;
  private picked = '';
  private entities: string[] = [];
  private fromWindow = false;
  private band?: Band;
  private marks: SVGElement[] = [];
  private waits: (() => void) | null = null; // Puts in a drawing that is read. Until then all else here is of the one before it.
  // What the window marked meanwhile, which can be in the new one alone. It counts as picked until the user picks.
  private asked: string[] | null = null;
  private looks = false; // For room, in the next frame.

  constructor(private readonly box: HTMLElement, private readonly status: HTMLElement, private readonly onPick: (entity: string) => void,
              private readonly onFit: (fitted: boolean) => void, private readonly several: boolean) {
    box.tabIndex = 0;
    box.setAttribute('role', 'img');
    box.addEventListener('keydown', event => this.key(event));
    box.addEventListener('wheel', event => this.wheel(event), { passive: false });
    box.addEventListener('pointerdown', event => this.press(event));
    // Marked anew too: what was marked while the pane was closed is a copy of a name that had no room yet.
    new ResizeObserver(() => this.again()).observe(box);
  }

  // For whoever made the view, when it lets go of it. Another view can have the box by then, and what this one listens to there
  // does nothing without a drawing.
  end(): void {
    this.waits = this.svg = null;
  }

  show(caption: string, text: string, message = ''): void {
    this.waits = null;
    const same = !!this.svg && this.box.getAttribute('aria-label') === caption, pieces = cut(text);
    if (!same) this.asked = null;
    else if (this.change(pieces)) {
      this.arrange = crowd(this.svg!, this.originals, this.status, message);
      this.settle(true);
      return;
    }
    this.box.setAttribute('aria-label', caption);
    let svg: SVGSVGElement | null = null;
    try {
      svg = read(text);
    } finally {
      if (!svg) {
        this.box.replaceChildren();
        this.status.textContent = '';
        this.svg = this.arrange = null;
        this.pick('');
      }
    }
    // The box names the drawing. Without this, every zoom also updates each shape for a screen reader that never gets it.
    svg.setAttribute('aria-hidden', 'true');
    const originals = fixedIn(svg), arrange = crowd(svg, originals, this.status, message);
    const put = () => this.put(svg, pieces, originals, arrange, same);
    if (!same || originals.length <= many) return put();
    // After the next frame, so that a key that was pressed meanwhile shows first. The drawing before it stays on the screen, and
    // answers, until then.
    this.waits = put;
    requestAnimationFrame(() => setTimeout(() => {
      if (this.waits === put) put();
    }));
  }

  // When one mark of a plan moves, comes or goes, the text of its own groups is new and that of the others is as before. Those stay
  // in the page, with what was measured of them. False when more is new than some whole groups: it is then read as a whole.
  private change(pieces: string[]): boolean {
    const { pieces: before, originals } = this, svg = this.svg!;
    if (pieces[0] !== before[0] || pieces.at(-1) !== before.at(-1) || before.length !== originals.length + 2) return false;
    // A group inside another one is read with what that one says of it.
    if (originals.some(({ group }) => group.parentNode !== svg)) return false;
    const places = new Map(before.map((piece, i) => [piece, i - 1]));
    const stay = new Set<Fixed>(), fresh: string[] = [];
    let last = -1;
    const next = pieces.slice(1, -1).map(piece => {
      const place = places.get(piece) ?? -1;
      if (place <= last) {
        fresh.push(piece);
        return null;
      }
      last = place;
      stay.add(originals[place]!);
      return originals[place]!;
    });
    if (fresh.length > many || !fresh.every(whole) || !originals.every((each, i) => stay.has(each) || whole(before[i + 1]!))) return false;
    // Read between the first and the last piece, so that nothing passes here that the whole would be refused for.
    let around: SVGSVGElement;
    try {
      around = read(pieces[0] + fresh.join('') + pieces.at(-1));
    } catch {
      return false; // Refused as a whole then, with its own reason.
    }
    const groups = fixedIn(around);
    if (groups.length !== fresh.length || groups.some(({ group }) => group.parentNode !== around)) return false;
    keepSize(groups, this.scale);
    for (const each of originals) if (!stay.has(each)) each.group.remove();
    // From the last to the first: what follows a group in the text stands between it and the next one.
    // The marks do too, but a band stands under the lines.
    let after: Element | undefined = this.band ? undefined : this.marks[0];
    this.originals = next.reverse().map(stays => {
      const each = stays ?? groups.pop()!;
      if (!stays && after) after.before(each.group);
      else if (!stays) svg.append(each.group);
      after = each.group;
      return each;
    }).reverse();
    this.pieces = pieces;
    this.words = this.originals.flatMap(({ words }) => words ?? []);
    this.status.textContent = '';
    return true;
  }

  private put(svg: SVGSVGElement, pieces: string[], originals: Fixed[], arrange: ReturnType<typeof crowd>, same: boolean): void {
    this.waits = null;
    const previous = this.svg?.dataset.at, next = svg.dataset.at, most = Number(svg.dataset.most ?? maximum);
    if (!same) this.place = null;
    if (this.place && previous && next) {
      // Go through scene metres. A change of paper width alone tells us nothing about its scale.
      const [x, y] = previous.split(' ').map(Number);
      const [left, top] = next.split(' ').map(Number);
      const oldUnit = 20000 / this.most, unit = 20000 / most;
      this.place.x = (this.place.x / oldUnit + x - left) * unit;
      this.place.y = (this.place.y / oldUnit + y - top) * unit;
      this.place.scale *= oldUnit / unit;
    }
    this.most = most;
    // The same drawing written anew can go in less far than the one the user was in.
    if (this.place) this.place.scale = Math.min(this.place.scale, this.most);
    this.svg = svg;
    this.pieces = pieces;
    this.originals = this.fixed = originals;
    this.words = originals.flatMap(({ words }) => words ?? []);
    // Copy the paper before the live viewBox starts changing.
    this.paper = DOMRect.fromRect(svg.viewBox.baseVal);
    this.status.textContent = '';
    // Placed before it is in the page, so that the browser lays it out once.
    this.arrange = null;
    this.draw();
    this.arrange = arrange;
    this.box.replaceChildren(svg);
    this.settle(same);
  }

  // The new drawing keeps what was picked in the one before it, while it holds that.
  private settle(same: boolean): void {
    this.pick(same ? this.picked : '', true, true, same ? this.entities : [], same ? this.band : undefined);
    if (this.asked) this.marked(this.asked, this.band);
  }

  highlight(entity: string): void {
    this.pick(entity, false, false);
  }

  marked(entities: string[], band?: Band) {
    if (this.several && !this.box.closest('.drawing-first')) band = undefined;
    // The user is looking at what they pressed: the drawing stays under the pointer.
    const pressed = !this.fromWindow && !!this.picked && entities.includes(this.picked);
    // Another drawing's mark moved, and this one's did not: it stays where the user has it.
    const held = (all: string[]) => all.filter(one => this.box.querySelector(`[data-entity="${CSS.escape(one)}"]`)).join('\n');
    const same = this.fromWindow && !band && !this.band && !this.asked?.length && held(this.entities) === held(entities);
    this.asked = this.waits && entities;
    this.pick(entities[0] ?? '', true, false, entities, band);
    this.fromWindow = !!this.picked;
    if (pressed || same || !this.marks.length) return;
    // A later part can have scrolled the first one away even at Fit.
    // Drawings in groups stay where the user is reading.
    const stack = band && this.box.closest('.drawings:not([data-grouped])')?.getBoundingClientRect();
    if (stack) {
      const area = this.marks[0].getBoundingClientRect();
      // Only where less than half of it shows, or a page in a short window would open below the drawing's top.
      const shown = Math.min(area.bottom, stack.bottom) - Math.max(area.top, stack.top);
      if (shown < Math.min(area.height, stack.height) / 2) this.marks[0].scrollIntoView({ block: 'center', inline: 'nearest' });
    }
    if (!this.place) return;
    const box = this.box.getBoundingClientRect(), ink = this.marks.at(-1)!.getBoundingClientRect();
    // Marks larger than the view move it only where none of them is in it.
    const shift = (low: number, high: number, size: number, room: number) =>
      size > room && low < room && high > -room ? 0 : low < 0 ? low - 16 : high > 0 ? high + 16 : 0;
    const dx = shift(ink.left - box.left, ink.right - box.right, ink.width, box.width);
    const dy = shift(ink.top - box.top, ink.bottom - box.bottom, ink.height, box.height);
    if (dx || dy) this.pan(dx, dy);
  }

  private pick(entity: string, redraw = false, notify = true, entities = entity ? [entity] : [], band?: Band): void {
    // A row may be the second of two with the same name. Its first press still goes to the first row.
    const navigate = (this.fromWindow || !!this.band || !!this.asked?.length) && notify && !redraw;
    if (!redraw) {
      this.fromWindow = false;
      this.asked = null;
    }
    if (!redraw && !this.band && this.picked === entity && this.entities.length <= 1 && !navigate) return;
    this.band = band;
    this.entities = entities;
    for (const group of this.marks) group.remove();
    this.marks = [];
    const svg = this.svg;
    const selected = svg && entity && !band ? [...shapes(svg)].filter(s => entities.includes(s.dataset.entity!)) : [];
    // Another part can still show this entity. A blank press here clears the shared selection too.
    if (!selected.length && !this.several) entity = '';
    const changed = this.picked !== entity;
    this.picked = entity;
    this.fixed = this.originals;
    this.draw();
    // Clone only after placement has restored the selected name and scaled its group.
    if (svg && band) {
      const area = document.createElementNS(svg.namespaceURI, 'g') as SVGGElement;
      area.setAttribute('class', 'band');
      // The first quiets the ground, so that the tint on it stays light and the strokes stay clear.
      for (const part of ['band-ground', 'band-tint']) {
        const rect = document.createElementNS(svg.namespaceURI, 'rect');
        rect.setAttribute('class', part);
        for (const key of ['x', 'y', 'width', 'height'] as const) rect.setAttribute(key, band[key]);
        area.append(rect);
      }
      // A leading wash belongs below the selection. Keep all strokes and labels above it.
      const ground = svg.firstElementChild;
      if (ground?.matches('path[fill-opacity]')) ground.after(area);
      else svg.prepend(area);
      this.marks = [area];
    } else if (svg && selected.length) {
      const gaps = spacing(selected);
      this.marks = [mark(svg, selected, 'halo', gaps), mark(svg, selected, 'ink', gaps)];
      this.fixed = [...this.originals, ...this.marks.flatMap(fixedIn)];
      this.widen();
      // In a short stack the halo of a stroke can reach the last digit of a fixed label.
      const above = this.several && this.box.closest('.drawing-first') && selected.every(shape => shape.localName === 'path')
        ? this.originals.find(each => each.words && each.group.parentNode === svg)?.group : null;
      if (above) above.before(...this.marks);
      else svg.append(...this.marks);
    }
    if ((changed || navigate) && notify) this.onPick(entity);
  }

  private again(): void {
    this.pick(this.picked, true, false, this.entities, this.band);
  }

  reset(): void {
    this.place = null;
    this.draw();
  }

  private fit(): Place {
    return fit(this.paper, this.words, this.box.clientWidth, this.box.clientHeight, this.most);
  }

  private get room(): boolean {
    return this.box.clientWidth > 0 && this.box.clientHeight > 0; // None while words take the drawing's place.
  }

  private draw(): void {
    if (!this.svg) return;
    if (!this.room) {
      // The browser tells when there is some, but not of a pane that was hidden and shown again within one frame.
      if (!this.looks) requestAnimationFrame(() => {
        this.looks = false;
        if (this.room) this.again();
      });
      this.looks = true;
      return;
    }
    const fit = this.fit();
    if (this.place && this.place.scale < fit.scale) this.place = null;
    this.onFit(this.place === null);
    const { x, y, scale } = this.place ?? fit;
    const width = this.box.clientWidth / scale;
    const height = this.box.clientHeight / scale;
    const view = `${x - width / 2} ${y - height / 2} ${width} ${height}`;
    // The browser lays the whole drawing out again for each value that is written, the same one too.
    if (this.svg.getAttribute('viewBox') !== view) this.svg.setAttribute('viewBox', view);
    keepSize(this.fixed, scale);
    this.scale = scale;
    this.widen();
    this.arrange?.(scale, this.picked);
  }

  // A CSS pixel, for the lines of the marks alone: on the whole drawing it would restyle every shape.
  private widen(): void {
    for (const group of this.marks) group.style.setProperty('--px', `${1 / this.scale}px`);
  }

  // dx and dy are pixels from the centre to the point that stays still.
  private zoom(factor: number, dx = 0, dy = 0): void {
    if (factor === 1) return; // A sideways wheel: a drawing dragged at the fit keeps its place.
    const fit = this.fit();
    const old = this.place ?? fit;
    const scale = Math.min(this.most, old.scale * factor);
    const shift = 1 / old.scale - 1 / scale;
    // Returning by the same number of notches can leave a fraction over the fit.
    this.place = scale <= fit.scale * (1 + 1e-9) ? null
      : { scale, x: old.x + dx * shift, y: old.y + dy * shift };
    this.draw();
  }

  private wheel(event: WheelEvent): void {
    if (!this.svg || (this.several && !event.ctrlKey)) return;
    event.preventDefault();
    const { wheelDeltaY } = event as WheelEvent & { wheelDeltaY: number };
    // Edge reports a whole notch even for the smallest spread on a touchpad.
    const pinch = event.ctrlKey && Math.abs(event.deltaY) < Math.abs(wheelDeltaY) / 4;
    const factor = pinch ? Math.exp(-event.deltaY / 100) : step ** (wheelDeltaY / notch);
    const rect = this.box.getBoundingClientRect();
    this.zoom(factor, event.clientX - rect.left - rect.width / 2, event.clientY - rect.top - rect.height / 2);
  }

  private pan(dx: number, dy: number): void {
    const { x, y, scale } = this.place ?? this.fit();
    this.place = { scale, x: x + dx / scale, y: y + dy / scale };
    this.draw();
  }

  private key(event: KeyboardEvent): void {
    if (!this.svg || event.altKey || event.metaKey) return;
    if (event.ctrlKey) {
      switch (event.key) {
        case 'ArrowRight': this.pan(panStep, 0); break;
        case 'ArrowLeft': this.pan(-panStep, 0); break;
        case 'ArrowDown': this.pan(0, panStep); break;
        case 'ArrowUp': this.pan(0, -panStep); break;
        default: return;
      }
    } else {
      switch (event.key) {
        case '+':
        case '=': this.zoom(step); break;
        case '-': this.zoom(1 / step); break;
        case 'Home': this.reset(); break;
        case 'Escape': this.pick(''); break;
        default: return;
      }
    }
    event.preventDefault();
  }

  private press(event: PointerEvent): void {
    if (event.button !== 0 || !this.svg) return;
    const drag = new AbortController();
    const { signal } = drag;
    let x = event.clientX, y = event.clientY;
    let moving = false;
    window.addEventListener('pointermove', move => {
      // The button is up, or words have taken the drawing's place.
      if (!(move.buttons & 1) || !this.box.clientWidth) return drag.abort();
      const dx = x - move.clientX, dy = y - move.clientY;
      if (!moving && Math.hypot(dx, dy) < dragDistance) return;
      moving = true;
      this.pan(dx, dy);
      x = move.clientX;
      y = move.clientY;
    }, { signal });
    window.addEventListener('pointerup', up => {
      drag.abort();
      if (!moving && this.svg && this.box.clientWidth) {
        this.pick(entityAt(this.svg, new DOMPoint(up.clientX, up.clientY)));
      }
    }, { signal });
    window.addEventListener('pointercancel', () => drag.abort(), { signal }); // How a finger's or a pen's press can end.
  }
}
