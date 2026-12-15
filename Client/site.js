import { district, districtProp } from './district.js';
import { grounds } from './yard.js';
import { Batch } from './render.js';
import { ink } from './materials.js';
import { industrialProp, crossing, decorateBays } from './factory.js';
import { bayName } from './views.js';
import { room } from './visibility.js';
import { rx, ry, rz, matrix, PI, translate, scale } from './math.js';

const iron='444947', dark='282d2c', ivory='e9e3ce', yellow='e3ac37', red='9d482e';
const concrete='a6a399',green='427454',steel='737b79',timber='b1895e';
const upright=rz(PI/2),along=rx(PI/2),flat=rx(-PI/2);
const lane=i=>String(i).padStart(2,'0');

function label(g,value,x,y,z,w,h,color,turn=null){
  g.at('block',x,y,z,w,h,.006,color,ink(value),turn);
}

function glass(g,width){
  g.at('block',0,0,0,width,1.08,.079,dark);
  g.at('block',0,0,.048,width-.082,.974,.042,'cddde2',13);
  const n=Math.max(2,Math.round(width/.71));
  for(let i=1;i<n;i++)g.at('block',-width/2+i*width/n,0,.096,.043,1.036,.069,iron);
  g.at('block',0,-.077,.091,width,.038,.071,iron);
  g.at('block',0,-.546,.051,width+.055,.07,.159,steel);
}

function shutter(g,paint){
  g.at('block',0,1.772,.05,4.104,3.54,.132,dark);
  g.at('block',0,1.706,.124,3.934,3.376,.057,paint,11);
  g.at('case',0,3.535,.192,4.3,.337,.345,iron);
  g.at('block',0,.073,.131,3.953,.129,.117,dark);
  for(const s of [-1,1]){
    g.at('block',s*2.027,1.69,.142,.133,3.367,.184,steel);
    g.at('case',s*1.49,.738,.157,.29,.069,.069,dark);
    g.at('block',s*2.192,.594,.137,.157,1.187,.259,yellow);
    for(let i=0;i<3;i++)g.at('block',s*2.192,.217+i*.313,.273,.163,.136,.018,dark,0,rz(-.28));
  }
  g.at('block',0,2.053,.168,1.92,.574,.039,ivory);
  label(g,'ПРИЁМКА',0,2.053,.193,1.75,.367,dark);
}

