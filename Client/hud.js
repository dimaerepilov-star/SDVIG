import { clamp, project } from './math.js';
import { levelOf, levels, locationName, shownBlock, shownStair } from './levels.js';
import { paths } from './icons.js';
import { worldFov } from './kaskad.js';
import { room, two, bayName, zoneName } from './views.js';

const lime='#bfd596',cyan='#a6c4d5',white='#f3efe3',red='#e98563',bg='#161813e8',soft='#c8c9bc';
const glyphs=new Map();
function glyph(c,name,x,y,size,color){
  if(!glyphs.has(name))glyphs.set(name,new Path2D(paths[name]));
  c.save();
  c.translate(x-size/2,y-size/2);c.scale(size/24,size/24);
  c.lineWidth=2;c.lineCap='round';c.lineJoin='round';c.strokeStyle=color;
  c.stroke(glyphs.get(name));c.restore();
}
const distance=(p,t)=>Math.hypot(p.x-t.x,p.z-t.z);

const gold='#f5c376',mint='#92d7b1';
const clock=sec=>Math.floor(sec/60)+':'+String(Math.ceil(sec)%60).padStart(2,'0');
const workLabel={exit:'Эвакуация',panel:'Открываем выход',claim:'Забираем груз',heal:'Аптечка',help:'Помощь напарнику'};

function symbols(c,scene,frame,level,x,z,big){
  const op=frame.outing,r=big?10:5.2;
  c.save();
  c.font='800 '+(big?14:9)+'px "Segoe UI",sans-serif';
  c.textAlign='center';c.textBaseline='middle';
  function mark(p,char,color,down=false){
    if(!down&&levelOf(p,scene)!==level)return;
    const px=x(p.x),py=z(p.z);
    const s=down?r+2:r;
    c.fillStyle='#19201c';c.fillRect(px-s-1,py-s-1,s*2+2,s*2+2);
    c.fillStyle=color;c.fillRect(px-s,py-s,s*2,s*2);
    c.fillStyle='#19201c';c.fillText(char,px,py);
  }
  for(const d of frame.drops){
    if(d.kind==='aid')mark(d,'+',mint);
    if(d.kind==='parcel')mark(d,'!',gold);
  }
  if(op){
    if(op.available)mark(op.stop,'!',gold);
    if(!op.unlocked)mark(op.panel,'П',cyan);
    mark(op.exit,'E',op.unlocked?lime:'#a39d91');
  }
  for(const a of frame.players)if(a.down)mark(a,'+',red,true);
  c.restore();
}

function visible(scene,p,t,open,ally=false){
  const y=(p.y??0)+(p.down?.86:1.55),dy=(ally?(t.y??0)+1.55:t.y)-y;
  if(scene.district&&Math.abs(dy)>.001){
    const point=f=>({x:p.x+(t.x-p.x)*f,z:p.z+(t.z-p.z)*f});
    for(const d of scene.district.decks){
      const f=(d.y-y)/dy;
      if(f<=0||f>=1)continue;
      const pos=point(f);
      if(pos.x>=d.x1&&pos.x<=d.x2&&pos.z>=d.z1&&pos.z<=d.z2)return false;
    }
    const roof=(5.21-y)/dy;
    if(roof>0&&roof<1&&room(point(roof),scene)<=10)return false;
    if(y<0&&y+dy>0||y>0&&y+dy<0)return false;
  }
  for(const b of scene.blocks){
    if(b.gate&&open.includes(b.gate))continue;
    const low=b.y??0,high=low+b.h;
    if(Math.min(y,y+dy)>high||Math.max(y,y+dy)<low)continue;
    let x=b.x-p.x,z=b.z-p.z,dx=t.x-p.x,dz=t.z-p.z;
    if(b.angle){
      const s=Math.sin(b.angle),c=Math.cos(b.angle);
      [x,z]=[x*c+z*s,z*c-x*s];[dx,dz]=[dx*c+dz*s,dz*c-dx*s];
    }
    const u=(x-b.w*.5)/(dx||1e-8),v=(x+b.w*.5)/(dx||1e-8);
    const a=(z-b.d*.5)/(dz||1e-8),d=(z+b.d*.5)/(dz||1e-8);
    const q=(low-y)/(dy||1e-8),r=(high-y)/(dy||1e-8);
    if(Math.max(0,Math.min(u,v),Math.min(a,d),Math.min(q,r))<Math.min(1,Math.max(u,v),Math.max(a,d),Math.max(q,r)))return false;
  }
  return true;
}

