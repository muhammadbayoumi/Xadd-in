// Opens index.html in a hidden Edge, checks every picture and the live window, and saves pictures.
// usage: node check.mjs <folder for pictures>
import { spawn } from 'node:child_process'; import { mkdtempSync, writeFileSync, mkdirSync, rmSync } from 'node:fs'; import { tmpdir } from 'node:os'; import { join, dirname } from 'node:path'; import { fileURLToPath, pathToFileURL } from 'node:url';
const here = dirname(fileURLToPath(import.meta.url)), out = process.argv[2]; mkdirSync(out, { recursive: true });
const prof = mkdtempSync(join(tmpdir(), 'frame-')), edge = spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', ['--headless=new', '--disable-gpu', '--hide-scrollbars=false', '--remote-debugging-port=0', '--user-data-dir=' + prof, 'about:blank']);
const url = await new Promise(r => edge.stderr.on('data', d => { const m = /ws:\S+/.exec(d); if (m) r(m[0]); }));
const ws = new WebSocket(url); await new Promise(r => ws.onopen = r); let id = 0; const wait = {}, errors = [];
ws.onmessage = e => { const m = JSON.parse(e.data); if (m.id) { m.error ? wait[m.id][1](new Error(JSON.stringify(m.error))) : wait[m.id][0](m.result); } else if (m.method === 'Runtime.exceptionThrown') errors.push(m.params.exceptionDetails.exception?.description || m.params.exceptionDetails.text); };
let session; const send = (method, params = {}) => new Promise((a, b) => { wait[++id] = [a, b]; ws.send(JSON.stringify({ id, method, params, sessionId: session })); });
const { targetId } = await send('Target.createTarget', { url: 'about:blank' }); ({ sessionId: session } = await send('Target.attachToTarget', { targetId, flatten: true }));
await send('Runtime.enable'); await send('Page.enable');
const js = async x => { const r = await send('Runtime.evaluate', { expression: x, awaitPromise: true, returnByValue: true }); if (r.exceptionDetails) throw new Error(r.exceptionDetails.exception?.description); return r.result.value; };
const size = (w, h, m = false) => send('Emulation.setDeviceMetricsOverride', { width: w, height: h, deviceScaleFactor: 1, mobile: m });
const open = async () => { await send('Page.navigate', { url: pathToFileURL(join(here, 'index.html')).href }); await new Promise(r => setTimeout(r, 1500)); await js('document.fonts.ready.then(()=>1)'); await new Promise(r => setTimeout(r, 400)); };
const shot = async (name, clip) => writeFileSync(join(out, name + '.png'), Buffer.from((await send('Page.captureScreenshot', { format: 'png', captureBeyondViewport: true, clip: { ...clip, scale: 1 } })).data, 'base64'));
// one column wide enough that no picture is scaled
await size(1240, 900); await open(); await js(`document.head.insertAdjacentHTML('beforeend','<style>.two{grid-template-columns:1fr!important}.in{max-width:1140px!important}*{animation:none!important;transition:none!important}</style>');dispatchEvent(new Event('resize'));1`);
await size(1241, 900); await new Promise(r => setTimeout(r, 800));
const CHECK = `(() => { const lum=c=>{const f=c.map(v=>(v/=255)<=.04045?v/12.92:((v+.055)/1.055)**2.4);return .2126*f[0]+.7152*f[1]+.0722*f[2]};
 const cv=document.createElement('canvas').getContext('2d',{willReadFrequently:true}); cv.canvas.width=cv.canvas.height=1;
 const rgb=(c,b)=>{cv.fillStyle=\`rgb(\${b})\`;cv.fillRect(0,0,1,1);cv.fillStyle=c;cv.fillRect(0,0,1,1);return [...cv.getImageData(0,0,1,1).data].slice(0,3)};
 const ground=(e,win)=>{const up=[];for(let x=e;x;x=x.parentElement){up.unshift(x);if(x===win)break}return up.reduce((b,x)=>{const c=getComputedStyle(x);return rgb(c.backgroundColor,b)},[255,255,255])};
 return [...document.querySelectorAll('.win')].map((w,i)=>{const bad=[],W=w.getBoundingClientRect(),dim=w.querySelector('.dim');let low=99;
  for(const e of w.querySelectorAll('*')){ if(e.closest('svg')||dim&&!dim.contains(e))continue; const own=[...e.childNodes].some(n=>n.nodeType===3&&n.data.trim()); if(!own)continue; const st=getComputedStyle(e); if(st.display==='none'||!e.getClientRects().length)continue;
   const r=e.getBoundingClientRect(), say=e.textContent.trim().slice(0,30);
   if(e.scrollWidth>e.clientWidth+1&&e.clientWidth&&!e.classList.contains('cut')&&st.display!=='inline')bad.push('wide: '+say); if(e.classList.contains('cut')&&e.scrollWidth>e.clientWidth)bad.push('cut: '+say+' '+e.clientWidth+'/'+e.scrollWidth);
   if(!e.closest('.grid,.side nav,.cols')&&(r.right>W.right+1||r.bottom>W.bottom+1||r.left<W.left-1))bad.push('outside: '+say);
   if(!e.closest('[aria-disabled=true],.tip')){const b=ground(e,w),f=rgb(st.color,b),a=lum(f),c=lum(b),k=(Math.max(a,c)+.05)/(Math.min(a,c)+.05);low=Math.min(low,k);if(k<4.5)bad.push('contrast '+k.toFixed(2)+': '+say)} }
  const head=[...w.querySelectorAll('.page-head > *, .nav-head > *')].filter(e=>e.getBoundingClientRect().width).map(e=>[e.getBoundingClientRect(),e]); for(let a=0;a<head.length;a++)for(let b=a+1;b<head.length;b++){const p=head[a][0],q=head[b][0];if(p.left<q.right-1&&q.left<p.right-1)bad.push('head overlap '+head[a][1].className+'/'+head[b][1].className)}
  const g=s=>w.querySelector(s)?Math.round(w.querySelector(s).getBoundingClientRect().width):0;
  const t=[...w.querySelectorAll('.draw text')].map(e=>[e.getBoundingClientRect(),e.textContent]),D=w.querySelector('.draw')?.getBoundingClientRect(); if(D&&!/grow/.test(w.parentNode.dataset.l||''))for(let a=0;a<t.length;a++){const p=t[a][0];if(p.right<D.left||p.left>D.right||p.bottom<D.top||p.top>D.bottom)continue;if(p.right>D.right+1||p.left<D.left-1)bad.push('label off '+t[a][1]);for(let b=a+1;b<t.length;b++){const q=t[b][0];if(p.left<q.right-1&&q.left<p.right-1&&p.top<q.bottom-4&&q.top<p.bottom-4)bad.push('labels meet '+t[a][1]+' | '+t[b][1])}}
  return {i,name:w.closest('.two > div')?.querySelector('h3')?.textContent||'live',side:g('.side'),page:g('.page'),pane:g('.pane'),low:+low.toFixed(2),bad}})})()`;
