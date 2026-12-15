import { $ } from './icons.js';
import { Batch } from './render.js';
import { movingScene, yardVest } from './environment.js';
import { industrialProp } from './factory.js';
import { ink } from './materials.js';
import { tree, van, container } from './yard.js';
import { clamp, matrix, translate, rx, ry, rz, scale, mix, project } from './math.js';
import { sound } from './audio.js';
import { plantModel, plantMotion, sections } from './yard-orders.js';

const colors={
  wall:['9b6853',10],roof:['586160',11],lamp:['f5dfab',2],post:['727c76',8],
  rack:['727b78',8],cargo:['9e7a53',9],drum:['8e5743',8],gate:['66716a',11],
  fence:['636962',12],booth:['687b77',11],rail:['b89347',8],deck:['8e8d82',3],
  stop:['d2ac61',8],pipe:['7f8380',8],bollard:['bf9b54',8]
};
const amber='ffd078',green='9ac98b';
const iron='333c39',steel='69756f',cream='e6dfc9',stripe='d7ae53',oxide='ad6c52';
const checked=p=>Boolean(p.by);
const pointsOf=frame=>frame?.yard?.points??[];

const words=(g,text,x,y,z,w,h,color)=>g.at('block',x,y,z,w,h,.008,color,ink(text));
const tube=(g,a,b,w,color)=>g.bar(a,b,w,color,8,'tube');

function windowBank(g,w,h,panes){
  g.at('block',0,0,0,w,h,.116,iron);
  const count=Math.max(2,Math.round(w/.89));
  const palette=['496365','718081','486060','9da399','567273','697875','4b5957'];
  for(let i=0;i<count;i++)for(let row=0;row<2;row++)
    g.at('block',w*((i+.5)/count-.5),(row-.5)*h/2,.065,w/count-.064,h/2-.055,.024,
      palette[(panes+3*i+row)%palette.length],13);
  g.at('block',0,h/2+.065,.009,w+.18,.137,.24,oxide,10);
  g.at('block',0,-h/2-.062,.061,w+.21,.124,.29,'9b9686',8);
}

function wing(g,x,z,width,turn,windows,index,y){
  g.group(matrix(translate(x,y,z),ry(turn)),()=>{
    g.at('block',0,.66,0,width+.02,1.32,.132,'9a9381',8);
    g.at('block',0,1.31,.024,width+.04,.105,.152,'aaa293',8);
    g.at('block',0,5.19,.01,width+.19,.186,.39,iron,8);
    g.at('block',0,4.84,0,width,.124,.14,oxide,10);
    if(!windows)return;
    const count=Math.round(width/4.15);
    for(let i=0;i<count;i++){
      const bayWidth=width/count;
      g.group(translate(bayWidth*(i+.5)-width/2,3.54,.069),()=>
        windowBank(g,bayWidth-.51,1.47,index+i));
      g.at('block',bayWidth*i-width/2+.065,2.52,.07,.187,4.96,.14,'875e4a',10);
    }
    if(width>5){
      const px=.38-width/2;
      tube(g,[px,.26,.23],[px,5.05,.23],.147,steel);
      tube(g,[px,.3,.23],[px,.12,.43],.147,steel);
      for(const y of [.5,2.1,3.8,4.9])g.at('tube',px,y,.23,.184,.078,.184,iron,8);
    }
  });
}

function entrance(g,x,z,side){
  g.group(translate(x,0,z),()=>{
    g.at('block',.93,4.95,.49,7.88,1.44,.42,'456357',8);
    g.at('block',-2.305,4.95,.737,1.409,1.44,.073,stripe,8);
    words(g,'17',-2.305,4.95,.781,1.08,.89,'343528');
    words(g,'СБОРОЧНЫЙ',1.64,4.95,.712,5.85,.69,cream);
    g.at('block',.93,5.71,.56,8.16,.114,.62,iron,8);
    g.at('block',0,4.12,.62,8.16,.17,1.05,iron,11);
    g.at('block',0,4.04,1.15,8.16,.12,.13,oxide,8);
    for(const x of [-2.31,-.15,2.01,4.15]){
      g.bar([x,5.61,.39],[x,5.87,1.02],.065,steel);
      g.at('block',x,5.87,1.06,.53,.105,.36,steel,8);
      g.at('block',x,5.81,1.06,.44,.021,.28,'f5ddaf',2);
    }
    for(const x of [-3.57,3.57]){
      g.at('block',x,2.08,.51,.22,4.16,.32,iron,8);
      g.at('block',x,1.52,.71,.37,3.04,.094,stripe,8);
      for(let i=0;i<7;i++)g.at('block',x,.26+i*.414,.765,.398,.157,.021,iron,0,rz(.41));
      g.at('block',x,3.42,.731,.143,.199,.058,'efc778',2);
    }
    g.at('block',6.73*side,3.03,.42,2.3,.99,.18,cream,8);
    words(g,'ВХОД',6.73*side,3.11,.519,1.89,.43,'38574b');
    g.at('block',6.73*side,2.73,.521,1.78,.036,.025,'476d54');
    for(let i=0;i<11;i++)g.at('block',.59*(i-5),.013,3.81,.195,.017,1.46,stripe,8,ry(.46));
  });
}

