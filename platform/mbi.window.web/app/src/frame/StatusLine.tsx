import { post } from '../host';
import { Icon } from '../Icon';
import { place } from '../place';
import type { FrameToPage } from './messages';
import { pressButton } from './press';

type Frame = FrameToPage['frame'];
type Item = Frame['status'][number];

const signs: Record<Item['tone'], string | null> = { neutral: null, info: 'info', warning: 'triangle-alert', error: 'circle-x', success: 'circle-check' };

// One item. Where the line is narrow a success is its sign alone, and an action its first words and a dot: frame.css.
function StatusItem({ item: { text, tone, opensPage, opensTab, action }, open }: { item: Item; open: Frame['open'] }) {
  const sign = signs[tone], rest = action === null ? -1 : text.indexOf(' · ');
  const inside = <>
    {sign !== null && <Icon name={sign} />}
    {rest > 0 && <i className="status-dot" />}
    <span className="cut" dir="auto">{rest > 0 ? <>{text.slice(0, rest)}<span className="status-rest">{text.slice(rest)}</span></> : text}</span>
  </>;
  if (action === null && opensPage === null && opensTab === null) return <span className="status-item" data-tone={tone} data-tip={text}>{inside}</span>;
  const press = () => {
    if (action !== null) pressButton(action);
    else if (open !== null) post('open', { project: open.project, page: opensPage ?? '', tab: opensTab ?? '' });
  };
  return <button className="status-item" data-tone={tone} data-tip={text} aria-label={text} aria-disabled={action?.on === false || undefined}
    aria-description={action?.why ?? undefined} data-key={action?.key ?? undefined} onClick={press}>{inside}</button>;
}

function Line({ frame }: { frame: Frame | null }) {
  if (frame === null) return null;
  const project = frame.projects.find(({ id }) => id === frame.open?.project);
  return <div className="status" role="group" aria-label="Status" aria-live="polite">
    {project && <span className="status-item status-project" data-tip={project.title}><span className="cut" dir="auto">{project.title}</span></span>}
    {frame.status.map((item) => <StatusItem key={`${frame.open?.project} ${item.id}`} item={item} open={frame.open} />)}
  </div>;
}

export const [StatusLine, showStatus] = place<{ frame: Frame | null }>({ frame: null }, Line);
