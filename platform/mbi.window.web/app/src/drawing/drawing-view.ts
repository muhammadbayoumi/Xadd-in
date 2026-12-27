import { fit, fixedIn, keepSize, wordsOf } from './fixed';
import type { Place, Words } from './fixed';
import { crowd } from './crowd';

const step = 1.2; // Magnification per notch or key press.
const panStep = 48; // Pixels moved by Ctrl and an arrow.
const maximum = 20; // Most pixels per millimetre of a sheet. Any other drawing says its own.
const dragDistance = 4; // Pixels from the press before a drag starts.
const reach = 4; // Pixels from a shape's ink that still pick it.
const notch = 120; // wheelDeltaY of one notch, independent of the lines per notch.

type Shape = SVGPathElement | SVGTextElement;
const shapes = (svg: SVGSVGElement) => svg.querySelectorAll<Shape>('path[data-entity], text[data-entity]');

// Check the whole drawing while it is still in a detached XML document.
function read(text: string): SVGSVGElement {
  const svg = new DOMParser().parseFromString(text, 'image/svg+xml').documentElement;
  if (!(svg instanceof SVGSVGElement)) throw new Error('The drawing is not an <svg>.');
  const allowed = ['svg', 'g', 'clipPath', 'path', 'text'];
  for (const node of [svg, ...svg.querySelectorAll('*')]) {
    if (node.namespaceURI !== svg.namespaceURI || !allowed.includes(node.localName)) {
      throw new Error(`A drawing may not hold <${node.localName}>.`);
    }
    for (const attribute of node.attributes) {
      if (/^on/i.test(attribute.name)) throw new Error(`A drawing may not hold ${attribute.name}.`);
    }
  }
  return svg;
}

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

function mark(svg: SVGSVGElement, selected: Shape[], layer: 'halo' | 'ink'): SVGElement {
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
    if (style.fill !== 'none' && Number(style.fillOpacity) === 1) copy.classList.add('solid');
    copyGroup(shape.parentElement!).append(copy);
  }
  svg.append(group);
  return group;
}

export class DrawingView {
  private svg: SVGSVGElement | null = null;
  private paper = new DOMRect();
  private most = maximum;
  private words: Words[] = [];
  private fixed: ReturnType<typeof fixedIn> = []; // With the copies in the marks.
  private place: Place | null = null; // Millimetres at the centre, or null for fit.

  private arrange: ReturnType<typeof crowd> = null;
  private picked = '';
  private entities: string[] = [];
  private fromWindow = false;
  private marks: SVGElement[] = [];

  constructor(private readonly box: HTMLElement, private readonly status: HTMLElement, private readonly onPick: (entity: string) => void,
              private readonly onFit: (fitted: boolean) => void, private readonly several: boolean) {
    box.tabIndex = 0;
    box.setAttribute('role', 'img');
    box.addEventListener('keydown', event => this.key(event));
    box.addEventListener('wheel', event => this.wheel(event), { passive: false });
    box.addEventListener('pointerdown', event => this.press(event));
    new ResizeObserver(() => this.draw()).observe(box);
  }

  show(caption: string, text: string, message = ''): void {
    this.arrange = null;
    this.status.textContent = '';
    const same = this.svg && this.box.getAttribute('aria-label') === caption;
    const previous = this.svg?.dataset.at;
    if (!same) this.place = null;
    this.box.replaceChildren();
    this.box.setAttribute('aria-label', caption);
    this.svg = null;
    try {
      this.svg = read(text);
    } finally {
      if (!this.svg) this.pick('');
    }
    // The box names the drawing. Without this, every zoom also updates each shape for a screen reader that never gets it.
    this.svg.setAttribute('aria-hidden', 'true');
    // Copy the paper before the live viewBox starts changing.
    this.paper = DOMRect.fromRect(this.svg.viewBox.baseVal);
    const most = Number(this.svg.dataset.most ?? maximum);
    const next = this.svg.dataset.at;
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
    const originals = fixedIn(this.svg);
    this.words = wordsOf(originals);
    this.box.append(this.svg);
    this.arrange = crowd(this.svg, originals, this.words, this.status, message);
    this.pick(same ? this.picked : '', true, true, same ? this.entities : []);
  }

  highlight(entity: string): void {
    this.pick(entity, false, false);
  }

  marked(entities: string[]) {
    this.pick(entities[0] ?? '', true, false, entities);
    this.fromWindow = !!this.picked;
    if (!this.place || !this.marks.length) return;
    const box = this.box.getBoundingClientRect(), ink = this.marks[1].getBoundingClientRect();
    const shift = (low: number, high: number) => low < 0 ? low - 16 : high > 0 ? high + 16 : 0;
    const dx = shift(ink.left - box.left, ink.right - box.right);
    const dy = shift(ink.top - box.top, ink.bottom - box.bottom);
    if (dx || dy) this.pan(dx, dy);
  }

  private pick(entity: string, redraw = false, notify = true, entities = entity ? [entity] : []): void {
    // A row may be the second of two with the same name. Its first press still goes to the first row.
    const navigate = this.fromWindow && notify && !redraw;
    if (!redraw) this.fromWindow = false;
    if (!redraw && this.picked === entity && this.entities.length <= 1 && !navigate) return;
    this.entities = entities;
    for (const group of this.marks) group.remove();
    this.marks = [];
    const svg = this.svg;
    const selected = svg && entity ? [...shapes(svg)].filter(s => entities.includes(s.dataset.entity!)) : [];
    // Another part can still show this entity. A blank press here clears the shared selection too.
    if (!selected.length && !this.several) entity = '';
    const changed = this.picked !== entity;
    this.picked = entity;
    this.fixed = svg ? fixedIn(svg) : [];
    this.draw();
    // Clone only after placement has restored the selected name and scaled its group.
    if (svg && selected.length) {
      this.marks = [mark(svg, selected, 'halo'), mark(svg, selected, 'ink')];
      this.fixed = fixedIn(svg);
    }
    if ((changed || navigate) && notify) this.onPick(entity);
  }

  reset(): void {
    this.place = null;
    this.draw();
  }

  private fit(): Place {
    return fit(this.paper, this.words, this.box.clientWidth, this.box.clientHeight, this.most);
  }

  private draw(): void {
    if (!this.svg) return;
    if (!this.box.clientWidth || !this.box.clientHeight) return; // Hidden while words take the drawing's place.
    const fit = this.fit();
    if (this.place && this.place.scale < fit.scale) this.place = null;
    this.onFit(this.place === null);
    const { x, y, scale } = this.place ?? fit;
    const width = this.box.clientWidth / scale;
    const height = this.box.clientHeight / scale;
    this.svg.setAttribute('viewBox', `${x - width / 2} ${y - height / 2} ${width} ${height}`);
    keepSize(this.fixed, scale);
    this.arrange?.(scale, this.picked);
    this.svg.style.setProperty('--px', `${1 / scale}px`);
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
    if (this.several && !event.ctrlKey) return;
    event.preventDefault();
    if (!this.svg) return;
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
