// Shows one drawing: an <svg> whose user unit is a millimetre. It fits, zooms, pans and picks, and draws nothing of its own.

const MARGIN = 16;      // CSS px kept clear on every side of a fitted drawing
const STEP = 1.2;       // one wheel notch, one + or -
const KEY_PAN = 48;     // CSS px, Ctrl and an arrow
const MOST = 20;        // CSS px a millimetre, the most a view zooms in
const DRAG = 4;         // CSS px: how far a press moves before it is a drag
const NEAR = 4;         // CSS px: how near a shape a click picks it
const NOTCH = 120;      // WheelEvent.wheelDeltaY of one notch, whatever the lines a notch scrolls
const PARTS = new Set(['svg', 'g', 'clipPath', 'path', 'text']);    // all a drawing is made of
const PANS: Record<string, [number, number]> = { ArrowLeft: [1, 0], ArrowRight: [-1, 0], ArrowUp: [0, 1], ArrowDown: [0, -1] };

/** What is seen: CSS px a millimetre, and the millimetre in the middle of the box. */
interface Place { scale: number; x: number; y: number }

export class DrawingView {
  private svg: SVGSVGElement | null = null;
  private paper = { x: 0, y: 0, width: 0, height: 0 };    // the drawing's own viewBox, in millimetres
  private place: Place | null = null;                     // null while the drawing is fitted
  private picked = '';
  private marks: SVGGElement[] = [];                      // the picked entity's shapes drawn again on top: the halo, then the ink

  /**
   * @param box The element the drawing fills. The view lives as long as it.
   * @param onPick Told the entity the user picks, or '' when nothing is picked any more.
   */
  constructor(private readonly box: HTMLElement, private readonly onPick: (entity: string) => void) {
    box.tabIndex = 0;
    box.setAttribute('role', 'img');
    box.addEventListener('keydown', e => this.key(e));
    box.addEventListener('wheel', e => this.wheel(e), { passive: false });
    box.addEventListener('pointerdown', e => this.press(e));
    new ResizeObserver(() => this.draw()).observe(box);
  }

  /**
   * Shows a drawing. The same caption as the one shown is the same drawing after an edit: it keeps its place and its pick.
   * What is not a drawing is refused with an Error, and nothing is shown then.
   */
  show(caption: string, text: string): void {
    const same = this.svg !== null && caption === this.box.getAttribute('aria-label');
    if (!same) this.place = null;
    this.svg = null;
    this.box.replaceChildren();
    this.box.setAttribute('aria-label', caption);
    try {
      this.svg = read(text);
      const { x, y, width, height } = this.svg.viewBox.baseVal;
      this.paper = { x, y, width, height };
      this.box.append(this.svg);
      this.draw();
    }
    finally {
      if (same && this.shapesOf(this.picked).length > 0) this.mark();
      else this.pick('');
    }
  }

  private shapes(): SVGGraphicsElement[] {
    return this.svg ? [...this.svg.querySelectorAll<SVGGraphicsElement>('[data-entity]')] : [];
  }

  private shapesOf(entity: string): SVGGraphicsElement[] {
    return this.shapes().filter(shape => shape.dataset.entity === entity);
  }

  private fit(): Place {
    const { x, y, width, height } = this.paper, box = this.box.getBoundingClientRect();
    return { scale: Math.min((box.width - 2 * MARGIN) / width, (box.height - 2 * MARGIN) / height, MOST), x: x + width / 2, y: y + height / 2 };
  }

  private draw(): void {
    const { width, height } = this.box.getBoundingClientRect();
    if (!this.svg) return;
    const least = this.fit();
    if (this.place && this.place.scale < least.scale) this.place = null;
    const { scale, x, y } = this.place ?? least;
    this.svg.setAttribute('viewBox', [x - width / 2 / scale, y - height / 2 / scale, width / scale, height / scale].join(' '));
    for (const layer of this.marks) layer.style.setProperty('--px', `${1 / scale}px`);
  }

  private pan(across: number, down: number): void {
    const { scale, x, y } = this.place ?? this.fit();
    this.place = { scale, x: x - across / scale, y: y - down / scale };
    this.draw();
  }

  // Zooms about a point of the box, given from its middle.
  private zoom(factor: number, across = 0, down = 0): void {
    const least = this.fit(), at = this.place ?? least;
    const scale = Math.min(at.scale * factor, MOST);
    // Zooming out stops at the fit, centred. A billionth over it is the fit: 1.2 times and then 1.2 times less comes back with rounding.
    this.place = scale <= least.scale * (1 + 1e-9) ? null : { scale, x: at.x + across / at.scale - across / scale, y: at.y + down / at.scale - down / scale };
    this.draw();
  }

  private key(e: KeyboardEvent): void {
    const pan = PANS[e.key];
    if (e.altKey || e.metaKey) return;
    if (e.ctrlKey) {
      if (!pan) return;
      this.pan(pan[0] * KEY_PAN, pan[1] * KEY_PAN);
    }
    else if (e.key === 'Home') { this.place = null; this.draw(); }
    else if (e.key === '+' || e.key === '=') this.zoom(STEP);
    else if (e.key === '-') this.zoom(1 / STEP);
    else if (e.key === 'Escape') this.pick('');
    else return;
    e.preventDefault();
  }

  private wheel(e: WheelEvent): void {
    e.preventDefault();       // Ctrl and the wheel would zoom the whole page
    const turned = (e as WheelEvent & { wheelDeltaY: number }).wheelDeltaY;
    // Two fingers spreading on a touchpad come as Ctrl and many small turns, each called a whole notch: there deltaY has the fingers' own scale.
    const pinch = e.ctrlKey && Math.abs(e.deltaY) < Math.abs(turned) / 4;
    const { left, top, width, height } = this.box.getBoundingClientRect();
    this.zoom(pinch ? Math.exp(-e.deltaY / 100) : STEP ** (turned / NOTCH), e.clientX - left - width / 2, e.clientY - top - height / 2);
  }

