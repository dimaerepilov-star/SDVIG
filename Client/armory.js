import { $, icon } from './icons.js';
import { Batch } from './render.js';
import { clamp, matrix, look, perspective, project } from './math.js';
import { finishes, rigAnchors, rigModel, slotKeys } from './kaskad.js';
import { sound } from './audio.js';

const same=(a,b)=>a.length===b.length && a.every((p,i)=>p.kind===b[i].kind&&p.id===b[i].id);
const pinOrder=[2,3,7,5,0,4,6,1];
const types={'ks-m':'Карабин · КС-М','ks-k':'Компактный карабин · КС-К','ks-d':'Дробовик · ПР-Д'};
const number=x=>String(x).replace('.',',');
const value=(s,key)=>key==='rate'?+(1000/s.delay).toFixed(1):s[key];
const labels=[
  ['Урон за выстрел','volleyDamage',80],['За выстрел','rays',11],['Темп','rate',6,'/с'],
  ['Магазин','magazine',17],['Перезарядка','reloadTime',2.7,' с'],['Броня','armor',125]
];

function comparison(proposal,base){
  return labels.map(([label,key,max,suffix=''])=>{
    const v=value(proposal,key),b=value(base,key),delta=+(v-b).toFixed(2);
    const gain=key==='reloadTime'?-delta:delta;
    const color=gain<0?'negative':gain>0?'positive':'';
    const scale=Math.max(v,b,max);
    const offset=Math.min(v,b)/scale*100, width=Math.abs(v-b)/scale*100;
    const shotgun=proposal.model.shotgun;
    const name=key==='rays'?(shotgun?'Дробин':'Пуль'):label;
    const detail=key==='volleyDamage'&&shotgun?
      '<small>В среднем '+number(+proposal.power.toFixed(2))+' за дробину</small>':'';
    return `<div class="spec ${color}"><div class="row"><span>${name}</span>
      <strong>${delta?`<em>${delta>0?'+':''}${number(delta)}</em>`:''}${number(v)}${suffix}</strong></div>
      <div class="track"><div style="width:${offset}%"></div><i style="left:${offset}%;width:${width}%"></i></div>${detail}</div>`;
  }).join('');
}

function thumbnail(renderer,parts,shape,slot){
  const g=new Batch();
  if(slot===-1){
    // Keep platform options at one scale, with the current attachments.
    rigModel(g,parts,shape,false);
    const aim=[(shape.back+shape.tip)/2,-.25,0],eye=[aim[0]+1.11,.48,8.4];
    renderer.resize(512,160,1);
    renderer.draw(g,matrix(perspective(.405,3.2),look(eye,aim)),eye,3,'20221f');
    return renderer.canvas.toDataURL();
  }
  rigModel(g,parts,shape,false,slot);
  const min=[Infinity,Infinity,Infinity],max=[-Infinity,-Infinity,-Infinity];
  for(const instances of Object.values(g.data)){
    for(let i=0;i<instances.length;i+=20)for(let j=0;j<3;j++){
      const c=instances[i+12+j],r=(Math.abs(instances[i+j])+Math.abs(instances[i+4+j])+Math.abs(instances[i+8+j]))/2;
      min[j]=Math.min(min[j],c-r);max[j]=Math.max(max[j],c+r);
    }
  }
  if(!Number.isFinite(min[0]))return '';
  const aim=min.map((v,i)=>(v+max[i])/2);
  const distance=Math.max(max[0]-min[0],(max[1]-min[1])*1.38,(max[2]-min[2])*1.28)*1.57;
  const eye=[.52,.31,.89].map((n,i)=>aim[i]+n*distance);
  renderer.resize(156,108,1);
  renderer.draw(g,matrix(perspective(.62,156/108),look(eye,aim)),eye,3,'20221f');
  return renderer.canvas.toDataURL();
}

