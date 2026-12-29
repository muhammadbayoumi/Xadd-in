import { useLayoutEffect, useRef } from 'react';
import type { ToPage } from '../host';
import { read } from '../drawing/drawing-view';
import './facts.css';

type Sketch = ToPage['facts']['sections'][number]['sketches'][number];

function Guide({ caption, says, width, height, svg }: Sketch) {
  const image = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => {
    const drawing = read(svg);
    drawing.setAttribute('role', 'img');
    drawing.setAttribute('aria-label', says);
    drawing.setAttribute('width', String(width));
    drawing.setAttribute('height', String(height));
    image.current!.replaceChildren(drawing);
  }, [svg, says, width, height]);
  return <figure style={{ width }}>
    <figcaption dir="auto">{caption}</figcaption>
    <div ref={image} />
  </figure>;
}

// Hidden and not taken away while another tab is open, so the user's place is there on the way back.
export function Facts({ data, name, hidden }: { data: ToPage['facts']; name?: string; hidden: boolean }) {
  const { project, tab, title, none, sections } = data;
  const panel = useRef<HTMLDivElement>(null);
  // Two tables may each have a column of one name. The title is then the same, and the help is another one.
  const about = JSON.stringify(sections.filter(s => s.words && s.facts.length).map(s => s.facts.map(f => f.name)));
  useLayoutEffect(() => { panel.current!.scrollTop = 0; }, [project, tab, title, about]);
  useLayoutEffect(() => {
    const el = panel.current!;
    const widest = sections.reduce((width, s) => s.sketches.reduce((w, g) => Math.max(w, g.width), width), 0);
    const measure = () => {
      // At the minimum pane width the largest guide needs even the space of the scrollbar and border.
      el.removeAttribute('data-full');
      if (widest > el.clientWidth) el.setAttribute('data-full', '');
      const { paddingLeft, paddingRight } = getComputedStyle(el);
      el.toggleAttribute('data-tight', widest > el.clientWidth - parseFloat(paddingLeft) - parseFloat(paddingRight));
      el.tabIndex = el.scrollHeight > el.clientHeight ? 0 : -1;
    };
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(el.parentElement!);
    return () => observer.disconnect();
  }, [data, hidden]);

  // A press on the scrollbar leaves the keys where they are, in a cell that is being typed in too.
  return <div className="pane-content facts" role="tabpanel" aria-label={name} hidden={hidden} ref={panel}
    onMouseDown={e => { if (e.target === panel.current && e.nativeEvent.offsetX >= panel.current.clientWidth) e.preventDefault(); }}>
    <h2 dir="auto">{title}</h2>
    {none ? <div className="empty"><p dir="auto">{none}</p></div> : sections.map((section, i) =>
      <section key={i} data-words={section.words || undefined}>
        {section.title && <h3 dir="auto">{section.title}</h3>}
        {!!section.sketches.length && <div className="guides">
          {section.sketches.map((sketch, j) => <Guide key={j} {...sketch} />)}
        </div>}
        {!!section.facts.length && <dl data-card={section.card || undefined}>
          {section.facts.map(({ name, value, now }, j) =>
            <div key={j} aria-current={now || undefined}>
              <dt dir="auto">{name}</dt>
              <dd dir="auto">{value}</dd>
            </div>)}
        </dl>}
        {section.note && <p dir="auto">{section.note}</p>}
      </section>)}
  </div>;
}
