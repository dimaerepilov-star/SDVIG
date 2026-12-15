// Cross-client acceptance. Edge runs dispatch, the Unity player walks using normal inputs.
import {route,solve} from './sorting.mjs'
import {spawn} from 'node:child_process'
import {mkdirSync,existsSync,readFileSync,copyFileSync,readdirSync,writeFileSync} from 'node:fs'
import {join,resolve} from 'node:path'
import {setTimeout as delay} from 'node:timers/promises'
import assert from 'node:assert/strict'

export async function checkYard({tab,until,port,work,output,keepShots=true,restart}){
  const binary=process.argv.find(arg=>arg.startsWith('--unity='))?.slice(8)
  assert.ok(binary && existsSync(binary),'--unity=.../SdvigYard.exe')
  const a=await tab(1440,900)
  await a.wait('document.getElementById("loading").hidden')
  await a.click('[data-tab=jobs]')
  await a.click('[data-goal=sorting] [data-action=accept]')
  await a.wait('!!document.querySelector("[data-action=console]")')
  await a.click('[data-action=console]')
  await a.wait('document.querySelector("#sorting").open')
  const m=a.meter,map=m.sorting,baseId=m.id
  const proof=join(work,'CampaignProof'),log=join(work,'pair.log')
  mkdirSync(proof)
  const trails=[]
  const gate={x:map.startX,z:map.startZ}
  let pos=gate
  for(const line of [...map.lines,null]){
    const end=line?{x:line.x,z:line.z+2}:gate
    const path=route(map,pos,end)
    trails.push({id:line?.id??0,points:path.map(p=>({x:p.x,y:p.z}))})
    pos=end
  }
  writeFileSync(join(proof,'route.json'),JSON.stringify({trails}))
  const child=spawn(resolve(binary),['-yardServer','127.0.0.1:'+port,'-campaignTest','pair','-screen-fullscreen','0',
    '-screen-width','1600','-screen-height','900','-logFile',log],{stdio:'ignore'})
  const done=new Promise(res=>child.once('exit',res))
  let count=0
  function read(){
    const rows=existsSync(log)?readFileSync(log,'utf8').split(/\r?\n/).filter(x=>/\[Campaign\]|Exception:|GUI Error:|\[YardNet\] Invalid|[Ss]erialization depth limit/.test(x)):[]
    for(const r of rows.slice(count))console.log(r.slice(0,240))
    count=rows.length
    return rows
  }
  const wait=(test,label,ms=45000)=>until(()=>{
    const rows=read()
    assert.ok(!rows.some(x=>/FAIL|Exception:|GUI Error:|Invalid|[Ss]erialization depth limit/.test(x)),'Unity error')
    if(test(rows))return true
    assert.equal(child.exitCode,null,'Unity exited during '+label)
    return false
  },label,ms)
  const shot=name=>wait(()=>existsSync(join(proof,name+'.png')),name,59000)
  try{
    await wait(()=>m.team?.some(p=>p.zone===map.id),'independent surface')
    const partner=m.team.find(p=>p.zone===map.id)
    assert.notEqual(partner.id,baseId)
    await a.wait('document.getElementById("crew-rooms").textContent.includes("'+partner.name+'")')
    await shot('station-1')
    await a.shot('remote-crew',230)
    await solve(a)
    await shot('running-1')
    await until(()=>m.sorting.count===1,'first machine started')
    console.log('PASS Unity followed Edge panel, dispatcher stayed at base')
    await delay(1450)
    const logins=m.logins
    await restart()
    await wait(()=>m.logins>logins && m.id===baseId && m.sorting.count===1 && m.team.some(p=>p.id===partner.id && p.zone===map.id),'two profiles after restart',23000)
    await shot('reconnected')
    if(!await a.js('document.getElementById("sorting").open')){
      await a.click('[data-tab=jobs]')
      await a.click('[data-action=console]')
    }
    await a.wait('document.querySelector("#sorting").open')
    await shot('running-2')
    await wait(()=>m.sorting.count===2,'on-site changes')
    await a.click('[data-line="3"]')
    await solve(a)
    await a.shot('remote-ready',120)
    await shot('running-3')
    await wait(()=>m.me.progress.wins===1 && m.me.zone===0 && m.sorting.id!==map.id,'credit for dispatcher')
    assert.equal(m.alloy,map.reward)
    console.log('PASS team changed roles, shared credit',m.alloy)
    await shot('materials')
    await wait(()=>child.exitCode!=null,'Unity exit',19000)
    assert.equal(await done,0)
    assert.ok(read().includes('[Campaign] complete'))
    await until(()=>m.team.every(p=>p.id!==partner.id),'independent departure')
    // The route can also cross automatically collected supplies.
    assert.ok(m.beforeUpgrade>=map.reward)
    assert.equal(m.level,m.beforeUpgrade>=15?1:0)
    assert.equal(m.alloy,m.beforeUpgrade-m.level*15)
    console.log('PASS Unity + Edge, three lines, restart, server still running')
  }finally{
    if(child.exitCode==null && !child.killed)child.kill()
    await done
    read()
    if(keepShots){
      for(const file of readdirSync(proof))if(file.endsWith('.png'))copyFileSync(join(proof,file),join(output,file))
    }
    if(existsSync(log))copyFileSync(log,join(output,'unity.log'))
  }
}
