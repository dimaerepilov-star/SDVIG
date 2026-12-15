import { matrix, translate, ry, rx, rz, PI } from './math.js';
import { ink } from './materials.js';

const redLamp='ff5b37';
const iron='354346', steel='59696b',cream='e8dfc7', stripe='e2aa3a',oxide='ad5137',blue='3e6878';
const face=rx(PI/2),along=rz(PI/2);
function sign(g,text,x,y,z,w,h,color,turn=0){
  g.at('block',x,y,z,w,h,.014,color,ink(text),ry(turn));
}
function board(g,text,x,y,z,w,h,paint,turn=0){
  g.group(matrix(translate(x,y,z),ry(turn)),()=>{
    g.at('block',0,0,0,w,h,.13,paint,8);
    if(y<0)for(const s of [-1,1])g.at('block',s*w*.37,-y*.5,0,.048,-y-.18,.055,iron);
    g.at('block',0,h*.5,0,w+.12,.07,.19,iron);
    sign(g,text,0,0,.074,w*.86,h*.58,cream);
  });
}

// Work in coordinates local to a flight. +X always points uphill.
export function stair(g,s){
  const lo=Math.min(s.from,s.to),hi=Math.max(s.from,s.to),rise=hi-lo;
  const x=s.alongX?s.from<s.to?s.x1:s.x2:(s.x1+s.x2)/2;
  const z=s.alongX?(s.z1+s.z2)/2:s.from<s.to?s.z1:s.z2;
  const turn=s.alongX?s.from<s.to?0:PI:s.from<s.to?-PI/2:PI/2;
  const length=s.alongX?s.x2-s.x1:s.z2-s.z1;
  const width=s.alongX?s.z2-s.z1:s.x2-s.x1;
  const count=Math.round(rise/.19),step=length/count,height=rise/count;
  g.group(matrix(translate(x,lo,z),ry(turn)),()=>{
    for(let i=0;i<count;i++){
      const u=i*step,y=(i+1)*height;
      g.at('block',u+step/2,y-height*.71,0,step+.009,height*1.42,width,'888980',8);
      g.at('block',u+.043,y+.009,0,.086,.016,width-.15,i%5===0?stripe:'c9b68a',8);
    }
    for(const side of [-1,1]){
      const v=side*(width/2-.05);
      g.bar([0,-.07,v],[length,rise-.07,v],.23,iron);
      for(const h of [.48,.99])g.bar([0,h,v],[length,rise+h,v],.078,stripe);
      for(let j=0;j<=8;j++){
        g.at('block',j*length/8,j*rise/8+.47,v,.075,1.05,.075,iron);
        if(!s.exterior){
          g.at('block',j*length/8,rise+.47,v,.075,1.03,.075,iron);
        }
      }
      if(!s.exterior)for(const h of [.48,.99])
        g.at('block',length/2,rise+h,v,length,.078,.078,stripe);
    }
    // A small sign on the balustrade faces the high landing.
    if(!s.exterior){
      board(g,lo<0?'ПОДВАЛ':'СПУСК',.08,rise+.63,0,2.38,.55,iron,PI/2);
      board(g,lo<0?'ПОДВАЛ':'СПУСК',-.08,rise+.63,0,2.38,.55,iron,-PI/2);
    }
    if(lo>=0){
      // A solid plinth closes the non-walkable space beneath each raised flight.
      for(let j=1;j<count;j++){
        const dy=height*j;
        g.at('block',(j+.5)*step,dy/2,0,step+.003,dy,width-.22,'888981',8);
      }
      for(const side of [-1,1]){
        const v=side*(width/2-.09);
        g.at('block',length*.797,1.23,v,length*.37,2.38,.078,steel,11);
        for(let j=0;j<4;j++){
          const u=length*(.66+j*.09);
          g.at('block',u,1.23,v+side*.045,length*.084,2.26,.072,side<0?'526b70':'597477',8);
          g.at('block',u+.126,1.12,v+side*.095,.05,.22,.038,cream);
          for(let k=0;k<4;k++)g.at('block',u,1.79+.1*k,v+side*.089,length*.057,.046,.017,iron);
        }
      }
      const label=hi>8||s.exterior?'НА КРЫШУ':'ЭТАЖ  2';
      g.at('block',-.83,.011,0,1.4,.02,3.8,iron,8);
      g.at('block',-.81,.027,0,3.12,.51,.01,cream,ink(label),matrix(ry(-PI/2),rx(-PI/2)));
    }
  });
}

function railing(g,length){
  g.at('block',0,.08,0,length,.16,.17,iron);
  for(const y of [.51,.96])g.at('block',0,y,0,length,.075,.078,stripe);
  const n=Math.ceil(length/2.5);
  for(let j=0;j<=n;j++)g.at('block',(j/n-.5)*length,.52,0,.084,1,.086,steel);
}

