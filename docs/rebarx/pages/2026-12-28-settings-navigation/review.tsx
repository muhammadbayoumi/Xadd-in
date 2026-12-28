import { createRoot } from 'react-dom/client';
import { flushSync } from 'react-dom';
import { Frame } from './src/frame/Frame';
import { SidePane } from './src/pane/SidePane';
import { showTop } from './src/frame/TopRow';
import './src/base.css';
// The preview models frame messages in memory. It never talks to an add-in.
const msg = (t, m) => reviewPort.dispatchEvent(new MessageEvent('message', { data: { ...m, t, v: 1 } }));
let started = false,
  dims = [320, 332, 0, 0, 0, 420, 530],
  lastTopic = '',
  past = [],
  future = [],
  restoring = false,
  lastFrame = '';
let sidebar = true,
  paneOpen = innerWidth >= 652,
  manualOpen = false,
  sideWidth = 320,
  paneWidth = 332,
  isLeft = false,
  isBig = false;
const report = (error) => console.error(String(error));
window.addEventListener('error', (e) => report(e.message));
window.addEventListener('unhandledrejection', (e) => report(e.reason));
const root = createRoot(document.getElementById('root'), { onCaughtError: report });
flushSync(() =>
  root.render(
    <Frame
      body={<div id="work" className="rx" />}
      pane={
        <>
          <SidePane />
          <div className="rx" id="context" role="tabpanel" />
        </>
      }
    />,
  ),
);
/*PREVIEW*/
const el = (q) => document.querySelector(q);
const appName = 'RebarX Settings';
let bar = document.createElement('div');
bar.className = 'rx';
bar.id = 'searchShell';
bar.append(el('#navigation .search'));
const compact = document.createElement('div');
compact.className = 'narrow-index';
compact.append(el('#navigation .compact'));
$('work').append(compact, $('editor'), $('live'));
$('context').append($('details'));
el('.heading').insertBefore($('undo'), $('changed'));
el('.heading').insertBefore($('redo'), $('changed'));
$('parking').append(bar);

