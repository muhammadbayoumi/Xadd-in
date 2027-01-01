import { Icon } from '../Icon';
import { PricingSetup } from './PricingSetup';
import { WithMenu } from './MenuRows';
import type { FrameButton, FrameToPage } from './messages';
import { kindOf, PressButton } from './PressButton';
import './projectWelcome.css';

type Start = NonNullable<NonNullable<FrameToPage['frame']['page']>['start']>;

// Only windows that supply a project welcome use this entry point. All commands still belong to the host.
export function ProjectWelcome({ start }: { start: Start }) {
  const { title, choice, actions: [open], recent = [], breaks = [] } = start;
  if (!choice || !open) return null;
  const groups = [0, ...breaks].map((index, i) => ({ buttons: choice.items.slice(index, breaks[i]) }));
  const off = choice.items.every(item => !item.on) ? choice.items[0] : undefined;
  const file: FrameButton = { ...open, glyph: 'folder' };
  return <>
    {start.setup?.layout === 'pricing' && <PricingSetup key={start.setup.session} form={start.setup} />}
    <div className="empty project-welcome">
      <RoadMap />
      <h2 dir="auto">{title}</h2>
      <div className="welcome-actions">
        <span className="welcome-open">
          <PressButton button={open} />
          <WithMenu name="Recent projects" label="Recent projects" groups={[{ buttons: recent }, { buttons: [file] }]}
            className="button" placing={() => ({ line: 'start' })}>
            <Icon name="chevron-down" />
          </WithMenu>
        </span>
        <WithMenu name={choice.label} groups={groups} className="button" kind={kindOf[choice.emphasis]} off={off}
          placing={() => ({ line: 'end' })}>
          {choice.glyph && <Icon name={choice.glyph} />}<span dir="auto">{choice.label}</span><Icon name="chevron-down" />
        </WithMenu>
      </div>
    </div>
  </>;
}

function RoadMap() {
  return <svg className="road-map" aria-hidden="true" viewBox="14 0 276 94" fill="none" strokeLinejoin="round">
    <g className="survey" strokeWidth=".85">
      <path d="M39 40q18-6 36-6c29 0 38-25 66-20 26 4 13 21 48 15s48-22 77-15"/>
      <path d="M32 49c24-13 47-4 69-17 22-14 32-16 47-8s10 15 40 11 48-22 83-14"/>
      <path d="M24 58c30-18 55-4 80-20s39-9 51 1 41-1 59-5 27-12 65-5"/>
      <path d="M20 68c29-21 62-6 88-22s35-7 42-2c24 18 64-8 95-10 13-1 24 2 32 6"/>
      <path d="M23 76c35-23 64-9 93-25 27-15 27 4 53 6 31 3 71-35 114-6"/>
      <path d="M36 83c36-23 66-14 80-23 23-14 34 0 53 2 42 3 80-38 112-1"/>
      <path d="M54 87c32-19 98-15 125-18 35-3 57-31 89-9l12 10"/>
      <path d="M188 75c32-7 55-32 84 1M212 78q35-23 53 5M225 82q19-11 29 1"/>
    </g>
    <path className="road" d="M49 87C95 55 181 70 179 51s-84-32 46-47C151 17 158 19 192 34s25 32-4 39l-51 14Z"/>
    <g className="pen" strokeWidth="1.3">
      <path d="M41 87C89 53 175 69 174 51s-82-34 51-47M145 87l46-11c39-9 46-29 3-46S166 15 225 4"/>
      <path d="M89 87C116 69 194 71 194 51s-99-31 31-47" strokeDasharray="8 6"/>
      <path d="M30 87h177M97 56h11m-5.5-5v10M245 28h10m-5-5v10M56 35h10m-5-5v10"/>
    </g>
  </svg>;
}