function gate(g,b,startZ,west){
  const {x,z,w,d,h,y}=b;
  const leaves=Math.abs(z-(startZ-30.66))<.2&&y<.08&&h>3.7;
  g.group(translate(x,y,z),()=>{
    g.at('block',0,h/2,0,w,h,d,leaves?'668275':'627369',11);
    const front=d/2;
    if(leaves){
      for(const side of [-1,1])g.at('block',side*(w/2-.037),h/2,front+.037,.076,h+.02,.088,iron);
      for(const k of [.1,h/2,h-.1])g.at('block',0,k,front+.044,w,.095,.092,iron,8);
      for(let i=0;i<2;i++)g.bar([-w*.45,.13+i*h/2,front+.061],[w*.45,(i+1)*h/2-.065,front+.061],.089,'3f6358',8);
    }
    if(Math.abs(z-(startZ-42.46))<.34){
      g.at('block',0,2.2,front+.025,2.63,.544,.066,stripe,8);
      words(g,'СЕКТОР',-.36,2.2,front+.067,1.52,.313,'38382b');
      words(g,west?'05':'02',.74,2.2,front+.068,.42,.313,'38382b');
    }
    if(west&&Math.abs(z-(startZ-32))<.1&&w>4){
      words(g,'ПРИЁМКА',0,.76,front+.011,3.21,.56,cream);
    }
    if(Math.abs(z-(startZ-22))<.21){
      g.at('block',0,h*.64,front-.05,w+.45,.726,.231,'4f6056',8);
      words(g,'СКЛАД',0,h*.64,front+.077,w-.56,.46,cream);
    }
  });
}

function flight(g,s){
  const rise=Math.abs(s.to-s.from),lo=Math.min(s.from,s.to);
  const alongX=s.alongX,positive=s.to>s.from;
  const length=alongX?s.x2-s.x1:s.z2-s.z1,width=alongX?s.z2-s.z1:s.x2-s.x1;
  const x=alongX?(positive?s.x1:s.x2):(s.x1+s.x2)/2;
  const z=alongX?(s.z1+s.z2)/2:(positive?s.z1:s.z2);
  const turn=alongX?(positive?0:Math.PI):(positive?-Math.PI/2:Math.PI/2);
  const steps=Math.max(1,Math.round(rise/.183)),run=length/steps;
  g.group(matrix(translate(x,lo,z),ry(turn)),()=>{
    for(let i=0;i<steps;i++){
      const y=rise*(i+1)/steps;
      g.at('block',(i+.5)*run,y-.062,0,run+.026,.124,width,steel,12);
      g.at('block',i*run+.028,y+.007,0,.053,.015,width,stripe,8);
    }
    for(const side of [-1,1])g.bar([0,-.077,side*width*.47],[length,rise-.077,side*width*.47],.138,iron,8);
  });
}

function railing(g,b,stairs){
  const {x,z,w,d,h,y}=b;
  const flight=stairs.find(s=>!s.alongX&&d>3&&y<.1&&x>s.x1-.12&&x<s.x2+.12&&z>s.z1&&z<s.z2);
  const ends=w>d?[[x-w/2,z],[x+w/2,z]]:[[x,z-d/2],[x,z+d/2]];
  const bases=ends.map(([,z])=>flight?mix(flight.from,flight.to,clamp((z-flight.z1)/(flight.z2-flight.z1),0,1)):y);
  const height=flight?1.05:h;
  for(const step of [0,.5,1]){
    const [x,z]=ends[0].map((p,i)=>mix(p,ends[1][i],step));
    const base=mix(...bases,step);
    tube(g,[x,base,z],[x,base+height,z],.081,stripe);
  }
  for(const bar of [.55,1]){
    const level=height*bar;
    tube(g,[ends[0][0],bases[0]+level,ends[0][1]],[ends[1][0],bases[1]+level,ends[1][1]],.081,stripe);
  }
}