// The menu changes level without navigating away from the current editor.
let inSettings = params.get('nav') !== 'main';
const mainItems = [
  ['piles', 'Piles', 'mark'],
  ['reinforcement', 'Reinforcement', 'spiral'],
  ['drawings', 'Drawings', 'sheet'],
  ['settings', 'Settings', 'settings'],
];
glyphs.settings = 'M4 6h16M4 12h16M4 18h16M9 4v4m6 2v4m-7 2v4';
glyphs.back = 'M20 12H4m7-7-7 7 7 7';
function NavIcon({ name }) {
  return (
    <svg
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.65"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      <path d={glyphs[name]} />
    </svg>
  );
}
function ReviewIndex({ project, open }) {
  const rows = project.elements[0].pages;
  if (!project.settingsIndex)
    return (
      <div className="product-index" data-project={project.id}>
        {mainItems.map(([key, label, name]) => (
          <button
            key={key}
            className="nav-row"
            aria-current={key === 'settings' ? 'page' : undefined}
            aria-disabled={key !== 'settings' || undefined}
            data-tip={key === 'settings' ? undefined : 'Outside this Settings preview'}
            aria-description={key === 'settings' ? undefined : 'Outside this Settings preview'}
            onClick={key === 'settings' ? () => changeIndex(true) : undefined}
          >
            <NavIcon name={name} />
            <span className="fade">{label}</span>
            {key === 'settings' && (
              <span className="next-index">
                <NavIcon name="right" />
              </span>
            )}
          </button>
        ))}
      </div>
    );
  const groups = new Map();
  for (const row of rows) {
    if (!groups.has(row.section)) groups.set(row.section, []);
    groups.get(row.section).push(row);
  }
  return (
    <div className="settings-index" data-project={project.id}>
      {[...groups].map(([name, group]) => (
        <div key={name} role="group" aria-label={name}>
          <div className="nav-heading" aria-hidden="true">
            {name}
          </div>
          {group.map((row) => (
            <button
              key={row.id}
              className="nav-row"
              aria-current={open.page === row.id ? 'page' : undefined}
              onClick={() => reviewPort.postMessage({ t: 'open', project: project.id, page: row.id, tab: '' })}
            >
              <NavIcon name={row.icon} />
              <span className="fade">{row.title}</span>
              {row.number && (
                <span className="nav-count" title={countText(+row.number, 'project override')}>
                  {row.number}
                </span>
              )}
              {row.issues && (
                <span className="nav-warning" aria-label="Has issues">
                  <NavIcon name="warning" />
                </span>
              )}
            </button>
          ))}
        </div>
      ))}
      {!rows.length && <div className="nav-heading">No matching topics</div>}
    </div>
  );
}
function changeIndex(show, focus = true) {
  inSettings = show;
  sync();
  if (!dims[0] && !show) resizeFrame('side');
  if (focus) {
    const aim = el('.navigation .nav-row[aria-current]') || $('search');
    if (aim.getClientRects().length) {
      aim.focus({ preventScroll: true });
      aim.scrollIntoView({ block: 'nearest' });
    }
  }
  if (!guide.hidden) showRegion(guideAt);
}
const returnButton = document.createElement('button');
returnButton.type = 'button';
returnButton.className = 'rx-return';
returnButton.setAttribute('aria-label', 'Back to RebarX');
returnButton.title = 'Back to RebarX';
returnButton.innerHTML = icon('back') + '<span>Back to RebarX</span>';
returnButton.onclick = () => changeIndex(false);
const logoLine = document.createElement('div');
logoLine.className = 'product-label';
logoLine.innerHTML = icon('mark') + '<strong>RebarX</strong>';
const resume = document.createElement('button');
resume.type = 'button';
resume.className = 'resume-settings';
resume.innerHTML = icon('settings') + 'Settings' + icon('right');
resume.onclick = () => changeIndex(true);
bar.prepend(logoLine, returnButton);
compact.append(resume);
const searchBox = bar.querySelector('.search');
const choiceBox = compact.querySelector('.compact');
function layoutIndex() {
  const [l] = dims;
  const nav = el('.sidebar');
  if (nav && bar.parentNode !== nav) nav.prepend(bar);
  const index = el('.sidebar .navigation');
  if (index) index.setAttribute('aria-label', inSettings ? 'Settings topics' : 'RebarX pages');
  const small = !l;
  compact.hidden = !small;
  const container = small ? compact : bar;
  if (returnButton.parentNode !== container || searchBox.parentNode !== container) {
    const before = small ? choiceBox : null;
    container.insertBefore(returnButton, before);
    container.insertBefore(searchBox, before);
  }
  logoLine.hidden = inSettings;
  returnButton.hidden = searchBox.hidden = choiceBox.hidden = !inSettings;
  resume.hidden = inSettings;
}
window.addEventListener(
  'keydown',
  (e) => {
    if (
      e.key === '/' &&
      !inSettings &&
      !e.ctrlKey &&
      !e.metaKey &&
      !e.altKey &&
      !e.target.closest('input,textarea,select,dialog') &&
      !document.querySelector('dialog[open]')
    )
      changeIndex(true, false);
  },
  true,
);

