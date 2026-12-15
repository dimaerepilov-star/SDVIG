import { matrix, translate, rx, ry, rz, PI } from './math.js';
import { ink } from './materials.js';

const iron='353c3a',trim='686f67',cream='f2e7ca',blue='3c6278',amber='e0a137';
const top=rx(-PI/2);

function sign(g,text,y,z,width,height,paint){
  g.at('case',0,y,z,width,height,.108,paint);
  for(const s of [-1,1])g.at('block',0,y,z+s*.056,width*.86,height*.7,.005,cream,ink(text),s<0?ry(PI):null);
}

export function careBox(g){
  g.at('case',0,.19,0,.615,.369,.412,'3a7053',6);
  g.at('case',0,.31,0,.631,.064,.427,'5e9575',6);
  g.at('case',0,.424,0,.227,.081,.043,iron);
  for(const s of [-1,1]){
    g.at('case',s*.224,.2,0,.064,.399,.446,iron,6);
    g.at('block',s*.224,.274,.223,.053,.088,.011,'b9bdae');
    g.at('block',0,.186,s*.209,.179,.062,.015,cream);
    g.at('block',0,.186,s*.209,.062,.192,.015,cream);
    g.at('block',0,.383,s*.098,.115,.008,.035,cream);
    g.at('block',0,.383,s*.098,.035,.01,.115,cream);
  }
}

export function expressCase(g,marker,time){
  g.at('case',0,.299,0,1.036,.574,.684,blue,4);
  g.at('case',0,.54,0,1.071,.133,.733,'6493a5',4);
  g.at('case',0,.461,0,1.048,.052,.71,iron);
  for(const s of [-1,1]){
    g.at('case',s*.347,.311,0,.093,.625,.756,amber);
    g.at('case',s*.347,.471,.384,.062,.115,.033,iron);
    g.at('case',0,.276,s*.355,.502,.185,.032,cream);
    g.at('block',0,.276,s*.375,.436,.132,.007,iron,ink('ГРУЗ'),s<0?ry(PI):null);
    g.at('block',s*.553,.413,0,.039,.065,.264,iron);
    g.group(matrix(translate(s*.525,.256,0),ry(s*PI/2)),()=>{
      g.at('block',0,0,.035,.206,.206,.014,amber,0,rz(PI/4));
      g.at('block',0,.024,.044,.032,.096,.008,iron);
      g.at('block',0,-.061,.044,.033,.031,.008,iron);
    });
  }
  g.group(matrix(translate(0,.616,0),top),()=>{
    g.at('block',0,0,0,.267,.267,.013,amber,0,rz(PI/4));
    g.at('block',0,.031,.009,.041,.116,.008,iron);
    g.at('block',0,-.076,.009,.041,.041,.008,iron);
  });
  if(!marker)return;
  g.at('tube',0,.766,-.32,.049,1.46,.049,iron);
  sign(g,'СРОЧНЫЙ ГРУЗ',1.294,-.32,1.246,.258,blue);
  g.at('tube',0,1.496,-.32,.177,.064,.177,iron);
  g.at('tube',0,1.58,-.32,.121,.136,.121,'ffb440',Math.sin(time*5)>0?2:0);
}

export function servicePoints(g,op,time,visible){
  const light=op.unlocked?'77bd75':'de6e3a';
  if(visible(op.panel))g.group(translate(op.panel.x,op.panel.y,op.panel.z),()=>{
    g.at('case',0,.043,0,.617,.087,.428,iron);
    g.at('case',0,.55,0,.139,1.07,.157,trim);
    g.at('case',0,1.169,0,.578,.72,.314,blue);
    sign(g,'ВЫХОД',1.691,0,.936,.268,op.unlocked?'487753':blue);
    for(const s of [-1,1]){
      g.at('case',0,1.182,s*.161,.478,.586,.029,cream);
      g.at('case',0,1.347,s*.181,.381,.13,.028,iron);
      for(let j=0;j<3;j++)g.at('block',(j-1)*.112,1.347,s*.206,.072,.054,.032,light,2);
      g.at('case',0,1.104,s*.2,.136,.241,.059,trim);
      g.at('block',0,1.106,s*.244,.064,.193,.072,iron,0,rx(s*(op.unlocked?-.52:.52)));
      g.at('case',0,1.106+(op.unlocked?-.081:.081),s*.304,.219,.072,.079,light);
    }
    g.at('tube',0,1.897,0,.112,.129,.112,light,2);
  });
  if(visible(op.exit))g.group(translate(op.exit.x,op.exit.y,op.exit.z),()=>{
    const paint=op.unlocked?'5d9d64':'786f5d';
    g.at('halo',0,.029,0,4,.79,4,paint);
    g.at('block',0,.022,0,2.426,.023,.829,paint);
    g.at('block',0,.038,0,2.12,.614,.01,cream,ink('ВЫХОД'),top);
    for(const s of [-1,1]){
      g.at('tube',s*1.865,.756,0,.091,1.51,.091,iron);
      g.at('tube',s*1.865,.377,0,.133,.735,.133,trim);
      g.at('tube',s*1.865,.692,0,.148,.124,.148,amber);
      g.at('tube',s*1.865,1.578,0,.134,.167,.134,light,2);
    }
    g.group(translate(1.865,0,0),()=>sign(g,op.unlocked?'ВЫХОД':'ЗАКРЫТО',1.217,0,1.05,.291,paint));
  });
  if(op.available&&visible(op.stop))g.group(matrix(translate(op.stop.x,op.stop.y,op.stop.z),ry(.24)),()=>expressCase(g,true,time));
}
