import { $, escapeText as esc } from './icons.js';
import { yardVest } from './environment.js';
import { matrix, translate, ry } from './math.js';
import { ink } from './materials.js';

export const sections=['КПП','Двор','Склад','Цех'];
export const orderMap=order=>order && ({
  count:order.count,required:3,number:order.number,
  lines:order.lines.map((l,i)=>({id:i+1,name:sections[i+1],running:l.running,ready:l.ready,panel:l}))
});

// Use the loaded site's actual footprints so the west entrance, stairs and delivery bay stay in sync.
export function yardDiagram(scene,map,selected){
  const {startX:x,startZ:z,blocks}=scene,west=scene.seed===17005,side=west?-1:1;
  const walls=blocks.filter(b=>(b.y??0)<1.3 && (b.y??0)+b.h>.34 && (b.w>.25 || b.d>.25)).map(b=>{
    const barrier=(b.w>1.6||b.d>1.6)&&(b.w<.72||b.d<.72);
    return `<rect transform="translate(${b.x} ${b.z}) rotate(${(b.angle||0)*180/Math.PI})" x="${-b.w/2}" y="${-b.d/2}" width="${Math.max(.26,b.w)}" height="${Math.max(.26,b.d)}" fill="${barrier?'#a1aea2':'#56685e'}"/>`;
  }).join('');
  const stations=blocks.filter(b=>b.prop==='conveyor'||b.prop==='dispatch').map(b=>{
    const id=b.line||0,w=id?4:7;
    const dx=(id===3?0:id?-2.4:-5)*side,dy=id===3?-2.6:id===1?-2:0;
    const color=!id?'#e6e8df':map.lines[id-1].running?'#a2e8b3':selected===id?'#ffc169':'#ffdfaa';
    return `<g transform="translate(${b.x+dx} ${b.z+dy})">
      <rect x="${-w/2}" y="-1.7" width="${w}" height="3.4" fill="${color}" stroke="#142019" stroke-width=".27"/>
      <text y=".77" text-anchor="middle" fill="#141b17" font-size="2.16" font-weight="800">${id?'0'+id:'КПП'}</text></g>`;
  }).join('');
  return `<svg class="diagram" viewBox="${x-29} ${z-48} 58 55" role="img" aria-label="Двор ${scene.seed}, положение смены">
    <g transform="translate(${x} ${z}) scale(${side} 1)">
      <path d="M-27 5.3 V-26 H-17 V-24 H-4 V-31 H9 V-22 H22.4 V-27 H27 V5.3Z" fill="#24332d"/>
      <path d="M-8 -31V-43H9V-22H22.4V-31H9Z${west?' M9 -32 H27 V-44 H9Z':''}" fill="#35443b"/>
      <path d="M0 5V-31" stroke="#304035" stroke-width="6.4"/>
      <path d="M0 0V-29" stroke="#728071" stroke-width=".22" stroke-dasharray="1.5 2"/>
    </g>${walls}${stations}<g id="crew-map"></g></svg>`;
}

export function locateShift(state,frame){
  const people=frame?.players??[];
  const row=p=>state.team.find(t=>t.id===p.id)?.name||'Игрок';
  const self=p=>p.id===state.me.id, shade=p=>'#'+yardVest(p.vest??p.id);
  // Keep the map position exact. If two people stand together, fan out their badges.
  const placed=[];
  function offset(p){
    const near=placed.find(q=>Math.hypot(p.x-q.x,p.z-q.z)<3.35);
    if(!near)return [0,0];
    const bearing=Math.atan2(p.z-near.z,p.x-near.x);
    for(const r of [2.4,3.8,5.2])for(const i of [0,1,-1,2,-2,3,-3,4]){
      const angle=bearing+i*Math.PI/4,dx=r*Math.cos(angle),dz=r*Math.sin(angle);
      if(placed.every(q=>Math.hypot(p.x+dx-q.x,p.z+dz-q.z)>=3.35))return [dx,dz];
    }
    return [0,0];
  }
  $('crew-map').innerHTML=people.slice().sort((a,b)=>+self(b)-+self(a)||a.id-b.id).map(p=>{
    const [dx,dz]=offset(p);
    placed.push({x:p.x+dx,z:p.z+dz});
    return `<g data-player="${p.id}" transform="translate(${p.x} ${p.z})">
      <title>${esc(row(p))} · ${esc(p.area)}</title>
      ${dx||dz?`<path d="M0 0 L${dx} ${dz}" stroke="${shade(p)}" stroke-width=".27"/>`:''}
      <g transform="translate(${dx} ${dz}) rotate(${p.yaw*180/Math.PI})">
        <path d="M-.83 -1.65 L0 -2.54 L.83 -1.65 Z" fill="${shade(p)}"/>
        <circle class="crew-dot" r="1.32" stroke="${self(p)?'#fff5e3':'#111610'}" stroke-width=".33" fill="${shade(p)}"/>
        ${self(p)?'<circle r=".45" fill="#181c17"/>':''}</g></g>`;
  }).join('');
  const names=people.map(p=>`<div><b style="background:${shade(p)}"></b><span>${self(p)?'Вы':esc(row(p))}</span><strong>${esc(p.area)}</strong></div>`).join('');
  const rooms=$('crew-rooms');
  if(rooms.dataset.last!==names){rooms.innerHTML=names;rooms.dataset.last=names;}
}

