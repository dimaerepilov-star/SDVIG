import { matrix, translate, rx, ry, rz, scale, PI, mix, clamp } from './math.js';
import { rigModel, rigPose, tipAt } from './kaskad.js';
import { ink } from './materials.js';

const black='222628', graphite='323b40', slate='424e55',sand='eadbb1';
const ember='d85b24',brick='ab4021',orange='ed722d',rim='f4b65f';
const tween=(a,b,t)=>a.map((v,i)=>mix(v,b[i],t));
function band(g,from,to,lo,hi,width,color,finish=6){
  g.bar(tween(from,to,lo),tween(from,to,hi),width,color,finish,'nut');
}

// The helmet, padded mask and numbered jersey distinguish the opposing team
// from green-clad teammates even at the far end of a hall. Local +Z is forward.
function mask(g,fabric,full,id=0){
  const skin=['c6936a','9a6143','d8a277','b77f5b'][id%4];
  const shell=id%3===1?graphite:fabric;
  g.at('ball',0,.002,-.006,.309,.354,.342,black,6);
  g.at('ball',0,-.013,.064,.272,.311,.247,skin,6);
  g.at('helmet',0,.126,-.018,.361,.182,.399,shell,6,rx(-.09));
  g.at('nut',0,.058,-.017,.362,.039,.398,black,6,rx(-.09));
  g.at('casing',0,.076,.134,.328,.04,.22,shell,6,rx(.045));
  // Clear goggles and a fabric face cover. Keep warm skin visible around the eyes.
  g.at('ball',0,-.103,.076,.284,.162,.245,graphite,6,rx(-.11));
  g.at('casing',0,-.086,.164,.186,.095,.092,graphite,6,rx(-.264));
  g.at('case',0,-.038,.183,.059,.089,.056,graphite,6,rx(-.14));
  for(const s of [-1,1]){
    g.at('ball',s*.143,-.035,.001,.079,.111,.084,skin,6);
    g.at('case',s*.155,.013,.024,.036,.057,.154,slate,6);
    g.at('case',s*.151,-.056,.056,.031,.169,.043,black,6,rx(-.55));
    g.group(matrix(translate(s*.071,.011,.158),ry(s*.358)),()=>{
      g.at('case',0,0,0,.159,.119,.052,black,6);
      g.at('case',0,0,.022,.14,.088,.028,skin,6);
      if(!full)return;
      g.at('ball',-.008*s,-.003,.039,.064,.029,.016,'e7d4b8',6);
      g.at('ball',-.012*s,-.002,.046,.026,.031,.011,'302a25',6);
      g.at('case',0,.021,.041,.088,.016,.009,'563d31',6,rz(.091*s));
      g.at('case',s*.028,.034,.039,.057,.008,.01,'e8eff0',1);
      g.at('case',s*.059,-.014,.042,.006,.029,.006,'b5cfcb',1);
    });
    if(full){
      g.at('case',s*.108,.148,-.025,.028,.067,.219,shell,6,rz(-s*.41));
      g.at('block',s*.157,.077,.037,.018,.028,.104,sand,6,ry(s*.28));
      g.at('case',s*.083,-.074,.167,.089,.019,.016,slate,6,ry(s*.52));
    }
  }
  if(full){
    g.at('case',0,.135,.153,.073,.064,.028,sand,6,rx(-.39));
    g.at('block',0,.135,.168,.052,.045,.009,black,ink(String(id+1).padStart(2,'0')),rx(-.39));
    g.at('case',0,.019,.193,.026,.022,.021,black,6);
    for(let i=0;i<2;i++)g.at('case',0,-.084-i*.029,.212-i*.008,.135-i*.016,.013,.014,slate,6,rx(-.27));
  }
}

