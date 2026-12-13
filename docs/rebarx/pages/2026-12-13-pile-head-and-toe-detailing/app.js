const $=id=>document.getElementById(id);
const project="https://github.com/muhammadbayoumi/Xadd-in/";
const issue=(n,c)=>project+"issues/"+n+"#issuecomment-"+c;
const core=project+"blob/b6f75c7e1e3f7181e79643d3f1a708b22e7117ba/modules/rebarx/mbi.rebarx.core/";
const aci="https://www.concrete.org/store/productdetail.aspx?Format=DOWNLOAD&ItemID=318U19&Language=English&Units=US_AND_METRIC";
const cs2="https://www.cedd.gov.hk/filemanager/eng/content_77/CS2-2012-Rev-6-220628.pdf#page=15";
const shaft="https://www.fhwa.dot.gov/engineering/geotech/nhi18024.pdf#page=";
const refLink=(url,txt)=>'<a target="_blank" rel="noopener noreferrer" href="'+url+'">'+txt+'</a>';
const pub=refLink(aci,"ACI 318-19 · Publisher");
const sources=[
["D1 · Study assumptions","One illustrative pile, 12 straight Ø20 bar lines. Levels, offsets, 900 mm Ld, projection and 1,200 mm lap are test inputs. They do not describe case P1 or P2. User edits apply only to this preview.","December 13, 2026 · No project approval"],
["Straight-bar development","ACI 318-19 §25.4.2, deformed bars in tension. Required length depends on the governing detail and applicable factors. The study accepts an engineer-supplied length. It does not implement this code calculation.",pub+" · §25.4.2"],
["End turns","ACI 318-19 §25.7.3.4, printed p. 503. Confirm member scope and adopted amendments before applying. The project maps extra turns to the two outer ends only.",pub+" · "+refLink(issue(231,"7550283817"),"RebarX decision 6")],
["Cap interface and toe","Detailing context for the cap connection, reinforcing cage, bar congestion and bottom supports. Offsets in D1 are independent sample dimensions.",refLink(shaft+"155","FHWA GEC 10 · p. 6-11")+" · "+refLink(shaft+"667","Cage supports")],
["Nominal mass","Hong Kong CEDD CS2:2012 §1.4.1, Note 4 gives a density equivalent to 7,850 kg/m³. Table 2 gives published unit masses. Use the specified basis consistently.",refLink(cs2,"CS2:2012 · p. 13, Table 2")],
["Mass and cutting in the current core","The existing core uses a workbook approximation. This prototype uses the circular area formula or the selected table. Cut counts use the same whole-millimetre rule as the core for these integer inputs.",refLink(core+"Results.cs#L43-L77","Results.cs · 43–77")+" · "+refLink(issue(231,"7507993291"),"Workbook basis")],
["Pile length and cage extent","P-05 checks the two levels against a separate cage length. If a level is missing, the existing check is skipped. Projection into a cap was deferred in the initial scope.",refLink(core+"PileScheduleBuilder.cs#L312-L341","P-05")+" · "+refLink(issue(231,"7507302329"),"Initial scope")],
["Project inputs","The input study sets starting values, column labels, choice handling and keys. D1 adds a proposed group of detailing fields outside the current tables.",refLink(issue(310,"7584260191"),"Input decisions")+" · "+refLink(core+"Inputs.cs#L112-L191","Current options")],
["Bar schedule and holds","Project decision to withhold an affected pile type on an error. Extending this behavior to unresolved anchorage in D1 is a proposal. No new production error code has been assigned.",refLink(issue(310,"7651189388"),"BBS decisions")],
["Spiral calculation","Same turn length at each respective end as the current model. The no-turn case reproduces the old workbook. A change of pitch does not create another end.",refLink(core+"PileScheduleBuilder.cs#L840-L862","SpiralBars")+" · "+refLink(issue(231,"7552065003"),"Decisions 13–14")]];
$("sourceGrid").innerHTML=sources.map(([name,p,src])=>'<div class="source"><h3>'+name+'</h3><p>'+p+'</p><small>'+src+'</small></div>').join("");
$("current").innerHTML=[["Size change lap bar","Larger"],["Size change lap position","Upper bars run down"],["Added bars start","One lap above"],["Lap clear spacing","Pair as one bar"],["Ring distribution","From top with bottom ring"],["Spiral end turns","One and a half at each end"]].map(([n,v],i)=>'<tr><td>'+n+'</td><td>'+v+'</td><td>'+refLink(issue(231,i<3?"7517656844":"7550283817"),i===5?"Decision 6 · ACI example":"Project choice")+'</td></tr>').join("");
const fieldNames={cut:"Cut-off level (m)",toe:"Toe level (m)",depth:"Pile cap depth (mm)",embed:"Pile embedment (mm)",ld:"Required Ld (mm)",projection:"Bar projection P (mm)",clear:"Top reserve (mm)",setback:"Toe offset (mm)",critical:"Critical section above cut-off (mm)",dia:"Bar diameter (mm)",qty:"Bars per pile",piles:"Identical piles",stock:"Stock length (mm)",lap:"Lap per splice (mm)",density:"Steel density (kg/m³)"};
for(const [i,k] of Object.keys(fieldNames).entries()){
 const target=k==="density"?"densityField":i<6?"basic":"advanced";
 const tag=document.createElement("label");
 tag.innerHTML=fieldNames[k]+(k==="dia"?'<select id="dia">'+Object.keys(tableMass).map(z=>'<option>'+z+'</option>').join("")+'</select>':'<input id="'+k+'" type="number" step="'+(i<2?".001":"1")+'" inputmode="decimal">');
 $(target).append(tag);
 $(k).addEventListener("input",()=>{$("preset").value="custom";update()});
}
function launch(preset){
 for(const [k,v] of Object.entries({...initial,...examples[preset]}))$(k).value=v;
 $("preset").value=preset;
 update();
}
function values(){
 const v={};
 for(const k in fieldNames)v[k]=k==="density"&&$("method").value==="table"?initial.density:$(k).value.trim()===""?NaN:Number($(k).value);
 return v;
}
const summary=(a,b,c)=>'<div><small>'+a+'</small><strong>'+b+'</strong><small>'+c+'</small></div>';
const table=(cols,rows)=>'<div class="tablewrap"><table class="values"><thead><tr>'+cols.map(h=>'<th>'+h+'</th>').join("")+'</tr></thead><tbody>'+rows.map(cells=>'<tr>'+cells.map(v=>'<td>'+v+'</td>').join("")+'</tr>').join("")+'</tbody></table></div>';
let current;
function update(){
 const d=detail(values(),$("method").value);
 current=d;
 $("densityField").hidden=d.method==="table"||$("method").value==="table";
 section($("fig"),d,"drawing");
 $("badge").className="pill"+(d.error||d.held?" hold":"");
 $("badge").textContent=d.error?"Check inputs":d.held?"Hold":"Fits geometry";
 $("fit").className="note"+(d.error||d.held?" warn":"");
 $("bbsTag").className=$("badge").className;
 $("offsetText").textContent=d.error?"":d.critical?"Critical section at "+lev(d.cut+d.critical/1000)+" · "+num(d.critical)+" mm above cut-off. P is measured from cut-off. Ld starts at the raised section.":"Critical section at cut-off · "+lev(d.cut)+". P and Ld share the same origin.";
 if(d.error){
   $("geo").innerHTML="";$("fit").textContent=d.error;
   $("compare").textContent="No quantities calculated.";$("bbsTag").textContent="Pending";
   for(const k of ["cutList","levelForm","massText"])$(k).innerHTML="";
   return;
 }
 $("geo").innerHTML=summary("Available",num(d.available),"mm from section")+summary("Provided",num(d.provided),"mm from section")+summary("Required Ld",num(d.ld),"mm required");
 $("fit").innerHTML=(d.held?"<strong>Hold this detail.</strong> "+d.reasons.join(" "):"<strong>Fits the assumed straight-bar envelope.</strong> "+num(d.space)+" mm remain above the tip before the limit.")+'<div class="t4">Provided − Ld = '+sgn(d.need)+' mm &nbsp; · &nbsp; Available − provided = '+sgn(d.space)+' mm</div>';
 $("levelForm").innerHTML=[
 ["Pile length","(Cut-off − Toe) × 1,000",num(d.shaft)+" mm"],
 ["Cap underside","Cut-off − embedment / 1,000",lev(d.capBottom)],
 ["Cap top","Underside + depth / 1,000",lev(d.capTop)],
 ["Upper tip limit","Cap top − reserve / 1,000",lev(d.limit)],
 ["Space above cut-off","Depth − embedment − reserve",num(d.room)+" mm"],
 ["Available","Space above cut-off − section offset",num(d.available)+" mm"],
 ["Provided","P − section offset",num(d.provided)+" mm"],
 ["Bar tip","Cut-off + P / 1,000",lev(d.tip)],
 ["Lower bar end","Toe + offset / 1,000",lev(d.end)],
 ["Straight run","Shaft − toe offset + P",num(d.run)+" mm"]
 ].map(([k,f,v])=>'<div class="source"><div class="row"><b>'+k+'</b><span>'+v+'</span></div><small>'+f+'</small></div>').join("")+'<p class="small pad">Levels increase upward. If an approved critical section differs from cut-off, measure both available and provided anchorage from that section. The physical run still uses the two bar ends.</p>';
 const a=d.before,b=d.after;
 $("bbsTag").textContent=d.held?"Hold · estimate only":"Study quantities";
 $("compare").innerHTML=(d.held?'<p class="info warn space">The proposed detail is withheld. The numbers below show the rejected geometry for comparison only.</p>':'')+
 table(["Basis","Run / line (mm)","Pieces / line","Cut / line (mm)","All pieces","Length (m)","Mass (kg)"],[
 ["Stop at cut-off",num(d.body),a.n,num(a.sum),num(a.pieces),num(a.metres,3),num(a.kg,2)],
 ["Extend into cap",num(d.run),b.n,num(b.sum),num(b.pieces),num(b.metres,3),num(b.kg,2)],
 ["Change",sgn(d.projection),sgn(b.n-a.n),sgn(b.sum-a.sum),sgn(b.pieces-a.pieces),sgn(b.metres-a.metres,3),sgn(b.kg-a.kg,2)]]);
 const marks=[];
 const addMark=(len,q)=>marks.push(["D1-L0"+(marks.length+1),"Ø"+d.dia,num(len),num(q),num(len*q/1000,3),num(len*q/1000*d.rate,2)]);
 if(b.last===d.stock)addMark(d.stock,b.n*d.count);
 else{if(b.full)addMark(d.stock,b.full*d.count);addMark(b.last,d.count);}
 $("cutList").innerHTML='<div class="info"><strong>'+num(d.count)+' bar lines · '+num(d.qty)+' bars × '+num(d.piles)+' pile'+(d.piles===1?"":"s")+'</strong><br>Each line gains '+num(d.projection)+' mm of projection'+(b.n>a.n?' and '+num((b.n-a.n)*d.lap)+' mm of additional lap allowance.':' with no additional splice.')+' Total cut length changes by '+sgn(b.metres-a.metres,3)+' m across this group.</div><h3 class="pad space">Illustrative cut list</h3>'+
 table(["Study mark","Bar","Cut length (mm)","Qty","Length (m)","Mass (kg)"],marks)+
 '<details class="pad"><summary>Stock cuts and laps</summary><div>For run R, stock length S and lap l, use one piece if R ≤ S. Otherwise the piece count n is ceil((R − l) / (S − l)). The last piece is R − (n − 1)(S − l). Cut length per line is R + (n − 1)l. Integer lengths in mm. Add the projection once to each bar line reaching the head, before splitting it. <a href="#sources" data-jump="sources">Cutting model</a></div></details>';
 $("massText").innerHTML='<div class="eyebrow">'+(d.method==="table"?"Published nominal mass":"Calculated nominal mass")+'</div><h2>Ø'+d.dia+' &nbsp;·&nbsp; '+num(d.rate,5)+' kg/m</h2><p class="t8">'+(d.method==="table"?"CS2:2012, Table 2. No density override is applied.":'A = '+num(Math.PI*d.dia*d.dia/4,3)+' mm² &nbsp;·&nbsp; ρ = '+num(d.density)+' kg/m³'+(d.density!==7850?' · user override':' · Note 4 basis'))+'</p><p class="t4">Group mass = '+num(b.metres,3)+' m × '+num(d.rate,5)+' kg/m ≈ <b>'+num(b.kg,2)+' kg</b></p><small class="t8">Published Ø'+d.dia+' value for comparison · '+num(tableMass[d.dia],3)+' kg/m. For comparison only, the legacy workbook gives '+num(d.dia*d.dia/162,5)+' kg/m. This study leaves production results unchanged.</small>';
}
$("reset").onclick=()=>{$("method").value="area";launch("base")};
$("preset").onchange=()=>launch($("preset").value);
$("method").onchange=update;
$("print").onclick=()=>window.print();
new ResizeObserver(()=>{if(current&&$("fig").clientWidth)section($("fig"),current,"drawing")}).observe($("fig"));
function view(k){
 if(!["section","defaults","sources"].includes(k))k="section";
 for(const v of ["section","defaults","sources"])$(v).hidden=v!==k;
 for(const b of document.querySelectorAll("[data-view]")){b.classList.toggle("current",b.dataset.view===k);b.setAttribute("aria-pressed",b.dataset.view===k)}
 if(k==="section")update();
}
document.addEventListener("click",e=>{
 const b=e.target.closest("[data-view],[data-jump]");
 if(!b)return;
 e.preventDefault();const k=b.dataset.view||b.dataset.jump;
 location.hash=k;view(k);window.scrollTo(0,0);
});
window.addEventListener("hashchange",()=>view(location.hash.slice(1)));
let option="aci";
const choices=[
 {id:"aci",label:"1½ turns at each end",ref:"ACI 318-19 · §25.7.3.4",text:'<strong>ACI 318-19 · §25.7.3.4 · p. 503</strong><blockquote>“Spirals shall be anchored by 1-1/2 extra turns of spiral bar or wire at each end.”</blockquote><p>Short quotation © American Concrete Institute. Check the adopted edition and applicability to the member. RebarX counts the outer top and bottom ends only, including when pitch changes.</p><p class="t8">'+pub+' · '+refLink(issue(231,"7550283817"),"Project interpretation")+'</p>'},
 {id:"legacy",label:"No extra turns",ref:"Workbook · comparison only",text:'<strong>RebarX study · item 14</strong><blockquote>“The workbook&#39;s vector case keeps no end turns, so it can still be compared with the workbook (12000 + 10483).”</blockquote><p>Project record. This reproduces the old workbook for comparison. It is not an ACI alternative. A separate approved basis is needed for any departure.</p><p class="t8">'+refLink(issue(231,"7552065003"),"Open the project record")+'</p>'}];
