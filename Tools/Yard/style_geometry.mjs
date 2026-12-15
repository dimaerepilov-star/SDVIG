// Shallow bevels on irregular 2D artwork. Triangulate concave faces before
// extrusion and keep shared copies of each closed outline in the shape table.
const cross=([x,y],[u,v],[a,b])=>(u-x)*(b-y)-(v-y)*(a-x)
const length=([x,y],[u,v])=>Math.hypot(u-x,v-y)
const eps=1e-9
function triangulate(points) {
  const loop=points.map((_,i)=>i),triangles=[]
  while(loop.length>3){
    const index=loop.findIndex((b,i)=>{
      const a=loop[(i+loop.length-1)%loop.length],c=loop[(i+1)%loop.length]
      const A=points[a],B=points[b],C=points[c]
      if(cross(A,B,C)<eps)return false
      return !loop.some(k=>k!==a && k!==b && k!==c &&
        cross(A,B,points[k])>=-eps && cross(B,C,points[k])>=-eps && cross(C,A,points[k])>=-eps)
    })
    if(index<0)throw Error('Invalid outline '+JSON.stringify(points))
    triangles.push([loop[(index+loop.length-1)%loop.length],loop[index],loop[(index+1)%loop.length]])
    loop.splice(index,1)
  }
  triangles.push(loop)
  return triangles
}
function solid(profile,depth){
  const p=profile.filter((v,i)=>length(v,profile[(i+profile.length-1)%profile.length])>eps)
  const n=p.length,faces=[]
  if(n<3 || depth<=0)throw Error('Empty profile')
  if(p.reduce((a,v,i)=>a+cross([0,0],v,p[(i+1)%n]),0)<0)p.reverse()
  const indices=triangulate(p)
  const b=Math.min(.022,depth*.19,...p.map((v,i)=>length(v,p[(i+1)%n])*.1))
  const normals=p.map(([x,y],i)=>{
    const [u,v]=p[(i+1)%n],d=Math.hypot(x-u,y-v)
    return [(y-v)/d,(u-x)/d]
  })
  const inner=p.map(([x,y],i)=>{
    const [u,v]=normals[(i+n-1)%n],[a,c]=normals[i]
    const k=b/Math.max(.75,1+u*a+v*c)
    return [x+(u+a)*k,y+(v+c)*k]
  })
  const inset=indices.every(([a,b,c])=>cross(inner[a],inner[b],inner[c])>eps)?inner:p
  function tri(a,b,c){
    const [x,y,z]=b.map((v,i)=>v-a[i]),[u,v,w]=c.map((v,i)=>v-a[i])
    const axis=[y*w-z*v,z*u-x*w,x*v-y*u],size=Math.hypot(...axis)
    if(size<eps)return
    const normal=axis.map(k=>k/size)
    faces.push(...a,...normal,...b,...normal,...c,...normal)
  }
  const quad=(a,b,c,d)=>{tri(a,b,c);tri(a,c,d)}
  const edge=(i,s)=>[...p[i],s*(depth*.5-b)]
  const top=(i,s)=>[...inset[i],s*depth*.5]
  for(let i=0;i<n;i++){
    const j=(i+1)%n
    quad(edge(i,-1),edge(j,-1),edge(j,1),edge(i,1))
    quad(edge(i,1),edge(j,1),top(j,1),top(i,1))
    quad(edge(j,-1),edge(i,-1),top(i,-1),top(j,-1))
  }
  for(const [a,b,c] of indices){
    tri(top(a,1),top(b,1),top(c,1))
    tri(top(c,-1),top(b,-1),top(a,-1))
  }
  return faces
}

export function panels(primitives){
  const profiles=new Map()
  return function(points,z,depth,color){
    const shape=JSON.stringify([points,depth])
    if(!profiles.has(shape)){
      const id='panel'+profiles.size
      primitives[id]=solid(points,depth)
      profiles.set(shape,id)
    }
    this.at(profiles.get(shape),0,0,z,1,1,1,color)
  }
}
