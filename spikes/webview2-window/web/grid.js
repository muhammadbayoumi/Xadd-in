// An editable table with Excel's keys. One <input> sits over the active cell and always holds the keyboard, so the
// first character, Arabic included, goes straight into it.
export class Grid {
  constructor(el, { columns, onChange, onState, onPaste }) {
    Object.assign(this, { columns, onChange, onState, onPaste, pasted: null, rows: [], undo: [], redo: [], r: 0, c: 0, ar: 0, ac: 0, mode: 'ready', tabCol: null });
    el.className = 'grid';
    this.el = el;
    this.table = document.createElement('table');
    this.input = document.createElement('input');
    this.input.dir = 'auto'; this.input.spellcheck = false; this.input.autocomplete = 'off';
    this.input.setAttribute('aria-label', 'Cell');
    el.replaceChildren(this.table, this.input);
    this.input.addEventListener('keydown', e => this.key(e));
    this.input.addEventListener('input', () => { if (this.mode === 'ready') this.begin('enter', this.input.value); this.state(); });
    this.input.addEventListener('copy', e => this.copy(e));
    this.input.addEventListener('cut', e => { if (this.copy(e)) this.clear(); });
    this.input.addEventListener('paste', e => this.paste(e));
    this.table.addEventListener('mousedown', e => this.down(e));
    this.table.addEventListener('mouseover', e => { if (this.drag && e.buttons & 1) { const p = this.at(e); if (p) this.move(p[0], p[1], true); } });
    this.table.addEventListener('dblclick', e => { if (this.at(e)) this.begin('edit', this.value(this.r, this.c)); });
    addEventListener('mouseup', () => { this.drag = false; });
    addEventListener('focus', () => this.input.focus({ preventScroll: true }));
  }

  // ---- data
  value(r, c) { return this.rows[r]?.[c] ?? ''; }
  last() { return this.rows.length; }
  load(rows) {
    this.rows = rows.map(r => this.columns.map((_, c) => r[c] ?? ''));
    this.undo = []; this.redo = []; this.mode = 'ready'; this.input.value = '';
    this.render(); this.move(Math.min(this.r, this.count - 1), this.c);
  }
  trim() { while (this.rows.length && this.rows.at(-1).every(v => v === '')) this.rows.pop(); }
  // Applies [r, c, value] changes as one step, so one Ctrl+Z takes back a whole paste.
  apply(changes, record = true) {
    const back = changes.map(([r, c]) => [r, c, this.value(r, c)]);
    if (changes.every((ch, i) => ch[2] === back[i][2])) return;
    if (record) { this.undo.push({ back, forward: changes, r: this.r, c: this.c }); this.redo = []; }
    for (const [r, c, v] of changes) {
      while (this.rows.length <= r) this.rows.push(this.columns.map(() => ''));
      this.rows[r][c] = v;
    }
    this.trim();
    if (this.rows.length + 5 > this.count) this.render();
    else for (const [r, c, v] of changes) this.cell(r, c).textContent = v;
    this.onChange(this.rows);
  }
  step(from, to, key) {
    const s = from.pop();
    if (!s) return;
    to.push(s); this.apply(s[key], false); this.move(s.r, s.c);
  }

