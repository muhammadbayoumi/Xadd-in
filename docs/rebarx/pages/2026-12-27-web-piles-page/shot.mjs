// Draws concept v26 and the approved frame at the scale of our pictures, in a hidden Edge, and puts them beside ours: one sheet for
// each look and size in sheets/, and one close-up for each line of crops.json in crops/. It installs nothing. v26 takes its
// typefaces from the network. The other two's own pictures are kept in <folder>/v26 and <folder>/frame, to measure a close-up on.
// What a picture shows that the owner has not answered yet stands in its caption: waits below, and "waits" of a line of crops.json.
// usage: node shot.mjs <capture folder> [piles|pile-types|schedule|cage|drawing]
import { spawn } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
const pageName = process.argv[3] ?? 'piles', types = pageName === 'pile-types', schedule = pageName === 'schedule', cage = pageName === 'cage', drawing = pageName === 'drawing';
if (!process.argv[2] || !['piles', 'pile-types', 'schedule', 'cage', 'drawing'].includes(pageName)) throw new Error('Expected a capture folder and piles, pile-types, schedule, cage or drawing');
const here = import.meta.dirname, folder = resolve(process.argv[2]), temp = mkdtempSync(join(tmpdir(), 'piles-page-'));
const concept = pathToFileURL(join(here, '..', '2026-12-16-piles-module-concept-v26', 'v26.html')).href;
const drawn = pathToFileURL(join(here, '..', '..', '..', 'platform', 'pages', '2026-12-26-web-window-frame', 'index.html')).href;
// In Mint, light, the words of a row with a warning are black already.
const waits = (look) => look === 'mint-light' ? '1d, 2 and 4' : '1c, 1d, 2 and 4';
const looks = ['clay-light', 'clay-dark', 'mint-light', 'mint-dark'], high = { 1100: 640, 600: 400 };

// Our states that the other two have, and how each comes to them. v26's piles are words, so in no cell of it can a person type,
// choose from a list, mark a range or open a menu: refused, list, range and row-menu have nothing beside them.
const calculate = "document.querySelector('#v16calc').click()";
const v26States = drawing ? {
  rest: "document.querySelector('#v17mv').click(); document.querySelector('.mn17 [data-x17]').click(); document.querySelector('#ptabs [data-tab=sheet]').click()",
} : cage ? {
  rest: '',
  zone: `document.querySelector('[data-z14="spiral|0"]').dispatchEvent(new MouseEvent('click',{bubbles:true}))`,
  long: `document.querySelector('[data-zt15=long]').click(); document.querySelector('#main tr[data-z="long|0"]').scrollIntoView({block:'center'})`,
  spiral: `document.querySelector('#main tr[data-z="spiral|0"]').scrollIntoView({block:'center'})`,
  end: `const row = document.querySelector('#main tr[data-z="spiral|0"]'); row.scrollIntoView({block:'center'}); const card = row.closest('.tbl'); card.scrollLeft = card.scrollWidth`,
  rings: `document.querySelector('[data-zt15=rings]').click(); document.querySelector('#main tr[data-z="rings|0"]').scrollIntoView({block:'center'})`,
} : schedule ? {
  rest: calculate,
  edit: '',
  grid: calculate + "; document.querySelector('#v24bbs').scrollIntoView({block:'center'})",
  mass: calculate + "; document.querySelector('#main').scrollTop = document.querySelector('#main').scrollHeight",
} : types ? {
  rest: '',
  'new-row': "document.querySelector('#v16newtype').click()",
  end: "const card = document.querySelector('#main .tbl'); card.scrollLeft = card.scrollWidth",
  results: "const card = document.querySelector('#main .tbl'); card.scrollLeft = card.querySelector('th:nth-child(5)').offsetLeft - card.querySelector('th').offsetLeft",
  last: "for (let i = 0; i < 2; i++) document.querySelector('[data-v16del]').click(); const card = document.querySelector('#main .tbl'); card.scrollLeft = card.scrollWidth",
  cage: "document.querySelector('#side [data-pg=cage]').click()",
} : {
  rest: '',
  'new-row': `document.querySelector('#v11add').click()`,
  // It has no Drawing tab on Piles: the drawing stands on its Cage page.
  drawing: `document.querySelector('#side [data-pg="cage"]').click()`,
  expanded: `document.querySelector('#side [data-pg="cage"]').click(); document.querySelector('#v17mv').click(); document.querySelector('.mn17 [data-x17]').click()`,
  'pane-closed': `document.querySelector('#win').dataset.pane === 'open' && document.querySelector('#tPane').click()`,
  'sidebar-over': `document.querySelector('#win').dataset.pane === 'open' && document.querySelector('#tPane').click(); document.querySelector('#tSide').click()`,
  // Where it says what is wrong with the piles.
  issues: `document.querySelector('#ptabs [data-tab="issues"]').click()`,
  empty: `for (let one; (one = document.querySelector('#main [data-v11del]'));) one.click()`,
};
const frameStates = { rest: {}, banner: { banner: 'warn' }, expanded: { expanded: true }, 'pane-closed': { pane: null }, 'sidebar-over': { pane: null, sideOver: true } };

