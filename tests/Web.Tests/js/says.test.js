import { test, equal, open, browser } from './run.js';

async function show(look = 'clay.light') {
  const page = await open('/tests/says.html', 700, 640);
  const root = page.document.documentElement;
  root.dataset.theme = look;
  const roles = {};
  for (const name of ['card', 'foreground', 'info', 'border-info', 'destructive-200', 'border-destructive', 'destructive-600',
    'warning-200', 'border-warning', 'warning-600', 'muted', 'border', 'muted-foreground']) {
    roles[name] = 'rgb(1, 2, ' + Object.keys(roles).length + ')';
    root.style.setProperty('--color-' + name, roles[name]);
  }
  root.style.setProperty('--card-corner', '11px');
  const get = selector => page.document.querySelector(selector);
  const style = selector => page.getComputedStyle(get(selector));
  const box = selector => get(selector).getBoundingClientRect();
  return { get, style, box, roles };
}

test('Banner signs and words use their own roles', async () => {
  for (const look of ['clay.light', 'clay.dark', 'supabase.light', 'supabase.dark']) {
    const { get, style, roles } = await show(look);
    const check = (kind, role, fill, edge, sign, words) => {
      const row = '.banner[data-kind="' + kind + '"]';
      equal([look, get(row).role, style(row).backgroundColor, style(row).borderTopColor, style(row + ' > svg').color,
        style(row + ' p').color, !!get(row + ' [aria-label="Dismiss"]')],
      [look, role, roles[fill], roles[edge], roles[sign], roles[words], role === 'status']);
    };
    check('stop', 'alert', 'destructive-200', 'border-destructive', 'destructive-600', 'destructive-600');
    check('warning', 'status', 'warning-200', 'border-warning', 'warning-600', look.startsWith('supabase') ? 'foreground' : 'warning-600');
    check('info', 'status', 'card', 'border-info', 'info', 'foreground');
    equal(get('[data-kind="info"] p').innerText, '<b>x</b>.xlsx');
  }
});

test('Two actions move below the words together', async () => {
  const { get, style, box } = await show();
  const row = '[data-kind="warning"]';
  const actions = get(row + ' .banner-actions');
  actions.append(actions.firstElementChild.cloneNode(true));
  const css = style(row);
  equal([css.minHeight, css.padding, css.borderRadius], ['48px', '8px 16px', '11px']);
  const words = () => box(row + ' p');
  equal([words().left - box(row + ' > svg').right, actions.getBoundingClientRect().left - words().right], [14, 14]);
  for (const width of [700, 300]) {
    get('main').style.width = width + 'px';
    equal([actions.getBoundingClientRect().top >= words().bottom, get(row).scrollWidth <= get(row).clientWidth],
      [width === 300, true]);
  }
});

test('Arabic words mirror the whole banner', async () => {
  const { get, box } = await show();
  const row = '[data-kind="warning"]';
  const order = () => [' > svg', ' p', ' .banner-actions', ' > button'].map(part => box(row + part).left);
  equal(order().every((x, i, all) => !i || x > all[i - 1]), true);
  get(row + ' p').textContent = 'لم يتم حفظ التغييرات.';
  equal(order().every((x, i, all) => !i || x < all[i - 1]), true);
});

test('Only notices scroll and the page keeps half', async () => {
  const { get, box } = await show();
  const list = get('.banner-scroll');
  for (let i = 0; i < 4; i++) list.append(list.firstElementChild.cloneNode(true));
  const top = box('.banner').top;
  equal([box('.room').height, box('.banner-scroll').top - box('.banner').bottom], [320, 8]);
  list.scrollTop = list.scrollHeight;
  equal([list.scrollTop > 0, box('.banner').top, box('.banner-scroll').bottom - list.lastElementChild.getBoundingClientRect().bottom],
    [true, top, 8]);
  get('main').style.height = '160px';
  equal(list.clientHeight >= 48, true);
  equal(box('.room').top >= box('.banner-scroll').bottom, true);
});

test('Empty with or without a heading starts safely', async () => {
  const { get, box } = await show();
  get('.banner-pinned').remove();
  get('.banner-scroll').remove();
  const centered = () => equal(box('.empty').top + box('.empty').bottom, box('.empty > :first-child').top + box('.empty div').bottom);
  centered();
  equal([box('.empty p').width, box('.empty p').top - box('h2').bottom, box('.empty div').top - box('.empty p').bottom], [420, 12, 12]);
  get('main').style.height = '120px';
  equal([box('h2').top >= 0, get('.empty').scrollHeight > 120], [true, true]);
  // Lower still, plain centring would cut the heading at the top.
  get('main').style.height = '60px';
  equal(box('h2').top >= 0, true);
  get('main').style.height = '120px';
  get('.empty').scrollTop = 500;
  equal(box('.empty div').bottom <= 120, true);
  get('main').style.height = '640px';
  get('h2').remove();
  centered();
});

test('Six loading lines fade to half and back', async () => {
  await browser('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'no-preference' }] });
  const { get, style, roles } = await show();
  const lines = get('.loading');
  equal([lines.role, lines.ariaLabel, lines.childElementCount, style('.loading').padding, style('.loading').gap,
    style('.loading').backgroundColor, style('.loading').borderTopColor], ['status', 'Loading', 6, '10px', '8px', roles.card, roles.border]);
  for (const line of lines.children) {
    const [fade] = line.getAnimations();
    equal([line.offsetHeight, fade.effect.getTiming().duration, fade.effect.getTiming().iterations === Infinity,
      fade.effect.getKeyframes().some(frame => frame.offset === .5 && frame.opacity === '0.5')], [16, 2000, true, true]);
  }
  equal([style('.loading i').borderRadius, style('.loading i').backgroundColor], ['6px', roles.muted]);
});

test('Reduced motion keeps loading still', async () => {
  await browser('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'reduce' }] });
  const { get, style } = await show();
  equal([style('.loading i').height, get('.loading').getAnimations({ subtree: true }).length], ['16px', 0]);
});

test('Contrast keeps the signs and outlines the lines', async () => {
  const { get, style } = await show('contrast');
  const system = name => {
    get('main').style.color = name;
    return style('main').color;
  };
  const ink = system('CanvasText');
  for (const kind of ['info', 'warning', 'stop']) {
    const row = '.banner[data-kind="' + kind + '"]';
    equal([style(row).backgroundColor, style(row).borderTopColor, style(row + ' p').color, style(row + ' > svg').color],
      [system('Canvas'), ink, ink, ink]);
  }
  equal([style('.loading i').borderTopWidth, style('.loading i').borderTopColor], ['1px', system('GrayText')]);
  for (let i = 1; i <= 6; i++) {
    equal(style('.loading i:nth-child(' + i + ')').backgroundColor, system('GrayText'));
  }
});
