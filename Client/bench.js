import { Batch } from './render.js';
import { packModel, moduleModel, position, connections } from './device.js';
import { clamp, matrix, look, perspective, project, rad } from './math.js';

const same=(a,b)=>a.length===b.length && a.every((p,i)=>Object.keys(p).every(k=>p[k]===b[i][k]));
const normalize=angle=>((angle+540)%360)-180;
const copy=items=>items.map(p=>({...p}));
const round=x=>Math.round(x*100)/100;

export function problem(parts,limits) {
  if(parts.length>limits.limit)return 'Рюкзак заполнен.';
  if(parts.some(p=>Math.abs(p.x)>3.5||Math.abs(p.y)>2||Math.abs(p.z)>1.5))return 'Предмет за пределами стола.';
  for(const {d} of connections(parts)) {
    if(d<limits.clearance)return 'Предметы слишком близко.';
    if(d>limits.reach)return 'Стропа не дотянется.';
  }
  return '';
}

export function addPart(parts,kind,selected,limits){
  if(parts.length>=limits.limit)return;
  const bases=parts.slice().sort((a,b)=>Number(b.id===selected)-Number(a.id===selected)||b.x-a.x);
  const next={id:Math.max(...parts.map(p=>p.id))+1,kind,x:0,y:0,z:0,angle:0,tilt:0,turn:0};
  for(const r of [1.32,1.08,.87]) for(const base of bases) {
    for(const angle of [0,-50,50,90,-90,135,-135,180]) {
      next.x=round(base.x+Math.cos(angle*rad)*r);
      next.y=round(base.y+Math.sin(angle*rad)*r);
      next.z=base.z;
      const proposal=[...parts,next];
      if(!problem(proposal,limits))return proposal;
    }
  }
}

export function thumbnails(renderer,catalogue) {
  const images={};
  renderer.resize(168,128,1);
  const eye=[1.6,1.1,3.55], vp=matrix(perspective(.495,168/128),look(eye,[0,0,0]));
  for(const m of catalogue) {
    const g=new Batch();
    moduleModel(g,m.key);
    renderer.draw(g,vp,eye,3,'20221f');
    images[m.key]=renderer.canvas.toDataURL('image/png');
  }
  return images;
}

export class Bench {
  constructor(renderer,container,send,notice,onChange) {
    this.renderer=renderer;
    this.el=container;
    this.send=send;
    this.notice=notice;
    this.onChange=onChange;
    this.canvas=renderer.canvas;
    this.marker=container.querySelector('#marker');
    this.label=container.querySelector('#part-label');
    this.selected=null;
    this.axis='angle';
    this.wires=false;
    this.previewTime=0;
    this.peers=new Map();
    this.parts=[];
    this.center=[0,0,0];
    this.resetView();
    this.el.addEventListener('pointerdown',e=>this.down(e));
    this.el.addEventListener('pointermove',e=>this.move(e));
    this.el.addEventListener('pointerup',e=>this.up(e));
    this.el.addEventListener('pointercancel',()=>this.cancel());
    this.el.addEventListener('contextmenu',e=>e.preventDefault());
    document.getElementById('modules').addEventListener('dragstart',e=>{
      const el=e.target.closest('.mod');
      if(!el||el.disabled||el.classList.contains('locked')||this.expected||this.drag){e.preventDefault();return;}
      const next=addPart(this.parts,el.dataset.key,this.selected,this.config);
      if(!next){e.preventDefault();return;}
      e.dataTransfer.effectAllowed='copy';
      e.dataTransfer.setData('text/plain',el.dataset.key);
      e.dataTransfer.setDragImage(el.querySelector('img'),24,21);
      this.drag={catalog:true,part:next.at(-1),was:this.parts,moved:true};
    });
    document.getElementById('modules').addEventListener('dragend',()=>{
      if(this.drag?.catalog)this.cancel();
    });
    this.el.addEventListener('dragover',e=>{
      if(!this.drag?.catalog)return;
      e.preventDefault();
      const [x,y]=this.mouse(e),d=this.drag;
      this.parts=[...d.was,d.part];
      this.place(d.part,this.center,x-this.width/2,y-this.height/2,this.dist/this.focal);
      this.hover=d.part.id;
      this.preview(d.part);
      e.dataTransfer.dropEffect='copy';
      this.invalid=true;
    });
    this.el.addEventListener('drop',e=>{
      if(!this.drag?.catalog)return;
      e.preventDefault();
      const after=this.parts,{part,was,problem}=this.drag;
      this.parts=was;
      this.drag=null;
      this.hover=null;
      this.commit(after);
      if(!problem)this.selected=part.id;
      this.invalid=true;
    });
    this.el.addEventListener('wheel',e=>{
      if(e.target.closest('button'))return;
      e.preventDefault();
      if(e.shiftKey && this.selected) this.adjust('depth',Math.sign(-e.deltaY)*.15);
      else this.zoom=clamp(this.zoom*Math.exp(-e.deltaY*.001),.64,1.85);
      this.invalid=true;
    },{passive:false});
  }