export class Armory {
  constructor(renderer,send,notice){
    this.renderer=renderer;this.send=send;this.notice=notice;
    this.el=$('rig-stage');
    this.slot=null;
    this.labels=true;
    this.all=true;
    this.cache=new Map();
    this.resetCamera();
    $('rig').addEventListener('click',e=>{
      const btn=e.target.closest('button[data-rig]');
      if(!btn||btn.disabled)return;
      sound.play('ui');
      this.handle(btn.dataset.rig,btn.dataset.key);
    });
    this.el.addEventListener('pointerdown',e=>{
      if(e.target.closest('button')||e.button!==0||this.drag)return;
      this.el.setPointerCapture(e.pointerId);
      this.drag={id:e.pointerId,x:e.clientX,y:e.clientY,yaw:this.yaw,pitch:this.pitch};
    });
    this.el.addEventListener('pointermove',e=>{
      const d=this.drag;
      if(!d||d.id!==e.pointerId)return;
      this.yaw=d.yaw-(e.clientX-d.x)*.008;
      this.pitch=clamp(d.pitch+(e.clientY-d.y)*.009,-1.4,1.4);
      this.invalid=true;
    });
    this.el.addEventListener('pointerup',e=>{
      if(!this.drag||e.pointerId!==this.drag.id)return;
      const d=this.drag;
      this.drag=null;
      if(Math.hypot(e.clientX-d.x,e.clientY-d.y)>4)return;
      const box=this.el.getBoundingClientRect();
      let nearest=null,best=Math.min(78,this.width*.095);
      for(const i of pinOrder){
        const [x,y]=this.locations[i];
        const distance=Math.hypot(e.clientX-box.x-x,e.clientY-box.y-y);
        if(distance<best){best=distance;nearest=i;}
      }
      if(nearest!==null)this.handle('slot',nearest);
    });
    this.el.addEventListener('lostpointercapture',()=>this.drag=null);
    this.el.addEventListener('wheel',e=>{
      e.preventDefault();
      this.zoom=clamp(this.zoom*Math.exp(-e.deltaY*.0012),.63,2.1);
      this.invalid=true;
    },{passive:false});
  }

  resetCamera(){this.yaw=.29;this.pitch=.15;this.zoom=1;this.invalid=true;}

  sync(state,config){
    this.config=config;
    this.variants=new Map(config.variants.map(item=>[item.key,item]));
    if(this.state?.rackRevision!==state.rackRevision){
      if(this.preview&&!this.waiting)this.notice('Напарник изменил сборку. Выберите модуль повторно.');
      const own=this.waiting && same(state.rack,this.waiting);
      this.undo=own?this.state.rack:null;
      this.preview=null;
      this.waiting=null;
      this.invalid=true;
    }else if(this.waiting)this.waiting=null;
    this.state=state;
    this.equipped=same(state.rack,state.me.gear);
  }

  proposal(fit){
    return fit.preview.map(key=>({id:this.variants.get(key).slot,kind:key}));
  }

  handle(act,key){
    const s=this.state;
    const commit=(type,values,expected)=>{
      if(!this.waiting && this.send(type,{...values,modern:true,rev:s.rackRevision}))this.waiting=expected;
    };
    switch(act){
      case 'slot':
        this.slot=Number(key);this.preview=null;break;
      case 'close':
        this.slot=null;this.preview=null;break;
      case 'labels':
        this.labels=!this.labels;break;
      case 'reset-camera':this.resetCamera();break;
      case 'all':this.all=!this.all;break;
      case 'finish':this.slot=8;this.choose(key);break;
      case 'choose':this.choose(key);break;
      case 'cancel':this.preview=null;break;
      case 'apply':
        if(this.preview)commit('fit',{id:this.preview.slot,text:this.preview.key},this.proposal(this.preview));
        return;
      case 'undo':
        if(this.preview)this.preview=null;
        else if(this.undo){commit('edit',{parts:this.undo},this.undo);return;}
        break;
      case 'revert':
        commit('reset',{},s.me.gear);
        return;
      case 'equip':
        if(!this.preview)this.send('equip',{modern:true,rev:s.rackRevision});
        return;
    }
    this.invalid=true;
    this.view();
  }

