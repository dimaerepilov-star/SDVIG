import { sampleRate, synthesize } from './foley.js';

let ctx,master,room,inField=false;
const cache=new Map();
function source(name){
  if(!cache.has(name)){
    const samples=synthesize(name);
    const buffer=ctx.createBuffer(1,samples.length,sampleRate);
    buffer.copyToChannel(samples,0);
    cache.set(name,buffer);
  }
  const node=ctx.createBufferSource();
  node.buffer=cache.get(name);
  return node;
}

const initial=Number(localStorage.getItem('sdvig.volume')??65);
export const sound={
  enabled:localStorage.getItem('sdvig.sound')!=='off',
  volume:Number.isFinite(initial)?Math.max(1,Math.min(100,initial)):65,
  unlock(){
    if(!this.enabled||typeof AudioContext==='undefined')return;
    if(!ctx){
      ctx=new AudioContext();
      master=ctx.createGain();
      master.gain.value=this.volume*.01;
      const limiter=ctx.createDynamicsCompressor();
      limiter.threshold.value=-10;limiter.knee.value=6;limiter.ratio.value=8;
      limiter.attack.value=.002;limiter.release.value=.15;
      master.connect(limiter);limiter.connect(ctx.destination);
    }
    if(ctx.state==='suspended')ctx.resume().catch(()=>{});
  },
  setVolume(value){
    this.enabled=value>0;
    if(this.enabled)this.volume=Math.min(100,Math.round(value));
    localStorage.setItem('sdvig.volume',this.volume);
    localStorage.setItem('sdvig.sound',this.enabled?'on':'off');
    this.unlock();
    if(master)master.gain.setTargetAtTime(this.enabled?this.volume*.01:0,ctx.currentTime,.008);
    this.ambience(inField);
  },
  toggle(){
    this.setVolume(this.enabled?0:this.volume);
    this.play('ok');
  },
  ambience(active){
    inField=active;
    if(active&&this.enabled&&ctx){
      if(room)return;
      room=source('room');
      room.loop=true;room.connect(master);room.start();
    }else if(room){
      room.stop();room.disconnect();room=null;
    }
  },
  play(name,level=1,pan=0){
    if(!ctx||ctx.state==='closed'||!this.enabled)return;
    const node=source(name),gain=ctx.createGain();
    gain.gain.value=name==='step'?level*Math.pow(10,-12/20):level;
    node.playbackRate.value=.965+Math.random()*.07;
    node.connect(gain);
    if(pan&&ctx.createStereoPanner){
      const stereo=ctx.createStereoPanner();
      stereo.pan.value=Math.max(-1,Math.min(1,pan));
      gain.connect(stereo);stereo.connect(master);
    }else gain.connect(master);
    node.start();
  }
};
addEventListener('pointerdown',()=>sound.unlock());
addEventListener('keydown',()=>sound.unlock());