const guide = $('guide');
const regions = [
  [
    'Navigation',
    '.side',
    'Settings replaces the RebarX pages with grouped topics. Back to RebarX restores the page list and keeps your edits.',
  ],
  ['Top bar', '.top', 'Keep the project, page, history and pane controls here. Page commands go in More.'],
  [
    'Workspace',
    '.page-room',
    'Edit the project value. The diagram follows the row. If blank shows what happens when you clear it.',
  ],
  [
    'Side pane',
    '.pane',
    'Reference explains the selected row. Issues appears when a finding needs attention and takes you to its field.',
  ],
  ['Status', '.status', 'Check the state of the whole page and open any reported issues. Preview changes stay local.'],
];
let guideAt = 0;
function showRegion(i) {
  guideAt = i;
  document.querySelectorAll('.spot').forEach((e) => e.classList.remove('spot'));
  const [, q, copy] = regions[i];
  let part = el(q);
  if (!part.getClientRects().length && q === '.side') part = compact;
  part.classList.add('spot');
  guide.querySelector('p').textContent = part.getClientRects().length
    ? copy
    : 'Open this area using the pane button in the top bar.';
  guide.querySelectorAll('[data-zone]').forEach((b, n) => b.setAttribute('aria-pressed', String(n === i)));
}
function guideToggle() {
  guide.hidden = !guide.hidden;
  if (guide.hidden) {
    document.querySelectorAll('.spot').forEach((e) => e.classList.remove('spot'));
    const entry = [...document.querySelectorAll('.top button')].find(
      (b) => b.textContent === 'Window guide' && b.getClientRects().length,
    );
    (entry || el('.top [aria-label="More for this page"]'))?.focus();
  } else {
    showRegion(guideAt);
    guide.querySelector('[aria-pressed=true]').focus();
  }
}
guide.innerHTML =
  '<div class="walk">' +
  regions
    .map(([title], i) => '<button type="button" data-zone="' + i + '">' + (i + 1) + ' · ' + title + '</button>')
    .join('') +
  '<button aria-label="Close guide">' +
  icon('close') +
  '</button></div><p aria-live="polite"></p>';