  choose(key){
    const fit=this.state.fittings.find(f=>f.key===key&&f.slot===this.slot);
    if(!fit||fit.reason)return;
    const next=this.proposal(fit);
    this.preview=same(next,this.state.rack)?null:fit;
  }

  image(parts,stats,slot){
    const keys=slotKeys(parts);
    if(!keys[slot]||slot===8)return '';
    const full=slot===0&&this.slot===0;
    const cacheKey=full?'platform:'+parts.map(p=>p.kind).join(','):
      [keys[0],keys[8],keys[slot],slot,keys[1],slot===1?keys[5]:''].join('-');
    if(!this.cache.has(cacheKey)){
      if(this.cache.size>120)this.cache.clear();
      this.cache.set(cacheKey,thumbnail(this.renderer,parts,stats.model,full?-1:slot));
      this.invalid=true;
    }
    return '<img src="'+this.cache.get(cacheKey)+'" alt="">';
  }

  renderChoices(){
    const s=this.state,installed=slotKeys(s.rack),slots=this.config.slots;
    const container=$('slot-list'),offset=this.listSlot===this.slot?container.scrollTop:0;
    this.listSlot=this.slot;
    $('fit-note').hidden=true;
    if(this.slot===null){
      $('slot-heading').innerHTML='<h2>Модификации</h2><span>'+(s.rack.length-1)+' / 8</span>';
      const order=[0,2,3,7,4,1,6,5];
      container.innerHTML=order.map(i=>{
        const item=this.variants.get(installed[i]);
        const picture=item?this.image(s.rack,s.rackStats,i):icon('plus');
        return `<button class="installed ${slots[i].parent>0?'sub':''}" data-rig="slot" data-key="${i}">
          <span class="sample-image">${picture}</span><span class="slot-name"><small>${slots[i].name}</small>
          <b>${item?.name||'Пусто'}</b></span>${icon('arrow')}</button>`;
      }).join('');
    }else{
      const slot=slots[this.slot];
      $('slot-heading').innerHTML=`<button class="icon" data-rig="close" aria-label="Все слоты" title="Все слоты">${icon('back')}</button><h2>${slot.name}</h2>`;
      const options=s.fittings.filter(f=>f.slot===this.slot);
      const locked=options.filter(f=>f.reason).length;
      const title=locked?`<button id="compatible" aria-pressed="${!this.all}" data-rig="all"><span>${!this.all?icon('check'):''}</span>Только совместимые</button>`:'';
      container.innerHTML=title+options.filter(f=>this.all||!f.reason).map(f=>{
        const m=this.variants.get(f.key);
        const active=(installed[this.slot]||'')===f.key,chosen=this.preview?.key===f.key;
        const picture=f.reason?icon('lock'):!m?icon('minus'):this.slot===8?
          '<i class="swatch" style="background:#'+finishes[f.key][0]+'"></i>':this.image(this.proposal(f),f.stats,this.slot);
        return `<button data-rig="choose" data-key="${f.key}" class="variant ${this.slot===0&&!f.reason?'platform':''} ${chosen?'chosen':''}" ${f.reason?'disabled':''}>
          <span class="sample-image">${picture}</span><b>${m?.name||'Снять модуль'}</b>
          ${active?icon('check'):''}<small>${f.reason||m?.hint||'Оставить слот пустым.'}</small></button>`;
      }).join('');
      if(this.preview){
        const removed=s.rack.filter(p=>p.id!==this.slot&&!this.preview.preview.includes(p.kind));
        $('fit-note').hidden=false;
        $('fit-note').textContent=removed.length?'Снимутся также · '+removed.map(p=>this.variants.get(p.kind).name).join(', '):'Примерка видна только вам.';
      }
    }
    container.scrollTop=offset;
  }

