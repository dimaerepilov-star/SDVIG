import assert from 'node:assert/strict'
import {setTimeout as delay} from 'node:timers/promises'
import {spawn} from 'node:child_process'
import {copyFileSync,existsSync,readFileSync} from 'node:fs'
import {dirname,join,resolve} from 'node:path'

const player=process.argv.find(arg=>arg.startsWith('--unity='))?.slice(8)
const orders=process.argv.includes('--orders')
const captures=orders?['shift-desk','shift-meet','shift-running','shift-warehouse','shift-map','shift-credit']:['meeting','outfit','gate','reach','supply','supply-stock','depot','reconnect','entrance','aisle','landing']

export async function checkYard({tab,until,port,work,output,keepShots=true,restart}){
  const a=await tab(1440,900,true)
  const {meter:m}=a
  const screen=name=>join(work,'YardProof','net-'+name+'.png')
  let unity,unityId
  const faults=[]
  function start(label){
    const log=join(work,label+'.log')
    const proc=spawn(resolve(player),['-yardServer','127.0.0.1:'+port,'-yardNetProof',...(orders?['-yardOrderNet']:[]),
      '-screen-fullscreen','0','-screen-width','1440','-screen-height','810','-logFile',log],
      {cwd:dirname(resolve(player)),stdio:'ignore'})
    const done=new Promise((ok,fail)=>{proc.once('exit',ok);proc.once('error',fail)})
    return {proc,done,log}
  }
  async function stop(){
    if(!unity)return
    if(unity.proc.exitCode==null && !unity.proc.killed)unity.proc.kill()
    // Inspect only this test process and the captures inside its disposable profile.
    await unity.done
    if(existsSync(unity.log)){
      const lines=readFileSync(unity.log,'utf8').split(/\r?\n/)
      for(let i=0;i<lines.length;i++){
        if(!/^(?:[\w.]+Exception:|\[YardNet\] FAIL|Failed to load|GUI Error:)/.test(lines[i]))continue
        const stack=lines.slice(i+1,i+8).filter(s=>/^\s*at (Sdvig\.Yard|UnityEngine\.)/.test(s)).map(s=>s.split(' (')[0].trim())
        faults.push([lines[i].split(':')[0],...stack].join(' / '))
      }
      console.log(lines.filter(s=>/^\[YardNet\]/.test(s)).slice(-23).join('\n'))
    }
    if(!keepShots)return
    for(const name of captures){
      if(existsSync(screen(name)))copyFileSync(screen(name),join(output,'net-'+name+'.png'))
    }
  }
  const check=(fn,label,ms=17000)=>until(()=>{
    if(unity?.proc.exitCode!=null)throw Error('Unity closed early during '+label)
    return fn()
  },label,ms)
  const tap=async key=>{await a.key(key,true);await a.key(key,false)}
  await until(()=>m.frame?.yard?.points?.length===3,'Yard points with browser')
  await a.wait('!document.querySelector("#pause").hidden && !document.querySelector("#yard17").hidden')
  assert.ok(await a.js('localStorage.getItem("sdvig.player")==="placeholder" && !!localStorage.getItem("sdvig.yard.player")'),
    'test yard must preserve the separate 0.6 browser profile')
  assert.equal(m.scene.id,17)
  const west=process.argv.includes('--west'), side=west?-1:1, startX=west?74:70
  assert.equal(m.scene.seed,west?17005:17002)
  assert.equal(m.scene.startX,startX)
  assert.ok(Math.abs((m.frame.yard.supply.x-startX)*side+3.83)<.001)
  const area=west?'Приёмка':'Склад'
  assert.equal(m.frame.yard.points[1].name,area)
  assert.equal(m.me.zone,17)
  assert.equal(m.scene.goal,'yard')
  assert.ok(m.scene.blocks.length>100)
  assert.ok(await a.js('document.getElementById("hud").hidden'))
  await a.shot('yard-web-welcome',240)
  await a.click('[data-action="play"]')
  await a.wait('document.getElementById("pause").hidden')
  await a.shot('yard-web-arrival',500)
  await tap('KeyH')
  await a.wait('!document.querySelector("#yard17").getClientRects().length')
  await tap('KeyH')
  await a.wait('document.querySelector("#yard17").getClientRects().length')
  if(orders){
    try{
      assert.ok(player,'--orders requires --unity')
      const {checkOrders}=await import('./yard-orders.mjs')
      unity=start('shift')
      await checkOrders({a,m,tap,screen,side,startX,until,check,restart})
      await until(()=>m.frame.players.length===1 && unity.proc.exitCode!=null,'independent exit from shift')
      assert.equal(await unity.done,0)
      assert.ok(captures.every(name=>existsSync(screen(name))),'missing shift proof')
      return
    }finally{
      await stop()
      assert.deepEqual(faults,[],'Unity shift log must be clean: '+faults.join(', '))
    }
  }
  assert.ok(m.self.jacket && m.self.backpack && !m.self.foreman)
  const contents=()=>[m.frame.yard.supply.lamps,m.frame.yard.supply.wire,m.frame.yard.supply.bolts]
  const expected=contents()
  assert.ok(expected[0]>=1 && expected[0]<=2 && expected[1]===1 && expected[2]>=2 && expected[2]<=4)
  await tap('KeyN')
  await until(()=>m.self.foreman,'browser selects site foreman')
  await tap('KeyJ')
  await until(()=>m.self.jacket===false && m.self.backpack,'browser removes coat')
  await tap('KeyB')
  await until(()=>m.self.backpack===false && !m.self.jacket,'browser removes backpack')
  await tap('KeyB')
  await until(()=>m.self.backpack && !m.self.jacket,'browser restores backpack')
  console.log('PASS browser controls for both outfit slots')
  await tap('KeyF')
  await until(()=>m.self?.wave>0,'wave from browser')
  try{
    if(player){
      unity=start('client')
      await check(()=>m.frame.players.length===2 && m.ally?.id>0,'second client connected',26000)
      unityId=m.ally.id
      assert.notEqual(unityId,m.id)
      assert.ok(m.ally.foreman && m.ally.jacket && m.ally.backpack && !m.self.jacket && m.self.backpack)
      await check(()=>m.ally?.wave>0,'Unity gesture in browser')
      await a.shot('yard-web-unity',670)
      await check(()=>existsSync(screen('meeting')),'Unity sees other player')
      await check(()=>!m.ally.foreman && !m.ally.jacket && !m.ally.backpack,'Unity switches worker and removes jacket and bag')
      await a.shot('yard-web-shirt',175)
      await check(()=>m.ally.jacket && !m.ally.backpack && existsSync(screen('outfit')),'Unity restores only the jacket')
      assert.ok(!m.self.jacket && m.self.backpack)
      console.log('PASS Edge sees the Unity partner and wave')
    }
    const hold=async(key,fn,message)=>{
      try{
        await a.key(key,true)
        await until(fn,message,11000)
      }finally{await a.key(key,false)}
      await delay(165)
    }
    if(m.order)await hold('KeyW',()=>m.self.z<=86.4,'pass the new checkpoint console')
    await hold(west?'KeyD':'KeyA',()=>(m.self.x-startX)*side<=-3.55,'approach drums from the south')
    await hold('KeyW',()=>m.self.z<=72.84,'reach supply box')
    await hold('ArrowDown',()=>m.self.pitch<-.59,'look at case')
    await a.wait('document.getElementById("yard17-prompt").textContent.includes("Открыть ящик")')
    await tap('KeyE')
    await until(()=>m.frame.yard.supply.open && m.frame.yard.supply.revision===1,'open case through browser')
    await a.wait('document.getElementById("yard17-prompt").textContent.includes("Болты")')
    assert.equal(m.frame.yard.supply.by,m.self.id)
    await a.shot('yard-web-case',590)
    await hold('ArrowUp',()=>m.self.pitch>=-.08,'level camera')
    await hold(west?'KeyA':'KeyD',()=>(m.self.x-startX)*side>=-.21,'return to access road')
    console.log('PASS Edge chose a second character and opened the supply box',expected)
    await a.key('ShiftLeft',true)
    try {
      await a.key('KeyW',true)
      await until(()=>m.self?.z<61.9,'arrive at the yard gate',12500)
    } finally { await a.key('KeyW',false);await a.key('ShiftLeft',false) }
    await delay(200)
    assert.ok(Math.abs(m.self.z-60.9)<2.2)
    await tap('KeyE')
    await until(()=>m.frame.yard.points[0].by===m.id,'shared gate mark')
    await a.shot('yard-web-gate',250)
    const {id,x,z}=m.self
    console.log('PASS Edge entered yard, waved and checked gate',id, x,z)
    if(player){
      await check(()=>m.frame.yard.supply.open && m.frame.yard.supply.revision===3 &&
        existsSync(screen('supply-stock')),'Unity closed and reopened the same box using both models',18000)
      assert.equal(m.frame.yard.supply.by,unityId)
      assert.ok(existsSync(screen('reach')))
      assert.deepEqual(contents(),expected)
      await check(()=>m.frame.yard.points[1].by===unityId && existsSync(screen('depot')),'Unity marked '+area,29000)
      assert.equal(m.self.z,z)
      assert.equal(m.ally.area,area)
      assert.equal(m.self.area,'Ворота')
      await a.wait('document.querySelector("#yard17-members").textContent.includes('+JSON.stringify(area)+')')
      console.log('PASS markers and live areas attributed to different clients')
    }
    await delay(1150)
    const prior=m.logins
    await restart()
    const restarted=Date.now()
    await until(()=>m.logins>prior && m.lastFrame>restarted && m.frame.yard.points[0].by===id && m.self.id===id,'same persisted profile after restart',16000)
    assert.equal(m.self.x,x)
    assert.equal(m.self.z,z)
    assert.ok(m.self.foreman && !m.self.jacket && m.self.backpack)
    assert.deepEqual(contents(),expected)
    assert.equal(m.frame.yard.supply.open,true)
    assert.equal(m.frame.yard.supply.revision,player?3:1)
    assert.equal(m.frame.yard.supply.by,0)
    console.log('PASS server restart preserves the browser player and joint round')
    if(!player)return
    await check(()=>m.ally?.id===unityId && m.frame.yard.points[1].by===unityId,'Unity resumes after server restart')
    const depot=m.frame.yard.points[1]
    assert.ok(Math.abs(m.ally.x-depot.x)<.1 && Math.abs(m.ally.z-depot.z)<.1)
    assert.ok(!m.ally.foreman && m.ally.jacket && !m.ally.backpack)
    console.log('PASS both characters, outfits, lid, stock and identities survived the restart')
    await check(()=>m.frame.yard.points[2].by===unityId,'Unity climbs stairs and marks landing',41000)
    assert.ok(Math.abs(m.ally.y-2.371)<.01)
    assert.equal(m.ally.area,'Площадка')
    await a.wait('document.querySelector("#yard17-members").textContent.includes("Площадка")')
    assert.deepEqual(m.frame.yard.points.map(p=>p.by),[id,unityId,unityId])
    await check(()=>existsSync(screen('landing')),'upper deck screenshot')
    if(!await a.js('document.getElementById("pause").hidden'))await a.click('[data-action="play"]')
    await a.shot('yard-web-finished',300)
    await tap('KeyR')
    await until(()=>m.frame.yard.round===2 && m.frame.yard.points.every(p=>!p.by),'browser advances round')
    assert.deepEqual(contents(),expected)
    assert.equal(m.frame.yard.supply.revision,3)
    await until(()=>m.frame.players.length===1 && unity.proc.exitCode!=null,'independent browser remains in game')
    assert.equal(await unity.done,0)
    await stop()
    unity=start('relaunch')
    await check(()=>m.ally?.id===unityId && m.ally.y>2.36,'new Unity process with saved profile')
    assert.ok(m.ally.jacket && !m.ally.backpack)
    await until(()=>m.frame.players.length===1 && unity.proc.exitCode!=null,'Unity relaunch ended')
    assert.equal(await unity.done,0)
    assert.equal(m.self.id,id)
    assert.equal(m.frame.yard.round,2)
    assert.ok(captures.every(name=>existsSync(screen(name))))
    console.log('PASS full 3/3 round, independent exit, new round and Unity relaunch retain both players')
  }finally{
    await stop()
    assert.deepEqual(faults,[],'Unity player log must be clean: '+faults.join(', '))
  }
}
