export const PI = Math.PI, rad = PI / 180;
export const clamp = (x, a, b) => Math.min(b, Math.max(a, x));
export const mix = (a, b, t) => a + (b-a)*t;
export const add = (a, b) => [a[0]+b[0], a[1]+b[1], a[2]+b[2]];
export const sub = (a, b) => [a[0]-b[0], a[1]-b[1], a[2]-b[2]];
export const mul = (a, k) => [a[0]*k, a[1]*k, a[2]*k];
export const unit = a => mul(a, 1/(Math.hypot(...a) || 1));
export const dot = (a,b) => a[0]*b[0]+a[1]*b[1]+a[2]*b[2];
export const cross = (a,b) => [a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];

// Column-major matrices. The camera looks along its local negative Z.
export const identity = [1,0,0,0, 0,1,0,0, 0,0,1,0, 0,0,0,1];
export const translate = (x,y,z) => [1,0,0,0, 0,1,0,0, 0,0,1,0, x,y,z,1];
export const scale = (x,y,z) => [x,0,0,0, 0,y,0,0, 0,0,z,0, 0,0,0,1];
export function rx(t) {
  const c=Math.cos(t),s=Math.sin(t);
  return [1,0,0,0, 0,c,s,0, 0,-s,c,0, 0,0,0,1];
}
export function ry(t) {
  const c=Math.cos(t),s=Math.sin(t);
  return [c,0,-s,0, 0,1,0,0, s,0,c,0, 0,0,0,1];
}
export function rz(t) {
  const c=Math.cos(t),s=Math.sin(t);
  return [c,s,0,0, -s,c,0,0, 0,0,1,0, 0,0,0,1];
}
export function product(a,b) {
  const out = Array(16);
  for(let i=0;i<16;i+=4) for(let j=0;j<4;j++)
    out[i+j]=a[j]*b[i]+a[j+4]*b[i+1]+a[j+8]*b[i+2]+a[j+12]*b[i+3];
  return out;
}
export const matrix = (...items) => items.reduce(product);
export function perspective(fov, aspect, near=.04, far=85) {
  const f=1/Math.tan(fov/2);
  return [f/aspect,0,0,0, 0,f,0,0, 0,0,(far+near)/(near-far),-1, 0,0,2*far*near/(near-far),0];
}
export function look(eye, target) {
  const z = unit(sub(eye,target)), x = unit(cross([0,1,0],z)), y = cross(z,x);
  return [x[0],y[0],z[0],0,x[1],y[1],z[1],0,x[2],y[2],z[2],0,-dot(x,eye),-dot(y,eye),-dot(z,eye),1];
}
export function project(m,[x,y,z]) {
  const w = m[3]*x+m[7]*y+m[11]*z+m[15];
  return [(m[0]*x+m[4]*y+m[8]*z+m[12])/w, (m[1]*x+m[5]*y+m[9]*z+m[13])/w, w];
}

export function link(a,b,thickness) {
  const y = sub(b,a), n = unit(y);
  const x = mul(unit(cross(n,Math.abs(n[2])>.94?[1,0,0]:[0,0,1])),thickness);
  return [...x,0,...y,0,...cross(x,n),0,...mul(add(a,b),.5),1];
}
