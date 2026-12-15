// Exercise the embedded 0.6 district renderer alone, on the same camera path as YardCompare.
import {readFileSync} from 'node:fs'
import {setTimeout as delay} from 'node:timers/promises'
import assert from 'node:assert/strict'

async function setup(route){
  const [{Renderer,Batch},{buildScene},{lighting},{matrix,perspective,look},{visibleRooms,bit},{shutterPanel},{worldFov}]=
    await Promise.all(['render','site','environment','math','visibility','factory','kaskad'].map(name=>import('/'+name+'.js')))
  if(worldFov!==route.verticalFov)throw Error('0.6 FOV changed')
  const surface=document.createElement('canvas')
  surface.style.display='block'
  document.body.style='margin:0;overflow:hidden'
  document.body.replaceChildren(surface)
  const renderer=new Renderer(surface),gl=renderer.gl
  renderer.resize(route.width,route.height,1)
  const info=gl.getExtension('WEBGL_debug_renderer_info')
  const projection=perspective(worldFov,route.width/route.height,.04,215)
  const tick=()=>new Promise(done=>requestAnimationFrame(done))
  let scene
  window.setScene=m=>{
    scene=m
    renderer.uploadScene(buildScene(m),m,lighting(m))
  }
  function draw(x,y,z,heading,pitch){
    const eye=[scene.startX+x,y,scene.startZ-z],yaw=heading*Math.PI/180,p=-pitch*Math.PI/180
    const dir=[Math.sin(yaw)*Math.cos(p),Math.sin(p),-Math.cos(yaw)*Math.cos(p)]
    const vp=matrix(projection,look(eye,eye.map((v,i)=>v+dir[i])))
    const visible=visibleRooms(scene,eye,[])
    renderer.showRooms(visible)
    const dynamic=new Batch()
    for(const d of scene.passages)if(d.release&&(visible&(bit(d.a)|bit(d.b))))shutterPanel(dynamic,d,0)
    renderer.draw(dynamic,vp,eye,1,scene.theme==='amber'?'8f7e68':'758084')
  }
  window.position=async v=>{
    const side=scene.seed===17005?-1:1
    for(let i=0;i<4;i++){
      await tick()
      draw(side*v.x,v.y,v.z,side*v.heading,v.pitch)
    }
    await tick()
    if(gl.isContextLost() || gl.getError()!==gl.NO_ERROR)throw Error('WebGL view failed')
    return Date.now()
  }
  const drive=t=>draw(0,route.eye,route.distance*.5*(1-Math.cos(2*Math.PI*t/route.cycle)),0,route.pitch)
  window.measureRoute=async()=>{
    const now=()=>performance.now()
    let t=now()
    while(now()-t<route.warmup*1000){
      drive((now()-t)/1000)
      await tick()
    }
    const from=Date.now(),runs=[]
    for(let i=0;i<route.passes;i++){
      const timings=[]
      t=now()
      let elapsed=0
      while(elapsed<route.seconds*1000){
        drive(elapsed/1000)
        await tick()
        const previous=elapsed
        elapsed=now()-t
        timings.push(elapsed-previous)
      }
      runs.push({timings,elapsed})
    }
    const to=Date.now()
    if(gl.isContextLost() || gl.getError()!==gl.NO_ERROR)throw Error('WebGL route failed')
    return {from,to,runs:runs.map(({timings,elapsed})=>{
      timings.sort((a,b)=>a-b)
      const n=timings.length,q=p=>timings[Math.ceil(p*n)-1].toFixed(3)
      return [n,elapsed.toFixed(2),(1000*n/elapsed).toFixed(2),q(.5),q(.95),q(.99)]
    })}
  }
  return {gpu:info?gl.getParameter(info.UNMASKED_RENDERER_WEBGL):gl.getParameter(gl.RENDERER),
    width:gl.drawingBufferWidth,height:gl.drawingBufferHeight}
}

export async function compareYard({tab,call,launched,measure}){
  const route=JSON.parse(readFileSync(new URL('./yard-view.json',import.meta.url)))
  const a=await tab(route.width,route.height)
  const result=await a.js('('+setup.toString()+')('+JSON.stringify(route)+')')
  assert.equal(result.width,route.width)
  assert.equal(result.height,route.height)
  console.log('[Yard17] PASS comparison',result.width+'x'+result.height)
  for(const seed of [17002,17005]){
    const scene=JSON.parse(readFileSync('.local/yard-check/classic-'+seed+'.json'))
    assert.equal(scene.seed,seed)
    await a.js('setScene('+JSON.stringify(scene)+')')
    if(seed===17002){
      const first=await a.js('position('+JSON.stringify({x:0,y:route.eye,z:0,heading:0,pitch:route.pitch})+')')
      console.log('[Yard17] launched',launched)
      console.log('[Yard17] first',first,'/',result.gpu)
      if(measure){
        assert.doesNotMatch(result.gpu,/swiftshader|software|llvmpipe/i,'Hardware acceleration required for the comparison')
        const {processInfo}=await call('SystemInfo.getProcessInfo')
        console.log('[Yard17] ids',processInfo.map(p=>p.id).join(' '))
        await a.js('measureRoute().then(r=>window.results=r,e=>window.results={error:String(e)});true')
        let stats
        const deadline=Date.now()+(route.seconds*route.passes+route.warmup+45)*1000
        while(Date.now()<deadline && !(stats=await a.js('window.results')))await delay(1500)
        assert.ok(stats && !stats.error,stats?.error||'Measurement timed out')
        console.log('[Yard17] interval',stats.from,stats.to)
        for(const run of stats.runs)console.log('[Yard17] timing',...run)
      }
    }
    for(const view of route.views){
      await a.js('position('+JSON.stringify(view)+')')
      await a.shot('web-'+seed+'-'+view.name,80)
    }
  }
  console.log('[Yard17] comparison complete')
}