  view(){
    const s=this.state;
    if(!s||s.me.zone!==0)return;
    this.parts=this.preview?this.proposal(this.preview):s.rack;
    this.stats=this.preview?.stats||s.rackStats;
    this.keys=slotKeys(this.parts);
    this.renderChoices();
    $('rig-title').textContent=this.variants.get(this.keys[0]).name;
    $('rig-type').textContent=types[this.keys[0]]+(this.preview?' · Примерка':'');
    $('rig-plans').textContent=s.library.length||'';
    $('toggle-pins').setAttribute('aria-pressed',String(this.labels));
    $('rig-stage').querySelector('[data-rig="undo"]').disabled=!this.preview&&!this.undo;
    $('rig-save').disabled=!!this.preview;
    $('rig-stats').innerHTML=comparison(this.stats,this.preview?s.rackStats:s.me.stats);
    $('finish').innerHTML=`<div class="row"><span>Покрытие</span><strong>${this.variants.get(this.keys[8]).name}</strong></div>
      <div class="row">${Object.entries(finishes).map(([key,[paint,trim]])=>`
        <button data-rig="finish" data-key="${key}" aria-label="${this.variants.get(key).name}" title="${this.variants.get(key).name}"
          aria-pressed="${key===this.keys[8]}" style="--finish:#${paint};--trim:#${trim}"></button>`).join('')}</div>`;
    $('rig-status').innerHTML=this.preview?'Сравнение с общей сборкой':this.equipped?
      icon('check')+'В снаряжении':
      'Сравнение со своей <button data-rig="revert">Вернуть свою</button>';
    $('rig-buttons').innerHTML=this.preview?
      `<button class="primary" data-rig="apply">${icon('check')}Применить</button><button class="muted-button" data-rig="cancel">Отменить примерку</button>`:
      `${this.equipped?'':'<button class="primary" data-rig="equip">Взять сборку</button>'}
      <button class="${this.equipped?'primary':'muted-button'}" data-action="range">${icon('target')}На полигон</button>`;
    this.order=this.stats.model.shotgun?[2,3,7,5,0,6,1,4]:pinOrder;
    $('pins').innerHTML=this.order.map((i,n)=>`<button data-rig="slot" data-key="${i}" class="pin ${i===this.slot?'selected':''} ${!this.keys[i]?'empty':''}"
      style="left:${(n%4+.5)*25}%;top:${n<4?23:79}%">${this.keys[i]?'':icon('plus')}${this.config.slots[i].name}</button>`).join('');
    this.invalid=true;
    this.draw();
  }

  draw(){
    const w=this.el.clientWidth,h=this.el.clientHeight;
    if(!w||!h||!this.parts||(!this.invalid&&this.width===w&&this.height===h))return;
    this.invalid=false;this.width=w;this.height=h;
    this.renderer.resize(w,h);
    const {back,tip}=this.stats.model;
    const aim=[(back+tip)/2,-.25,0],fov=.49;
    const aspect=w/h, d=Math.max((tip-back)/(.88*aspect),3.12/.464)/(2*Math.tan(fov/2))/this.zoom;
    const c=Math.cos(this.pitch);
    const eye=[Math.sin(this.yaw)*c,Math.sin(this.pitch),Math.cos(this.yaw)*c].map((v,i)=>v*d+aim[i]);
    const vp=matrix(perspective(fov,aspect),look(eye,aim)),g=new Batch();
    rigModel(g,this.parts,this.stats.model);
    this.renderer.draw(g,vp,eye);
    const points=rigAnchors(this.parts,this.stats.model);
    this.locations=points.map(pt=>{
      const [x,y]=project(vp,pt);
      return [(x+1)*w/2,(1-y)*h/2];
    });
    $('pins').hidden=!this.labels;
    const wires=$('leaders');
    wires.innerHTML=this.labels?this.order.map((slot,i)=>{
      const x=(i%4+.5)*w/4, y=h*(i<4? .23:.79);
      const [tx,ty]=this.locations[slot];
      const color=slot===this.slot?'#e2bc78':this.keys[slot]?'#e1ebeb':'#97a5ab';
      const bend=y+(ty-y)*.36;
      return `<path d="M${x} ${y}V${bend}L${tx} ${ty}" stroke="${color}" fill="none" stroke-opacity="${slot===this.slot?1:.56}" />
        <circle cx="${tx}" cy="${ty}" r="4.3" fill="${color}" stroke="#11181d" stroke-width="2"/>`;
    }).join(''):'';
  }
}