export function drawHud(canvas,scene,frame,s,p,vp,fx) {
  const dpr=Math.min(devicePixelRatio,1.5), w=innerWidth,h=innerHeight;
  if(canvas.width!==Math.round(w*dpr)||canvas.height!==Math.round(h*dpr)){
    canvas.width=Math.round(w*dpr);canvas.height=Math.round(h*dpr);
  }
  const c=canvas.getContext('2d');
  c.setTransform(dpr,0,0,dpr,0,0);
  c.clearRect(0,0,w,h);
  function rect(x,y,width,height,color){
    c.fillStyle=color;c.fillRect(x,y,width,height);
  }
  function text(str,x,y,size=14,color=white,align='left',weight=600){
    c.fillStyle=color;c.font=weight+' '+size+'px "Segoe UI",sans-serif';
    c.textAlign=align;c.textBaseline='middle';
    c.fillText(str,x,y);
  }
  function dot(x,y,r,color){
    c.fillStyle=color;c.beginPath();c.arc(x,y,r,0,Math.PI*2);c.fill();
  }
  const cx=w/2,cy=h/2,inRange=scene.id<0,sorting=scene.goal==='sorting';
  for(const spark of fx.sparks){
    if(!visible(scene,p,spark,frame.openGates))continue;
    const [u,v,z]=project(vp,[spark.x,spark.y,spark.z]);
    if(z<.3)continue;
    const t=clamp((performance.now()-spark.born)/(spark.broken?460:220),0,1);
    const x=(1+u)*cx,y=(1-v)*cy,r=Math.min(180,h/z)*(spark.broken?1:.54);
    c.globalAlpha=1-t;
    for(let i=0;i<(spark.broken?22:8);i++){
      const a=i*2.39,l=r*t*(.46+i%5*.19);
      rect(x+Math.sin(a)*l,y+Math.cos(a)*l+.71*r*t*t,2+i%4,2+i%3,spark.color);
    }
    c.globalAlpha=1;
  }
  if(fx.hurt>0){
    const glow=c.createRadialGradient(cx,cy,h*.2,cx,cy,w*.57);
    glow.addColorStop(0,'#ff432000');glow.addColorStop(1,'#ff4320aa');
    c.globalAlpha=fx.hurt;
    rect(0,0,w,h,glow);
    c.globalAlpha=1;
  }
  for(const t of frame.targets){
    if(t.hp<=0||!visible(scene,p,t,frame.openGates))continue;
    const [u,v,z]=project(vp,[t.x,t.kind==='drone'?2.08:t.y+1.01,t.z]);
    if(z<.8||z>22||Math.abs(u)>1||Math.abs(v)>1) continue;
    const x=(1+u)*cx,y=(1-v)*cy;
    if(t.charge>0||t.hp<t.maxHp||t.kind==='relay'||(t.kind==='drone'&&Math.abs(u)<.19&&Math.abs(v)<.44)){
      rect(x-24,y-1,48,5,bg);
      rect(x-23,y,46*t.hp/t.maxHp,3,t.kind==='drone'?red:cyan);
      if(t.charge>0){
        rect(x-24,y-6,48,5,bg);
        rect(x-23,y-5,46*t.charge,3,'#ffcb71');
      }
    }
  }
  for(const ally of frame.players.filter(t=>t.id!==p.id)){
    const [u,v,z]=project(vp,[ally.x,(ally.down?1.31:2.1)+(ally.y??0),ally.z]);
    if(z<.5||distance(ally,p)<.88||!visible(scene,p,ally,frame.openGates,true))continue;
    const x=(1+u)*cx,y=(1-v)*cy;
    const name=s.team.find(m=>m.id===ally.id)?.name;
    if(name){
      const label=ally.down?'+  '+name+'   '+Math.ceil(ally.down)+' с':name;
      if(ally.down)rect(x-90,y-12,180,24,bg);
      text(label,x+1,y+1,14,bg,'center',700);
      text(label,x,y,14,ally.down?red:cyan,'center');
    }
  }

  // Keep the last shot's marks anchored to the range as the player turns.
  if(inRange)for(const mark of fx.marks){
    const [u,v,z]=project(vp,[mark.tx,mark.ty,mark.tz]);
    if(z<.1)continue;
    const x=(1+u)*cx,y=(1-v)*cy;
    c.globalAlpha=clamp((mark.until-performance.now())/350,0,1);
    dot(x,y,4.2,'#172021');dot(x,y,2.9,mark.hit?lime:'#ffb266');
    c.globalAlpha=1;
  }
  const size=Math.round(clamp(Math.min(w*.17,h*.235),100,225)),ox=w-size-22,oy=22;
  if(!inRange){
    const k=size/scene.width,mh=scene.depth*k,level=levelOf(p,scene);
    rect(ox-6,oy-6,size+12,mh+41,bg);
    terrainPlan(c,scene,ox,oy,k,0,level);
    if(!level)drawGates(c,scene,frame,ox,oy,k);
    for(const d of frame.drops)if(d.kind==='material'&&levelOf(d,scene)===level)dot(ox+d.x*k,oy+d.z*k,d.sample?4:1.9,d.sample?'#9cc6dc':'#ffba61');
    if(!level){
      c.strokeStyle=lime;c.lineWidth=1.6;
      c.beginPath();c.arc(ox+scene.startX*k,oy+scene.startZ*k,1.65*k,0,Math.PI*2);c.stroke();
      for(const t of frame.targets.filter(t=>t.hp>0))dot(ox+t.x*k,oy+t.z*k,t.kind==='drone'?3.4:5,t.kind==='drone'?red:cyan);
      for(const l of frame.lines){
        const x=ox+l.x*k,y=oy+l.z*k,r=size<147?6:8;
        rect(x-r-1,y-r-1,r*2+2,r*2+2,bg);
        rect(x-r,y-r,r*2,r*2,l.running?lime:l.ready?'#efbf70':cyan);
        text(String(l.id),x,y,r+5,'#141914','center',800);
      }
    }
    symbols(c,scene,frame,level,n=>ox+n*k,n=>oy+n*k,false);
    for(const a of frame.players){
      if(a.down&&a.id!==p.id)continue;
      c.save();
      if(levelOf(a,scene)!==level)c.globalAlpha=.42;
      c.translate(ox+a.x*k,oy+a.z*k);
      c.rotate(a.id===p.id?p.yaw:a.yaw);
      c.beginPath();c.moveTo(0,-8);c.lineTo(5,6);c.lineTo(0,3);c.lineTo(-5,6);c.closePath();
      c.fillStyle=a.id===p.id?white:cyan;
      c.strokeStyle='#0c161b';c.lineWidth=2;c.stroke();c.fill();
      c.restore();
    }
    text(level===1&&size<147?'Крыши':level?levels[level]:'Выход',ox,oy+mh+22,level&&size<147?10:13,lime);
    text('Груз',ox+size,oy+mh+22,13,'#ffbb6c','right');
    if(!level&&size>=150)text(sorting?'Линии':'Кейс',ox+size*.5,oy+mh+22,13,'#9cc6dc','center');
    rect(ox-6,oy+mh+38,size+12,26,bg);
    text('M    Карта',ox+size/2,oy+mh+51,13,white,'center');
    const op=frame.outing;
    if(op&&(p.parcel||op.available)){
      const y=oy+mh+68;
      const full=size>=168;
      rect(ox-6,y,size+12,full?54:31,bg);
      if(full)glyph(c,'urgent',ox+13,y+15,18,gold);
      text(p.parcel?'Груз у вас':full?'Срочный груз':'Груз',ox+(full?29:5),y+16,full?14:12,gold);
      text(p.parcel?'+'+op.value:clock(op.seconds),ox+size-4,y+16,full?15:12,white,'right');
      if(full)text(p.parcel?'Доставьте на базу':op.stop.name,ox+5,y+37,13,soft);
    }
  }
  const small=w<750;
  const panelWidth=Math.min(small?200:315,w-size-53);
  rect(18,16,panelWidth,73,bg);
  if(inRange){
    text('ПОЛИГОН',33,38,13,lime);
    text('Мишени  '+p.score+'     Точность  '+(p.shots?Math.round(p.hits/p.shots*100):0)+'%',33,66,small?12:17);
    if(p.lastShot){
      const {hits,count,damage}=p.lastShot;
      rect(18,95,panelWidth,small?44:62,bg);
      if(!small)text('ПОСЛЕДНИЙ ВЫСТРЕЛ',33,113,12,soft);
      const y=small?117:137;
      text('В цель  '+hits+'/'+count,33,y,small?12:16,hits?lime:white);
      text('Урон  '+damage,18+panelWidth-14,y,small?12:16,white,'right');
    }
  }else{
    const bay=scene.bays.find(b=>b.id===room(p,scene));
    const location=locationName(p,scene,small);
    text(location?location.toUpperCase():bay?zoneName(bay.id).toUpperCase()+(small?'':'   ·   '+bayName[bay.kind].toUpperCase()):'КОНТРАКТ  №'+scene.id,33,38,13,lime);
    const goal=frame.complete?'Выполнено':sorting?(small?'Линии':'Запустите линии'):scene.goal==='relay'?'Закройте мишени':'Соперники';
    text(goal,33,66,small?12:17,frame.complete?lime:white);
    text(frame.count+' / '+scene.required,18+panelWidth-14,66,small?12:17,white,'right');
    rect(18,95,panelWidth,36,bg);
    const capacity=p.used>=p.slots?red:soft;
    glyph(c,'bag',41,112,19,capacity);
    text('Tab   Рюкзак '+p.used+'/'+p.slots,57,113,small?12:14,capacity);
    text((small?'× ':'Материалы × ')+p.cargo,18+panelWidth-14,113,small?13:14,'#ffbc72','right');
    if(p.sample){
      rect(18,137,panelWidth,36,bg);
      text(p.sample==='arc'?'Сумка':'Накладки',33,155,14,'#9cc6dc');
    }
    if(sorting&&!frame.complete){
      rect(18,137,panelWidth,78,bg);
      for(const line of frame.lines){
        const y=131+line.id*24;
        text((small?'№ ':'Линия ')+two(line.id),33,y,13,soft);
        text(line.running?'Работает':line.ready?'К запуску':'Настройка',18+panelWidth-14,y,13,line.running?lime:line.ready?'#efbf70':cyan,'right');
      }
    }
  }

  const compact=h<566||w<750,barWidth=Math.min(compact?197:242,w*.44);
  const a=p.action,bottom=h-20,rh=compact?33:42;
  function gauge(row,label,value,max,color,progress=value/max){
    const y=bottom-row*(rh+3)-rh;
    rect(18,y,barWidth,rh,bg);
    glyph(c,['supply','shield','health'][row],39,y+rh*.42,compact?16:19,color);
    text(label,55,y+rh*.42,compact?12:14,soft);
    if(max)text(Math.ceil(value)+' / '+max,18+barWidth-12,y+rh*.42,compact?13:15,color,'right');
    rect(30,y+rh-7,barWidth-24,3,'#405055');
    rect(30,y+rh-7,(barWidth-24)*clamp(progress,0,1),3,color);
  }
  if(!inRange){
    const y=bottom-3*(rh+3)-26;
    rect(18,y,barWidth,26,bg);
    text('H   Аптечки  '+p.kits,30,y+13,compact?11:13,p.kits?mint:soft);
    text('Ремонт  '+p.repairs,barWidth+6,y+13,compact?11:13,p.repairs?white:soft,'right');
    gauge(2,'Здоровье',p.health,100,p.health<40?red:mint);
  }
  gauge(1,'Броня',p.shield,s.me.maxShield,p.shield<30?red:cyan);
  if(p.reload>0)gauge(0,'Перезарядка',0,0,gold,1-p.reload/s.me.reloadTime);
  else gauge(0,'Патроны',p.ammo,s.me.maxAmmo,p.ammo<3?red:gold);
  if(w>650){
    rect(w-141,h-58,121,37,bg);
    text('Esc   Меню',w-81,h-40,14,white,'center');
  }
  const line=frame.lines.find(l=>l.id===p.nearLine&&!l.running);
  const gate=scene.passages.find(d=>d.id===p.nearGate);
  const gateHint=gate&&(room(p,scene)===gate.release?'F   Открыть ворота':'Проезд открывается из цеха '+two(gate.release));
  const prompt=p.prompt?'F   '+p.prompt.label:line?'F   '+(line.ready?'Запустить':'Настроить')+' линию '+two(line.id):gateHint;
  const hint=inRange?'ЛКМ   Огонь     ·     R   Перезарядка':prompt||
    (p.exit?'E   Эвакуация с добычей':frame.complete?'К зелёной разметке':sorting?'Подойдите к линии на карте':p.health<100&&p.kits?'H   Использовать аптечку':null);
  const tx=w<887&&w>535?(w+barWidth+18-(w>650?141:0))/2:cx;
  const ty=w<536?h-185:bottom-21;
  if(p.down){
    rect(0,0,w,h,'#44160730');
    const width=Math.min(w-32,402);
    rect(cx-width/2,cy-59,width,118,bg);
    text('Нужна помощь   ·   '+Math.ceil(p.down)+' с',cx,cy-30,20,red,'center');
    text(p.kits?'H    Подняться с аптечкой':'Напарник может поднять вас по F',cx,cy+4,15,white,'center');
    text('E    Аварийный возврат',cx,cy+32,14,soft,'center');
  }
  if(a){
    const width=Math.min(300,w<536?w-25:w-barWidth-194);
    const y=ty-(w<536?0:16);
    rect(tx-width/2,y-31,width,62,bg);
    text((p.down?'Подъём':workLabel[a.verb])+'   '+a.left.toFixed(1)+' с',tx,y-14,14,white,'center');
    rect(tx-width/2+12,y,width-24,4,'#405055');
    rect(tx-width/2+12,y,(width-24)*clamp(1-a.left/a.duration,0,1),4,a.verb==='exit'?lime:gold);
    text('X   Отменить',tx,y+17,12,soft,'center');
  }else if(!p.down&&hint&&(w>535||!inRange)){
    const width=Math.min(w-26,w>535&&w<887?w-barWidth-(w>650?184:44):346);
    rect(tx-width/2,ty-18,width,37,bg);
    text(hint,tx,ty,compact?12:14,prompt?gold:p.exit||frame.complete?lime:white,'center');
    if(p.prompt&&(gate||line)){
      rect(tx-width/2,ty-50,width,30,bg);
      text('Shift + F   '+(line?'Линия '+two(line.id):'Ворота'),tx,ty-35,13,cyan,'center');
    }else if(prompt&&p.exit){
      rect(tx-width/2,ty-50,width,30,bg);
      text('E   Эвакуация',tx,ty-35,13,lime,'center');
    }
  }
  if(fx.free){
    rect(cx-150,15,300,32,bg);
    text('Обзор стрелками или перетаскиванием',cx,31,13,soft,'center');
  }
  if(p.down||a){
    if(fx.mapOpen)floorPlan(c,w,h,scene,frame,s,p,fx.mapLevel??levelOf(p,scene));
    return;
  }
  c.save();
  c.translate(cx,cy);c.shadowBlur=3;c.shadowColor='black';
  if(scene.spread){
    c.beginPath();c.arc(0,0,scene.spread*h/(2*Math.tan(worldFov/2)),0,Math.PI*2);
    c.strokeStyle='#ffffff88';c.lineWidth=1.35;c.setLineDash([6,6]);c.stroke();
  }
  dot(0,0,2.1,white);
  if(fx.hit>0)c.rotate(Math.PI/4);
  for(let i=0;i<4;i++){c.rotate(Math.PI/2);rect(6+fx.kick*3,-1,8,2,fx.hit>0?lime:white);}
  c.restore();
  if(fx.mapOpen&&!inRange)floorPlan(c,w,h,scene,frame,s,p,fx.mapLevel??levelOf(p,scene));
}
function drawGates(c,scene,frame,ox,oy,k){
  for(const d of scene.passages){
    if(!d.release)continue;
    c.save();
    c.translate(ox+d.x*k,oy+d.z*k);
    c.rotate((d.vertical?-Math.PI/2:0)+(d.release===d.a?Math.PI:0));
    const half=d.span*k/2,t=Math.max(2,k*.37);
    if(frame.openGates.includes(d.id)){
      c.fillStyle=lime;
      c.fillRect(-half,-t,t,t*2);
      c.fillRect(half-t,-t,t,t*2);
    }else{
      c.fillStyle='#ed966a';
      c.fillRect(-half,-t*.65,half*2,t*1.3);
      c.beginPath();c.moveTo(0,t*1.29);c.lineTo(t*1.62,t*3.07);c.lineTo(-t*1.62,t*3.07);c.fill();
    }
    c.restore();
  }
}

