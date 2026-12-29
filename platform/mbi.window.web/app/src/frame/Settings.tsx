import { useEffectEvent, useId, useLayoutEffect, useRef, useState } from 'react';
import { putDropDownOn } from '../controls/dropdown.js';
import { smallControls } from '../controls/small-controls.js';
import { ignoreHeldKey, ignoreSecondClick } from '../controls/held.js';
import { on, post } from '../host';
import { Icon } from '../Icon';
import { shapes } from '../lucide';
import { place } from '../place';
import type { SettingsRow, SettingsSection } from './messages';
import { focusRoom } from './PageRoom';
import '../controls/choice.css';
import '../controls/dropdown.css';
import '../controls/list.css';
import '../controls/switch.css';
import '../looks/list.css';
import './settings.css';

// What names a row's control and what describes it, by their ids.
interface Said {
  'aria-labelledby': string;
  'aria-describedby': string | undefined;
}

const choose = ({ id }: SettingsRow, value: string) => post('setting', { id, value });

function List({ row, said }: { row: SettingsRow; said: Said }) {
  const button = useRef<HTMLButtonElement>(null), list = useRef<HTMLDivElement>(null);
  const texts = row.choices.map(({ text }) => text), at = row.choices.findIndex(({ value }) => value === row.value);
  const colour = row.choices[at]?.colour;
  // The rows of an open list are the ones it opened with, also where the window has sent others since.
  const listed = useRef(row.choices);
  const read = useEffectEvent(() => {
    listed.current = row.choices;
    return { texts, value: texts[at] ?? '', colours: row.choices.map(({ colour }) => colour) };
  });
  const take = useEffectEvent((_: string, index: number) => {
    // The second click of a double click would press what stood under the list.
    ignoreSecondClick(document);
    const { value } = listed.current[index];
    // What stands already is no choice.
    if (value !== row.value) choose(row, value);
  });
  useLayoutEffect(() => putDropDownOn(button.current!, list.current!, {
    read: () => read(),
    choose: (text, index) => take(text, index),
    words: { search: 'Search', none: 'No matches', left: count => String(count) },
  }), []);
  return <>
    <button ref={button} className="button dropdown" data-kind="plain" {...said}>
      {colour && <i className="colour-patch" style={{ background: `var(${colour})` }} />}<span dir="auto">{texts[at]}</span><Icon name="chevron-down" /></button>
    {/* In the card: what stands outside it takes no press while it is open. */}
    <div ref={list} className="list" aria-label={row.title} />
  </>;
}

function IconChoices({ row, said }: { row: SettingsRow; said: Said }) {
  const group = useRef<HTMLDivElement>(null), asked = useRef(row.value);
  useLayoutEffect(() => {
    const host = group.current!;
    const undo = smallControls(host);
    // After the shared control, which moves the focus at once. Its own change event is not used: with the mark kept on
    // the saved choice, a way back to that one before the window answers is no change to it.
    const picked = (event: Event) => {
      if (event.type === 'keydown' && !event.defaultPrevented) return;
      const at = event.type === 'keydown' ? document.activeElement : (event.target as Element).closest('button');
      if (!(at instanceof HTMLButtonElement) || !host.contains(at)) return;
      // The mark stays on the saved choice until the window answers.
      for (const item of host.querySelectorAll('button')) {
        item.ariaChecked = String(item.value === row.value);
        item.tabIndex = item.value === row.value ? 0 : -1;
      }
      if (at.value === row.value && asked.current === row.value) return;
      asked.current = at.value;
      choose(row, at.value);
    };
    host.addEventListener('click', picked);
    host.addEventListener('keydown', picked);
    return () => {
      host.removeEventListener('click', picked);
      host.removeEventListener('keydown', picked);
      undo();
    };
  }, [row]);
  return <div className="choice" role="radiogroup" ref={group} {...said}>
    {row.choices.map(({ value, text, glyph }) =>
      <button key={value} className="button" data-kind="icon" role="radio" value={value} aria-label={text}
        aria-checked={value === row.value} tabIndex={value === row.value ? 0 : -1}>
        <Icon name={glyph!} />
      </button>)}
  </div>;
}

function Control({ row, said }: { row: SettingsRow; said: Said }) {
  const own = useId();
  switch (row.kind) {
    case 'list':
      if (row.choices.length > 0 && row.choices.every(c => c.glyph && Object.hasOwn(shapes, c.glyph))) {
        return <IconChoices row={row} said={said} />;
      }
      return <List row={row} said={said} />;
    case 'switch':
      // It turns when the window says so.
      return <button className="switch" role="switch" aria-checked={row.value === 'true'} {...said} onClick={() => choose(row, String(row.value !== 'true'))} />;
    case 'button':
      // Its row's name and then its own words.
      return <button className="button" id={own} {...said} aria-labelledby={`${said['aria-labelledby']} ${own}`} onClick={() => choose(row, '')}><span dir="auto">{row.choices[0].text}</span></button>;
    case 'words':
      return <span className="settings-value" dir="auto">{row.value}</span>;
  }
}

