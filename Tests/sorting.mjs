import assert from 'node:assert/strict'
import {setTimeout as delay} from 'node:timers/promises'

const contract='[data-goal=sorting] '
const focus=tab=>tab.run('Page.bringToFront')
const two=n=>String(n).padStart(2,'0')
const approach=p=>({x:p.x,z:p.z+2})

// Read door openings from the same plan the base player sees.
export function route(map,start,end){
  const source={x:Math.round(start.x),z:Math.round(start.z)}
  const goal=end
  const blocks=map.blocks.filter(b=>!b.y||['tree','rock','marker'].includes(b.prop)).map(b=>({...b,c:Math.cos(b.angle||0),s:Math.sin(b.angle||0)}))
  const clear=(x,z,r=.44)=>!map.district?.stairs.some(s=>(s.from===0||s.to===0)&&
    x>=s.x1-r&&x<=s.x2+r&&z>=s.z1-r&&z<=s.z2+r)&&!blocks.some(b=>{
    const dx=x-b.x,dz=z-b.z
    return Math.abs(dx*b.c+dz*b.s)<b.w/2+r&&Math.abs(dz*b.c-dx*b.s)<b.d/2+r
  })
  const queue=[source],seen=new Set([source.x+','+source.z])
  const path=[]
  for(const node of queue){
    if(node.x===goal.x&&node.z===goal.z){
      for(let p=node;p;p=p.from)path.unshift({x:p.x,z:p.z})
      break
    }
    for(const [x,z] of [[1,0],[-1,0],[0,1],[0,-1]]){
      const next={x:node.x+x,z:node.z+z,from:node},key=next.x+','+next.z
      if(seen.has(key)||!clear(next.x,next.z)||!clear(node.x+x*.5,node.z+z*.5))continue
      seen.add(key)
      queue.push(next)
    }
  }
  assert.ok(path.length,'Inaccessible workshop')
  const waypoints=[]
  for(let i=0;i<path.length-1;){
    let j=path.length-1
    for(;j>i+1;j--){
      const dx=path[j].x-path[i].x,dz=path[j].z-path[i].z
      const n=Math.ceil(Math.hypot(dx,dz)*5)
      let ok=true
      for(let step=0;ok&&step<=n;step++)ok=clear(path[i].x+dx*step/n,path[i].z+dz*step/n,.59)
      if(ok)break
    }
    waypoints.push(path[j]);i=j
  }
  return waypoints
}

export async function turn(b,goal,pitch=0){
  const p=b.meter.self
  const yaw=Math.atan2(goal.x-p.x,p.z-goal.z)
  const dx=Math.round((yaw-p.yaw)/.00235),dy=Math.round((p.pitch-pitch)/.00235)
  await b.js('window.dispatchEvent(new MouseEvent("mousemove",{buttons:1,movementX:'+dx+',movementY:'+dy+'}))')
}

export async function walk(b,goal){
  if(!b.walkingView){
    await b.resize(720,450)
    b.walkingView=true
  }
  const distance=()=>Math.hypot(goal.x-b.meter.self.x,goal.z-b.meter.self.z)
  for(let tries=0;distance()>.48&&tries<5;tries++){
    const run=distance()>4
    await turn(b,goal)
    if(run)await b.key('ShiftLeft',true)
    await b.key('KeyW',true)
    const start=Date.now()
    let last=100
    while(Date.now()-start<10400){
      const d=distance()
      if(d<(run?.3:.18)||d>last+.03)break
      last=d
      await delay(22)
    }
    await b.key('KeyW',false)
    if(run)await b.key('ShiftLeft',false)
    await delay(190)
  }
  assert.ok(distance()<=.48,'walk to '+JSON.stringify(goal)+' from '+JSON.stringify([b.meter.self.x,b.meter.self.z]))
}

async function capture(b,name,ms){
  if(b.walkingView){
    await b.resize(1280,720)
    b.walkingView=false
  }
  await b.shot(name,ms)
}

async function use(b){
  await b.key('KeyF',true)
  await b.key('KeyF',false)
}