const edge = spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', ['--headless=new', '--disable-gpu', '--hide-scrollbars', '--remote-debugging-port=0', '--user-data-dir=' + join(temp, 'edge'), 'about:blank']);
const gone = new Promise((done) => edge.on('exit', done));
async function stop(words) {
  edge.kill();
  await gone;
  // Windows holds the files a moment longer.
  for (let left = 20; left > 0; left--) try { rmSync(temp, { recursive: true, force: true }); break; } catch { await new Promise((done) => setTimeout(done, 200)); }
  if (words) console.error(words);
  process.exit(words ? 1 : 0);
}
process.on('uncaughtException', (problem) => stop(problem.stack));
const must = (yes, words) => { if (!yes) throw new Error(words); };

const socket = new WebSocket(await new Promise((found) => edge.stderr.on('data', (data) => { const at = /ws:\S+/.exec(data); if (at) found(at[0]); })));
await new Promise((done) => { socket.onopen = done; });
let id = 0, session;
const waiting = {};
socket.onmessage = ({ data }) => { const answer = JSON.parse(data); if (answer.id) waiting[answer.id][answer.error ? 1 : 0](answer.error ? new Error(answer.error.message) : answer.result); };
const send = (method, params = {}) => new Promise((done, failed) => { waiting[++id] = [done, failed]; socket.send(JSON.stringify({ id, method, params, sessionId: session })); });
const { targetId } = await send('Target.createTarget', { url: 'about:blank' });
({ sessionId: session } = await send('Target.attachToTarget', { targetId, flatten: true }));
await send('Page.enable');
if (types || schedule || cage || drawing) {
  await send('Network.enable');
  await send('Network.setBlockedURLs', { urls: ['http://*', 'https://*'] });
}
const run = async (expression) => {
  const { result, exceptionDetails } = await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true });
  must(!exceptionDetails, `${exceptionDetails?.exception?.description}\nin ${expression}`);
  return result.value;
};
async function open(url, width, height, scale, dark = false) {
  await send('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'reduce' }, { name: 'prefers-color-scheme', value: dark ? 'dark' : 'light' }] });
  await send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: scale, mobile: false });
  await send('Page.navigate', { url: 'about:blank' });
  await send('Page.navigate', { url });
  for (let left = 500; !(await run(`location.href === ${JSON.stringify(url)} && document.readyState === 'complete'`)); left--) { must(left > 0, 'It never opened: ' + url); await new Promise((done) => setTimeout(done, 20)); }
}
const still = () => run('document.fonts.ready.then(() => new Promise((done) => requestAnimationFrame(() => requestAnimationFrame(() => done(true)))))');
const shoot = async ([x, y, width, height]) => Buffer.from((await send('Page.captureScreenshot', { format: 'png', captureBeyondViewport: true, clip: { x, y, width, height, scale: 1 } })).data, 'base64');
const boxOf = (element) => run(`(() => { const at = ${element}.getBoundingClientRect(); return [at.x + scrollX, at.y + scrollY, at.width, at.height]; })()`);
const sizeOf = (png) => [png.readUInt32BE(16), png.readUInt32BE(20)];

