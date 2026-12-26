const margin = 16; // Free pixels on each side of the fitted paper.
const step = 1.2; // Magnification per notch or key press.
const panStep = 48; // Pixels moved by Ctrl and an arrow.
const maximum = 20; // Most pixels per millimetre.
const dragDistance = 4; // Pixels from the press before a drag starts.
const notch = 120; // wheelDeltaY of one notch, independent of the lines per notch.

type Place = { scale: number; x: number; y: number };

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

export class DrawingView {
  private svg: SVGSVGElement | null = null;
  private paper = new DOMRect();
  private place: Place | null = null; // Millimetres at the centre, or null for fit.

  constructor(private readonly box: HTMLElement) {
    box.tabIndex = 0;
    box.setAttribute('role', 'img');
    box.addEventListener('keydown', event => this.key(event));
    box.addEventListener('wheel', event => this.wheel(event), { passive: false });
    box.addEventListener('pointerdown', event => this.press(event));
    new ResizeObserver(() => this.draw()).observe(box);
  }

  show(caption: string, text: string): void {
    if (!this.svg || this.box.getAttribute('aria-label') !== caption) this.place = null;
    this.box.replaceChildren();
    this.box.setAttribute('aria-label', caption);
    this.svg = null;
    this.svg = read(text);
    // The box names the drawing. Without this, every zoom also updates each shape for a screen reader that never gets it.
    this.svg.setAttribute('aria-hidden', 'true');
    // Copy the paper before the live viewBox starts changing.
    this.paper = DOMRect.fromRect(this.svg.viewBox.baseVal);
    this.box.append(this.svg);
    this.draw();
  }

  private fit(): Place {
    const { x, y, width, height } = this.paper;
    const scale = Math.min(maximum, (this.box.clientWidth - 2 * margin) / width,
      (this.box.clientHeight - 2 * margin) / height);
    return { scale, x: x + width / 2, y: y + height / 2 };
  }

  private draw(): void {
    if (!this.svg) return;
    const fit = this.fit();
    if (fit.scale <= 0) return; // Hidden while words take the drawing's place.
    if (this.place && this.place.scale < fit.scale) this.place = null;
    const { x, y, scale } = this.place ?? fit;
    const width = this.box.clientWidth / scale;
    const height = this.box.clientHeight / scale;
    this.svg.setAttribute('viewBox', `${x - width / 2} ${y - height / 2} ${width} ${height}`);
  }

  // dx and dy are pixels from the centre to the point that stays still.
  private zoom(factor: number, dx = 0, dy = 0): void {
    if (factor === 1) return; // A sideways wheel: a drawing dragged at the fit keeps its place.
    const fit = this.fit();
    const old = this.place ?? fit;
    const scale = Math.min(maximum, old.scale * factor);
    const shift = 1 / old.scale - 1 / scale;
    // Returning by the same number of notches can leave a fraction over the fit.
    this.place = scale <= fit.scale * (1 + 1e-9) ? null
      : { scale, x: old.x + dx * shift, y: old.y + dy * shift };
    this.draw();
  }

  private wheel(event: WheelEvent): void {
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
        case 'Home': this.place = null; this.draw(); break;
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
    window.addEventListener('pointerup', () => drag.abort(), { signal });
    window.addEventListener('pointercancel', () => drag.abort(), { signal }); // How a finger's or a pen's press can end.
  }
}
