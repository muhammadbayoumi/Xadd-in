'use strict';
const glyphs={
    warning:'M12 3 1.5 21h21L12 3zm0 6v5m0 3v.5',
    list:'M9 5h12M9 12h12M9 19h12M2 5l1.5 1.5L6 3.5M2 12l1.5 1.5L6 10.5M2 19l1.5 1.5L6 17.5',
    spiral:'M6 3v18M18 3v18M4 5l16-2L4 10l16-2L4 15l16-2L4 20l16-2',
    right:'M9 5l7 7-7 7',down:'M5 9l7 7 7-7',
    book:'M12 6Q8 3 2 5v14q6-2 10 1 4-3 10-1V5Q16 3 12 6v14',
    ruler:'M3 16 16 3l5 5L8 21z M7 12l3 3m0-6 2 2m1-5 3 3',
    cover:'M21.5 12a9.5 9.5 0 1 1-19 0 9.5 9.5 0 1 1 19 0 M17.4 12a5.4 5.4 0 1 1-10.8 0 5.4 5.4 0 1 1 10.8 0 M12 2.5v4.1m0 10.8v4.1',
    overlap:'M3 8h13m-8 8h13M8 4v16M16 4v16',
    head:'M2 4h20v6H2zM7 10v11m10-11v11M10 7v14m4-14v14M7 15h10',
    zones:'M6 2v20m12-20v20M3 6h18M3 17h18M3 11.5h4m3 0h4m3 0h4',
    lock:'M5 10h14v11H5zM8 10V7a4 4 0 0 1 8 0v3m-4 5v2',
    stock:'M5 3v18m14-18v18M3 5h18M3 10h18M3 15h18M3 20h18',
    sheet:'M2.5 4h19v16h-19zM2.5 15h19m-8 0v5M6 8h7',
    notes:'M3 3h18v13l-5 5H3zM16 21v-5h5M7 8h10M7 12h6',
    person:'M16.5 7A4.5 4.5 0 1 1 7.5 7a4.5 4.5 0 1 1 9 0M4 21v-2q0-4 8-4t8 4v2',
    file:'M5 2h10l4 4v16H5zM14 2v5h5M8 11h8m-8 4h8m-8 4h8m-4-8v8',
    info:'M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0M12 11v5m0-9v.6',
    joint:'M6 2v12m12-4v12M2 8h12m-4 8h12',
    mark:'M4 6a8 3 0 1 0 16 0a8 3 0 1 0-16 0M4 6v12a8 3 0 0 0 16 0V6M9 9v12m6-12v12M4 12a8 3 0 0 0 16 0',
    panel:'M5 4h14q2 0 2 2v12q0 2-2 2H5q-2 0-2-2V6q0-2 2-2M9 4v16',
    pane:'M5 4h14q2 0 2 2v12q0 2-2 2H5q-2 0-2-2V6q0-2 2-2M15 4v16',
    search:'M17 10a7 7 0 1 1-14 0a7 7 0 1 1 14 0m-2 5 6 6',
    close:'M6 6l12 12M18 6L6 18',undo:'M8 4 3 9l5 5M3 9h12a5 5 0 0 1 0 10h-4',redo:'M16 4l5 5-5 5M21 9H9a5 5 0 0 0 0 10h4',
    moon:'M21 13A9 9 0 0 1 11 3a9 9 0 1 0 10 10',sun:'M17 12a5 5 0 1 1-10 0a5 5 0 1 1 10 0M12 1v2m0 18v2M1 12h2m18 0h2M4 4l1.5 1.5m13 13L20 20M4 20l1.5-1.5m13-13L20 4',
    filter:'M3 5h18M6 12h12M10 19h4',tick:'M4 12l5 5L20 6'
};
const $ = id => document.getElementById(id);
const escapeText = value => String(value).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;');
const icon = name => '<svg class="ico" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linejoin="round" stroke-linecap="round" aria-hidden="true"><path d="'+glyphs[name]+'"/></svg>';
document.querySelectorAll('[data-icon]').forEach(el=>el.innerHTML=icon(el.dataset.icon));