function terrainPlan(c,scene,ox,oy,k,local,level=0){
  c.save();
  c.translate(ox,oy);c.scale(k,k);
  c.fillStyle=!level&&scene.bays.length?'#283227':'#222b28';
  c.fillRect(0,0,scene.width,scene.depth);
  const d=scene.district;
  const slab=(b,color)=>{
    c.fillStyle=color;
    c.fillRect(b.x1,b.z1,b.x2-b.x1,b.z2-b.z1);
  };
  if(d){
    for(const h of d.hills){
      for(const r of [1,.75,.49,.24]){
        c.fillStyle=level?'#263029':'#72895a32';c.strokeStyle=level?'#374138':'#71895b';
        c.beginPath();c.ellipse(h.x,h.z,r*h.rx,r*h.rz,0,0,2*Math.PI);
        c.fill();c.lineWidth=.48/k;c.stroke();
      }
    }
    if(!level)for(const r of d.roads)slab(r,'#444a41');
    for(const b of d.buildings)slab(b,level?'#2b3430':'#3e4642');
  }
  if(scene.bays.length){
    if(!level){
      const offsetX=d?.offsetX??0,offsetZ=d?.offsetZ??0;
      c.save();c.translate(offsetX,offsetZ);
      c.fillStyle='#41463f';
      c.fillRect(5,54,66,6);
      c.fillRect(scene.startX-offsetX-3,29,6,(d?80:scene.depth)-29);
      c.fillRect(4,8,4,50);c.fillRect(68,8,4,50);
      c.fillStyle='#898973';
      for(let i=7;i<70;i+=3)c.fillRect(i,57,1.44,.14);
      c.restore();
    }
    for(const bay of scene.bays){
      if(!bay.points.length)continue;
      c.beginPath();
      for(const p of bay.points)c.lineTo(p.x,p.z);
      c.closePath();
      c.fillStyle=level===1?'#48514f':level?'#2b3430':bay.id===local?'#514838':'#323937';c.fill();
    }
  }
  if(d&&level)for(const b of d.decks){
    if(level===-1&&b.y<0||level===1&&b.y>=5&&b.y<8||level===2&&b.y>=8)
      slab(b,b.kind==='bridge'?'#77785c':'#48514f');
  }
  for(const b of scene.blocks){
    if(!shownBlock(b,level))continue;
    if(b.prop==='tree'){
      c.fillStyle='#506342';c.beginPath();c.arc(b.x,b.z,1.08,0,Math.PI*2);c.fill();continue;
    }
    const wall=['dispatch','depot','pump','loft','tunnel','return','facade','parapet'].includes(b.prop);
    c.fillStyle=wall?'#c2baa4':b.prop==='rail'?'#b9a577':b.crate||b.prop&&b.prop!=='wall'?'#63716b':'#acb7ac';
    const width=Math.max(1.4/k,b.w),depth=Math.max(1.4/k,b.d);
    if(b.angle){c.save();c.translate(b.x,b.z);c.rotate(b.angle);c.fillRect(-width/2,-depth/2,width,depth);c.restore();}
    else c.fillRect(b.x-width/2,b.z-depth/2,width,depth);
  }
  if(d){
    for(const s of d.stairs){
      if(!shownStair(s,level))continue;
      const up=level===-1||level===0&&Math.max(s.from,s.to)>0||level===1&&Math.max(s.from,s.to)>8;
      c.save();
      c.translate((s.x1+s.x2)/2,(s.z1+s.z2)/2);
      c.rotate((s.alongX?0:Math.PI/2)+((s.from<s.to)===up?0:Math.PI));
      const len=s.alongX?s.x2-s.x1:s.z2-s.z1;
      c.fillStyle=up?'#b19d64':'#6295a3';c.fillRect(-len/2,-2,len,4);
      c.fillStyle='#101d1c';
      for(let i=-len/2+.63;i<0;i+=1.02)c.fillRect(i,-2,.25,4);
      c.beginPath();c.moveTo(.23,-1.47);c.lineTo(len/2-.49,0);c.lineTo(.23,1.47);c.closePath();c.fill();
      c.restore();
    }
  }
  c.restore();
}

