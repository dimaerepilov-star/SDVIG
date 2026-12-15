import { PI, clamp, sub, unit, mul, add } from './math.js';

// Interleaved position and normal, one unit wide. Each mesh is uploaded once.
function box(bevel) {
  const vertices=[];
  const grid=bevel ? [-.5,-.5+bevel,.5-bevel,.5] : [-.5,.5];
  for(let axis=0;axis<3;axis++) for(const side of [-1,1]) {
    function corner(i,j) {
      let p=[0,0,0], n=[0,0,0];
      p[axis]=side*.5; n[axis]=side;
      p[(axis+1)%3]=grid[i]*side;
      p[(axis+2)%3]=grid[j];
      if(bevel) {
        const c=p.map(k=>clamp(k,-.5+bevel,.5-bevel));
        n=unit(sub(p,c));
        p=add(c,mul(n,bevel));
      }
      return [...p,...n];
    }
    for(let i=0;i<grid.length-1;i++) for(let j=0;j<grid.length-1;j++){
      const a=corner(i,j),b=corner(i+1,j),c=corner(i+1,j+1),d=corner(i,j+1);
      vertices.push(...a,...b,...c,...a,...c,...d);
    }
  }
  return vertices;
}

// Sweep a radial profile around the vertical axis.
function lathe(profile,sides) {
  const vertices=[];
  const point=([r,y,nr,ny],i)=>{
    const a=2*PI*i/sides,c=Math.cos(a),s=Math.sin(a);
    return [r*c,y,r*s,nr*c,ny,nr*s];
  };
  for(let k=1;k<profile.length;k++) for(let i=0;i<sides;i++){
    const a=point(profile[k-1],i), b=point(profile[k],i), c=point(profile[k],i+1), d=point(profile[k-1],i+1);
    vertices.push(...a,...b,...c,...a,...c,...d);
  }
  return vertices;
}

// Convex side silhouettes for the modular shells. Narrow bevels catch the studio lights.
function bevelProfile(points,lip=.045) {
  const faces=[];
  const centre=points.reduce(([x,y],[u,v])=>[x+u,y+v],[0,0]).map(x=>x/points.length);
  const tri=(a,b,c,n)=>faces.push(...a,...n,...b,...n,...c,...n);
  const quad=(a,b,c,d,n)=>{tri(a,b,c,n);tri(a,c,d,n);};
  for(let i=0;i<points.length;i++){
    const a=points[i],b=points[(i+1)%points.length];
    const edge=unit([b[1]-a[1],a[0]-b[0],0]);
    const outer=(p,z)=>[p[0],p[1],z*(.5-lip)];
    const inner=(p,z)=>[p[0]*(1-2*lip),p[1]*(1-2*lip),z*.5];
    quad(outer(a,-1),outer(b,-1),outer(b,1),outer(a,1),edge);
    for(const z of [1,-1]){
      const [u,v]=z===1?[a,b]:[b,a];
      tri(inner(centre,z),inner(u,z),inner(v,z),[0,0,z]);
      quad(outer(u,z),outer(v,z),inner(v,z),inner(u,z),unit([edge[0],edge[1],z]));
    }
  }
  return faces;
}

export function shapes() {
  const round = (count,from,span,radius,offset) => Array.from({length:count+1},(_,i)=>{
    const angle=from+span*i/count,c=Math.cos(angle),s=Math.sin(angle);
    return [offset+c*radius,s*radius,c,s];
  });
  const tube=[[0,-.5,0,-1],[.45,-.5,0,-1],[.5,-.43,1,0],[.5,.43,1,0],[.45,.5,0,1],[0,.5,0,1]];
  return {
    land:[],
    // Fabric profiles taper at joints and soften the shoulders without a skeleton asset.
    jersey:lathe([[0,-.5,0,-1],[.37,-.5,.44,-.89],[.41,-.43,1,0],[.397,-.24,.98,.14],
      [.45,-.04,.98,-.19],[.5,.23,1,-.04],[.471,.34,.88,.47],[.35,.438,.46,.88],[.17,.49,.21,.97],[0,.5,0,1]],16),
    cloth:lathe([[0,-.5,0,-1],[.334,-.47,.65,-.76],[.487,-.27,.99,-.16],[.492,-.04,1,0],
      [.415,.28,.97,.18],[.45,.34,1,.05],[.373,.45,.84,.53],[0,.5,0,1]],12),
    helmet:lathe([[0,-.5,0,-1],[.476,-.5,.68,-.72],[.5,-.4,1,0],[.456,.014,.96,.29],
      [.365,.274,.73,.68],[.221,.444,.37,.93],[0,.5,0,1]],16),
    casing:bevelProfile([[-.5,-.32],[-.4,-.5],[.42,-.5],[.5,-.27],[.5,.31],[.395,.5],[-.41,.5],[-.5,.28]],.027),
    ramp:bevelProfile([[-.5,-.5],[.5,-.5],[.5,.05],[.21,.5],[-.43,.5],[-.5,.41]],.032),
    brace:bevelProfile([[-.5,-.5],[-.412,-.5],[.5,.15],[.5,.5],[-.45,.5],[-.5,.4]],.027),
    sweep:bevelProfile([[-.5,-.5],[-.32,-.46],[.28,-.01],[.5,.16],[.48,.5],[.24,.47],[.05,.32],[-.46,.27]],.037),
    shortBody:bevelProfile([[-.5,-.03],[-.34,-.5],[.42,-.5],[.5,-.38],[.5,.23],[.25,.5],[-.42,.5],[-.5,.41]],.037),
    sleeve:bevelProfile([[-.5,.15],[-.38,-.29],[-.27,-.5],[.35,-.5],[.5,-.16],[.48,.39],[.38,.5],[-.42,.5]],.045),
    handle:bevelProfile([[-.5,-.445],[-.36,-.5],[.04,-.5],[.5,.5],[-.155,.5],[-.45,-.18]],.044),
    pack:bevelProfile([[-.436,-.5],[.482,-.5],[.5,-.36],[.407,.5],[-.5,.5],[-.5,-.14]],.04),
    // The flat base and sloped roof meet at a hard edge. Keep their rim normals separate.
    cone:lathe([[0,-.5,0,-1],[.5,-.5,0,-1]],9)
      .concat(lathe([[.5,-.5,1,.5],[0,.5,1,.5]],9)),
    canopy:lathe([[0,-.5,0,-1],[.36,-.31,.75,-.53],[.5,-.06,1,0],[.39,.31,.8,.52],[0,.5,0,1]],8),
    corner:bevelProfile([[-.5,-.5],[.5,-.5],[-.5,.5]],0),
    block: box(0), case: box(.09), tube: lathe(tube,24), nut:lathe(tube,6),
    ball: lathe(round(12,-PI/2,PI,.5,0),20),
    ring: lathe(round(8,0,PI*2,.054,.446),40),
    halo: lathe(round(6,0,PI*2,.012,.488),64)
  };
}
