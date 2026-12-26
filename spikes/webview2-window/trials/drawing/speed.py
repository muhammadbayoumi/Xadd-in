import sys
scene=open(sys.argv[1],encoding='utf-8').read().replace('</','<\\/'); js=open('drawing.js',encoding='utf-8').read().replace('export function','function')
open(sys.argv[2],'w',encoding='utf-8').write('''<!doctype html><meta charset=utf-8><style>html,body{margin:0;height:100%%;overflow:hidden}svg{width:1100px;height:777px}.line{stroke:#000}.area{fill:#888}.dot,.text{fill:#000}.halo{fill:#fff}.text{font-family:"Segoe UI";white-space:pre}</style><body><pre id=o></pre><script type=module>%s
const scene=%s;const frame=()=>new Promise(r=>requestAnimationFrame(r));const med=a=>a.sort((x,y)=>x-y)[a.length>>1],p95=a=>a.sort((x,y)=>x-y)[Math.floor(a.length*.95)];
const t=[];let svg;for(let i=0;i<8;i++){const t0=performance.now();const s=draw(scene);svg?.remove();document.body.prepend(s);s.getBoundingClientRect();t.push(performance.now()-t0);svg=s;await frame()}
async function run(f){const d=[];let last=performance.now();for(let i=0;i<90;i++){f(i);await frame();const now=performance.now();d.push(now-last);last=now}return 'median '+med(d).toFixed(1)+' ms, 95%% '+p95(d).toFixed(1)+' ms'}
const W=scene.w,H=scene.h;
const pan=await run(i=>svg.setAttribute('viewBox',(i)+' '+(i/2)+' '+W/4+' '+H/4));
const zoom=await run(i=>{const k=1+i/10;svg.setAttribute('viewBox',(W/2-W/2/k)+' '+(H/2-H/2/k)+' '+W/k+' '+H/k)});
const pick=await run(i=>{for(const e of svg.querySelectorAll('.on'))e.classList.remove('on');for(const e of svg.querySelectorAll('[data-e$="0'+(i%%9+1)+'"]'))e.classList.add('on')});
document.getElementById('o').textContent='elements '+svg.querySelectorAll('*').length+' | build and lay out: first '+t[0].toFixed(1)+', median '+med(t.slice(1)).toFixed(1)+' ms | pan '+pan+' | zoom '+zoom+' | highlight '+pick;
</script>''' % (js,scene))