function floorPlan(c,w,h,scene,frame,state,self,level=0){
  const narrow=w<760 || h<525, side=narrow?0:228;
  const ratio=scene.depth/scene.width;
  const size=Math.round(Math.min(w-56-side,(h-(narrow?168:128))/ratio,930)),height=size*ratio;
  if(size<115)return;
  const k=size/scene.width,ox=Math.round((w-size-side)/2),oy=Math.round((h-height-(narrow?49:0))/2)+7;
  const scale=level===2?k*3.25:k;
  const px0=level===2?ox+size/2-21*scale:ox,py0=level===2?oy+height/2-48*scale:oy;
  const x=v=>px0+v*scale,z=v=>py0+v*scale;
  const label=(t,px,py,fs,color,align='left')=>{
    c.fillStyle=color;c.font='600 '+fs+'px "Segoe UI",sans-serif';
    c.textAlign=align;c.textBaseline='middle';c.fillText(t,px,py);
  };
  const dot=(px,py,r,color)=>{
    c.beginPath();c.arc(px,py,r,0,Math.PI*2);c.fillStyle=color;c.fill();
    c.lineWidth=1.5;c.strokeStyle='#151916';c.stroke();
  };
  c.save();
  c.fillStyle='#0c100ddc';c.fillRect(0,0,w,h);
  c.fillStyle='#1b1f1b';c.fillRect(ox-18,oy-57,size+side+36,height+(narrow?152:95));
  const district=scene.district;
  const title=district?levels[level]:'Промзона  ·  № '+scene.id;
  label(title,ox,oy-31,narrow?16:21,white);
  if(district)label(narrow?'Q   Этаж':'Q    Сменить уровень',ox+size+side-(narrow?44:171),oy-30,narrow?12:15,'#edc589','right');
  label(narrow?'M':'M   Закрыть карту',ox+size+side,oy-30,14,soft,'right');
  const local=room(self,scene);
  c.save();
  c.beginPath();c.rect(ox,oy,size,height);c.clip();
  terrainPlan(c,scene,px0,py0,scale,local,level);
  if(!level){
    drawGates(c,scene,frame,ox,oy,k);
    c.strokeStyle=lime;c.lineWidth=2;c.beginPath();c.arc(x(scene.startX),z(scene.startZ),k*1.87,0,Math.PI*2);c.stroke();
  }
  if(district){
    const labels=level===-1?[[18,43,'Диспетчерская'],[126,43,'Депо'],[72,5,'Насосная'],[72,58,'Подземная галерея']]:
      level===1?[[21,32,'Диспетчерская · 2 эт.'],[123,30,'Крыша депо'],[72,20,'Крыша завода']]:
      level===2?[[21,34,'Диспетчерская']]:
      [[21,32,'Диспетчерская'],[123,30,'Депо'],[72,4,'Насосная'],[90,5,'Башня'],[18,96,'Западный холм'],[126,99,'Восточный холм']];
    for(const [a,b,name] of labels){
      if(narrow&&['Западный холм','Восточный холм','Башня'].includes(name))continue;
      c.font='600 '+(narrow?10:14)+'px "Segoe UI",sans-serif';c.textAlign='center';c.textBaseline='middle';
      c.strokeStyle='#1b201d';c.lineWidth=3.6;
      const limit=(b===4?15:a===90?14:32)*scale;
      c.strokeText(name,x(a),z(b),limit);
      c.fillStyle='#efe2c7';c.fillText(name,x(a),z(b),limit);
    }
  }
  if(level===0||level===1)for(const bay of scene.bays){
    if(level===1&&bay.id>10)continue;
    const px=x(bay.x),r=Math.min(14,Math.max(10,k*1.14));
    // Keep names out of the central lane used by moving targets and away from the rare case.
    const sample=frame.drops.some(d=>d.sample&&Math.abs(d.x-bay.x)<4&&Math.abs(d.z-bay.z)<4);
    let offset=frame.lines.length ? .16 : sample ? -3.66 : -2.08;
    if(bay.id===13)offset=-3.48;
    if(bay.id===14)offset=0;
    const py=z(bay.z+offset);
    const color=bay.id===local?'#f0c47e':bay.kind==='entry'?lime:'#d0d5ca';
    c.lineWidth=3;c.strokeStyle='#1b201d';
    c.font='700 '+r+'px "Segoe UI",sans-serif';c.textAlign='center';c.textBaseline='middle';
    const name=two(bay.id)+(k>=8?'  '+bayName[bay.kind]:'');
    c.strokeText(name,px,py,8*k);
    c.fillStyle=color;c.fillText(name,px,py,8*k);
  }
  for(const d of frame.drops)if(d.kind==='material'&&levelOf(d,scene)===level)dot(x(d.x),z(d.z),d.sample?6:3.7,d.sample?cyan:'#f4b65d');
  if(!level)for(const t of frame.targets)if(t.hp>0){
    dot(x(t.x),z(t.z),6.4,t.kind==='relay'?cyan:red);
    dot(x(t.x),z(t.z),2.8,white);
  }
  if(!level)for(const line of frame.lines){
    const r=Math.max(8,Math.min(14,k*.96));
    c.fillStyle=line.running?lime:line.ready?'#e7b86d':cyan;
    c.fillRect(x(line.x)-r,z(line.z)-r,r*2,r*2);
    label(two(line.id),x(line.x),z(line.z),r,'#171a18','center');
  }
  symbols(c,scene,frame,level,x,z,true);
  for(const a of frame.players){
    if(a.down)continue;
    c.save();
    if(levelOf(a,scene)!==level)c.globalAlpha=.4;
    c.translate(x(a.x),z(a.z));c.rotate(a.yaw);
    c.beginPath();c.moveTo(0,-11);c.lineTo(7,8);c.lineTo(0,5);c.lineTo(-7,8);c.closePath();
    c.fillStyle=a.id===self.id?white:cyan;c.fill();
    c.strokeStyle='#161815';c.lineWidth=2;c.stroke();c.restore();
  }
  c.restore();
  const left=ox+size+27;
  if(narrow){
    label(level?'Уровень '+(level===-1?'−1':level+1):'Выход',ox,oy+height+24,13,lime);
    label('Груз',ox+size/2,oy+height+24,13,'#f4b65d','center');
    label(district?'Лестницы':'Ворота',ox+size,oy+height+24,13,district?'#e7c982':red,'right');
    const op=frame.outing;
    if(op){
      label(op.unlocked?'E   '+op.exit.name:'П   '+op.panel.name,ox,oy+height+46,12,op.unlocked?lime:cyan);
      label(op.claimed?'Груз забрали':'!   '+op.stop.name+'   '+clock(op.seconds),ox,oy+height+67,12,gold);
    }else label('F   Открыть со стороны треугольника',ox,oy+height+57,12,soft);
  }else{
    label('Смена',left,oy+12,18,white);
    let row=oy+46;
    for(const a of frame.players){
      const name=a.id===self.id?'Вы':state.team.find(t=>t.id===a.id)?.name??'Напарник';
      label(name.length>12?name.slice(0,11)+'…':name,left,row,13,a.id===self.id?white:cyan);
      label(a.down?'Помощь · '+Math.ceil(a.down)+' с':locationName(a,scene,true)||zoneName(room(a,scene)),left+198,row,13,a.down?red:soft,'right');
      row+=24;
    }
    const op=frame.outing;
    if(op){
      row+=10;
      label('E    '+op.exit.name,left,row,14,op.unlocked?lime:soft);row+=22;
      label(op.unlocked?'Запасной выход открыт':'П    '+op.panel.name,left,row,13,op.unlocked?lime:cyan);row+=29;
      label('!    Срочный груз',left,row,14,gold);
      label(op.claimed?'':clock(op.seconds),left+198,row,14,white,'right');row+=21;
      const holder=frame.players.find(p=>p.parcel);
      label(op.claimed?(self.parcel?'У вас  ·  +112 000 ₽ за доставку':holder?'У напарника':frame.drops.some(d=>d.kind==='parcel')?'Оставлен в секторе':'Отгрузка завершена'):
        (op.available?'':'Скоро · ')+op.stop.name,left,row,13,soft);row+=26;
      label('+    Аптечка',left,row,14,mint);row+=20;
    }
    row+=12;
    const legend=level?[['Материалы','#f4b65d']]:[['Выход',lime],['Материалы','#f4b65d'],...(frame.lines.length?
      [['Номер линии',cyan],['Линия к запуску','#e7b86d']]:
      [['Кейс',cyan],[scene.goal==='drone'?'Соперники':'Соперники / цели',red]])];
    for(const [name,color] of legend){
      dot(left+6,row,5.3,color);label(name,left+24,row,14,white);row+=25;
    }
    if(district){
      row+=6;
      for(const [up,color] of [[true,'#b19d64'],[false,'#6295a3']]){
        c.fillStyle=color;
        c.fillRect(left,row-6,17,12);
        label('▸',left+9,row-1,15,'#10201a','center');
        label(up?'Подъём':'Спуск',left+25,row,14,white);row+=23;
      }
      if(height>row-oy+99){
        row+=11;
        for(const n of [0,1,2,-1]){
          label((level===n?'›   ':'    ')+levels[n],left,row,14,level===n?'#efc581':soft);
          if(n===levelOf(self,scene))label('Вы здесь',left+198,row,13,lime,'right');
          row+=22;
        }
      }
    }
    if(!level&&scene.passages.length&&height>row-oy+134){
      row+=18;
      label('Служебные ворота',left,row,16,white);
      label('Нажмите F со стороны',left,row+26,14,soft);
      label('треугольника.',left,row+46,14,soft);
      for(const d of scene.passages.filter(d=>d.release)){
        const opened=frame.openGates.includes(d.id);
        label(two(d.a)+' – '+two(d.b),left,row+79,14,white);
        label(opened?'Открыто':'Из цеха '+two(d.release),left+198,row+79,14,opened?lime:red,'right');
        row+=26;
      }
    }
    if(!level&&frame.lines.length&&height>row-oy+150){
      let y=oy+height-62;
      for(const l of frame.lines){
        label('Линия '+two(l.id),left,y,14,white);
        label(zoneName(room(l,scene)),left+198,y,14,l.running?lime:l.ready?'#e7b86d':cyan,'right');y+=25;
      }
    }
  }
  c.restore();
}
