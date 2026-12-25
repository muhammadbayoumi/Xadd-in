// Independently selected light and dark samples. All palettes are local approximations.
function mountCodeThemes(dialog,icon){
 const host=dialog.querySelector('.samples');
 const popup=dialog.querySelector('#themes'),list=popup.querySelector('#themeList');
 const search=popup.querySelector('input'),empty=popup.querySelector('#noThemes');
 const palettes={
  light:[
   ['mbi-clay Light','#fcfaf7','#352a24','#804133','#275b91','#894605'],
   ['mbi-mint Light','#f1faf6','#152e26','#006642','#005584','#805200'],
   ['Claude Light','#fff','#1e1c1a','#6e26c9','#005bcc','#9d3306'],
   ['GitHub Light','#fff','#202631','#b21d2e','#6339ad','#154479'],
   ['GitHub Light High Contrast','#fff','#000','#840013','#421e90','#002d5e'],
   ['Pierre Light','#f8f8fa','#16171a','#904561','#175b91','#005a43'],
   ['VS Code Light','#fff','#000','#0000ba','#655000','#a31515'],
   ['One Light','#fafafa','#383a42','#923398','#25569c','#416e19'],
   ['Catppuccin Latte','#eff1f5','#343646','#7023b9','#124aaa','#366612'],
   ['Solarized Light','#fdf6e3','#344647','#586700','#126599','#00615b'],
   ['Vitesse Light','#fbfbfb','#303733','#a24332','#006469','#77560c'],
   ['Min Light','#fff','#252525','#91343c','#3b5892','#47601b'],
   ['Paper','#faf6ed','#392611','#7332a3','#0c5689','#8c4100']
  ],
  dark:[
   ['mbi-clay Dark','#242220','#faf5f1','#f1ae88','#a6d5ff','#fdcd98'],
   ['mbi-mint Dark','#12241e','#e6fff4','#6ae2b5','#97d6ff','#f0d696'],
   ['Claude Dark','#191919','#f7f7f7','#d79fff','#8cd6ff','#ffbd91'],
   ['GitHub Dark','#0d1117','#e6edf3','#ff9290','#d2abff','#a5d6ff'],
   ['GitHub Dark High Contrast','#010409','#fff','#ffa39f','#dfc2ff','#b6e3ff'],
   ['Pierre Dark','#1c1d22','#fcfcff','#f2afcd','#91d1ff','#8aebc6'],
   ['VS Code Dark','#1e1e1e','#ddd','#86c8fa','#dcdcaa','#efb498'],
   ['One Dark','#282c34','#e3e6ed','#dd98e8','#84c6ff','#b3df92'],
   ['Catppuccin Mocha','#1e1e2e','#cdd6f4','#cba6f7','#89b4fa','#a6e3a1'],
   ['Solarized Dark','#002b36','#e3eeee','#c9d87b','#87caf5','#7addcd'],
   ['Vitesse Dark','#121212','#ecf0ee','#ff9b8b','#75e9e4','#f3cd73'],
   ['Min Dark','#202020','#fefefe','#ffa6a4','#b4ceff','#cbef8c'],
   ['Ocean','#102231','#d9f3ff','#bcadff','#6de6fe','#ffda86']
  ]
 };
 let open=null,active=-1;
 function dismiss(returnFocus=false){
  if(!open)return;
  const {button}=open;
  open=null;
  button.setAttribute('aria-expanded','false');
  popup.hidden=true;
  search.removeAttribute('aria-activedescendant');
  list.replaceChildren();
  if(returnFocus)button.focus({preventScroll:true});
 }
 function place(){
  if(!open)return;
  const r=open.button.getBoundingClientRect(), frame=dialog.getBoundingClientRect();
  const above=r.top-frame.top-12,below=frame.bottom-r.bottom-12;
  const up=above>=322 || above>below;
  popup.style.width=r.width+'px';
  popup.style.left=r.left+'px';
  popup.style.maxHeight=Math.min(322,Math.max(above,below))+'px';
  popup.style.top=up?'auto':r.bottom+6+'px';
  popup.style.bottom=up?window.innerHeight-r.top+6+'px':'auto';
 }
 function highlight(i,scroll=true){
  list.children[active]?.classList.remove('active');
  active=i;
  const el=list.children[i];
  if(!el){search.removeAttribute('aria-activedescendant');return}
  el.classList.add('active');
  search.setAttribute('aria-activedescendant',el.id);
  if(scroll)el.scrollIntoView({block:'nearest'});
 }
 function filter(){
  const q=search.value.toLowerCase().trim().split(/[^a-z0-9]+/).filter(Boolean);
  list.replaceChildren();
  let current=-1;
  for(const style of open.styles){
   const name=style[0];
   if(!q.every(s=>name.toLowerCase().includes(s)))continue;
   const row=document.createElement('div');
   row.id='theme-option-'+list.childElementCount;
   row.setAttribute('role','option');
   const chosen=style===open.value;
   row.setAttribute('aria-selected',String(chosen));
   row.textContent=name;
   if(chosen){current=list.childElementCount;row.insertAdjacentHTML('beforeend',icon('Check'))}
   const i=list.childElementCount;
   row.onpointermove=()=>highlight(i,false);
   row.onmousedown=e=>e.preventDefault();
   row.onclick=()=>{open.choose(style);dismiss(true)};
   list.append(row);
  }
  empty.hidden=!!list.childElementCount;
  list.scrollTop=0;
  highlight(list.childElementCount?Math.max(0,current):-1);
 }
 function expand(state){
  if(open===state){dismiss(true);return}
  dismiss();open=state;
  const label=state.side+' code theme';
  search.value='';search.setAttribute('aria-label','Search '+label);
  list.setAttribute('aria-label',label);
  state.button.setAttribute('aria-expanded','true');
  popup.hidden=false;
  place();filter();search.focus({preventScroll:true});
 }
 search.oninput=filter;
 search.onkeydown=e=>{
  const n=list.childElementCount;
  if(e.key==='Tab'){dismiss(true);return}
  if(!['ArrowUp','ArrowDown','Enter','Escape'].includes(e.key))return;
  e.preventDefault();e.stopPropagation();
  if(e.key==='Escape'){dismiss(true);return}
  if(!n)return;
  if(e.key==='Enter')list.children[active]?.click();
  else highlight((active+(e.key==='ArrowDown'?1:-1)+n)%n);
 };
 dialog.addEventListener('pointerdown',e=>{
  if(open&&!popup.contains(e.target)&&!open.button.contains(e.target))dismiss();
 });
 dialog.addEventListener('focusin',e=>{
  if(open&&!popup.contains(e.target)&&e.target!==open.button)dismiss();
 });
 dialog.addEventListener('close',()=>dismiss());
 dialog.querySelector('main').addEventListener('scroll',()=>dismiss());
 window.addEventListener('resize',()=>dismiss());
 for(const [side,styles] of Object.entries(palettes)){
  const column=host.querySelector('#'+side);
  const button=document.createElement('button');
  button.className='pick';
  button.setAttribute('aria-haspopup','listbox');
  button.setAttribute('aria-controls','themeList');
  button.setAttribute('aria-expanded','false');
  button.innerHTML='<span></span>'+icon('Down');
  const block=document.createElement('div');
  block.className=side==='dark'?'diff night':'diff';
  block.innerHTML='<div><small>1</small><b>function</b> <em>greet</em>(name: <i>string</i>) {</div><div class="del"><small>− 2</small>  <b>return</b> <i>"Hello, </i><mark><i>"</i> + </mark>name;</div><div class="add"><small>+ 2</small>  <b>return</b> <i>&#96;Hello, </i><mark>${</mark>name<mark>}&#96;</mark>;</div><div><small>3</small>}</div>';
  const state={side,styles,button,choose(style){
   this.value=style;
   const [name,ground,ink,keyword,method,literal]=style;
   block.style.backgroundColor=ground;
   block.style.color=ink;
   for(const [tag,color] of Object.entries({b:keyword,em:method,i:literal}))
    block.querySelectorAll(tag).forEach(el=>el.style.color=color);
   button.firstChild.textContent=name;
   button.setAttribute('aria-label',side+' code theme, '+name);
  }};
  state.choose(styles[0]);
  button.onclick=()=>expand(state);
  button.onkeydown=e=>{if(['ArrowUp','ArrowDown'].includes(e.key)){e.preventDefault();expand(state)}};
  host.dataset.key+=' '+styles.map(p=>p[0]).join(' ');
  column.append(button,block);
 }
}