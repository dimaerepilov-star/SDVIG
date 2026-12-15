import { $ } from './icons.js';
import { controls, place, task } from './views.js';
import { Batch } from './render.js';
import { lighting, movingScene, shotFlash } from './environment.js';
import { buildScene } from './site.js';
import { shutterPanel } from './factory.js';
import { visibleRooms, bit } from './visibility.js';
import { levelOf } from './levels.js';
import { drawHud } from './hud.js';
import { Bag } from './bag.js';
import { sound } from './audio.js';
import { Yard17, buildYard17 } from './yard17.js';
import { rigPose, rigModel, supportHand, tipAt, worldFov } from './kaskad.js';
import { clamp, matrix, PI, perspective, look, translate, ry, rx, mix } from './math.js';

export class Field {
  constructor(renderer,send,notice,openDesk){
    this.openDesk=openDesk;
    this.renderer=renderer;this.send=send;this.notice=notice;
    this.bag=new Bag(this);
    this.el=$('field');this.keys=new Set();
    this.canvas=renderer.canvas;
    this.playing=false;
    $('keys').innerHTML=controls;
    document.addEventListener('pointerlockchange',()=>{
      if(document.pointerLockElement===this.canvas)this.free=false;
      else if(this.playing&&!this.free)this.pause();
    });
    document.addEventListener('pointerlockerror',()=>{this.free=true;});
    addEventListener('keydown',e=>this.key(e,true));
    addEventListener('keyup',e=>this.key(e,false));
    addEventListener('blur',()=>this.pause());
    addEventListener('mousemove',e=>{
      if(!this.playing||this.free&&!(e.buttons&1))return;
      this.yaw+=e.movementX*.00235;
      this.pitch=clamp(this.pitch-e.movementY*.00235,-1.32,1.32);
    });
    this.canvas.addEventListener('mousedown',e=>{
      if(this.playing&&!this.yard&&!this.mapOpen&&e.button===0){this.fire=true;this.input();}
    });
    addEventListener('mouseup',e=>{
      if(this.playing&&!this.yard&&e.button===0){this.fire=false;this.input();}
    });
  }

  setYard(enabled){
    if(enabled===Boolean(this.yard))return;
    this.yard=enabled?new Yard17(this.send,this.notice,this.openDesk):null;
    $('hud').hidden=enabled;
    $('yard17').hidden=true;
    $('escape').hidden=enabled;
    $('keys').innerHTML=enabled?Yard17.controls:controls;
  }

