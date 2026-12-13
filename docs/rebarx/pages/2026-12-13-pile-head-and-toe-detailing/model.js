// D1 is a synthetic detailing study. All lengths are integer mm except the two elevations (m).
const initial = {cut:-2.5,toe:-14.5,depth:1200,embed:100,clear:100,setback:75,ld:900,projection:900,critical:0,dia:20,qty:12,piles:1,stock:12000,lap:1200,density:7850};
const examples={
  base:{}, shallow:{depth:950}, short:{projection:700}, deeper:{depth:1600},
  longer:{ld:1200,projection:1200,depth:1550}, noSplice:{toe:-13.5},shift:{critical:100}
};
const tableMass={10:0.617,12:0.888,16:1.579,20:2.466,25:3.854,32:6.313};
const num=(x,n=0)=>Number(x).toLocaleString("en-US",{minimumFractionDigits:n,maximumFractionDigits:n});
const lev=x=>(x>0?"+":"")+num(x,3)+" m";
const sgn=(x,n=0)=>(x>0?"+":"")+num(x,n);
function cuts(run,s,lap){
  const n=run<=s?1:Math.ceil((run-lap)/(s-lap));
  return {n,full:n-1,last:run-(n-1)*(s-lap),sum:run+(n-1)*lap};
}
function detail(a,method="area"){
  if(Object.keys(initial).some(k=>!Number.isFinite(a[k])))return {error:"Complete the missing input. No value is assumed."};
  if(Object.values(a).some(v=>Math.abs(v)>1000000)||Math.abs(a.cut)>10000||Math.abs(a.toe)>10000||a.qty*a.piles>1000000)
    return {error:"Outside this study’s display range. Use one typical detail group."};
  const {cut,toe,depth,embed,clear,setback,ld,projection,dia,qty,piles,stock,lap,density}=a;
  if(Object.keys(initial).some(k=>!["toe","cut"].includes(k)&&!Number.isInteger(a[k]))||
    [cut,toe].some(z=>Math.abs(z*1000-Math.round(z*1000))>1e-6))
    return {error:"Use whole millimetres and enter elevations to the nearest 0.001 m."};
  if(toe>=cut)return {error:"Toe must lie below cut-off. Check the two levels."};
  const shaft=Math.round((cut-toe)*1000);
  if(depth<=0||embed<0||embed>=depth||clear<0||clear+embed>=depth||setback<0||setback>=shaft)
    return {error:"Check the cap depth, pile embedment and end offsets. Both available lengths must be positive."};
  if(ld<=0||projection<=0||dia<=0||qty<=0||piles<=0||stock<=0||lap<=0||2*lap>=stock||density<=0)
    return {error:"Use positive values. This stock-cut model needs a lap shorter than half the stock length."};
  if(!Object.hasOwn(tableMass,dia))return {error:"Choose a nominal bar diameter from the study list."};
  const capBottom=cut-embed/1000,capTop=capBottom+depth/1000;
  const room=depth-embed-clear,body=shaft-setback,run=body+projection;
  if(a.critical<0||a.critical>=Math.min(room,projection))return {error:"For this example use a critical section from cut-off up to, but below, both the tip and its limit."};
  const provided=projection-a.critical,available=room-a.critical;
  const need=provided-ld,space=room-projection;
  const reasons=[];
  if(need<0)reasons.push("Provided length falls "+num(-need)+" mm short of required Ld.");
  if(space<0)reasons.push("Bar tip exceeds the available limit by "+num(-space)+" mm.");
  const rate=method==="table"?tableMass[dia]:density*Math.PI/4*(dia/1000)**2;
  const before=cuts(body,stock,lap),after=cuts(run,stock,lap),count=qty*piles;
  for(const item of [before,after]){
    item.pieces=item.n*count;
    item.metres=item.sum*count/1000;
    item.kg=item.metres*rate;
  }
  return {...a,method,shaft,capBottom,capTop,limit:capTop-clear/1000,end:toe+setback/1000,
          available,provided,tip:cut+projection/1000,room,body,run,need,space,reasons,rate,before,after,count,held:reasons.length>0};
}
