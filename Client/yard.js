import { matrix, translate, rx, ry, rz, PI } from './math.js';
import { landscape } from './terrain.js';
import { ink } from './materials.js';
import { two } from './views.js';

const charcoal='343b3c',steel='667273',trim='c4c2b0',yellow='e4ac39',cream='f2e7cb',rust='ac5032';
const face=rx(PI/2),flat=rx(-PI/2),cross=rz(PI/2);
const sign=(g,text,x,y,z,w,h,color,turn=null)=>g.at('block',x,y,z,w,h,.008,color,ink(text),turn);

// Fill each horizontal band of the footprint with a box and triangular ends at the chamfers.
function shell(g,bay,modern){
  const poly=bay.points,levels=[...new Set(poly.map(p=>p.z))].sort((a,b)=>a-b);
  for(let i=1;i<levels.length;i++){
    const lo=levels[i-1],hi=levels[i],mid=(lo+hi)/2,depth=hi-lo;
    const edges=[];
    for(let n=0;n<poly.length;n++){
      const a=poly[n],b=poly[(n+1)%poly.length];
      if((a.z>mid)===(b.z>mid))continue;
      const at=z=>a.x+(b.x-a.x)*(z-a.z)/(b.z-a.z);
      edges.push([at(lo),at(hi)]);
    }
    edges.sort((a,b)=>a[0]+a[1]-b[0]-b[1]);
    for(let j=0;j<edges.length;j+=2){
      const l=edges[j],r=edges[j+1];
      const left=Math.max(...l),right=Math.min(...r);
      for(const [y,h,paint,mat] of [[-.065,.13,'928f85',3],[5.105,.21,'777e7a',11]]){
        if(right>left)g.at('block',(left+right)/2,y,mid,right-left,h,depth,paint,mat);
        // All diagonal faces are 45 degrees.
        for(const [edge,west] of [[l,true],[r,false]]){
          if(edge[0]===edge[1])continue;
          const north=(edge[0]<edge[1])===west;
          const angle=west?(north?-PI/2:PI):(north?0:PI/2);
          g.at('corner',(edge[0]+edge[1])/2,y,mid,depth,depth,h,paint,mat,matrix(ry(angle),face));
        }
      }
      const len=right-left;
      if(len<2)continue;
      const count=Math.max(1,Math.ceil(depth/4.5));
      for(let k=0;k<count;k++){
        const z=lo+depth*(k+.5)/count;
        g.at('block',(left+right)/2,4.84,z,len,.31,.16,charcoal);
        g.at('block',(left+right)/2,4.68,z,len,.068,.37,steel);
        for(let x=left+2.3;x<right-1;x+=5.5){
          g.at('block',x,4.567,z,2.1,.16,.53,charcoal);
          g.at('block',x,4.47,z,1.96,.053,.434,'fff5d5',2);
        }
      }
    }
  }
  if(!modern)roofFurniture(g,bay.x,bay.z,bay.id%3===0||bay.id===5);
}

function roofFurniture(g,x,z,monitor){
  // Raised monitor roofs and exhausts break the skyline of the workshop.
  if(monitor){
    g.at('block',x,5.93,z,6.83,1.49,4.83,steel,11);
    for(const s of [-1,1]){
      g.at('block',x,6.05,z+s*2.424,6.7,.96,.08,'738787',13);
      for(let j=-3;j<=3;j++)g.at('block',x+j*1.03,6,z+s*2.477,.072,1.39,.08,charcoal);
      g.at('block',x,6.83,z+s*1.313,7.44,.19,2.73,charcoal,11,rx(s*.19));
    }
  }else{
    for(const s of [-1,1]){
      g.at('tube',x+s*1.43,5.82,z,1.01,1.42,1.01,steel,8);
      g.at('tube',x+s*1.43,6.29,z,1.19,.47,1.19,charcoal,11);
      g.at('tube',x+s*1.43,6.59,z,1.32,.15,1.32,trim,8);
    }
  }
}

