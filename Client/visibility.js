export function contains(points,x,z){
  let inside=false;
  for(let i=0,j=points.length-1;i<points.length;j=i++){
    const a=points[i],b=points[j];
    if((a.z>z)!==(b.z>z) && x<(b.x-a.x)*(z-a.z)/(b.z-a.z)+a.x)inside=!inside;
  }
  return inside;
}

export function room({x,z},scene){
  if(!scene.bays.length)return Math.floor(z/10)*Math.floor(scene.width/10)+Math.floor(x/10)+1;
  for(const bay of scene.bays)if(contains(bay.points,x,z))return bay.id;
  if(scene.district){x-=scene.district.offsetX;z-=scene.district.offsetZ;}
  return z<=7?14:z>=52?13:x<15?11:x>61?12:z<25?14:13;
}

// Yard labels are navigation aids. All exterior areas have an uninterrupted view of each other.
const area=id=>Math.min(id,11);
const exterior=0b1111<<10;

// An open doorway bounds the directions in which the next bay can be seen.
// Carry their intersection forward so two aligned openings also reveal the third room.
const tau=2*Math.PI;
const wrap=t=>Math.atan2(Math.sin(t),Math.cos(t));
export const bit=id=>1<<(id-1);
export function visibleRooms(scene,eye,openGates){
  if(!scene.passages.length)return -1;
  const [x,,z]=eye;
  const start=scene.district&&(eye[1]>5||eye[1]<.35)?11:area(room({x,z},scene));
  let visible=0;
  function walk(id,low,high,path){
    const current=bit(id);
    visible|=id===11?exterior:current;path|=current;
    for(const door of scene.passages){
      if(area(door.a)!==id&&area(door.b)!==id)continue;
      if(door.release&&!openGates.includes(door.id))continue;
      const next=area(door.a)===id?area(door.b):area(door.a);
      if(path&bit(next))continue;
      const dx=door.x-x,dz=door.z-z,w=door.span/2+.24;
      // The viewpoint may be exactly on the threshold during interpolation.
      if(Math.abs(door.vertical?dx:dz)<.32&&Math.abs(door.vertical?dz:dx)<w){
        walk(next,low,high,path);
        continue;
      }
      const u=door.vertical?0:w,v=door.vertical?w:0;
      const a=Math.atan2(dz+v,dx+u),b=a+wrap(Math.atan2(dz-v,dx-u)-a);
      const shift=tau*Math.round((low+high-a-b)/(2*tau));
      for(const offset of [shift-tau,shift,shift+tau]){
        const left=Math.max(low,Math.min(a,b)+offset);
        const right=Math.min(high,Math.max(a,b)+offset);
        if(left<=right)walk(next,left,right,path);
      }
    }
  }
  walk(start,-Math.PI,Math.PI,0);
  return visible;
}

// Include geometry touching either side of a boundary, especially door frames and long beams.
export function groupInstances(data,map){
  const groups=new Map();
  const bounds=map.bays.filter(b=>b.points.length).map(b=>{
    const xs=b.points.map(p=>p.x),zs=b.points.map(p=>p.z);
    return {...b,x0:Math.min(...xs),x1:Math.max(...xs),z0:Math.min(...zs),z1:Math.max(...zs)};
  });
  for(let i=0;i<data.length;i+=20){
    const x=data[i+12],z=data[i+14];
    const w=.5*(Math.abs(data[i])+Math.abs(data[i+4])+Math.abs(data[i+8]))+.06;
    const d=.5*(Math.abs(data[i+2])+Math.abs(data[i+6])+Math.abs(data[i+10]))+.06;
    let mask=0,indoor=false;
    for(const b of bounds){
      if(x+w<b.x0||x-w>b.x1||z+d<b.z0||z-d>b.z1)continue;
      mask|=bit(b.id);
      if(data[i+13]<5 && data[i+13]>=-.1 && contains(b.points,x-w,z-d)&&contains(b.points,x+w,z-d)&&
        contains(b.points,x-w,z+d)&&contains(b.points,x+w,z+d))indoor=true;
    }
    if(!indoor)mask|=exterior;
    if(!groups.has(mask))groups.set(mask,[]);
    const rows=groups.get(mask);
    for(let j=0;j<20;j++)rows.push(data[i+j]);
  }
  return Array.from(groups,([mask,rows])=>({mask,rows:new Float32Array(rows)}));
}