  // The left button is down on the drawing. A drag goes on outside it, so what follows is heard on the window, until the button is up.
  private press(e: PointerEvent): void {
    if (e.button !== 0) return;
    let { clientX: x, clientY: y } = e, dragging = false;
    const held = new AbortController(), signal = held.signal;
    addEventListener('pointermove', ({ clientX, clientY, buttons }) => {
      if (!(buttons & 1)) { held.abort(); return; }
      const across = clientX - x, down = clientY - y;
      if (!dragging && Math.hypot(across, down) < DRAG) return;
      dragging = true;
      x = clientX;
      y = clientY;
      this.pan(across, down);
    }, { signal });
    addEventListener('pointerup', ({ clientX, clientY }) => {
      held.abort();
      if (!dragging) this.pick(this.entityAt(clientX, clientY));
    }, { signal });
  }

  private pick(entity: string): void {
    if (entity === this.picked) return;
    this.picked = entity;
    this.mark();
    this.onPick(entity);
  }

  // The nearest entity within NEAR of a point of the window; of two as near, the one drawn last. A wash (a fill that lets
  // what is under it show) is picked only where nothing else is near: the lines over it are what the user points at.
  private entityAt(clientX: number, clientY: number): string {
    if (!this.svg) return '';
    const px = 1 / this.svg.getScreenCTM()!.a;      // a CSS px in millimetres
    let best: { entity: string; wash: boolean; far: number } | null = null;
    for (const shape of this.shapes()) {
      const style = getComputedStyle(shape), stroke = style.stroke === 'none' ? 0 : parseFloat(style.strokeWidth);
      const around = shape.getBoundingClientRect(), reach = NEAR + stroke / 2 / px;    // the rectangle leaves the stroke out
      if (clientX < around.left - reach || clientX > around.right + reach || clientY < around.top - reach || clientY > around.bottom + reach) continue;
      const far = distance(shape, style, stroke, px, new DOMPoint(clientX, clientY).matrixTransform(shape.getScreenCTM()!.inverse()));
      if (far > NEAR) continue;
      const wash = style.fill !== 'none' && Number(style.fillOpacity) < 1;
      if (!best || (best.wash && !wash) || (best.wash === wash && far <= best.far)) best = { entity: shape.dataset.entity!, wash, far };
    }
    return best ? best.entity : '';
  }

  // Draws the picked entity's shapes again over the drawing, each in copies of the groups that clip it.
  private mark(): void {
    for (const layer of this.marks) layer.remove();
    this.marks = [];
    const svg = this.svg;
    if (!svg || !this.picked) return;
    const drawn = this.shapesOf(this.picked).filter(shape => shape.getAttribute('fill') !== 'var(--drawing-paper)');  // not a text's halo
    this.marks = ['halo', 'ink'].map(kind => {
      const layer = document.createElementNS(svg.namespaceURI, 'g') as SVGGElement;
      layer.setAttribute('class', `mark ${kind}`);
      const copies = new Map<Node, Node>([[svg, layer]]);
      const groupOf = (parent: Node): Node => {
        let copy = copies.get(parent);
        if (!copy) {
          copy = parent.cloneNode(false);
          groupOf(parent.parentNode!).appendChild(copy);
          copies.set(parent, copy);
        }
        return copy;
      };
      for (const shape of drawn) {
        if (kind === 'halo' && shape.localName === 'text') continue;
        const copy = shape.cloneNode(true) as SVGGraphicsElement, style = getComputedStyle(shape);
        copy.removeAttribute('data-entity');
        if (style.fill !== 'none' && Number(style.fillOpacity) === 1) copy.classList.add('solid');
        copy.style.setProperty('--own', style.stroke === 'none' ? '0px' : style.strokeWidth);
        groupOf(shape.parentNode!).appendChild(copy);
      }
      return layer;
    });
    svg.append(...this.marks);
    this.draw();
  }
}

// The text is parsed on its own, where nothing in it runs or loads. Only what a drawing is made of comes into the page.
function read(text: string): SVGSVGElement {
  const root = new DOMParser().parseFromString(text, 'image/svg+xml').documentElement;
  if (!(root instanceof SVGSVGElement)) throw new Error('The drawing is not an <svg>.');
  for (const part of [root, ...root.querySelectorAll('*')]) {
    if (!PARTS.has(part.localName)) throw new Error(`A drawing may not hold <${part.localName}>.`);
    for (const name of part.getAttributeNames()) if (/^on/i.test(name)) throw new Error(`A drawing may not hold ${name}.`);
  }
  return root;
}

// How far a point, in the shape's own millimetres, is from its ink: in whole CSS px. A line farther than NEAR is at Infinity.
function distance(shape: SVGGraphicsElement, style: CSSStyleDeclaration, stroke: number, px: number, point: DOMPoint): number {
  if (!(shape instanceof SVGGeometryElement)) {     // a text
    const { x, y, width, height } = shape.getBBox();
    return Math.ceil(Math.hypot(Math.max(x - point.x, 0, point.x - x - width), Math.max(y - point.y, 0, point.y - y - height)) / px);
  }
  if (style.fill !== 'none' && shape.isPointInFill(point)) return 0;
  let far = Infinity;
  shape.style.strokeDasharray = 'none';     // a dashed line is picked in its gaps too
  for (let by = NEAR; by >= 0; by--) {
    shape.style.strokeWidth = `${stroke + 2 * by * px}px`;
    if (!shape.isPointInStroke(point)) break;
    far = by;
  }
  shape.removeAttribute('style');
  return far;
}
