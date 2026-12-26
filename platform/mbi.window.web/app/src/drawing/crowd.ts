import type { fixedIn, Words } from './fixed';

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

// Measure once, before any selection copies exist. Fit continues to use the original words.
export function crowd(svg: SVGSVGElement, originals: ReturnType<typeof fixedIn>, words: Words[],
                      status: HTMLElement, message: string) {
  if (!svg.querySelector('[data-short]')) return null;
  const pen = document.createElement('canvas').getContext('2d')!;
  pen.fontKerning = 'none';
  const obstacles: (Words & { radius?: number })[] = [], marks: { path: SVGPathElement; x: number; y: number }[] = [];
  const names: { group: SVGElement; entity?: string; whole: Words; small: Words; write: (cut: boolean) => void }[] = [];
  let next = 0;
  for (const fixed of originals) {
    const { group, x, y } = fixed;
    const line = group.querySelector('text');
    if (!line) {
      for (const path of group.querySelectorAll('path')) marks.push({ path, x, y });
      continue;
    }
    // wordsOf omits undersized text and marks its group as hidden.
    if (group.style.display === 'none') continue;
    const whole = words[next++];
    const short = group.dataset.short;
    if (!short) {
      obstacles.push(whole);
      continue;
    }
    const text = line.textContent!, length = line.getAttribute('textLength')!;
    pen.font = Number(line.getAttribute('font-size')) * pixels + 'px ' + svg.getAttribute('font-family');
    const width = pen.measureText(short).width;
    const small = { ...whole, right: whole.left + width };
    let shortened = false;
    const write = (cut: boolean) => {
      if (cut === shortened) return;
      shortened = cut;
      line.textContent = cut ? short : text;
      line.setAttribute('textLength', cut ? String(width / pixels) : length);
    };
    names.push({ group, entity: line.dataset.entity, whole, small, write });
  }

  let lastScale = 0, lastChoice = '';
  return (scale: number, choice: string) => {
    if (scale === lastScale && choice === lastChoice) return;
    lastScale = scale;
    lastChoice = choice;
    // A drawing can come while its pane is closed, and a shape that is not laid out has no size. The view calls this only
    // when there is room to draw.
    for (const { path, x, y } of marks.splice(0)) {
      const radius = (path.getBBox().width + Number(path.getAttribute('stroke-width'))) * pixels / 2;
      obstacles.push({ x, y, left: -radius, right: radius, top: -radius, bottom: radius, radius });
    }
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
        name.write(cut && !chosen);
        // A view without the product's explanation must never silently remove a name.
        name.group.style.display = visible || !message ? '' : 'none';
        if (!chosen && visible) shown++;
      }
      const count = shown === names.length ? '' : message.replaceAll('{shown}', String(shown)).replaceAll('{all}', String(names.length));
      if (status.textContent !== count) status.textContent = count;
      return true;
    }
    if (!layout(false)) layout(true);
  };
}