export function tree(g,x,z,h,index,distant=false){
  const pine=index%3!==0;
  const angle=(index*.824)%PI;
  const palette=pine?['334633','394f3b','4e643d','5c744b']:['6b753f','798345','8b904d','667c42'];
  if(!distant)g.at('nut',x,h*.29,z,.54,h*.58,.54,'68513b',9);
  if(pine){
    for(let t=0;t<(distant?2:4);t++){
      const w=h*(.53-t*.07);
      g.at('cone',x,h*(.45+t*(distant?.25:.14)),z,w,h*(.56-t*.047),w,palette[t],0,ry(angle+t*.71));
    }
  }else{
    for(let t=0;t<(distant?2:6);t++){
      const a=angle+t*2.37,rad=h*(t===0?0:.163);
      const bx=x+Math.sin(a)*rad,bz=z+Math.cos(a)*rad,by=h*(t===0?.85:.58+t*.036);
      if(!distant)g.bar([x,h*.26,z],[bx,by,bz],.139,'6a5237',9,'nut');
      g.at('canopy',bx,by,bz,h*.43,h*.445,h*.408,palette[t%4],0,ry(a));
    }
  }
}

function stacks(g,x,z){
  for(const s of [-1,1]){
    const h=s>0?20:17,px=x+s*2.53;
    g.at('tube',px,(h+5.1)/2,z,2.27,h-5.1,2.27,'98503d',10);
    for(let i=0;i<3;i++)g.at('tube',px,h-2-i*3.48,z,2.303,1.56,2.303,'e5dcc6',8);
    g.at('tube',px,h,z,2.51,.34,2.51,'4a4b41');
    for(let y=7;y<h-2;y+=5){
      g.at('tube',px,y,z,2.91,.145,2.91,charcoal);
      g.at('ring',px,y+.82,z,2.813,2.813,2.813,steel,0);
      for(let i=0;i<10;i++)g.at('block',px+Math.sin(i*.628)*1.32,y+.4,z+Math.cos(i*.628)*1.32,.07,.87,.07,charcoal);
    }
    g.at('block',px,(h+5.1)/2,z+1.153,.39,h-5.1,.059,steel,12);
  }
}

export function van(g,b){
  g.group(translate(b.x,0,b.z),()=>{
    const cab='cc772d',glass='3e5359';
    g.at('block',0,.754,0,7.41,.4,2.24,charcoal);
    g.at('case',-2.586,1.587,0,2.313,1.944,2.46,cab,8);
    g.at('block',-3.739,2.076,0,.057,.857,2.18,glass);
    g.at('block',-3.754,1.112,0,.067,.41,1.48,charcoal,11);
    g.at('block',-3.753,.695,0,.111,.276,2.531,steel);
    g.at('block',1.208,2.015,0,5.02,2.321,2.49,'d8d1b7',11);
    for(const s of [-1,1]){
      g.at('block',-3.766,1.043,s*.988,.081,.21,.36,cream,13);
      g.at('block',-2.756,2.072,s*1.232,1.623,.785,.04,glass);
      g.at('block',-2.56,2.072,s*1.258,.076,.806,.047,steel);
      g.at('block',-2.12,1.487,s*1.264,.288,.062,.071,charcoal);
      for(const x of [-2.65,1.8,2.82]){
        g.at('tube',x,.508,s*1.096,1.008,.31,1.008,'262723',0,face);
        g.at('tube',x,.508,s*1.264,.573,.078,.573,steel,4,face);
        g.at('nut',x,.508,s*1.307,.223,.055,.223,charcoal,4,face);
      }
      g.at('block',1.201,1.206,s*1.252,5.04,.183,.042,rust);
      for(const x of [-1.28,3.669])g.at('block',x,2.025,s*1.253,.085,2.376,.043,steel);
      sign(g,'ДОСТАВКА',1.23,2.246,s*1.256,3.48,.65,'455f63',s===1?null:ry(PI));
      g.at('block',3.755,1.994,s*.533,.081,2.28,.071,steel);
      g.at('block',3.749,.845,s*.889,.068,.237,.342,'ba3827');
    }
  });
}

export function container(g,b){
  const paint=b.x<30?'a35436':'426572';
  g.group(translate(b.x,0,b.z),()=>{
    g.at('block',0,1.325,0,6.03,2.65,2.37,paint,8);
    for(const s of [-1,1]){
      for(let i=-9;i<=9;i++)g.at('block',i*.305,1.337,1.192*s,.118,2.46,.065,paint,8);
      for(const t of [-1,1]){
        g.at('block',t*2.981,1.34,s*1.189,.137,2.653,.086,charcoal);
        g.at('block',s*3.031,1.34,t*.574,.074,2.53,.087,trim);
      }
      g.at('block',0,2.587,s*1.173,6.11,.128,.123,charcoal);
      g.at('block',s*3.033,1.952,0,.048,.604,1.15,cream);
      sign(g,'№ 17',s*3.066,1.953,0,.951,.431,charcoal,ry(s*PI/2));
    }
  });
}