const params = new URLSearchParams(location.search);
const overlay = matchMedia('(max-width:1040px)');
const fields = topics.flatMap(t => t.rows.map(f => ({...f, topic:t})));
const byName = new Map(fields.map(f=>[f.name,f]));
const historyBack = [], historyNext = [];
const values = new Map();
let topic, selected, displayed, panel='reference', lastEdit, changedOnly=false;
let dark=params.get('light')==='dark';
const setting = name => values.get(name);
const locked = () => ['readonly','unread'].includes($('sample').value);
const visible = f => !f.debug || $('mode').value==='Debug';
const fixed = f => f.always || f.type==='Fixed' || f.choices?.length===1;
const enabled = f => !fixed(f) && !locked();
const activeRows = () => fields.filter(visible);
const heading = t => t?.title || 'Settings';
const say = words => { $('live').textContent=words; };
const countText = (n,noun) => n+' '+noun+(n===1?'':'s');
const unit = f => f.name==='Bar projection' ? setting('Bar projection unit')||byName.get('Bar projection unit').blank : f.unit;
const withUnit = (value,f) => value && unit(f) ? value+' '+unit(f) : value;
const lapText = f => lapSources[gradeLookup[setting('Steel grade')+'|'+setting('Concrete grade')]]?.[f.lap];