function chimney(g,x,z,h,w){
  const band=ry(Math.PI/8);
  for(const [low,high,tint] of [[0,.61,'805c4b'],[.61,.75,cream],[.75,.855,oxide],[.855,.947,cream],[.947,1,oxide]]){
    const width=w*(1-(low+high)*.123);
    g.at('tube',x,h*(low+high)/2,z,width,h*(high-low),width,tint,low===0?10:8,band);
    g.at('tube',x,h*high-.05,z,width+.106,.14,width+.106,iron,8,band);
  }
  const ring=w*.93,radius=ring/2;
  g.at('tube',x,h*.61,z,ring,.18,ring,iron,8,band);
  for(let i=0;i<12;i++){
    const point=i=>[x+radius*Math.cos(i*Math.PI/6),h*.61+1.04,z+radius*Math.sin(i*Math.PI/6)];
    const top=point(i);
    tube(g,[top[0],h*.61,top[2]],top,.048,iron);
    tube(g,top,point(i+1),.044,iron);
  }
  for(const side of [-1,1])tube(g,[x+side*.226,4,z+w*.44],[x+side*.226,h,z+w*.31],.058,iron);
  for(let y=4.2;y<h;y+=.42){
    const railZ=z+w*mix(.44,.31,(y-4)/(h-4));
    tube(g,[x-.226,y,railZ],[x+.226,y,railZ],.044,iron);
  }
}

function yardServices(g,x,z,side){
  for(const [dx,dz,h,w] of [[-10.6,38,26,3.56],[-17.7,44,21,3.08]])chimney(g,x+dx*side,z-dz,h,w);
  for(const [i,tint] of [oxide,steel,'96583c'].entries()){
    const p=z-34.42-i*.71;
    tube(g,[x-25.78,7.09,p],[x+24.73,7.09,p],.34,tint);
    for(let a=-24;a<=24;a+=3)tube(g,[x+a,7.09,p],[x+a+.1,7.09,p],.44,iron);
    for(const side of [-1,1]){
      const px=x+(side<0?-25.78:24.73)+(i-1)*.65;
      tube(g,[px,7.09,z-18],[px,7.09,z-45.31],.38,tint);
      tube(g,[px,1.8,z-18],[px,7.09,z-18],.38,tint);
    }
  }
  for(const side of [-1,1]){
    const base=x+side*5.31,lamp=base-side*1.86;
    for(const dz of [3.62,13.77]){
      const p=z-dz;
      g.at('block',base,.41,p,.4,.82,.423,'94907f',8);
      tube(g,[base,.7,p],[base,6.69,p],.186,steel);
      g.bar([base,6.25,p],[lamp,6.92,p],.084,iron,8);
      g.bar([base,6.66,p],[lamp,6.92,p],.067,steel,8);
      g.at('block',lamp,6.92,p,.76,.14,.42,iron,8);
      g.at('block',lamp,6.84,p,.68,.032,.34,'eddeb3',2);
    }
    let tail=[base,6.55,z+5.25];
    for(let i=1;i<=16;i++){
      const t=i/8%1,head=[base,6.55-2*t*(1-t),z+5.25-i*19.02/16];
      tube(g,tail,head,.029,iron);
      tail=head;
    }
  }
}

