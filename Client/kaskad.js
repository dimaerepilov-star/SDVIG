import { ink } from './materials.js';
import { PI, rx, ry, rz, matrix, translate, scale, unit, cross } from './math.js';

// All silhouettes are original game meshes, built in the same display units as the workbench.
export const finishes={
  sand:['bba17b','887253','e7c894'],coal:['505961','333b43','87949a'],
  pine:['697258','424a39','9aab79'],frost:['c3cbca','8c999d','e0e9e9']
};
export const isRig=parts=>parts?.[0]?.kind.startsWith('ks-');
export const slotKeys=parts=>Object.fromEntries(parts.map(p=>[p.id,p.kind]));
export const worldFov=1.21;
export const cameraPose=p=>matrix(translate(p.x,1.55+(p.y??0),p.z),ry(-p.yaw),rx(p.pitch));
// Local +X runs down the mesh. Keep its tip fixed and point the axis at the reticle.
export function rigPose(model,aimDepth){
  const {side,drop,depth,tip,scale:s}=model;
  const x=aimDepth>depth?unit([-side,drop,depth-aimDepth]):[0,0,-1];
  const z=unit(cross(x,[0,1,0])),y=cross(z,x);
  return matrix(translate(side,-drop,-depth),[...x,0,...y,0,...z,0,0,0,0,1],
    scale(s,s,s),translate(-tip,0,0));
}
export const carriedPose=(p,model,aimDepth=p.aimDepth)=>matrix(cameraPose(p),rigPose(model,aimDepth));
export const tipAt=(pose,model)=>[0,1,2].map(i=>pose[i]*model.tip+pose[12+i]);
const metal='373f45',rubber='1c2226',cut='101619',edge='68737a',copper='ec8a39',chalk='e2ded1';
const across=rz(PI/2),toward=rx(PI/2);

export function rigAnchors(parts,model) {
  const keys=slotKeys(parts);
  const x=.72+(model.front-.72)*.44;
  if(model.shotgun)return [[-.46,.18,.27],[x+.458,-.19,.33],[model.back+.77,-.34,.26],[-.44,.845,.21],
    [model.front-(keys[4]==='slim'? .93:.55),-.29,.115],[model.tip-.13,0,.13],[x,-.65,.21],
    [.08,.66,.36],[-1.24,.23,.31]];
  return [[-.45,.04,.32],[x+.28,.08,.28],[model.back+.77,.085,.25],[-.44,.845,.21],
    [.36,-1.03,.22],[model.tip-.13,0,.13],[x,-.65,.21],
    [.08,.66,.36],[-1.24,.23,.31]];
}