  // ---- drawing
  render() {
    this.count = Math.max(30, this.rows.length + 20);
    const head = `<colgroup><col width="44">${this.columns.map(c => `<col width="${c.width || 90}">`).join('')}</colgroup><thead><tr><th class="rowhead"></th></tr></thead><tbody></tbody>`;
    this.table.innerHTML = head;
    for (const c of this.columns) { const th = document.createElement('th'); th.textContent = c.title; this.table.tHead.rows[0].append(th); }
    const body = document.createDocumentFragment();
    for (let r = 0; r < this.count; r++) {
      const tr = document.createElement('tr');
      const h = document.createElement('td'); h.className = 'rowhead'; h.textContent = r + 1; tr.append(h);
      this.columns.forEach((col, c) => {
        const td = document.createElement('td');
        td.dir = 'auto'; if (col.number) td.className = 'n';
        td.textContent = this.value(r, c);
        if (r < 12) td.dataset.test = `r${r}c${c}`;
        tr.append(td);
      });
      body.append(tr);
    }
    this.table.tBodies[0].append(body);
  }
  cell(r, c) { return this.table.tBodies[0].rows[r].cells[c + 1]; }
  range() { return [Math.min(this.r, this.ar), Math.min(this.c, this.ac), Math.max(this.r, this.ar), Math.max(this.c, this.ac)]; }
  place() {
    const td = this.cell(this.r, this.c), i = this.input;
    Object.assign(i.style, { left: td.offsetLeft - 1 + 'px', top: td.offsetTop - 1 + 'px', width: td.offsetWidth + 1 + 'px', height: td.offsetHeight + 1 + 'px' });
    i.className = this.mode === 'ready' ? 'idle' : '';
    for (const e of this.table.querySelectorAll('td.sel')) e.classList.remove('sel');
    const [r0, c0, r1, c1] = this.range();
    if (r0 !== r1 || c0 !== c1) for (let r = r0; r <= r1; r++) for (let c = c0; c <= c1; c++) this.cell(r, c).classList.add('sel');
    i.focus({ preventScroll: true });
  }
  move(r, c, extend = false) {
    this.r = Math.max(0, Math.min(this.count - 1, r)); this.c = Math.max(0, Math.min(this.columns.length - 1, c));
    if (!extend) { this.ar = this.r; this.ac = this.c; }
    const td = this.cell(this.r, this.c), g = this.el, top = this.table.tHead.offsetHeight;
    if (td.offsetTop - top < g.scrollTop) g.scrollTop = td.offsetTop - top;
    else if (td.offsetTop + td.offsetHeight > g.scrollTop + g.clientHeight) g.scrollTop = td.offsetTop + td.offsetHeight - g.clientHeight;
    if (td.offsetLeft - 44 < g.scrollLeft) g.scrollLeft = td.offsetLeft - 44;
    else if (td.offsetLeft + td.offsetWidth > g.scrollLeft + g.clientWidth) g.scrollLeft = td.offsetLeft + td.offsetWidth - g.clientWidth;
    this.place(); this.state();
  }
  state() { this.onState({ r: this.r, c: this.c, range: this.range(), mode: this.mode, value: this.input.value, count: this.rows.length, dir: getComputedStyle(this.input).direction }); }

  // ---- editing: 'enter' was started by typing, so arrows leave the cell; 'edit' by F2, so arrows move the caret
  begin(mode, text) {
    this.mode = mode; this.input.value = text;
    this.ar = this.r; this.ac = this.c;
    this.place();
    this.input.setSelectionRange(text.length, text.length);
    this.state();
  }
  finish(keep) {
    if (this.mode === 'ready') return;
    const v = this.input.value.trim();
    this.mode = 'ready'; this.input.value = '';
    if (keep) this.apply([[this.r, this.c, v]]);
    this.place(); this.state();
  }
  clear() {
    const [r0, c0, r1, c1] = this.range(), ch = [];
    for (let r = r0; r <= r1; r++) for (let c = c0; c <= c1; c++) if (this.value(r, c) !== '') ch.push([r, c, '']);
    if (ch.length) this.apply(ch);
  }
  key(e) {
    if (e.isComposing) return;
    const ready = this.mode === 'ready', arrows = { ArrowUp: [-1, 0], ArrowDown: [1, 0], ArrowLeft: [0, -1], ArrowRight: [0, 1] };
    const ctrl = e.ctrlKey && !e.altKey, code = e.code;
    const go = (r, c, ext) => { e.preventDefault(); this.finish(true); this.move(r, c, ext); };
    if (e.altKey && !e.ctrlKey) return;
    if (e.key in arrows && this.mode !== 'edit') {
      const [dr, dc] = arrows[e.key];
      this.tabCol = null;
      if (ctrl && ready) { const p = this.jump(dr, dc); return go(p[0], p[1], e.shiftKey); }
      return go(this.r + dr, this.c + dc, e.shiftKey && ready);
    }
    if (e.key === 'Tab') { this.tabCol ??= this.c; return go(this.r, this.c + (e.shiftKey ? -1 : 1)); }
    if (e.key === 'Enter') { const c = this.tabCol ?? this.c; this.tabCol = null; return go(this.r + (e.shiftKey ? -1 : 1), e.shiftKey ? this.c : c); }
    if (e.key === 'Escape') { e.preventDefault(); return this.finish(false); }
    if (e.key === 'F2') { e.preventDefault(); if (ready) this.begin('edit', this.value(this.r, this.c)); else this.mode = this.mode === 'edit' ? 'enter' : 'edit'; return this.state(); }
    if (!ready) return;
    if (ctrl) {
      if (code === 'KeyZ' && !e.shiftKey) { e.preventDefault(); return this.step(this.undo, this.redo, 'back'); }
      if (code === 'KeyY' || code === 'KeyZ') { e.preventDefault(); return this.step(this.redo, this.undo, 'forward'); }
      if (code === 'KeyA') { e.preventDefault(); this.ar = 0; this.ac = 0; return this.move(Math.max(0, this.last() - 1), this.columns.length - 1, true); }
      if (e.key === 'Home') return go(0, 0);
      if (e.key === 'End') return go(Math.max(0, this.last() - 1), this.columns.length - 1);
      return;
    }
    if (e.key === 'Delete') { e.preventDefault(); return this.clear(); }
    if (e.key === 'Backspace') { e.preventDefault(); return this.begin('enter', ''); }
    if (e.key === 'Home') return go(this.r, 0);
    if (e.key === 'End') return go(this.r, this.columns.length - 1);
    if (e.key === 'PageDown') return go(this.r + 15, this.c);
    if (e.key === 'PageUp') return go(this.r - 15, this.c);
  }
  jump(dr, dc) {
    let r = this.r, c = this.c;
    const inside = () => r + dr >= 0 && r + dr < Math.max(1, this.last()) && c + dc >= 0 && c + dc < this.columns.length;
    const full = this.value(r, c) !== '' && inside() && this.value(r + dr, c + dc) !== '';
    while (inside()) { if (full && this.value(r + dr, c + dc) === '') break; r += dr; c += dc; if (!full && this.value(r, c) !== '') break; }
    return [r, c];
  }