  resetView() {
    this.yaw=.34;
    this.tilt=.245;
    this.zoom=1;
    this.invalid=true;
  }

  sync(state,config) {
    this.config=config;
    this.shared=state.team.some(p=>p.id!==state.me.id&&p.zone===0);
    if(state.revision!==this.rev) {
      if(this.drag?.part) this.notice('Сборка изменилась у напарника. Переместите предмет ещё раз.');
      this.drag=null;
      this.clearPeers();
      if(!this.expected||!same(this.expected,state.bench))this.undo=null;
      this.parts=copy(state.bench);
      this.rev=state.revision;
      this.invalid=true;
    } else if(this.expected) this.parts=copy(state.bench);
    this.expected=null;
    if(!this.current())this.selected=null;
    this.isEquipped=same(state.bench,state.me.pack);
  }

  current(){return this.parts.find(p=>p.id===this.selected);}
  select(id){
    this.selected=id;
    this.invalid=true;
    this.onChange();
  }

  commit(next,rev=this.rev){
    if(this.expected || rev!==this.rev)return;
    const message=problem(next,this.config);
    if(message){this.notice(message,'bad');return;}
    if(same(next,this.parts))return;
    if(this.send('edit',{parts:next,rev})){
      this.undo=copy(this.parts);
      this.expected=next;
      this.invalid=true;
    }
  }

  adjust(action,n=0){
    if(action==='axis'){
      this.axis={angle:'turn',turn:'tilt',tilt:'angle'}[this.axis];
      this.onChange();
      return;
    }
    if(action==='undo' && this.undo){this.commit(this.undo);return;}
    const p=this.current();
    if(!p||!p.id)return;
    if(action==='remove'){
      this.commit(this.parts.filter(item=>item!==p));
      return;
    }
    const next={...p};
    if(action==='rotate') next[this.axis]=normalize(p[this.axis]+n);
    if(action==='depth') next.z=round(clamp(p.z+n,-1.5,1.5));
    this.commit(this.parts.map(item=>item===p?next:item));
  }

  add(kind){
    if(this.expected)return;
    const next=addPart(this.parts,kind,this.selected,this.config);
    if(!next){this.notice('Нет места. Снимите или передвиньте предмет.','bad');return;}
    this.commit(next);
    this.selected=next.at(-1).id;
  }

  screen(point){
    const [x,y,z]=project(this.vp,point);
    return [(x+1)*this.width/2,(1-y)*this.height/2,z];
  }
  mouse(e){
    const rect=this.el.getBoundingClientRect();
    return [e.clientX-rect.left,e.clientY-rect.top];
  }
  pick(x,y){
    let best=Infinity,hit=null;
    for(const p of this.parts){
      const [px,py,d]=this.screen(position(p));
      const size=this.focal/d;
      const score=Math.hypot(px-x,py-y)/size;
      if(score<(p.id===0 ? .73 : .62)&&score+d*.035<best){
        best=score+d*.035;
        hit=p;
      }
    }
    return hit;
  }
  down(e){
    if(!this.vp||e.target.closest('button, .controls')||this.drag||e.button>2||this.expected)return;
    const [x,y]=this.mouse(e), hit=e.button===0?this.pick(x,y):null;
    const part=hit?.id?hit:null;
    this.drag={x,y,yaw:this.yaw,tilt:this.tilt,part,hit,was:copy(this.parts),moved:false,pointer:e.pointerId};
    if(part)this.select(part.id);
    this.el.setPointerCapture(e.pointerId);
  }
  move(e){
    if(!this.vp)return;
    const [x,y]=this.mouse(e), d=this.drag;
    if(!d){
      const hit=this.pick(x,y);
      this.hover=hit?.id??null;
      this.el.style.cursor=hit?.id?'move':'grab';
      this.indicator();
      return;
    }
    if(d.catalog||d.pointer!==e.pointerId)return;
    const dx=x-d.x,dy=y-d.y;
    if(!d.moved&&Math.hypot(dx,dy)<4)return;
    d.moved=true;
    if(!d.part){
      this.yaw=d.yaw-dx*.009;
      this.tilt=clamp(d.tilt+dy*.008,-1.36,1.36);
      this.el.style.cursor='grabbing';
    }else{
      const p=d.was.find(p=>p.id===d.part.id);
      this.place(d.part,position(p),dx,dy,this.screen(position(p))[2]/this.focal);
      this.preview(d.part);
    }
    this.invalid=true;
  }
  // Drag in the camera-facing plane, including depth when the rig is side-on.
  place(part,[x,y,z],dx,dy,k){
    part.x=round(clamp(x+k*(dx*Math.cos(this.yaw)+dy*Math.sin(this.tilt)*Math.sin(this.yaw)),-3.5,3.5));
    part.y=round(clamp(y-k*dy*Math.cos(this.tilt),-2,2));
    part.z=round(clamp(z+k*(-dx*Math.sin(this.yaw)+dy*Math.sin(this.tilt)*Math.cos(this.yaw)),-1.5,1.5));
    this.drag.problem=problem(this.parts,this.config);
  }
  preview(pointer){
    if(!this.shared||performance.now()-this.previewTime<75)return;
    this.previewTime=performance.now();
    this.send('preview',{pointer,rev:this.rev});
  }
  observe(name,part,id){
    if(!this.vp||!name)return;
    let item=this.peers.get(id);
    if(!item){
      item={element:document.createElement('span')};
      document.getElementById('peers').append(item.element);
      this.peers.set(id,item);
    }
    const [x,y]=this.screen(position(part));
    item.element.style.left=x+'px';
    item.element.style.top=y+'px';
    item.element.textContent=name+' · '+this.config.modules.find(m=>m.key===part.kind).name;
    clearTimeout(item.timer);
    item.timer=setTimeout(()=>{item.element.remove();this.peers.delete(id);},900);
  }
  clearPeers(){
    for(const item of this.peers.values()){clearTimeout(item.timer);item.element.remove();}
    this.peers.clear();
  }
  up(e){
    const d=this.drag;
    if(!d||d.pointer!==e.pointerId)return;
    this.drag=null;
    if(d.moved && d.part){
      const after=this.parts;
      this.parts=d.was;
      this.commit(after);
    }else if(!d.moved)this.select(d.hit?.id??null);
    this.invalid=true;
  }
  cancel(){
    if(this.drag)this.parts=this.drag.was;
    this.drag=null;
    this.hover=null;
    this.invalid=true;
  }
  indicator(){
    const current=this.current(), p=this.parts.find(p=>p.id===this.hover)??current;
    this.marker.hidden=!p || !!(this.drag&&!this.drag.part);
    if(this.marker.hidden)return;
    const [x,y,d]=this.screen(position(p));
    const s=clamp(1.3*this.focal/d,60,Math.min(this.width,this.height)*.48);
    this.marker.style.cssText='left:'+x+'px;top:'+y+'px;width:'+s+'px;height:'+s+'px';
    this.marker.classList.toggle('invalid',!!this.drag?.problem);
    this.label.textContent=this.drag?.problem||this.config.modules.find(m=>m.key===p.kind)?.name||'Рюкзак';
  }