function facade(g,kind,len,h,depth){
  const hall=kind==='depot',upper=kind==='loft',pump=kind==='pump';
  const base=hall?'648595':pump?'9b6045':upper?'daced0':'d7cdac';
  const band=hall?blue:upper?'8e4737':pump?'507462':oxide;
  g.at('block',0,h/2,0,len,h,depth,base,hall?11:pump?10:8);
  g.at('block',0,.52,0,len,1.03,depth+.059,band,8);
  g.at('block',0,h-.204,0,len,.409,depth+.14,band,8);
  g.at('block',0,h-.016,0,len+.046,.086,depth+.28,iron);
  if(len<2.8)return;
  const n=Math.max(1,Math.floor(len/3.5)),w=len/n;
  const cy=hall?h-1.42:upper?2.19:2.55,wh=hall?1.12:1.75;
  for(let i=0;i<n;i++){
    const u=(i+.5)*w-len/2;
    g.at('block',u,cy,0,w-.53,wh+.24,depth+.092,iron);
    g.at('block',u,cy,0,w-.76,wh,depth+.127,hall?'72919a':'557176',13);
    g.at('block',u,cy+.28,0,w-.56,.08,depth+.15,iron);
    for(const s of [-1,1])g.at('block',u+s*(w-.61)/6,cy,0,.075,wh,depth+.152,iron);
    g.at('block',u,cy-wh/2-.13,0,w-.4,.09,depth+.45,steel);
    if(i>0)g.at('block',u-w/2,h/2,0,.19,h,depth+.24,hall?steel:'b6af99',8);
  }
}

function tunnelWall(g,len,h,depth){
  g.at('block',0,h/2,0,len,h,depth,'858377',8);
  g.at('block',0,.79,0,len,1.58,depth+.04,'405960',8);
  g.at('block',0,1.59,0,len,.095,depth+.06,'e4c487',8);
  g.at('block',0,.09,0,len,.18,depth+.12,iron);
  if(len<4)return;
  for(let x=-len/2+.24;x<len/2;x+=6.6){
    g.at('block',x,1.95,0,.28,3.89,depth+.42,'79796f',8);
    g.at('block',x,.87,0,.32,1.73,depth+.46,steel,8);
  }
}
function waterTower(g){
  for(const dx of [-1,1])for(const dz of [-1,1]){
    const x=1.85*dx,z=1.85*dz;
    g.at('block',x,5.3,z,.29,10.6,.29,iron);
    g.at('block',x,.59,z,.55,1.18,.55,'938a79',8);
    for(let i=0;i<3;i++)g.bar([x,i*3.2+.67,z],[-x,(i+1)*3.2+.67,z],.128,steel);
    for(let i=0;i<3;i++)g.bar([x,i*3.2+.67,z],[x,(i+1)*3.2+.67,-z],.128,steel);
  }
  g.at('block',0,1.16,0,3.98,2.32,3.98,'8d8a7b',8);
  g.at('block',0,2.33,0,4.27,.14,4.27,steel);
  g.at('block',0,1.1,2.01,1.52,2.18,.098,blue,11);
  g.at('block',.59,1.03,2.122,.096,.29,.12,cream);
  g.at('tube',0,5.2,0,.87,10.4,.87,steel,8);
  g.at('tube',0,10.52,0,7.94,.39,7.94,iron);
  g.at('tube',0,12.95,0,6.42,4.93,6.42,oxide,8);
  g.at('tube',0,13.07,0,6.54,2.14,6.54,cream,8);
  for(const y of [10.96,15.18])g.at('tube',0,y,0,6.71,.19,6.71,steel,8);
  g.at('cone',0,15.94,0,7.06,1.61,7.06,iron);
  g.at('tube',0,16.9,0,.23,.55,.23,redLamp,2);
  for(let i=0;i<18;i++){
    const a=PI*i/9;
    g.at('block',3.76*Math.sin(a),11.12,3.76*Math.cos(a),.076,1,.076,iron);
  }
  g.at('halo',0,11.61,0,7.67,7.67,7.67,stripe);
  board(g,'ВОДА',0,13.04,3.261,3.3,1.38,blue);
}