function showChoice(){
 const aciActive=$("profile").value==="aci",legacy=option==="legacy";
 $("choice").textContent=legacy?"None · comparison":option==="aci"?"1½ at each end":"Reference required";
 $("reasonBox").hidden=!legacy;
 for(const row of $("opts").querySelectorAll(".option")){
   const active=row.dataset.id===option;
   row.classList.toggle("picked",active);
   row.firstElementChild.setAttribute("aria-pressed",active);
 }
 $("turnStatus").className="note"+(option==="aci"?"":" warn");
 $("turnStatus").textContent=legacy?($("reason").value.trim()?"Comparison recorded for this preview. Engineering acceptance is still pending.":"Comparison only. Record the reason for overriding and the supporting detail."):aciActive?"Example selection only. Confirm applicability before adopting this clause.":"Unresolved. Supply and verify the project rule before using an end-turn value.";
 $("turnCalc").innerHTML='<h3>One continuous spiral</h3><p class="t8">'+(option==="aci"?"Top +1½ &nbsp; · &nbsp; Pitch change +0 &nbsp; · &nbsp; Bottom +1½":legacy?"Top +0 &nbsp; · &nbsp; Pitch change +0 &nbsp; · &nbsp; Bottom +0":"No verified setting for this project.")+'</p><small class="t8">For each zone the model uses turns = height / pitch + applicable end turns. One helical turn has length √((π × centerline diameter)² + pitch²). Recut the spiral if a turn change crosses a stock limit.</small>';
}
function profiles(){
 const a=$("profile").value==="aci";
 $("custom").hidden=$("profile").value!=="project";
 option=a?"aci":null;$("reason").value="";
 const opts=$("opts");opts.replaceChildren();
 for(const opt of choices){
  if(!a&&opt.id==="aci"){
    const n=document.createElement("div");n.className="info";n.id="unverified";opts.appendChild(n);continue;
  }
  const row=document.createElement("div");row.className="option";row.dataset.id=opt.id;
  row.innerHTML='<button type="button" class="pick"><span class="dot" aria-hidden="true"></span><span class="name">'+opt.label+'</span><span class="ref">'+opt.ref+'</span></button><button type="button" class="open" aria-label="Source for '+opt.label+'" aria-controls="quote-'+opt.id+'" aria-expanded="false"><span class="arrow">›</span></button>';
  const p=document.createElement("div");p.id="quote-"+opt.id;p.className="excerpt";p.hidden=true;p.innerHTML=opt.text;
  row.firstElementChild.onclick=()=>{option=opt.id;showChoice()};
  row.lastElementChild.onclick=()=>{p.hidden=!p.hidden;row.lastElementChild.setAttribute("aria-expanded",!p.hidden)};
  opts.append(row,p);
 }
 describe();showChoice();
}
function describe(){
 const m=$("unverified");
 if(m)m.textContent=$("profile").value==="none"?"No governing reference selected.":[$("documentRef").value||"Project specification",$("clauseRef").value||"Clause pending","Unverified"].join(" · ");
}
$("reason").oninput=showChoice;
$("documentRef").oninput=describe;$("clauseRef").oninput=describe;
$("picker").onclick=()=>{$("opts").hidden=!$("opts").hidden;$("picker").setAttribute("aria-expanded",!$("opts").hidden)};
$("restore").onclick=profiles;
$("profile").onchange=profiles;
const stateByProject={};
let activeProject="a";
const savedFields=["profile","documentRef","clauseRef","reason","method","preset",...Object.keys(initial)];
$("project").onchange=()=>{
 stateByProject[activeProject]={values:Object.fromEntries(savedFields.map(k=>[k,$(k).value])),choice:option};
 activeProject=$("project").value;
 const state=stateByProject[activeProject];
 if(!state){
   $("profile").value=activeProject==="a"?"aci":"project";$("documentRef").value="";$("clauseRef").value="";
   $("method").value="area";profiles();launch("base");
 }else{
   for(const k of savedFields)$(k).value=state.values[k];
   profiles();option=state.choice;$("reason").value=state.values.reason;showChoice();update();
 }
};
profiles();launch("base");view(location.hash.slice(1));
