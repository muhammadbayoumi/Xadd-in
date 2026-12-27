import type { Shape } from '../lucide';
import type { Choice } from '../pane/messages';

// The fields of what stands round the page, by the names of their messages. A field that the page sends is one text, one whole number or one flag:
// the window refuses a list, an object, and a message over 100,000 characters. A name whose task has not come has no field yet.
export interface FrameToWindow {
  press: { button: number; confirmed: boolean };
  open: { project: string; page: string; tab: string };
  drag: { edge: 'sidebar' | 'pane'; state: 'moving' | 'done'; width: number } | { edge: 'sidebar' | 'pane'; state: 'restored' };
  setting: Record<string, never>;
}

export interface FrameButton {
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
  state: 'content' | 'empty' | 'loading';
  main: FrameButton | null;
  more: FrameButton[];
  export: (FrameButton & { others: FrameButton[] }) | null;
  banners: { id: string; text: string; kind: 'info' | 'warning' | 'stop'; actions: FrameButton[] }[];
  start: {
    title: string | null;
    text: string | null;
    notice: string | null;
    actions: FrameButton[];
    choice: (Pick<FrameButton, 'id' | 'label' | 'glyph' | 'emphasis'> & { items: FrameButton[] }) | null;
  } | null;
  /** The row of choices over the page's tables. */
  choice: Choice | null;
}

// How far an edge is dragged; null where it cannot move.
export type Limits = { least: number; most: number } | null;

// A width of 0 is a region that is not there.
export interface Widths {
  sidebar: { width: number; over: boolean; edge: Limits };
  pane: { width: number; left: boolean; expanded: boolean; edge: Limits };
}

export interface FrameToPage {
  frame: {
    open: { project: string; page: string; tab: string | null } | null;
    projects: FrameProject[];
    page: FramePage | null;
    tabs: { id: string; title: string }[];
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
    account: FrameAccount | null;
    sidebar: FrameButton;
    sidePane: FrameButton | null;
    move?: FrameButton[];
  };
  widths: Widths;
  settings: Record<string, never>;
}