function wall(g,b,map,paint){
  const horizontal=b.w>b.d,size=Math.max(b.w,b.d),thick=Math.min(b.w,b.d);
  const range=map.id<0;
  g.group(matrix(translate(b.x,0,b.z),ry(b.angle?-b.angle:horizontal?0:PI/2)),()=>{
    g.at('block',0,2.49,0,size,5.08,thick,range?'aaa69c':b.prop==='facade'?'b17150':concrete,b.prop==='facade'?10:8);
    if(b.prop==='facade')g.at('block',0,5.125,0,size+.16,.286,.686,iron,8);
    const count=Math.max(1,Math.round(size/3.5)),w=size/count;
    for(const k of [-1,1]){
      const outside=horizontal?b.z+k*thick:b.x+k*thick;
      if(outside<0||outside>(horizontal?map.depth:map.width))continue;
      g.group(matrix(translate(0,0,k*thick/2),ry(k===1?0:PI)),()=>{
        const seed=Math.abs(Math.round(b.x*16+b.z*7+k*17)+map.seed);
        const hasDoor=!range&&!map.bays.length&&size>=8&&(size>24||seed%3===0);
        const outdoor=b.prop==='facade'&&room({x:b.x+k*(b.angle ? -.57*Math.sin(b.angle) : horizontal ? 0 : .57),z:b.z+k*(b.angle ? .57*Math.cos(b.angle) : horizontal ? .57 : 0)},map)>10;
        const accent=range?'565b52':outdoor?'666e65':paint;
        g.at('block',0,.767,.012,size,1.534,.029,accent,8);
        g.at('block',0,.096,.042,size,.192,.076,iron,8);
        g.at('block',0,1.585,.021,size,.051,.035,range?yellow:accent,8);
        g.at('block',0,3.139,.035,size,.051,.058,steel);
        g.at('tube',0,4.325,.075,.113,size,.113,range?iron:red,1,upright);
        g.at('tube',0,4.171,.075,.057,size,.057,steel,1,upright);
        for(let i=0;i<count;i++){
          const x=w*(i+.5)-size/2;
          const variant=(seed+i+(map.bays.length&&horizontal?3:0))%5;
          if(hasDoor&&Math.abs(x)<2.33)continue;
          if(!range&&w<2.12)continue;
          const number=room({x:b.x+k*(horizontal?x:thick),z:b.z+k*(horizontal?thick:-x)},map);
          const bay=map.bays.find(item=>item.id===number);
          if(outdoor){
            g.at('block',x,2.99,.034,w-.14,.132,.093,'b59876',8);
            if(i===1&&w>2.25&&size>8){
              g.at('block',x,2.269,.091,1.552,.75,.098,'f0d7a2',8);
              label(g,'№ 17',x,2.27,.152,1.217,.52,'5e4734');
            }
          }else if(range){
            g.at('block',x,2.337,.054,w-.149,1.315,.096,'4f514d',12);
            g.at('block',x,.934,.051,w-.15,1.052,.078,'383f3d',12);
            if(!horizontal&&i%2===1){
              g.at('block',x,2.235,.122,1.832,.543,.056,ivory);
              label(g,'ТИР  /  17',x,2.235,.158,1.533,.36,iron);
            }
          }else if(variant===0||variant===3){
            g.at('block',x,2.364,.02,w-.126,1.383,.038,map.theme==='amber'?'a8745b':'bcac90',10);
          }else if(variant===2){
            g.at('block',x,2.322,.039,1.938,.619,.059,accent);
            const name=bay?bayName[bay.kind].toUpperCase():map.theme==='amber'?'ЦЕХ':'СКЛАД';
            label(g,name,x,2.322,.077,1.716,name.length>7?.314:.442,ivory);
          }else if(variant===1){
            label(g,bay?lane(number):'17',x,2.338,.032,1.22,1.024,accent);
            g.at('block',x-.778,2.334,.034,.049,1.104,.03,accent);
          }else{
            g.at('case',x,1.648,.109,.771,.944,.209,'747975');
            g.at('block',x,1.658,.224,.68,.827,.045,'959782');
            g.at('block',x+.258,1.63,.256,.039,.159,.051,iron);
            for(let j=0;j<4;j++)g.at('block',x-.012,1.355+j*.043,.253,.401,.022,.021,iron);
            g.at('tube',x,2.662,.074,.052,1.281,.052,iron);
          }
          if((!range||!horizontal)&&(outdoor||variant!==1)&&w>2.3)g.group(translate(x,3.702,.042),()=>glass(g,w-.312));
          const post=x-w/2+.088;
          if(hasDoor&&Math.abs(post)<2.208)continue;
          g.at('block',post,2.5,.053,.172,5,.158,range?iron:'857d70',8);
          g.at('block',post,.698,.142,.175,1.396,.052,range?iron:yellow,8);
          g.at('block',post,4.293,.163,.086,.454,.034,dark);
        }
        if(hasDoor)shutter(g,paint);
      });
    }
  });
}

function freight(g,b){
  const {w,d,h}=b;
  g.group(matrix(translate(b.x,0,b.z),scale(w/2,1,d/2)),()=>{
    for(const i of [-1,0,1])g.at('block',i*.862,.081,0,.192,.156,2,'806247',9);
    g.at('block',0,.169,0,2,.079,2,timber,9);
    const tiers=h>1.8?2:1, height=(h-.22)/tiers;
    for(let i=0;i<tiers;i++){
      const y=.214+(i+.5)*height;
      g.at('block',0,y,0,1.9,height-.033,1.9,'8d6949',9);
      for(let j=0;j<4;j++)g.group(matrix(translate(0,y,0),ry(j*PI/2)),()=>{
        for(let k=0;k<6;k++)g.at('block',(k-2.5)*.303,0,.952,.293,height-.12,.04,k%3===0?'ba986d':'b79466',9);
        for(const s of [-1,1]){
          g.at('block',s*.895,0,.978,.134,height-.012,.048,timber,9);
          g.at('block',0,s*(height*.5-.077),.979,1.71,.122,.054,timber,9);
          g.at('block',s*.633,0,1.006,.043,height,.012,iron);
        }
        if((i+j)%2===0){
          g.at('block',-.243,.055,.982,.552,.301,.02,ivory);
          label(g,'ГРУЗ',-.244,.059,.997,.46,.178,dark);
        }else g.at('block',0,0,.981,1.686,.103,.043,'a8885d',9,rz(.381));
      });
    }
  });
}

