import { ink } from './materials.js';
import { matrix, translate, ry, rx, rz, PI } from './math.js';
import { two, bayName } from './views.js';

const iron='404744',dark='252a29',steel='798481',chalk='e9e4ce',safety='e4ae40',oxide='ae4e2a';
const upright=rz(PI/2),along=rx(PI/2);
const type=(g,name,x,y,z,w,h,color,turn=null)=>g.at('block',x,y,z,w,h,.008,color,ink(name),turn);
const signs={west:'496245',east:'496245',rail:'496245',entry:'3c724c',workshop:'7d4d38',office:'44656d',shelves:'495d64',freight:'72553c',conveyor:'775633',compressors:'385759'};

function rack(g){
  for(const s of [-1,1]){
    for(const k of [-1,1]){
      g.at('block',s*1.393,1.77,k*.586,.09,3.54,.088,'365976');
      g.at('block',s*1.393,.224,k*.586,.108,.445,.11,safety);
    }
    g.bar([s*1.39,.328,-.567],[s*1.39,3.44,.567],.041,steel);
    g.bar([s*1.39,.328,.567],[s*1.39,3.44,-.567],.041,steel);
  }
  for(let i=0;i<4;i++){
    const y=.18+i*.842;
    g.at('block',0,y,0,2.73,.089,1.09,'8a7760',9);
    for(const s of [-1,1]){
      g.at('block',0,y,s*.586,2.72,.119,.101,'c26732');
      g.at('block',-.751,y,s*.64,.252,.089,.009,chalk);
    }
    for(let j=0;j<3;j++){
      if(i===2&&j===0)continue;
      const x=(j-1)*.86, h=[.638,.461,.703,.53][(i+j)%4],y0=y+.048+h/2;
      g.at('block',x,y0,0,.783,h,.977,(i+j)%2?'a7835b':'c7a576',9);
      g.at('block',x-.065,y0,0,.118,h+.008,.985,'d2b686');
      for(const s of [-1,1])g.at('block',x+.181,y0,s*.498,.21,.128,.01,chalk);
    }
  }
}

function bench(g){
  g.at('block',0,.125,0,2.53,.217,1.09,dark);
  g.at('block',0,.519,0,2.614,.831,1.157,'486764');
  g.at('block',0,.975,0,2.738,.094,1.272,'aa865f',9);
  g.at('block',0,1.031,0,2.582,.029,1.193,'3d4745',12);
  for(const s of [-1,1])g.group(ry(s===1?0:PI),()=>{
    for(let i=0;i<4;i++){
      const y=.239+i*.192;
      g.at('case',-.602,y,.586,1.3,.168,.069,'648179');
      g.at('block',-.603,y+.023,.633,.519,.03,.039,'c0bfab');
    }
    g.at('case',.688,.534,.587,1.125,.716,.058,'66827c');
    g.at('block',.211,.547,.63,.055,.244,.041,steel);
    for(let i=0;i<4;i++)g.at('block',.817,.287+i*.049,.619,.438,.023,.014,iron);
    g.at('block',.726,.727,.622,.621,.162,.012,chalk);
    type(g,'ИНВЕНТАРЬ',.726,.727,.634,.556,.096,iron);
  });
  g.at('block',-.672,1.055,0,.713,.015,.471,chalk,0,ry(.17));
  g.at('case',.696,1.091,-.216,.83,.09,.428,'923d27');
}

function tank(g){
  g.at('block',0,.191,0,2.18,.38,2.18,'736e61',8);
  g.at('tube',0,1.719,0,1.86,2.72,1.86,'617c82',8);
  g.at('ball',0,3.004,0,1.81,.663,1.81,'71898a');
  for(const y of [.611,1.012,2.694,3.025])g.at('tube',0,y,0,1.914,.097,1.914,y===1.012?safety:iron);
  for(let i=0;i<4;i++)g.group(ry(PI*.5*i),()=>{
    g.at('tube',.783,1.88,.722,.111,3.347,.111,oxide);
    g.at('block',0,1.884,.948,.618,.453,.072,iron);
    type(g,'17',0,1.884,.992,.429,.342,chalk);
    g.at('tube',0,1.356,.982,.212,.149,.212,steel,4,along);
    g.at('tube',0,1.356,1.064,.177,.018,.177,chalk,0,along);
    g.at('block',.022,1.37,1.076,.077,.014,.013,oxide,0,rz(.64));
  });
  g.at('tube',0,3.312,0,.783,.153,.783,iron);
  g.at('tube',0,3.958,0,.268,1.277,.268,steel);
}

function screen(g,b){
  const office=b.h>2;
  g.at('block',0,b.h/2,0,b.w,b.h,.162,iron);
  for(const s of [-1,1])g.group(ry(s===1?0:PI),()=>{
    g.at('block',0,.538,.093,b.w-.05,1.071,.041,office?'526962':'7f8277',8);
    g.at('block',0,1.093,.103,b.w,.085,.103,steel);
    const h=b.h-1.23;
    for(let i=0;i<4;i++){
      const x=(i-1.5)*.954;
      g.at('block',x,1.15+h/2,.095,.892,h,.049,office?'869893':'696e63',office?13:12);
      if(office)g.at('block',x,2.723,.129,.907,.049,.045,iron);
    }
    g.at('block',0,.687,.132,1.417,.383,.047,office?'395862':'804930');
    type(g,office?'ПОСТ':'МАСТЕРСКАЯ',0,.69,.162,office ? .79 : 1.221,.218,chalk);
  });
  for(const s of [-1,1])g.at('block',s*1.897,b.h/2,0,.107,b.h,.33,iron);
}

