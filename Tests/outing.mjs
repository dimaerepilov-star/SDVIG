import {readFileSync,writeFileSync} from 'node:fs'
import {setTimeout as delay} from 'node:timers/promises'
import {route,turn,walk} from './sorting.mjs'
import assert from 'node:assert/strict'

// Called only for a newly-created disposable world, with its process stopped.
// Put an opponent and pickups in view so presentation checks are repeatable.
function placeShipment(m,cargo){
  m.drops.push({id:900,x:m.startX,z:m.startZ,value:cargo,sample:'',y:0,kind:'material'})
  const op=m.outing
  Object.assign(op.panel,{x:m.startX-1,z:m.startZ,y:0})
  Object.assign(op.exit,{x:m.startX,z:m.startZ-7,y:0})
  Object.assign(op.stops[0],{x:m.startX,z:m.startZ-1.6,y:0})
  op.clock=11
}
export function prepareTestWorld(path){
  const world=JSON.parse(readFileSync(path,'utf8'))
  assert.equal(Object.keys(world.players).length,0)
  if(process.argv.includes('--test=duty')){
    // Start at chapter three with empty shelves. Earn the request at the live clock.
    world.locker.orders.chapter=2
    writeFileSync(path,JSON.stringify(world))
    return
  }
  if(process.argv.some(s=>s==='--test=merchants'||s==='--test=merchants-film')){
    // Supplies for the permanent improvements. The rest must be found in the yard.
    world.alloy=232
    for(const key of ['fasteners','fuse','bearing','relayUnit'])
      world.locker.items.push({id:world.locker.next++,key,qty:key==='fasteners'?3:1,loaded:-1})
    writeFileSync(path,JSON.stringify(world))
    return
  }
  if(process.argv.some(s=>s==='--test=expedition'||s==='--test=expedition-film'||s==='--test=route'||s==='--test=medic'||s==='--test=recovery')){
    // Supply an isolated team's starting shelf. The sector, exits and loot are built by the game.
    world.alloy=42
    for(const key of ['vest','wire','aid','pouch','nails','tape']){
      world.locker.items.push({id:world.locker.next++,key,qty:key==='nails'?12:1,loaded:-1})
    }
    if(process.argv.includes('--test=route')){
      // Resume at the start of chapter two. Cargo and the shipment are near the gate.
      world.locker.orders.chapter=1
      placeShipment(world.maps[3],12)
    }
    if(process.argv.includes('--test=medic'))world.locker.projects.push('clinic')
    if(process.argv.includes('--test=recovery') || process.argv.includes('--test=medic')){
      // A repeatable emergency in the test sector. No edits once the two clients connect.
      const map=world.maps[2]
      for(const [i,t] of map.targets.slice(0,2).entries()){
        const x=map.startX+(i===0?-1.4:1.4),z=map.startZ-5.2
        Object.assign(t,{x,z,homeX:x,homeZ:z,timer:.4})
        t.rival.wait=20
      }
    }
    writeFileSync(path,JSON.stringify(world))
    return
  }
  if(process.argv.includes('--test=inventory') || process.argv.includes('--test=inventory-film')){
    // The test world starts with a heavy pickup, leaving the ordinary entry cache unchanged.
    const m=world.maps[3]
    assert.equal(m.goal,'sorting')
    m.drops.push({id:900,x:m.startX,z:m.startZ,value:24,sample:'',y:0,kind:'material'})
    writeFileSync(path,JSON.stringify(world))
    return
  }
  if(process.argv.includes('--shipment')){
    const op=world.maps[3].outing
    const index=op.stops.findIndex(s=>s.name==='Западный холм')
    assert.ok(index>=0)
    op.stops.unshift(...op.stops.splice(index,1))
    writeFileSync(path,JSON.stringify(world))
    return
  }
  const map=world.maps[2]
  const enemy=map.targets[0]
  Object.assign(enemy,{x:map.startX,homeX:map.startX,z:map.startZ-4.1,homeZ:map.startZ-4.1,timer:.2})
  enemy.rival.wait=20
  const side=map.targets[1]
  Object.assign(side,{x:map.startX-2.7,homeX:map.startX-2.7,z:map.startZ-9,homeZ:map.startZ-9})
  // Keep the storage transfer deterministic while this fixture exercises a timed evacuation.
  if(process.argv.includes('--test=outing'))for(const t of map.targets.slice(1))t.timer=55
  if(process.argv.includes('--rescue') || process.argv.includes('--test=economy-crew')){
    for(const [i,t] of map.targets.slice(0,4).entries()){
      const x=map.startX+(i-1.5)*1.3,z=map.startZ-5
      Object.assign(t,{x,z,homeX:x,homeZ:z,timer:.13})
      t.rival.wait=20
    }
    if(process.argv.includes('--test=economy-crew')){
      // Only the second sortie uses a repeatable emergency. Leave the actual loot table intact.
      writeFileSync(path,JSON.stringify(world))
      return
    }
  }
  const m=world.maps[3]
  placeShipment(m,11)
  m.drops.push({id:901,x:m.startX+1,z:m.startZ,value:1,sample:'',y:0,kind:'aid'})
  writeFileSync(path,JSON.stringify(world))
}

