import { useEffectEvent, useLayoutEffect, useRef, type ButtonHTMLAttributes } from 'react';
import { Icon } from './Icon';
import { putDropDownOn } from './controls/dropdown.js';
import { ignoreSecondClick } from './controls/held.js';

type Props = {
  title: string;
  choices: { text: string; value: string; colour?: string; short?: string }[];
  value: string;
  said: ButtonHTMLAttributes<HTMLButtonElement>;
  select: (value: string) => void;
};

// The plain dropdown at the end of a settings row. Storage values and displayed names can differ.
export function SettingsDropdown({ title, choices, value, said, select }: Props) {
  const button = useRef<HTMLButtonElement>(null), list = useRef<HTMLDivElement>(null);
  const texts = choices.map(({ text }) => text), at = choices.findIndex(choice => choice.value === value);
  const colour = choices[at]?.colour;
  // The rows of an open list are the ones it opened with, also where the window has sent others since.
  const listed = useRef(choices);
  const read = useEffectEvent(() => {
    listed.current = choices;
    return { texts, value: texts[at] ?? value, colours: choices.map(({ colour }) => colour) };
  });
  const take = useEffectEvent((_: string, index: number) => {
    // The second click of a double click would press what stood under the list.
    ignoreSecondClick(document);
    const next = listed.current[index].value;
    // What stands already is no choice.
    if (next !== value) select(next);
  });
  useLayoutEffect(() => putDropDownOn(button.current!, list.current!, {
    read: () => read(),
    choose: (text, index) => take(text, index),
    words: { search: 'Search', none: 'No matches', left: count => String(count) },
  }), []);
  return <>
    <button ref={button} className="button dropdown" data-kind="plain" {...said}>
      {colour && <i className="colour-patch" style={{ background: `var(${colour})` }} />}<span dir="auto">{choices[at]?.short ?? texts[at] ?? value}</span><Icon name="chevron-down" /></button>
    {/* Keep the popup with its button, including inside a modal settings card. */}
    <div ref={list} className="list" aria-label={title} />
  </>;
}