// Two equal leg segments meet at the forward knee. The supporting boot stays
// planted while the other clears the floor, then the feet exchange roles.
function leg(g,s,hips,stride,lift,full){
  const x=s*.127,start=[x,hips,0],foot=[x*1.14,.122+lift,stride];
  const dy=hips-foot[1],d=Math.hypot(dy,stride);
  const bend=Math.sqrt(Math.max(.0008,.411**2-d*d*.25));
  const knee=[x*1.17,hips-dy*.5+stride/d*bend,stride*.5+dy/d*bend];
  g.bar(start,knee,.237,slate,6,'cloth');
  g.at('ball',...knee,.2,.219,.211,graphite,6);
  g.bar(knee,foot,.192,graphite,6,'cloth');
  g.at('case',knee[0],knee[1]-.015,knee[2]+.086,.164,.174,.102,black,6);
  const boot=matrix(translate(...foot),ry(s*.09),rx(lift*1.82));
  g.group(boot,()=>{
    g.at('case',0,-.029,.041,.184,.141,.297,black,6);
    g.at('ball',0,-.036,.138,.184,.124,.171,black,6);
    g.at('case',0,-.095,.055,.202,.054,.336,'181c1d',6);
    if(full){
      g.at('case',0,.029,.08,.157,.093,.149,'393937',6,rx(.2));
      g.at('block',0,.069,.11,.143,.029,.024,'6c685b',6);
    }
  });
  if(!full)return;
  band(g,knee,foot,.54,.67,.21,'716e5f');
  band(g,knee,foot,.66,.72,.21,'a1a28e');
  band(g,knee,foot,.04,.17,.198,black);
  const pocket=tween(start,knee,.41);
  g.at('case',pocket[0]+s*.105,pocket[1],pocket[2],.067,.169,.149,'394247',6,rx(-stride*.8));
  g.at('case',knee[0],knee[1],knee[2]+.143,.091,.022,.014,slate);
}

function at(m,x,y,z){
  return [0,1,2].map(i=>m[i]*x+m[i+4]*y+m[i+8]*z+m[i+12]);
}

function arm(g,s,torso,pose,model,ready,loading,out,fabric,full){
  const shoulder=at(torso,s*.242,.461,.002);
  const reach=.72+(model.front-.72)*.44;
  let hand=s<0?at(pose,-.81,-.65,0):at(pose,reach,model.shotgun?-.47:-.395,.05);
  if(s>0)hand=tween(hand,at(pose,.32,-1.03,-.12),loading);
  if(s>0)hand=tween(hand,[.396,1.877,.127],out);
  // Bend both elbows out from the chest. The glove endpoints follow the
  // animated mesh, including compact builds and the longer sporting variant.
  const mid=tween(shoulder,hand,.52);
  const elbow=s<0?[mid[0]-.159,mid[1]-.183-ready*.025,mid[2]-.086]:
    [mid[0]+.142,mid[1]-.197,mid[2]+.045];
  if(s>0&&out)elbow[1]+=out*.141;
  g.at('ball',...shoulder,.218,.221,.243,fabric,6);
  g.bar(shoulder,elbow,.206,fabric,6,'cloth');
  band(g,shoulder,elbow,.7,.785,.194,brick);
  band(g,shoulder,elbow,.32,.49,.224,sand);
  g.at('ball',...elbow,.166,.167,.172,graphite,6);
  g.bar(elbow,hand,.162,brick,6,'cloth');
  band(g,elbow,hand,.57,.956,.152,graphite);
  g.at('ball',...hand,.138,.135,.158,black,6);
  if(full){
    band(g,elbow,hand,.73,.81,.157,'676e6a');
    g.at('ball',hand[0]-s*.041,hand[1]+.042,hand[2]-.028,.068,.071,.085,graphite,6);
    for(let i=0;i<4;i++){
      const dz=(i-1.5)*.032;
      g.at('case',hand[0]+s*(.057-Math.abs(dz)*.27),hand[1]+.011,hand[2]+dz,.061,.099-.28*Math.abs(dz),.03,graphite,6,rz(-s*.18));
    }
    g.at('case',elbow[0]+s*.061,elbow[1],elbow[2],.067,.111,.114,black,6);
  }
}

function jersey(g,id,fabric,full){
  const number=ink(String(id+1).padStart(2,'0'));
  g.at('jersey',0,.255,0,.59,.63,.403,fabric,6);
  g.at('jersey',0,.246,.003,.525,.493,.425,brick,6);
  g.at('casing',0,.291,.071,.419,.348,.289,fabric,6);
  g.at('nut',0,.053,0,.513,.101,.39,black,6);
  g.at('nut',0,.558,0,.229,.147,.206,graphite,6);
  g.at('nut',0,.501,0,.334,.095,.33,black,6);
  for(const s of [-1,1]){
    g.at('case',s*.157,.368,.18,.082,.337,.089,graphite,6,rz(-s*.093));
    g.at('case',s*.176,.51,.035,.092,.084,.269,graphite,6,rx(.14));
    g.at('case',s*.157,.368,.226,.059,.105,.023,sand,6);
    if(full){
      g.at('case',s*.166,.092,.183,.127,.147,.108,slate,6);
      g.at('block',s*.166,.127,.239,.116,.032,.016,black,6);
      g.at('case',s*.168,.211,.216,.063,.045,.04,black,6);
      g.at('case',s*.16,.226,-.206,.073,.279,.067,black,6,rz(-s*.12));
    }
  }
  g.at('case',0,.3,.221,.214,.172,.028,sand,6);
  g.at('block',0,.304,.236,.159,.099,.009,black,number);
  g.at('case',0,.059,.19,.115,.068,.047,'777c70',0);
  g.at('case',0,.279,-.202,.311,.326,.131,graphite,6);
  g.at('block',0,.316,-.273,.182,.111,.013,sand,number,ry(PI));
  g.at('block',0,.184,-.271,.266,.033,.014,rim,6);
}

