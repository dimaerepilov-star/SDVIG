import { room, bit } from './visibility.js';
import { ink } from './materials.js';
import { rx, ry, rz, matrix, PI, translate, scale } from './math.js';
import { packModel } from './device.js';
import { carriedPose, rigModel, tipAt } from './kaskad.js';

import { careBox, expressCase, servicePoints } from './outing.js';
import { competitor, waiting } from './competitor.js';

const dark='212421', steel='565955', silver='aaafa7', milk='ede4c9', orange='d36421', red='cf3629';
const iron='474944',graphite='2c3336';
const face=rx(PI/2);

// Bake soft contact shadows and lamp falloff once per generated room layout.
export function lighting(m){
  const size=m.bays.length?320:192,pixels=new Uint8Array(size*size*4);
  const blocks=m.blocks.filter(b=>!b.gate && !b.y && b.prop!=='stringer').map(b=>({...b,s:Math.sin(b.angle||0),c:Math.cos(b.angle||0)}));
  for(let i=0;i<size*size;i++){
    const x=(i%size+.5)*m.width/size, z=(Math.floor(i/size)+.5)*m.depth/size;
    let nearest=100;
    for(const b of blocks){
      const u=b.x-x,v=b.z-z;
      if(Math.abs(u)>b.w+b.d+4||Math.abs(v)>b.w+b.d+4)continue;
      const dx=Math.max(0,Math.abs(u*b.c+v*b.s)-b.w/2),dz=Math.max(0,Math.abs(v*b.c-u*b.s)-b.d/2);
      nearest=Math.min(nearest,dx*dx+dz*dz);
    }
    const d=Math.sqrt(nearest);
    const ax=(x%10)-5,az=(z%5)-2.5;
    pixels[i*4]=(1-Math.exp(-d*1.72))*255;
    pixels[i*4+1]=Math.exp(-ax*ax*.056-az*az*.23)*255;
    pixels[i*4+2]=Math.exp(-d*2.7)*255;
    pixels[i*4+3]=m.goal==='yard'||(m.bays.length && room({x,z},m)>10 &&
      !m.district?.buildings.some(b=>x>b.x1&&x<b.x2&&z>b.z1&&z<b.z2))?255:0;
  }
  return {size,pixels};
}

export function relay(g,t,eye){
  const done=t.hp<=0;
  g.group(matrix(translate(t.x,0,t.z),ry(Math.atan2(eye[0]-t.x,eye[2]-t.z))),()=>{
    for(const s of [-1,1]){
      g.at('case',s*.428,.095,0,.17,.186,1.023,dark);
      g.at('block',s*.428,.671,0,.115,1.211,.117,steel);
      g.at('block',s*.428,.439,0,.127,.319,.128,'d8a431');
    }
    g.at('case',0,.77,0,1.232,.189,.259,iron);
    g.at('case',0,.413,0,.835,.465,.214,steel);
    g.at('block',0,.42,.114,.713,.281,.04,done?'538a56':'306898');
    g.at('block',0,.421,.139,.451,.112,.025,done?'9ab77a':'c7dce5');
    g.group(matrix(translate(0,.801,0),rx(done?-1.35:0)),()=>{
      g.at('tube',0,.753,0,1.623,.177,1.623,steel,1,face);
      for(let i=0;i<5;i++){
        const d=1.532-i*.298;
        g.at('tube',0,.753,.1+i*.014,d,.02,d,i%2?milk:'23659d',0,face);
      }
    });
  });
}

export function pickup(g,d){
  g.group(matrix(translate(d.x,d.y??0,d.z),ry(d.id*.837)),()=>{
    if(d.kind==='aid'){careBox(g);return;}
    if(d.kind==='parcel'){expressCase(g,false);return;}
    const paint=d.sample?'47708a':d.id>=200?'dbad31':'cc762e';
    g.at('block',0,.014,0,.79,.026,.566,'3f3e39');
    g.at('case',0,.221,0,.725,.37,.498,paint);
    g.at('case',0,.369,0,.758,.112,.526,paint);
    g.at('block',0,.303,0,.749,.037,.507,dark);
    g.at('block',0,.494,0,.241,.043,.055,dark);
    for(const s of [-1,1]){
      g.at('block',s*.104,.452,0,.031,.1,.049,dark);
      g.at('case',s*.242,.302,.261,.071,.122,.041,steel);
      g.at('block',s*.306,.221,0,.058,.387,.52,iron);
    }
    g.at('block',0,.194,.257,.293,.154,.017,milk);
    g.at('block',0,.194,.27,.249,.109,.006,dark,ink('ГРУЗ'));
  });
}

