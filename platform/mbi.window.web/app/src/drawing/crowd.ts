import type { Fixed, Words } from './fixed';

const pixels = 96 / 25.4;
type Box = { left: number; top: number; right: number; bottom: number; radius?: number; anchor?: string };

function at(word: Words, scale: number): Box {
  const x = word.x * scale, y = word.y * scale;
  return { anchor: word.x + ',' + word.y, left: x + word.left, right: x + word.right, top: y + word.top, bottom: y + word.bottom };
}

// A mark is round. Its enclosing square alone would refuse words beside a corner.
function overlaps(a: Box, b: Box): boolean {
  if (a.left >= b.right || a.right <= b.left || a.top >= b.bottom || a.bottom <= b.top) return false;
  if (b.radius && a.anchor === b.anchor) return false;
  if (!b.radius) return true;
  const x = b.left + b.radius, y = b.top + b.radius;
  return Math.hypot(Math.max(a.left - x, 0, x - a.right), Math.max(a.top - y, 0, y - a.bottom)) < b.radius;
}

class Cells {
  private cells = new Map<string, Box[]>();

  // Check every cell the box crosses. A rejected box reserves no space.
  place(box: Box, force = false): boolean {
    const touched: Box[][] = [];
    for (let x = Math.floor(box.left / 80); x <= Math.floor(box.right / 80); x++) {
      for (let y = Math.floor(box.top / 80); y <= Math.floor(box.bottom / 80); y++) {
        const key = x + ',' + y;
        let cell = this.cells.get(key);
        if (!cell) this.cells.set(key, cell = []);
        if (!force && cell.some(other => overlaps(box, other))) return false;
        touched.push(cell);
      }
    }
    for (const cell of touched) cell.push(box);
    return true;
  }
}

type Name = { entity?: string; whole: Words; small: Words; write: (cut: boolean) => void; show: (drawn: boolean) => void };
type Mark = Words & { radius: number };
// What is measured of a group, once: a drawing that comes again keeps most of its groups.
export type Measured = { name?: Name; marks?: Mark[] };

function nameOf(group: SVGElement, whole: Words, pen: CanvasRenderingContext2D, family: string | null): Name {
  const lines = group.querySelectorAll('text'), line = lines[0]!, short = group.dataset.short!;
  const text = line.textContent!, length = line.getAttribute('textLength')!;
  pen.font = Number(line.getAttribute('font-size')) * pixels + 'px ' + family;
  const width = pen.measureText(short).width;
  let shortened = false;
  const write = (cut: boolean) => {
    if (cut === shortened) return;
    shortened = cut;
    line.textContent = cut ? short : text;
    line.setAttribute('textLength', cut ? String(width / pixels) : length);
  };
  // The words and not their group: a group that is hidden costs the browser as much as one that is drawn.
  const show = (drawn: boolean) => {
    for (const each of lines) each.style.display = drawn ? '' : 'none';
  };
  show(false); // Until it has its room: a crowded plan draws few of its names.
  return { entity: line.dataset.entity, whole, small: { ...whole, right: whole.left + width }, write, show };
}

function marksOf({ group, x, y }: Fixed): Mark[] {
  if (group.querySelector('text')) return []; // A label that is too small to draw.
  return [...group.querySelectorAll('path')].map(path => {
    const radius = (path.getBBox().width + Number(path.getAttribute('stroke-width'))) * pixels / 2;
    return { x, y, left: -radius, right: radius, top: -radius, bottom: radius, radius };
  });
}

// Fit continues to use the original words.
export function crowd(svg: SVGSVGElement, originals: Fixed[], status: HTMLElement, message: string) {
  if (!svg.querySelector('[data-short]')) return null;
  const pen = document.createElement('canvas').getContext('2d')!, family = svg.getAttribute('font-family');
  pen.fontKerning = 'none';
  const obstacles: (Words & { radius?: number })[] = [], names: Name[] = [], marks: Fixed[] = [];
  for (const fixed of originals) {
    const { group, words } = fixed;
    if (!words) marks.push(fixed);
    else if (!group.dataset.short) obstacles.push(words);
    else names.push(fixed.name ??= nameOf(group, words, pen, family));
  }

  let lastScale = 0, lastChoice = '';
  return (scale: number, choice: string) => {
    if (scale === lastScale && choice === lastChoice) return;
    lastScale = scale;
    lastChoice = choice;
    // A drawing can come while its pane is closed, and a shape that is not laid out has no size. The view calls this only
    // when there is room to draw.
    for (const fixed of marks.splice(0)) obstacles.push(...fixed.marks ??= marksOf(fixed));
    function layout(cut: boolean) {
      const cells = new Cells();
      for (const word of obstacles) cells.place({ ...at(word, scale), radius: word.radius }, true);
      let shown = 0;
      for (const name of names) {
        if (choice && name.entity === choice) {
          if (!cells.place(at(name.whole, scale), cut)) return false;
          shown++;
        }
      }
      for (const name of names) {
        const chosen = choice && name.entity === choice;
        const visible = chosen || cells.place(at(cut ? name.small : name.whole, scale));
        if (!visible && !cut) return false;
        // A view without the product's explanation must never silently remove a name.
        const drawn = visible || !message;
        if (drawn) name.write(cut && !chosen);
        name.show(drawn);
        if (!chosen && visible) shown++;
      }
      const count = shown === names.length ? '' : message.replaceAll('{shown}', String(shown)).replaceAll('{all}', String(names.length));
      if (status.textContent !== count) status.textContent = count;
      return true;
    }
    if (!layout(false)) layout(true);
  };
}