function rafters(g,m){
  const w=m.width,d=m.depth,range=m.id<0;
  g.at('block',w/2,5.08,d/2,w,.16,d,'777972',8);
  const girder=m.theme==='amber'?'783c2b':'4a5353';
  for(let z=0;z<d;z+=2.5){
    g.at('block',w/2,4.876,z,w,.267,.119,girder);
    g.at('block',w/2,4.741,z,w,.059,.289,iron);
  }
  for(const x of (range?[2.36,8,13.64]:[2,8,12,18,22,28])){
    g.at('tube',x+.553,4.684,d/2,.095,d,.095,steel,1,along);
    g.at('tube',x+.692,4.615,d/2,.048,d,.048,girder,1,along);
    g.at('block',x,4.869,d/2,.177,.239,d,iron);
    for(let z=2.5;z<d;z+=5){
      for(const s of [-1,1])g.at('block',x+s*.76,4.577,z,.027,.342,.037,dark);
      g.at('case',x,4.371,z,2.218,.174,.45,steel);
      g.at('block',x,4.276,z,2.089,.055,.361,ivory,2);
      g.at('block',x,4.243,z,2.149,.018,.032,steel);
    }
  }
  for(let x=range?5:3.245;x<w-1;x+=10){
    g.at('block',x,4.601,d/2,.773,.378,d,'747976',8);
    for(let z=0;z<d;z+=2.52)g.at('block',x,4.601,z,.792,.408,.064,iron);
  }
}

function bay(g,w,d){
  g.at('block',w/2,2.016,.226,w,4.031,.247,'313735',12);
  for(let i=0;i<5;i++){
    const x=2+i*3;
    for(const s of [-1,1]){
      g.at('block',x+s*1.41,.016,11.8,.051,.009,21.6,'dfb15d',8);
      g.at('block',x+s*1.448,1.708,.382,.123,3.407,.111,iron);
      g.at('block',x+s*.918,4.099,11,.026,1.449,.042,steel);
    }
    for(let z=3;z<22;z+=2){
      g.at('block',x+1.29,.021,z,.203,.007,.062,'c5bb9f',8);
      g.at('block',x-1.29,.021,z,.203,.007,.062,'c5bb9f',8);
    }
    g.at('block',x,3.329,11,2.265,.814,.136,iron);
    g.at('block',x,3.329,11.081,2.145,.723,.049,'e6d5aa');
    label(g,lane(i+1),x,3.338,11.118,.929,.62,dark);
    g.at('block',x-.948,3.329,11.108,.152,.714,.012,red);
    label(g,lane(i+1),x,.029,18.75,1.026,1.216,'ccbc8e',flat);
  }
  g.at('block',w/2,.017,20.13,w,.021,.162,yellow,8);
  g.at('block',w/2,.017,20.429,w,.012,.049,ivory,8);
  for(let x=.36;x<w;x+=.63)g.at('block',x,.033,20.148,.106,.011,.197,dark,8,ry(.51));
  g.at('block',w/2,2.111,d-.143,3.681,.971,.06,iron);
  label(g,'ТИР  /  17',w/2,2.11,d-.185,3.276,.61,ivory,ry(PI));
}

function portal(g,index,paint,step){
  g.at('block',0,4.56,0,3.249,.86,.454,paint,8);
  g.at('block',0,4.099,0,3.39,.129,.581,iron);
  for(const s of [-1,1]){
    g.at('block',s*1.614,2.04,0,.112,4.081,.601,iron);
    g.at('block',s*1.596,.786,0,.151,1.573,.631,yellow,8);
    for(let i=0;i<4;i++)g.at('block',s*1.596,.303+i*.323,0,.155,.152,.639,dark,0,rz(-.28*s));
    g.group(ry(s===1?0:PI),()=>{
      g.at('block',0,4.456,.274,2.443,.561,.134,iron);
      label(g,step?'ЦЕХ':'СЕКТОР',-.375,4.454,.349,step?.91:1.344,.31,ivory);
      label(g,lane(index-(s===1?step:0)),.781,4.454,.349,.616,.411,yellow);
    });
  }
}

function workshop(g,m,paint){
  for(const b of m.blocks){
    if(m.passages.length||b.crate||b.line||Math.max(b.w,b.d)>3.201)continue;
    const vertical=b.w<b.d;
    const x=vertical?b.x:b.x+3.4,z=vertical?b.z+3.4:b.z;
    if(Math.abs((vertical?z:x)%10-5)>.01)continue;
    const step=m.goal==='sorting'?(vertical?1:3):0;
    g.group(matrix(translate(x,0,z),ry(vertical?PI/2:0)),()=>portal(g,Math.floor(z/10)*3+Math.floor(x/10)+1,paint,step));
  }
  for(const d of m.passages)crossing(g,d,m.bays);
  if(m.bays.length)decorateBays(g,m);
  if(!m.bays.length)for(let x=5;x<m.width;x+=10)for(const s of [-1,1]){
    g.at('block',x+s*1.383,.006,m.depth/2,.069,.012,m.depth,'be9b4e',8);
    g.at('block',m.width/2,.008,x+s*1.383,m.width,.012,.069,'be9b4e',8);
  }
  g.group(translate(m.startX,0,m.startZ),()=>{
    g.at('halo',0,.033,0,4,.79,4,'79bb73');
    for(const s of [-1,1]){
      g.at('block',s*1.821,.018,0,.117,.018,3.72,'67ad72');
      g.at('block',0,.018,s*1.795,3.724,.018,.12,'67ad72');
      g.at('case',s*1.768,.433,1.774,.197,.866,.197,yellow);
      for(const y of [.196,.436,.671])g.at('block',s*1.768,y,1.774,.204,.119,.204,dark);
    }
    g.at('block',0,.023,.047,2.268,.022,1.147,green);
    label(g,'ВЫХОД',0,.042,.032,1.893,.75,ivory,flat);
    g.at('block',0,3.019,4.779,2.39,.69,.122,green);
    label(g,'ВЫХОД',0,3.019,4.698,2.031,.475,ivory,ry(PI));
  });
}