async function openShortcut(a,b,map,until){
  const options=map.passages.filter(d=>d.release).map(gate=>{
    const side=gate.a===gate.release?-1:1
    const point={x:gate.x+(gate.vertical?side*2:0),z:gate.z+(gate.vertical?0:side*2)}
    return {gate,point,path:route(map,b.meter.self,point)}
  })
  const {gate,point,path}=options.sort((a,b)=>a.path.length-b.path.length)[0]
  for(const p of path)await walk(b,p)
  await walk(b,point)
  await turn(b,gate,.13)
  await until(()=>b.meter.self.nearGate===gate.id,'ready at gate '+gate.id)
  await capture(b,'gate-closed',410)
  await use(b)
  await until(()=>b.meter.frame.openGates.includes(gate.id),'gate opens in workshop')
  await a.wait('document.querySelector(\'#sort-map [data-gate="'+gate.id+'"]\').dataset.open==="true"')
  await b.shot('gate-open',930)
  const beyond={x:gate.x*2-point.x,z:gate.z*2-point.z}
  await walk(b,beyond)
  assert.ok(b.meter.self.nearGate==null)
  map.blocks=map.blocks.filter(block=>block.gate!==gate.id)
  console.log('PASS  Opened and crossed gate',gate.a,gate.b,'and synced the base map')
}

export async function solve(a){
  const path='#tiles .suggested'
  console.log('Turning',await a.js('document.getElementById("line-title").textContent'))
  await a.click('#sort-hint')
  for(let i=0;i<48;i++){
    if(await a.js('document.getElementById("tiles").classList.contains("joined")')){console.log('Joined in',i,'turns');return}
    const cell=await a.js('({...document.querySelector("#tiles .suggested")?.dataset})')
    assert.ok(cell.tile!=null&&cell.rev!=null,'Hint did not identify a tile')
    await a.click(path)
    await a.wait('document.querySelector(\'[data-tile="'+cell.tile+'"]\').dataset.rev!=="'+cell.rev+'"')
  }
  throw Error('Unsolved conveyor')
}

async function layout(a,width,height){
  await a.resize(width,height)
  await delay(180)
  const extent=await a.js(`[...document.querySelectorAll('#sorting,.sort-body,.dispatch,.sort-bottom,#line-list,#line-list button,.belt,.switchboard')].map(e=>[e.id||e.className,e.scrollWidth-e.clientWidth])`)
  assert.ok(extent.every(e=>e[1]<=2||e[0]==='belt'),'horizontal overflow '+width+': '+JSON.stringify(extent))
  if(width>740)assert.ok(await a.js('sorting.scrollHeight<=sorting.clientHeight+1'),'vertical overflow '+width)
  await a.shot('sorting-'+width,100)
}