guide.onclick = (e) => {
  let b = e.target.closest('button');
  if (b) b.hasAttribute('data-zone') ? showRegion(Number(b.dataset.zone)) : guideToggle();
};
window.addEventListener(
  'keydown',
  (e) => {
    if (e.key === 'Escape' && !guide.hidden && !document.querySelector('dialog[open], [role=menu]:popover-open')) {
      e.preventDefault();
      e.stopImmediatePropagation();
      guideToggle();
    }
  },
  true,
);
const button = (press, label, glyph = null, on = true) => ({
  press,
  label,
  glyph,
  on,
  confirm: null,
  key: null,
  why: null,
  id: 'act' + press,
  emphasis: 'secondary',
  from: 0,
});
const item = (id, text, tone = 'neutral', action = null, opensTab = null) => ({
  id,
  text,
  tone,
  action,
  opensTab,
  opensPage: null,
});
const navBtn = () => button(1, dims[0] ? 'Hide navigation' : 'Show navigation', 'panel-left');
const paneBtn = () => button(2, dims[1] ? 'Hide side pane' : 'Show side pane', 'panel-right');
function theme() {
  const id = document.documentElement.dataset.theme;
  for (const [key, val] of Object.entries(themePacks[id])) document.documentElement.style.setProperty(key, val);
  document.documentElement.style.colorScheme = dark ? 'dark' : 'light';
}
// Translate the current topic and counts into the web frame. The page title is independent of the topic.
function sync() {
  if (!started) return;
  if (lastTopic && lastTopic !== topic.id) inSettings = true;
  if (lastTopic && lastTopic !== topic.id && !restoring) {
    past.push(lastTopic);
    future = [];
  }
  lastTopic = topic.id;
  // Release can hide whole topics that were reachable in Debug. Search alone keeps history intact.
  const available = new Set(activeRows().map((field) => field.topic.id));
  for (const trail of [past, future]) {
    while (trail.length && (!available.has(trail.at(-1)) || trail.at(-1) === topic.id)) trail.pop();
  }
  const project = 'Tower A';
  const exampleName = $('sample').selectedOptions[0].textContent;
  const current = ['start', 'unread'].includes($('sample').value) ? exampleName : project;
  const navRows = [...$('topics').querySelectorAll('[data-topic]')].map((row) => {
    const t = topics.find((o) => o.id === row.dataset.topic);
    const issues = !!row.querySelector('.flag');
    const number = row.querySelector('.qty')?.textContent;
    return {
      id: t.id,
      section: t.group,
      title: t.title,
      icon: t.icon,
      number,
      issues,
      count: issues ? (number ? number + '  ' : '') + '⚠' : number || null,
    };
  });
  const filtered = !!$('search').value.trim() || changedOnly;
  const pageId = filtered ? 'filter' : topic.id;
  const deck = {
    id: 'review',
    settingsIndex: inSettings,
    indexView: ReviewIndex,
    title: current,
    mark: projectMark,
    elements: [{ group: 'product', id: 'settings', title: appName, pages: navRows }],
    menu: [],
  };
  const problem = !$('status').disabled;
  const liveTab = panel === 'issues' && problem ? 'issues' : 'reference';
  const tabs = [{ id: 'reference', title: 'Reference' }];
  if (problem) tabs.push({ id: 'issues', title: 'Issues' });
  const labels = $('status').textContent.trim();
  const status = [
    item(
      'build',
      $('mode').value + ' · ' + ($('sample').value === 'project' ? 'Preview' : exampleName),
      'neutral',
      button(8, 'Preview options'),
    ),
  ];
  if (!problem && !locked()) status.push(item('total', $('count').textContent));
  if (problem) status.push(item('now', labels, 'warning', null, 'issues'));
  else if (locked()) status.push(item('now', labels, 'info'));
  const frame = {
    projects: [deck],
    open: { project: 'review', page: pageId, tab: liveTab },
    tabs,
    status,
    sidebar: navBtn(),
    sidePane: paneBtn(),
    back: button(3, 'Back', 'chevron-left', past.length > 0),
    forward: button(4, 'Forward', 'chevron-right', future.length > 0),
    top: [],
    account: {
      name: 'MBI Window',
      letter: 'M',
      plan: null,
      menu: [{ buttons: [button(7, 'Appearance', 'palette'), button(8, 'Preview options', 'settings')] }],
    },
    page: {
      state: 'content',
      main: null,
      choice: null,
      start: null,
      export: null,
      banners: [],
      more: [
        button(8, 'Preview options', 'settings'),
        button(9, 'Reset preview'),
        button(7, 'Window appearance', 'palette'),
      ],
    },
    move: [button(11, 'Left'), button(12, 'Right'), button(13, dims[3] ? 'Restore' : 'Expand')],
  };
  const key = JSON.stringify(frame);
  if (lastFrame !== key) {
    lastFrame = key;
    msg('frame', frame);
    const shellProject = {
      ...deck,
      elements: [{ ...deck.elements[0], pages: [{ id: pageId, title: appName }] }],
      menu: [{ buttons: [{ ...button(6, 'Window guide'), from: 1 }] }],
    };
    showTop({ frame: { ...frame, projects: [shellProject] } });
    document.title = appName + ' · ' + $('topic').textContent;
  }
  layoutIndex();
  $('context').setAttribute('aria-label', liveTab === 'issues' ? 'Issues' : 'Reference');
}
function applySize(a) {
  dims = a;
  // Move search before the frame brings the selected topic into view.
  layoutIndex();
  const [l, r, over, expanded, left, lmax, rmax] = a;
  msg('widths', {
    sidebar: { width: l, over: !!over, edge: !l || over || lmax <= 216 ? null : { least: 216, most: lmax } },
    pane: {
      width: r,
      left: !!left,
      expanded: !!expanded,
      edge: !r || expanded || rmax <= 332 ? null : { least: 332, most: rmax },
    },
  });
  document.body.classList.toggle('no-pane', !r);

  sync();
  if (!guide.hidden) showRegion(guideAt);
}
// Browser-only approximation of the desktop width policy for this study.
function resizeFrame(cmd) {
  const w = innerWidth;
  if (cmd === 'pane') {
    paneOpen = !paneOpen;
    isBig = false;
  }
  if (cmd === 'expand') {
    if (w < 652) {
      paneOpen = false;
      isBig = false;
    } else isBig = !isBig;
  }
  if (cmd === 'left' || cmd === 'right') isLeft = cmd === 'left';
  if (cmd === 'restore-side') sideWidth = 320;
  if (cmd === 'restore-pane') paneWidth = 332;
  if (cmd.startsWith('drag-side:')) sideWidth = Math.max(216, Math.min(dims[5], +cmd.split(':')[1]));
  if (cmd.startsWith('drag-pane:')) paneWidth = Math.max(332, Math.min(dims[6], +cmd.split(':')[1]));
  const enough = w > 700 && w >= 536 + (paneOpen ? 332 : 0);
  if (enough) manualOpen = false;
  if (cmd === 'side') {
    if (enough) sidebar = !sidebar;
    else manualOpen = !manualOpen;
  }
  const l = enough && sidebar ? Math.min(sideWidth, w - 320 - (paneOpen ? 332 : 0)) : 0;
  const big = paneOpen && (isBig || w < 652);
  const r = paneOpen ? (big ? w - l : Math.min(paneWidth, w - l - 320)) : 0;
  applySize([
    manualOpen ? Math.min(w - 24, sideWidth) : l,
    r,
    +manualOpen,
    +big,
    +isLeft,
    Math.min(420, w - r - 320),
    w - l - 320,
  ]);
}

