// The server interpolates the same one-metre triangles. All stair cut-outs
// are inside buildings, whose split slabs replace the land mesh completely.
export function terrainMesh(m){
  const {hills,buildings}=m.district, w=m.width,d=m.depth;
  const stride=w+1,rows=new Float32Array(stride*(d+1));
  rows.fill(-.066);
  for(const h of hills)for(let z=Math.max(0,h.z-h.rz);z<=Math.min(d,h.z+h.rz);z++)
    for(let x=Math.max(0,h.x-h.rx);x<=Math.min(w,h.x+h.rx);x++){
      const t=1-((x-h.x)/h.rx)**2-((z-h.z)/h.rz)**2;
      if(t>0)rows[z*stride+x]=t*t*h.rise;
    }
  const data=new Float32Array(w*d*36);
  let i=0;
  function vertex(x,y,z,nx,ny,nz){
    data[i++]=x;data[i++]=y;data[i++]=z;data[i++]=nx;data[i++]=ny;data[i++]=nz;
  }
  function triangle(x,z,sign,a,b,c){
    const u=(a-c)*sign,v=(a-b)*sign,s=1/Math.sqrt(1+u*u+v*v);
    vertex(x,a,z,u*s,s,v*s);vertex(x,b,z+sign,u*s,s,v*s);vertex(x+sign,c,z,u*s,s,v*s);
  }
  for(let z=0;z<d;z++)for(let x=0;x<w;x++){
    if(buildings.some(b=>x>=b.x1&&x<b.x2&&z>=b.z1&&z<b.z2))continue;
    const k=x+z*stride;
    triangle(x,z,1,rows[k],rows[k+stride],rows[k+1]);
    triangle(x+1,z+1,-1,rows[k+stride+1],rows[k+1],rows[k+stride]);
  }
  return data.subarray(0,i);
}

export function landscape(g,m,random){
  g.terrain=terrainMesh(m);
  g.at('land',0,0,0,1,1,1,'808250',15);
  g.at('block',m.width/2,-5.22,m.depth/2,300,.48,300,'767b50',15);
  for(const {x1,z1,x2,z2} of m.district.roads){
    const w=x2-x1,d=z2-z1,x=(x1+x2)/2,z=(z1+z2)/2;
    g.at('block',x,-.104,z,w,.16,d,'848173',8);
    if(w>6)for(let px=x1+1.5;px<x2-1;px+=4.5)g.at('block',px,-.014,z,2,.014,.1,'dbca9b',8);
    if(d>6)for(let pz=z1+1.5;pz<z2-1;pz+=4.5)g.at('block',x,-.014,pz,.1,.014,2,'dbca9b',8);
  }
  for(const h of m.district.hills){
    for(let k=0;k<88;k++){
      const a=random()*Math.PI*2,r=Math.sqrt(random()*.96);
      if(r<.21)continue;
      const x=h.x+Math.cos(a)*h.rx*r,z=h.z+Math.sin(a)*h.rz*r;
      if(z<1||x<1||x>m.width-1||z>m.depth-1)continue;
      const y=(1-r*r)**2*h.rise;
      if(k%3===0)g.at('canopy',x,y+.07,z,1.3,.52+random()*.81,1.1,k%2?'788041':'53643a',15);
      else g.at('cone',x,y+.16,z,.36,.45+random()*.53,.31,k%2?'aa9b55':'7b8a4c',15);
    }
  }
}