export function buildYard17(scene){
  const g=new Batch(),{width:w,depth:d,startX,startZ}=scene;
  const west=scene.seed===17005,side=west?-1:1;
  g.at('block',w/2,-.25,d/2,w+90,.38,d+90,'7d8058',15);
  g.at('block',w/2,-.09,d/2,104,.18,95,'939081',3);
  g.at('block',startX,-.038,startZ-12.6,8.4,.08,39,'615e55',8);
  for(const side of [-1,1]){
    g.at('block',startX+side*3.35,.007,startZ-12.5,.10,.013,32,'d5b375');
    for(let i=0;i<9;i++)g.at('block',startX+side*.10,.008,startZ-24+i*3.26,.07,.013,1.54,'d3b88c');
    g.at('block',startX+side*5.24,.006,startZ-6.1,2.15,.019,20.3,'626744',15);
    g.at('block',startX+side*4.235,.06,startZ-6.1,.235,.12,20.3,'a6a18b',8);
  }
  const stairs=scene.district?.stairs??[];
  entrance(g,startX,startZ-31,side);
  yardServices(g,startX,startZ,side);
  if(west){
    g.at('block',startX-16,4.282,startZ-19.02,4.88,1.044,.124,'405f68',8);
    words(g,'05',startX-17.786,4.282,startZ-18.92,.824,.607,cream);
    words(g,'СКЛАД',startX-15.394,4.282,startZ-18.92,2.90,.50,cream);
    for(const x of [15.36,18.64])g.at('block',startX-x,.012,startZ-30.48,.107,.008,12.88,stripe);
    for(let i=0;i<10;i++)g.at('block',startX-23.27,.013,startZ-22.81-1.054*i,.115,.008,.677,stripe);
  }
  for(const [i,b] of scene.blocks.entries()){
    const {x,z,w,d,h,angle=0,y=0,prop}=b;
    if(prop==='dispatch'||prop==='conveyor'){plantModel(g,b,side);continue;}
    if(prop==='deck')continue;
    if(prop==='tree'){g.group(translate(0,y,0),()=>tree(g,x,z,h/.68,i*3));continue;}
    if(prop==='rail'){railing(g,{...b,y},stairs);continue;}
    if(prop==='rack'){
      g.group(matrix(translate(x,y,z),ry(-angle),scale(w/2.88,h/3.54,d/1.26)),()=>
        industrialProp(g,{x:0,z:0,w,d,prop}));
      continue;
    }
    if(prop==='gate'){gate(g,{...b,y},startZ,west);continue;}
    if(prop==='post'&&Math.abs(Math.abs(x-startX)-5.31)<.05&&z>startZ-14)continue;
    if(prop==='lamp'){
      g.at('block',x,y+h*.63,z,w,h*.48,d,iron,8);
      g.at('block',x,y+h*.33,z,w*.94,.048,d*.83,'f4e3bf',2);
      continue;
    }
    const turn=ry(-angle);
    if(prop==='truck'||prop==='van'||prop==='container'){
      const freight=prop==='container';
      const sideways=d>w;
      const model=freight?container:van;
      // The delivery mesh faces -X. With a long Z footprint its nose faces the approach.
      g.group(matrix(translate(x,y,z),ry(-angle+(sideways?Math.PI/2:0)),
        scale(Math.max(w,d)/(freight?6.14:7.54),h/(freight?2.65:3.18),Math.min(w,d)/(freight?2.64:2.72))),
        ()=>model(g,{x:0,z:0}));
      continue;
    }
    if(prop==='drum'&&Math.abs(x-startX+side*4.05)<.02&&Math.abs(z-startZ+19.08)<.02){
      for(const [u,v] of [[.34,-.16],[-.34,-.16],[0,-.67]]){
        g.at('tube',x+u,y+.45,z+v,.585,.9,.585,'3f546c',8);
        for(const h of [.044,.31,.62,.879])g.at('tube',x+u,y+h,z+v,.61,.038,.61,steel,8);
      }
      continue;
    }
    if(prop==='bench'&&west){
      g.at('block',x,.51,z,w,1,d,'526a72',8);
      g.at('block',x,1.04,z,w+.055,.088,d+.05,'b2895b',9);
      g.group(matrix(translate(x-.44,1.58,z),ry(Math.PI/2)),()=>{
        g.at('block',0,0,0,d,1.074,.12,'435964',8);
        words(g,'ПРИЁМКА',0,.1,.079,2.19,.47,cream);
      });
      continue;
    }
    const [paint,material]=west&&prop==='wall'?['798c92',11]:colors[prop]??['89897f',8];
    const shape=prop==='drum'||prop==='bollard'?'tube':'block';
    g.at(shape,x,y+h/2,z,w,h,d,paint,material,turn);
    if(prop==='wall'&&h>=5&&w>=4&&d<.6&&z>=startZ-31){
      const isGateWall=Math.abs(z-(startZ-31))<.55;
      const isWarehouseEnd=z>startZ-23&&(x-startX)*side>18;
      wing(g,x,z+d/2,w,0,!isGateWall&&!isWarehouseEnd,i,y);
    }
    if(prop==='wall'&&h>=5&&d>=6&&w<.6&&z>startZ-31){
      const facing=x<startX?1:-1;
      wing(g,x+facing*w/2,z,d,facing*Math.PI/2,true,i,y);
    }
    if(prop==='drum'){
      for(const lift of [.15,.84])g.at(shape,x,y+h*lift,z,w*1.04,.046,d*1.04,'585f5c',8,turn);
    }
  }
  for(const s of stairs)flight(g,s);
  const lane=startZ-33.06;
  for(const offset of [1.38,4.27]){
    const x=startX+side*offset;
    g.at('block',x,.014,lane,1.08,.008,.109,cream);
    for(const dir of [-1,1])g.at('block',x+side*.37,.014,lane+.135*dir,.422,.008,.111,cream,0,ry(side*dir*.715));
  }
  g.group(matrix(translate(startX+side*5.312,2.904,startZ-38.94),ry(-side*Math.PI/2)),()=>{
    g.at('block',0,0,0,2.455,.531,.065,'27483c');
    g.at('block',0,0,.043,2.375,.454,.026,cream);
    words(g,'ПЛОЩАДКА',0,0,.064,2.147,.294,'27483c');
  });
  for(const d of scene.district?.decks??[]){
    const w=d.x2-d.x1,l=d.z2-d.z1;
    g.at('block',d.x1+w/2,d.y-.105,d.z1+l/2,w,.21,l,'aaa79a',3);
  }
  return g;
}

