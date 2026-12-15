import {strict as assert} from 'node:assert'
import {existsSync,readFileSync} from 'node:fs'
import {join} from 'node:path'
import {setTimeout as delay} from 'node:timers/promises'

// The previous release writes its own world in the test's disposable folder.
// Every tab has a fresh browser context. No user worlds or browser profiles are needed.
export async function checkYard({tab,until,work,restart}){
  const world=join(work,'test.json'),backup=world+'.yard05.bak'
  const a=await tab(1280,720),m=a.meter
  const tap=async(view,key)=>{await view.key(key,true);await view.key(key,false)}
  await until(()=>m.self && m.frame.yard?.points.length===3,'0.5 client')
  assert.ok(!m.order && !m.scene.blocks.some(b=>b.prop==='conveyor'))
  await a.click('[data-action="play"]')
  await tap(a,'KeyJ')
  await tap(a,'KeyN')
  await until(()=>!m.self.jacket&&m.self.foreman,'outfit before upgrading')
  const id=m.id,who=m.me.name,x=m.self.x,z=m.self.z,seed=m.scene.seed,supply=m.frame.yard.supply
  await delay(1520)
  assert.ok(existsSync(world)&&!existsSync(backup))
  const previousMap=m.scene,previousFrame=m.frame,other=m.logins
  await restart()
  await until(()=>m.logins>other && m.scene!==previousMap && m.frame!==previousFrame &&
    m.order?.number===1 && m.self.id===id && m.me.joinedOrder===1,'upgrade on restart',20000)
  assert.ok(existsSync(backup))
  const original=readFileSync(backup)
  assert.equal(m.scene.seed,seed)
  assert.equal(m.me.name,who)
  assert.ok(!m.self.jacket&&m.self.foreman&&Math.hypot(m.self.x-x,m.self.z-z)<.02)
  assert.equal(m.frame.yard.supply.lamps,supply.lamps)
  assert.equal(m.frame.yard.supply.bolts,supply.bolts)
  assert.equal(m.scene.blocks.filter(b=>b.prop==='conveyor').length,3)
  assert.ok(m.scene.blocks.some(b=>b.prop==='dispatch'))
  console.log('PASS 0.5 to 0.6 in',seed,'restored same visitor, outfit, supplies, location and order')
  const count=m.logins
  await a.run('Page.reload',{ignoreCache:true})
  await until(()=>m.logins>count && m.self.id===id && m.order,'reload 0.6 front end')
  await a.wait('!document.querySelector("#pause").hidden')
  const crew=[a]
  for(let i=1;i<4;i++){
    const player=await tab(1040,680)
    await until(()=>player.meter.self?.station===0,'checkpoint pad '+(i+1))
    crew.push(player)
  }
  await until(()=>crew.every(p=>p.meter.frame?.players.length===4),'full shift')
  assert.equal(new Set(crew.map(p=>p.meter.id)).size,4)
  assert.ok(crew.every(p=>p.meter.me.joinedOrder===1 && p.meter.self.station===0))
  await a.run('Page.bringToFront')
  await a.click('[data-action="play"]')
  await tap(a,'KeyE')
  await a.wait('document.querySelectorAll("#crew-map [data-player]").length===4')
  await a.click('#sort-hint')
  const tile=await a.js('+document.querySelector("#tiles .suggested").dataset.tile')
  await a.click('#tiles .suggested')
  await until(()=>crew.every(p=>p.meter.order.lines[0].revisions[tile]===1),'all four receive same input')
  await a.shot('yard-web-four',320)
  const dots=await a.js('Array.from(document.querySelectorAll("#crew-map .crew-dot"),c=>{const r=c.getBoundingClientRect();return [r.x+r.width/2,r.y+r.height/2,r.width]})')
  assert.equal(dots.length,4)
  assert.ok(dots.every(([x,y,d],i)=>dots.every(([u,v],j)=>i===j||Math.hypot(x-u,y-v)>d)),'overlapping crew badges')
  const overflow=await a.js('(()=>{const e=document.getElementById("sorting");return [e.scrollWidth-e.clientWidth,e.scrollHeight-e.clientHeight]})()')
  console.log('Full crew panel overflow at 1280x720',overflow)
  assert.deepEqual(overflow,[0,0])
  console.log('PASS four independent browser profiles, live crew and shared first turn')
  const logins=crew.map(v=>v.meter.logins),frames=crew.map(v=>v.meter.frame)
  await delay(1400)
  await restart()
  await until(()=>crew.every((p,i)=>p.meter.logins>logins[i] && p.meter.frame!==frames[i] && p.meter.frame?.players.length===4 &&
    p.meter.order?.lines[0].revisions[tile]===1),'four crew resumed',24000)
  assert.ok(readFileSync(backup).equals(original),'migration backup changed')
  assert.ok(m.logins>other && m.me.id===id && m.me.credits===0 && m.order.count===0)
  console.log('PASS four rejoined, turn persisted, original backup preserved')
}