function perimeter(g,m,random){
  for(let i=0;i<4;i++){
    const length=i%2?m.depth:m.width;
    g.group(matrix(translate(m.width/2,0,m.depth/2),ry(i*PI/2),translate(0,0,(i%2?m.width:m.depth)/2)),()=>{
      g.at('block',0,.713,0,length,1.52,.265,'898778',8);
      g.at('block',0,1.51,0,length,.136,.343,steel);
      const n=Math.ceil(length/4.5);
      for(let j=0;j<=n;j++)g.at('block',(j/n-.5)*length,1.19,0,.149,2.52,.203,charcoal);
      for(const y of [1.71,2,2.33])g.at('block',0,y,0,length,.036,.034,charcoal);
      for(let j=0;j<39;j++){
        const x=(random()-.5)*(length+15),z=random()*16+4,h=6+random()*11;
        tree(g,x,z,h,j,true);
      }
      for(let j=0;j<7;j++)g.at('canopy',(random()-.5)*120,-2,31+random()*12,39+random()*25,11+random()*18,40,'657967');
      for(let j=0;j<56;j++){
        const x=(random()-.5)*length;
        if(i===0&&Math.abs(x+m.width/2-m.startX)<4)continue;
        const z=-(.55+random()*2);
        g.at('canopy',x,.13,z,random()*1.7+.53,.47+random()*.83,1.35,j%2?'788047':'525f39');
      }
      if(i===0||i===2){
        const span=length/4;
        for(let j=0;j<5;j++){
          const x=(j-2)*span;
          g.at('nut',x,4,1.25,.354,8.35,.354,'645442',9);
          g.at('block',x,7.452,1.25,.152,.188,2.889,charcoal);
          for(const k of [-1,0,1]){
            const z=1.25+k*1.168;
            g.at('nut',x,7.659,z,.166,.35,.166,trim);
            if(j===4)continue;
            const y=t=>7.836-3.45*t*(1-t);
            for(let u=0;u<8;u++)g.bar([x+span*u/8,y(u/8),z],[x+span*(u+1)/8,y((u+1)/8),z],.034,'282d2c');
          }
        }
      }
    });
  }
}

function mainEntrance(g,m,door){
  const words={sorting:'СОРТИРОВКА',relay:'ЛИТЕЙНАЯ',drone:'СБОРОЧНЫЙ'};
  g.group(translate(door.x,0,door.z),()=>{
    g.at('block',0,5.121,0,8.62,2.16,.52,'5e6868',11);
    g.at('block',0,6.246,0,8.94,.18,.72,charcoal);
    g.at('block',0,5.366,.317,8.09,1.31,.148,'314543',8);
    g.at('block',-3.232,5.366,.406,1.578,1.291,.067,yellow,8);
    sign(g,'17',-3.23,5.396,.452,1.18,.88,charcoal);
    sign(g,words[m.goal],.836,5.39,.403,5.764,.74,cream);
    g.at('block',0,4.379,.946,8.77,.172,2.445,steel,11,rx(.069));
    g.at('block',0,4.247,2.154,8.836,.239,.116,rust,8);
    for(const s of [-1,1]){
      g.at('block',s*3.614,2.112,.294,.371,4.286,.517,charcoal);
      g.at('block',s*3.614,.863,.308,.389,1.706,.542,yellow);
      for(let j=0;j<4;j++)g.at('block',s*3.614,.25+j*.38,.591,.399,.164,.022,charcoal,8,rz(.36*s));
      g.bar([s*3.621,3.027,.387],[s*3.621,4.211,2.071],.118,charcoal);
      g.at('block',s*2.452,4.128,1.604,1.286,.152,.193,cream,2);
      g.at('block',s*3.363,.017,1.503,.146,.015,3.3,yellow,8);
      g.at('block',s*2.266,.019,3.822,.151,.02,3.12,yellow,8);
    }
    g.at('block',0,.017,.24,6.75,.026,.316,charcoal);
    for(let n=-10;n<=10;n++)g.at('block',n*.305,.036,.248,.14,.01,.293,yellow,8,ry(.51));
    sign(g,'ВХОД',0,.019,3.244,2.476,.972,'e7d5a5',flat);
  });
}