function Row({ row }: { row: SettingsRow }) {
  const title = useId(), help = useId();
  return <div className="settings-row">
    <div className="settings-words">
      <div id={title} dir="auto">{row.title}</div>
      {row.help !== null && <div className="settings-help" id={help} dir="auto">{row.help}</div>}
    </div>
    <Control row={row} said={{ 'aria-labelledby': title, 'aria-describedby': row.help === null ? undefined : help }} />
  </div>;
}

function Section({ section }: { section: SettingsSection }) {
  const name = useId();
  return <div className="settings-rows" role="group" aria-labelledby={name}>
    <h3 id={name} dir="auto">{section.title}</h3>
    {section.note !== null && <div className="settings-note" role="status"><Icon name="info" /><span dir="auto">{section.note}</span></div>}
    {section.rows.map(row => <Row key={row.id} row={row} />)}
  </div>;
}

function Card({ sections }: { sections: SettingsSection[] }) {
  const card = useRef<HTMLDialogElement>(null), title = useId();
  const [at, open] = useState(sections[0].id);
  useLayoutEffect(() => {
    const dialog = card.current!, leaving = new AbortController(), had = document.activeElement;
    // The browser's own: the layers, the page behind that takes nothing, how it closes, the focus on the first section, and back on
    // what had it.
    dialog.showModal();
    // At once as it closes: 'close' comes a little later, and a second click can come before it.
    dialog.addEventListener('beforetoggle', () => {
      ignoreHeldKey(document);
      ignoreSecondClick(document);
    }, { signal: leaving.signal });
    dialog.addEventListener('close', () => {
      show({ sections: null });
      if (document.activeElement !== document.body) return;
      // What had the focus has left the page. A cell that was typed in took its text as the card opened, and its table is still there.
      had?.closest('.table-card')?.querySelector<HTMLElement>('.table-grid')?.focus({ preventScroll: true });
      if (document.activeElement === document.body) focusRoom();
    }, { signal: leaving.signal });
    dialog.addEventListener('keydown', (event) => {
      if (event.key !== 'Tab' || event.defaultPrevented) return;
      // Round inside: past the last button the browser would leave the page for the window round it.
      const stops = [...dialog.querySelectorAll<HTMLElement>('button')].filter(each => each.tabIndex >= 0 && each.checkVisibility());
      const [first, last] = [stops[0], stops[stops.length - 1]];
      // A press on the card's words gives the focus to the card itself, which stands before its first button.
      const now = document.activeElement;
      if (event.shiftKey ? now !== first && now !== dialog : now !== last) return;
      event.preventDefault();
      (event.shiftKey ? last : first).focus();
    }, { signal: leaving.signal });
    return () => {
      leaving.abort();
      // Removing an open modal leaves WebView2's drag regions disabled until the next resize.
      if (dialog.open) dialog.close();
    };
  }, []);
  const section = sections.find(({ id }) => id === at) ?? sections[0];
  // Tab goes as it is written, so it ends on the header's button.
  return <dialog className="settings" ref={card} aria-labelledby={title} closedby="any">
    <nav className="settings-sections" aria-label="Settings sections">
      {sections.map(({ id, title: name, glyph }) => <button className="nav-row" key={id} aria-current={id === section.id ? 'page' : undefined} onClick={() => open(id)}>
        <Icon name={glyph} /><span className="fade" dir="auto">{name}</span></button>)}
    </nav>
    {/* Another section is another element, so it starts at its top. */}
    <Section key={section.id} section={section} />
    <header>
      <h2 id={title}>Settings</h2>
      <button className="button" data-kind="icon" aria-label="Close" data-key="Esc" onClick={() => card.current!.close()}><Icon name="x" /></button>
    </header>
  </dialog>;
}

const [Part, show] = place<{ sections: SettingsSection[] | null }>({ sections: null }, ({ sections }) => sections && <Card sections={sections} />);
export const Settings = Part;

on('settings', ({ open, sections }) => {
  // The window's own question can lie over this card.
  const isOpen = document.querySelector('.settings[open]') !== null;
  // The answer to a choice can come after the user has closed the card.
  if (!open) return isOpen ? show({ sections }) : undefined;
  // One card at a time.
  if (!isOpen && document.querySelector('dialog[open]') !== null) return;
  // One that has just closed is still in the page until the browser says so.
  if (!isOpen) show({ sections: null });
  show({ sections });
});
