// Section through the centreline. The break in the pile separates two local vertical scales.
function section(host,d,id){
  if(d.error){host.textContent=d.error;return}
  const W=Math.max(268,Math.floor(host.clientWidth)),small=W<480;
  const H=small?486:520, m=Math.round(W*.50),h=Math.min(small?44:66,Math.round(.12*W));
  const edge=Math.min(W*.235,152), x=m-h, y=m+h,bl=m-h*.62,br=m+h*.62;
  const left=W<340?79:small?93:Math.min(148,W*.23),right=W-8;
  const hd=small?194:211,foot=H-48, gap=small?319:336;
  const scale=Math.min(.156,(hd-38)/Math.max(d.depth,d.embed+d.projection,d.embed+d.ld+d.critical));
  const top=hd-scale*d.depth,co=hd-scale*d.embed,tip=co-d.projection*scale,lim=top+d.clear*scale,criticalY=co-d.critical*scale,req=criticalY-d.ld*scale;
  const offset=d.setback===0?0:Math.max(14,Math.min(53,d.setback*.24)),end=foot-offset;
  const base="var(--rxInk)",sub="var(--rxSub)",edgeColor="var(--rxEdge)",rebar="var(--rxSteel)",load="var(--rxLd)",paper="var(--rxPaper)",warn="var(--rxBad)";
  const act=d.held?warn:rebar;
  const desc="Illustrative straight bars. Pile from cut-off "+lev(d.cut)+" to toe "+lev(d.toe)+". Cap depth "+d.depth+" mm. Required development "+d.ld+" mm. Projection "+d.projection+" mm. "+d.reasons.join(" ");
  let p='<svg role="img" aria-label="'+desc+'" width="100%" height="'+H+'" viewBox="0 0 '+W+' '+H+'" xmlns="http://www.w3.org/2000/svg"><title>'+desc+'</title>';
  p+='<defs><pattern id="'+id+'-dot" width="17" height="19" patternUnits="userSpaceOnUse"><path d="M2 3l2 2M12 15h2M8 7l-1 1" stroke="'+edgeColor+'" opacity=".45" stroke-width=".8"/></pattern></defs>';
  function path(a,c=edgeColor,w=1,dash="",fill="none"){p+='<path d="'+a+'" fill="'+fill+'" stroke="'+c+'" stroke-width="'+w+'" stroke-linejoin="round" '+(dash?'stroke-dasharray="'+dash+'"':'')+'/>'}
  const line=(x1,y1,x2,y2,c,w,dash)=>path('M'+x1+' '+y1+'L'+x2+' '+y2,c,w,dash);
  function text(X,Y,s,c=base,a="start",bold=false,turn=0){
    p+='<text x="'+X+'" y="'+Y+'" fill="'+c+'" font-weight="'+(bold?500:400)+'" text-anchor="'+a+'" '+(turn?'transform="rotate('+turn+' '+X+' '+Y+')"':'')+'>'+s+'</text>';
  }
  function dim(X,A,B,c,dash=""){
    if(B-A<=0)return;
    const u=Math.min(4,(B-A)/3);
    line(X,A,X,B,c,1.1,dash);
    for(const j of [-1,1]){
      const V=j<0?B:A;
      path('M'+(X-u)+' '+(V+u*1.45*j)+'L'+X+' '+V+'L'+(X+u)+' '+(V+u*1.45*j),c,1.15);
    }
  }
  function leader(Y,yy,to,title,detail,color=base){
    const t=left-6;
    path('M'+t+' '+yy+' L'+(t+Math.max(5,(to-t)*.42))+' '+Y+' L'+to+' '+Y,sub,.9);
    text(4,yy-5,title,color,"start",true);
    text(4,yy+11,detail,sub);
  }
  const L=m-edge,R=m+edge;
  const shaft='M'+x+' '+co+'H'+y+'V'+foot+'H'+x+'Z';
  const cap='M'+L+' '+top+'H'+R+'V'+hd+'H'+y+'V'+co+'H'+x+'V'+hd+'H'+L+'Z';
  for(const shape of [cap,shaft]){
    path(shape,edgeColor,1.25,"","var(--rxConcrete)");
    path(shape,sub,1,"","url(#"+id+"-dot)");
  }
  line(m,Math.min(14,top-9),m,foot+9,edgeColor,.9,"8 3 2 3");
  line(L-6,lim,R+5,lim,d.space<0?warn:sub,1,"4 4");
  line(x-18,co,y+16,co,base,1.2,"6 3");
  const bwidth=small?2.5:3.2;
  for(const z of [bl,m-(m-bl)*.33,m+(m-bl)*.33,br]){
    line(z,co,z,end,rebar,bwidth);
    line(z,co,z,tip,act,bwidth);
    line(z-2,tip,z+2,tip,act,1.6);
  }
  for(let yy=co+15;yy<end-4;yy+=15)line(bl-4,yy,br+4,yy+5,sub,1.55);
  const zig='M'+(x-2)+' '+gap+'l'+h*.42+' -6 '+h*.45+' 12 '+h*.38+' -12 '+(h*.75+4)+' 6';
  for(const z of [-5,5])path(zig.replace(' '+gap+'l',' '+(gap+z)+'l'),sub,1.05);
  path(zig,paper,8);
  const dx=R+Math.min(16,(W-R)*.14);
  line(R,top,dx+6,top,edgeColor);
  line(R,hd,dx+6,hd,edgeColor);
  dim(dx,top,hd,base);

  // Separate the cap dimension and the pile dimension even when the two overlap.
  if(small){
    text(dx+16,Math.max(84,Math.min(132,(top+hd)/2)), "Cap "+num(d.depth)+" mm",base,"middle",true,-90);
  }else{
    text(dx+10,(top+hd)/2-5,"Cap depth",base,"start",true);
    text(dx+10,(top+hd)/2+12,num(d.depth)+" mm",sub);
  }
  const xp=small?W-18:W-25;
  line(y+3,co,xp+5,co,edgeColor,.8,"2 4");
  line(y,foot,xp+5,foot,edgeColor,.9);
  dim(xp,co,foot,sub);
  text(xp-9,Math.max(hd+97,(foot+co)/2), "Pile "+num(d.shaft)+" mm",base,"middle",true,-90);
  const xd=m-edge*.79;
  line(xd-4,req,bl-3,req,load,1.4,"4 3");
  line(xd-4,criticalY,bl-3,criticalY,load,1);
  if(d.critical>0)line(bl-3,criticalY,br+2,criticalY,load,1.3,'5 3');
  dim(xd,req,criticalY,load,"4 2");
  const xpr=m+edge*.79;
  line(br+2,tip,xpr+3,tip,act,1);
  line(br+2,co,xpr+3,co,act,1);
  dim(xpr,tip,co,act);
  text(xd-6,(criticalY+req)/2,"Ld",load,"middle",true,-90);
  text(xpr+12,(co+tip)/2,"P",act,"middle",true,-90);
  // Datum labels are staggered; leader endpoints stay at the actual levels.
  const topT=Math.max(18,Math.min(top-2,65)), tipT=Math.min(112,Math.max(topT+41,tip));
  const coT=Math.max(tipT+40,Math.min(hd-31,co-12)),baseT=Math.max(hd+15,coT+41);
  leader(top,tip<top?tipT:topT,L,"Cap top",lev(d.capTop));
  leader(tip,tip<top?topT:tipT,bl-2,"Bar tip",lev(d.tip),act);
  leader(co,coT,x,"Cut-off",lev(d.cut));
  leader(hd,baseT,L,small?"Cap base":"Cap underside",lev(d.capBottom));
  leader(end,foot-60,bl-2,"Bar end",lev(d.end),rebar);
  leader(foot,foot+6,x,"Toe",lev(d.toe));
  if(!small){
    text(y+20,hd+53,"Embedment",sub);
    text(y+20,hd+70,num(d.embed)+" mm",base,"start",true);
    path('M'+(y+4)+' '+hd+'l9 12v48h5',edgeColor);
    text(y+20,foot-47,"Toe offset",sub);
    text(y+20,foot-30,num(d.setback)+" mm",base,"start",true);
    path('M'+(br+3)+' '+end+'H'+(y+7)+'L'+(y+16)+' '+(foot-34),edgeColor);
  }
  text(m,H-7,small?"Section · shaft break · levels in m":"Schematic section · shaft break · levels in m",sub,"middle");
  p+="</svg>";
  host.innerHTML=p;
}