export function districtProp(g,b){
  const kind=b.prop;
  if(kind==='guide'){
    const {x,z}=b;
    g.at('nut',x,1.64,z,.201,3.64,.201,iron);
    g.at('block',x,.32,z,.44,.77,.44,'8f8a77',8);
    for(const [text,side,y,color] of [['ДИСПЕТЧЕРСКАЯ',-1,3.08,oxide],['ДЕПО',1,2.38,blue]]){
      g.at('block',x,y,z,4.25,.66,.28,iron);
      g.at('block',x,y,z+.13,4.17,.588,.088,color,8);
      sign(g,text,x-side*.32,y,z+.19,side===1?1.52:3.26,.343,cream);
      for(const s of [-1,1])g.bar([x+side*1.94,y,z+.2],[x+side*1.735,y+s*.184,z+.2],.067,cream);
      g.at('block',x+side*1.708,y,z+.2,.453,.067,.067,cream);
    }
    return;
  }
  if(kind==='rock'){
    g.at('canopy',b.x,.36,b.z,b.w,1.65,b.d,'797568',8,ry(b.x));return;
  }
  if(kind==='marker'){
    g.at('nut',b.x,2.79,b.z,.13,6.33,.13,cream);
    g.at('block',b.x+.88,5.27,b.z,1.78,1.02,.024,oxide,8);
    g.at('block',b.x+.88,5.27,b.z,1.79,.23,.037,cream,8);
    g.at('block',b.x,.39,b.z,.43,.98,.43,iron);return;
  }
  if(kind==='tower'){g.group(translate(b.x,0,b.z),()=>waterTower(g));return;}
  if(!['rail','parapet','tunnel','return','loft','dispatch','depot','pump','lintel'].includes(kind))return;
  const h=b.h,len=Math.max(b.w,b.d),depth=Math.min(b.w,b.d);
  g.group(matrix(translate(b.x,0,b.z),ry(b.angle?-b.angle:b.w<b.d?PI/2:0)),()=>{
    if(kind==='rail')railing(g,len);
    else if(kind==='parapet'){
      g.at('block',0,h/2,0,len,h,depth,'967563',10);
      g.at('block',0,h,0,len+.01,.116,depth+.19,steel);
    }else if(kind==='tunnel'||kind==='return')tunnelWall(g,len,h,depth);
    else if(kind==='lintel'){
      g.at('block',0,h/2,0,len,h,depth,steel,11);
      g.at('block',0,.12,0,len+.15,.23,depth+.34,iron);
      g.at('block',0,-.024,0,1.59,.07,.25,cream,2);
      for(const side of [-1,1]){
        g.at('block',side*(len/2+.079),-1.56,0,.19,3.13,depth+.32,iron);
        g.at('block',side*(len/2+.079),-2.51,0,.21,1.22,depth+.34,stripe);
      }
    }else facade(g,kind,len,h,depth);
  });
}

function gallery(g){
  // Ceiling slabs meet the floors of the three buildings at their foundations.
  g.at('block',72,-.155,50,80,.11,8,'7c7a6e',8);
  g.at('block',72,-.155,32,8,.11,28,'7c7a6e',8);
  function run(length){
    for(const s of [-1,1]){
      g.at('block',0,.015,s*2.88,length,.029,.121,'d7b96a',8);
      g.at('block',0,.012,s*3.27,length,.02,.375,iron,12);
      for(const [z,y,d,color] of [[3.15,3.3,.366,oxide],[2.701,3.29,.223,steel]]){
        g.at('tube',0,y,z*s,d,length,d,color,8,along);
      }
    }
    const n=Math.ceil(length/6);
    for(let i=0;i<n;i++){
      const u=length*((i+.5)/n-.5);
      g.at('block',u,3.54,0,.24,.22,7.92,iron);
      g.at('block',u,3.17,0,.52,.217,2.4,iron);
      g.at('block',u,3.04,0,.427,.08,2.11,'ffdfa5',2);
      for(const s of [-1,1]){
        g.at('block',u,3.27,s*2.942,.128,.56,1.04,iron);
        g.at('block',u,3.01,s*2.942,.24,.109,1.087,steel);
        g.at('block',u,.023,s*.184,1.43,.017,.087,'d8c385',8);
      }
    }
  }
  g.group(translate(72,-4,50),()=>run(100));
  g.group(matrix(translate(72,-4,31),ry(PI/2)),()=>run(30));
  for(const x of [30,65,112])board(g,'ДЕПО',x,-1.27,50,3,.61,blue,-PI/2);
  for(const x of [32,79,114])board(g,'ЗАПАД',x,-1.27,50,3,.61,oxide,PI/2);
  board(g,'К  НАСОСНОЙ',72,-1.27,44,4.4,.61,'3c6b56');
  board(g,'ПЕРЕХОД',72,-1.85,53.79,4.4,.7,iron,PI);
  board(g,'НАСОСНАЯ',72,-1.43,18.3,3.72,.71,'3c6b56');
}

