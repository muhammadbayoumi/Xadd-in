import { test, equal, open, click, mouse, press } from './run.js';

const accent = 'rgb(1, 1, 1)', tertiary = 'rgb(2, 2, 2)', muted = 'rgb(3, 3, 3)', ring = 'rgb(4, 4, 4)';
const long = 'A very long title which cannot possibly fit on a single line';

async function sidebar(look = 'clay.light') {
  const page = await open('/tests/navigation.html'), root = page.document.documentElement;
  root.dataset.theme = look;
  for (const [role, colour] of Object.entries({ accent, tertiary, 'muted-foreground': muted, ring, border: muted, foreground: ring }))
    root.style.setProperty('--color-' + role, colour);
  const get = (id) => page.document.getElementById(id);
  const box = (id) => get(id).getBoundingClientRect();
  const style = (id) => page.getComputedStyle(get(id));
  const over = (id) => mouse('mouseMoved', box(id).x + 4, box(id).y + 4);
  const away = () => mouse('mouseMoved', 500, 400);
  const paint = () => new Promise((resolve) => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
  await away();
  return { page, get, box, style, over, away, paint };
}

test('Navigation rows follow the drawing', async () => {
  const { get, box, style } = await sidebar();
  const ids = ['first', 'second', 'fold', 'child', 'heading', 'current'];
  equal(ids.map((id) => box(id).y), [6, 40, 88, 122, 156, 184]);
  equal(ids.map((id) => get(id).querySelector('span').getBoundingClientRect().x), [43, 43, 43, 43, 64, 64]);
  for (const id of ids.filter((id) => id !== 'heading')) equal([box(id).x, box(id).height, box(id).right], [8, 32, 311]);
  equal([box('icon').x, box('icon').width, style('heading').lineHeight], [19, 16, '16px']);
});

test('Navigation corners and fills in each look', async () => {
  for (const look of ['clay.light', 'clay.dark', 'supabase.light', 'supabase.dark']) {
    const { page, get, style, over } = await sidebar(look);
    await over('first');
    equal([style('first').borderRadius, style('first').backgroundColor], [look.startsWith('clay') ? '8px' : '6px', accent]);
    equal(page.getComputedStyle(get('first'), '::before').content, 'none');
    await over('current');
    equal(style('current').backgroundColor, tertiary);
    const mark = page.getComputedStyle(get('current'), '::before');
    equal([mark.position, mark.width, mark.backgroundColor, page.getComputedStyle(get('current').firstChild).fontWeight],
      ['absolute', '3px', ring, '600']);
    await over('off');
    equal(style('off').backgroundColor, 'rgba(0, 0, 0, 0)');
  }
});

test('The current mark keeps space for focus and text', async () => {
  const { page, get, box, style } = await sidebar('contrast');
  const button = get('second');
  const positions = () => [...button.children].map(item => item.getBoundingClientRect().left);
  const before = positions();
  button.ariaCurrent = 'page';
  get('first').focus();
  await press('Tab');
  const mark = page.getComputedStyle(button, '::before');
  equal([positions(), style('second').outlineWidth, style('second').outlineOffset, mark.backgroundColor],
    [before, '2px', '-4px', style('second').color]);
  equal(parseFloat(mark.left) > 4 && parseFloat(mark.left) + parseFloat(mark.width) < before[0] - box('second').left, true);
  button.ariaDisabled = 'true';
  equal(mark.content, 'none');
});

test('Counts stand at the end', async () => {
  const { box, style } = await sidebar();
  equal([box('current').right - box('count').right, style('count').fontSize, style('count').color, style('count').fontVariantNumeric],
    [8, '12px', muted, 'tabular-nums']);
});

test('A short title and its chevron stay put', async () => {
  const { box, style, over, paint } = await sidebar();
  await paint();
  const x = box('title').right;
  equal([style('title').maskImage, box('arrow').x, box('arrow').width, style('arrow').color], ['none', x + 6, 14, muted]);
  await over('fold');
  equal([box('arrow').x, style('title').maskImage], [x + 6, 'none']);
});

test('A long title fades and yields to the ellipsis', async () => {
  const { page, get, box, style, over, paint } = await sidebar();
  get('title').textContent = long;
  await paint();
  equal([box('title').width, style('title').maskImage.includes('24px'), style('more').opacity], [240, true, '0']);
  await over('fold');
  await paint();
  const more = box('more');
  equal([box('title').width, style('more').opacity, more.width, more.height, box('fold').right - more.right], [214, '1', 28, 28, 2]);
  equal(page.document.elementFromPoint(more.x + 14, more.y + 14).closest('button').id, 'more');
});

test('Arabic fades on the left', async () => {
  const { get, style, paint } = await sidebar();
  get('title').textContent = 'عنوان طويل للغاية لا يتسع له سطر واحد في القائمة الجانبية';
  await paint();
  equal([style('title').direction, style('title').maskImage.includes('to left')], ['rtl', true]);
});

test('Tab reveals both buttons in turn', async () => {
  const { page, get, style } = await sidebar();
  get('second').focus();
  await press('Tab');
  equal([page.document.activeElement.id, style('more').opacity, style('fold').outlineColor, style('fold').outlineOffset], ['fold', '1', ring, '-2px']);
  await press('Tab');
  equal([page.document.activeElement.id, style('more').opacity], ['more', '1']);
});

test('A pointer press leaves no ellipsis behind', async () => {
  const { get, style, away } = await sidebar();
  await click(get('fold'));
  await away();
  equal(style('more').opacity, '0');
});

test('An open menu keeps the row lit', async () => {
  const { get, style, box } = await sidebar();
  get('title').textContent = long;
  get('more').setAttribute('aria-expanded', 'true');
  equal([style('more').opacity, style('fold').backgroundColor, box('title').width], ['1', accent, 214]);
});

test('The foot keeps the letter and chevron', async () => {
  const { get, box, style, paint, over, away } = await sidebar();
  await paint();
  equal([box('foot').height, style('foot').borderTopWidth, box('letter').x, box('letter').width, box('letter').height], [40, '1px', 14, 20, 20]);
  equal([box('name').x, style('name').maskImage.includes('24px'), box('end').right], [42, true, 305]);
  await over('foot');
  equal(style('foot').backgroundColor, accent);
  get('foot').setAttribute('aria-expanded', 'true');
  await away();
  equal(style('foot').backgroundColor, accent);
});

test('Contrast keeps all parts legible', async () => {
  const { get, style, over } = await sidebar('contrast');
  const system = (name) => { get('second').style.color = name; return style('second').color; };
  get('fold').append(get('count'));
  await over('fold');
  for (const id of ['title', 'icon', 'count', 'arrow', 'more']) equal([id, style(id).color], [id, system('HighlightText')]);
  get('fold').focus();
  equal([style('fold').outlineColor, style('fold').outlineOffset], [system('HighlightText'), '-4px']);
  await over('foot');
  equal([style('letter').color, style('letter').backgroundColor, style('off').color], [system('CanvasText'), system('Canvas'), system('GrayText')]);
});