// Only captured answers are shown as project findings. A typed grade outside the
// examples never keeps the previous pair's source.
function warning(f) {
  if($('sample').value==='unread') return '';
  if(f.name==='Stock length' && !setting(f.name)) return example.stock;
  if(f.name==='Spiral at a cage joint' && (setting(f.name)!==f.example || !['project','readonly','muted'].includes($('sample').value))) return example.detail;
  if(f.lap!==undefined && !lapText(f) && !setting(f.name)) return 'Review required. This grade pair has no lap example in the study.';
  return '';
}
function fallback(f) {
  if(f.type==='Fixed') return '—';
  if(f.lap!==undefined) return lapText(f)?.split('blank = ')[1]?.split(', as a spiral')[0] || 'Review required';
  if(f.name==='Maximum lifted cage length' && setting('Stock length')) return 'Stock length · '+withUnit(setting('Stock length'),byName.get('Stock length'));
  return f.blank || 'Blank';
}
function display(name) {
  const f=byName.get(name);
  if(!setting(name) && name==='Spiral at a cage joint') return '';
  return withUnit(setting(name),f) || fallback(f);
}
function differs(f) {
  const v = setting(f.name);
  if(!v || fixed(f) || $('sample').value==='unread') return false;
  if(v===(f.example ?? f.start)) return Boolean(f.override);
  return v!==f.blank && withUnit(v,f)!==f.blank && !(f.name==='Bar sizes' && v===f.start);
}
function matches(f) {
  if(changedOnly && !differs(f)) return false;
  const q=$('search').value.toLowerCase().trim();
  return !q || [f.name, f.topic.title, f.title||'', f.when||'', f.group||'', ...(f.choices||[])].some(s=>s.toLowerCase().includes(q));
}
function loadSample() {
  values.clear();
  $('ruleGroup').value='';
  for(const f of fields) values.set(f.name, $('sample').value==='start'?f.start:f.example??f.start);
  if($('sample').value==='muted') for(const item of warningExample) values.set(item.id,'Off');
  if($('sample').value==='review') {
    values.set('Stock length','');
    values.set('Spiral at a cage joint','');
  }
  historyBack.length=historyNext.length=0;
  lastEdit=null;
  panel='reference';
  changedOnly=false;
  $('search').value='';
}
function applyLook() {
  document.documentElement.dataset.theme=($('pack').value==='Mint'?'supabase':'clay')+(dark?'.dark':'.light');
  $('light').innerHTML=icon(dark?'sun':'moon');
  $('light').title=dark?'Use light theme':'Use dark theme';
  $('light').setAttribute('aria-pressed',String(dark));
}
function setPane(open) {
  document.body.classList.toggle('no-pane',!open);
  $('paneToggle').setAttribute('aria-pressed',String(open));
  for(const el of document.querySelectorAll('header,footer,main,nav')) el.inert=open && overlay.matches;
  $('inspector').setAttribute('role',overlay.matches?'dialog':'complementary');
  if(overlay.matches) $('inspector').setAttribute('aria-modal','true');
  else $('inspector').removeAttribute('aria-modal');
  if(open && overlay.matches) $('close').focus();
}
function closePane() {
  setPane(false);
  $(overlay.matches?'mobileRef':'paneToggle').focus();
}
function drawIndex() {
  let group='',html='',options='',groups=0;
  for(const t of topics) {
    const rows=activeRows().filter(f=>f.topic===t && matches(f));
    if(!rows.length) continue;
    if(group!==t.group) {
      if(groups++) {html+='</section>';options+='</optgroup>';}
      group=t.group;
      html+='<section class="group"><h2>'+escapeText(group)+'</h2>';
      options+='<optgroup label="'+escapeText(group)+'">';
    }
    const count=rows.filter(differs).length,alert=rows.some(warning);
    const current=t===topic && !$('search').value.trim() && !changedOnly;
    html+='<button data-topic="'+t.id+'" class="navrow"'+(current?' aria-current="page"':'')+'>'+
      icon(t.icon)+'<span>'+escapeText(t.title)+'</span>'+
      (count?'<span title="'+countText(count,'project override')+'" class="qty">'+count+'</span>':'')+
      (alert?'<span class="flag" aria-label="Has issues">'+icon('warning')+'</span>':'')+'</button>';
    options+='<option value="'+t.id+'"'+(current?' selected':'')+'>'+escapeText(t.title)+(alert?' ⚠':'')+(count?' · '+count:'')+'</option>';
  }
  $('topics').innerHTML=html?html+'</section>':'';
  $('compactTopics').innerHTML=options?($('search').value.trim() || changedOnly?'<option disabled selected>Matching topics</option>':'')+options+'</optgroup>':'<option>No results</option>';
  $('compactTopics').disabled=!groups;
}
function control(f) {
  const value=setting(f.name), id='setting-'+fields.indexOf(f), e=escapeText;
  const label=f.rule?f.title+' '+f.rule:f.name;
  const attr=' id="'+id+'" aria-label="'+e(label)+'" aria-describedby="'+id+'-blank"'+
    (f.rule?' data-rule-id="'+f.rule+'"':'');
  if(f.always) return '<span tabindex="0" class="readonly lockedRule"'+attr+'>'+icon('lock')+'Always on</span>';
  if(fixed(f) || locked()) return '<span tabindex="0" dir="auto" class="readonly"'+attr+'>'+e(withUnit(value,f)||'Blank')+'</span>';
  if(f.choices) {
    const opts=(f.rule?f.choices:['',...f.choices]).map(c=>'<option'+(value===c?' selected':'')+' value="'+e(c)+'">'+e(c)+'</option>');
    return '<select'+attr+' title="'+e(value)+'">'+opts.join('')+'</select>';
  }
  if(f.type==='Boolean') return '<label><input type="checkbox"'+attr+(value==='On'?' checked':'')+(value?'':' aria-checked="mixed"')+'><span>'+e(value||'Blank')+'</span></label>';
  if(f.name==='Project notes') return '<textarea dir="auto" rows="3"'+attr+'>'+e(value)+'</textarea>';
  return '<input type="text" dir="auto" autocomplete="off"'+(f.type==='Number'?' inputmode="decimal"':'')+attr+' value="'+e(value)+'" title="'+e(value)+'">'+
    (unit(f)?'<span class="unit">'+e(unit(f))+'</span>':'');
}
function warningLabel(f) {
  const text=escapeText(f.title)+' <span class="ruleId">'+f.rule+(f.info?' · Info':'')+'</span>';
  return text+'<small>'+escapeText(f.when)+'</small>';
}
function renderTable() {
  const empty=$('sample').value==='unread';
  $('nothing').hidden=displayed.length>0 && !empty;
  $('table').hidden=$('figure').hidden=!$('nothing').hidden;
  $('table').innerHTML='';
  if(!$('nothing').hidden) {
    $('nothing').innerHTML=empty?'<h2>Settings could not be read</h2><p>Retry to load the example project.</p><button class="action" data-retry>Retry</button>':
      '<h2>No matching settings</h2><p>'+(changedOnly?'Showing changed values. ':'')+($('search').value?'No results for “'+escapeText($('search').value)+'”.':'')+'</p><button class="action" data-all>Show all settings</button>';
    return;
  }
  const rules=displayed.every(f=>f.rule);
  const mixed=!rules && displayed.some(f=>f.rule);
  const heads=rules?['Warning','Show','Recommended']:['Setting','Project value',mixed?'If blank / Recommended':'If blank'];
  $('table').classList.toggle('rules',rules);
  let group;
  $('table').innerHTML='<div class="heads" role="row">'+heads.map(h=>'<div role="columnheader">'+h+'</div>').join('')+'</div>'+
  displayed.map(f=>{
    const index=fields.indexOf(f);
    let prefix='';
    if(f.rule && f.group!==group && (!$('ruleGroup').value || $('search').value || changedOnly)) {
      group=f.group;
      prefix='<div role="row" class="groupRow"><div role="rowheader" aria-colspan="3">'+escapeText(group)+'</div></div>';
    }
    return prefix+'<div role="row" class="row" data-field="'+index+'"><div class="field" role="cell">'+
      '<span class="dot" title="Project override" aria-label="Project override"></span>'+
      '<label for="setting-'+index+'">'+(f.rule?warningLabel(f):escapeText(f.name))+'</label></div><div class="value" role="cell">'+control(f)+'</div>'+
      '<div class="fallback'+(f.rule?' recommendation':'')+'" role="cell"><span id="setting-'+index+'-blank"></span>'+
      (enabled(f)?'<button class="clear" aria-label="'+(f.rule?'Reset ':'Clear ')+escapeText(f.name)+'" data-clear="'+index+'">'+(f.rule?'Reset':'Clear')+'</button>':'')+
      '</div><button class="warning" data-warning="'+index+'" hidden></button></div>';
  }).join('');
  for(const box of $('table').querySelectorAll('[aria-checked="mixed"]')) box.indeterminate=true;
}
function syncRows() {
  for(const row of $('table').querySelectorAll('[data-field]')) {
    const f=fields[row.dataset.field],v=setting(f.name),why=warning(f);
    row.classList.toggle('selected',selected===f);
    row.classList.toggle('bad',Boolean(why));
    row.querySelector('.dot').hidden=!differs(f);
    row.querySelector('.fallback span').textContent=fallback(f);
    const clear=row.querySelector('.clear');
    if(clear) clear.hidden=f.rule?!differs(f):!v;
    const note=row.querySelector('.warning');
    note.hidden=!why;
    note.innerHTML=why?icon('warning')+'<span>'+escapeText(why)+'</span>':'';
    const input=row.querySelector('input,textarea,select');
    if(input) {
      input.title=v;
      if(f.type==='Boolean') {
        input.nextElementSibling.textContent=v||'Blank';
        input.setAttribute('aria-checked',v?String(v==='On'):'mixed');
      }
    }
    const suffix=row.querySelector('.unit');
    if(suffix) suffix.textContent=unit(f);
  }
}