// Isolating a slot makes a thumbnail of the actual geometry used by this build.
export function rigModel(g,parts,model,fine=true,only=-1){
  const k=slotKeys(parts), [body,trim,light]=finishes[k[8]];
  const show=i=>only===-1||only===i;
  const {front,back,tip,shotgun}=model, compact=k[0]==='ks-k';
  const box=(x,y,z,w,h,d,c,mat=5,r=null,shape='case')=>g.at(shape,x,y,z,w,h,d,c,mat,r);
  const rod=(x,y,z,len,d,c,mat=4)=>g.at('tube',x,y,z,d,len,d,c,mat,across);
  const ring=(x,y,z,d,c,mat=4)=>g.at('ring',x,y,z,d,d,d,c,mat,across);
  const pin=(x,y,z,d=.072)=>{
    if(!fine)return;
    const sign=Math.sign(z);
    g.at('tube',x,y,z,d,.035,d,metal,4,toward);
    g.at('nut',x,y,z+.019*sign,d*.61,.009,d*.61,cut,5,toward);
  };
  const top=(left,right,y,width)=>{
    const length=right-left;
    box((left+right)/2,y,0,length,.088,width,metal,4);
    if(fine){
      const count=Math.floor(length/.108);
      for(let i=0;i<count;i++)box(left+(i+.5)*length/count,y+.054,0,.066,.059,width+.024,rubber,4);
    }else box((left+right)/2,y+.05,0,length,.058,width,rubber);
  };

  // Each family has its own central casting, even when every optional slot is empty.
  if(show(0)&&shotgun){
    box(-.446,.018,0,2.4,.639,.562,metal,4,null,'casing');
    box(-.42,.079,0,2.37,.533,.597,body,5,null,'casing');
    box(-1.28,-.133,0,.718,.488,.487,trim,5,rz(.145),'ramp');
    box(.537,-.19,0,.372,.482,.48,rubber,5,null,'casing');
    box(-.28,-.304,0,1.336,.146,.461,rubber,4);
    top(-1.24,.381,.388,.284);
    for(const s of [-1,1]){
      box(-.351,.079,s*.298,1.36,.307,.041,trim,4,null,'casing');
      box(-.338,.101,s*.32,1.281,.218,.027,cut,5,null,'casing');
      box(-.153,.103,s*.342,.816,.166,.027,edge,4,null,'casing');
      box(.112,.098,s*.388,.205,.135,.124,metal,4);
      box(-1.249,-.008,s*.299,.374,.309,.047,metal,5,null,'casing');
      for(let i=0;i<3;i++)box(-1.353+i*.103,-.012,s*.324,.057,.178,.009,i===2?chalk:'eb6838',5,rz(-.28));
      for(const x of [.394,.504])box(x,.046,s*.301,.059,.391,.013,'c95132',5,rz(-.208));
      for(const x of [-1.017,-.847,.232])pin(x,-.176,s*.311);
    }
    g.bar([-1.145,-.31,0],[-1.037,-.593,0],.081,metal,4);
    g.bar([-1.058,-.581,0],[-.518,-.56,0],.081,metal,4);
    g.bar([-.518,-.56,0],[-.428,-.324,0],.085,metal,4);
    box(-.884,-.415,0,.102,.211,.125,rubber,4,rz(.28));
  }
  if(show(0)&&compact){
    box(-.418,.033,0,2.35,.873,.553,metal,4,null,'shortBody');
    box(-.427,.118,0,2.297,.641,.624,body,5,null,'shortBody');
    box(-.438,.349,0,2.087,.148,.537,trim,4,null,'casing');
    box(-1.515,.014,0,.244,.63,.528,metal,4);
    top(-1.381,.266,.468,.321);
    box(-.632,-.933,0,.513,1.298,.422,rubber,6,rz(-.153),'pack');
    box(-.715,-1.521,0,.571,.116,.458,metal,4,rz(-.144));
    box(.247,-.423,0,.948,.404,.548,body,5,null,'shortBody');
    box(.263,-.586,0,.772,.103,.524,metal,4);
    for(const s of [-1,1]){
      box(-.439,.141,s*.316,1.793,.29,.054,metal,4,null,'casing');
      box(-.533,.134,s*.34,1.261,.116,.031,cut,4);
      box(-.819,.146,s*.377,.365,.095,.077,edge,4);
      box(-.239,-.104,s*.301,.464,.154,.034,rubber);
      for(let i=0;i<2;i++)box(-.325+i*.151,-.099,s*.322,.08,.113,.015,'ab9364',5,rz(-.42));
      for(let i=0;i<5;i++)box(.083+i*.096,-.045,s*.315,.051,.172,.022,trim,4,rz(.381));
      box(.09,-.412,s*.271,.174,.196,.035,trim,4,null,'casing');
      if(fine)for(let i=0;i<6;i++)box(-.68+i*.019,-1.319+i*.118,s*.212,.356,.036,.014,metal,5,rz(-.1));
      pin(-1.239,-.044,s*.318);pin(.519,-.371,s*.285);
    }
    g.bar([-.43,-.826,0],[-.128,-.826,0],.079,metal,4);
    g.bar([-.128,-.826,0],[.05,-.535,0],.078,metal,4);
    box(-.277,-.584,0,.096,.316,.145,rubber,5,rz(.14));
  }
  if(show(0)&&!shotgun&&!compact){
    box(-.43,.04,0,2.38,.755,.596,body,4,null,'casing');
    box(-.405,.325,0,2.205,.204,.552,trim,4,null,'casing');
    box(-.3,-.256,0,1.98,.37,.584,trim,5,null,'casing');
    box(-1.48,-.17,0,.37,.41,.534,rubber,5,null,'casing');
    box(-1.547,.095,0,.196,.544,.651,metal,4);
    box(.361,-.474,0,.864,.323,.564,body,5,rz(-.04),'casing');
    box(.385,-.613,0,.875,.111,.561,metal,4,rz(-.045));
    box(-1.08,-.952,0,.775,1.178,.424,metal,5,null,'handle');
    box(-1.115,-1.01,0,.678,1.018,.443,rubber,6,null,'handle');
    box(-1.255,-1.503,0,.48,.116,.458,metal,4,rz(-.063));
    g.bar([-.895,-.463,0],[-.757,-.821,0],.07,metal,4);
    g.bar([-.76,-.81,0],[-.205,-.81,0],.079,metal,4);
    g.bar([-.211,-.81,0],[-.054,-.51,0],.079,metal,4);
    box(-.533,-.571,0,.113,.305,.114,rubber,5,rz(.27),'casing');
    top(-1.486,.707,.443,.324);
    for(const s of [-1,1]){
      box(-.528,.075,.293*s,1.828,.406,.055,body,4,null,'casing');
      box(-.218,.17,.323*s,1.032,.15,.035,trim,4,null,'casing');
      box(-.203,.163,.344*s,.933,.095,.023,cut,5);
      box(.068,.165,.365*s,.331,.077,.037,edge,4);
      box(.111,.16,.399*s,.227,.098,.061,metal,4);
      box(-1.26,.085,.326*s,.19,.376,.06,trim,4,rz(-.18));
      box(-.977,-.258,.301*s,.275,.093,.083,rubber,4,rz(-.25*s));
      box(-.856,-.29,.35*s,.059,.055,.024,copper,4);
      box(.455,-.416,.295*s,.287,.127,.072,metal,4,null,'casing');
      for(const [x,y] of [[-1.29,.256],[-1.16,-.134],[-.677,-.264],[.371,-.246],[.575,.126],[.08,-.532]])pin(x,y,s*.322);
      if(fine){
        for(let i=0;i<5;i++)box(-1.156+i*.072,.079,s*.331,.031,.173,.013,metal,4,rz(-.275));
        for(let i=0;i<3;i++)box(-.601+i*.119,-.062,.325*s,.065,.127,.009,i===0?copper:light,5,rz(-.446));
        for(let i=0;i<6;i++)box(-1.154+i*.043,-1.242+i*.11,s*.219,.33,.041,.013,'30373b',5,rz(-.06));
        for(let i=0;i<10;i++)box(-.257+i*.041,-.075,.325*s,i%3===0? .025:.014,i%4===0? .109:.071,.013,metal,5);
      }
    }
  }


  if(show(0))for(const s of [-1,1]){
    const [x,y,z,mark]=shotgun?[-.318,-.148,.306,'ПР  ·  Д']:compact?[-.965,-.085,.325,'К  ·  04']:[-.116,-.081,.341,'М  ·  17'];
    box(x,y,z*s,.486,.119,.022,rubber,5);
    g.at('block',x,y,(z+.013)*s,.395,.078,.006,chalk,ink(mark),s===1?null:ry(PI));
  }

  if(show(1)&&shotgun){
    const len=front-.651, mid=.651+len/2;
    rod(mid,.006,0,len+.036,.297,metal);
    box(mid,.166,0,len,.065,.124,rubber,4);
    rod(.838,0,0,.42,.366,rubber);
    rod(front-.184,0,0,.14,.338,rubber);
    box(front-.226,.233,0,.163,.128,.077,metal,4,null,'ramp');
    box(front-.212,.294,0,.088,.054,.041,'e67543');
    const x=.72+(front-.72)*.44,w=len*.558;
    box(x,-.257,0,w,.601,.641,rubber,6,null,'sleeve');
    box(x-.012,-.132,0,w*.968,.247,.666,trim,4,null,'casing');
    for(let i=-5;i<=5;i++){
      const dx=i*w*.071;
      box(x+dx,-.301,0,.063,.389,.681,i===-5?'c95132':metal,5,rz(-.158),'casing');
    }
    for(const s of [-1,1]){
      box(x,-.457,.308*s,w*.686,.079,.049,metal,4);
      pin(x-w*.386,-.118,.324*s);pin(x+w*.388,-.118,.324*s);
    }
  }
  if(show(1)&&compact){
    const len=front-.691, mid=.691+len/2;
    box(mid,-.033,0,len,.612,.573,metal,4,null,'shortBody');
    box(mid,-.114,0,len-.048,.4,.619,body,5,null,'sleeve');
    for(const s of [-1,1]){
      const slots=k[1]==='swift'?2:4;
      for(let i=0;i<slots;i++){
        const x=mid+len*((i+.5)/slots-.5)*.81;
        box(x,.012,.311*s,.113,.336,.021,cut,5,rz(-.375),'casing');
        if(fine)box(x+.028,.056,.323*s,.061,.161,.014,metal,5,rz(-.375),'casing');
      }
      box(.788,-.009,s*.304,.094,.556,.045,rubber,4);
      box(front-.086,-.073,s*.301,.095,.337,.044,trim);
      pin(.786,.038,s*.325);
    }
    top(.732,front-.126,.246,.243);
    box(front-.148,.41,0,.15,.307,.114,metal,4,null,'ramp');
  }
  if(show(1)&&!shotgun&&!compact){
    const width=front-.706, middle=.706+width/2;
    const deep=.659;
    box(middle,0,0,width,deep,.564,body,5,null,'casing');
    box(middle,.23,0,width-.068,.234,.475,body,4);
    box(middle,-.253,0,width-.027,.172,.51,trim,5);
    top(.72,front-.081,.368,.283);
    const count=Math.max(2,Math.floor(width/.343));
    for(const s of [-1,1]){
      box(.781,0,.285*s,.115,.612,.06,metal,4);
      box(front-.121,0,.28*s,.079,.571,.037,trim,4);
      for(let i=0;i<count;i++){
        const step=(width-.338)/count,x=.887+step*(i+.5);
        box(x,.137,.286*s,step*.735,.114,.019,cut,5,rz(k[1]==='swift'? .18:0),'casing');
        if(fine)box(x,.156,.296*s,step*.633,.035,.01,metal,4);
        box(x,-.098,.285*s,step*.647,.102,.016,trim,4,null,'casing');
        box(x,-.108,.298*s,step*.538,.063,.015,rubber,5);
      }
      pin(.786,.186,s*.318,.087);pin(.784,-.153,s*.318,.087);
      pin(front-.105,.045,s*.294);
    }
    if(k[1]==='range'){
      box(middle,-.314,0,width-.22,.129,.48,metal,4);
      for(let i=0;i<14;i++)box(1.034+.153*i,-.37,0,.088,.109,.521,rubber,5);
    }
    box(front-.152,.503,0,.157,.257,.117,metal,4,null,'ramp');
  }


  if(show(2)&&shotgun){
    const len=-1.349-back, x=back+len*.5;
    const dark=k[2]==='loop';
    box(x,-.332,0,len,1.297,.525,dark?metal:body,5,null,'sweep');
    box(back+.022,-.486,0,.225,1.084,.559,rubber,6,rz(-.078));
    box(back+.143,-.461,0,.111,1.03,.536,trim,5,rz(-.074));
    box(-1.681,-.147,0,.468,.428,.475,rubber,6,rz(.428),'casing');
    box(x-.511,.03,0,len*.531,.276,.551,dark?body:trim,5,null,'ramp');
    for(const s of [-1,1]){
      box(x-.373,-.337,s*.26,len*.625,.725,.044,dark?rubber:trim,6,null,'sweep');
      box(x-.361,-.332,s*.286,len*.542,.522,.019,dark?trim:body,5,null,'sweep');
      pin(back+.433,-.339,s*.294,.098);
      if(fine)for(let i=0;i<5;i++)box(-2.282+i*.079,-.26+i*.033,.263*s,.038,.241,.021,metal,4,rz(-.331));
    }
  }
  if(show(2)&&compact){
    const open=k[2]==='loop', len=-1.527-back;
    box(-1.618,.032,0,.223,.521,.496,metal,4);
    for(const s of [-1,1]){
      box(back+len*.5,.121,.172*s,len,.127,.106,edge,4);
      box(-1.633,.102,.206*s,.356,.281,.115,metal,4);
      pin(-1.639,.113,.265*s,.113);
      if(!open)box(back+len*.36,.138,.178*s,len*.674,.191,.165,body,5);
    }
    g.bar([back+.092,-.421,0],[-1.631,-.068,0],.122,metal,4);
    box(back+.086,-.213,0,.22,.935,.423,body,5,rz(-.123),'casing');
    box(back-.006,-.193,0,.127,1.014,.456,rubber,6,rz(-.121));
    if(open)box(back+.116,-.42,0,.278,.176,.481,trim);
  }
  if(show(2)&&!shotgun&&!compact){
    const len=-1.52-back, x=back+len*.5;
    const open=k[2]==='loop',solid=k[2]==='solid';
    rod(-1.757,.019,0,.574,.364,metal);
    box(x,.012,0,len,.336,.426,metal,4);
    box(back+.022,-.178,0,.169,1.201,.501,rubber,6,rz(-.071));
    box(back+.126,-.13,0,.156,1.13,.492,trim,5,rz(-.066));
    if(open){
      g.bar([back+.12,-.64,0],[-1.865,-.054,0],.143,metal,4);
      for(const s of [-1,1])box(x,.023,s*.184,len*.92,.251,.116,body,5);
    }else{
      const cover=len*(solid? .947:.798);
      box(back+.082+cover*.5,-.147,0,cover,1.072,.455,body,5,null,'brace');
      box(back+.116+cover*.42,.288,0,cover*.847,.294,.532,body,5,null,'ramp');
      box(back+.122+cover*.41,.416,0,cover*.772,.088,.537,trim,6);
      for(const s of [-1,1]){
        box(back+.139+cover*.378,-.146,s*.231,cover*.741,.598,.033,trim,5,null,'brace');
        box(back+.188+cover*.351,-.128,s*.249,cover*.628,.426,.022,rubber,5,null,'brace');
        pin(back+.226,-.393,.247*s,.101);
        pin(back+cover-.03,.132,.231*s);
        if(fine)for(let i=0;i<7;i++)box(back+.28+i*cover*.067,.285,.27*s,.041,.115,.015,trim,4,rz(-.253));
      }
    }
    if(fine)for(let i=0;i<8;i++)box(back-.065,-.644+i*.128,0,.036,.043,.5,metal,5,rz(-.052));
  }

  if(show(3)&&k[3]){
    const long=k[3]==='horizon',low=k[3]==='mini',x=low? -.33:-.47;
    box(x,.566,0,long?1.385:low? .506:.818,.151,.461,metal,4,null,'casing');
    if(long){
      rod(x,.925,0,1.621,.322,rubber);
      for(const s of [-1,1]){
        box(x+.378*s,.719,0,.15,.331,.288,metal,4);
        ring(x+.378*s,.925,0,.454,metal);
        rod(x+.715*s,.925,0,.414,.487,metal);
        ring(x+.89*s,.925,0,.55,rubber);
        rod(x+.934*s,.925,0,.051,.422,cut);
        rod(x+.966*s,.925,0,.025,.343,'214953',7);
        if(fine)for(let i=0;i<5;i++)ring(x+s*(.616+i*.043),.925,0,.497,rubber);
      }
      g.at('tube',x,1.145,0,.239,.21,.239,metal,4);
      g.at('tube',x,.925,.225,.224,.198,.224,metal,4,toward);
    }else{
      const r=low? .286:.491,y=.68+r*.514;
      box(x,.683,0,low? .376:.65,.19,.383,rubber,4);
      for(const s of [-1,1]){
        box(x+.021,y,s*r*.499,r*.572,r*.958,.073,metal,4,rz(.128));
        box(x-.071,.647,s*.228,.361,.134,.061,metal,4,null,'casing');
        pin(x-.145,.639,s*.261);pin(x+.013,.639,s*.261);
      }
      box(x-.007,y+r*.48,0,r*.579,.074,r+.049,metal,4);
      box(x+.04,y-.004,0,.029,r*.732,r*.838,'20464e',7,rz(.127));
      g.at('ball',x-.002,y,0,.019,.019,.019,'c64d2a',2);
    }
  }


  if(show(4)&&shotgun){
    const len=(front-.67)*(k[4]==='double'?1.049:k[4]==='slim'? .704:.933);
    const mid=.67+len/2;
    rod(mid,-.279,0,len,.254,metal);
    rod(.788,-.279,0,.303,.337,rubber);
    rod(.612+len,-.279,0,.176,.308,rubber);
    ring(.539+len,-.279,0,.303,'c95132');
    if(k[4]==='double')box(mid,-.377,0,len,.125,.177,trim);
    if(fine)for(let i=0;i<4;i++)ring(.588+len+i*.034,-.279,0,.311,metal);
  }
  if(show(4)&&!shotgun){
    const big=k[4]==='double',short=k[4]==='slim';
    const width=big? .818:compact? .399:.596,h=short? .65:compact?1.237:1.074;
    g.group(matrix(translate(.36,-.602,0),rz(compact? .235:.148)),()=>{
      box(0,-h/2,0,width,h,big? .572:.471,metal,5,null,'pack');
      box(.016,-h+.006,0,width+.062,.146,big? .597:.515,rubber,6);
      for(const s of [-1,1]){
        const z=s*(big? .291:.241);
        box(.014,-h*.533,z,width*.766,h*.654,.035,rubber,6,null,'casing');
        for(let i=0;i<3;i++)box((i-1)*width*.203,-h*.551,z*1.092,.047,h*.527,.032,metal,4);
        box(.017,-h*.257,z*1.117,width*.505,.042,.024,trim);
      }
    });
  }

  if((show(5)&&k[5])||(show(1)&&!k[5])){
    const diameter=shotgun? .373:compact? .209:.251;
    rod((front+tip)/2,0,0,tip-front,diameter,metal);
    rod(front+.079,0,0,.226,diameter*1.36,rubber);
    const len=k[5]==='wave'? .936:k[5]==='focus'? .405:.235;
    const wide=diameter*(k[5]==='wave'?1.66:1.26);
    rod(tip-len/2-.022,0,0,len,wide,rubber);
    for(const f of [.09,.78])ring(tip-len*f-.047,0,0,wide*1.047,metal);
    rod(tip-.024,0,0,.048,wide*.863,cut);
    ring(tip-.005,0,0,wide*.713,edge);
    if(k[5]==='vortex')for(let i=0;i<6;i++)g.group(rx(i*PI/3),()=>{
      box(tip-.213,diameter*.634,0,.335,.064,.082,metal,4);
    });
  }

  if(show(6)&&k[6]){
    const x=.72+(front-.72)*.44, y=shotgun? -.554:compact? -.36:-.377;
    box(x,y,0,.573,.145,.482,metal,4);
    if(k[6]==='ridge'){
      box(x-.032,y-.238,0,.518,.363,.346,rubber,6,rz(.021),'brace');
      box(x-.201,y-.363,0,.189,.197,.366,metal,4,rz(-.087));
    }else{
      box(x,y-.391,0,.353,.772,.338,metal,4,rz(.06));
      box(x,y-.479,0,.366,.577,.357,rubber,6,rz(.06));
      box(x+.027,y-.75,0,.39,.115,.391,metal,4);
    }
  }

  if(show(7)&&k[7]){
    const lightFrame=k[7]==='chain',guard=k[7]==='slow';
    box(-.041,.633,.261,.443,guard? .267:.203,.206,rubber,4);
    box(-.042,.641,.354,.354,.155,.067,guard?trim:metal,4);
    for(const x of [-.148,.063]){
      g.at('nut',x,.641,.398,.087,.033,.087,edge,4,toward);
      g.at('tube',x,.641,.417,.036,.009,.036,cut,4,toward);
    }
    if(lightFrame)box(-.038,.64,.389,.072,.113,.009,cut);
    if(guard)box(-.041,.795,.261,.448,.091,.205,trim,4);
  }
}

