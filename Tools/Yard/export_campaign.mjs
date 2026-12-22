// Bake the project's existing WebGL artwork once. The Windows player needs neither Node nor a browser.
import { readFileSync, writeFileSync } from 'node:fs'
import { rz } from '../../Client/math.js'
import { Batch } from '../../Client/render.js'
import { shapes } from '../../Client/shapes.js'
import { rigModel } from '../../Client/kaskad.js'
import { panels } from './style_geometry.mjs'
import { shortStyle } from './short_styles.mjs'
import { compactStyle } from './compact_styles.mjs'
import { longStyle } from './long_styles.mjs'
import { industrialStyle } from './industrial_style.mjs'
import { moduleModel } from '../../Client/device.js'
import { pickup, relay } from '../../Client/environment.js'
import { industrialProp } from '../../Client/factory.js'
import { districtProp } from '../../Client/district.js'
import { container } from '../../Client/yard.js'
import { expressCase } from '../../Client/outing.js'

const catalog=JSON.parse(readFileSync(new URL('../../.local/yard-check/campaign-art.json',import.meta.url)))
const models=new Map(catalog.combinations.map(x=>[x.id,x.model]))
const primitives=shapes(),used=new Set(),groups=[],palette=new Map()
const panel=panels(primitives)
const deps=[[0,8],[0,1,5,8],[0,2,8],[0,3,8],[0,1,4,8],[0,1,5,8],[0,1,6,8],[0,7,8]]
// Collection finishes share the original interchangeable groups. Do not
// multiply the baked combinations when a newer server exports these styles.
const originals={0:['ks-m','ks-k','ks-d'],4:['standard','slim','double'],8:['sand','coal','pine','frost']}
const choices=Array.from({length:9},(_,i)=>catalog.items.filter(v=>v.slot===i&&(!originals[i]||originals[i].includes(v.key))).map(v=>v.key))
choices[5].push('')
const keys=choices.map(a=>a[0])
const round=n=>Math.round(n*1e6)/1e6
function batch(){
  const g=new Batch()
  g.panel=panel
  return g
}
function bake(key,draw){
  const g=batch()
  draw(g)
  collect(key,g)
}
function collect(key,g){
  const batches=[]
  for(const [shape,data] of Object.entries(g.data)){
    if(data.length%20 || !primitives[shape] || !data.every(Number.isFinite))throw Error('Invalid mesh '+key+' '+shape)
    const values=[]
    for(let i=0;i<data.length;i+=20){
      if(data[i+19]>=16)continue // 3D lettering uses the original Cyrillic font in Unity.
      if(key.startsWith("3/") && [2,7].includes(data[i+19]))continue // Unity draws the reticle over the live scene.
      const rgb=data.slice(i+16,i+19).map(n=>Math.round(n*255))
      const col=rgb[0]*65536+rgb[1]*256+rgb[2]
      if(!palette.has(col))palette.set(col,palette.size)
      values.push(...data.slice(i,i+16).map(round),palette.get(col))
    }
    if(values.length){batches.push({key:shape,data:values});used.add(shape)}
  }
  if(!batches.length)throw Error('Empty model '+key)
  groups.push({key,batches})
}
for(const [slot,indexes] of deps.entries()){
  function visit(index){
    if(index<indexes.length){
      const id=indexes[index]
      const previous=keys[id]
      for(const k of choices[id]){keys[id]=k;visit(index+1)}
      keys[id]=previous
      return
    }
    if(!keys[slot])return
    const parts=keys.map((kind,id)=>({id,kind})).filter(p=>p.kind)
    const model=models.get([0,1,2,5].map(i=>keys[i]).join('/'))
    if(!model)throw Error('Catalog and model variants disagree')
    const key=slot+'/'+indexes.map(i=>keys[i]).join('/')
    bake(key,g=>rigModel(g,parts,model,true,slot))
  }
  visit(0)
}
// Closed silhouette meshes, authored for each style. Keep the moving pieces
// separate so that a view in the workshop and a carried item use identical art.
const finishes={
  sand:['948066','5a5141','c4b08c'],coal:['40494d','242a2d','7c898e'],
  pine:['626951','373e36','89937b'],frost:['99a29f','697476','c7cfcc']
}
const slide=batch(),insert=batch()
bake('shift',g=>shortStyle(g,'shift',finishes.coal,slide,insert))
collect('shift-slide',slide)
collect('4/shift',insert)
// Separate cosmetic overlays for the silhouettes with an integrated rear profile.
// The default variant is already part of each shell.
for(const [id,[x,y,w,d]] of Object.entries({
  victoria:[-.85,-.75,.39,.45],compact:[-1.6,.34,.82,.53],forsa:[-2.22,.31,1.1,.38],
  granit:[-2.61,.27,1.1,.62],rubezh:[-3.18,.25,1.32,.49],promyslovik:[-3.84,.045,1.28,.52]
})){
  bake('2/'+id+'/loop',g=>{
    const h=id==='victoria'?.16:.26
    g.at('case',x,y,0,w,h,d,'242a2d')
    for(const s of [-1,1]){
      g.at('case',x,y,s*d*.5,w*.86,h*.52,.032,'586267')
      g.at('case',x,y,s*(d*.5+.017),w*.66,h*.32,.017,'13191d')
      for(const i of [-1,1])g.at('case',x+i*w*.33,y,s*(d*.5+.018),w*.045,h*.43,.02,'bc935c')
    }
  })
}
bake('1/victoria/swift',g=>{
  g.at('case',.688,-.238,0,.662,.186,.39,'30393d')
  for(const s of [-1,1])for(let i=0;i<5;i++)
    g.at('case',.489+i*.099,-.232,s*.2,.041,.131,.021,'7c898e',0,rz(-.28))
})
const styles={compact:compactStyle,forsa:compactStyle,granit:industrialStyle,
  rubezh:longStyle,promyslovik:longStyle}
