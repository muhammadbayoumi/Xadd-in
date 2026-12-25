const $=s=>document.querySelector(s), all=s=>[...document.querySelectorAll(s)], root=document.documentElement;
const shapes={
'Account':'<circle cx="12" cy="7" r="4"/><path d="M4 21v-2c0-7 16-7 16 0v2Z"/>',
'Billing':'<rect x="2" y="5" width="20" height="14" rx="3"/><path d="M2 10h20M6 15h4"/>',
'Usage':'<path d="M5 20a10 10 0 1 1 14 0M12 8v5"/><circle cx="12" cy="13" r="1"/>',
'Appearance':'<path d="M22 10c0 5-5 5-8 5-5 0 2 7-4 6C0 20-1 5 10 3c7-1 12 3 12 7Z"/><circle cx="7" cy="11" r="1"/><circle cx="11" cy="7" r="1"/><circle cx="16" cy="8" r="1"/>',
'Your MBI':'<path d="M2 20h20M3 16a9 9 0 0 1 18 0ZM12 7V4M8 4h8"/>',
'Capabilities':'<rect x="2" y="7" width="20" height="14" rx="3"/><path d="M8 7V4q0-1 1-1h6q1 0 1 1v3"/>',
'Notifications':'<path d="M9 19a3 3 0 0 0 6 0M6 9a6 6 0 0 1 12 0c0 5 3 6 3 8a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1c0-2 3-3 3-8Z"/>',
'Privacy':'<path d="M12 2 3 6v6q0 5 9 10 9-5 9-10V6ZM10 11V9a2 2 0 0 1 4 0v2"/><rect x="9" y="11" width="6" height="4" rx="1"/>',
'Wellbeing':'<path d="M12 21 4 13C-3 6 6-1 12 6c6-7 15 0 8 7Z"/>',
'Plugins':'<path d="M14 3 10 7M21 10l-4 4M9 6l9 9M4 20l4-4M9 6l-3 4a5.6 5.6 0 0 0 8 8l4-3"/>',
'Code':'<path d="M7 6 1 12l6 6M17 6l6 6-6 6M14 3l-4 18"/>',
'Desktop app':'<rect x="2" y="4" width="20" height="13" rx="2"/><path d="M10 17v4h4v-4"/>',
'Search':'<circle cx="10" cy="10" r="8"/><path d="m16 16 6 6"/>',
'Light':'<circle cx="12" cy="12" r="4"/><path d="M12 1v3m0 16v3M1 12h3m16 0h3M4 4l2 2m12 12 2 2M4 20l2-2M18 6l2-2"/>',
'Dark':'<path d="M20 15A9 9 0 0 1 9 3a10 10 0 1 0 12 11Z"/>',
'Close':'<path d="M5 5l14 14M5 19 19 5"/>','Menu':'<path d="M3 6h18M3 12h18M3 18h12"/>','Down':'<path d="m6 9 6 6 6-6"/>','Check':'<path d="m4 12 5 5 11-11"/>'};
const icon=name=>'<svg aria-hidden="true" viewBox="0 0 24 24">'+shapes[name]+'</svg>';
const insert=(q,h)=>$(q).insertAdjacentHTML('beforeend',h);
$('#close').innerHTML=icon('Close');$('#phone').innerHTML=icon('Menu');$('.search').insertAdjacentHTML('afterbegin',icon('Search'));
const menu=[['Account','Billing','Usage'],['Appearance','Your MBI','Capabilities','Notifications','Privacy','Wellbeing'],['Plugins','Code'],['Desktop app']];
for(const [i,group] of menu.entries()){
 if(i)insert('nav','<hr>');
 for(const name of group){
  insert('nav','<button data-page="'+name+'">'+icon(name)+name+'</button>');
 }
}
const system=matchMedia('(prefers-color-scheme:dark)');
let theme='Light';
function setTheme(t){
 theme=t;root.dataset.dark=t==='Dark'||t==='System'&&system.matches;
 all('[data-theme]').forEach(b=>b.setAttribute('aria-pressed',String(b.dataset.theme===t)));
}
system.onchange=()=>setTheme(theme);
for(const t of ['System','Light','Dark'])insert('.segments','<button aria-label="'+t+'" title="'+t+'" data-theme="'+t+'">'+icon(t==='System'?'Desktop app':t)+'</button>');
all('[data-theme]').forEach(b=>b.onclick=()=>setTheme(b.dataset.theme));setTheme(theme);
function pick(label,options,paint,extra=false){
 const el=document.createElement('div');el.className='pick'+(extra?' field':'');
 el.innerHTML='<select aria-label="'+label+'">'+options.map(x=>'<option>'+x+'</option>').join('')+'</select>'+icon('Down');
 el.firstChild.onchange=e=>paint(e.target.value);return el
}
function choice(target,label,options,paint=()=>{},extra=false){
 const el=document.createElement('div');el.className='row';el.dataset.key=[label,...options].join(' ');el.innerHTML='<span>'+label+'</span>';
 el.append(pick(label,options,paint,extra));$(target).append(el);
}
function toggle(target,label,desc,on=true){
 const el=document.createElement('div');el.className='row';el.dataset.key=label;
 const id='desc'+all('.switch').length;
 el.innerHTML='<div>'+label+'<p id="'+id+'">'+desc+'</p></div><button role="switch" class="switch" aria-label="'+label+'" aria-describedby="'+id+'" aria-checked="'+on+'"></button>';
 el.lastChild.onclick=e=>{const b=e.currentTarget;b.setAttribute('aria-checked',b.getAttribute('aria-checked')==='false')};$(target).append(el)
}
choice('#choices','Interface font',['Default · System','Segoe UI','Arial','Georgia','Verdana'],v=>root.style.fontFamily=v.startsWith('Default')?'':v);
choice('#choices','Response font',['Match interface','Segoe UI','Georgia','Arial'],v=>all('.row p').forEach(el=>el.style.fontFamily=v==='Match interface'?'':v));
choice('#choices','Transcript width',['Narrow','Standard','Wide'],v=>root.style.setProperty('--width',v==='Narrow'?'760px':v==='Standard'?'880px':'100%'));
choice('#choices','Zoom',['100%','80%','90%','110%','125%','150%'],v=>root.style.setProperty('--zoom',parseFloat(v)/100));
choice('#access','Motion',['System','Reduced','Full'],v=>root.dataset.motion=v);
choice('#access','Contrast',['System','High','Default'],v=>root.dataset.contrast=v);
choice('#access','Popups',['Auto-dismiss','Stay until closed']);
toggle('#access','Dynamic conversations (virtualization)','Screen readers can’t reach unloaded messages. To access the full outline of any conversation, press <kbd>Ctrl</kbd> <kbd>K</kbd> and type “Conversation outline”.');
toggle('#access','Scroll to the bottom on send','Turn this off to stay where you are reading.');
toggle('#access','Single-key shortcuts','Start typing anywhere to write a message, and press / to search a list. Turn this off if dictation or stray keys move you away from what you’re doing.');
mountCodeThemes($('dialog'),icon);
$('#codeFont').oninput=e=>root.style.setProperty('--mono',(e.target.value.replace(/[^a-zA-Z 0-9-]/g,'')||'Consolas')+', monospace');
choice('#codeSize','Code font size',['Default · 13 px','11 px','12 px','14 px','16 px','18 px'],v=>root.style.setProperty('--code',v.match(/\d+/)[0]+'px'),true);
toggle('#startup','Open sidebar on startup','Show the project navigation when the window opens.');
toggle('#startup','Open side pane on startup','Show the side pane alongside the page.',false);
choice('#startup','When the sidebar closes',['Hide sidebar','Show icons only']);
choice('#startup','Banners',['Stay until closed','Auto-dismiss']);

