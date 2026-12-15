import { room } from './visibility.js';

export const levels={0:'Территория',1:'Мосты и крыши',2:'Терраса','-1':'Подвал'};
export const inBox=(p,b)=>p.x>=b.x1&&p.x<=b.x2&&p.z>=b.z1&&p.z<=b.z2;
const inHills=(p,d)=>d.hills.some(h=>((p.x-h.x)/h.rx)**2+((p.z-h.z)/h.rz)**2<1);

export function levelOf(p,m){
  const d=m.district,y=p.y??0;
  if(!d||Math.abs(y)<.02||inHills(p,d))return 0;
  if(y<0)return -1;
  return y>7.2?2:y>2.6?1:0;
}
export function locationName(p,m,short=false){
  const d=m.district;
  if(!d)return '';
  const level=levelOf(p,m);
  const stair=d.stairs.find(s=>inBox(p,s)&&(p.y??0)>=Math.min(s.from,s.to)-.01&&(p.y??0)<=Math.max(s.from,s.to)+.01);
  if(stair)return stair.from<0||stair.to<0?'Спуск в подвал':Math.max(stair.from,stair.to)>8||!stair.alongX?'На крышу':'Лестница';
  if(level<0)return p.z<46?'Северный тоннель':p.x<68?'Подвал · запад':p.x>76?'Подвал · восток':'Развилка';
  if(level===2)return short?'Терраса':'Диспетчерская · терраса';
  const building=d.buildings.find(b=>inBox(p,b))?.kind;
  if(building==='dispatch')return (short?'Дисп.':'Диспетчерская')+' · '+(level+1)+' эт.';
  if(building==='depot')return level?'Крыша депо':'Депо';
  if(building==='pump')return 'Насосная';
  if(level===1){
    if(d.decks.some(b=>b.kind==='bridge'&&inBox(p,b)))return p.x<m.width/2?'Западный мост':'Восточный мост';
    return 'Крыша · '+String(room(p,m)).padStart(2,'0');
  }
  if((p.y??0)>.16&&inHills(p,d))return p.x<m.width/2?'Западный холм':'Восточный холм';
  return '';
}

export function shownBlock(b,level){
  if(b.line||b.gate||b.prop==='lintel'||b.prop==='stringer')return false;
  if(['tree','rock','tower','marker'].includes(b.prop))return level===0;
  const y=b.y??0;
  return level===0?y===0:level===-1?y<0:level===1?y>0&&y<8:y>=8;
}
export function shownStair(s,level){
  if(s.from<0||s.to<0)return level===-1||level===0;
  if(s.from>0&&s.to>0)return level===1||level===2;
  return level===0||level===1;
}