// A single near-camera glove, with the cuff following the support hand through the reload pose.
export function supportHand(g,parts,model){
  const k=slotKeys(parts);
  const x=.72+(model.front-.72)*.44;
  const h=model.shotgun?-.47:-.337;
  const sleeve='545748',black='242627',pad='44483d',seam='7c806b';
  const cuboid=(x,y,z,w,h,d,c,rot=null)=>g.at('casing',x,y,z,w,h,d,c,6,rot);
  g.group(translate(x,h,0),()=>{
    const knuckles=k[6]==='guard' ? -.256:k[6]?-.115:0;
    const wrist=[-.328,knuckles-.418,-.486],elbow=[-1.719,-1.498,-1.93];
    g.bar(elbow,wrist,.736,sleeve,6,'tube');
    const along=t=>wrist.map((n,i)=>n+t*(elbow[i]-n));
    for(const [a,b,size,c] of [[.013,.16,.753,black],[.116,.158,.772,pad],[.172,.195,.774,seam],[.203,.313,.782,sleeve],[.32,.407,.797,'464a3d']]){
      g.bar(along(a),along(b),size,c,6,'tube');
    }
    cuboid(-.106,knuckles-.232,-.358,.761,.568,.429,black,rx(-.338));
    cuboid(-.139,knuckles-.226,-.564,.583,.354,.086,pad,rz(.195));
    for(let i=0;i<4;i++){
      const tx=.276-i*.165;
      const y=knuckles-.088-i*.008;
      cuboid(tx,y,-.426,.155,.368,.225,black,rz(-.115));
      cuboid(tx-.007,y+.024,-.541,.135,.202,.046,pad,rz(-.115));
      cuboid(tx-.024,y+.192,-.365,.142,.156,.198,black,rx(.45));
    }
    cuboid(-.283,knuckles+.058,-.388,.324,.241,.248,pad,rz(.54));
    cuboid(-.063,knuckles+.188,-.366,.285,.161,.206,black,rz(.241));
    cuboid(-.037,knuckles+.196,-.474,.167,.089,.03,pad,rz(.245));
  });
}