const frame='283834',paint='365c52',gold='dcaf49',steel='a5ada6',white='efe7cb';
function atMachine(g,block,side,draw){
  g.group(matrix(translate(block.x,0,block.z),ry(block.line===2?side*Math.PI/2:0)),draw);
}

export function plantModel(g,b,side){
  atMachine(g,b,side,()=>{
    const box=(x,y,z,w,h,d,c)=>g.at('block',x,y,z,w,h,d,c,8);
    const sign=(text,x,y,z,w,h)=>g.at('block',x,y,z,w,h,.008,frame,ink(text));
    if(b.prop==='dispatch'){
      box(0,.5,0,1.53,1,.76,paint);
      box(0,.96,.04,1.71,.11,1.01,frame);
      box(0,.9,.52,1.7,.055,.04,gold);
      box(0,1.57,-.14,1.57,1.07,.46,frame);
      box(-.23,1.51,.1,.91,.59,.04,'15232a');
      for(let i=0;i<4;i++)box(-.56+.21*i,1.57-(i>1?.15:0),.128,.21,.066,.013,gold);
      box(-.245,1.495,.129,.054,.21,.015,gold);
      box(0,2.1,-.01,1.65,.32,.34,white);
      sign('ПУЛЬТ КПП',0,2.1,.169,1.47,.226);
      box(-.25,1.065,.31,.93,.092,.28,steel);
      for(const [i,tint]of [gold,'a84536'].entries())box(.43+.192*i,1.072,.313,.135,.12,.143,tint);
      for(let i=0;i<3;i++)box(.48,1.738-.22*i,.11,.286,.088,.071,steel);
      return;
    }
    for(const dir of [-1,1]){
      box(1.48*dir,.38,0,.24,.77,1.12,paint);
      box(1.48*dir,.076,0,.396,.15,1.22,gold);
      box(0,.79,.53*dir,3.8,.22,.11,paint);
      box(0,.9,.54*dir,3.8,.061,.118,gold);
      box(1.572*dir,1.213,0,.644,.659,1.12,paint);
      box(1.572*dir,1.457,.571,.639,.081,.045,gold);
      box(.75*dir,1.207,-.455,.066,.86,.066,frame);
    }
    box(0,.665,0,3.72,.091,1.06,frame);
    for(let i=0;i<28;i++){
      const x=-1.795+i*.133;
      g.bar([x,.833,-.47],[x,.833,.47],.119,steel,8,'tube');
    }
    box(-.73,.46,.52,.76,.53,.27,frame);
    for(const [i,tint] of ['88aa53',gold,'bc5940'].entries())box(-.928+.192*i,.51,.671,.12,.12,.123,tint);
    box(0,1.579,-.42,1.824,.414,.1,frame);
    box(0,1.579,-.347,1.738,.341,.049,white);
    box(-.595,1.579,-.315,.505,.34,.026,gold);
    sign('0'+b.line,-.595,1.578,-.292,.368,.234);
    sign('ЛИНИЯ',.25,1.578,-.309,1.04,.218);
    box(-1.635,1.735,.23,.088,.466,.084,frame);
  });
}

export function plantMotion(g,b,side,line,time){
  atMachine(g,b,side,()=>{
    g.at('tube',-1.635,1.943,.23,.202,.24,.202,line.running?'88e6ae':line.ready?'ffbf49':'9d453a',line.ready?2:8);
    if(!line.running)return;
    const x=1.54-((time+b.line*1.17)*.84)%3.08;
    g.at('block',x,1.111,0,.603,.418,.56,'cba16b',9);
    g.at('block',x,1.325,0,.079,.011,.566,'e3c696',9);
    g.at('block',x+.143,1.137,.283,.211,.125,.01,white);
    for(let i=0;i<6;i++)g.at('block',x+.079+i*.026,1.14,.291,.015,.086,.013,frame);
  });
}