  sync(state){this.state=state;}
  enter(scene){
    $('notices').replaceChildren();
    this.scene=scene;this.frame=null;this.last=null;this.mapOpen=false;
    this.lifts=new Map();
    this.el.prepend(this.canvas);
    if(this.yard){
      scene={bays:[],...scene};
      this.scene=scene;
      this.yard.enter(scene);
      this.renderer.uploadScene(buildYard17(scene),scene,lighting(scene));
    }else this.renderer.uploadScene(buildScene(scene),scene,lighting(scene));
    this.yaw=this.yard?(scene.yaw??0):scene.yaw;
    this.pitch=this.yard?(scene.pitch??0):scene.pitch;
    this.kick=this.hit=this.hurt=this.lastInput=this.walk=this.foot=0;
    this.flashes=new Map();this.sparks=[];this.marks=[];
    this.pause(true);
  }
  leave(){
    if(!this.scene)return;
    this.bag.close(false);
    this.pause();
    this.scene=null;this.current=null;this.frame=null;
    this.yard?.leave();
    $('stage').prepend(this.canvas);
    $('pause').hidden=true;
  }
  pause(force=false){
    if(!this.scene||(!this.playing&&!force))return;
    this.playing=false;
    sound.ambience(false);
    this.keys.clear();this.fire=false;
    this.mapOpen=false;
    if(document.pointerLockElement===this.canvas)document.exitPointerLock();
    if(!force)this.input();
    $('pause').hidden=false;
    if(this.yard){
      $('where').textContent='Сдвиг. Двор 17';
      $('objective').textContent=this.state?.order?'Настройте три линии у КПП и запустите их на месте. Весь заказ можно выполнить и одному.':'Осмотрите три точки в любом порядке. Смена отмечает их вместе.';
      $('pause').querySelector('.primary').textContent=force?'Войти во двор':'Продолжить';
      return;
    }
    $('where').textContent=this.scene.goal==='sorting'?'Сортировочная':place(this.scene.id);
    $('objective').textContent=this.scene.id<0?'Пять мишеней. Точки показывают попадания последнего выстрела. Пустой магазин меняется автоматически.':task(this.scene)+' Пока меню открыто, смена продолжает работать.';
    $('escape').textContent=this.scene.id>0?'На базу без добычи':'Вернуться на базу';
    $('pause').querySelector('.primary').textContent=force?'Начать':'Продолжить';
  }
  async play(){
    if(!this.scene)return;
    $('pause').hidden=true;
    this.playing=true;
    sound.unlock();
    sound.ambience(true);
    this.free=true;
    try{await this.canvas.requestPointerLock();}
    catch{this.free=true;}
  }
  key(e,down){
    if(this.bag.el.open){
      if(e.code==='Tab'||e.code==='Escape'||e.code==='KeyH'){
        e.preventDefault();
        if(down&&!e.repeat){
          if(e.code==='KeyH')this.bag.heal();
          else this.bag.close();
        }
      }
      return;
    }
    if(!this.playing)return;
    if(this.yard?.key(e,down,this.current,this.frame))return;
    if(!this.yard&&this.scene.id>0&&this.frame){
      if(e.code==='Tab'){
        e.preventDefault();
        if(down&&!e.repeat)this.bag.show();
        return;
      }
      if(down&&!e.repeat&&(e.code==='KeyH'||e.code==='KeyX')){
        this.send(e.code==='KeyH'?'heal':'cancel',{id:this.scene.id});
        return;
      }
    }
    if(e.code==='Escape'&&down){this.pause();return;}
    if(!this.yard&&e.code==='KeyQ'&&down&&!e.repeat&&this.mapOpen&&this.scene.district){
      const selected=this.mapLevel??(this.current?levelOf(this.current,this.scene):0);
      this.mapLevel=selected===2?-1:selected+1;
      sound.play('cloth');return;
    }
    if(!this.yard&&e.code==='KeyM'&&down&&!e.repeat&&this.scene.id>0){
      this.mapOpen=!this.mapOpen;
      this.mapLevel=null;
      this.fire=false;this.input();
      sound.play('cloth',.42);
      return;
    }
    if(!this.yard&&e.code==='KeyF'&&down&&!e.repeat&&this.scene.id>0&&this.frame){
      if(this.current.down||this.current.action)return;
      const prompt=this.current.prompt;
      // A ground item must never prevent access to the console underneath it.
      const useControl=e.shiftKey&&(this.current.nearGate||this.current.nearLine);
      if(prompt&&!useControl){
        this.mapOpen=false;
        this.send('interact',{id:this.scene.id,text:prompt.verb,tile:prompt.id});
        return;
      }
      const line=this.frame?.lines.find(l=>l.id===this.current.nearLine);
      const gate=this.current.nearGate;
      if(gate&&(!line||line.running))this.send('openGate',{id:this.scene.id,gate});
      else if(!line)this.notice(this.scene.goal==='sorting'?'Подойдите к линии или к воротам.':'Подойдите к служебным воротам.');
      else if(line.running)this.notice('Эта линия уже работает.');
      else if(line.ready){this.mapOpen=false;this.send('startLine',{id:this.scene.id,line:line.id});}
      else this.openDesk(this.scene.id,line.id);
      return;
    }
    if(!this.yard&&e.code==='KeyR'&&down&&!e.repeat){this.send('reload',{id:this.scene.id});return;}
    if(!this.yard&&e.code==='KeyE'&&down&&!e.repeat&&this.scene.id>0){this.mapOpen=false;this.send('extract',{id:this.scene.id});return;}
    if(!['KeyW','KeyS','KeyA','KeyD','ShiftLeft','ShiftRight','Space','ArrowUp','ArrowDown','ArrowLeft','ArrowRight'].includes(e.code))return;
    e.preventDefault();
    if(e.repeat)return;
    if(down)this.keys.add(e.code);else this.keys.delete(e.code);
    this.input();
  }
  input(){
    const k=c=>+this.keys.has(c);
    const input={
      forward:k('KeyW')-k('KeyS'),right:k('KeyD')-k('KeyA'),run:!!(k('ShiftLeft')||k('ShiftRight')),
      yaw:this.yaw,pitch:this.pitch,zone:this.scene.id
    };
    if(!this.yard)input.fire=!this.mapOpen&&(this.fire||!!k('Space'));
    this.send('input',{input});
    this.lastInput=performance.now();
  }
  update(frame){
    if(!this.scene||this.scene.id!==frame.id)return;
    const self=frame.players.find(p=>p.id===this.state?.me.id);
    if(!self)return;
    if(this.yard){
      this.previous=this.frame?this.current:self;
      this.current=self;
      this.received=performance.now();
      this.yard.update(frame,this.state,this.playing);
      this.frame=frame;
      return;
    }
    const impact=this.frame&&this.current&&(this.current.shield>self.shield+.1||this.current.health>self.health);
    if(this.bag.el.open){
      if(impact||self.down)this.bag.close();
      else this.bag.update(self);
    }
    if(impact){
      this.hurt=1;if(this.playing)sound.play('bad');
    }
    this.previous=this.frame?this.current:self;
    this.current=self;
    this.received=performance.now();
    for(const id of frame.openGates)if(!this.lifts.has(id)){
      this.lifts.set(id,this.frame?frame.time:-10);
      this.scene.blocks=this.scene.blocks.filter(b=>b.gate!==id);
      if(this.playing){
        const gate=this.scene.passages.find(d=>d.id===id);
        if(gate)sound.play('gate',Math.min(1,3/Math.max(1,Math.hypot(gate.x-self.x,gate.z-self.z))));
      }
    }
    if(this.playing){
      for(const line of frame.lines){
        const prev=this.frame?.lines.find(l=>l.id===line.id);
        if(!prev||!line.running)continue;
        const dx=line.x-self.x,dz=line.z-self.z,d=Math.hypot(dx,dz);
        if(d>9)continue;
        const pan=(dx*Math.cos(self.yaw)+dz*Math.sin(self.yaw))/Math.max(1,d);
        const cycle=time=>Math.floor((time*.73+line.id*.4)/2);
        if(!prev.running)sound.play('latch',.85,pan);
        if(!prev.running||cycle(frame.time)!==cycle(this.frame.time))sound.play('rollers',.67/(1+.075*d*d),pan);
      }
      if(self.action&&!this.previous.action)sound.play('cloth',.55);
      if(!self.action&&this.previous.action&&self.bagRevision!==this.previous.bagRevision)sound.play('latch',.6);
      if(self.down&&!this.previous.down)this.mapOpen=false;
      if(self.reload>0&&!this.previous.reload)sound.play('shift');
      if(!self.reload&&this.previous.reload)sound.play('latch');
      const step=Math.hypot(self.x-this.previous.x,self.z-this.previous.z);
      this.walk+=step;
      if(this.walk>1.49){
        this.walk%=1.49;
        this.foot^=1;
        sound.play('step',this.keys.has('ShiftLeft')||this.keys.has('ShiftRight')?1.12:.8,this.foot? .14:-.14);
      }
    }
    if(this.frame)for(const t of frame.targets){
      const previous=this.frame.targets.find(old=>old.id===t.id);
      if(previous?.rival&&t.rival&&this.scene.rivals){
        const shot=t.rival.shots>previous.rival.shots;
        const loading=t.rival.reload>0&&!previous.rival.reload;
        const done=!t.rival.reload&&previous.rival.reload;
        if(shot)this.flashes.set('r'+t.id,{until:this.received+85,fresh:true});
        if(this.playing&&(shot||loading||done)){
          const dx=t.x-self.x,dz=t.z-self.z,d=Math.max(1,Math.hypot(dx,dz));
          const pan=(dx*Math.cos(self.yaw)+dz*Math.sin(self.yaw))/d;
          if(shot)sound.play(this.scene.rivals.gear[0].kind,.61/(1+.115*d),pan);
          if(loading||done)sound.play(done?'latch':'shift',.41/(1+.14*d),pan);
        }
      }
      if(!previous||previous.hp<=t.hp)continue;
      const broken=t.hp<=0;
      this.sparks.push({x:t.x,y:t.y,z:t.z,born:this.received,broken,
        color:t.kind==='drone'?'#bd7d4d':'#d6c6a0'});
      if(broken&&this.playing)sound.play('burst',.7);
    }
    this.frame=frame;
    const heard=new Set();
    for(const b of frame.beams){
      if(heard.has(b.owner))continue;
      heard.add(b.owner);
      const aimDepth=frame.players.find(p=>p.id===b.owner)?.aimDepth;
      this.flashes.set(b.owner,{aimDepth,until:this.received+65,fresh:true});
      const local=b.owner===self.id;
      const member=local?this.state.me:this.state.team.find(p=>p.id===b.owner);
      const cue=member?.gear[0]?.kind??'ks-m';
      if(local){
        this.kick=1;
        if(this.playing)sound.play(cue);
        const volley=frame.beams.filter(ray=>ray.owner===self.id);
        if(volley.some(ray=>ray.hit)){this.hit=1;if(this.playing)sound.play('hit',.78);}
        if(this.scene.id<0)this.marks=volley.map(ray=>({...ray,until:this.received+1850}));
      }else if(this.playing){
        const dx=b.x-self.x,dz=b.z-self.z,d=Math.max(1,Math.hypot(dx,dz));
        sound.play(cue,.49/(1+.095*d),(dx*Math.cos(self.yaw)+dz*Math.sin(self.yaw))/d);
      }
    }
  }
  draw(now){
    if(!this.frame||!this.scene)return;
    if(!this.playing&&this.last&&now-this.last<180&&this.drawnWidth===innerWidth&&this.drawnHeight===innerHeight)return;
    this.drawnWidth=innerWidth;this.drawnHeight=innerHeight;
    const dt=clamp((now-(this.last??now))/1000,0,.1);
    this.last=now;
    const k=c=>+this.keys.has(c);
    if(this.playing){
      this.yaw+=dt*1.72*(k('ArrowRight')-k('ArrowLeft'));
      this.pitch=clamp(this.pitch+dt*1.23*(k('ArrowUp')-k('ArrowDown')),-1.32,1.32);
      if(now-this.lastInput>=30)this.input();
    }
    if(this.yard){
      const {vp,eye,me,t}=this.camera(now);
      const dynamic=new Batch();
      this.yard.draw(dynamic,this.frame,eye,me,t,vp);
      this.renderer.draw(dynamic,vp,eye,1,'758084');
      return;
    }
    this.hit=Math.max(0,this.hit-6*dt);
    this.hurt=Math.max(0,this.hurt-2*dt);
    for(const [id,flash] of this.flashes){
      if(!flash.fresh&&flash.until<=now)this.flashes.delete(id);
      flash.fresh=false;
    }
    this.marks=this.marks.filter(b=>b.until>now);
    this.sparks=this.sparks.filter(b=>now-b.born<460);

    const {vp,eye,me,aspect}=this.camera(now);
    const gear=this.state.me.gear,model=this.state.me.stats.model;
    const hand=new Batch();
    const flash=this.flashes.get(me.id);
    // Show the exact firing pose for the flash before playing recoil or a reload.
    const kick=flash?0:this.kick;
    if(!flash)this.kick=Math.max(0,this.kick-9*dt);
    const bob=!flash&&me.moving?Math.sin(now*.012)*.009:0;
    const loading=!flash&&me.reload>0?Math.sin(PI*clamp(me.reload/this.state.me.reloadTime,0,1)):0;
    const pose=matrix(translate(-loading*.055,bob-loading*.153,.038*kick),
      rx(.045*kick-.24*loading),ry(.189*loading),rigPose(model,flash?.aimDepth??me.aimDepth));
    hand.group(pose,()=>{
      rigModel(hand,gear,model,false);
      supportHand(hand,gear,model);
    });
    if(flash)shotFlash(hand,tipAt(pose,model),this.frame.time);
    const dynamic=new Batch();
    const visible=visibleRooms(this.scene,eye,this.frame.openGates);
    this.renderer.showRooms(visible);
    for(const d of this.scene.passages)if(d.release&&(visible&(bit(d.a)|bit(d.b)))){
      const opened=this.lifts.get(d.id);
      shutterPanel(dynamic,d,opened===undefined?0:Math.min(1,(this.frame.time-opened)*1.6));
    }
    movingScene(dynamic,this.frame,eye,me,this.state.team,this.flashes,visible,this.scene);
    this.renderer.draw(dynamic,vp,eye,1,this.scene.theme==='amber'?'8f7e68':this.scene.id<0?'777870':'758084');
    if(!me.down&&!me.action)this.renderer.draw(hand,perspective(worldFov,aspect),[0,0,0],2);
    drawHud($('hud'),this.scene,this.frame,this.state,me,vp,this);
  }

  camera(now){
    const w=innerWidth,h=innerHeight,aspect=w/h,t=clamp((now-this.received)/33,0,1);
    const me={...this.current,yaw:this.yaw,pitch:this.pitch};
    for(const axis of ['x','y','z'])me[axis]=mix(this.previous[axis]??0,this.current[axis]??0,t);
    const eye=[me.x,(me.down?.86:1.55)+me.y,me.z],dir=[Math.sin(this.yaw)*Math.cos(this.pitch),Math.sin(this.pitch),-Math.cos(this.yaw)*Math.cos(this.pitch)];
    this.renderer.resize(w,h,Math.min(devicePixelRatio,1.3));
    return {vp:matrix(perspective(worldFov,aspect,.04,215),look(eye,eye.map((v,i)=>v+dir[i]))),eye,me,t,aspect};
  }
}
