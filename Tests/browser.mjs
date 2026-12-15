// Run from the project root after a Release build. Uses a disposable world and a separate Edge profile.
import {spawn} from 'node:child_process'
import {mkdirSync,readFileSync,writeFileSync,mkdtempSync,rmSync,realpathSync} from 'node:fs'
import {resolve,join} from 'node:path'
import {tmpdir} from 'node:os'
import {setTimeout as delay} from 'node:timers/promises'
import assert from 'node:assert/strict'
import {Batch} from '../Client/render.js'
import {movingScene} from '../Client/environment.js'
import {cameraPose} from '../Client/kaskad.js'
import {matrix,unit,sub} from '../Client/math.js'
import {paintTest,prepareTestWorld,fieldTest,rescueTest,patrolTest,shipmentTest} from './outing.mjs'
import {sorting,district} from './sorting.mjs'

const compare=process.argv.includes('--yard-compare')
let launched
const campaign=process.argv.includes('--campaign')
const yard=process.argv.includes('--yard')
const west=yard&&process.argv.includes('--west')
const fixture=['--rivals','--outing','--rescue','--shipment'].some(flag=>process.argv.includes(flag))
const temp=realpathSync(tmpdir())
const work=mkdtempSync(join(temp,'sdvig-e2e-'))
const keepShots=!process.argv.includes('--no-shots')
const output=resolve('.local/shots',process.argv.find(a=>/^--proof=[a-z0-9-]+$/.test(a))?.slice(8)??'')
if(keepShots||campaign)mkdirSync(output,{recursive:true}) // The campaign also saves unity.log.
const port=20000+Math.floor(Math.random()*20000),url='http://127.0.0.1:'+port+'/'
const folder=process.argv.find(a=>a.startsWith('--folder='))?.slice(9)
const game=yard||compare||campaign?join(folder??'.local/yard-net-build/bin/Sdvig/release','Sdvig.exe'):folder?join(folder,'Play/Sdvig.exe'):process.argv.includes('--published')?'Play/Sdvig.exe':'bin/Release/net10.0/Sdvig.exe'
const upgrade=yard&&process.argv.find(a=>a.startsWith('--upgrade='))?.slice(10)
function launch(binary=game){
  const process=spawn(resolve(binary),['--port',String(port),'--world',join(work,'test.json'),...(yard?['--yard']:campaign?['--campaign']:[]),
    ...(west?['--yard-layout','17005']:[])],{windowsHide:true})
  process.stderr.pipe(globalThis.process.stderr)
  return process
}
let server=launch(upgrade?join(upgrade,'Sdvig.exe'):game)
const edgePath=process.env.SDVIG_EDGE||'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
let browser,socket,id=0,closing=false,lastEvent=0
const calls=new Map(),errors=[],meters=new Map()