async function start(a,goal,until){
  await a.click('[data-tab=jobs]')
  await a.click('[data-goal='+goal+'] [data-action=deploy]')
  if(await a.js('!!document.querySelector("[data-action=keepGo]")'))await a.click('[data-action=keepGo]')
  await a.wait('!document.querySelector("#pause").hidden')
  await a.click('[data-action=play]')
  await until(()=>a.meter.self,'player appeared')
}

const tap=async(a,key)=>{await a.key(key,true);await a.key(key,false)}

export async function patrolTest(a,until){
  await start(a,'drone',until)
  const target=()=>a.meter.frame.targets[2]
  const player=()=>a.meter.self
  const gap=()=>Math.hypot(target().x-player().x,target().z-player().z)
  assert.ok(gap()>15&&gap()<21,'first patrol outside entry')
  await a.shot('06-approach')
  await a.key('ShiftLeft',true)
  await a.key('KeyW',true)
  try{await until(()=>gap()<6.7,'approach patrol',6000)}
  finally{await a.key('KeyW',false);await a.key('ShiftLeft',false)}
  await until(()=>target().rival.shots>=1,'first contact')
  await a.shot('06-patrol',528)
  if(!process.argv.includes('--no-shots')){
    await a.resize(1440,900,1.5)
    await a.shot('06-health',145,{x:8,y:704,width:262,height:187,scale:1})
    await a.resize(1440,900)
  }
  assert.equal(target().rival.ammo,a.meter.me.stats.magazine-1)
  await until(()=>target().charge>=.5,'second windup')
  await a.shot('06-watch',62)
  assert.ok(player().shield<a.meter.me.maxShield)
  console.log('PASS  Regular sector, first road patrol in sight, contact and shared effects')
}

export async function paintTest(a,until){
  const alternate=process.argv.includes('--shotgun')
  if(alternate){
    await a.click('#pins [data-key="0"]')
    await a.click('#slot-list [data-key="ks-d"]')
    await a.click('[data-rig=apply]')
    await a.wait('!!document.querySelector("[data-rig=equip]")')
    await a.click('[data-rig=equip]')
    await until(()=>a.meter.me.gear[0].kind==='ks-d','equipped')
  }
  await start(a,'drone',until)
  assert.deepEqual(a.meter.scene.rivals.gear,a.meter.me.gear)
  assert.deepEqual(a.meter.scene.rivals.model,a.meter.me.stats.model)
  await a.shot(alternate?'06-rivals-variant':'06-rivals',420)
  const target=()=>a.meter.frame.targets[0]
  assert.equal(target().rival.mode,'patrol')
  await a.key('KeyS',true);await delay(145);await a.key('KeyS',false)
  await until(()=>target().charge>.41,'aim pose')
  await a.shot(alternate?'06-signal-variant':'06-rival-signal',55)
  await until(()=>a.meter.self.shield<a.meter.me.maxShield,'opponent shot')
  await a.shot('06-rival-hit',50)
  assert.ok(target().rival.shots>0)
  assert.equal(target().rival.ammo,a.meter.me.stats.magazine-1)
  assert.equal(a.meter.frame.bolts.length,0)
  console.log('PASS  Human opponents, aiming animation and shared magazine rules')
}