// Standard end trim when no optional decoration occupies this space.
for(const [key,x] of Object.entries({compact:2.19,forsa:2.19,granit:2.68,rubezh:3.95,promyslovik:4.6})){
  bake('trim/'+key,g=>{
    const size=key==='compact'||key==='forsa'?.23:key==='promyslovik'?.31:.27
    const turn=rz(Math.PI/2)
    for(const [offset,d,w,c] of [[.142,1,.384,'242a2d'],[.058,1.29,.089,'171b1d'],[.274,1.08,.067,'41484b'],[.333,.72,.029,'0d1112']])
      g.at('tube',x+offset,0,0,size*d,w,size*d,c,0,turn)
  })
}
for(const [coat,paint] of Object.entries(finishes)){
  bake('shell/victoria/'+coat,g=>shortStyle(g,'victoria',paint))
  for(const size of ['slim','standard','double'])bake('4/victoria/'+size+'/'+coat,g=>{
    const dy=size==='slim'?.028:size==='double'?-.142:0
    g.panel([[-1.042,-1.034],[-.547,-1.102],[-.489,-1.248+dy],[-.656,-1.275+dy],
        [-1.117,-1.161+dy]],0,.381,'354149')
    for(const s of [-1,1])g.at('case',-.839,-1.162+dy,s*.193,.334,.026,.014,paint[0],0,rz(-.2))
  })
  for(const [key,draw] of Object.entries(styles)){
    for(const fit of ['fort','swift'])bake('shell/'+key+'/'+fit+'/'+coat,g=>draw(g,key,paint,0,fit))
    const variants=['slim','standard','double']
    if(key==='compact'||key==='forsa')variants.push('drum')
    if(key==='granit')variants.push('lightkit')
    for(const v of variants)bake('4/'+key+'/'+v+'/'+coat,g=>draw(g,key,paint,4,v))
  }
}
for(const key of ['core',...catalog.modules.map(m=>m.key)]) bake(key,g=>moduleModel(g,key))
for(const kind of ['aid','parcel','material','sample']) bake(kind,g=>pickup(g,{x:0,z:0,id:0,kind,sample:kind==='sample'}))
for(const hp of [0,1])bake('target'+hp,g=>relay(g,{x:0,z:0,hp},[0,0,1]))
for(const prop of ['rack','bench','tank','screen']){
  bake(prop,g=>industrialProp(g,{x:0,z:0,prop,w:3.9,d:1.3,h:1.85}))
}
bake('rock',g=>districtProp(g,{prop:'rock',x:0,z:0,w:1.8,d:1.8,h:1.2}))
bake('marker',g=>districtProp(g,{prop:'marker',x:0,z:0}))
bake('tower',g=>districtProp(g,{prop:'tower',x:0,z:0,w:4.2,d:4.2,h:15}))
bake('container',g=>container(g,{x:0,z:0}))
bake('express',g=>expressCase(g,true))
// Cumulative, deterministic enamel chips. Geometry is shared by all viewers
// and never changes when the camera or the network frame changes.
const edges={
  shift:[.34,.014,.211],victoria:[.455,.042,.187],
  'ks-m':[-.534,-.071,.322],'ks-k':[-.496,.224,.344],'ks-d':[-.419,.094,.356],
  compact:[-.167,.072,.256],forsa:[-.552,.27,.235],granit:[-.51,.197,.297],
  rubezh:[-.472,.129,.305],promyslovik:[-.515,-.098,.29]
}
for(const [id,[x,y,z]] of Object.entries(edges)){
  const small=id==='shift'||id==='victoria'
  for(let stage=1;stage<=3;stage++)bake('wear/'+id+'/'+stage,g=>{
    for(const s of [-1,1])for(let i=0;i<stage*5;i++){
      const u=Math.sin(i*17+s)*.5,v=Math.cos(i*23+s)*.5
      g.at('case',x+u*(small?.48:1.04),y+v*(small?.081:.116),s*z,
        (.049+.052*(v+.5))*(small?.6:1),.012+(i%3)*.008,.015,
        ['c3b9a2','60554a','a49682','252a2c'][i%4],0,rz(-.28+.47*u))
    }
  })
}
if(palette.size>1024||new Set(groups.map(g=>g.key)).size!==groups.length)throw Error('Art catalog overflow or duplicate')
const library={groups,palette:[...palette.keys()],deps:deps.map(indices=>({indices})),
  shapes:[...used].map(key=>({key,data:Array.from(primitives[key],round)}))}
const out=JSON.stringify(library)
writeFileSync(new URL('../../UnityYard/Assets/Sdvig/Art/Campaign.bytes',import.meta.url),out)
console.log(groups.length,'groups',used.size,'shapes',palette.size,'colors',out.length,'bytes')