function reference(f) {
  const e=escapeText, name=f.name;
  const part=(title,words,extra='')=>'<section class="part"><h3>'+e(title)+'</h3><p dir="auto">'+e(words)+'</p>'+extra+'</section>';
  if(f.rule) {
    let html='<h2>'+e(f.title)+'</h2><p>'+f.group+' · '+f.rule+(f.info?' · Information':'')+'</p>';
    html+=part('When it shows',f.when);
    if(f.always) html+=part('Always on','This rule can flag an omitted input or a value replaced by a default. It cannot be turned off.');
    else html+=part('Project choice',setting(name))+part('Recommended',f.start);
    if(f.rule==='Z-09') html+=part('Every difference','Includes small differences in the last gap that the recommended setting leaves out. This option is a preview.');
    if(f.info) html+=part('Information','This message appears in Issues and never adds to the warning count.');
    else if(!f.always) html+=part('Scope','This choice applies to warnings for this project. Errors always show. RebarX still runs the check.');
    return html+part('Source','RebarX · '+f.rule+' · '+f.group);
  }
  let source=f.source || 'Project settings';
  if(f.preview) source='Drawing sheet · Parties';
  if(f.lap!==undefined) source=lapText(f) || 'Review required. Choose a captured grade pair in Materials & sizes.';
  if(name==='Spiral at a cage joint') source=!warning(f) ? 'Tower A · Example detail CJ-01' : 'No project detail attached';
  let html='<h2>'+e(name)+'</h2>';
  const facts={
    'Cover':'Clear distance from the pile face to the outside of the cage.',
    'Bottom cover':'Clear distance between the cage and the pile toe.',
    'Legal owner':'The drawing sheet prints the name of the party in this role. A blank selection uses the contractor.',
    'Project':'The project name in the drawing title block.',
    'Project notes':'Each line prints as one note under the drawing sheet’s own notes.',
    'Spiral at a cage joint':'The connection between successive cages. The project column accepts the three supported spiral details.',
    'Bar sizes':'Separate bar sizes with commas. Sizes are in millimetres.',
    'Maximum lifted cage length':'The longest cage the crane lifts.',
    'Length past zone change':'Used when Bars past zone change is set to Typed length.',
    'Spiral height in the pile cap':'Used when Spiral into the pile cap is on.',
    'Coordinate grid':'The grid used for the setting-out coordinates.'
  };
  if(facts[name]) html+='<p>'+e(facts[name])+'</p>';
  if(warning(f)) html+='<div class="part"><div class="cap">'+icon('warning')+'Needs review</div><p>'+e(warning(f))+'</p></div>';
  html+=part('Source',source);
  const typed=setting(name);
  const answer=typed?withUnit(typed,f):'Blank';
  html+=part(f.type==='Fixed'?'Fixed value':'Project value',answer);
  if(f.type!=='Fixed') {
    let blank=fallback(f);
    if(name==='Cover') blank='Each pile type must provide its own cover.';
    if(name==='Spiral at a cage joint') blank='Review required. Confirm the project detail.';
    html+=part('If blank',blank);
  }
  if(name==='Cover') html+=part('Pile types','A type’s own value takes priority over the project value.',
    '<button class="action" data-types>'+countText(example.cover.length,'pile type')+' uses its own Cover '+icon('right')+'</button>');
  if(f.lap!==undefined) html+=part('Project grades',(setting('Steel grade')||'Blank steel grade')+' · '+(setting('Concrete grade')||'Blank concrete grade'),
    '<button class="action" data-topic="materials">Materials &amp; sizes '+icon('right')+'</button>');
  if(name==='Spiral at a cage joint') {
    html+=part('Scope','Spiral at the cage joint only. D1.7 lists supported and conditional details. It is not a project reference.');
    for(const scope of ['supported','conditional']) html+=part(scope==='supported'?'Supported details':'Conditional details',
      details.filter(d=>d.scope===scope).map(d=>d.label).join(' · '));
  } else if(f.choices?.length>1) {
    const others=f.choices.filter(c=>c!==typed);
    html+=part(typed?'Other choices':'Choices',others.join(' · '));
  }
  if(f.debug) html+=part('Debug','This field is outside the Release table.');
  if($('mode').value==='Debug') html+=part('Study data',f.preview?'LegalOwnerSpec · #2592':f.type==='Fixed'?'RebarXSettings · Fixed value':'Settings · '+name);
  return html;
}
function drawDetails(problems,visibleExamples,offLine) {
  const show=problems.length || visibleExamples.length || offLine;
  if(!show && panel==='issues') panel='reference';
  $('issues').hidden=!show;
  $('issues').textContent='Issues';
  $('issues').setAttribute('aria-pressed',String(panel==='issues'));
  $('reference').setAttribute('aria-pressed',String(panel!=='issues'));
  if(panel==='issues') {
    const hidden=offLine?'<button class="action offLine" data-topic="warnings">'+offLine+icon('right')+'</button>':'';
    const examples=visibleExamples.map(item=>'<button class="issue" data-rule="'+item.id+'">'+icon('warning')+
      '<span><b>'+escapeText(byName.get(item.id).title)+'</b><small>'+escapeText(item.text)+'</small>Example · '+item.id+'</span>'+icon('right')+'</button>').join('');
    $('details').innerHTML='<h2>'+(hidden||examples?'Project issues':'Settings issues')+'</h2>'+hidden+examples+problems.map(f=>'<button class="issue" data-go="'+fields.indexOf(f)+'">'+icon('warning')+
      '<span><b>'+escapeText(f.name)+'</b><small>'+escapeText(warning(f))+'</small>'+escapeText(f.topic.title)+'</span>'+icon('right')+'</button>').join('');
  } else if(!selected || $('sample').value==='unread') {
    $('details').innerHTML=$('sample').value==='unread'?'<p>Settings could not be read.</p>':'<p>Select a setting to see its reference.</p>';
  } else if(panel==='types') {
    $('details').innerHTML='<button class="action" data-back>‹ Cover</button><h2>Pile types</h2><p>Types with their own cover in this example</p>'+
      example.cover.map(t=>'<div class="types"><b>'+escapeText(t.type)+'</b><span>'+escapeText(t.value)+'</span></div>').join('');
  } else $('details').innerHTML=reference(selected);
}
function refresh() {
  const unread=$('sample').value==='unread';
  const problems=unread?[]:activeRows().filter(warning);
  const cases=$('sample').value==='muted'?warningExample:[];
  const shown=cases.filter(item=>setting(item.id)!=='Off');
  const hidden=cases.length-shown.length;
  const offLine=hidden?hidden+(hidden===1?' warning is':' warnings are')+' turned off in Settings.':'';
  const off=warningRules.filter(f=>setting(f.rule)==='Off').length;
  const total=problems.length+shown.length;
  const filtered=$('search').value.trim() || changedOnly;
  $('topic').textContent=filtered?($('search').value.trim()?'Search results':'Project changes'):heading(topic);
  $('changed').innerHTML=icon('filter')+(changedOnly?'Show all':'Changed');
  $('changed').setAttribute('aria-pressed',String(changedOnly));
  $('changed').hidden=unread;
  $('count').textContent=unread?'':countText(displayed.length,displayed.length && displayed.every(f=>f.rule)?'rule':'setting');
  const counts=[total?countText(total,'issue'):'',offLine].filter(Boolean).join(' · ');
  $('status').innerHTML=unread?'Read failed':locked()?icon('lock')+'Read-only':counts?
    icon('warning')+counts:icon('info')+'Preview only';
  $('status').disabled=!counts;
  document.body.classList.toggle('has-hidden',Boolean(hidden));
  $('ruleIntro').hidden=unread || !selected?.rule;
  $('ruleGroup').hidden=Boolean(filtered);
  $('ruleGroup').parentElement.hidden=Boolean(filtered);
  $('offSummary').textContent='All groups · '+off+' off · '+warningRules.filter(f=>f.always).length+' always on';
  $('figure').hidden=!selected || unread || Boolean(selected.rule);
  $('undo').disabled=!historyBack.length;
  $('redo').disabled=!historyNext.length;
  if(!$('figure').hidden) $('figure').innerHTML=illustration(selected.topic.id,selected,display,display(selected.name)||'Review required');
  syncRows();
  drawDetails(problems,shown,offLine);
}
function choose(field,focus=false) {
  const old=selected;
  selected=field;
  if(old!==field || panel!=='reference') {
    lastEdit=null;
    panel='reference';
    $('details').scrollTop=0;
    refresh();
  }
  if(focus && field) {
    const input=$('setting-'+fields.indexOf(field));
    if(input) {
      input.focus({preventScroll:true});
      input.closest('.row').scrollIntoView({block:'nearest'});
    }
  }
}
function render(field,focus=false) {
  const filtered=$('search').value.trim() || changedOnly;
  const rows=activeRows();
  if(!rows.some(f=>f.topic===topic)) topic=topics[0];
  displayed=rows.filter(f=>filtered?matches(f):f.topic===topic && (!f.rule || !$('ruleGroup').value || f.group===$('ruleGroup').value));
  selected=displayed.includes(field)?field:displayed[0];
  drawIndex();
  renderTable();
  refresh();
  if(focus) choose(selected,true);
}
function go(t,f,focus=false) {
  topic=t;
  $('ruleGroup').value=f?.group||'';
  $('search').value='';
  changedOnly=false;
  panel='reference';
  lastEdit=null;
  if(overlay.matches) setPane(false);
  $('details').scrollTop=0;
  document.querySelector('main').scrollTop=0;
  render(f,focus);
}
function edit(f,next,group=false) {
  const before=setting(f.name);
  if(before===next || !enabled(f)) return;
  if(group && lastEdit===f && historyBack.length) {
    const prev=historyBack.at(-1);
    prev.next=next;
    if(prev.before===next) {historyBack.pop();lastEdit=null;}
  } else {
    historyBack.push({f,before,next});
    lastEdit=group?f:null;
  }
  historyNext.length=0;
  values.set(f.name,next);
  drawIndex();
  refresh();
  if(changedOnly && !differs(f)) {
    // Keep the editor while a number is being replaced, including the last backspace.
    $('count').textContent=countText(displayed.filter(differs).length,'setting');
  }
  if(warning(f)) say(warning(f));
}
function step(back) {
  const entry=(back?historyBack:historyNext).pop();
  if(!entry) return;
  (back?historyNext:historyBack).push(entry);
  values.set(entry.f.name,back?entry.before:entry.next);
  if(entry.f.debug) $('mode').value='Debug';
  go(entry.f.topic,entry.f,true);
  say((back?'Undid ':'Redid ')+entry.f.name);
}
function clearField(f) {
  edit(f,f.rule?f.start:'');
  if(changedOnly || $('search').value) go(f.topic,f,true);
  else render(f,true);
  say(f.name+(f.rule?' reset. ':' cleared. ')+fallback(f));
}
function showIssues() {
  panel='issues';
  refresh();
  setPane(true);
  $('details').scrollTop=0;
  $('details').querySelector('button')?.focus();
}
function openReference() {
  panel='reference';
  refresh();
  setPane(true);
  $('details').scrollTop=0;
}
function reset() {
  loadSample();
  render(selected);
  say('Preview reset.');
}
$('table').addEventListener('focusin',event=>{
  const row=event.target.closest('.row');
  if(row && !event.target.closest('button')) choose(fields[row.dataset.field]);
});
$('table').addEventListener('input',event=>{
  const el=event.target;
  const f=fields[el.closest('.row').dataset.field];
  edit(f,el.type==='checkbox'?(el.checked?'On':'Off'):el.value,el.type==='text'||el.type==='textarea');
});
$('table').addEventListener('focusout',()=>{
  lastEdit=null;
  if(!changedOnly) return;
  window.setTimeout(()=>{
    if(!changedOnly || !displayed.some(f=>!differs(f))) return;
    const target=document.activeElement.closest('.row');
    if(target && !differs(fields[target.dataset.field])) return;
    render(target?fields[target.dataset.field]:selected,Boolean(target));
  },0);
});
document.addEventListener('click',event=>{
  const target=event.target;
  const button=target.closest('button');
  if(overlay.matches && !target.closest('aside,#mobileRef,#paneToggle,#status,.warning')) setPane(false);
  if(button) {
    const d=button.dataset;
    if(d.topic) return go(topics.find(t=>t.id===d.topic),null,true);
    if(d.clear!==undefined) return clearField(fields[d.clear]);
    if(d.warning!==undefined) return showIssues();
    if(d.go!==undefined) {const f=fields[d.go];return go(f.topic,f,true);}
    if(d.rule) return go(warningTopic,byName.get(d.rule),true);
    if(d.types!==undefined) {
      panel='types';
      refresh();
      $('details').scrollTop=0;
      $('details').querySelector('[data-back]').focus();
      return;
    }
    if(d.back!==undefined) {
      openReference();
      $('details').querySelector('[data-types]')?.focus();
      return;
    }
    if(d.all!==undefined) return go(topic);
    if(d.retry!==undefined) {$('sample').value='project';return reset();}
    return;
  }
  const row=target.closest('.row');
  if(row && !target.closest('input,select,textarea') && (!target.closest('label') || row.querySelector('.readonly'))) choose(fields[row.dataset.field],true);
});
$('indexToggle').onclick=()=>{
  const hidden=document.body.classList.toggle('no-side');
  $('indexToggle').setAttribute('aria-pressed',String(!hidden));
};
$('compactTopics').onchange=e=>go(topics.find(t=>t.id===e.target.value));
$('pack').onchange=applyLook;
$('light').onclick=()=>{dark=!dark;applyLook();};
$('mode').onchange=()=>{panel='reference';render(selected);};
$('sample').onchange=reset;
$('reset').onclick=reset;
$('undo').onclick=()=>step(true);
$('redo').onclick=()=>step(false);
$('close').onclick=closePane;
$('paneToggle').onclick=()=>document.body.classList.contains('no-pane')?openReference():closePane();
$('reference').onclick=openReference;
$('mobileRef').onclick=openReference;
$('issues').onclick=$('status').onclick=showIssues;
$('changed').onclick=()=>{
  changedOnly=!changedOnly;
  panel='reference';
  render(selected);
  document.querySelector('main').scrollTop=0;
};
$('search').oninput=()=>{
  panel='reference';
  render(selected);
  document.querySelector('main').scrollTop=0;
  say(countText(displayed.length,'result'));
};
document.addEventListener('keydown',e=>{
  if(e.isComposing || e.altKey) return;
  if(overlay.matches && !document.body.classList.contains('no-pane') && e.key==='Tab') {
    const buttons=[...$('inspector').querySelectorAll('button:not([hidden])')];
    if(e.shiftKey && e.target===buttons[0]) {e.preventDefault();buttons.at(-1).focus();}
    if(!e.shiftKey && e.target===buttons.at(-1)) {e.preventDefault();buttons[0].focus();}
    return;
  }
  if(e.key==='Escape') {
    if(!document.body.classList.contains('no-pane') && (overlay.matches||panel!=='reference')) {
      if(overlay.matches) closePane(); else openReference();
    } else if($('search').value || changedOnly) {
      e.preventDefault();
      go(selected?.topic||topic,selected);
    }
  } else if(overlay.matches && !document.body.classList.contains('no-pane')) return;
  else if((e.ctrlKey||e.metaKey)&&['z','y'].includes(e.key.toLowerCase()) && e.target!==$('search')) {
    e.preventDefault();
    step(e.key.toLowerCase()==='z'&&!e.shiftKey);
  } else if(e.key==='/'&&!e.target.closest('input,textarea,select')) {
    e.preventDefault();
    document.body.classList.remove('no-side');
    $('indexToggle').setAttribute('aria-pressed','true');
    $('search').focus();
  } else if(e.key==='Enter' && e.target===$('search') && selected) go(selected.topic,selected,true);
  else if(e.key==='Enter'&&e.target.matches('.value input[type=text]')) {
    e.preventDefault();
    const next=displayed.slice(displayed.indexOf(selected)+1).find(enabled);
    if(next) choose(next,true); else e.target.blur();
  }
});
overlay.addEventListener('change',()=>setPane(!overlay.matches));
$('ruleGroup').innerHTML='<option value="">All groups</option>'+[...new Set(warningRules.map(r=>r.group))].map(g=>'<option>'+escapeText(g)+'</option>').join('');
$('ruleGroup').onchange=()=>{
  panel='reference';
  document.querySelector('main').scrollTop=0;
  render(null);
};
$('mode').value=params.get('mode')==='debug'?'Debug':'Release';
$('pack').value=params.get('pack')==='mint'?'Mint':'Clay';
if([...$('sample').options].some(o=>o.value===params.get('sample'))) $('sample').value=params.get('sample');
topic=topics.find(t=>t.id===params.get('topic')) || topics.find(t=>t.id==='cover');
$('indexToggle').setAttribute('aria-pressed','true');
setPane(!overlay.matches);
applyLook();
loadSample();
if(topic===warningTopic) $('ruleGroup').value=byName.get(params.get('field'))?.group||params.get('group')||'';
render(byName.get(params.get('field')));
if(params.get('panel')==='issues'&&!$('issues').hidden) showIssues();