function options(look) {
  const list = (id, title, value, values, help = null) => ({
    id,
    title,
    value,
    kind: 'list',
    help,
    choices: values.map((v) => (typeof v === 'string' ? { value: v, text: v } : v)),
  });
  const section = look
    ? {
        id: 'appearance',
        title: 'Appearance',
        glyph: 'palette',
        note: null,
        rows: [
          list('pack', 'Colour pack', $('pack').value, ['Clay', 'Mint']),
          list('theme', 'Theme', dark ? 'Dark' : 'Light', ['Light', 'Dark']),
        ],
      }
    : {
        id: 'preview',
        title: 'Preview options',
        glyph: 'settings',
        note: null,
        rows: [
          list('mode', 'Build', $('mode').value, ['Release', 'Debug']),
          list(
            'sample',
            'Example',
            $('sample').value,
            Array.from($('sample').options, (o) => ({ value: o.value, text: o.textContent })),
            'Changing the example resets edits to the preview.',
          ),
        ],
      };
  msg('settings', { open: true, sections: [section] });
}
function travel(from, to) {
  const t = topics.find((t) => t.id === from.at(-1));
  if (!t) return;
  restoring = true;
  from.pop();
  to.push(topic.id);
  go(t);
  restoring = false;
}
reviewPort.postMessage = (m) => {
  if (m.t === 'open') {
    if (m.tab === 'issues') showIssues();
    else if (m.tab === 'reference') openReference();
    else {
      const next = topics.find((t) => t.id === m.page);
      if (next) {
        if (dims[2]) resizeFrame('side');
        if (next !== topic || $('search').value || changedOnly) go(next);
      }
    }
  } else if (m.t === 'press') {
    switch (m.button) {
      case 1:
        resizeFrame('side');
        break;
      case 2:
        resizeFrame('pane');
        break;
      case 3:
        travel(past, future);
        break;
      case 4:
        travel(future, past);
        break;
      case 6:
        guideToggle();
        break;
      case 7:
        options(true);
        break;
      case 8:
        options(false);
        break;
      case 9:
        reset();
        break;
      case 11:
        resizeFrame('left');
        break;
      case 12:
        resizeFrame('right');
        break;
      case 13:
        resizeFrame(dims[3] && innerWidth < 652 ? 'pane' : 'expand');
        break;
    }
  } else if (m.t === 'drag') {
    const edge = m.edge === 'sidebar' ? 'side' : 'pane';
    resizeFrame(m.state === 'restored' ? 'restore-' + edge : 'drag-' + edge + ':' + Math.round(m.width));
  } else if (m.t === 'setting') {
    if (m.id === 'theme') {
      dark = m.value === 'Dark';
      applyLook();
    } else if (['pack', 'mode', 'sample'].includes(m.id)) {
      $(m.id).value = m.value;
      $(m.id).dispatchEvent(new Event('change'));
    } else return;
    theme();
    options(['theme', 'pack'].includes(m.id));
  } else if (m.t === 'failed') report(m.text + ' ' + m.at);
};
started = true;
theme();
sync();
let wasWide = innerWidth >= 652;
const measure = () => {
  if (wasWide && innerWidth < 652) {
    paneOpen = false;
    isBig = false;
  }
  wasWide = innerWidth >= 652;
  resizeFrame('width:' + innerWidth);
};
window.addEventListener('resize', measure);
measure();