export async function sorting(a,b,until){
  await b.wait('!!document.querySelector("[data-action=guest]")')
  await b.click('[data-action=guest]')
  await b.wait('document.getElementById("loading").hidden')
  await focus(a)
  await a.click('[data-tab=jobs]')
  await a.click(contract+'[data-action=accept]')
  await a.wait('!!document.querySelector("[data-action=console]")')
  await a.shot('sorting-jobs',220)
  for(const [w,h] of [[1024,640],[390,844]]){
    await a.resize(w,h)
    await delay(100)
    assert.ok(await a.js('[...document.querySelectorAll("#jobs,.job,.job-info,.job-actions")].every(e=>e.scrollWidth<=e.clientWidth+1)'),'contract overflow '+w)
    await a.shot('sorting-jobs-'+w,100)
  }
  await a.resize(1440,900)
  await a.click('[data-action=console]')
  await a.wait('document.querySelector("#sorting").open')
  await a.shot('sorting-idle')
  const map=a.meter.sorting
  await focus(b)
  await b.click('[data-tab=jobs]')
  await b.click(contract+'[data-action=deploy]')
  await b.wait('!document.querySelector("#pause").hidden')
  await b.shot('sorting-entry')
  await b.click('[data-action=play]')
  await until(()=>b.meter.frame?.id===map.id,'sorting field')
  await a.wait('document.getElementById("crew-rooms").textContent.includes("Механик 02")')
  await a.wait('document.getElementById("crew-rooms").textContent.includes("Двор 13")')
  assert.equal(map.bays.length,14)
  assert.equal(map.passages.filter(d=>d.release).length,2)
  await b.key('KeyM',true)
  await b.key('KeyM',false)
  await b.shot('sorting-map',620)
  await b.key('KeyM',true)
  await b.key('KeyM',false)
  console.log('PASS  Active crew at entry and contract layout')
  for(const line of map.lines){
    const id=line.id
    console.log('Heading to line',id,'in room',line.room)
    await focus(b)
    if(await b.js('!document.getElementById("pause").hidden'))await b.click('[data-action=play]')
    const center=approach(line)
    const path=route(map,b.meter.self,center)
    console.log('Crossing',path.length,'waypoints')
    for(const p of path)await walk(b,p)
    await turn(b,line,-.12)
    if(id===1)await capture(b,'sorting-yard',380)
    if(id===2)await capture(b,'sorting-floor',380)
    await turn(b,line,-.31)
    await until(()=>b.meter.self.nearLine===id,'proximity '+id)
    await a.wait('document.getElementById("crew-rooms").textContent.includes("'+(line.room>10?'Двор ':'Цех ')+two(line.room)+'")')
    if(id===1){
      await capture(b,'sorting-station',400)
      await use(b)
      await b.wait('document.getElementById("sorting").open')
      await focus(a)
      await a.click('#sort-hint')
      await a.wait('!!document.querySelector(".suggested")')
      const cell=await a.js('document.querySelector(".suggested").dataset.tile')
      await a.click('.suggested')
      await b.wait('document.querySelector(\'[data-tile="'+cell+'"]\')?.dataset.rev==="1"')
      await a.shot('sorting-help',250)
      await a.click('#sort-hint')
      await a.shot('sorting-panel',200)
      for(const size of [[1024,640],[390,844]])await layout(a,...size)
      await a.resize(1440,900)
      await solve(a)
      await b.wait('document.querySelector("#sort-go")?.textContent==="Запустить линию"')
      await a.wait('!document.querySelector("#sort-alerts .notice")')
      await a.shot('sorting-ready',100)
      await a.click('#sort-go')
      await focus(b)
      await b.shot('sorting-local',100)
      await b.click('#sort-go')
    }else if(id===2){
      await use(b)
      await b.wait('document.getElementById("sorting").open')
      await solve(b)
      await a.wait('document.querySelector("#line-status").dataset.state==="ready"')
      await b.click('#sort-go')
    }else{
      await use(b)
    }
    await until(()=>b.meter.frame?.count===id,'running line '+id)
    if(id===1)await b.shot('sorting-running',520)
    console.log('PASS  Line',id,'room',line.room,'started on site and synced')
    await walk(b,center)
    if(id===2)await openShortcut(a,b,map,until)
    if(id===2){
      await focus(a)
      await a.click('[data-line="3"]')
      await solve(a)
      await a.wait('document.querySelector("#line-status").dataset.state==="ready"')
    }
  }
  await a.wait('!document.getElementById("sorting").open')
  await until(()=>a.meter.me.progress.wins===1&&b.meter.me.progress.wins===1,'shared credit')
  assert.notEqual(a.meter.sorting.id,map.id)
  assert.equal(a.meter.me.zone,0)
  assert.equal(b.meter.me.zone,map.id)
  await capture(b,'sorting-complete',430)
  for(const p of route(map,b.meter.self,{x:map.startX,z:map.startZ}))await walk(b,p)
  await b.key('KeyE',true)
  await b.key('KeyE',false)
  await b.wait('!document.getElementById("station").hidden')
  await focus(a)
  await a.click(contract+'[data-action=accept]')
  await a.wait('!!document.querySelector("[data-action=console]")')
  await a.click('[data-action=console]')
  await a.wait('document.getElementById("crew-rooms").textContent.includes("никого")')
  await a.click('[data-desk=close]')
  await a.wait('!document.getElementById("sorting").open')
  console.log('PASS  Two independent tabs, remote and local controls, live map, shared completion, replacement mission, extraction')
}

