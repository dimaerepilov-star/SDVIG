// Original synthetic cues for the Unity campaign. No external samples.
import {mkdirSync,writeFileSync} from 'node:fs'

const folder=new URL('../../UnityYard/Assets/Sdvig/Art/Resources/Range/',import.meta.url)
mkdirSync(folder,{recursive:true})
const hz=48000,tau=Math.PI*2
const seeds=process.argv.includes('--shift-foley')?{ShiftDraw:6323,ShiftSnap:7265}:
  {First:47213,Next:3913,Next2:1051,Next3:62139,Board:707,Rustle:305,Open:614,Close:311,Settle:32154}
// Original banks for the other nine game models. The default pass keeps
// the original tracks unchanged. Use --catalog to generate only new files.
const profiles={
  shift:[1.44,.49,.46,1.23,31],victoria:[1.25,.57,.55,1.07,43],
  compact:[1.38,.38,.64,1.15,57],forsa:[1.18,.44,.72,1.28,69],
  'ks-k':[1.09,.73,.91,1.17,71],granit:[.83,1.11,1.31,.91,89],
  rubezh:[.96,1.22,1.17,1.32,97],'ks-d':[.75,1.17,1.55,.86,109],
  promyslovik:[.9,.94,1.23,.77,121]
}
const extra=process.argv.includes('--catalog')
for(const key of extra?Object.keys(profiles):[''])for(const [name,seed] of Object.entries(seeds)){
  if(extra && !(name==='First'||name.startsWith('Next')))continue
  const [pitch,tailScale,low,snap,offset]=profiles[key]??[1,1,1,1,0]
  let state=seed+offset*463
  const random=()=>((state=(Math.imul(state,1664525)+1013904223)>>>0)/2147483648-1)
  const board=name==='Board',opening=name==='First'
  const foley=!board&&!opening&&!name.startsWith('Next')
  const seconds=board?.63:foley?.42:opening?1.2:.83
  const n=Math.round(hz*seconds),dry=new Float64Array(n)
  function tint(at,decay,amplitude,lo,hi,fade=.0007){
    let bottom=0,top=0
    const a=1-Math.exp(-tau*lo/hz),b=1-Math.exp(-tau*hi/hz)
    for(let i=Math.round(at*hz);i<n;i++){
      const v=random(),t=i/hz-at
      bottom+=(v-bottom)*a;top+=(v-top)*b
      dry[i]+=(top-bottom)*amplitude*Math.exp(-t/decay)*Math.min(1,t/fade)
    }
  }
  function tone(at,time,level,pitch,drop=0){
    for(let i=Math.round(at*hz);i<n;i++){
      const t=i/hz-at
      dry[i]+=level*Math.sin(tau*(pitch*t+drop*.014*(1-Math.exp(-t/.014))))*Math.exp(-t/time)*Math.min(1,t/.0016)
    }
  }
  if(board){
    tint(0,.018,1.58,410,8050)
    tint(.021,.063,.85,140,1250)
    for(const [freq,level] of [[347,.27],[617,.16],[1051,.11],[1737,.066],[3091,.04]])
      tone(.001,93/freq,level,freq)
    tone(.068,.053,.12,178,21)
  }else if(foley){
    const tick=(time,level,root)=>{
      tint(time,.005,level*2.6,1300,10300,.0002)
      tint(time+.001,.013,level*2,180,2600,.0006)
      tone(time,.013,level*.16,root*4.61,22,.0003)
      tone(time+.001,.021,level*.32,root,83,.0005)
      tone(time+.003,.009,level*.09,root*10.42,36)
    }
    if(name==='ShiftDraw'){
      tick(0,.61,524)
      tint(.004,.045,1.31,530,6480,.016)
      tint(.021,.036,1.74,195,2200,.013)
      tone(.017,.041,.09,1110,-455)
      tick(.063,.76,349)
    }else if(name==='ShiftSnap'){
      tick(0,1.3,273)
      tick(.008,.96,581)
      tone(.003,.031,.31,173,68)
      tint(.007,.027,1.43,270,5150,.002)
      tick(.032,.42,698)
      tone(.009,.049,.048,2543,31)
    }else if(name==='Rustle'){
      tint(0,.06,1.12,180,3250,.018)
      tint(.038,.049,1.18,720,5750,.032)
      tint(.076,.029,.7,580,3280,.018)
      tint(.108,.031,.53,212,1580,.014)
      tick(.123,.28,318)
    }else if(name==='Open'){
      tick(0,1,397)
      tick(.024,.54,541)
      tint(.024,.066,.82,620,2370,.016)
      tint(.074,.027,.5,1270,5360,.019)
      tick(.093,.33,241)
      tint(.131,.054,.63,165,2140,.029)
    }else if(name==='Close'){
      tint(0,.019,.85,478,3200,.001)
      tick(.004,.64,546)
      tick(.015,1.21,192)
      tone(.015,.042,.35,121,117)
      tick(.042,.48,704)
      tick(.057,.25,526)
      tint(.054,.043,.37,170,2450,.003)
    }else{
      tint(0,.041,.88,250,5300,.012)
      tick(.019,.63,327)
      tick(.055,.92,228)
      tone(.057,.023,.16,981,-53)
      tint(.099,.065,.73,244,2424,.025)
    }
  }else{
    // Original layered game sound. Vary the transients and the room on repeated notes.
    const drift=(.97+random()*.058)*pitch
    const rate=(opening?1:.8)*tailScale
    tint(0,.0036,3.25*snap,2100,14600,.00008)
    tint(.0004,.011,2.42*snap,595,8320,.00013)
    tint(.0025,.033*rate,1.49,190,4420,.001)
    tint(.0012,.032*rate,3.91,52,1680,.0002)
    tint(.013,.054*rate,2.08,82,881,.001)
    tone(.0004,.024,.36,236*drift,427,.00022)
    tone(.0014,.036*rate,.6*low,113*drift,189,.00042)
    tone(.004,.061*rate,.43*low,69*drift,62,.0014)
    tone(.007,.084*rate,.22*low,51*drift,14,.003)
    tint(.017,.016,1.13,1650,4460,.001)
    tint(.026,.033,.79,310,7800,.0014)
    tone(.028,.009,.087,867*drift,210)
    tint(.047,.008,.64,980,8860,.00025)
    tone(.047,.009,.051,2257*drift,51)
    tint(.071,.007,.25,740,8340,.0004)
    tint(.051,.132*rate,.95,57,1340,.016)
    tint(.116,.173*rate,.27,58,740,.018)
    tint(.079,.115*rate,.126,776,4120,.02)
    if(opening){
      tint(.102,.039,.71,113,1880,.009)
      tint(.212,.154,.34,97,1140,.038)
    }
  }
  const sides=[]
  for(let s=0;s<2;s++){
    const taps=foley?[[.013+s*.003,.071],[.035-s*.004,.049]]:board?
      [[.024+s*.006,.21],[.052-s*.008,.126],[.074+s*.013,.107],[.129-s*.012,.053]]:
      [[.016+s*.004,.26],[.033-s*.002,.18],[.053+s*.007,.118],[.088-s*.008,.086],[.147+s*.011,.061],[.244-s*.014,.027]]
    const channel=new Float64Array(n)
    let tail=0,dc=0
    for(let i=0;i<n;i++){
      let echo=0
      for(const [time,level] of taps)echo+=level*(dry[i-Math.round(time*hz)]||0)
      tail+=(echo-tail)*.32
      const wet=Math.tanh((dry[i]+tail)*(board?1.13:foley?1.05:1.29))
      dc+=(wet-dc)*.0024
      channel[i]=(wet-dc)*Math.min(1,(n-1-i)/1200)
    }
    sides.push(channel)
  }
  let peak=0
  for(const row of sides)for(const sample of row)peak=Math.max(peak,Math.abs(sample))
  const size=n*4,data=Buffer.alloc(44+size)
  data.write('RIFF');data.writeUInt32LE(36+size,4);data.write('WAVEfmt ',8)
  data.writeUInt32LE(16,16);data.writeUInt16LE(1,20);data.writeUInt16LE(2,22)
  data.writeUInt32LE(hz,24);data.writeUInt32LE(hz*4,28)
  data.writeUInt16LE(4,32);data.writeUInt16LE(16,34)
  data.write('data',36);data.writeUInt32LE(size,40)
  for(let i=0;i<n;i++)for(let c=0;c<2;c++)
    data.writeInt16LE(Math.round(sides[c][i]*.8/peak*32767),44+4*i+c*2)
  writeFileSync(new URL((key?key+'-':'')+name+'.wav',folder),data)
  console.log(name,n,hz)
}