const details={
'Account':'Account details come from your Excel sign-in. The preview does not read your account.',
'Billing':'Billing is a proposed section. No subscription or payment details are connected.',
'Usage':'Usage reporting is a proposed section. No usage data is collected.',
'Capabilities':'This section is reserved for module features.',
'Your MBI':'This section is reserved for personal preferences across MBI windows.',
'Privacy':'No workbook or account data is read by this preview. Settings reset when you reload the page.',
'Wellbeing':'This section is included for layout review. It has no connected preferences.',
'Plugins':'Plugin management is not connected in this preview.'
};
for (const item of all('[data-page]')) {
 if (!details[item.dataset.page]) continue;
 item.classList.add('unlinked');
 item.title='Layout preview only';
 item.setAttribute('aria-description',item.title);
}
for (const row of all('#access .row:has(.switch)')) {
 const tag=document.createElement('small');
 tag.className='sampleTag';tag.textContent='Example only';
 row.querySelector('p').before(tag);
}
const dialog=$('dialog'),main=$('main'),search=$('#search'),box=$('.workspace');
let current='Appearance';
function show(name){
 current=name;search.value='';all('section,.row,nav button,nav hr').forEach(e=>e.hidden=false);$('#empty').hidden=true;
 all('[data-page]').forEach(el=>el.setAttribute('aria-current',el.dataset.page===name?'page':'false'));
 $('#appearance').hidden=!['Appearance','Code'].includes(name);$('#desktop').hidden=name!=='Desktop app';$('#other').hidden=!details[name];
 if(details[name]){$('#other h2').textContent=name;$('#other p').textContent=details[name]}
 if(name==='Code'){ $('#general').hidden=true;$('#accessibility').hidden=true }
 if(name==='Notifications'){$('#other').hidden=true;$('#desktop').hidden=false;$('#startup').querySelectorAll('.row').forEach((el,i)=>el.hidden=i!==3)}
 $('#desktop h2').textContent=name==='Notifications'?'Notifications':'Desktop app';
 box.classList.remove('nav-open');main.scrollTop=0;
}
all('[data-page]').forEach(b=>b.onclick=()=>show(b.dataset.page));
search.oninput=()=>{
 let q=search.value.toLowerCase().trim();if(!q){show(current);return}
 const match=s=>s.toLowerCase().includes(q);
 $('#other').hidden=true;$('#appearance').hidden=$('#desktop').hidden=false;$('#desktop h2').textContent='Desktop app';
 all('section').forEach(s=>{
  const rows=[...s.querySelectorAll('.row')];
  rows.forEach(el=>el.hidden=!match(el.dataset.key+' '+s.querySelector('h2').textContent+' '+el.textContent));
  s.hidden=rows.every(el=>el.hidden)
 });
 all('nav button').forEach(el=>el.hidden=!match(el.textContent));all('nav hr').forEach(el=>el.hidden=true);
 const none=all('section').every(s=>s.hidden);$('#empty').hidden=!none || !!$('nav button:not([hidden])');
 if(none&&$('nav button:not([hidden])')){$('#other').hidden=false;$('#other h2').textContent='Sections';$('#other p').textContent='Choose a matching item in the sidebar.'}
 main.scrollTop=0;
};
search.onkeydown=e=>{
 if(e.key==='Escape'&&search.value){e.preventDefault();e.stopPropagation();show(current)}
 if(e.key==='Enter'){if(all('section').every(s=>s.hidden))$('nav button:not([hidden])')?.click();else box.classList.remove('nav-open')}
};
$('#close').onclick=()=>dialog.close();
dialog.onclick=e=>{if(e.target===dialog){let r=dialog.getBoundingClientRect();if(e.clientX<r.x||e.clientX>r.right||e.clientY<r.y||e.clientY>r.bottom)dialog.close()}};
document.onkeydown=e=>{if(dialog.open&&e.ctrlKey&&e.key.toLowerCase()==='f'){e.preventDefault();toggleMenu(true);search.focus();search.select()}};
const grip=document.createElement('div');grip.className='grip';grip.tabIndex=0;grip.setAttribute('role','separator');grip.setAttribute('aria-label','Sidebar width');grip.setAttribute('aria-orientation','vertical');grip.setAttribute('aria-valuemin','0');
box.append(grip);
let requested=220,visible=true,drag=null;
function setWidth(w){
 const max=Math.min(480,Math.max(220,box.clientWidth-340));const size=visible?Math.max(220,Math.min(max,w)):0;
 box.style.setProperty('--nav',size+'px');box.classList.toggle('folded',!visible);
 grip.setAttribute('aria-valuenow',size);grip.setAttribute('aria-valuemax',max);
 $('#phone').setAttribute('aria-expanded',String(visible));
 return size
}
function toggleMenu(open){
 if(matchMedia('(max-width:610px)').matches) {box.classList.toggle('nav-open',open??!box.classList.contains('nav-open'));return}
 visible=open??!visible;setWidth(requested);
}
$('#phone').onclick=()=>toggleMenu();
grip.onpointerdown=e=>{if(e.button!==0)return;drag={x:e.clientX,width:$('aside').offsetWidth,prior:requested};grip.setPointerCapture(e.pointerId)};
grip.onpointermove=e=>{if(!drag)return;const v=Math.round(drag.width+e.clientX-drag.x);if(v<=160){requested=drag.prior;drag=null;toggleMenu(false)}else requested=setWidth(v)};
grip.onlostpointercapture=()=>drag=null;
grip.onkeydown=e=>{if(e.key==='Home')toggleMenu(false);else if(e.key==='End')requested=setWidth(480);else if(e.key==='ArrowLeft'||e.key==='ArrowRight')requested=setWidth(requested+(e.key==='ArrowLeft'?-16:16));else return;e.preventDefault()};
window.onresize=()=>setWidth(requested);
function openSheet(){dialog.showModal();setWidth(requested);$('#close').blur()}
show('Appearance');openSheet();
function revealCode(){
 if(location.hash==='#code'){
  show('Appearance');
  $('#code').scrollIntoView({block:'start'});
 }
}
window.addEventListener('hashchange',revealCode);
revealCode();