  drawWires(){
    const overlay=this.el.querySelector('#wires');
    overlay.hidden=!this.wires&&!this.drag?.part;
    if(overlay.hidden){overlay.replaceChildren();return;}
    const line=(a,b,color,width)=>{
      const [x,y]=this.screen(position(a)),[u,v]=this.screen(position(b));
      return '<line x1="'+x+'" y1="'+y+'" x2="'+u+'" y2="'+v+'" stroke="'+color+'" stroke-width="'+width+'"/>';
    };
    const {reach,clearance,pairs,pairDistance}=this.config;
    let markup=connections(this.parts).map(({a,b,d})=>line(a,b,d>reach||d<clearance?'#ff785f':'#e2edf0',2)).join('');
    for(const rule of pairs){
      let pair=null,best=Infinity;
      for(const a of this.parts.filter(p=>p.kind===rule.first))for(const b of this.parts.filter(p=>p.kind===rule.second)){
        const dist=Math.hypot(a.x-b.x,a.y-b.y,a.z-b.z);
        if(dist<best){best=dist;pair=[a,b];}
      }
      if(pair&&best<=pairDistance&&best>=clearance)markup+=line(...pair,'#e2bc78',5);
    }
    for(const p of this.parts){
      const [x,y]=this.screen(position(p));
      const color=p.id===this.selected?'#e2bc78':'#fff';
      markup+='<circle cx="'+x+'" cy="'+y+'" r="7" stroke-width="3" stroke="'+color+'" fill="#131b1c"/>';
    }
    overlay.innerHTML=markup;
  }

  draw(){
    const w=this.el.clientWidth,h=this.el.clientHeight;
    if(!w||!h||!this.parts.length||(!this.invalid&&w===this.width&&h===this.height))return;
    this.width=w;this.height=h;
    this.renderer.resize(w,h);
    const fov=.61;
    this.focal=h/(2*Math.tan(fov/2));
    if(!this.drag?.part){
      const min=[0,1,2].map(i=>Math.min(...this.parts.map(p=>position(p)[i])));
      const max=[0,1,2].map(i=>Math.max(...this.parts.map(p=>position(p)[i])));
      this.center=min.map((v,i)=>(v+max[i])/2);
      this.dist=this.focal*Math.max((max[0]-min[0]+1.65)/(w*.79),(max[1]-min[1]+1.55)/(h*.67),.0037)/this.zoom;
    }
    const {dist,yaw,tilt,center}=this;
    const eye=[Math.sin(yaw)*Math.cos(tilt),Math.sin(tilt),Math.cos(yaw)*Math.cos(tilt)].map((v,i)=>center[i]+dist*v);
    this.vp=matrix(perspective(fov,w/h),look(eye,center));
    const batch=new Batch();
    packModel(batch,this.parts,!!this.drag?.problem);
    this.renderer.draw(batch,this.vp,eye);
    this.drawWires();
    this.indicator();
    this.invalid=false;
  }
}