function nearby(points,player){
  if(!player)return null;
  let choice=null,distance=2.2;
  for(const point of points){
    if(checked(point)||Math.abs(point.y-(player.y??0))>.65)continue;
    const gap=Math.hypot(point.x-player.x,point.z-player.z);
    if(gap<=distance){choice=point;distance=gap;}
  }
  return choice;
}

const atCase=(s,p)=>s && p && Math.abs(s.y-p.y)<=.65 && Math.hypot(s.x-p.x,s.z-p.z)<=1.65;

function serviceCase(g,s,angle,side){
  if(!s)return;
  g.group(matrix(translate(s.x,s.y,s.z),ry(side*Math.PI/15)),()=>{
    const enamel='285044';
    g.at('casing',0,-.165,0,.652,.33,.514,'90918b',8);
    g.at('case',0,.085,0,.628,.17,.502,steel,8);
    g.at('block',0,.176,0,.625,.018,.5,iron);
    for(const dir of [-1,1]){
      g.at('case',0,.164,dir*.241,.644,.311,.024,enamel,8);
      g.at('case',dir*.308,.164,0,.024,.311,.483,enamel,8);
      g.at('case',dir*.214,.251,.26,.061,.099,.026,steel,8);
    }
    g.at('block',0,.178,.255,.29,.12,.012,cream);
    words(g,'ЯЩИК 17',0,.183,.263,.236,.065,iron);
    if(angle>.01){
      for(let i=0;i<s.lamps;i++){
        const z=(i-.5)*.215;
        g.at('ball',-.106,.243,z,.132,.107,.116,cream);
        tube(g,[-.236,.243,z],[-.153,.243,z],.05,steel);
      }
      for(let i=0;i<s.bolts;i++){
        const x=.081+i*.051;
        tube(g,[x,.211,-.066],[x,.211,-.188],.016,'bcbdb9');
        g.at('tube',x,.211,-.066,.034,.023,.034,steel,8,rx(1.57));
      }
      g.at('tube',.15,.222,.102,.164,.073,.164,'c46038',8);
      g.at('tube',.15,.26,.102,.101,.006,.101,iron,8);
    }
    g.group(matrix(translate(0,.325,-.251),rx(-angle)),()=>{
      g.at('case',0,0,.254,.659,.046,.528,enamel,8);
      g.at('case',0,.061,.254,.26,.041,.045,stripe);
      for(const s of [-1,1])g.at('case',s*.105,.036,.254,.019,.053,.025,steel,8);
    });
  });
}

function listItem(label,detail){
  const row=document.createElement('li');
  const title=document.createElement('span');
  const value=document.createElement('span');
  title.textContent=label;
  value.textContent=detail;
  row.append(title,value);
  return row;
}

const empty=[];
const noFlashes=new Map();
const yardScene={goal:'yard'};
const yawBetween=(a,b,t)=>a+Math.atan2(Math.sin(b-a),Math.cos(b-a))*t;