async function until(fn,label,ms=12000){
  const start=Date.now()
  while(Date.now()-start<ms){
    if(await fn())return
    await delay(80)
  }
  throw Error('Timeout: '+label)
}
function call(method,params={},sessionId){
  return new Promise((ok,fail)=>{
    const requestId=++id
    const timer=setTimeout(()=>{
      if(!calls.delete(requestId))return
      const m=meters.get(sessionId)
      const actor=m?.self
      fail(Error('No browser reply for '+method+' '+(params.expression??params.code??'').slice(0,90)+' '+(params.type??'')+
        ' position '+JSON.stringify([actor?.x,actor?.z,m?.frame?.time])+
        ' last event '+(Date.now()-lastEvent)+' ms ago, last frames '+Array.from(meters.values(),m=>m.lastFrame?Date.now()-m.lastFrame:'base')))
    },18000)
    calls.set(requestId,{ok,fail,timer})
    socket.send(JSON.stringify({method,params,id:requestId,sessionId}))
  })
}
async function tab(width,height,oldRoster=false){
  const profile=upgrade?await call('Target.createBrowserContext',{}):{}
  const {targetId}=await call('Target.createTarget',{url:'about:blank',...profile})
  const {sessionId}=await call('Target.attachToTarget',{targetId,flatten:true})
  const meter={sounds:0,running:false,reloads:0,shot:null}
  meters.set(sessionId,meter)
  const run=(method,params)=>call(method,params,sessionId)
  const js=async expression=>{
    const result=await run('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true,userGesture:true})
    if(result.exceptionDetails)throw Error(result.exceptionDetails.exception?.description||'Page error')
    return result.result.value
  }
  const resize=(width,height,deviceScaleFactor=1)=>run('Emulation.setDeviceMetricsOverride',{width,height,deviceScaleFactor,mobile:false})
  const wait=expression=>until(()=>js(expression),expression)
  const click=async selector=>{
    const pos=await js('(()=>{const e=document.querySelector('+JSON.stringify(selector)+');if(!e||!e.offsetWidth||e.disabled)throw Error("Unavailable: "+'+JSON.stringify(selector)+');e.scrollIntoView({block:"center"});const b=e.getBoundingClientRect();return {x:b.x+b.width/2,y:b.y+b.height/2}})()')
    await run('Input.dispatchMouseEvent',{type:'mousePressed',...pos,button:'left',clickCount:1})
    await run('Input.dispatchMouseEvent',{type:'mouseReleased',...pos,button:'left',clickCount:1})
  }
  const shot=async (label,settle=400,clip)=>{
    if(!keepShots)return
    await delay(settle)
    const {data}=await run('Page.captureScreenshot',{format:'png',clip})
    writeFileSync(join(output,label+'.png'),Buffer.from(data,'base64'))
    console.log('Captured',label)
  }
  const key=(code,down)=>run('Input.dispatchKeyEvent',{type:down?'keyDown':'keyUp',code,key:code})
  const drag=async(x,y,dx,dy)=>{
    await run('Input.dispatchMouseEvent',{type:'mousePressed',x,y,button:'left',clickCount:1})
    for(let i=1;i<=5;i++)await run('Input.dispatchMouseEvent',{type:'mouseMoved',x:x+dx*i/5,y:y+dy*i/5,buttons:1,button:'left'})
    await run('Input.dispatchMouseEvent',{type:'mouseReleased',x:x+dx,y:y+dy,button:'left',clickCount:1})
  }
  await run('Runtime.enable')
  if(process.argv.includes('--sorting')||process.argv.includes('--district')){
    // Long walks only need the current actor, mission layout and progress. Avoid CDP logs for every input and audio event.
    await run('Runtime.addBinding',{name:'observeGame'})
    await run('Page.addScriptToEvaluateOnNewDocument',{source:`
      window.WebSocket=class extends WebSocket {
        constructor(...args){
          super(...args)
          this.addEventListener('message',e=>{
            const data=JSON.parse(e.data)
            if(data.type==='state'){
              window.ownId=data.me.id
              observeGame(JSON.stringify({type:data.type,me:data.me,missions:data.missions.filter(m=>m.goal==='sorting'),team:data.team}))
            }else if(data.type==='frame'){
              const player=data.players.find(p=>p.id===window.ownId)
              observeGame(JSON.stringify({type:data.type,id:data.id,time:data.time,count:data.count,players:player?[player]:[],openGates:data.openGates,beams:[]}))
            }
          })
        }
      }`})
  }else{
    await run('WebAudio.enable')
    await run('Network.enable')
  }
  await run('Log.enable')
  await run('Page.enable')
  await run('Inspector.enable')
  await resize(width,height)
  if(oldRoster)await run('Page.addScriptToEvaluateOnNewDocument',{source:`
    localStorage.setItem('sdvig.player','placeholder')
    localStorage.setItem('sdvig.profiles',JSON.stringify([{name:'Old',token:'placeholder'},{name:'Old 2',token:'unused'}]))
    localStorage.setItem('sdvig.volume','62')
  `})
  if(compare){
    await run('Page.addScriptToEvaluateOnNewDocument',{source:`
      document.addEventListener('DOMContentLoaded',()=>{
        const link=document.createElement('link')
        link.rel='icon';link.href='data:,'
        document.head.append(link)
      })`})
    await run('Page.navigate',{url:url+'math.js'})
    await wait('document.readyState==="complete" && location.pathname==="/math.js"')
    return {js,wait,shot}
  }
  await run('Page.navigate',{url})
  await wait('document.readyState==="complete" && !!document.querySelector("#loading")')
  return {js,wait,resize,click,shot,key,run,drag,targetId,meter}
}

// Check the actual WebGL transforms, including the end face of the mesh, in world coordinates.
function checkShot(data,player,rays,view){
  const rows=shape=>Array.from({length:(data[shape]?.length??0)/20},(_,i)=>data[shape].slice(i*20,i*20+20))
  const world=m=>view?matrix(view,m):m
  const flashes=rows('block').filter(m=>m[19]===14)
  assert.equal(flashes.length,1,'one flash per volley')
  const tip=world(flashes[0]).slice(12,15)
  const distance=(a,b)=>Math.hypot(...sub(a,b))
  for(const ray of rays)assert.ok(distance(tip,[ray.x,ray.y,ray.z])<.0003,'flash vs server origin')
  const tube=rows('tube').map(world).find(m=>distance(tip,[0,1,2].map(i=>m[12+i]-.5*m[4+i]))<.00001)
  assert.ok(tube,'flash on visible end face')
  const axis=unit(tube.slice(4,7).map(v=>-v))
  const camera=cameraPose(player)
  const focus=[0,1,2].map(i=>camera[12+i]-camera[8+i]*player.aimDepth)
  assert.ok(distance(axis,unit(sub(focus,tip)))<.0001,'mesh vs crosshair')
  if(rays.length===1){
    const b=rays[0]
    assert.ok(distance(axis,unit(sub([b.tx,b.ty,b.tz],tip)))<.0003,'mesh vs actual trajectory')
  }
}

// On software WebGL a normal screenshot request may arrive after the short flash is gone.
// Copy the actual WebGL + HUD canvases on the first frame where the ammo bar drops.
async function fireFrame(a,label,expected){
  a.meter.shot=null
  await a.js(`(async()=>{
    const {Renderer}=await import('/render.js')
    const draw=Renderer.prototype.draw
    Renderer.prototype.draw=function(batch,vp,eye,mode){
      draw.apply(this,arguments)
      if(mode===1)window.worldFx=(batch.data.block??[]).filter((v,i)=>i%20===19&&v===2).length
      if(mode===2&&batch.data.block?.some((v,i)=>i%20===19&&v===14)){
        window.firingPose={tube:batch.data.tube,block:batch.data.block,worldFx:window.worldFx}
        Renderer.prototype.draw=draw
      }
    }
    window.firingPose=null
  })()`)
  await a.wait('document.getElementById("hud").getContext("2d").getImageData(243,innerHeight-26,1,1).data[0]>180')
  const observed=a.js(`new Promise(resolve=>{
    const hud=document.getElementById('hud'),bar=hud.getContext('2d'),start=performance.now();
    function inspect(){
      if(performance.now()-start>7000)return resolve(null);
      if(bar.getImageData(243,innerHeight-26,1,1).data[0]>180)return requestAnimationFrame(inspect);
      const capture=document.createElement('canvas');
      capture.width=innerWidth;capture.height=innerHeight;
      const c=capture.getContext('2d');
      c.drawImage(document.getElementById('surface'),0,0);
      c.drawImage(hud,0,0);
      resolve(capture.toDataURL().split(',')[1]);
    }
    requestAnimationFrame(inspect);
  })`)
  await a.key('Space',true)
  await a.key('Space',false)
  const frame=await observed
  assert.ok(frame,'no first shot')
  if(keepShots)writeFileSync(join(output,label+'-pulse.png'),Buffer.from(frame,'base64'))
  await until(()=>a.meter.shot,'shot in server frame')
  const {player,rays,profile}=a.meter.shot
  assert.equal(rays.length,expected)
  const hand=await a.js('window.firingPose')
  assert.equal(hand.worldFx,0,'no glowing lines in the range')
  checkShot(hand,player,rays,cameraPose(player))
  const viewer={x:player.x-4,z:player.z+2,yaw:1,pitch:.1},remote=new Batch()
  movingScene(remote,{players:[player],targets:[],drops:[],bolts:[],time:1,beams:rays},[],viewer,
    [profile],new Map([[player.id,{aimDepth:player.aimDepth}]]))
  checkShot(remote.data,player,rays)
  const {count,hits,damage}=player.lastShot
  assert.equal(count,expected)
  if(count===11)assert.equal(damage,Math.round(54*hits/11))
  console.log('PASS ',label,'first-person and teammate pose, one flash, no tracers, hits',hits,'/',count,'damage',damage)
}

// Render a contact sheet from real server loadouts after removing all optional parts.
async function comparePlatforms(a){
  for(const slot of [3,6,5]){
    await a.click('#pins [data-key="'+slot+'"]')
    await a.click('#slot-list [data-key=""]')
    await a.click('[data-rig=apply]')
    await a.wait('!document.querySelector("[data-rig=apply]")')
    await a.wait('document.querySelector("#pins [data-key=\\\"'+slot+'\\\"]").classList.contains("empty")')
  }
  assert.ok(a.meter.bases.length===3&&a.meter.bases.every(p=>p.parts.length===5))
  const sheet=await a.js(`(async()=>{
    const {Renderer,Batch}=await import('/render.js')
    const {rigModel}=await import('/kaskad.js')
    const {matrix,look,translate}=await import('/math.js')
    const bases=${JSON.stringify(a.meter.bases)}
    const canvas=document.createElement('canvas'),out=document.createElement('canvas')
    const w=1400,h=912,r=new Renderer(canvas),g=new Batch()
    out.width=w;out.height=h
    r.resize(w,h,1.5)
    for(const [i,item] of bases.entries()){
      const x=1.36-(item.model.back+item.model.tip)/2
      const y=3.046*(1-i)+(item.model.shotgun? .294:.665)
      g.group(translate(x,y,0),()=>rigModel(g,item.parts,item.model))
    }
    const eye=[2.6,1.5,19]
    const projection=[2/14.43,0,0,0,0,2/9.40,0,0,0,0,-.04,0,0,0,-1,1]
    r.draw(g,matrix(projection,look(eye,[0,0,0])),eye)
    const c=out.getContext('2d')
    c.drawImage(canvas,0,0,w,h)
    c.fillStyle='#455053'
    for(const y of [309,603])c.fillRect(46,y,w-92,1)
    for(const [i,item] of bases.entries()){
      const y=162+294*i
      c.fillStyle='#e2bc78';c.fillRect(57,y-63,30,4)
      c.font='600 35px Segoe UI';c.fillStyle='#f0f3ed'
      c.fillText(item.name,55,y-7)
      c.fillStyle='#adbbbf';c.font='19px Segoe UI'
      c.fillText(['Карабин','Компактный карабин','Дробовик'][i],57,y+33)
    }
    const image=out.toDataURL().split(',')[1]
    r.gl.getExtension('WEBGL_lose_context')?.loseContext()
    return image
  })()`)
  if(keepShots)writeFileSync(join(output,'platforms.png'),Buffer.from(sheet,'base64'))
  await a.click('[data-rig=revert]')
  await a.wait('!document.querySelector("#pins .empty")')
  console.log('PASS  All three platforms with no optional parts')
}

// A contact sheet from the actual game renderer makes pose or assembly regressions visible.
async function poses(a){
  await until(()=>a.meter.bases?.length===3,'three equipped models')
  const result=await a.js(`(async()=>{
    const {Renderer,Batch}=await import('/render.js')
    const {competitor}=await import('/competitor.js')
    const {matrix,look}=await import('/math.js')
    const kits=${JSON.stringify(a.meter.bases)}
    const canvas=document.createElement('canvas'),out=document.createElement('canvas')
    const w=1560,h=880,r=new Renderer(canvas),g=new Batch()
    out.width=w;out.height=h
    r.resize(w,h,1.4)
    const eye=[0,2.23,12],moves=['patrol','signal','reload']
    for(const [i,kit] of kits.entries()){
      const target={id:i,hp:82,x:[-1.72,-.25,1.76][i],z:0,y:1.55,charge:i===1?.83:0,
        rival:{mode:moves[i],yaw:[-.34,1.268,-.87][i],speed:i===0?1.82:0,phase:.48,pitch:0,
          follow:0,depth:10,retired:0,reload:i===2?.62:0}}
      competitor(g,target,1.4,eye,{gear:kit.parts,model:kit.model,reloadTime:1.24},false)
    }
    const projection=[2/5.53,0,0,0,0,2/3.12,0,0,0,0,-.04,0,0,0,-1,1]
    r.draw(g,matrix(projection,look(eye,[0,.98,0])),eye)
    const c=out.getContext('2d')
    c.drawImage(canvas,0,0,w,h)
    c.fillStyle='#e7bb72';c.fillRect(56,52,5,50)
    c.font='600 44px Segoe UI';c.fillStyle='#f3efe3'
    c.fillText('Сдвиг  /  Соперники',82,90)
    c.textAlign='right';c.fillStyle='#c1c6b7';c.font='600 23px Segoe UI';c.fillText('ПРОМЗОНА № 17     ·     0.6',w-57,83)
    c.fillStyle='#59605a';c.fillRect(56,132,w-112,1);c.fillRect(56,741,w-112,1)
    for(const [i,item] of kits.entries()){
      const x=282+496*i
      c.textAlign='center';c.font='600 30px Segoe UI';c.fillStyle='#e7bb72'
      c.fillText(['Патруль','Прицеливание','Перезарядка'][i],x,795)
      c.font='21px Segoe UI';c.fillStyle='#d5d9d2';c.fillText(item.name,x,832)
    }
    const data=out.toDataURL().split(',')[1],ok=Object.values(g.data).flat().every(Number.isFinite)
    r.gl.getExtension('WEBGL_lose_context')?.loseContext()
    return {ok,data}
  })()`)
  assert.ok(result.ok)
  if(keepShots)writeFileSync(join(output,'06-poses.png'),Buffer.from(result.data,'base64'))
  console.log('PASS  All three humanoid poses and models rendered with finite transforms')
}

async function leaveRange(a){
  await a.key('Escape',true)
  await a.key('Escape',false)
  await a.wait('!document.querySelector("#pause").hidden')
  await a.click('#escape')
  await a.wait('!document.querySelector("#station").hidden')
  await a.wait('document.querySelector("#surface").parentElement.id==="rig-stage"')
}

async function carbine(a,label){
  await a.click('#rig [data-action=range]')
  await a.wait('!document.querySelector("#pause").hidden')
  await a.click('[data-action="play"]')
  if(label==='compact'){
    await a.js('window.dispatchEvent(new MouseEvent("mousemove",{buttons:1,movementX:80,movementY:-40}))')
  }
  await fireFrame(a,label,1)
  if(label==='compact')assert.ok(a.meter.shot.player.pitch>.08&&a.meter.shot.player.yaw>.17)
  await leaveRange(a)
}

async function armory(a){
  await a.wait('document.querySelector("#rig-title").textContent==="Каскад М"')
  await a.shot('armory')
  for(const [w,h] of [[1280,720],[1024,640],[390,844]]){
    await a.resize(w,h)
    await a.shot('armory-'+w)
    console.log(w,await a.js(`[...document.querySelectorAll('header,.rig-specs,.rig-list,#slot-list,#rig,footer')].map(e=>[e.scrollWidth-e.clientWidth,e.scrollHeight-e.clientHeight])`))
  }
  await a.resize(1440,900)
  await a.click('#sound')
  await a.wait('document.querySelector("#sound").getAttribute("aria-pressed")==="false"')
  await a.click('#sound')
  await a.wait('document.querySelector("#sound").getAttribute("aria-pressed")==="true"')
  await comparePlatforms(a)
  await carbine(a,'carbine')
  await a.click('#pins [data-key="3"]')
  await a.click('#slot-list [data-key="mini"]')
  await a.wait('document.getElementById("fit-note").textContent.includes("Кронштейн")')
  await a.shot('dependencies')
  await a.click('[data-rig="cancel"]')
  await a.click('#pins [data-key="7"]')
  assert.ok(await a.js('document.querySelector("#slot-list [data-key=chain]").disabled'))
  await a.click('#compatible')
  await a.wait('!document.querySelector("#slot-list [data-key=chain]")')
  await a.click('#compatible')
  await a.click('#finish [data-key="pine"]')
  await a.click('[data-rig=apply]')
  await a.wait('!!document.querySelector("[data-rig=equip]")')
  await a.click('[data-rig=undo]')
  await a.wait('!document.querySelector("[data-rig=equip]")')
  await a.click('#pins [data-key="0"]')
  await a.click('#slot-list [data-key="ks-k"]')
  await a.wait('document.getElementById("rig-title").textContent==="Каскад К"')
  await a.shot('compact')
  await a.click('[data-rig=apply]')
  await a.wait('!!document.querySelector("[data-rig=equip]")')
  await a.click('[data-rig=equip]')
  await a.wait('!document.querySelector("[data-rig=equip]")')
  await carbine(a,'compact')
  await a.click('#pins [data-key="0"]')
  await a.click('#slot-list [data-key="ks-d"]')
  await a.wait('document.getElementById("rig-title").textContent==="Прибой"')
  await a.wait('document.querySelector("#rig-stats").innerText.includes("4,91")')
  assert.deepEqual(await a.js(`[...document.querySelectorAll('#rig-stats strong')].slice(0,2).map(e=>e.lastChild.textContent)`),['54','11'])
  await a.shot('preview')
  await a.click('[data-rig=apply]')
  await a.wait('!!document.querySelector("[data-rig=equip]")')
  await a.click('[data-rig=equip]')
  await a.wait('!document.querySelector("[data-rig=equip]")')
  await a.click('#rig [data-action=range]')
  await a.wait('!document.querySelector("#pause").hidden')
  await a.click('#volume')
  await a.wait('document.getElementById("volume-value").textContent==="50%"')
  await a.click('[data-action="play"]')
  await a.shot('shotgun')
  const before=a.meter.sounds
  await fireFrame(a,'shotgun',11)
  await a.shot('shotgun-marks',140)
  await until(()=>a.meter.sounds>before&&a.meter.running,'active Web Audio output')
  await a.key('KeyR',true)
  await a.key('KeyR',false)
  await until(()=>a.meter.reloads>0,'manual reload')
  await until(()=>a.meter.ammo===7,'full shotgun magazine')
  console.log('PASS  Web Audio active, volume, 11 pellets, 54 total damage and manual reload')
  await leaveRange(a)
}

async function test(){
  if(compare){
    const {compareYard}=await import('./compare-yard.mjs')
    await compareYard({tab,call,launched,measure:process.argv.includes('--measure')})
    assert.deepEqual(errors,[])
    return
  }
  if(yard||campaign){
    const {checkYard}=campaign?await import('./campaign-pair.mjs'):upgrade?await import('./yard-upgrade.mjs'):await import('./yard.mjs')
    await checkYard({tab,until,port,work,output,keepShots,launch,
      restart:async()=>{
        const ended=new Promise(ok=>server.once('exit',ok))
        server.kill()
        await ended
        await delay(1200)
        server=launch()
        await until(async()=>{try{return (await fetch(url+'yard-info')).ok}catch{return false}},'yard restart')
      }})
    assert.deepEqual(errors,[])
    return
  }
  const a=await tab(1440,900,true)
  await a.wait('document.getElementById("loading").hidden')
  assert.ok(await a.js(`JSON.parse(localStorage.getItem('sdvig.profiles')).length===1
    && JSON.parse(localStorage.getItem('sdvig.profiles'))[0].name==='Механик 01'
    && localStorage.getItem('sdvig.volume')==='62'`),'new world kept stale profiles or reset settings')
  console.log('PASS  Reset clears previous roster while retaining sound preferences')
  console.log('Edge renderer',await a.js(`(()=>{const gl=document.querySelector('#surface').getContext('webgl2');const ext=gl.getExtension('WEBGL_debug_renderer_info');const info=ext?gl.getParameter(ext.UNMASKED_RENDERER_WEBGL):'';return !info?'WebGL 2':info.includes('SwiftShader')?'software':'hardware'})()`))
  if(process.argv.includes('--models')){
    await poses(a)
    assert.deepEqual(errors,[])
    return
  }
  if(process.argv.includes('--patrol')){
    await patrolTest(a,until)
    assert.deepEqual(errors,[])
    return
  }
  if(fixture){
    if(process.argv.includes('--rivals'))await paintTest(a,until)
    else if(process.argv.includes('--rescue'))await rescueTest(a,until,tab)
    else if(process.argv.includes('--shipment'))await shipmentTest(a,until)
    else await fieldTest(a,until,output)
    assert.deepEqual(errors,[])
    return
  }
  if(process.argv.includes('--maps')){
    await a.click('[data-tab=jobs]')
    await a.shot('contracts')
    for(const goal of ['drone','relay','sorting']){
      const card='[data-goal='+goal+'] [data-action=deploy]'
      await a.click(card)
      await a.wait('!document.getElementById("pause").hidden')
      await a.click('[data-action=play]')
      await a.shot('view-'+goal,580)
      await a.key('KeyM',true)
      await a.key('KeyM',false)
      await a.shot('map-'+goal,600)
      await a.key('KeyM',true)
      await a.key('KeyM',false)
      await a.key('Escape',true)
      await a.key('Escape',false)
      await a.wait('!document.getElementById("pause").hidden')
      await a.click('#escape')
      await a.wait('!document.getElementById("station").hidden')
    }
    assert.deepEqual(errors,[])
    return
  }
  if(process.argv.includes('--district')){
    await district(a,await tab(1280,720),until)
    assert.deepEqual(errors,[])
    return
  }
  if(process.argv.includes('--sorting')){
    await sorting(a,await tab(1280,720),until)
    assert.deepEqual(errors,[])
    return
  }
  await armory(a)
  if(process.argv.includes('--armory')){
    assert.deepEqual(errors,[])
    return
  }
  await a.click('[data-tab="bench"]')
  await a.shot('bench')
  for(const [w,h] of [[1280,720],[1024,640],[390,844]]){
    await a.resize(w,h)
    await a.shot('bench-'+w)
    if(w>=1024)assert.ok(await a.js('document.querySelector("#bench .stats").scrollHeight<=document.querySelector("#bench .stats").clientHeight+1'),'kit controls clipped')
    console.log(w,await a.js(`[...document.querySelectorAll('header,.stats,.catalog,#bench,footer')].map(e=>[e.scrollWidth-e.clientWidth,e.scrollHeight-e.clientHeight])`))
  }
  await a.resize(1440,900)
  await delay(350)
  await a.click('#toggle-wires')
  await a.wait('document.querySelectorAll("#wires circle").length===5')
  const top=await a.js(`(()=>{const e=document.querySelectorAll('#wires circle')[4].getBoundingClientRect();return [e.x+e.width/2,e.y+e.height/2]})()`)
  await a.drag(...top,55,0)
  await a.wait('document.querySelector("#bonds strong").textContent.startsWith("2")')
  await a.click('[data-action="axis"]')
  await a.click('[data-action="rotate"]')
  await a.wait('document.querySelector("[data-action=axis]").textContent.includes("15°")')
  await a.shot('links')
  await a.click('#toggle-wires')
  const mod=await a.js(`(()=>{const e=document.querySelector('[data-key="shell"]').getBoundingClientRect();return [e.x+e.width/2,e.y+e.height/2]})()`)
  await a.drag(...mod,352-mod[0],404-mod[1])
  await a.wait('document.querySelector("#slots").textContent.startsWith("6")')
  await a.click('#undo')
  await a.wait('document.querySelector("#slots").textContent.startsWith("5")')
  await a.click('[data-key="stasis"]')
  await a.wait('document.querySelector("dialog").innerText.includes("Подвижный рубеж")')
  await a.click('[data-action=close]')
  await a.click('[data-key="echo"]')
  await a.wait('document.querySelector("#slots").textContent.startsWith("6")')
  await a.shot('edit')
  await a.click('#equip')
  await a.wait('document.querySelector("#equip").disabled')
  assert.equal(a.meter.profile.gear[0].kind,'ks-d','equipping a pack replaced the selected platform')
  await a.click('#bench [data-action="save"]')
  await a.run('Input.insertText',{text:'Север'})
  await a.click('dialog form button')
  await a.wait('document.querySelector("#plan-count").textContent==="1"')
  const b=await tab(1280,720)
  await b.wait('!!document.querySelector("[data-action=guest]")')
  await b.click('[data-action=guest]')
  await b.wait('document.getElementById("loading").hidden')
  assert.equal(await b.js('JSON.parse(localStorage.getItem("sdvig.profiles")).length'),2,'second tab reset an active world')
  await b.wait('document.getElementById("rig-title").textContent==="Прибой"')
  await b.click('#finish [data-key=pine]')
  await b.wait('!!document.querySelector("[data-rig=apply]")')
  await a.run('Page.bringToFront')
  await a.click('[data-tab=rig]')
  await a.wait('document.getElementById("finish").textContent.includes("Песок")')
  await a.click('#finish [data-key=frost]')
  await a.click('[data-rig=apply]')
  await a.wait('!document.querySelector("[data-rig=apply]")')
  await b.wait('!document.querySelector("[data-rig=apply]") && document.getElementById("finish").textContent.includes("Иней")')
  await a.click('#rig-save')
  await a.run('Input.insertText',{text:'Ветер'})
  await a.click('dialog form button')
  await a.wait('document.getElementById("rig-plans").textContent==="2"')
  await a.click('[data-tab=bench]')
  await b.run('Page.bringToFront')
  await b.click('[data-tab="bench"]')
  await b.wait('document.querySelector("#slots").textContent.startsWith("6")')
  await b.click('#bench [data-action=library]')
  await b.wait('document.querySelector("dialog").innerText.includes("Север")')
  await b.wait('document.querySelector("dialog").innerText.includes("Ветер")')
  await b.click('dialog [data-action=load][data-id="2"]')
  await b.wait('!document.getElementById("rig").hidden&&document.getElementById("rig-title").textContent==="Прибой"')
  console.log('PASS  Local previews, shared edit, cancel stale preview and open mixed library')
  await b.click('[data-tab="jobs"]')
  await b.click('[data-action="accept"]')
  await b.wait('document.querySelector("[data-action=accept]").disabled')
  await b.click('[data-tab="bench"]')
  await a.run('Page.bringToFront')
  await a.click('[data-tab="jobs"]')
  await a.wait('document.querySelector("#jobs").textContent.includes("Приняли 1")')
  await a.shot('jobs')
  await a.click('[data-tab="skills"]')
  await a.shot('skills')
  await a.click('[data-action=skill]')
  await a.wait('document.querySelector("#points").textContent===""')
  await a.click('[data-tab="bench"]')
  await a.click('#bench [data-action="range"]')
  await a.wait('!document.querySelector("#pause").hidden')
  await a.click('[data-action="play"]')
  await a.shot('range')
  await a.key('Space',true)
  await delay(1300)
  await a.key('Space',false)
  await a.shot('pulse')
  await a.key('Escape',true)
  await a.key('Escape',false)
  await a.wait('!document.querySelector("#pause").hidden')
  await a.click('#escape')
  await a.wait('!document.querySelector("#station").hidden')
  await a.shot('returned')
  assert.ok(await a.js('document.querySelector("#surface").width===document.querySelector("#stage").clientWidth'))
  await a.click('[data-tab=rig]')
  await a.click('[data-rig=equip]')
  await a.wait('!document.querySelector("[data-rig=equip]")')
  await a.click('[data-tab="jobs"]')
  await a.click('[data-action="deploy"]')
  await a.wait('!document.querySelector("#pause").hidden')
  await a.click('[data-action="play"]')
  await a.shot('mission')
  await b.run('Page.bringToFront')
  await b.wait('document.querySelector("#crew-label").textContent.includes("Вылазка")')
  await b.click('[data-key="shell"]')
  await b.wait('document.querySelector("#slots").textContent.startsWith("7")')
  assert.equal(a.meter.profile.pack.length,6,'shared table replaced a carried pack')
  assert.equal(b.meter.profile.pack.length,5,'editing the table equipped a pack automatically')
  await b.shot('cooperation')
  await b.click('[data-tab="jobs"]')
  await b.wait('document.querySelector(".pilot").textContent.includes("Броня")')
  await b.shot('support')
  await b.click('[data-action="deploy"]')
  await b.click('[data-action="keepGo"]')
  await b.wait('!document.querySelector("#pause").hidden')
  await b.click('[data-action="play"]')
  await b.shot('together')
  // Back up inside the starting room and look at the other player's equipped pack.
  await b.key('KeyS',true)
  await delay(610)
  await b.key('KeyS',false)
  const {self,ally}=b.meter
  const turn=Math.atan2(ally.x-self.x,self.z-ally.z)-self.yaw
  await b.js('window.dispatchEvent(new MouseEvent("mousemove",{buttons:1,movementX:'+Math.round(turn/.00235)+',movementY:53}))')
  await b.shot('crew-pack')
  assert.equal(ally.id,a.meter.id)
  assert.deepEqual(errors,[])
}

const timeout=setTimeout(()=>{console.error('Timeout');browser?.kill();server.kill();process.exit(1)},compare?330000:process.argv.includes('--sorting')||process.argv.includes('--orders')?245000:140000)
try {
  await until(async()=>{try{return (await fetch(url)).ok}catch{return false}},'server')
  if(fixture){
    const exited=new Promise(ok=>server.once('exit',ok))
    server.kill()
    await exited
    await delay(110)
    prepareTestWorld(join(work,'test.json'))
    server=launch()
    await until(async()=>{try{return (await fetch(url)).ok}catch{return false}},'test server')
  }
  if(compare)launched=Date.now()
  browser=spawn(edgePath,[
    '--headless=new','--remote-debugging-port=0','--user-data-dir='+join(work,'Edge'),
    '--no-first-run','--disable-sync','--disable-background-networking','--no-default-browser-check',
    '--disable-background-timer-throttling','--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows',
    ...(process.argv.includes('--software')?['--use-angle=swiftshader']:[]),'--enable-unsafe-swiftshader','about:blank'
  ],{windowsHide:true})
  let log=''
  browser.on('exit',(code,signal)=>{if(!closing&&code!==0)console.error('Edge exited early',code,signal)})
  browser.stderr.on('data',data=>{log+=data})
  let endpoint
  // Edge can relaunch itself on a Windows update and lose the original stderr pipe.
  // Read only the debugging port published by this test's newly created, isolated profile.
  try{await until(()=>{
    endpoint=log.match(/DevTools listening on (ws:\/\/[^\s]+)/)?.[1]
    if(!endpoint)try{
      const [port,path]=readFileSync(join(work,'Edge','DevToolsActivePort'),'utf8').trim().split(/\r?\n/)
      if(/^\d+$/.test(port)&&/^\/devtools\/browser\/[a-f0-9-]+$/i.test(path))endpoint='ws://127.0.0.1:'+port+path
    }catch{}
    return endpoint
  },'Edge')}
  catch(e){console.error(log.slice(-800));throw e}
  socket=new WebSocket(endpoint)
  socket.onclose=e=>{
    if(closing)return
    const error=Error('Browser control connection closed: '+e.code+' '+e.reason)
    console.error(error.message,log.slice(-600))
    for(const entry of calls.values()){clearTimeout(entry.timer);entry.fail(error)}
    calls.clear()
  }
  socket.onmessage=({data})=>{
    lastEvent=Date.now()
    const r=JSON.parse(data)
    if(r.id&&calls.has(r.id)){
      const {ok,fail,timer}=calls.get(r.id)
      clearTimeout(timer)
      calls.delete(r.id)
      if(r.error)fail(Error(r.error.message));else ok(r.result)
    }else if(r.method==='Inspector.targetCrashed'||r.method==='Inspector.detached'){
      console.error('Browser renderer disconnected',r.params?.reason??r.method)
    }else if(r.method==='WebAudio.audioNodeCreated'){
      const m=meters.get(r.sessionId)
      if(m&&r.params.node.nodeType==='AudioBufferSource')m.sounds++
    }else if(r.method==='WebAudio.contextChanged'||r.method==='WebAudio.contextCreated'){
      const m=meters.get(r.sessionId)
      if(m&&r.params.context.contextState==='running')m.running=true
    }else if(r.method==='Network.webSocketFrameReceived'||r.method==='Runtime.bindingCalled'&&r.params.name==='observeGame'){
      const m=meters.get(r.sessionId)
      if(m&&(!r.params.response||r.params.response.opcode===1)){
        const data=JSON.parse(r.params.response?.payloadData??r.params.payload)
        if(data.type==='hello'){m.variants=data.variants;m.logins=(m.logins??0)+1}
        if(data.type==='scene')m.scene=data
        if(data.type==='state'){
          m.id=data.me.id
          m.me=data.me
          if(campaign){
            m.team=data.team;m.alloy=data.alloy;m.level=data.baseLevel
            if(!data.baseLevel)m.beforeUpgrade=data.alloy
          }
          if(yard){m.order=data.order;m.alloy=data.alloy}
          else m.sorting=data.missions.find(contract=>contract.goal==='sorting')
          m.profile=data.team.find(p=>p.id===m.id)
          if(data.fittings)m.bases=data.fittings.filter(f=>f.slot===0&&!f.reason).map(f=>({
            name:m.variants.find(v=>v.key===f.key).name,model:f.stats.model,
            parts:f.preview.map(key=>({id:m.variants.find(v=>v.key===key).slot,kind:key}))
          }))
        }
        if(data.type==='frame'){
          m.lastFrame=Date.now()
          m.frame=data
          const self=data.players.find(p=>p.id===m.id)
          m.self=self
          m.ally=data.players.find(p=>p.id!==m.id)
          if(self?.reload>0)m.reloads++
          m.ammo=self?.ammo
          const rays=yard?[]:data.beams.filter(b=>b.owner===m.id)
          if(rays.length)m.shot={player:self,rays,profile:m.profile}
        }
      }
    }else if(r.method==='Runtime.exceptionThrown'){
      const message=r.params.exceptionDetails.exception?.description??r.params.exceptionDetails.text
      if(errors.length<4)console.error(message)
      errors.push(message)
    }else if(r.method==='Log.entryAdded'&&r.params.entry.level==='error')console.error(r.params.entry.text)
    else if(r.method==='Runtime.consoleAPICalled'&&r.params.type==='error')console.error(r.params.args[0].description)
  }
  await new Promise((ok,fail)=>{socket.onopen=ok;socket.onerror=fail})
  socket.onerror=e=>console.error('Browser control connection error',e.error?.name,e.error?.stack,e.error?.cause?.code,Math.round(process.uptime()),'s, last frame',Date.now()-lastEvent,'ms')
  await test()
  console.log('PASS  Browser')
}finally{
  closing=true
  if(socket?.readyState===WebSocket.OPEN){
    await Promise.race([call('Browser.close').catch(()=>{}),delay(1000)])
    socket.close()
  }
  if(browser?.exitCode===null){
    await delay(450)
    if(browser.exitCode===null)browser.kill()
  }
  server.kill()
  for(const entry of calls.values())clearTimeout(entry.timer)
  clearTimeout(timeout)
  await delay(300)
  if(realpathSync(work)===work && work.startsWith(join(temp,'sdvig-e2e-'))){
    try {rmSync(work,{recursive:true,maxRetries:4,retryDelay:200})}catch{console.warn('Disposable Edge profile is still locked')}
  }
}
