import {rx,rz} from '../../Client/math.js'

// Two independent campaign silhouettes. The moving piece is authored in
// the same coordinates as the fixed artwork, but baked in a separate group.
export function compactStyle(g,key,paint,slot,variant) {
  const [body,trim,light]=paint
  const compact=key==='compact'
  const ink='13191c',rubber='20272a',graphite='313a3e',steel='586468',edge='849092'
  const plate=(points,depth,color,z=0)=>g.panel(points,z,depth,color)
  const box=(x,y,z,w,h,d,c,a=0)=>g.at('casing',x,y,z,w,h,d,c,0,a?rz(a):null)
  const disc=(x,y,z,size,d,c)=>g.at('tube',x,y,z,size,d,size,c,0,rx(Math.PI/2))
  const rivet=(x,y,s,z)=>{
    disc(x,y,s*z,.071,.016,ink)
    disc(x,y,s*(z+.009),.045,.012,steel)
    box(x,y,s*(z+.016),.031,.008,.004,ink,.42)
  }
  if(slot===4) {
    const round=variant==='drum',wide=variant==='double',heavy=variant==='heavykit'
    const h=variant==='slim'?.64:round?.63:heavy?.91:wide?1.31:1.13
    const width=wide?.59:heavy?.53:compact?.39:.43
    const drift=compact?.09:.31
    const x=.36,y=compact?-.46:-.39
    const point=(u,v)=>[x+u+drift*v,y-v]
    const outline=(w,top,end)=>[point(-w,top),point(w,top),point(w,end-.06),
      point(w-.05,end),point(.05-w,end),point(-w,end-.06)]
    plate(outline(width/2,0,h),.398,graphite)
    if(round) {
      const [cx,cy]=point(0,h)
      disc(cx,cy,0,.98,.46,rubber)
      for(const s of [-1,1]) {
        disc(cx,cy,s*.233,.825,.021,steel)
        disc(cx,cy,s*.246,.755,.016,graphite)
        for(let i=0;i<10;i++) {
          const a=i*Math.PI/5
          box(cx+.295*Math.cos(a),cy+.295*Math.sin(a),s*.257,.121,.043,.015,i===2?trim:ink,a)
        }
        disc(cx,cy,s*.259,.337,.018,ink)
        disc(cx,cy,s*.269,.244,.015,steel)
      }
    } else {
      plate(outline(width/2+.028,h-.107,h+.037),.446,rubber)
      for(const s of [-1,1]) {
        plate(outline(width/2-.033,.16,h-.125),.016,ink,s*.202)
        const n=wide?4:heavy?2:3
        for(let i=0;i<n;i++) {
          const [cx,cy]=point((i-(n-1)/2)*(width-.106)/n,h*.5)
          box(cx,cy,s*.213,heavy?.098:.043,(h-.435)*Math.hypot(1,drift),.019,
            heavy?steel:graphite,Math.atan(drift))
        }
        box(x+drift*(h-.17),y-h+.17,s*.216,width*.54,.032,.016,trim)
      }
    }
    return
  }
  if(slot!==0)return
  const front=variant==='swift'?1.38:2.19
  plate([[-.463,-.178],[-.357,-.21],[-.318,-.459],[-.202,-.577],
    [-.297,-.56],[-.408,-.447]],.104,graphite)
  box(front-.174,.283,0,.146,.161,.096,ink)
  box(front-.174,.351,0,.062,.118,.058,steel)
  box(-.96,.49,0,.23,.164,.243,ink)
  for(const s of [-1,1]){
    box(-.964,.52,s*.116,.157,.125,.062,graphite)
    rivet(-.961,.521,s,.148)
  }
  if(compact) {
    // Short, stepped outline with a continuous high shoulder and a deep skirt.
    plate([[-2.08,.24],[-1.88,.386],[-1.17,.386],[-.99,.446],[.65,.446],
      [.81,.292],[.81,-.29],[.57,-.39],[.57,-.57],[.125,-.57],
      [.015,-.365],[-.98,-.365],[-1.31,-.166],[-1.89,-.166],[-2.08,-.28]],.442,graphite)
    plate([[-2.15,.178],[-2.02,.312],[-1.952,.28],[-1.952,-.392],[-2.08,-.456],[-2.15,-.402]],.46,rubber)
    plate([[-1.056,-.23],[-.564,-.23],[-.76,-1.288],[-1.22,-1.288],[-1.29,-1.18]],.357,rubber)
    box(-1.009,-1.291,0,.514,.116,.391,graphite)
    box(-.314,-.707,0,.752,.076,.139,graphite)
    box(.043,-.533,0,.074,.419,.146,graphite,.35)
    plate([[.663,.304],[front-.139,.304],[front,.166],[front,-.19],
      [front-.144,-.304],[.663,-.304]],.425,rubber)
    box(front-.059,0,0,.112,.352,.448,steel)
    box(-.183,.452,0,1.43,.056,.269,steel)
    for(let i=0;i<13;i++)box(-.801+i*.103,.492,0,.054,.046,.222,ink)
    for(const s of [-1,1]) {
      plate([[-1.878,.264],[-1.216,.264],[-1.052,.128],[-1.143,-.06],[-1.878,-.06]],.034,body,s*.224)
      plate([[-1.03,.319],[.523,.319],[.697,.195],[.697,-.172],
        [.528,-.251],[-.858,-.251],[-1.03,-.12]],.04,steel,s*.224)
      box(-.135,.084,s*.248,1.244,.222,.014,ink)
      box(-.362,.083,s*.257,.633,.102,.014,graphite)
      box(-.131,.083,s*.277,.161,.098,.077,steel)
      box(.258,-.445,s*.226,.092,.138,.037,ink)
      for(let j=0;j<4;j++)box(-.336+j*.06,-.172,s*.249,.021,.063,.014,rubber)
      box(.334,.084,s*.26,.059,.147,.018,trim)
      for(let i=0;i<5;i++)box(-1.74+i*.098,.115,s*.246,.04,.205,.013,rubber,-.18)
      for(let i=0;i<6;i++)box(-.857-i*.032,-.55-i*.115,s*.182,.315,.044,.024,graphite,-.055)
      const n=variant==='swift'?2:6
      for(let i=0;i<n;i++) {
        const u=.857+i*(front-1.153)/(n-1)
        box(u,.03,s*.218,.081,.275,.023,ink,-.22)
        box(u+.009,.067,s*.232,.032,.154,.009,steel,-.22)
      }
      box((front+.764)/2,-.228,s*.22,front-.976,.037,.023,body)
      rivet(-.89,.199,s,.249)
      rivet(.538,-.137,s,.249)
      box(-.518,-.157,s*.25,.138,.027,.014,light)
    }
  } else {
    // Longer low profile. Open triangular rear, a sloping spine and an
    // uninterrupted dark reveal along the front give it a lighter outline.
    plate([[-2.9,.203],[-2.63,.357],[-1.3,.357],[-.965,.185],[-.965,.052],[-2.9,.052]],.313,graphite)
    plate([[-2.94,.229],[-2.767,.269],[-2.69,-.623],[-2.835,-.688],[-2.95,-.599]],.391,rubber)
    plate([[-2.789,-.483],[-1.168,.116],[-1.044,-.068],[-2.769,-.629]],.227,steel)
    plate([[-1.265,.34],[-1.153,.429],[.413,.429],[.502,.318],[front-.095,.318],
      [front,.203],[front,-.171],[front-.084,-.302],[.76,-.302],[.565,-.53],
      [.093,-.47],[-.04,-.22],[-1.104,-.22],[-1.265,-.081]],.408,graphite)
    plate([[-.978,-.175],[-.501,-.175],[-.765,-.849],[-.791,-1.19],
      [-1.273,-1.115],[-1.237,-.882]],.352,rubber)
    box(-1.034,-1.164,0,.531,.097,.385,steel,-.147)
    plate([[-.729,-.63],[-.285,-.669],[.131,-.463],[.196,-.51],
      [-.259,-.746],[-.758,-.704]],.145,graphite)
    box(-.39,.46,0,1.082,.04,.234,steel)
    box(-1.976,.358,0,1.171,.047,.298,rubber)
    box((front+.746)/2,.315,0,front-.89,.057,.21,steel)
    box(-1.248,.095,0,.138,.605,.49,rubber)
    box(front-.058,-.008,0,.099,.498,.449,ink)
    for(let i=0;i<11;i++)box(-.816+i*.095,.493,0,.056,.041,.273,ink)
    for(const s of [-1,1]) {
      box(-1.992,.201,s*.158,1.234,.091,.022,body)
      box(-2.427,.213,s*.172,.232,.023,.012,edge)
      plate([[-1.139,.297],[-1.047,.37],[.316,.37],[.427,.304],[.427,.046],[-1.139,.046]],.053,body,s*.208)
      plate([[-1.064,.004],[.479,.004],[.362,-.138],[-.94,-.138]],.035,steel,s*.204)
      box(-.416,.199,s*.239,.836,.14,.024,ink)
      box(-.506,.186,s*.252,.531,.063,.01,steel)
      box(.298,.186,s*.238,.092,.129,.024,trim)
      box(-.213,-.047,s*.23,.403,.025,.034,ink)
      box(-1.244,.065,s*.248,.105,.21,.032,steel)
      for(let i=0;i<4;i++)box(-2.858+i*.008,.112-i*.164,s*.199,.094,.076,.019,graphite)
      for(let i=0;i<4;i++)box(-.876-i*.043,-.446-i*.147,s*.183,.281,.064,.021,graphite,.241)
      box((front+.483)/2,-.01,s*.212,front-.71,.544,.035,rubber)
      box((front+.483)/2,-.196,s*.232,front-.78,.037,.019,steel)
      for(let i=0;i<(variant==='swift'?4:9);i++){
        box(.653+i*.166,.031,s*.243,.078,.392,.042,graphite,-.118)
        box(.656+i*.166,.176,s*.264,.044,.034,.008,steel)
      }
      box(front-.144,-.036,s*.236,.036,.393,.038,trim)
      rivet(-1.005,.148,s,.239)
      rivet(.368,-.312,s,.211)
      box(-.879,-.059,s*.225,.116,.024,.016,light)
    }
  }
}