export class Yard17 {
  static controls='<dl><div><dt>WASD · Shift</dt><dd>Ходьба и бег</dd></div><div><dt>Мышь · Стрелки</dt><dd>Осмотр</dd></div><div><dt>F</dt><dd>Помахать рукой</dd></div><div><dt>J · B · N</dt><dd>Куртка, рюкзак, персонаж</dd></div><div><dt>E</dt><dd>Пульт, линия, точка или ящик</dd></div><div><dt>Tab · Q</dt><dd>Карта · Заказ или обход</dd></div><div><dt>R</dt><dd>Новый обход после осмотра</dd></div><div><dt>H</dt><dd>Скрыть или вернуть панели</dd></div><div><dt>Esc</dt><dd>Пауза</dd></div></dl>';

  constructor(send,notice,openDesk){
    this.openDesk=openDesk;
    this.send=send;
    this.notice=notice;
    this.host=$('yard17');
    this.labels=new Map();
  }

  enter(scene){
    this.scene=scene;
    this.side=scene.seed===17005?-1:1;
    this.stations=scene.blocks.filter(b=>b.prop==='conveyor'||b.prop==='dispatch');
    this.inspection=false;
    this.passes=[];
    this.order=null;
    this.lastPlayers=new Map();
    this.previousPlayers=new Map();
    this.signature='';
    this.walk=0;
    this.lid=null;
    this.foot=0;
    this.labels.clear();
    $('yard17-markers').replaceChildren();
    $('yard17-points').replaceChildren();
    $('yard17-members').replaceChildren();
    $('yard17-progress').textContent='Ждём данные обхода…';
    $('yard17-team-count').textContent='Смена';
    $('yard17-prompt').hidden=true;
    this.host.classList.remove('yard17-hidden');
    this.host.hidden=false;
  }

  leave(){this.host.hidden=true;}

  key(e,down,player,frame){
    if(!['KeyF','KeyE','KeyR','KeyH','KeyJ','KeyB','KeyN','Space','Tab','KeyQ'].includes(e.code))return false;
    e.preventDefault();
    if(!down||e.repeat)return true;
    const points=pointsOf(frame);
    if(e.code==='KeyH')this.host.classList.toggle('yard17-hidden');
    if(e.code==='KeyQ'&&this.order){this.inspection=!this.inspection;this.host.classList.remove('yard17-hidden');}
    if(this.order&&player&&(e.code==='Tab'||e.code==='KeyE'&&player.station>=0)){
      this.inspection=false;
      this.host.classList.remove('yard17-hidden');
      this.openDesk(this.scene.id,player.station);
      return true;
    }
    if(e.code==='KeyF')this.send('wave');
    if(player && e.code==='KeyJ')this.send('jacket',{id:player.jacket?0:1});
    if(player && e.code==='KeyB')this.send('bag',{id:player.backpack?0:1});
    if(player && e.code==='KeyN')this.send('foreman',{id:player.foreman?0:1});
    if(e.code==='KeyE'){
      const box=frame?.yard?.supply;
      if(atCase(box,player)){
        this.send('supply',{id:box.id,rev:box.revision});
        return true;
      }
      const point=nearby(points,player);
      if(point){this.inspection=true;this.send('inspect',{id:point.id,rev:frame.yard.round});}
      else if(points.some(p=>!checked(p)))this.notice('Подойдите к жёлтой метке на том же уровне.');
    }
    if(e.code==='KeyR'&&points.length===3&&points.every(checked))
      this.send('nextRound',{rev:frame.yard.round});
    return true;
  }