const res = await js(CHECK); for (const r of res) console.log(r.i, r.name, `| ${r.side} ${r.page} ${r.pane} | ${r.low}`, r.bad.length ? '\n    ' + [...new Set(r.bad)].join('\n    ') : '');
const boxes = await js(`[...document.querySelectorAll('.fit')].map(e=>{const r=e.getBoundingClientRect();return {x:r.x+scrollX,y:r.y+scrollY,width:r.width,height:r.height}})`);
for (let i = 0; i < boxes.length; i++) await shot(String(i).padStart(2, '0'), boxes[i]);
// the whole page, wide and on a phone
for (const [n, w, m] of [['page-1280', 1280, false], ['page-390', 390, true]]) { await size(w, 900, m); await open(); const h = await js('document.documentElement.scrollHeight'); console.log(n, h, 'overflow', await js('document.documentElement.scrollWidth - innerWidth')); await shot(n, { x: 0, y: 0, width: w, height: Math.min(h, 16000) }); }
// the live window, pressed
await size(1280, 900); await open();
const press = q => js(`document.querySelector('#live [data-do="${q}"]').click();1`), st = q => js(`(()=>{const w=document.querySelector('#live .win'),g=s=>w.querySelector(s)?Math.round(w.querySelector(s).getBoundingClientRect().width):0;return [g('.side'),g('.page'),g('.pane'),w.querySelectorAll('.menu').length,w.querySelectorAll('.dim').length,document.activeElement?.dataset?.do||''].join(' ')})()`);
const steps = []; const say = async n => { steps.push(n + ': ' + await st()); const w = await js(`(()=>{const g=q=>document.querySelector('#live '+q)?.getBoundingClientRect(),p=g('.page'),n=g('.pane'),a=g('.side');const hit=(x,y)=>x&&y&&x.width&&y.width&&x.left<y.right-1&&y.left<x.right-1;const over=document.querySelector('#live .over');return [hit(p,n)?'PAGE UNDER PANE':'',!over&&hit(p,a)?'PAGE UNDER SIDE':'',document.activeElement===document.body?'FOCUS LOST':''].filter(Boolean).join(', ')})()`); if (w) steps.push('    FAULT ' + w); };
const mouse = async (type, x, y) => send('Input.dispatchMouseEvent', { type, x, y, button: 'left', buttons: type === 'mouseReleased' ? 0 : 1, clickCount: 1 }), keyp = async (k, code) => { for (const type of ['keyDown', 'keyUp']) await send('Input.dispatchKeyEvent', { type, key: k, code: k, windowsVirtualKeyCode: code }); };
await say('start'); await press('side'); await say('sidebar off'); await press('side'); await press('menu:account'); await say('account menu'); await keyp('Escape', 27); await say('Escape');
await press('menu:account'); await press('dialog:settings'); await say('settings'); await press('set:look:mint'); steps.push('look ' + await js(`document.querySelector('#live .win').dataset.look`)); await keyp('Escape', 27); await say('closed');
for (const [q, dx] of [['side', -300], ['side', 500], ['pane', 300], ['pane', -400]]) { await js(`document.querySelector('#live').scrollIntoView();1`); const p = await js(`(()=>{const r=document.querySelector('#live [data-edge="${q}"]').getBoundingClientRect();return [r.x+4,r.y+200]})()`); await mouse('mousePressed', ...p); await mouse('mouseMoved', p[0] + dx / 2, p[1]); await mouse('mouseMoved', p[0] + dx, p[1]); await mouse('mouseReleased', p[0] + dx, p[1]); await say(`drag ${q} ${dx}`); }
const enter = async q => { await js(`[...document.querySelectorAll('#live [data-id]')].find(e=>e.dataset.id==='${q}').focus();1`); await keyp('Enter', 13); await js(`document.activeElement.click();1`); };
await press('activity'); await say('activity'); await press('pane'); await say('pane back'); await press('menu:move'); await press('move:left'); await say('left');
for (const w of [1100, 900, 600]) { await js(`document.querySelector('[data-set="w:${w}"]').click();document.querySelector('#live [data-id="side"]').focus();1`); if (!await js(`!!document.querySelector('#live .pane')`)) await press('pane'); await say(`left ${w}`); await press('side'); await say(`left ${w}, side`); await press('pane'); await say(`left ${w}, no pane`); await press('pane'); await press('side'); await say(`left ${w}, back`); }
await js(`document.querySelector('[data-set="again"]').click();document.querySelector('#live [data-id="side"]').focus();1`);
await press('menu:move'); await press('expand'); await say('expanded'); await press('menu:move'); await press('expand'); await say('not expanded');
await press('projects'); await say('projects'); await press('back'); await say('back'); await press('new'); await say('new'); await press('menu:title'); await press('dialog:close'); await say('close question'); await press('closed'); await say('closed one');
await js(`document.querySelector('[data-set="again"]').click();document.querySelector('#live [data-id="side"]').focus();1`);
const focus = () => js(`document.activeElement.dataset.id||document.activeElement.tagName`);
for (const [id, k, code] of [['type:P1', 'ArrowRight', 39], ['tab:drawing', 'ArrowRight', 39]]) { await js(`[...document.querySelectorAll('#live [data-id]')].find(e=>e.dataset.id==='${id}').focus();1`); await keyp(k, code); steps.push(id + ' ' + k + ' -> ' + await focus()); }
await press('menu:account'); await press('dialog:settings'); await press('set:look:mint'); await js(`document.querySelector('#live [data-id="set:look:mint"]').focus();1`); await keyp('ArrowLeft', 37); steps.push('Look, left -> ' + await focus() + ' ' + await js(`document.querySelector('#live .win').dataset.look`)); await keyp('Escape', 27); steps.push('Escape -> ' + await focus());
console.log(steps.join('\n')); console.log('errors', errors);
ws.close(); edge.kill(); await new Promise(r => edge.on('exit', r)); for (let i = 0; i < 20; i++) try { rmSync(prof, { recursive: true, force: true }); break; } catch { await new Promise(r => setTimeout(r, 200)); }
process.exit(errors.length ? 1 : 0);