export async function rescueTest(a,until,tab){
  await start(a,'drone',until)
  await a.key('KeyS',true);await delay(80);await a.key('KeyS',false)
  await until(()=>a.meter.self.down>0,'waiting for rescue',22000)
  await a.shot('06-down',180)
  await tap(a,'KeyH')
  await until(()=>a.meter.self.action?.verb==='heal','self rescue')
  await a.shot('06-recovery',370)
  await until(()=>!a.meter.self.down&&a.meter.self.health===45,'recovered')
  assert.equal(a.meter.self.kits,0)
  await until(()=>a.meter.self.down>0,'waiting for friend',22000)
  const b=await tab(1280,720)
  await b.wait('!!document.querySelector("[data-action=guest]")')
  await b.click('[data-action=guest]')
  await b.wait('document.getElementById("loading").hidden')
  await start(b,'drone',until)
  assert.equal(b.meter.self.prompt?.verb,'help')
  assert.deepEqual(b.meter.scene.rivals,a.meter.scene.rivals)
  const {self,ally}=b.meter
  const turn=Math.atan2(ally.x-self.x,self.z-ally.z)-self.yaw
  await b.js('window.dispatchEvent(new MouseEvent("mousemove",{buttons:1,movementX:'+Math.round(turn/.00235)+',movementY:180}))')
  await b.shot('06-help')
  await tap(b,'KeyF')
  await until(()=>b.meter.self.action?.verb==='help','friend started')
  await b.shot('06-lift',870)
  await until(()=>!b.meter.ally.down&&b.meter.ally.health===45,'friend revived')
  assert.equal(b.meter.self.kits,1)
  console.log('PASS  Self rescue, shared rival kit, independent client joins and rescues ally')
}

export async function shipmentTest(a,until){
  await start(a,'sorting',until)
  const {stop}=a.meter.frame.outing
  const destination={x:stop.x-1,z:stop.z+2}
  const map=a.meter.sorting
  for(const pt of route(map,a.meter.self,destination))await walk(a,pt)
  await turn(a,{x:stop.x+.15,z:stop.z},-.32)
  await a.resize(1440,900)
  await until(()=>a.meter.frame.outing.available,'arrived on natural schedule')
  if(a.meter.self.prompt?.verb!=='claim'){
    await walk(a,{x:stop.x-.87,z:stop.z+1.86})
    await turn(a,{x:stop.x+.15,z:stop.z},-.32)
  }
  await until(()=>a.meter.self.prompt?.verb==='claim','event near player')
  await a.shot('06-shipment',2750)
  await tap(a,'KeyF')
  await a.shot('06-collect',240)
  await until(()=>a.meter.self.parcel,'parcel in pack')
  await tap(a,'Tab')
  await a.wait('document.querySelector("#bag .parcel")?.getAttribute("aria-pressed")==="true"')
  await a.shot('06-shipment-bag')
  await tap(a,'Tab')
  await a.wait('!document.querySelector("#bag").open && document.querySelector("#pause").hidden')
  await a.shot('06-delivering')
  console.log('PASS  Walked from entry to the scheduled shipment on the west hill and collected it')
}