const ours = {}, theirs = { v26: {}, frame: {} };
const mine = (name) => {
  const file = join(folder, name + '.png');
  must(existsSync(file), `There is no ${name}.png in ${folder}. The test The_page_stands_whole writes it when MBI_WRITE_PICTURES names that folder.`);
  return ours[name] ??= readFileSync(file);
};
const scaleOf = (name) => sizeOf(mine(name))[0] / Number(name.split('-').at(-1));
function keep(whose, name, png) {
  mkdirSync(join(folder, whose), { recursive: true });
  writeFileSync(join(folder, whose, name + '.png'), png);
  theirs[whose][name] = png;
}

for (const look of looks) for (const width of [1100, 600]) {
  const [pack, theme] = look.split('-'), scale = scaleOf(`rest-${look}-${width}`);
  // The concept: its window alone, and the review's numbers, which lie over Add pile, are hidden. It is never lower than 600.
  for (const [state, way] of Object.entries(v26States)) {
    if (cage && state === 'end' && width !== 600) continue;
    if (schedule && state === 'grid' && (look !== 'clay-light' || width !== 1100)) continue;
    if (types && state !== 'rest' && (look !== 'clay-light' || width !== 1100)) continue;
    if (state === 'sidebar-over' && width > 600) continue;    // where it has room it makes the sidebar narrower instead
    const height = Math.max(600, high[width]);
    await open(concept, width + 28, height + 90, scale, theme === 'dark');
    await run(`document.head.insertAdjacentHTML('beforeend', '<style>.rvpin { display: none !important }</style>'); document.querySelector('#dLook [data-v="${pack}"]').click(); document.querySelector('#recog')?.click(); document.querySelector('#side [data-pg="${cage || drawing ? 'cage' : schedule ? 'schedule' : types ? 'types' : 'piles'}"]')?.click(); 1`);
    const page = await run(`document.querySelector('#main').innerText + ' | ' + document.querySelector('#side [aria-current="page"]')?.textContent + ' | ' + document.querySelector('#win').dataset.look`);
    const marks = cage || drawing ? ['P1', 'P2', 'P3', 'Spiral'] : schedule ? ['RebarX_BBS', 'RebarX_MassBySize', 'RebarX_MassByType'] : types ? ['P1', 'P2', 'P3', 'New pile type'] : ['A-01', 'A-02', 'A-03', 'B-01', 'B-02'];
    must(!page.includes('No RebarX element in this workbook') && marks.every(mark => page.includes(mark)) && (schedule || cage || drawing ? page.endsWith(' | ' + pack) : page.endsWith(`${types ? 'Pile types3' : 'Piles'} | ${pack}`)), `Wrong v26 page in ${look} at ${width}: ${page}`);
    if (schedule || (cage && !['rest', 'zone'].includes(state))) {
      await run("if (document.querySelector('#win').dataset.pane === 'open') document.querySelector('#tPane').click(); 1");
      await still();
    }
    await run(`{ ${way} }; 1`);
    if (cage && state === 'zone') must(await run(`!!document.querySelector('[data-z14="spiral|0"][aria-current=true]')`), 'First spiral band missing');
    if (drawing) must(await run("!!document.querySelector('#v15dxf') && document.querySelector('#d2').innerText.includes('Sheet')"), 'No widened Sheet');
    if (!types && !schedule && !cage && !drawing) must(await run(`Promise.all(['600 15px Poppins', '14px Inter'].map((font) => document.fonts.load(font))).then((found) => found.every((faces) => faces.length > 0), () => false)`), 'The typefaces of v26 did not come. They are on the network.');
    await still();
    const box = await boxOf(`document.querySelector('#win')`);
    must(Math.round(box[2]) === width && Math.round(box[3]) === height, `v26's window is ${box[2]} × ${box[3]} and not ${width} × ${height}.`);
    keep('v26', `${state}-${look}-${width}`, await shoot(box));
    if (drawing) {
      await run("document.querySelector('#v15dxf').scrollIntoView({block:'center'})");
      await still();
      const button = await boxOf("document.querySelector('#v15dxf')");
      must(button[1] >= box[1] && button[1] + button[3] <= box[1] + box[3], 'Export DXF outside the window');
      keep('v26', `export-${look}-${width}`, await shoot(box));
    }
  }
  if (schedule || cage || drawing) continue;
  // The frame: its page draws each picture again with its own code, one under the other, so none is made smaller.
  await open(drawn, 1240, 900, scale, theme === 'dark');
  await run(`document.head.insertAdjacentHTML('beforeend', '<style>.two { grid-template-columns: 1fr !important } .in { max-width: 1140px !important } * { animation: none !important; transition: none !important }</style>'); 1`);
  let wide = 1240;
  for (const [state, change] of Object.entries(frameStates)) {
    if (types && state !== 'rest') continue;
    must(await run(`typeof picture === 'function'`), 'The approved frame no longer draws a picture by its function picture.');
    await run(`document.querySelector('#states').replaceChildren(); picture('#states', ${JSON.stringify({ w: width, h: high[width], pane: 'drawing', look: pack, theme, ...change })}, ''); 1`);
    // It measures its pictures again when its page has another width.
    await send('Emulation.setDeviceMetricsOverride', { width: (wide = wide === 1240 ? 1241 : 1240), height: 900, deviceScaleFactor: scale, mobile: false });
    await still();
    const page = await run(`document.querySelector('#states .win').innerText`), box = await boxOf(`document.querySelector('#states .fit')`);
    must(page.includes('Pile types'), `The approved frame does not show its page in ${look} at ${width}: ${page}`);
    must(Math.round(box[2]) === width && Math.round(box[3]) === high[width], `The approved frame's window is ${box[2]} × ${box[3]} and not ${width} × ${high[width]}.`);
    keep('frame', `${state}-${look}-${width}`, await shoot(box));
  }
}