  update(frame,state,playing){
    this.previousPlayers=this.lastPlayers;
    this.lastPlayers=new Map(frame.players.map(p=>[p.id,p]));
    const self=this.lastPlayers.get(state.me.id);
    const old=this.previousPlayers.get(self.id);
    const box=frame.yard?.supply;
    if(box && this.lid?.revision!==box.revision){
      const target=box.open?1.816:0;
      if(this.lid && playing && Math.hypot(box.x-self.x,box.z-self.z)<9)sound.play('latch',.68);
      this.lid={revision:box.revision,from:this.lid?.to??target,to:target,at:performance.now()};
    }
    if(playing&&old){
      if(old.foreman!==self.foreman)this.notice(self.foreman?'Мастер участка':'Рабочий');
      if(old.jacket!==self.jacket)this.notice(self.jacket?'Куртка надета':'Куртка снята');
      if(old.backpack!==self.backpack)this.notice(self.backpack?'Рюкзак надет':'Рюкзак снят');
      this.walk+=Math.hypot(self.x-old.x,self.z-old.z);
      if(this.walk>1.49){
        this.walk%=1.49;
        this.foot^=1;
        sound.play('step',.74,this.foot?.14:-.14);
      }
    }

    const points=pointsOf(frame);
    const names=new Map((state.team??[]).map(p=>[p.id,p.name]));
    names.set(state.me.id,state.me.name);
    const roster=frame.players.map(p=>[p.id,p.name||names.get(p.id)||'Игрок',p.area,p.vest]);
    this.order=state.order;
    if(this.order)for(const b of this.stations){
      if(!b.line)continue;
      const line=this.order.lines[b.line-1];
      const pass=line.running?Math.floor((frame.time+b.line*1.17)*.84/3.08):-1;
      if(playing && pass>=0 && this.passes[b.line]!==pass){
        const dx=b.x-self.x,dz=b.z-self.z,distance=Math.hypot(dx,dz,self.y||0);
        if(distance<11)sound.play('rollers',.8*clamp((11-distance)/9,0,1),
          (dx*Math.cos(self.yaw)+dz*Math.sin(self.yaw))/Math.max(1,distance));
      }
      this.passes[b.line]=pass;
    }
    const job=(!this.inspection && this.order)||null;
    const signature=JSON.stringify([frame.yard?.round,points,roster,job?.number,job?.lines.map(l=>[l.running,l.ready])]);
    if(this.signature===signature)return;
    this.signature=signature;

    const done=points.filter(checked).length;
    const header=this.host.querySelector('.yard17-panel');
    header.querySelector('h2').textContent=job?'Сортировочная':'Двор 17';
    header.setAttribute('aria-label',job?'Заказ смены':'Осмотр двора');
    if(job){
      $('yard17-progress').textContent=job.complete?'Выполнено · +96 000 ₽':'Заказ №'+job.number+' · '+job.count+' из 3';
      $('yard17-points').replaceChildren(...job.lines.map((l,i)=>{
        const li=listItem('0'+(i+1)+'   '+sections[i+1],l.running?'Работает':l.ready?'К запуску':'Настроить');
        if(l.running)li.classList.add('yard17-checked');
        return li;
      }));
    }else{
    $('yard17-progress').textContent=points.length?
      'Обход '+frame.yard.round+' · '+done+' из '+points.length+' отмечено':'Ждём данные обхода…';
    $('yard17-points').replaceChildren(...points.map(p=>{
      const li=listItem(p.name,checked(p)?p.byName||names.get(p.by)||'Отмечено':'К осмотру');
      if(checked(p))li.classList.add('yard17-checked');
      return li;
    }));
    }
    $('yard17-team-count').textContent='Смена · '+roster.length+'/4';
    $('yard17-members').replaceChildren(...roster.map(([id,name,area,vest])=>{
      const row=listItem(name,id===state.me.id?'Вы':area);
      row.style.setProperty('--vest','#'+yardVest(vest??id));
      return row;
    }));

    for(const label of this.labels.values())label.remove();
    this.labels.clear();
    if(box){
      const label=document.createElement('div');
      label.className='yard17-marker';
      label.textContent='Ящик 17';
      label.hidden=true;
      this.labels.set('case',label);
      $('yard17-markers').append(label);
    }
    for(const [id,name,,vest] of roster){
      if(id===self.id)continue;
      const label=document.createElement('div');
      label.className='yard17-marker colleague';
      label.style.setProperty('--vest','#'+yardVest(vest??id));
      label.textContent=name;
      label.hidden=true;
      this.labels.set(-id,label);
      $('yard17-markers').append(label);
    }
    if(job){
      for(const b of this.stations){
        if(b.line?job.lines[b.line-1].running:!job.complete)continue;
        const label=document.createElement('div');
        label.className='yard17-marker';
        label.hidden=true;
        label.textContent=b.line?'0'+b.line+' · '+sections[b.line]:'КПП';
        this.labels.set('station'+(b.line||0),label);
        $('yard17-markers').append(label);
      }
      return;
    }
    for(const p of points){
      const label=document.createElement('div');
      label.className='yard17-marker';
      label.textContent=p.name;
      label.classList.toggle('yard17-checked',checked(p));
      label.hidden=true;
      this.labels.set(p.id,label);
      $('yard17-markers').append(label);
    }
  }