async function uiAssets(a,output){
  if(process.argv.includes('--no-shots'))return
  const pack=await a.js(`(async()=>{
    const {paths}=await import('/icons.js')
    const result={}
    const sheet=document.createElement('canvas'),c=sheet.getContext('2d')
    sheet.width=1152;sheet.height=640
    c.fillStyle='#20231f';c.fillRect(0,0,1152,640)
    c.fillStyle='#e2bc78';c.fillRect(46,39,5,39)
    c.fillStyle='#f2eee3';c.font='600 34px Segoe UI'
    c.fillText('Сдвиг  /  Снаряжение',70,70)
    c.textAlign='right';c.fillStyle='#bbbcaf';c.font='600 20px Segoe UI'
    c.fillText('ПРОМЗОНА № 17     ·     0.6',1102,67)
    c.textAlign='center'
    for(const y of [111,345]){c.fillStyle='#454a42';c.fillRect(46,y,1060,1)}
    const assets=[
      ['health','Здоровье','#92d7b1'],['shield','Броня','#a6c4d5'],['bag','Рюкзак','#e2bc78'],
      ['aid','Аптечка'],['material','Материалы'],['parcel','Срочный груз']
    ]
    for(const [i,[name,label,color]] of assets.entries()){
      const svg=color?'<svg xmlns="http://www.w3.org/2000/svg" width="192" height="192" viewBox="0 0 24 24"><path d="'+paths[name]+'" fill="none" stroke="'+color+'" stroke-width="1.85" stroke-linecap="round" stroke-linejoin="round"/></svg>':
        new XMLSerializer().serializeToString(document.querySelector('#bag .bag-cell.'+name+' svg')).replace('<svg ','<svg width="384" height="304" ')
      const img=new Image()
      img.src='data:image/svg+xml;charset=utf-8,'+encodeURIComponent(svg)
      await img.decode()
      const x=220+(i%3)*356,y=i<3?208:461
      const w=color?102:192,h=color?102:152
      c.drawImage(img,x-w/2,y-h/2,w,h)
      c.font='600 25px Segoe UI';c.fillStyle='#e7e5d8';c.fillText(label,x,i<3?301:573)
      result[name]=svg
    }
    return {result,preview:sheet.toDataURL().split(',')[1]}
  })()`)
  assert.equal(Object.keys(pack.result).length,6)
  for(const [name,svg] of Object.entries(pack.result)){
    assert.match(svg,/xmlns="http:\/\/www.w3.org\/2000\/svg"/)
    writeFileSync(output+'/06-'+name+'.svg',svg)
  }
  writeFileSync(output+'/06-icons.png',Buffer.from(pack.preview,'base64'))
  console.log('PASS  Six inventory and HUD assets exported from the running game')
}

export async function fieldTest(a,until,output){
  await start(a,'sorting',until)
  const actor=()=>a.meter.self
  const prompt=verb=>until(()=>actor().prompt?.verb===verb,verb+' available')
  await until(()=>actor().cargo===11,'pick material')
  await prompt('panel')
  await a.shot('06-field')
  await tap(a,'KeyF')
  await until(()=>actor().action?.verb==='panel','using panel')
  await a.shot('06-panel',150)
  await prompt('claim')
  assert.equal(a.meter.frame.outing.unlocked,true)
  await tap(a,'KeyF')
  await until(()=>actor().parcel,'obtained shipment')
  await prompt('take')
  await tap(a,'KeyF')
  await until(()=>actor().kits===2,'first aid')
  assert.equal(actor().used,6)
  await tap(a,'Tab')
  await a.wait('document.querySelector("#bag").open')
  await a.click('#bag .material')
  await a.click('[data-bag=less]')
  await a.shot('06-bag')
  const clip=await a.js('(()=>{const {x,y,width,height}=document.querySelector("#bag").getBoundingClientRect();return {x:x-5,y:y-5,width:width+10,height:height+10,scale:1.2}})()')
  await a.shot('06-pack',0,clip)
  await uiAssets(a,output)
  await a.resize(720,450)
  await a.shot('06-bag-small')
  assert.ok(await a.js('document.querySelector("#bag").scrollWidth<=document.querySelector("#bag").clientWidth'))
  await a.resize(1440,900)
  await a.click('[data-bag=drop]')
  await until(()=>actor().cargo===4,'partial discard')
  await prompt('take')
  await tap(a,'KeyF')
  await until(()=>actor().cargo===11,'manual recovery')
  await tap(a,'KeyE')
  await until(()=>actor().action?.verb==='exit','main extraction')
  await tap(a,'KeyX')
  await until(()=>!actor().action,'cancel exit')
  await a.key('KeyW',true)
  try{await until(()=>actor().exit===2,'walk to unlocked exit',5500)}
  finally{await a.key('KeyW',false)}
  await tap(a,'KeyE')
  await until(()=>actor().action?.verb==='exit','second extraction')
  await a.shot('06-extraction',910)
  await until(()=>a.meter.me.zone===0,'delivered')
  const result=a.meter.me.lastTrip
  assert.equal(result.parcel,14)
  assert.equal(result.cargo,11)
  assert.equal(result.exit,a.meter.frame.outing.exit.name)
  await a.wait('document.querySelector(".trip-result")?.textContent.includes("Срочный груз +14")')
  await a.shot('06-result')
  console.log('PASS  Panel, claim, aid, bag, stack split and pickup, interrupted and secondary exit')
}