// ---- What is put side by side
const text = (words) => words.replaceAll('&', '&amp;').replaceAll('<', '&lt;');
const image = (png, more) => `<img src="data:image/png;base64,${png.toString('base64')}" ${more}>`;
async function draw(file, style, body) {
  writeFileSync(join(temp, 'sheet.html'), `<!doctype html><meta charset="utf-8"><style>body { margin: 0; width: max-content; background: #6b6b6b; color: #fff; font: 14px/20px "Segoe UI", sans-serif } figure, p { margin: 0 } ${style}</style><body>${body}</body>`);
  await open(pathToFileURL(join(temp, 'sheet.html')).href, 2400, 1200, 1);
  await still();
  writeFileSync(file, await shoot(await boxOf('document.body')));
}
if (drawing) {
  const out = join(here, '..', '2026-12-28-web-drawing', 'sheets');
  mkdirSync(out, { recursive: true });
  const placement = pathToFileURL(join(here, '..', '2026-12-20-t6-sheet-placement', 'index.html')).href;
  for (const look of looks) {
    const pack = look.split('-')[0];
    await open(placement, 2400, 1200, 1);
    await run(`document.body.replaceChildren(document.querySelector('#${pack}-a figure svg')); document.body.style='margin:0;padding:0'; document.querySelector('svg').style='display:block;width:1100px;height:640px'`);
    await still();
    const a = await shoot(await boxOf("document.querySelector('svg')"));
    for (const width of [1100, 600]) {
      const key = `${look}-${width}`;
      const states = { rest: 'Sheet 2 · Fit', head: 'Pile head', three: 'Sheet 3 · sections', warning: 'Warnings', none: 'No sheet', menu: 'Export options', pane: 'Drawing beside the pane' };
      if (key === 'clay-light-1100') states.omitted = 'Type not drawn';
      for (const [state, title] of Object.entries(states)) {
        const panels = [[mine(state + '-' + key), `Build 19 · ${look.replace('mint', 'supabase')} · ${width} × ${high[width]}`],
          [theirs.v26[(state === 'menu' ? 'export-' : 'rest-') + key], `v26 · Sheet · ${width} × ${Math.max(600, high[width])}`]];
        if (state === 'rest') panels.push([a, `O1 · A · ${pack} light · 1100 × 640`]);
        await draw(join(out, state + '-' + key + '.png'), 'body { padding: 12px } main { display:flex; gap:12px } img { display:block; margin-top:6px } h1 { font-size:18px; margin:0 0 10px }',
          `<h1>${title}</h1><main>${panels.map(([png, label]) => `<figure>${label}${image(png, 'width=' + width)}</figure>`).join('')}</main>`);
      }
    }
  }
  await stop();
}
if (types || schedule || cage) {
  const out = join(here, '..', cage ? '2026-12-28-web-cage' : schedule ? '2026-12-28-web-schedule' : '2026-12-28-web-pile-types', 'sheets');
  mkdirSync(out, { recursive: true });
  const states = cage ? {
    rest: ['rest', 'Cage · P1 on opening Drawing'],
    zone: ['zone', 'P1 · first spiral zone · marked bars and band'],
    list: ['long', 'Bar · F4 beside the plain diameter field'],
    refused: ['long', 'Refused Length · v26 keeps its example'],
    pitch: ['spiral', 'Pitch 148 · warning Z-07 · v26 unchanged'],
    rings: ['rings', 'Last ring zone removed · v26 example alongside'],
    start: ['rest', 'No pile type · v26 starts with three'],
    end: ['end', 'Spiral · scrolled to the right'],
  } : schedule ? {
    rest: ['rest', 'Bar schedule · up to date'],
    edit: ['edit', 'After an edit · old rows and Calculate'],
    partial: ['rest', 'Case 18 · spiral and rings omitted · v26 example alongside'],
    start: ['rest', 'New project · v26 has only the example schedule'],
    mass: ['mass', 'Mass by bar size and by pile type'],
  } : {
    rest: ['rest', 'Pile types with Drawing open'],
    end: ['end', 'Scrolled to the last column'],
    refused: ['rest', 'Refused Diameter · v26 has no in-place editor'],
    'new-row': ['new-row', 'Add before entering the mark · v26 supplies P4'],
    banner: ['new-row', 'P4 entered · bars and zones copied from P3'],
    checks: ['results', 'P1 · Checks after rounding the pitch'],
    last: ['last', 'One type left · compare the delete controls'],
    empty: ['last', 'After pressing the bin · v26 keeps its last type'],
    pitch: ['cage', 'P1 · typed pitch and warning in Cage'],
  };
  for (const look of looks) for (const width of [1100, 600]) {
    for (const [state, [reference, title]] of Object.entries(states)) {
      if (cage && state === 'end' && width !== 600) continue;
      if (types && state !== 'rest' && (look !== 'clay-light' || width !== 1100)) continue;
      const key = `${look}-${width}`, file = schedule || cage ? state + '-' + key : state === 'rest' ? key : state;
      const panels = [[mine(`${state}-${key}`), `Build ${cage ? 19 : 18} · ${look.replace('mint', 'supabase')} · ${width} × ${high[width]}`],
        [theirs.v26[`${reference}-${key}`], `Concept v26 · ${look} · ${width} × ${Math.max(600, high[width])}`]];
      if (types && state === 'rest') panels.push([theirs.frame['rest-' + key], 'Approved frame · shell only']);
      await draw(join(out, file + '.png'), 'body { padding: 16px } main { display:flex; gap:16px } img { display:block; margin-top:8px } h1 { font-size:18px; margin:0 0 12px }',
        `<h1>${text(title)}</h1><main>${panels.map(([png, label]) => `<figure>${text(label)}${image(png, 'width=' + width)}</figure>`).join('')}</main>`);
    }
  }
  if (cage) {
    const name = 'zone-clay-light-1100';
    await draw(join(out, 'selection.png'),
      'body { display:flex; gap:12px; padding:12px } figure { width:420px; overflow:hidden } img { display:block; margin-left:-680px }',
      [['Build 19 · first spiral', mine(name)], ['Concept v26 · first spiral', theirs.v26[name]]].map(([label, png]) =>
        `<figure>${label}${image(png, 'width=1100')}</figure>`).join(''));
  }
  if (schedule) {
    const name = 'rest-clay-light-1100';
    for (const [spot, top, height] of [['copy', 0, 45], ['stamp', 45, 350]]) {
      await draw(join(out, spot + '.png'),
        'body { padding: 12px } figure { overflow:hidden; height:' + height + 'px } img { display:block; margin-top:-' + top + 'px }',
        [['Build 18', mine(name)], ['Concept v26', theirs.v26[name]]].map(([label, png]) =>
          `<p>${label}</p><figure>${image(png, 'width=1100')}</figure>`).join(''));
    }
    await draw(join(out, 'grid.png'), 'body { display:flex; gap:12px; padding:12px } img { display:block }',
      `<figure>Build 18 · case 01${image(mine(name), 'width=1100')}</figure><figure>Concept v26 · schedule scrolled into view${image(theirs.v26['grid-clay-light-1100'], 'width=1100')}</figure>`);
  }
  console.log(cage ? '60 Cage pairs and a detail drawn offline.' : schedule ? '40 Bar schedule pairs and 3 details drawn offline.' : '8 Pile types sheets and 8 states drawn offline.');
  await stop();
}
for (const each of ['sheets', 'crops']) { rmSync(join(here, each), { recursive: true, force: true }); mkdirSync(join(here, each)); }
const said = (look) => look.replace('-', ', ').replace(/^./, (first) => first.toUpperCase());
for (const look of looks) for (const width of [1100, 600]) {
  const name = `rest-${look}-${width}`, shown = Math.round(width * 2 / 3), size = `${width} × ${high[width]}`;
  await draw(join(here, 'sheets', `${look}-${width}.png`), `body { display: flex; gap: 16px; padding: 16px; align-items: start } figure { width: ${shown}px } img { width: 100%; display: block; margin-bottom: 8px }`,
    [[mine(name), `The built page. ${said(look)}, ${size}, the cursor on A-01 and the pane on Plan. Waits for the owner: ${waits(look)}.`],
      [theirs.v26[name], `Concept v26, its Piles page. ${said(look)}, ${width} × ${Math.max(600, high[width])}${high[width] < 600 ? ': it is never lower than 600' : ''}.`],
      [theirs.frame[name], `The approved frame of 2026-12-26. ${said(look)}, ${size}. It draws the page Pile types, so only what stands round the page is compared.`],
    ].map(([png, words]) => `<figure>${image(png, '')}<figcaption>${text(words)}</figcaption></figure>`).join(''));
}
// One place of ours over the same place of theirs, at the real size; ours alone where theirs is left out. A box is x, y, width and
// height in the window's own pixels.
const part = (png, [x, y, width, height], scale) => `<div style="width:${width * scale}px;height:${height * scale}px;overflow:hidden">${image(png, `style="display:block;margin:${-y * scale}px 0 0 ${-x * scale}px"`)}</div>`;
const crops = JSON.parse(readFileSync(join(here, 'crops.json'), 'utf8'));
for (const { id, ours: own, theirs: other, words, waits: asked } of crops) {
  const scale = scaleOf(own.picture), whose = other?.frame ? 'frame' : 'v26', name = other?.[whose];
  must(!other || theirs[whose][name], `${id}: there is no ${whose} picture ${name}. There are ${Object.keys(theirs[whose]).join(', ')}.`);
  await draw(join(here, 'crops', id + '.png'), 'body { display: grid; gap: 4px; padding: 12px; justify-items: start } p + div { margin-bottom: 8px } .words { width: 0; min-width: 100% }',
    `<p>The built page</p>${part(mine(own.picture), own.box, scale)}${other ? `<p>${whose === 'v26' ? 'Concept v26' : 'The approved frame'}</p>${part(theirs[whose][name], other.box, scale)}` : ''}<p class="words">${text(words)}${asked ? ` Waits for the owner: ${asked}.` : ''}</p>`);
}
console.log(`${looks.length * 2} sheets and ${crops.length} close-ups are drawn. v26 showed its Piles page and the frame its window each time.`);
await stop();
