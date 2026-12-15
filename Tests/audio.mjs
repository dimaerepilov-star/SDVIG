// Check the exact PCM used by the game. Optional reel for quick listening, in platform order.
import { sampleRate, synthesize, footfalls } from '../Client/foley.js'
import { strict as assert } from 'node:assert'
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs'

const buffers=new Map()
for(const name of ['ks-m','ks-k','ks-d','cloth','hit','burst','step','shift','latch','edit','ui','bad','ok','room',...footfalls,'gate','rollers']){
  const samples=synthesize(name)
  assert.ok(samples.every(x=>Number.isFinite(x)&&Math.abs(x)<1),name+' clipped')
  const rms=Math.sqrt(samples.reduce((sum,x)=>sum+x*x,0)/samples.length)
  assert.ok(rms>.001 && rms<.28,name+' invalid level '+rms)
  assert.ok(Math.abs(samples[0]-samples.at(-1))<.001,name+' edge pop')
  buffers.set(name,samples)
}
const rms=a=>Math.sqrt(a.reduce((s,x)=>s+x*x,0)/a.length)
const reference=rms(buffers.get('step'))
assert.equal(footfalls.length,8)
for(const name of footfalls){
  const step=buffers.get(name)
  const pcm=readFileSync(new URL('../UnityYard/Assets/Sdvig/Art/Audio/'+name+'.wav',import.meta.url))
  assert.equal(pcm.readUInt32LE(24),sampleRate,name+' Unity rate')
  assert.equal(pcm.length,44+2*step.length,name+' Unity frames')
  assert.ok(step.every((s,i)=>pcm.readInt16LE(44+2*i)===Math.round(s*32767)),name+' stale PCM export')
  assert.ok(step.every(x=>Math.abs(x)<.145),name+' excessive peak')
  const db=20*Math.log10(rms(step)*Math.pow(10,-12/20)/reference)
  assert.ok(db<=-11.99 && db>=-14,name+' step level '+db)
  for(const other of footfalls)if(other!==name)assert.notDeepEqual(step,buffers.get(other))
}
console.log('PASS  4 surfaces, 8 variations, footstep attenuation and peak limit')
const lengths=['ks-m','ks-k','ks-d'].map(name=>buffers.get(name).length)
assert.equal(new Set(lengths).size,3)
console.log('PASS ',buffers.size,'synthesized effects and loops, finite samples, levels and boundaries')
if(process.argv.includes('--preview')){
  const mix=new Float32Array(sampleRate*7)
  const add=(name,at,gain=1)=>{
    const data=buffers.get(name)
    for(let i=0;i<data.length;i++)mix[Math.round(at*sampleRate)+i]+=data[i]*gain
  }
  add('room',0)
  add('edit',.15)
  add('ks-m',.7)
  add('ks-m',1.14)
  add('ks-k',2)
  add('ks-k',2.25)
  add('ks-k',2.5)
  add('ks-d',3.3)
  add('ks-d',4.24)
  add('hit',4.29,.82)
  add('shift',5.17)
  add('latch',5.87)
  add(footfalls[0],6.3,.76*Math.pow(10,-12/20))
  add(footfalls[1],6.69,.76*Math.pow(10,-12/20))
  const wav=Buffer.alloc(44+mix.length*2)
  wav.write('RIFF',0);wav.writeUInt32LE(wav.length-8,4);wav.write('WAVEfmt ',8)
  wav.writeUInt32LE(16,16);wav.writeUInt16LE(1,20);wav.writeUInt16LE(1,22)
  wav.writeUInt32LE(sampleRate,24);wav.writeUInt32LE(sampleRate*2,28)
  wav.writeUInt16LE(2,32);wav.writeUInt16LE(16,34);wav.write('data',36);wav.writeUInt32LE(mix.length*2,40)
  for(let i=0;i<mix.length;i++)wav.writeInt16LE(Math.round(26500*mix[i]),44+2*i)
  mkdirSync('.local/shots',{recursive:true})
  writeFileSync('.local/shots/sound-preview.wav',wav)
}