export function industrialProp(g,b){
  if(b.prop==='core')return;
  g.group(matrix(translate(b.x,0,b.z),ry(b.angle?-b.angle:b.w<b.d?PI/2:0)),()=>{
    if(b.prop==='rack')rack(g);
    if(b.prop==='tank')tank(g);
    if(b.prop==='bench')bench(g);
    if(b.prop==='screen')screen(g,b);
  });
}

function bridge(g,width){
  g.at('block',0,4.271,0,width,.4,.439,'c98b2f',8);
  for(const s of [-1,1]){
    g.at('block',0,4.27+s*.224,0,width+.14,.077,.545,iron);
    g.at('block',0,4.276,s*.233,1.922,.292,.024,'e9c975');
    type(g,'ГРУЗ  /  2 Т',0,4.276,s*.255,1.71,.211,dark,s===1?null:ry(PI));
  }
  g.at('block',1.714,3.967,0,1.206,.283,.728,steel);
  for(const s of [-1,1])g.at('tube',1.714+s*.16,3.482,0,.039,.855,.039,dark);
  g.at('case',1.714,3.061,0,.527,.334,.23,safety);
  g.at('ring',1.714,2.86,0,.337,.337,.337,iron,4,along);
}

// A doorway sign names the bay beyond it from each side of the opening.
export function crossing(g,d,bays){
  const width=d.span,external=d.a>10||d.b>10,wide=width>5&&!external;
  g.group(matrix(translate(d.x,0,d.z),ry(d.vertical?PI/2:0)),()=>{
    if(wide)bridge(g,width+.225);
    else{
      g.at('block',0,4.543,0,width+.24,.934,.472,'58605c',8);
      g.at('block',0,4.084,0,width+.28,.134,.604,iron);
    }
    for(const s of [-1,1]){
      const x=s*(width/2+.033);
      g.at('block',x,2.319,0,.148,4.627,.618,iron);
      g.at('block',x,.765,0,.186,1.526,.644,safety);
      for(let i=0;i<4;i++)g.at('block',x,.255+i*.33,0,.192,.141,.656,dark,0,rz(-.28*s));
      g.group(ry(s===1?0:PI),()=>{
        const to=s===1?d.a:d.b,from=s===1?d.b:d.a;
        const kind=bays.find(b=>b.id===to).kind;
        const y=wide?3.554:4.504,z=wide?0:.289,dx=wide?-1.693:0;
        if(wide)for(const k of [-1,1])g.at('tube',dx+k*.813,3.984,.095,.028,.634,.028,dark);
        g.at('block',dx,y,z,2.443,.613,.141,signs[kind]);
        g.at('block',dx+.805,y,z+.079,.754,.579,.03,safety);
        type(g,two(to),dx+.804,y,z+.103,.579,.433,dark);
        type(g,bayName[kind].toUpperCase(),dx-.397,y,z+.08,kind==='entry'?1.095:1.463,.264,chalk);
        if(d.release){
          const working=d.release===from;
          g.at('case',1.693,1.31,.399,.326,.403,.176,iron);
          g.at('tube',1.693,1.33,.513,.167,.089,.167,working?'76a35c':'b4432b',0,along);
          g.at('block',1.693,1.701,.348,.587,.209,.081,chalk);
          type(g,working?'ПУСК':'ОБХОД',1.693,1.707,.399,.449,.135,dark);
        }
      });
    }
  });
}

export function shutterPanel(g,d,lift){
  if(lift>=1)return;
  g.group(matrix(translate(d.x,0,d.z),ry(d.vertical?PI/2:0)),()=>{
    const h=4.09*(1-lift);
    g.at('block',0,4.09-h/2,0,3.19,h,.197,'6e7774',11);
    g.at('block',0,4.09-h+.057,0,3.195,.118,.24,dark);
    if(h<2.2)return;
    for(const s of [-1,1])g.group(ry(s===1?0:PI),()=>{
      g.at('block',0,5.64-h,.111,3.184,.244,.015,safety);
      for(let j=0;j<11;j++)g.at('block',(j-5)*.291,5.64-h,.122,.133,.28,.009,dark,0,rz(.52));
      g.at('block',0,6.094-h,.119,1.859,.484,.033,iron);
      type(g,'ВОРОТА',0,6.094-h,.142,1.488,.306,chalk);
    });
  });
}

export function decorateBays(g,m){
  for(const bay of m.bays){
    const {x,z}=bay;
    if(!bay.points.length)continue;
    g.group(translate(x,0,z),()=>{
      // Floor markings distinguish larger open sections even without a doorway between them.
      type(g,two(bay.id),0,.021,-.05,1.755,1.227,'d7c498',rx(-PI/2));
      if(bay.kind==='compressors'||bay.kind==='workshop'){
        for(const s of [-1,1]){
          g.at('tube',s*.586,4.172,0,.173,7.85,.173,s<0?oxide:'908c76',1,along);
          for(const k of [-1,1])g.at('tube',s*.586,4.172,k*2.824,.231,.082,.231,iron,1,along);
        }
      }else if(bay.kind==='conveyor'||bay.kind==='shelves'){
        for(const s of [-1,1]){
          g.at('block',s*1.522,4.14,0,.176,.178,7.85,'825740');
          g.at('block',0,4.197,s*2.46,3.213,.147,.179,iron);
          g.at('block',s*.711,4.104,s*2.46,1.332,.037,.099,'f5e4bd',2);
        }
      }
    });
  }
}