function apron(g,m,main,random){
  g.at('block',38,-.127,31,59,.206,48,'978f80',3);
  g.at('block',38,-.111,3.75,52,.156,4.61,'878473',8);
  g.at('block',38,-.126,55,66,.21,11,'82837c',8);
  g.at('block',38,-.074,57,66,.127,5.76,'676b67',8);
  const roadLength=m.depth-main.z+1;
  g.at('block',m.startX,-.083,m.depth-roadLength/2,7.98,.16,roadLength,'696c68',8);
  for(const s of [-1,1]){
    const x=38+32*s;
    g.at('block',x,-.099,31,4.69,.162,54,'898676',8);
    g.at('block',m.startX+3.455*s,.009,main.z+(55-main.z)/2,.118,.008,55-main.z,'ddcc9d',8);
    for(let j=0;j<9;j++)g.at('block',x,0,7+j*5.96,.099,.009,2.67,'cfba90',8);
    for(let j=0;j<16;j++){
      const px=38+s*(3+j*1.95);
      if(Math.abs(px-m.startX)<4.5)continue;
      g.at('block',px,.001,57,1.1,.008,.098,'ead5a3',8);
    }
    g.at('block',m.startX+3.46*s,.008,69.9,.127,.013,19.65,'ddcc9d',8);
    for(let j=0;j<12;j++){
      const x=m.startX+s*(4.48+.38*random()),z=61+j*1.57;
      g.at('block',m.startX+s*4.02,-.038,z,.28,.126,1.517,'b1a996',8);
      g.at('canopy',x,.04,z,.83+random(),.35+random()*.29,1.65,j%3===0?'8b903e':'576737',15);
    }
    for(let j=0;j<138;j++){
      const x=m.startX+s*(4.29+random()*17),z=61+random()*18;
      const h=.14+random()*.31;
      g.at('cone',x,h*.36,z,.16+random()*.16,h,.15,j%3?'9d974c':'596c3c',15,rz(random()-.5));
    }
    for(let j=0;j<22;j++){
      const x=m.startX+s*(5.8+random()*19),z=61+random()*18;
      g.at('canopy',x,.02,z,1.01+random(),.51+random()*.73,1.24+random(),j%3===0?'8e8848':'596e39',15);
    }
    for(let z=main.z+6;z<54;z+=2.41)g.at('block',m.startX+.108*s,.011,z,.075,.011,1.322,cream,8);
  }
  for(let j=0;j<3;j++)g.at('block',m.startX,.012,61.5+3.664*j,.128,.012,1.89,'dbccb2',8);
}

export function grounds(g,m){
  let seed=m.seed;
  const random=()=>{seed=(Math.imul(seed,1664525)+1013904223)>>>0;return seed/4294967296;};
  const main=m.passages.find(p=>p.b===13&&p.x===m.startX);
  if(m.district){
    landscape(g,m,random);
    const {offsetX,offsetZ}=m.district;
    g.group(translate(offsetX,0,offsetZ),()=>apron(g,{startX:m.startX-offsetX,depth:80},{z:main.z-offsetZ},random));
  }else{
    g.at('block',38,-.275,32,220,.38,210,'808250',15);
    apron(g,m,main,random);
  }
  for(const bay of m.bays)if(bay.points.length)shell(g,bay,m.district);
  const stackBay=m.bays.find(b=>b.id===(m.goal==='relay'?4:7));
  stacks(g,stackBay.x,m.blocks.find(b=>b.prop==='stack')?.z??stackBay.z-3.4);
  if(!m.district)for(const [x,z] of [[15,-7],[69,-5],[-8,44],[84,36]]){
    g.at('block',x,4.81,z,13,9.82,13,'877061',10);
    g.at('block',x,8.18,z,13.2,1.434,13.2,'59686a',12);
    g.at('block',x,9.782,z,13.94,.273,13.94,charcoal);
  }
  perimeter(g,m,random);
  mainEntrance(g,m,main);
  for(const [i,b] of m.blocks.entries()){
    if(b.prop==='tree'){
      const driveway=b.z>60+(m.district?.offsetZ??0)&&Math.abs(b.x-m.startX)===7;
      const truckSide=(b.x>m.startX)===(m.startX<m.width/2);
      g.group(translate(0,b.y??0,0),()=>tree(g,b.x,b.z,b.h,driveway?(truckSide?0:1):i));
    }
    if(b.prop==='skylight'||b.prop==='vent')g.group(translate(0,b.y-5.21,0),()=>roofFurniture(g,b.x,b.z,b.prop==='skylight'));
    if(b.prop==='container')container(g,b);
    if(b.prop==='truck')van(g,b);
  }
  for(const s of [-1,1])g.at('block',m.startX+s*1.062,1.436,m.startZ+4.81,.093,2.992,.093,steel);
}
