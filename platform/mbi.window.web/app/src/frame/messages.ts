import type { Shape } from '../lucide';
import type { Choice } from '../pane/messages';

// The fields of what stands round the page, by the names of their messages. A field that the page sends is one text, one whole number or one flag:
// the window refuses a list, an object, and a message over 100,000 characters.
export interface FrameToWindow {
  projectSetup: { session: string } & ({ action: 'cancel' | 'continue' } | { action: 'change'; field: string; value: string });
  detach: { project: string; tab: string };
  pin: { project: string; tab: string; action: 'show' | 'return' | 'page' };
  // The row action asks for the cursor's values by key or menu.
  press: { button: number; confirmed: boolean; rowKey?: boolean; turn?: number; paneActive?: boolean };
  open: { project: string; page: string; tab: string };
  drag: { edge: 'sidebar' | 'pane'; state: 'moving' | 'done'; width: number }
    | { edge: 'pane-height'; state: 'moving' | 'done'; height: number }
    | { edge: 'sidebar' | 'pane' | 'pane-height'; state: 'restored' };
  setting: { id: string; value: string };
}

export interface FrameButton {
  menu?: number;
  current?: true;
  id: string;
  press: number;
  label: string;
  glyph: string | null;
  emphasis: 'secondary' | 'primary' | 'destructive';
  on: boolean;
  why: string | null;
  confirm: { title: string; text: string | null; label: string } | null;
  key: string | null;
}

export interface WindowQuestion {
  title: string;
  text: string | null;
  answers: { answer: 'cancel' | 'second' | 'action'; press: number; label: string }[];
}

export interface FrameGroup {
  buttons: FrameButton[];
}

export interface FrameAccount {
  name: string;
  plan: string | null;
  letter: string;
  menu: FrameGroup[];
}

export interface PageRow {
  id: string;
  title: string;
  section: string | null;
  count: string | null;
}

export interface FrameProject {
  id: string;
  title: string;
  mark: Shape[];
  elements: { group: string; id: string; title: string; pages: PageRow[] }[];
  menu: { buttons: (FrameButton & { from: number })[] }[];
}

interface FramePage {
  title?: string;
  projects?: {
    open: FrameButton;
    add: FrameButton;
    headers: string[];
    rows: { id: string; show: number; cells: string[]; close: FrameButton }[];
  } | null;
  state: 'content' | 'empty' | 'loading';
  main: FrameButton | null;
  more: FrameButton[];
  export: (FrameButton & { others: FrameButton[] }) | null;
  // close is the number that a press on its close sends; null for a stop, which stays.
  banners: { id: string; text: string; kind: 'info' | 'warning' | 'stop'; actions: FrameButton[]; close: number | null }[];
  start: {
    setup?: { session: string; layout: string; values: Record<string, string>; choices: Record<string, string[]> };
    recent?: FrameButton[];
    breaks?: number[];
    title: string | null;
    text: string | null;
    notice: string | null;
    actions: FrameButton[];
    choice: (Pick<FrameButton, 'id' | 'label' | 'glyph' | 'emphasis'> & { items: FrameButton[] }) | null;
  } | null;
  /** The row of choices over the page's tables. */
  choice: Choice | null;
}

// The value is the chosen choice's for a list, 'true' or 'false' for a switch, the words themselves for words, and empty for a button,
// whose one choice holds its words. A switch and words have no choices.
export interface SettingsRow {
  id: string;
  title: string;
  help: string | null;
  kind: 'list' | 'switch' | 'button' | 'words';
  value: string;
  // A list with icons for all choices can show them side by side.
  // colour is the name of a variable of the theme: a patch of it stands before the words.
  choices: { value: string; text: string; glyph?: string; colour?: string }[];
}

// The note is shown only while a Windows contrast theme is on.
export interface SettingsSection {
  id: string;
  title: string;
  glyph: string;
  note: string | null;
  rows: SettingsRow[];
}

// How far an edge is dragged; null where it cannot move.
export type Limits = { least: number; most: number } | null;

// A width of 0 is a region that is not there.
export interface Widths {
  sidebar: { width: number; over: boolean; edge: Limits };
  pane: { width: number; left: boolean; expanded: boolean; edge: Limits; dock?: 'left' | 'right' | 'top' | 'bottom'; height?: number };
}

export interface FrameToPage {
  standalone: { project: string; tab: string; title: string };
  caption: { over: '' | 'minimize' | 'maximize' | 'close'; held: boolean; active: boolean; maximized: boolean };
  pressed: { button: number; turn?: number };
  frame: {
    rowTurn?: number;
    open: { project: string; page: string; tab: string | null } | null;
    projects: FrameProject[];
    page: FramePage | null;
    tabs: { id: string; title: string }[];
    pinned?: { id: string; title: string }[];
    standalone?: boolean;
    status: {
      id: string;
      text: string;
      tone: 'neutral' | 'info' | 'warning' | 'error' | 'success';
      opensPage: string | null;
      opensTab: string | null;
      action: FrameButton | null;
    }[];
    back: FrameButton;
    forward: FrameButton;
    top: FrameButton[];
    keys?: FrameButton[];
    openLines?: FrameGroup & { number: number };
    account: FrameAccount | null;
    sidebar: FrameButton;
    sidePane: FrameButton | null;
    move?: FrameButton[];
    ask?: WindowQuestion;
  };
  widths: Widths;
  pageBar: { shown: boolean };
  settings: { open: boolean; sections: SettingsSection[] };
}
