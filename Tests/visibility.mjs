import assert from 'node:assert/strict'
import {visibleRooms,groupInstances,bit,room,contains} from '../Client/visibility.js'
import {scale,matrix,translate} from '../Client/math.js'

const bay=(id,x,z)=>({id,points:[{x,z},{x:x+10,z},{x:x+10,z:z+10},{x,z:z+10}]})
const scene={width:76,depth:80,bays:[bay(1,0,0),bay(2,10,0),bay(3,20,0),bay(4,30,0),bay(6,10,10)],
  passages:[
  {id:1,a:1,b:2,x:10,z:5,span:3,vertical:true},
  {id:2,a:2,b:3,x:20,z:5,span:3,vertical:true},
  {id:3,a:2,b:6,x:15,z:10,span:3,vertical:false},
  {id:4,a:3,b:4,x:30,z:5,span:3,vertical:true,release:4}
]}
const visible=(x,z,gates=[])=>visibleRooms(scene,[x,1.55,z],gates)
assert.equal(visible(5,5),bit(1)|bit(2)|bit(3))
assert.equal(visible(5,5,[4]),bit(1)|bit(2)|bit(3)|bit(4))
assert.equal(visible(35,5,[4]),bit(1)|bit(2)|bit(3)|bit(4))
assert.equal(visible(35,5),bit(4))
assert.ok(visible(10,5)&bit(2))
assert.ok(visible(10,5)&bit(1))
assert.ok(visible(15,15)&bit(2))
assert.equal(visibleRooms({passages:[]},[8,1,8],[]),-1)
const exterior=bit(11)|bit(12)|bit(13)|bit(14)
scene.passages.push({id:5,a:4,b:12,x:40,z:5,span:3.2,vertical:true})
assert.equal(visible(35,5),bit(4)|exterior)
assert.equal(visible(72,35),bit(4)|exterior)
assert.ok(visible(55,5,[4])&bit(1))
assert.equal(room({x:67,z:12},scene),12)
assert.equal(room({x:33,z:74},scene),13)
assert.equal(room({x:6,z:31},scene),11)
assert.equal(room({x:42,z:3},scene),14)
assert.equal(room({x:17,z:24},{width:30,bays:[]}),8)
const corners=[[9,36],[19,36],[19,48],[12,48],[9,45]].map(([x,z])=>({x,z}))
assert.ok(contains(corners,14,42))
assert.ok(!contains(corners,9.3,47.5))
const item=(x,z,w,d)=>[...matrix(translate(x,1,z),scale(w,1,d)),1,1,1,0]
const groups=groupInstances([...item(10,5,1,1),...item(25,5,2,2),...item(20,20,40,40)],scene)
assert.deepEqual(groups.map(g=>g.mask),[3|exterior,4,exterior|15|bit(6)])
console.log('PASS  Aligned doorways, hidden aisle, gates, thresholds, chamfer, all courtyard sectors and legacy maps')
