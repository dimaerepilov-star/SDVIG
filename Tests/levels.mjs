import assert from 'node:assert/strict'
import {levelOf,locationName,shownBlock,shownStair} from '../Client/levels.js'
import {terrainMesh} from '../Client/terrain.js'
import {visibleRooms,room,bit,groupInstances} from '../Client/visibility.js'
import {translate} from '../Client/math.js'

const office={x1:10,z1:36,x2:32,z2:60,kind:'dispatch'}
const stairs=[
  {x1:14,z1:48,x2:22,z2:52,from:0,to:-4,alongX:true},
  {x1:14,z1:40,x2:25,z2:44,from:5.21,to:0,alongX:true},
  {x1:23,z1:54,x2:30,z2:58,from:5.21,to:9.21,alongX:true}
]
const scene={width:144,depth:120,
  bays:[{id:1,points:[{x:54,z:40},{x:70,z:40},{x:70,z:54},{x:54,z:54}]}],
  passages:[{a:1,b:2,x:70,z:47,vertical:true,span:3}],
  district:{stairs,offsetX:34,offsetZ:16,buildings:[office],hills:[{x:18,z:88,rx:17,rz:21,rise:6.25}],
    decks:[{kind:'bridge',x1:32,z1:40,x2:54,z2:44,y:5.21}]}}
for(const [x,y,z,level,label] of [
  [20,0,45,0,'Диспетчерская · 1 эт.'],[20,5.21,45,1,'Диспетчерская · 2 эт.'],
  [20,9.21,45,2,'Диспетчерская · терраса'],[18,-2,50,-1,'Спуск в подвал'],
  [72,-4,50,-1,'Развилка'],[80,-4,50,-1,'Подвал · восток'],[72,-4,27,-1,'Северный тоннель'],
  [18,6.25,88,0,'Западный холм'],[43,5.21,42,1,'Западный мост'],[60,5.21,42,1,'Крыша · 01']
]){
  const p={x,y,z}
  assert.equal(levelOf(p,scene),level)
  assert.equal(locationName(p,scene),label)
}
assert.equal(room({x:40,z:50},scene),11)
assert.equal(room({x:104,z:50},scene),12)
const layers=[-1,0,1,2]
for(const [i,s] of stairs.entries())assert.deepEqual(layers.filter(l=>shownStair(s,l)),[i-1,i])
for(const [y,level] of [[-4,-1],[0,0],[5.21,1],[9.21,2]])
  assert.deepEqual(layers.filter(l=>shownBlock({y,crate:true},l)),[level])
assert.ok(shownBlock({y:6.1,prop:'tree'},0))
for(const y of [-2.45,6.76]){
  const mask=visibleRooms(scene,[60,y,50],[])
  assert.ok(mask&bit(11))
  const item=[...translate(60,y,50),1,1,1,0]
  assert.ok(groupInstances(item,scene)[0].mask&mask)
}
assert.equal(visibleRooms(scene,[60,1.55,50],[])&bit(11),0)
const vertices=terrainMesh(scene)
assert.equal(vertices.length,(scene.width*scene.depth-22*24)*36)
for(let i=0;i<vertices.length;i+=6){
  const [x,y,z,u,v,w]=vertices.subarray(i,i+6)
  assert.ok(x<=10||x>=32||z<=36||z>=60)
  const t=Math.max(0,1-((x-18)/17)**2-((z-88)/21)**2)
  assert.ok(Math.abs(y-6.25*t*t)<.067)
  assert.ok(v>0&&Math.abs(Math.hypot(u,v,w)-1)<1e-6)
}
console.log('PASS  Layer selection, crew names, stair links, culling, terrain triangles, normals and floor openings')
