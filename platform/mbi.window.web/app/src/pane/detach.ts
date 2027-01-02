import { post } from '../host';
import type { FrameToPage } from '../frame/messages';

let current: FrameToPage['frame'] | undefined;

export function trackTabs(frame: FrameToPage['frame']) {
  current = frame;
}

function owner(tab: string) {
  const listed = current?.tabs.some(t => t.id === tab) || current?.pinned?.some(t => t.id === tab);
  return listed ? current?.open?.project : undefined;
}

export function detachTab(tab: string) {
  const project = owner(tab);
  if (project) post('detach', { project, tab });
}

export function dropTab(tab: string) {
  const project = owner(tab);
  if (project) post('pin', { project, tab, action: 'show' });
}