function conveyor(g,b){
  const enamel='44606a',rim='a3a99f';
  g.group(translate(b.x,0,b.z),()=>{
    g.at('block',0,.024,0,2.38,.04,1.41,'48483f');
    g.at('case',0,.462,0,2.16,.47,1.04,enamel);
    g.at('block',0,.679,0,2.36,.137,1.19,dark);
    for(let i=0;i<17;i++)g.at('tube',(i-8)*.136,.773,0,.124,1.12,.124,i%3?rim:steel,4,along);
    for(const s of [-1,1]){
      for(const k of [-1,1]){
        g.at('block',s*.963,.103,k*.533,.214,.181,.22,dark);
        g.at('block',s*.963,.394,k*.533,.144,.613,.148,steel);
        g.at('block',s*1.013,.909,k*.471,.354,.302,.109,enamel);
      }
      g.at('case',s*1.018,1.067,0,.364,.088,1.06,enamel);
      g.at('block',s*1.018,.908,0,.024,.251,.841,'333332',6);
      g.at('block',s*1.018,1.109,0,.119,.012,1.058,yellow);
      g.group(ry(s*PI/2),()=>{
        g.at('block',0,.509,1.105,.691,.302,.038,ivory);
        label(g,'ЛИНИЯ  '+b.line,0,.51,1.129,.612,.192,dark);
        g.at('block',0,.706,1.184,1.242,.077,.022,yellow);
      });
      g.group(ry(s===1?0:PI),()=>{
        g.at('case',0,.738,.613,2.394,.238,.148,yellow);
        for(let i=0;i<6;i++)g.at('block',-.983+i*.389,.746,.69,.156,.198,.012,dark,0,rz(-.46));
        g.at('case',-.059,.51,.655,1.297,.349,.162,enamel);
        g.at('block',-.059,.512,.744,1.142,.268,.024,ivory);
        label(g,'ЛИНИЯ  '+b.line,-.059,.519,.761,.829,.209,dark);
        for(const x of [-.57,.452])g.at('nut',x,.516,.765,.05,.024,.05,steel,4,along);
        g.at('case',.785,.843,.603,.453,.315,.211,iron);
        g.at('block',.785,.847,.714,.384,.227,.023,'bcb9a5');
        g.at('tube',.683,.844,.741,.121,.049,.121,red,0,along);
        g.at('tube',.877,.844,.741,.12,.043,.12,dark,0,along);
        g.at('block',0,.016,1.128,2.83,.012,.075,yellow,8);
        g.at('block',1.387,.016,0,.075,.012,2.32,yellow,8);
      });
    }
  });
}

export function buildScene(m){
  const g=new Batch(),w=m.width,d=m.depth;
  const paint=m.theme==='amber'?'925139':'546f73';
  if(m.bays.length)grounds(g,m);
  else g.at('block',w/2,-.12,d/2,w,.24,d,m.id<0?'777677':'8c8981',3);
  if(m.district)district(g,m);
  for(const b of m.blocks){
    if(b.gate||m.bays.length&&(b.x<0||b.x>w||b.z<0||b.z>d))continue;
    if(b.prop==='facade'||b.prop==='wall')wall(g,b,m,paint);
    else if(b.line)conveyor(g,b);
    else if(b.prop||b.crate)g.group(translate(0,b.y??0,0),()=>{
      if(b.crate)freight(g,b);
      else if(['bench','screen','tank','rack'].includes(b.prop))industrialProp(g,b);
      else if(m.district)districtProp(g,b);
    });
    else wall(g,b,m,paint);
  }
  if(!m.bays.length)rafters(g,m);
  if(m.id<0)bay(g,w,d);
  else workshop(g,m,paint);
  return g;
}