export function shotFlash(g,tip,time,viewer){
  const spin=rz(time*11);
  const facing=viewer?matrix(ry(-viewer.yaw),rx(viewer.pitch),spin):spin;
  g.at('block',...tip,.207,.185,.001,'ffc761',14,facing);
}

function parcel(g,line,time){
  g.group(translate(line.x,0,line.z),()=>{
    const light=line.running?'81ba56':line.ready?'ffc342':'53695e';
    for(const s of [-1,1])g.at('tube',s*.877,.844,s*.767,.097,.022,.097,light,line.ready?2:0,face);
    const x=line.running?((time*.73+line.id*.4)%2)*.995-.995:0;
    g.group(translate(x,.939,0),()=>{
      g.at('block',0,0,0,.359,.21,.484,'ba8e5f',9);
      g.at('block',0,.002,0,.065,.215,.49,'dfbb87');
      g.at('block',-.093,.109,.046,.09,.007,.176,milk);
      for(const s of [-1,1])g.at('block',s*.109,0,s*.244,.097,.133,.005,'785737');
    });
  });
}

// The same four vest colours as YardAvatar.Vest in the Unity client.
const vests=['dde83a','ff6b17','38b8fa','2ee3a1'];
export const yardVest=number=>vests[(number-1)%vests.length];

function workwear(g,p){
  const vest=yardVest(p.vest??p.id),cloth=p.foreman?'e1e0db':'485f7e',tape='e0e5da',skin=p.foreman?'c68a62':'a47353',hat=p.foreman?'f4f3ee':'f2c12e';
  g.at('casing',0,1.106,0,.49,.665,.337,cloth);
  g.at('case',0,1.162,0,.505,.529,.362,vest);
  if(p.backpack){
    const canvas='616954',webbing='303938';
    g.at('casing',0,1.146,.257,.41,.526,.235,canvas,6);
    g.at('casing',0,1.303,.339,.398,.181,.126,canvas,6);
    g.at('case',0,1.135,.391,.053,.49,.038,webbing);
    g.at('case',0,1.129,.416,.074,.068,.018,'a4a79b',8);
    for(const s of [-1,1]){
      g.at('case',s*.204,1.097,.237,.094,.242,.16,canvas,6);
      g.at('case',s*.107,1.306,.407,.085,.037,.018,'f6b339');
      g.at('case',s*.157,1.264,-.191,.046,.362,.039,webbing,0,rz(s*.08));
      g.at('case',s*.146,1.417,.007,.051,.056,.407,webbing);
      g.at('case',s*.161,1.187,-.213,.054,.032,.019,'a4a79b',8);
    }
  }
  if(p.jacket)g.at('tube',0,1.42,0,.276,.085,.272,'293635');
  for(const s of [-1,1]){
    g.at('case',s*.139,1.255,0,.052,.349,.378,tape);
    g.at('case',0,1+s*.059,0,.514,.046,.376,tape);
  }
  g.at('tube',0,1.451,0,.209,.159,.217,skin);
  g.group(matrix(translate(0,1.615,-.026),rx(p.pitch*.45)),()=>{
    g.at('casing',0,.008,0,.328,.382,.342,skin);
    g.at('case',0,.045,.06,.346,.273,.271,'392e28');
    if(p.foreman)g.at('ball',0,-.036,.214,.142,.138,.14,'392e28');
    for(const s of [-1,1]){
      g.at('ball',s*.164,-.026,.011,.06,.109,.074,skin);
      g.at('case',s*.072,.009,-.166,.021,.042,.016,'291d18');
      g.at('case',s*.073,.054,-.168,.067,.013,.012,'392e28');
    }
    g.at('case',0,-.093,-.17,.085,.014,.012,'593f33');
    g.at('ball',0,.143,.005,.388,.246,.414,hat);
    g.at('casing',0,.105,-.039,.425,.034,.485,hat);
    g.at('casing',0,.21,.01,.055,.126,.31,hat);
  });
}