  // ---- mouse
  at(e) { const td = e.target.closest('td'); return td && !td.classList.contains('rowhead') ? [td.parentNode.rowIndex - 1, td.cellIndex - 1] : null; }
  down(e) {
    const p = this.at(e); e.preventDefault();
    if (!p || e.button) return;
    this.finish(true); this.tabCol = null; this.drag = true; this.move(p[0], p[1], e.shiftKey);
  }

  // ---- clipboard, as Excel writes and reads it: tab-separated text, and HTML that keeps text as text
  copy(e) {
    if (this.mode !== 'ready') return false;
    e.preventDefault();
    const [r0, c0, r1, c1] = this.range(), rows = [];
    for (let r = r0; r <= r1; r++) rows.push(this.columns.slice(c0, c1 + 1).map((_, i) => this.value(r, c0 + i)));
    const esc = v => v.replace(/&/g, '&amp;').replace(/</g, '&lt;');
    e.clipboardData.setData('text/plain', rows.map(r => r.map(v => /[\t\n"]/.test(v) ? '"' + v.replace(/"/g, '""') + '"' : v).join('\t')).join('\r\n'));
    e.clipboardData.setData('text/html', '<table>' + rows.map(r => '<tr>' + r.map((v, i) => `<td${this.columns[c0 + i].number ? '' : ` style="mso-number-format:'\\@'"`}>${esc(v)}</td>`).join('') + '</tr>').join('') + '</table>');
    return true;
  }
  paste(e) {
    if (this.mode !== 'ready') return;
    e.preventDefault();
    const rows = Grid.parse(e.clipboardData.getData('text/plain'));
    const [r0, c0] = this.range(), ch = [];
    rows.forEach((row, i) => row.forEach((v, j) => { if (c0 + j < this.columns.length) ch.push([r0 + i, c0 + j, v.trim()]); }));
    if (!ch.length) return;
    const steps = this.undo.length;
    this.apply(ch);
    this.pasted = this.undo.length > steps ? { step: this.undo.at(-1), r0, c0 } : null;
    this.ar = r0; this.ac = c0;
    this.move(r0 + rows.length - 1, Math.min(this.columns.length - 1, c0 + rows[0].length - 1), true);
    if (this.pasted) this.onPaste?.();
  }
  // The host's answer to a paste: the values behind the shown text. One is taken only where it rounds to what was pasted,
  // and it joins the paste's own undo step.
  exact(cells) {
    const p = this.pasted; this.pasted = null;
    if (!p || this.undo.at(-1) !== p.step) return;
    const at = new Map(p.step.forward.map(ch => [ch[0] + ',' + ch[1], ch])), better = [];
    for (const [i, j, v] of cells) {
      const ch = at.get((p.r0 + i) + ',' + (p.c0 + j)), shown = ch?.[2].replace(/,/g, '');
      if (!ch || ch[2] === v || !/^-?\d+(\.\d+)?$/.test(shown)) continue;
      const half = 0.500001 * 10 ** -(shown.split('.')[1] ?? '').length;
      if (Math.abs(Number(v) - Number(shown)) <= half) { ch[2] = v; better.push(ch); }
    }
    if (better.length) this.apply(better, false);
  }
  static parse(text) {
    const rows = [[]]; let v = '', q = false;
    text = text.replace(/\r\n/g, '\n').replace(/\n$/, '');
    for (let i = 0; i < text.length; i++) {
      const ch = text[i];
      if (q) { if (ch === '"' && text[i + 1] === '"') { v += '"'; i++; } else if (ch === '"') q = false; else v += ch; }
      else if (ch === '"' && v === '') q = true;
      else if (ch === '\t') { rows.at(-1).push(v); v = ''; }
      else if (ch === '\n') { rows.at(-1).push(v); rows.push([]); v = ''; }
      else v += ch;
    }
    rows.at(-1).push(v);
    return text ? rows : [];
  }
}