function factoryBridge(g,d){
  const w=d.x2-d.x1,x=d.x1+w/2;
  for(const z of [40.3,43.7]){
    g.at('block',x,d.y-.37,z,w,.357,.22,steel);
    g.at('block',x,d.y+.014,z,w,.018,.12,stripe,8);
    const n=Math.ceil(w/2.5);
    for(let i=0;i<n;i++){
      const left=d.x1+w*i/n,right=d.x1+w*(i+1)/n;
      g.bar([left,d.y-.24,z],[(left+right)/2,d.y-1.11,z],.086,iron);
      g.bar([right,d.y-.24,z],[(left+right)/2,d.y-1.11,z],.086,iron);
    }
    g.at('block',x,d.y-1.11,z,w,.15,.168,iron);
    const turn=z===40.3?PI:0;
    board(g,'ПЕРЕХОД',x,d.y-.75,z+(z===40.3?-.17:.17),Math.min(w-.3,4),.84,blue,turn);
  }
}

function offices(g){
  // South fascia and station clock, readable from the approach road.
  board(g,'ДИСПЕТЧЕРСКАЯ',22,4.14,60.326,10.2,1.38,oxide);
  board(g,'ДИСПЕТЧЕРСКАЯ',32.372,4.14,53.85,9.7,1.39,oxide,PI/2);
  board(g,'МОСТ',31.7,8.755,42,3.96,.707,blue,-PI/2);
  g.at('block',22,3.227,60.985,6,.17,2.15,steel,11);
  g.at('block',22,3.2,62.07,6.12,.238,.099,oxide,8);
  g.at('block',13.37,6.67,60.27,3.52,5.417,.28,oxide,8);
  g.at('tube',13.37,7.17,60.45,3.09,.27,3.09,iron,0,face);
  g.at('tube',13.37,7.17,60.609,2.78,.084,2.78,cream,8,face);
  for(let i=0;i<12;i++){
    const a=PI*i/6;
    g.at('block',13.37+Math.sin(a)*1.156,7.17+Math.cos(a)*1.156,60.674,.08,.23,.06,iron,8,rz(-a));
  }
  for(const [dx,dy] of [[.885,.386],[-.673,.471]])g.bar([13.37,7.17,60.734],[13.37+dx,7.17+dy,60.734],.105,iron);
  board(g,'ЭТАЖ  2',22,3.84,36.31,4,.768,iron);
  board(g,'ПОДВАЛ',10.26,2.42,50,3,.768,iron,PI/2);
  board(g,'НА КРЫШУ',31.701,7.624,56,3.4,.892,iron,-PI/2);
  board(g,'ДЕПО',126,4.212,58.303,7.21,1.46,blue);
  board(g,'ДЕПО',111.712,4.212,42,6.41,1.46,blue,-PI/2);
  board(g,'ДЕПО',123,4.18,33.709,6.4,1.42,blue,PI);
  board(g,'ПОДВАЛ',133.719,2.835,50,3.6,.89,iron,-PI/2);
  board(g,'НАСОСНАЯ',72,3.21,18.32,8.23,1.37,'3c6b56');
  board(g,'НАСОСНАЯ',80.24,3.79,7,5.47,.93,'3c6b56',PI/2);
  board(g,'НАСОСНАЯ',63.76,3.79,7,5.47,.93,'3c6b56',-PI/2);
  // Clearly mark the open, east-facing door from inside the control room.
  board(g,'К ЗАВОДУ',31.7,4.17,55,3.9,.78,blue,-PI/2);
  for(const x of [117.5,124,130.3]){
    g.at('block',x,4.53,46,.177,.49,23.91,iron);
    g.at('block',x,4.23,46,.31,.16,23.91,stripe);
    for(const z of [38,46,54]){
      g.at('cone',x,3.88,z,1.14,.47,1.14,steel);
      g.at('tube',x,3.63,z,.83,.09,.83,cream,2);
    }
  }
  for(const y of [4.67,8.73])
    for(const z of [38,46,52,58])for(const x of [13,20,28]){
      if(z===58&&x===28&&y>5)continue;
      g.at('block',x,y,z,2.5,.15,.663,iron);
      g.at('block',x,y-.087,z,2.3,.053,.51,'fff1c8',2);
    }
}

export function district(g,m){
  for(const d of m.district.decks){
    const w=d.x2-d.x1,l=d.z2-d.z1,bridge=d.kind==='bridge',roof=d.kind==='terrace';
    g.at('block',d.x1+w/2,d.y-.105,d.z1+l/2,w,.21,l,
      bridge?'777c7a':roof?'858681':d.kind==='tunnel'?'807e75':'aaa79a',bridge?12:roof?8:3);
    if(bridge)factoryBridge(g,d);
  }
  for(const s of m.district.stairs)stair(g,s);
  gallery(g);
  offices(g);
  // A continuous guide stripe leads from one bridge to the other.
  for(let x=33;x<112;x+=3)g.at('block',x,5.22,42,1.54,.014,.134,'e5c573',8);
}