  draw(g,frame,eye,me,t,vp){
    const players=frame.players.map(p=>{
      const prev=this.previousPlayers.get(p.id)??p;
      return {...p,x:mix(prev.x,p.x,t),y:mix(prev.y??0,p.y??0,t),z:mix(prev.z,p.z,t),
        yaw:yawBetween(prev.yaw,p.yaw,t),pitch:mix(prev.pitch??0,p.pitch??0,t)};
    });
    movingScene(g,{players,time:frame.time,targets:empty,bolts:empty,drops:empty},
      eye,me,empty,noFlashes,-1,yardScene);
    const box=frame.yard?.supply;
    if(box&&this.lid){
      const f=clamp(((performance.now()-this.lid.at)/720-.2)/.6,0,1);
      serviceCase(g,box,mix(this.lid.from,this.lid.to,f*f*(3-2*f)),box.x>frame.yard.points[0].x?-1:1);
    }

    if(this.order)for(const b of this.stations)if(b.line)
      plantMotion(g,b,this.side,this.order.lines[b.line-1],frame.time);
    if(this.host.classList.contains('yard17-hidden'))return;
    const occupied=[];
    const position=(label,location)=>{
      if(!label)return;
      const [x,y,z]=project(vp,location);
      label.hidden=z<.15||Math.abs(x)>.89||Math.abs(y)>.88;
      if(label.hidden)return;
      const left=(x+1)*innerWidth/2;
      let top=(1-y)*innerHeight/2;
      for(let i=0;i<occupied.length;i++){
        const [u,v]=occupied[i];
        if(Math.abs(left-u)<133&&Math.abs(top-v)<29){top=v-30;i=-1;}
      }
      if(top<32 || top<179&&left<355 || top<173&&left>innerWidth-280){label.hidden=true;return;}
      label.style.left=left+'px';
      label.style.top=top+'px';
      occupied.push([left,top]);
    };
    for(const p of players){
      if(p.id!==me.id)position(this.labels.get(-p.id),[p.x,p.y+2.06,p.z]);
    }

    const points=pointsOf(frame);
    const current=this.lastPlayers.get(me.id),near=nearby(points,current),at=atCase(box,current);
    const marker=this.labels.get('case');
    if(marker && box){
      if(at||Math.hypot(current.x-box.x,current.z-box.z)>20)marker.hidden=true;
      else position(marker,[box.x,box.y+.89,box.z]);
    }
    const prompt=$('yard17-prompt');
    const station=this.order?current.station:-1;
    const line=station>0?this.order.lines[station-1]:null;
    const message=station===0?(this.order.complete?'E · Новый заказ на КПП':'E · Пульт КПП'):
      line?'E · '+(line.running?'Проверить':line.ready?'Запустить':'Настроить')+' линию 0'+station:
      at?(box.open?`E · Закрыть     Лампы × ${box.lamps}   Провод × 1   Болты × ${box.bolts}`:'E · Открыть ящик 17'):
      near?'E · Осмотреть «'+near.name+'»':
      this.order&&!this.inspection?'Tab · Карта и линии     Q · Обход':
      points.length===3&&points.every(checked)?'R · Начать новый обход':this.order?'Q · Сортировочная':'';
    if(prompt.textContent!==message)prompt.textContent=message;
    prompt.hidden=!message;
    if(this.order&&!this.inspection){
      for(const b of this.stations){
        const label=this.labels.get('station'+(b.line||0));
        if(!label)continue;
        if((b.line||0)===station)label.hidden=true;
        else position(label,[b.x,b.h+.75,b.z]);
      }
      return;
    }
    for(const p of points){
      const color=checked(p)?green:amber;
      g.at('tube',p.x,p.y+.022,p.z,.8,.034,.8,color,2);
      g.at('tube',p.x,p.y+.45,p.z,.053,.87,.053,color);
      g.at('block',p.x,p.y+.96,p.z,.22,.22,.22,color,2,rz(Math.PI/4));
      const label=this.labels.get(p.id);
      if(!label)continue;
      if(checked(p)||p.id===near?.id)label.hidden=true;
      else position(label,[p.x,p.y+1.23,p.z]);
    }
  }
}