export function competitor(g,t,time,eye,kit,flash){
  const r=t.rival;
  if(!r||!kit||t.hp<=0&&r.retired>=1.5)return;
  const full=Math.hypot(eye[0]-t.x,eye[2]-t.z)<18;
  const fabric=[ember,orange,'d25529'][t.id%3];
  const pace=clamp(r.speed/1.82,0,1),walk=Math.cos(r.phase)*pace;
  const hips=.925+Math.cos(2*r.phase)*.015*pace;
  const breath=Math.sin(time*2.7+t.id*1.52);
  const out=clamp(r.retired*3,0,1),model=kit.model;
  const loading=r.reload&&!flash?Math.sin(PI*clamp(r.reload/kit.reloadTime,0,1)):0;
  const ready=flash?1:Math.max(clamp(t.charge*1.9,0,1),clamp(r.follow*1.38,0,1));
  const kick=flash?0:r.follow*r.follow;
  const low=1-ready;
  const turn=.24+.075*walk-ready*.15;
  const torso=matrix(translate(0,hips+.008*breath,0),ry(turn),rx(.055+.112*pace+.045*ready));
  const root=matrix(translate(t.x,0,t.z),ry(r.yaw));
  const pose=matrix(translate(0,t.y-low*(.119-.023*walk)-loading*.08,-kick*.067),
    ry(PI),rx(r.pitch*ready+kick*.143),translate(.25,-.28,-.291),
    ry(low*.83),rx(-low*(.275+.083*pace+.039*walk)-loading*.36-out*.81),
    rz(.64*loading),translate(-.25,.28,.291),rigPose(model,r.depth));
  g.group(root,()=>{
    g.at('nut',0,.009,0,.674,.012,.48,'47463e',8);
    g.at('case',0,hips-.057,0,.437,.192,.301,graphite,6);
    for(const s of [-1,1])leg(g,s,hips,s*walk*.236,Math.max(0,-s*Math.sin(r.phase))*.133*pace,full);
    g.group(torso,()=>{
      jersey(g,t.id,fabric,full);
      const look=r.mode==='search'?.49*Math.sin(time*4+t.id):r.mode==='patrol'?.22*Math.sin(time*1.85+t.id):0;
      g.group(matrix(translate(-.091*ready,.739-.058*ready,.019),ry(look-turn*.9),
        rx(-.034-.068*pace+.029*breath-r.pitch*.73+.112*ready),rz(-.145*ready),scale(.869,.863,.887)),
        ()=>mask(g,fabric,full,t.id));
    });
    g.group(pose,()=>rigModel(g,kit.gear,model,false));
    for(const s of [-1,1])arm(g,s,torso,pose,model,ready,loading,out,fabric,full);
  });
  if(flash)return tipAt(matrix(root,pose),model);
}

// A waiting teammate sits upright. Keep the team's colour and the medical marker
// above their head clear from every approach direction.
export function waiting(g,p){
  g.group(matrix(translate(p.x,p.y??0,p.z),ry(PI-p.yaw)),()=>{
    const fabric=p.id%2?'666953':'66685e';
    g.group(matrix(translate(0,.32,0),rx(-.24)),()=>{
      jersey(g,p.id-1,fabric,true);
      g.group(matrix(translate(0,.727,.018),rx(.47),scale(.87,.86,.89)),()=>mask(g,fabric,true,p.id-1));
    });
    for(const s of [-1,1]){
      const knee=[s*.201,s<0?.42:.174,.389],boot=[s*.227,.101,s<0?.697:.811];
      g.bar([s*.115,.302,0],knee,.216,graphite,6,'nut');
      g.bar(knee,boot,.181,slate,6,'nut');
      g.at('case',...boot,.186,.259,.198,black,6,rx(.5));
      const shoulder=[s*.243,.77,-.087],elbow=[s*.362,.385,-.17];
      g.at('ball',...shoulder,.218,.221,.243,fabric,6);
      g.bar(shoulder,elbow,.172,fabric,6,'nut');
      band(g,shoulder,elbow,.28,.42,.18,'dd8c46');
      g.at('ball',...elbow,.174,.165,.173,graphite,6);
      g.bar(elbow,[s*.401,.109,-.284],.153,fabric,6,'nut');
      g.at('case',s*.401,.081,-.284,.151,.117,.211,black,6);
    }
  });
}
