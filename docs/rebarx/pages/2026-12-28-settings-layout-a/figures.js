// Illustrations in the study use viewBox coordinates only. Labels come from the selected record.
function illustration(topic, field, read, caption) {
  const n = field.name;
  const path = (d, c = '') => '<path class="' + c + '" d="' + d + '"/>';
  const box = (x,y,w,h,c='') => '<rect class="'+c+'" x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'"/>';
  const circle = (x,y,r,c='') => '<circle class="'+c+'" cx="'+x+'" cy="'+y+'" r="'+r+'"/>';
  const text = (x,y,words,c='',limit=30) => {
    const chars = Array.from(words);
    const label = chars.length > limit ? chars.slice(0,limit-1).join('')+'…' : words;
    return '<text class="label '+c+'" x="'+x+'" y="'+y+'" text-anchor="middle" direction="ltr" unicode-bidi="plaintext">'+escapeText(label)+'</text>';
  };
  const repeat = (count, draw) => Array.from({length:count}, (_,i) => draw(i)).join('');
  const hDim = (x,y,w,on) => path('M'+(x-7)+' '+y+'h'+(w+14)+'M'+x+' '+(y+5)+'l0 -10m-4 9l8 -8M'+(x+w)+' '+(y+5)+'v-10m-4 9l8 -8', on?'active ticks':'fine');
  const vDim = (x,y,h,on) => path('M'+x+' '+(y-6)+'v'+(h+12)+'M'+(x-5)+' '+y+'h10m-9 4l8 -8M'+(x-5)+' '+(y+h)+'h10m-9 4l8 -8', on?'active ticks':'fine');
  const ring = (x,y,r) => circle(x,y,r,'concrete') + path('M'+(x-r-9)+' '+y+'h'+(2*r+18)+'M'+x+' '+(y-r-8)+'v'+(2*r+16),'axis')
    + circle(x,y,r-15,'active') + repeat(14,i=>circle(x+(r-21)*Math.sin(i*Math.PI/7),y+(r-21)*Math.cos(i*Math.PI/7),3.6,'steel'));
  const captionPair = (a,b) => text(150,157,a)+text(445,157,b);
  const bars = (x,y,h) => path('M'+x+' '+y+'v'+h+'m7 0v-'+h+'m60 0v'+h+'m7 0v-'+h);
  const wind = (x,y,times,slope,on) => repeat(times,i=>path('M'+x+' '+(y+14*i)+'l86 '+slope,on?'active':''));
  const dots = (x,y) => circle(x,y,4,'steel') + circle(x+4,y-1,1.5,'steel');
  const accent = on => on?'active':'fine';
  const selected = on => on?'focus':'dim';
  const lap = name => read(name) || 'By grade';
  let s = '';
  switch (topic) {
    case 'cover': {
      if (n==='Cover'||n==='Bottom cover') {
        const side = n==='Cover';
        s = ring(145,72,57) + path('M187 72V31M202 72V31M176 38H266M187 72H202',accent(side))
          +hDim(187,38,15,side)+text(239,29,read('Cover'),selected(side),13)
          +path('M390 24V127H500V24','concrete')+bars(408,21,85)+wind(402,30,6,0,!side)
          +path('M445 13V136','axis')+path('M382 25H430l6 -5l9 10l7 -5H508','fine')
          +path('M482 106H524M500 127H524',accent(!side))+vDim(518,106,21,!side)
          +text(559,121,read('Bottom cover'),selected(!side),10)+captionPair('Pile section','Pile toe');
      } else {
        const pair=read('Lap clear spacing')==='Pair as one bar';
        s=box(62,67,476,56,'concrete')+path('M42 95H558','axis');
        for(const x of [144,456]) s+=circle(x,95,16,'steel')+circle(x,95,10,'fine');
        if(pair) s+=circle(176,95,16,'steel')+circle(424,95,16,'steel');
        const x=pair?192:160;
        s+=path('M'+x+' 95V42M'+(600-x)+' 95V42','fine')+hDim(x,48,600-2*x,true)
          +text(300,35,read('Minimum clear spacing'),'focus')+text(300,152,read('Lap clear spacing'),selected(n==='Lap clear spacing'));
      }
      break;
    }
    case 'joints': {
      const choice=read('Spiral at a cage joint'), marked=n==='Spiral at a cage joint';
      const missing=!choice, overlap=choice==='Lap'||choice==='Lap and closing turns';
      const closed=choice==='Closing turns'||choice==='Lap and closing turns';
      s=bars(108,13,119)+wind(102,28,4,-11,false)+wind(102,91,4,-11,false)
        +path('M145 8V139M69 76H232','axis')+vDim(84,21,108,!marked)
        +path('M79 21H106M79 129H106','fine')+box(95,54,100,45,accent(marked))
        +path('M195 54L362 26M195 99L362 126','fine')+box(362,26,170,100,'concrete')
        +path('M383 29V123M389 29V123M505 29V123M511 29V123M447 20V134','fine')
        +path('M376 43L518 32M376 118L518 107M373 76H526','axis');
      if (missing) s+=text(447,80,'Review required','dim');
      if (overlap) s+=path('M376 75L518 61M376 89L518 75M105 78L185 67','active');
      if (closed) s+=path('M376 53H518M376 58H518M376 94H518M376 99H518M103 67H188M103 86H188','active');
      s+=text(146,157,marked?'Cage elevation':read(n),selected(!marked),23)
        +text(447,157,choice||'Detail not selected',selected(marked),29);
      break;
    }
    case 'head': {
      const spiral=n.startsWith('Spiral');
      s=box(142,29,260,52,'concrete')+path('M203 65V135M341 65V135M198 65H346M271 10V143','axis')
        +path('M203 65V135M341 65V135M214 134V13M222 134V13M322 134V13M330 134V13')
        +repeat(4,i=>path('M209 '+(91+i*12)+'l126 -6',accent(spiral)))
        +path('M142 81H118M204 65H119M329 13H414M342 65H414','fine')
        +vDim(129,65,16,n==='Embedment')+text(79,77,read('Embedment'),selected(n==='Embedment'))
        +vDim(409,13,52,!spiral&&n!=='Embedment')
        +text(476,48,read('Bar projection'),selected(!spiral&&n!=='Embedment'),17);
      if (read('Spiral into the pile cap')==='On') s+=repeat(4,i=>path('M209 '+(44+i*12)+'l126 -6','active'));
      if (read('Spiral and rings 75 mm from head')==='Off') s+=path('M209 68l126 -6','active');
      s+=text(300,157,n+' · '+caption,'focus',55);
      break;
    }
    case 'laps':
    case 'zones':
    case 'stock': {
      const length=topic==='stock', zone=topic==='zones', bundle=n.startsWith('Stagger');
      const a=length?96:zone?220:242, b=length?507:zone?315:364;
      s=path('M48 80H552','axis')+path('M63 62H'+b+'M'+a+' 88H537','')
        +path('M63 66H'+b+'M'+a+' 92H537','')
        +path('M'+a+' 94V33M'+b+' 68V33','fine')+hDim(a,40,b-a,true)
        +path('M'+a+' 66H'+b+'M'+a+' 88H'+b,'active')
        +text((a+b)/2,27,length?read('Stock length'):zone?'Zone change':bundle?'Bundle lap':lap(n),'focus',32);
      if(bundle) s+=path('M96 108H458M343 119H546','active');
      if(zone) s+=path('M301 10V132','axis')+path('M78 110H299l18 10H525','active');
      if(length) s+=path('M96 91H507M96 99H507M96 107H507','active')+path('M96 61l12 12m-12 20l12 12M507 61l-12 12m12 20l-12 12');
      s+=text(300,154,n+' · '+caption,'dim',62);break;
    }
    case 'ties':
      s=bars(111,19,110)+wind(105,36,7,-11,n==='Spiral end turns')+path('M104 21H196M104 127H196',accent(n==='Spiral end turns'))
        +bars(407,19,110)+wind(401,23,8,0,n!=='Spiral end turns')+captionPair('Spiral','Rings')
        +text(298,86,caption,'focus',25);break;
    case 'title': {
      const rows=['Project','Legal owner','Drawn by','Checked by','Approved by'];
      s=box(62,14,470,127,'concrete')+path('M245 14V141','fine');
      rows.forEach((key,i)=>{
        const y=15+i*25;
        if(i) s+=path('M62 '+y+'H532','fine');
        if(key===n) s+=box(63,y,468,25,'soft active ticks');
        s+=text(150,y+17,key,key===n?'title-focus':'')+text(389,y+17,read(key)||'—',key===n?'title-focus':'',28);
      });break;
    }
    case 'notes':
      s=box(71,18,458,119,'concrete')+path('M278 18V137M71 108H529M353 108V137','fine')
        +repeat(3,i=>path('M99 '+(41+i*23)+'H250','axis'))
        +repeat(5,i=>dots(105+(i%3)*62,42+Math.floor(i/3)*45))
        +repeat(4,i=>path('M306 '+(37+i*16)+'h176','fine'))
        +box(n==='Project notes'?279:72,19,n==='Project notes'?249:206,88,'active')
        +text(174,128,'Key plan')+text(395,128,'Notes')+text(300,157,caption,'focus',50);break;
    case 'concrete':
      s=ring(148,72,54)+repeat(4,i=>circle(148+27*Math.cos(i*Math.PI/2),72+27*Math.sin(i*Math.PI/2),7,'active'))
        +path('M370 34V124H487V34M356 49H501','concrete')+path('M389 124V15M468 124V15','active')
        +text(148,157,'Pile section')+text(431,157,caption,'focus',29);break;
    default: {
      const bent=topic==='codes';
      if(bent) s=path('M85 108H267Q281 108 281 94V32H339V105H512','active')
        +path('M85 117V43M267 104V43M339 37H429M351 105H429','fine')+hDim(85,50,182,false)+vDim(420,37,68,false)
        +text(182,35,'Cut length')+text(472,74,'Bend');
      else s=ring(144,71,55)+repeat(5,i=>circle(333+i*45,77,7+i*2.2,'steel'))+path('M307 77H546','axis')
        +hDim(499,43,30,true)+path('M499 77V36M529 77V36','fine');
      s+=text(300,155,n+' · '+caption,'focus',65);
    }
  }
  return '<svg class="drawing" role="img" aria-label="'+escapeText(n+' · '+caption)+'" viewBox="'+(topic==='title'?'0 10 600 137':'0 0 600 168')+'">'+s+'</svg>'+
    (topic==='title'?'':'<span class="stamp">Not to scale</span>');
}