export function movingScene(g,frame,eye,me,team,flashes,visible=-1,scene){
  const yard=scene?.goal==='yard';
  const inView=p=>visible===-1||!!(visible & bit(scene.district&&(p.y<0||p.y>=5)?11:room(p,scene)));
  for(const line of frame.lines??[])if(inView(line))parcel(g,line,frame.time);
  for(const t of frame.targets){
    if(!inView(t))continue;
    if(t.kind==='relay'){relay(g,t,eye);continue;}
    if(t.kind==='drone'){
      const tip=competitor(g,t,frame.time,eye,scene.rivals,flashes.has('r'+t.id));
      if(tip)shotFlash(g,tip,frame.time,me);
      continue;
    }
    if(t.hp<=0)continue;
    g.at('block',t.x,.011,t.z,1.22,.016,.764,'383733');
    g.at('case',t.x,.125,t.z,1.05,.25,.58,steel);
    for(const s of [-1,1])g.at('block',t.x+s*.305,.814,t.z,.053,1.47,.081,'a9865f',9);
    g.at('block',t.x,1.55,t.z,1.422,1.568,.068,'a48762',9);
    g.at('block',t.x,1.55,t.z+.037,1.342,1.487,.015,milk);
    for(let i=0;i<5;i++){
      const r=1.233-i*.254;
      g.at('tube',t.x,t.y,t.z+.058+i*.01,r,.014,r,i===4?red:i%2?milk:dark,0,face);
    }
    for(const s of [-1,1])g.at('case',t.x+s*.433,2.294,t.z+.067,.114,.122,.054,steel);
  }
  for(const b of frame.bolts)g.at('ball',b.x,b.y,b.z,.102,.102,.102,'d55825',0);
  if(frame.outing)servicePoints(g,frame.outing,frame.time,inView);
  for(const d of frame.drops)if(inView(d))pickup(g,d);
  for(const p of frame.players){
    if(p.id===me.id)continue;
    const distance=Math.hypot(p.x-me.x,p.z-me.z);
    if(distance<(yard?.6:.88)&&(!yard||Math.abs((p.y??0)-(me.y??0))<1.6))continue;
    if(p.down>0){waiting(g,p);continue;}
    const profile=team.find(member=>member.id===p.id);
    const flash=flashes.get(p.id);
    if(profile?.model&&distance>1.45){
      const pose=carriedPose(p,profile.model,flash?.aimDepth);
      g.group(pose,()=>rigModel(g,profile.gear,profile.model,false));
      if(flash)shotFlash(g,tipAt(pose,profile.model),frame.time,me);
    }
    const fabric=yard?'485f7e':p.id%2?'666953':'66685e';
    const walk=p.moving?Math.sin(frame.time*12):0;
    const body=matrix(translate(p.x,(p.y??0)+Math.abs(walk)*.045,p.z),ry(-p.yaw));
    g.group(body,()=>{
      if(yard)workwear(g,p);
      else{
        g.at('casing',0,1.106,0,.526,.665,.337,fabric,6);
        g.at('case',0,1.181,0,.499,.432,.397,'3e433b',6);
        g.at('case',0,.867,0,.526,.119,.377,dark,6);
        g.at('tube',0,1.451,0,.242,.159,.248,graphite,6);
        g.group(matrix(translate(0,1.615,-.026),rx(p.pitch*.45)),()=>{
          g.at('ball',0,.008,0,.322,.413,.363,'ba8969',5);
          g.at('ball',0,.012,.038,.341,.393,.295,graphite,6);
          g.at('casing',0,-.076,-.084,.291,.185,.239,'535544',6);
          for(let i=0;i<3;i++)g.at('case',0,-.053-i*.035,-.194+i*.009,.222,.018,.033,'434537',6,rz(.07*i));
          g.at('case',0,.023,-.159,.317,.107,.079,dark,5);
          g.at('ball',0,.135,.007,.356,.235,.391,fabric,6);
          g.at('case',0,.093,-.059,.353,.054,.336,fabric,6);
          g.at('casing',0,.083,-.219,.343,.024,.195,fabric,6,rx(-.092));
          g.at('case',0,.159,-.139,.142,.079,.053,'34382d',6);
          g.at('block',0,.157,-.168,.109,.055,.006,milk,ink('17'),ry(PI));
          for(const s of [-1,1]){
            g.at('case',s*.082,.025,-.191,.127,.074,.042,'393b32',7,ry(-s*.12));
            g.at('case',s*.151,.034,-.077,.029,.045,.211,dark,5);
            g.at('case',s*.166,.086,.011,.036,.227,.053,graphite,4,rz(s*.168));
            g.at('casing',s*.174,-.005,.014,.075,.174,.132,dark,6);
            g.at('casing',s*.205,0,.012,.056,.136,.107,fabric,5);
          }
        });
        if(profile?.pack&&distance<9){
          const size=.184/Math.max(1,...profile.pack.map(q=>Math.max(Math.abs(q.x)/1.8,Math.abs(q.y)/1.5,Math.abs(q.z)/1.1)));
          g.group(matrix(translate(0,1.171,.284),scale(size,size,size)),()=>packModel(g,profile.pack));
        }else g.at('casing',0,1.171,.229,.406,.464,.19,'595c48',6);
      }
      for(const s of [-1,1]){
        if(!yard){
          g.at('case',s*.171,1.293,-.178,.087,.342,.074,'55563e',6,rz(s*.125));
          g.at('case',s*.163,1.272,-.226,.099,.085,.034,dark,5);
          g.at('case',s*.108,1.123,-.216,.164,.179,.095,fabric,6);
          g.at('case',s*.162,1.353,.128,.081,.249,.178,'343935',6);
        }
        g.group(matrix(translate(s*.126,.835,0),rx(walk*.485*s)),()=>{
          g.at('case',0,-.192,0,.223,.433,.28,fabric,yard?0:6);
          g.at('case',0,-.535,0,.181,.389,.223,yard?fabric:graphite,yard?0:6);
          if(!yard)g.at('casing',0,-.39,-.112,.185,.224,.117,'3a3b31',6);
          g.at('case',0,-.728,-.042,.212,.194,.345,dark,6);
        });
        const waving=yard&&s===1&&p.wave>0;
        const elbow=waving?[.468,1.405,-.046]:yard?[s*.327,1.055,walk*.099*s]:[s*.339,1.06,-.231];
        const hand=waving?[.486+Math.sin(frame.time*16)*.106,1.76,-.099]:yard?
          [s*.34,.843,walk*.155*s-.037]:s>0?[.265,1.19,-.338]:[.186,1.196,-.685];
        const sleeve=yard?(p.jacket?'435957':p.foreman?'e1e0db':fabric):fabric;
        g.bar([s*.246,1.34,.006],elbow,.187,sleeve,yard?0:6,'tube');
        g.at('ball',s*.269,1.32,-.055,.217,.227,.232,sleeve,yard?0:6);
        if(!yard)g.at('tube',s*.298,1.253,-.084,.203,.067,.219,orange,0,rx(.63));
        const forearm=yard?(p.jacket?sleeve:'a47353'):fabric;
        g.bar(elbow,hand,.149,forearm,yard?0:6,'tube');
        g.at('ball',...elbow,.183,.182,.194,yard?forearm:dark,yard?0:6);
        if(yard&&p.jacket){
          const along=t=>elbow.map((v,i)=>v+(hand[i]-v)*t);
          g.bar(along(.49),along(.62),.154,'b7c7c1',0,'tube');
          g.bar(along(.67),along(.83),.157,'293635',0,'tube');
        }
        g.at('case',...hand,.151,.137,.171,yard?'bd7d3c':dark,yard?0:6);
      }
    });
  }
}
