import { PI, rad, matrix, rx, ry, rz, translate, scale, mix } from './math.js';
import { ink } from './materials.js';

const web='6b674b',khaki='9d8b63',green='676949',shade='444832',edge='36382b';
const strap='383b31',black='24241f',metal='767365',label='e0d5ac',rust='b25633';
const face=rx(PI/2),side=rz(PI/2);
export const position=p=>[p.x,p.y,p.z];

// Each piece can be turned independently, so the backs and mounting straps are modelled too.
export function moduleModel(g,kind,detail=true,accent=khaki){
  const box=(x,y,z,w,h,d,c,mat=6,rot=null,shape='case')=>g.at(shape,x,y,z,w,h,d,c,mat,rot);
  const tab=(x,y,z,w,h,c=strap)=>box(x,y,z,w,h,.04,c,6,null,'block');
  const disc=(x,y,z,r,h,c,rot=null,mat=5)=>g.at('tube',x,y,z,r,h,r,c,mat,rot);
  function buckle(x,y,z,k=1){
    box(x,y,z,.218*k,.184*k,.058,black,5);
    box(x,y,z+.031,.147*k,.109*k,.035,web);
    box(x,y+.027*k,z+.051,.219*k,.048*k,.027,black,5);
  }
  function pull(x,y,z){
    box(x,y,z,.062,.083,.05,metal,4);
    box(x+.033,y-.085,z+.03,.045,.155,.037,black,6,rz(.32));
    box(x+.06,y-.149,z+.035,.074,.073,.049,khaki);
  }
  function pouch(w,h,d,c,trim){
    box(0,0,0,w,h,d,c,6,null,'casing');
    box(0,h*.25,d*.36,w*1.013,h*.476,d*.36,trim,6,null,'sleeve');
    tab(0,-.055,d*.52,w*.935,.047,edge);
    for(const s of [-1,1]){
      tab(.29*w*s,0,-.489*d,.117,h*.88);
      tab(.29*w*s,-h*.058,.546*d,.13,h*.768,web);
      buckle(.29*w*s,-h*.158,.587*d,.863);
    }
  }
  switch(kind){
    case 'core':
      // Padded back, carry handle and broad shoulder loops.
      box(0,0,-.31,1.996,1.99,.357,shade,6,null,'casing');
      box(0,.01,-.069,2.088,1.932,.692,green,6,null,'casing');
      box(0,.023,.264,1.897,1.802,.15,strap,5,null,'casing');
      box(0,.038,.317,1.859,1.744,.198,web,6,null,'casing');
      box(0,-.819,.012,1.876,.331,.73,edge,6,null,'sleeve');
      box(0,1.179,-.313,.706,.102,.164,strap);
      for(const s of [-1,1]){
        box(s*.32,1.046,-.313,.102,.343,.161,strap,6,rz(.18*s));
        box(s*.526,-.015,-.511,.667,1.527,.119,edge);
        box(s*.533,.115,-.747,.314,1.228,.148,green,6,rz(.14*s),'casing');
        for(const y of [-.535,.73])g.bar([s*.55,y,-.747],[s*.593,y*1.23,-.39],.137,strap,6);
        for(const y of [-.39,.19,.56])box(.999*s,y,-.075,.127,.147,.695,shade);
      }
      box(0,-.244,.472,1.73,1.176,.314,shade,6,null,'casing');
      box(0,-.267,.522,1.657,1.089,.289,green,6,null,'casing');
      tab(0,.163,.676,1.41,.039,black);
      pull(.448,.154,.71);
      for(const y of [-.139,-.358,-.577]){
        tab(0,y,.668,1.564,.142,web);
        for(let i=-3;i<=3;i++)tab(i*.212,y,.689,.022,.142,shade);
      }
      for(const s of [-1,1]){
        tab(s*.571,.047,.708,.125,1.555,strap);
        tab(s*.571,.544,.734,.107,.641,accent);
        buckle(s*.571,.24,.782);
      }
      box(0,.553,.442,.835,.269,.063,edge);
      box(0,.553,.478,.741,.19,.012,label,ink('СДВИГ'),null,'block');
      box(-.279,-.013,.716,.352,.251,.051,khaki);
      box(-.279,-.013,.748,.278,.183,.01,black,ink('17'),null,'block');
      break;
    case 'spark':
      pouch(.831,1.115,.62,'6f5338','91734d');
      tab(0,.255,.368,.679,.149,rust);
      box(0,.205,.405,.194,.181,.039,khaki);
      tab(0,.201,.427,.126,.041,black);
      tab(0,.201,.428,.041,.123,black);
      box(.385,.197,.167,.074,.509,.084,strap);
      pull(.37,.125,.271);
      break;
    case 'flux':
      box(0,.044,0,.751,1.081,.536,'7c805b',5,null,'casing');
      box(0,.502,0,.557,.228,.443,shade,5);
      disc(0,.639,0,.321,.19,black);
      disc(0,.704,0,.348,.097,edge);
      if(detail)for(let i=0;i<14;i++){
        const a=i*PI/7;
        box(.171*Math.cos(a),.699,.171*Math.sin(a),.023,.085,.023,strap);
      }
      box(0,-.181,.001,.89,.787,.684,khaki,6,null,'casing');
      for(const s of [-1,1]){
        box(s*.221,.043,.322,.127,.914,.066,shade,6,rz(.247*s));
        disc(s*.267,-.216,.372,.099,.037,metal,face,4);
      }
      tab(0,-.366,.337,.769,.127,web);
      break;
    case 'cell':
      for(const s of [-1,1])g.group(matrix(translate(s*.184,0,s*.081),rz(-.213*s)),()=>{
        box(0,.057,0,.454,.487,.22,web,6,null,'casing');
        box(0,.285,0,.437,.193,.181,shade);
        tab(0,.27,.112,.424,.089,strap);
        box(s*.209,-.003,.022,.143,.319,.161,edge,6,rz(.432*s));
        for(let i=0;i<4;i++){
          const x=(i-1.5)*.11,l=.29+.072*Math.sin(i+.11);
          box(x,-.119-l*.5,0,.103,l,.162,edge);
          box(x,-.093,.097,.097,.103,.057,khaki);
        }
      });
      break;
    case 'tide':
      disc(0,0,0,.537,1.435,khaki,side,6);
      for(const s of [-1,1]){
        disc(s*.713,0,0,.383,.037,shade,side,6);
        disc(s*.741,0,0,.206,.041,black,side);
        disc(s*.418,0,0,.583,.144,strap,side,6);
        buckle(s*.418,0,.28,.817);
      }
      break;
    case 'echo':
      box(0,0,0,1.055,.798,.561,black,5);
      box(0,0,.192,1.089,.822,.241,'595d53',5);
      for(const s of [-1,1]){
        box(s*.331,.358,.316,.171,.136,.092,black,4);
        box(s*.33,.375,.371,.12,.061,.03,metal,4);
        box(s*.141,.456,0,.055,.139,.084,black,5);
        box(s*.317,0,.315,.075,.537,.073,strap,5);
      }
      box(0,.51,0,.324,.06,.105,black,5);
      tab(0,0,.32,.448,.209,khaki);
      box(0,0,.347,.372,.139,.024,black,ink('ГРУЗ'),null,'block');
      break;
    case 'shell':
      box(0,0,0,.89,1.071,.211,'373932',5,null,'casing');
      box(0,0,.087,.829,1.022,.117,'505149',6,null,'casing');
      tab(0,.213,.146,.551,.237,label);
      for(let i=0;i<3;i++)tab(-.046+i*.014,.264-.051*i,.169,.348-i*.064,.019,edge);
      break;
    case 'arc':
      pouch(1.256,.873,.619,shade,green);
      box(0,.494,0,.537,.161,.084,strap);
      tab(0,.209,.362,.48,.089,'536c76');
      break;
    case 'stasis':
      for(const s of [-1,1])g.group(matrix(translate(s*.251,0,s*.132),rz(-.19*s)),()=>{
        box(0,0,0,.633,.948,.274,web,6,null,'casing');
        box(0,0,.13,.569,.795,.195,edge,5,null,'casing');
        for(const y of [-.189,0,.189])box(0,y,.221,.436,.089,.059,shade,5);
        for(const y of [-.299,.299])tab(0,y,-.131,.831,.133);
      });
      break;
  }
}

export function connections(parts) {
  const tree=[], used=new Set([parts[0]]);
  while(used.size<parts.length){
    let best=Infinity,edge;
    for(const a of used)for(const b of parts){
      if(used.has(b))continue;
      const d=Math.hypot(a.x-b.x,a.y-b.y,a.z-b.z);
      if(d<best){best=d;edge={a,b,d};}
    }
    tree.push(edge);
    used.add(edge.b);
  }
  return tree;
}

export function packModel(g,parts,invalid=false){
  const tone=invalid?'bc553b':khaki;
  for(const {a,b} of connections(parts)){
    const start=position(a),end=position(b);
    const on=t=>start.map((v,i)=>mix(v,end[i],t));
    g.bar(start,end,.153,strap,6);
    g.bar(on(.428),on(.572),.19,black,5);
    g.bar(on(.466),on(.531),.196,tone,6);
  }
  for(const p of parts){
    const pose=matrix(translate(...position(p)),rz(p.angle*rad),ry(p.turn*rad),rx(p.tilt*rad),scale(.91,.91,.91));
    g.group(pose,()=>moduleModel(g,p.kind,true,tone));
  }
}