export async function district(a,b,until){
  await b.wait('!!document.querySelector("[data-action=guest]")')
  await b.click('[data-action=guest]')
  await b.wait('document.getElementById("loading").hidden')
  await focus(a)
  await a.click('[data-tab=jobs]')
  await a.click(contract+'[data-action=accept]')
  await a.wait('!!document.querySelector("[data-action=console]")')
  await a.click('[data-action=console]')
  await a.wait('document.querySelector("#sorting").open')
  const map=a.meter.sorting
  assert.equal(map.district.stairs.length,6)
  assert.equal(map.district.buildings.length,3)
  await focus(b)
  await b.click('[data-tab=jobs]')
  await b.click(contract+'[data-action=deploy]')
  await b.wait('!document.querySelector("#pause").hidden')
  await b.click('[data-action=play]')
  await until(()=>b.meter.self&&b.meter.frame?.id===map.id,'sorting field')
  const where=label=>a.wait('document.getElementById("crew-rooms").textContent.includes("'+label+'")')
  const key=async code=>{await b.key(code,true);await b.key(code,false)}
  const go=async(x,z,y=0)=>{
    await walk(b,{x,z})
    if(y!=null)assert.ok(Math.abs((b.meter.self.y??0)-y)<.28,JSON.stringify(b.meter.self))
  }
  const travel=async(x,z)=>{for(const pt of route(map,b.meter.self,{x,z}))await walk(b,pt)}
  const view=async(name,x,z,pitch=0)=>{
    await turn(b,{x,z},pitch)
    await capture(b,name,430)
  }
  if(process.argv.includes('--east')){
    await travel(118,71)
    await view('district-depot',122,50,.13)
    await go(118,56,5.21)
    await go(118,42,5.21)
    await where('Крыша депо')
    await a.wait('document.querySelectorAll("#crew-route rect").length===2')
    await view('district-bridge',32,42,-.07)
    await go(86,42,5.21)
    await where('Крыша ·')
    await view('district-tower',87,10,-.04)
    await go(52,42,5.21)
    await view('district-west',22,42,-.08)
    await go(30,42,5.21)
    await where('2 эт.')
    await view('district-loft',15,48,-.19)
    console.log('PASS  Exterior stair, depot, crossing both roof bridges, upper office, partner positions')
  }else if(process.argv.includes('--hills')){
    await travel(18,88)
    assert.ok(b.meter.self.y>5)
    await where('Западный холм')
    await view('district-overlook',65,55,-.124)
    await view('district-hills',27,45,-.1)
    await travel(18,73)
    await view('district-clock',21,50,.17)
    await go(22,64)
    await go(22,55)
    await where('1 эт.')
    await go(30,55)
    await go(30,42)
    await view('district-stairs',14,42,.14)
    await go(12,42,5.21)
    await where('2 эт.')
    await go(12,51,5.21)
    await go(21,51,5.21)
    await go(21,56,5.21)
    await go(31,56,9.21)
    await where('Терраса')
    await view('district-terrace',88,23,-.12)
    await key('KeyM')
    await capture(b,'district-terrace-map',320)
    console.log('PASS  Traversable hill, both office flights and upper terrace')
  }else{
    await key('KeyM')
    for(const level of ['ground','roof','terrace','tunnel']){
      await capture(b,'district-map-'+level,290)
      await key('KeyQ')
    }
    await key('KeyM')
    await travel(22,63)
    await go(22,55)
    await where('1 эт.')
    await view('district-office',13,48,-.1)
    await go(12,55)
    await go(12,50)
    await view('district-descent',26,50,-.39)
    await go(29,50,-4)
    await where('Подвал · запад')
    await a.wait('document.querySelectorAll("#crew-route rect").length===2')
    await view('district-basement',80,50,.015)
    await go(72,50,-4)
    await where('Развилка')
    await view('district-junction',72,16,.035)
    await a.shot('district-partner-underground',200)
    await go(72,22,-4)
    await where('Северный тоннель')
    await view('district-pump-stairs',72,6,.22)
    await go(72,6)
    await where('Насосная')
    await a.wait('!document.querySelector("#crew-route rect")')
    await view('district-pump',72,16,-.05)
    await go(83,6)
    await view('district-water',90,9,.56)
    await focus(a)
    await a.shot('district-partner',400)
    console.log('PASS  Floor switch, descent, T-junction, pump room and remote location feed')
  }
}
