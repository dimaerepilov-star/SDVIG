"""Workshop 17. Local origin is the 0.6 south spawn (70,90), north is +Y in Blender."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent.resolve()))
from industrial import *

begin()
# Surface library. Palette colors multiply the scanned albedo in linear space.
finish('Brick','fff7ec','red_brick_03',1.91)
finish('ShadowBrick','c3b9ae','red_brick_03',1.91)
finish('Lime','ded8c4','dirty_concrete',3.7)
finish('Footing','938a7a','dirty_concrete',3.1)
finish('Sill','c9bfb1','dirty_concrete',3)
finish('Apron','a4b9cd','worn_asphalt',5.2)
finish('Floor','aaa799','dirty_concrete',4)
finish('Verge','bddda3','sparse_grass',3.3)
finish('Sage','e3ede8','factory_wall',3.5,.57,.17)
finish('Iron','343c3e',rough=.58,metal=.35)
finish('Window','354f56',rough=.24,metal=.47)
finish('Glass','667d80',rough=.26,metal=.39)
finish('Windscreen','304652',rough=.16,metal=.32)
finish('VanPaint','c2b9a2',rough=.53,metal=.175)
finish('Frost','91a3a2',rough=.31,metal=.26)
finish('Steel','717c7c',rough=.48,metal=.49)
finish('LightSteel','b5bcb4',rough=.56,metal=.48)
finish('Rust','9c4c30',rough=.66,metal=.27)
finish('Red','bd4834',rough=.68,metal=.12)
finish('Oxide','693a2d',rough=.66,metal=.27)
finish('Bark','524232')
finish('Green','214b45',rough=.61,metal=.16)
finish('Stripe','e5a436',rough=.66,metal=.13)
finish('Cream','eee2c9',rough=.72)
finish('Ink','202827',rough=.63)
finish('Night','11191d',rough=.79)
finish('Worklight','ffedca',rough=.3,glow=3)
finish('Amber','ff9328',rough=.5,glow=1.6)
finish('Blue','3d6471',rough=.57,metal=.25)
finish('Pine','916d46')
finish('Fresh','c49964')
finish('Paint','ffda8b','dirty_concrete',2)
finish('Olive','727e3f')
finish('Reed','a39559')
finish('Moss','525d39')
finish('Charcoal','262a29')
finish('Slate','525b5b',rough=.84)
finish('Board','c09b6e')
finish('Tape','dabd8d')

def window(x,y,z,w,h,ang=0,south=True):
    """Steel mullions with alternating cool and dusty panes."""
    def part(k,a,b,c,sw,d,sh):
        box(k,x+a*cos(ang)-b*sin(ang),y+a*sin(ang)+b*cos(ang),z+c,sw,d,sh,ang)
    part('Iron',0,0,0,w,.11,h)
    n=max(1,round(w/.93))
    rows=2 if h<2.1 else 3
    for i in range(n):
        for j in range(rows):
            col=rng.choice(['Window','Glass','Glass','Window','Glass','Window','Frost']) if south else rng.choice(['Window','Glass','Window'])
            part(col,(-.5+(i+.5)/n)*w,-.062,(-.5+(j+.5)/rows)*h,w/n-.05,.028,h/rows-.05)
        if i%2==0:
            part('Iron',(-.5+i/n)*w,-.078,0,.048,.077,h+.04)
    part('Sill',0,-.071,-h/2-.055,w+.21,.29,.12)
    part('Oxide',0,-.01,h/2+.065,w+.19,.23,.13)

def downpipe(x,y,H):
    pipe('Steel',(x,y,.27),(x,y,H),.087)
    pipe('Steel',(x,y,.29),(x,y-.24,.1),.087)
    for z in (.49,2.1,3.8,H-.16):
        pipe('Iron',(x,y,z),(x,y,z+.065),.105)
        box('Iron',x,y+.088,z,.06,.21,.057)

def front(x0,x1,y,H,windows=True):
    w=x1-x0
    x=(x0+x1)/2
    box('Sage' if west else 'Brick',x,y,H/2,w,.46,H)
    solid(x,y,H/2,w,.48,H)
    box('Footing',x,y,.68,w+.02,.53,1.36)
    box('Sill',x,y,1.33,w+.06,.57,.105)
    box('Oxide',x,y,H-.34,w+.1,.56,.11)
    box('Iron',x,y,H+.07,w+.22,.66,.17)
    box('Steel',x,y-.24,H+.16,w+.2,.21,.05)
    if windows:
        n=max(1,round(w/4.2))
        for i in range(n):
            pos=x0+w*(i+.5)/n
            window(pos,y-.25,H-1.64,w/n-.58,1.47)
        for i in range(n+1):
            box('Blue' if west else 'ShadowBrick',x0+w*i/n,y-.211,H*.49,.295,.25,H*.98)
        if w>5: downpipe(x0+.24,y-.39,H-.08)

def side(x,y0,y1,H,facing):
    w=y1-y0
    y=(y0+y1)/2
    box('Sage' if west else 'Brick',x,y,H/2,.46,w,H)
    solid(x,y,H/2,.48,w,H)
    box('Footing',x,y,.67,.53,w,1.34)
    box('Sill',x,y,1.33,.58,w,.105)
    box('Iron',x,y,H+.07,.66,w+.12,.17)
    n=max(1,round(w/3.5))
    for j in range(n):
        window(x+facing*.25,y0+(j+.5)*w/n,H-1.64,w/n-.47,1.47,facing*pi/2,False)
        box('Blue' if west else 'ShadowBrick',x+facing*.22,y0+j*w/n,H*.5,.27,.25,H)

def hazard(x,y,z=1.04,H=2.08):
    box('Ink',x,y,z,.34,.16,H)
    for i in range(int(H/.41)):
        lo=z-H*.5+i*.41+.012
        face('Stripe',[(x-.169,y-.082,lo),(x+.169,y-.082,lo+.164),(x+.169,y-.082,lo+.357),(x-.169,y-.082,lo+.193)])
    box('Steel',x,y,z+H/2,.36,.19,.075)

def stack(x,y,H,r):
    group('Stack_%02d'%int(x+50))
    def point(h): return (x,y,h)
    for i in range(10):
        a,b=i*.1,(i+1)*.1
        radius=r*(1-.39*a)
        pipe('Cream' if i in (6,8) else ('Red' if i>5 else 'ShadowBrick'),point(H*a),point(H*b),radius,32,r*(1-.39*b))
        pipe('Iron',point(H*a-.045),point(H*a+.045),radius+.043,32)
    pipe('Ink',point(H-.2),point(H+.07),r*.64,32)
    for h in (.56*H,.89*H):
        R=r*(1-.39*h/H)+.55
        pipe('Iron',point(h),point(h+.125),R,28)
        a=[(x+cos(i*tau/20)*R,y+sin(i*tau/20)*R,h+1.04) for i in range(20)]
        for p,q in zip(a,a[1:]+a[:1]):
            pipe('Iron',p,q,.032,5)
            pipe('Iron',p,(p[0],p[1],h),.026,5)
    for s in (-.185,.185):
        pipe('Ink',(x+s,y-r-.16,2),(x+s,y-r*.61-.16,H),.033,6)
    for i in range(6,int(H/.33)):
        dy=y-r*(1-.39*i*.33/H)-.16
        beam('Ink',(x-.185,dy,i*.33),(x+.185,dy,i*.33),.028)

def roof(x0,x1,y0,y1,z):
    x,y=(x0+x1)/2,(y0+y1)/2
    box('Slate',x,y,z,x1-x0,y1-y0,.23)
    solid(x,y,z,x1-x0,y1-y0,.23,kind='roof')
    box('Iron',x,y0,z,x1-x0+.18,.24,.25)
    for i in range(1,int((x1-x0)/4)+1):
        a=x0+3.4*i
        if a>x1-.65:continue
        box('Sage',a,y+1,z+.51,2.06,5.25,.84)
        box('Iron',a,y+1,z+.98,2.18,5.42,.16)
        for h in range(5): box('Slate',a,y-1.658,z+.23+.14*h,1.85,.09,.04)

# South arrival at x=70, z=90 of the server layout. The 6.8 m opening is at x=70, z=59.
group('South_Arrival')
box('Verge',0,18,-.135,170,148,.22)
group('Horizon')
box('Verge',0,18,-.424,435,435,.45)
group('South_Arrival')
box('Apron',0,5,-.085,8.4,21,.17)
box('Apron',1,21.5,-.085,59,12,.17)
box('Apron',2.52,29.25,-.085,13.3,3.5,.17)
box('Floor',.5,36.98,-.079,17,12,.16)
box('Floor',16,26.75,-.064,14,9.5,.16)
solid(0,18,-.12,82,73,.24,kind='ground')
# Two service wings retain the stepped silhouette of the map.
group('East_Foundry' if west else 'West_Foundry')
front(-17,-4,24,5.15)
side(-4,24,31,5.15,1)
front(-24,-17,26,5.15)
side(-17,24,26,5.15,-1)
roof(-17,-4,24,47,5.22)
roof(-24,-17,26,47,5.22)
side(-24,26,47,5.15,-1)
group('West_Depot' if west else 'East_Depot')
front(9,14.1,22,5.15)
front(17.9,22.4,22,5.15,False)
box('Blue' if west else 'Brick',16,22,4.59,3.81,.46,1.12)
box('Iron',16,21.815,4.04,4.35,.35,.21)
box('Sage',16,22.04,3.64,3.8,.11,.72)
solid(16,22,4.2,3.86,.52,1.88,kind='gate')
side(9,22,31,5.15,-1)
side(22.4,22,32 if west else 40,5.15,1)
roof(9,22.4,22,45,5.22)
if not west:
    box('Brick',15.74,30.9,2.57,13.2,.46,5.15)
    solid(15.74,30.9,2.57,13.2,.46,5.15)
hazard(14.03,21.67)
hazard(17.96,21.67)
if not west:
    label('СКЛАД','Cream',15.99,21.69,4.6,2.87,.49)
    label('03','Cream',20.06,21.75,2.96,2.38,1.62)
downpipe(18.34,21.625,5.1)
group('Assembly_Wall')
front(-4,-3.4,31,5.15,False)
front(3.4,9,31,5.15,False)
box('Brick',0,31,4.6,6.8,.46,1.1)
solid(0,30.845,4.57,6.86,1.132,1.137,kind='gate')
box('Oxide',0,30.96,5.11,7.23,.61,.18)
roof(-4,9,31,45,5.22)
box('Brick',.5,43,2.59,17,.47,5.18)
solid(.5,43,2.6,17,.47,5.2)
side(-8,31,43,5.15,1)
side(9,31,43,5.15,-1)
box('Brick',-6,31,2.6,4,.46,5.2)
solid(-6,31,2.6,4,.46,5.2)
group('Gate_17')
# Open steel leaves on exterior rails.
for sign,x in ((-1,-3.04),(1,4.06)):
    w=1.03 if sign<0 else 1.86
    box('Sage',x,30.665,1.994,w,.16,3.92)
    for side0 in (-1,1):
        box('Iron',x+side0*(w/2-.035),30.546,2,.079,.094,4.01)
        box('Steel',x,30.54,2+1.92*side0,w,.105,.094)
    for j in (0,1):
        beam('Green',(x-w*.46,30.551,.15+j*1.9),(x+w*.46,30.551,1.97+j*1.9),.092)
    box('Green',x,30.543,2,w,.136,.105)
    solid(x,30.66,2,w,.22,4,kind='gate')
for x in (-3.57,3.57):
    hazard(x,30.395,1.53,3.06)
    box('Iron',x,30.54,3.61,.38,.26,1.04)
    box('Steel',x,30.53,4.02,.52,.45,.16)
    box('Amber',x,30.366,3.41,.138,.17,.19)
    for y in (29.57,31.67):
        pipe('Stripe',(x,y,0),(x,y,1.01),.104)
        for z in (.2,.64):pipe('Ink',(x,y,z),(x,y,z+.18),.106)
        box('Iron',x,y,.055,.32,.32,.11)
        solid(x,y,.51,.27,.27,1.02,kind='bollard')
box('Iron',0,30.51,4.07,8.16,.52,.23)
box('Green',.93,30.48,4.95,7.88,.42,1.44)
box('Stripe',-2.305,30.248,4.95,1.409,.052,1.44)
label('17','Ink',-2.301,30.198,4.95,1.05,.86)
label('СБОРОЧНЫЙ','Cream',1.633,30.218,4.95,5.86,.665)
box('Iron',.93,30.43,5.71,8.16,.62,.114)
for x in (-2.31,-.15,2.01,4.15):
    beam('Iron',(x,30.55,5.61),(x,29.89,5.89),.055)
    box('Slate',x,29.91,5.89,.51,.33,.125)
    box('Worklight',x,29.91,5.818,.46,.28,.028)
box('Cream',6.73,30.69,2.99,2.3,.16,1.006)
label('ВХОД','Green',6.73,30.584,3.06,1.86,.404)
box('Green',6.73,30.57,2.714,1.78,.036,.058)
stack(-10.6,38,26,1.78)
stack(-17.7,44,21,1.54)

# Road markings, standoff and cargo. Distances use metres.
group('Arrival_Markings')
for side0 in (-1,1):
    for i in range(-1,15):
        box('Paint',side0*3.35,1.98*i,.004,.1,1.95,.007)
    for i in range(6):
        box('Paint',side0*.089,.3+3.26*i,.007,.062,1.53,.009)
    for i in range(13):
        box('Sill',side0*4.235,-3.3+1.45*i,.04,.235,1.427,.215)
        if i%3==2:
            box('Lime',side0*4.55,-3.3+1.45*i,.0,.13,.8,.046)
box('Paint',0,25.9,.005,6.7,.26,.009)
for i in range(11):box('Paint',-2.95+.59*i,27.15,.004,.205,1.54,.008,-.46)
for x in (4.72,-4.72):
    box('Paint',x,18.91,.004,3,.096,.008)
for x in (-19,-15,-11,-7,7,11,15,19):
    box('Paint',x,18.2,.005,.089,4.32,.006)
for x in (-7.12,6.73):
    for y in (17.75,19.37,21.21):
        box('Iron',x,y,.011,.44,.61,.022)
        for j in range(7):
            box('Steel',x-.193+j*.066,y,.025,.02,.57,.034)
group('South_Trees')
for sx,sz,h in [(63,79,9),(59,85,7),(62,92,10),(52,77,8),(77,81,9),(81,83,7),(78,92,10),(92,77,8),(100,72,9),(44,72,9),(97,89,8),(43,85,10),(80,95,8),(58,93,7)]:
    x,y=sx-70,90-sz
    prop('Tree',x,y,-.02,h/4.5,rng.uniform(0,360))
    solid(x,y,h*.34,.57,.57,h*.68,kind='tree')
for i in range(40):
    t=i*tau/40
    prop('Tree',46*cos(t),16+51*sin(t),-1,rng.uniform(1.7,3.8),rng.randrange(360))
prop('Drum',-3.71,19.24)
prop('Drum',-4.39,19.24)
prop('Drum',-4.05,19.75)
prop('Crate',-3.83,18.44,0,1.3,12)
prop('Crate',-3.83,18.44,.329,1.3,12)
meta['props'][-1]['id']=17
solid(-4.05,19.08,.46,1.38,1.98,.92,kind='drum')
for i in range(3):
    prop('Drum',5.81+i*.697,29.52)
solid(6.5,29.52,.47,2.1,.69,.94,kind='drum')
def carton(x,y,z,w,d,h):
    box('Board',x,y,z+h*.5,w,d,h)
    box('Tape',x-w*.1,y,z+h*.5,.062,d+.006,h+.008)
    box('Cream',x+w*.21,y-d*.5-.005,z+h*.65,.22,.006,.136)
    box('Ink',x+w*.21,y-d*.5-.009,z+h*.663,.132,.003,.026)

def rack(x,y,n=3):
    group('Parts_Rack_'+str(round(x*10)))
    for i in range(n):
        X=x+i*2.7
        for sign in (-1,1):
            for m in (-1,1):
                box('Blue',X+sign*1.308,y+m*.58,1.77,.102,.107,3.54)
                box('Stripe',X+sign*1.308,y+m*.58,.227,.14,.15,.45)
            for k in range(3):
                beam('Steel',(X+1.308*sign,y-.567,.24+1.08*k),(X+1.308*sign,y+.567,1.32+1.08*k),.044)
        for k in range(4):
            h=.158+k*.856
            box('Bark',X,y,h,2.7,1.15,.095)
            for sign in (-1,1):box('Rust',X,y+.573*sign,h,2.62,.087,.124)
            if k%2==0:
                box('Cream',X-.931,y-.622,h,.359,.018,.112)
                label('A'+str(10+i*2+k),'Ink',X-.933,y-.635,h,.167,.078)
            for j in range(3):
                if rng.random()<.2: continue
                pos=X+(j-1)*.811
                if rng.random()<.32:prop('Crate',pos,y-.146,h+.054,1.32,-5)
                else:carton(pos,y,h+.054,.772,.965,rng.uniform(.31,.67))
        solid(X,y,1.77,2.706,1.275,3.54,kind='rack')

def pallet(x,y,load=True):
    for i in (-1,0,1):
        box('Pine',x+.49*i,y,.071,.11,.942,.126)
    for i in range(7):
        box('Fresh' if i%3==0 else 'Pine',x,y-.45+i*.15,.145,1.21,.131,.035)
    if load:
        for i in range(2):
            for j in (-1,1):
                carton(x+j*.289,y,.17+.399*i,.569,.823,.392)
        solid(x,y,.49,1.22,1.07,.98,kind='cargo')
    else:
        solid(x,y,.08,1.22,1.07,.16,kind='stop')

def drum_stack(x,y):
    for ix in (-1,1):
        for iy in (-1,1):
            prop('Drum',x+ix*.331,y+iy*.343,0,1,rng.randint(0,359))
    solid(x,y,.475,1.35,1.39,.95,kind='drum')

group('Workshop_Roof')
for i,y in enumerate((32.55,36.73,40.77)):
    for x in (-7.66,8.67):
        box('Iron',x,y,2.42,.26,.23,4.84)
        box('Stripe',x,y,.662,.295,.258,1.324)
    for z in (4.38,4.96):
        box('Iron',.5,y,z,16.75,.143,.117)
    solid(.5,y,4.68,16.75,.14,.73,kind='pipe')
    for j in range(16):
        beam('Rust',(j-7.5,y,4.4+.55*(j%2)),(j-6.5,y,4.4+.55*((j+1)%2)),.077)
    for x in (-5.85,-1.92,2.05,6.12):
        # The raised stair and landing use side lights to keep the headroom clear.
        if x>5 and y>35:
            box('Iron',8.468,y+.57,4.186,.403,1.255,.122)
            box('Worklight',8.336,y+.57,4.108,.239,1.141,.053)
            solid(8.468,y+.57,4.165,.418,1.255,.185,kind='lamp')
            continue
        box('Iron',x,y,4.198,.109,.089,.37)
        box('Steel',x,y,4.018,1.91,.37,.11)
        box('Worklight',x,y,3.966,1.794,.303,.052)
        solid(x,y,4.11,1.918,.384,.33,kind='lamp')
        if x in (-1.92,2.05):lamp(x,y,3.62,6.6,4.7,'ffe8bd')
for x in (-4.2,4.18):
    box('Stripe',x,37.29,4.244,.313,11.33,.23)
    solid(x,37.29,4.244,.38,11.36,.27,kind='pipe')
    box('Rust',x,37.29,4.128,.374,11.33,.053)
for x in (-2.66,2.66):
    box('Paint',x,36.46,.008,.111,10.69,.01)
for y in (23,26.5,29.3):
    for x in (11.72,15.8,20.01):
        box('Steel',x,y,4.872,.105,.104,.556)
        box('Iron',x,y,4.539,2.11,.418,.139)
        box('Worklight',x,y,4.45,2.01,.31,.073)
lamp(15.85,26.61,3.7,8,4.5)
group('Workshop_Rear')
box('Lime',.5,42.729,2.123,16.57,.106,4.246)
box('Green',.5,42.638,.87,16.58,.102,1.75)
box('Rust',.5,42.55,1.74,16.59,.096,.082)
box('Iron',.17,42.515,1.752,4.43,.17,3.504)
box('Sage',.17,42.39,1.65,4.167,.16,3.304)
for i in range(15):
    box('Green',.17,42.292,.162+i*.22,4.128,.055,.036)
box('Stripe',.17,42.24,2.21,2.74,.061,.581)
label('УЧАСТОК  05' if west else 'УЧАСТОК  02','Ink',.17,42.187,2.21,2.53,.309)
for x in (-1.99,2.35):hazard(x,42.241)
solid(.17,42.456,1.76,4.51,.61,3.53,kind='gate')
lamp(-5.3,36.04,3.7,7,3.6)
lamp(6.07,36.04,3.7,7,3.6)
rack(-6.145,34.92,2)
rack(4.21,41.19,2)
if west:
    rack(11.18,28.73,2)
    rack(20.64,28.73,1)
else:
    rack(14.55,28.73,2)
group('Workshop_Stores')
drum_stack(-5.64,39.58)
pallet(-3.29,38.52)
pallet(-3.54,39.72,False)
# Leave a clear turning aisle past the gate bollard, across the full width of the stairs.
pallet(4.16,35.18)
drum_stack(7.89,33.59)
pallet(14.76,25.86)
pallet(17.42,24.38)
if west:
    # 17005 has a 4.6 m opening into the rear bay at world z=58.
    # The gap between the depot and the north wall leads to the service lane.
    group('Receiving_05')
    for lo,hi in ((9,14.7),(19.3,22.4),(24,27)):
        front(lo,hi,32,5.15,False)
    side(27,32,44,5.15,1)
    side(9,43,44,5.15,-1)
    front(9,27,44,5.15,False)
    roof(22.4,27,32,44,5.22)
    box('Floor',15.7,37.25,-.064,13.4,12.5,.16)
    box('Floor',24.7,38,-.064,4.6,12,.16)
    box('Apron',24.7,29.7,-.085,4.6,4.6,.17)
    for x,w in ((17,4.6),(23.2,1.6)):
        box('Blue',x,32,4.31,w,.46,1.68)
        solid(x,32,4.31,w,.5,1.68,kind='gate')
        box('Iron',x,31.72,3.55,w+.32,.284,.21)
        for s in (-1,1):
            hazard(x+s*(w/2+.116),31.69,1.61,3.22)
            post=x+s*(w/2+.116)
            box('Ink',post,32.31,1.61,.31,.16,3.22)
            for j in range(8):
                beam('Stripe',(post-.15,32.403,.23+j*.38),(post+.15,32.403,.38+j*.38),.033,.165)
    label('ПРИЁМКА','Cream',17,31.714,4.27,3.21,.55)
    box('Green',23.2,32.285,4.04,1.87,.17,.62)
    label('ВЫХОД','Cream',23.2,32.39,4.04,1.45,.31,pi)
    label('05','Cream',25.57,31.71,2.3,1.32,.91)
    # Overhead rails and two lit inspection lanes.
    for y in (33.92,38.67,42.59):
        box('Iron',18,y,4.81,17.88,.18,.39)
        box('Rust',18,y,4.597,17.95,.36,.065)
        for x in (11.98,17.12,23.28):
            box('Steel',x,y,4.449,2.44,.44,.173)
            box('Worklight',x,y,4.342,2.334,.333,.057)
    lamp(15.85,35.9,3.8,8,4.2,'e0f0ff')
    lamp(22.61,36.89,3.75,8,4.4,'e0f0ff')
    for x in (15.36,18.64):
        box('Paint',x,30.48,.022,.107,12.88,.008)
    for x in (20.9,22.0,23.1):
        for d in (-1,1):
            beam('Paint',(x-.55,33.89+.45*d,.023),(x,33.89,.023),.11,.008)
    for i in range(10):
        box('Paint',23.27,22.81+1.054*i,.016,.115,.677,.009)
    for s in (-1,1):
        beam('Paint',(23.27,26.8,.015),(23.27+.431*s,26.254,.015),.11,.01)
    # Turn the desk towards the inspection aisle and leave the exit clear.
    group('Receiving_Desk')
    for x in (24.06,24.70):
        for y in (33.68,36.32):
            box('Blue',x,y,.489,.083,.087,.98)
            box('Ink',x,y,.049,.12,.12,.097)
    box('Steel',24.38,35,.28,.788,2.735,.07)
    box('Pine',24.38,35,.998,.951,2.86,.103)
    box('Blue',24.821,35,1.58,.11,2.87,1.148)
    box('Cream',24.744,35,1.758,.063,2.54,.525)
    label('ПРИЁМКА  05','Ink',24.696,35,1.758,2.11,.296,-pi/2)
    box('Steel',24.673,35,2.163,.445,2.932,.08)
    box('Worklight',24.568,35,2.11,.168,1.948,.041)
    lamp(24.074,35,1.925,2.85,1.64,'ffebbf')
    solid(24.38,35,1.074,1.011,2.87,2.148,kind='bench')
    carton(24.318,35.9,1.05,.422,.573,.42)
    box('Ink',24.091,35.9,1.279,.018,.167,.112)
    box('Cream',24.077,35.9,1.279,.016,.144,.085)
    for i in range(4):
        box('Cream',24.21,34.83,1.06+i*.019,.28,.38,.018,.13*i)
    for i in range(7):
        box('Steel',24.114+.029*i,34.82,1.13,.008,.24,.003,.022)
    for z in (.353,.54,.727):
        box('Rust',24.288,34.37,z,.645,.76,.182)
        box('Steel',23.951,34.37,z,.044,.233,.035)
    for y in (33.8,34.17,34.54):
        box('Iron',24.511,y,1.092,.31,.312,.093)
        pipe('Amber',(24.511,y,1.138),(24.511,y,1.162),.076,12)
    group('Receiving_Stacks')
    # Entry stacks, plus a clear aisle to both doors.
    pallet(18.47,38.12)
    pallet(19.68,38.12)
    for x in (16.47,21.53):
        pallet(x-.61,41.4)
        pallet(x+.61,41.4)
    drum_stack(10.73,35.05)
    rack(11.12,40.78,2)
    group('West_Dock_Canopy')
    for x in (13.11,18.97):
        box('Blue',x,19.41,1.884,.198,.205,3.77)
        box('Stripe',x,19.41,.481,.269,.283,.961)
        solid(x,19.41,1.883,.27,.283,3.766,kind='post')
        beam('Iron',(x,19.41,2.93),(x,20.44,3.77),.136)
    for x in (12.52,13.94,15.36,16.78,18.2,19.62):
        beam('Blue',(x,19.05,3.744),(x,21.86,3.964),.16)
    for i in range(19):
        x=12.57+i*.39
        beam('LightSteel',(x,18.95,3.86),(x,21.85,4.08),.39,.082)
        beam('Steel',(x-.19,18.95,3.918),(x-.19,21.85,4.138),.048,.079)
    box('Blue',16.08,19.02,3.779,7.53,.145,.284)
    box('Stripe',16.08,18.927,3.745,7.53,.047,.044)
    box('Iron',16,19.023,4.282,4.88,.124,1.044)
    box('Cream',16,18.953,4.282,4.72,.052,.916)
    box('Blue',17.786,18.912,4.282,1.153,.055,.916)
    label('05','Cream',17.786,18.851,4.282,.824,.607)
    label('СКЛАД','Ink',15.394,18.879,4.282,2.905,.502)
    box('Blue',8.701,24.146,1.94,.109,3.311,.834)
    label('СКЛАД  05','Cream',8.632,24.146,1.94,2.69,.404,-pi/2)
    solid(16.08,20.458,3.915,7.53,2.9,.45,kind='roof')
    for x in (14.45,17.59):
        box('Worklight',x,20.84,3.801,1.68,.288,.061)
    lamp(16,20.39,3.542,6.6,2.67,'e1f4ff')
# Yellow steel inspection platform and stair on the east workshop wall.
group('Maintenance_Steps')
for x in (1.38,4.27):
    box('Paint',x,33.06,.009,1.08,.109,.008)
    for s in (-1,1):
        beam('Paint',(x+.53,33.06,.009),(x+.218,33.06+s*.273,.009),.111,.008)
for s in (-1,1):
    beam('Paint',(6.17,33.62,.009),(6.17+s*.316,33.292,.009),.117,.008)
box('Green',5.312,38.94,2.904,.065,2.455,.531)
box('Cream',5.271,38.94,2.904,.026,2.375,.454)
label('ПЛОЩАДКА','Green',5.232,38.94,2.904,2.147,.294,-pi/2)
box('Slate',6.83,39.02,2.286,3.03,2.682,.17)
solid(6.83,39.02,2.286,3.03,2.68,.17,kind='deck')
for x in (5.424,8.24):
    for y in (37.85,40.258):
        box('Iron',x,y,1.166,.149,.158,2.332)
        solid(x,y,1.16,.145,.16,2.32,kind='post')
for i in range(13):
    y=34.025+.29*i
    z=(i+1)*2.37/13
    box('Steel',6.175,y,z-.063,1.59,.306,.126)
    box('Stripe',6.175,y-.131,z+.002,1.59,.051,.011)
for x in (5.39,6.969):
    beam('Iron',(x,33.87,.036),(x,37.65,2.33),.129,.216)
    for inc in (.61,1.071):
        pipe('Stripe',(x,33.87,.12+inc),(x,37.65,2.37+inc),.041)
    for y,z in ((33.87,.1),(35.8,1.28),(37.65,2.37)):
        pipe('Stripe',(x,y,z),(x,y,z+1.05),.042)
    solid(x,35.765,1.767,.117,4.445,1.05,-31.6,kind='stairRail')
solid(6.174,35.755,1.127,1.529,4.48,.204,-31.6,kind='stair')
for a,b in [((5.39,37.65),(5.39,40.29)),((5.39,40.29),(8.24,40.29)),((8.24,40.29),(8.24,37.65)),((8.24,37.65),(6.969,37.65))]:
    for z in (2.96,3.436):
        pipe('Stripe',(*a,z),(*b,z),.044,8)
    pipe('Stripe',(*a,2.332),(*a,3.436),.041,8)
    solid((a[0]+b[0])/2,(a[1]+b[1])/2,2.896,abs(a[0]-b[0])+.069,abs(a[1]-b[1])+.069,1.07,kind='rail')
# A closed south checkpoint defines the edge of this standalone scene.
def panels(start,finish):
    x,y=start
    dx,dy=finish[0]-x,finish[1]-y
    count=round(sqrt(dx*dx+dy*dy)/3.2)
    ang=atan2(dy,dx)
    span=sqrt(dx*dx+dy*dy)/count
    for i in range(count):
        px=x+dx*i/count
        py=y+dy*i/count
        box('Footing',px,py,1.43,.31,.38,2.88,ang)
        cx=px+dx/(2*count)
        cy=py+dy/(2*count)
        box('Sill',cx,cy,1.31,span-.09,.205,2.59,ang)
        box('Lime',cx,cy,2.57,span-.08,.31,.13,ang)
        for z in (.17,1.23):
            box('Footing',cx,cy,z,span-.03,.232,.13,ang)
        for h in (2.68,2.84):
            pipe('Iron',(px,py,h),(px+dx/count,py+dy/count,h),.014,6)
    solid(x+dx/2,y+dy/2,1.4,abs(dx)+.29,abs(dy)+.29,2.8,kind='fence')
group('South_Fence')
panels((-27,-5.27),(-4,-5.27))
panels((4,-5.27),(27,-5.27))
panels((-27,-5.27),(-27,26))
panels((27,-5.27),(27,32 if west else 27))
panels((-27,26),(-23.9,26))
if not west: panels((22.35,27),(27,27))
for sign in (-1,1):
    x=sign*2
    box('Sage',x,-5.29,1.325,4,.13,2.58)
    for k in (-1,1):
        box('Green',x+k*1.956,-5.153,1.344,.1,.152,2.669)
        box('Iron',x,-5.158,1.329+1.222*k,3.98,.116,.13)
    beam('Green',(x-1.91,-5.098,.193),(x+1.91,-5.098,2.494),.098)
    box('Lime',sign*4.12,-5.29,1.627,.46,.54,3.264)
    box('Iron',sign*4.12,-5.29,3.253,.62,.65,.14)
    box('Amber',sign*4.12,-5.29,3.45,.125,.125,.265)
solid(0,-5.23,1.44,8.35,.27,2.89,kind='gate')
box('Green',0,-5.063,1.641,3.3,.14,.56)
label('ПРОХОДНАЯ','Cream',0,-4.965,1.641,2.912,.338,pi)
box('Stripe',-3.68,-3.53,.624,.35,.41,1.247)
box('Ink',-3.68,-3.53,1.29,.34,.439,.12)
box('Cream',-.097,-3.53,1.15,7.416,.15,.142)
for i in range(10):
    box('Red',-3.32+i*.71,-3.53,1.151,.37,.166,.146)
solid(0,-3.53,.776,7.92,.36,1.55,kind='gate')
box('Apron',0,-22.41,-.093,7.68,36.98,.16)
group('Checkpoint')
box('Brick',-6.39,-1.69,1.566,4.22,4.83,3.135)
box('Footing',-6.39,-1.69,.394,4.32,4.87,.788)
window(-4.259,-1.65,1.934,4.123,1.312,pi/2)
window(-5.824,.748,1.937,2.182,1.32,pi)
box('Green',-6.39,-1.69,3.22,4.753,5.36,.259)
box('Iron',-6.39,-1.69,3.379,4.837,5.464,.069)
box('Cream',-5.824,.873,.923,1.818,.09,.39)
label('КПП  01','Ink',-5.824,.93,.924,1.54,.29,pi)
solid(-6.39,-1.69,1.61,4.4,4.96,3.22,kind='booth')
# Repeated factory boundary adds depth behind the checkpoint.
group('Beyond_Fence')
box('Sage',-16,-20,3.51,25,11,7)
box('Iron',-16,-20,7.15,25.9,11.3,.3)
box('Brick',17,-25,4.1,28,9.94,8.2)
box('Slate',17,-25,8.3,28.33,10.22,.188)
for x in (6.42,10.61,14.8,18.99,23.18,27.37):
    window(x,-19.94,6.385,3.76,1.55,pi,False)
for x in (-19,-14,-9,16,19,22,25):
    pipe('Steel',(x,-24,5),(x,-24,10.35),.767,20)
    pipe('Iron',(x,-24,10.29),(x,-24,10.52),.92,20)
for x in (-33,34):
    box('Sage',x,13.2,2.79,9,38,5.58)
    box('Iron',x,13.2,5.55,9.58,38.2,.29)
    for y in (1,9,16,24):
        box('Blue',x,y,6.276,3.52,4.715,1.36)
        box('Steel',x,y,7.02,3.815,4.914,.143)

# Utility lines, yard lights and an overhead pipe rack.
group('Yard_Lights')
for s in (-1,1):
    for y in (3.62,13.77):
        x=s*5.31
        pipe('Steel',(x,y,.17),(x,y,6.68),.113,12,.075)
        box('Footing',x,y,.412,.398,.423,.824)
        beam('Iron',(x,y,6.25),(x-s*1.74,y,6.956),.082)
        beam('Steel',(x,y,6.672),(x-s*1.51,y,6.884),.061)
        box('Slate',x-s*1.86,y,6.925,.762,.41,.138)
        box('Cream',x-s*1.86,y,6.857,.67,.339,.051)
        solid(x,y,1.256,.341,.367,2.52,kind='post')
    for y,yy in ((-5.26,3.62),(3.62,13.77)):
        wire('Ink',(s*5.31,y,6.555),(s*5.31,yy,6.555),.55)
    pipe('Iron',(s*5.31,-5.26,2.56),(s*5.31,-5.26,6.711),.089)
wire('Ink',(-5.3,13.75,6.59),(-11.12,24,5.72),.56)
wire('Ink',(5.3,13.75,6.59),(12.47,22,6.19),.77)
wire('Ink',(-5.31,-5.26,6.55),(5.31,-5.26,6.55),.55)
group('Services')
for y in (18,29,39):
    for x in ((-25.78,) if west and y==39 else (-25.78,24.73)):
        box('Oxide',x,y,3.46,.31,.245,6.93)
        solid(x,y,1.6,.33,.31,3.2,kind='post')
        box('Iron',x,y,6.73,2.35,.184,.25)
for x in (-25.78,24.73):
    for j,k in enumerate(('Oxide','Steel','Rust')):
        xx=x-.7+.68*j
        pipe(k,(xx,17.74,7.09),(xx,45.31,7.09),.248,14)
        pipe(k,(xx,17.74,7.09),(xx,17.74,1.81),.248,14)
        for y in range(18,45,3):
            pipe('Iron',(xx,y,7.09),(xx,y+.075,7.09),.279,12)
for i in range(3):
    py=34.42+i*.72
    pipe(('Oxide','Steel','Rust')[i],(-25.78,py,7.09),(24.73,py,7.09),.19)
    for xx in range(-24,25,3):
        pipe('Iron',(xx,py,7.09),(xx+.092,py,7.09),.243,14)
for x in (-21,-14,-6.734,5.65,14,21):
    box('Iron',x,35,6.033,.206,.206,1.847)
    box('Slate',x,35,6.774,.231,2.435,.205)
    beam('Iron',(x,35,5.62),(x,34.1,6.77),.111)
    beam('Iron',(x,35,5.62),(x,35.9,6.77),.111)
wire('Ink',(-7.3,24,6.4),(12.49,22,6.85),.62)
for x,y,H in ((-7.3,24,6.6),(-11.12,24,6),(12.49,22,7.17)):
    pipe('Iron',(x,y,5.235),(x,y,H),.055,9)
# Loading bays. Keep the central lane, both doors and the worker's route free.
group('Fleet')
for model,x,y,scale,yaw,depth in (('Truck',9.62,18.48,1.77,-41,2.95),
                                  ('Van',-15.67,19.65,1.62,69,2.75)):
    prop(model,x,y,.002,scale,yaw)
    solid(x,y,scale*.65,scale*1.28,scale*depth,scale*1.3,angle=yaw,kind=model.lower())
for x,y in ((-9.16,22.94),(-10.65,22.76),(-18.1,14.98),(12.47,20.78),(20.19,20.4)):
    pallet(x,y)
drum_stack(-21.39,23.76)
drum_stack(20.27,18.67)

def container(x,y,key,serial):
    group('Freight_'+serial)
    box(key,x,y,1.34,6.04,2.411,2.55)
    for sign in (-1,1):
        for i in range(24):
            box(key,x-2.83+i*.246,y+sign*1.213,1.31,.135,.119,2.349)
        for z in (.12,2.559):
            box('Iron',x,y+sign*1.219,z,6.117,.167,.153)
            box('Iron',x+sign*3.036,y,z,.139,2.47,.178)
        for sign2 in (-1,1):
            box('Iron',x+sign*3.024,y+sign2*1.201,1.322,.163,.161,2.64)
        xx=x+sign*3.061
        for d in (-.579,.579):
            box('Slate',xx,y+d,1.322,.078,1.155,2.383)
            box(key,xx+sign*.035,y+d,1.338,.093,1.096,2.304)
            for k in (-1,1):
                yy=y+d+k*.325
                pipe('LightSteel',(xx+sign*.098,yy,.149),(xx+sign*.098,yy,2.537),.032,8)
                for z in (.414,1.88):box('Steel',xx+sign*.095,yy,z,.116,.143,.078)
                box('Iron',xx+sign*.119,yy-.098,1.014,.085,.395,.072)
    box(key,x,y,2.625,6,2.4,.046)
    for i in range(14): box(key,x-2.81+i*.431,y,2.661,.19,2.289,.056)
    box('Cream',x+1.618,y-1.305,2.061,2.38,.043,.402)
    label('СДВГ   '+serial,'Ink',x+1.619,y-1.337,2.064,2.089,.247)
    box('Stripe',x-2.431,y-1.31,.408,.496,.047,.445)
    solid(x,y,1.331,6.295,2.547,2.662,kind='container')
container(-10.1,12.92,'Green','0348')
container(18.9,11.02,'Rust','0179')
container(18.9,7.88,'Blue','0411')
group('Shipping')
for x,y in ((-16.2,12.9),(-14.65,12.9),(14.6,10.32),(14.6,8.85)):
    pallet(x,y)
for x,y in ((-5.67,16.0),(5.67,16.0),(-5.677,12.28),(5.677,12.28)):
    box('Ink',x,y,.04,.497,.49,.088)
    pipe('Red',(x,y,.06),(x,y,.81),.193,10,.041)
    for z in (.286,.544):
        r=.194-(z-.06)*.202
        pipe('Cream',(x,y,z),(x,y,z+.118),r+.004,10,r-.018)
# Scanned grass cards share one alpha-tested atlas. Bake small patches as a few static meshes.
def verges():
    asset='grass_bermuda_01'
    finish('Bermuda','d6d4a9',asset)
    finish('NewGrowth','c4e3ba',asset)
    bpy.ops.import_scene.gltf(filepath=str(SOURCE/asset/(asset+'.gltf')))
    plants=[]
    for o in list(bpy.context.scene.objects):
        if o.type!='MESH': continue
        if '_medium_' in o.name or '_small_' in o.name or '_dead_' in o.name:
            mesh=o.data
            uv=mesh.uv_layers.active.data
            coords=[o.matrix_world.to_3x3()@v.co for v in mesh.vertices]
            plants.append([([coords[i] for i in p.vertices],[tuple(uv[i].uv) for i in p.loop_indices]) for p in mesh.polygons])
        bpy.data.objects.remove(o,do_unlink=True)
    assert len(plants)>10
    def patch(x,y,r,n,height,h=-.032):
        for i in range(n):
            angle=rng.random()*tau
            d=r*rng.random()**.59
            px,py=x+cos(angle)*d,y+sin(angle)*d
            if abs(px)<4.384 or (py>15.45 and h<0):continue
            base=Vector((px,py,h))
            s=rng.uniform(1.7,4.2)*height
            matrix=Matrix.Rotation(rng.random()*tau,3,'Z') @ Matrix.Diagonal((s*1.41,s*1.41,s))
            key='NewGrowth' if rng.random()<.54 else 'Bermuda'
            for points,uv in rng.choice(plants):
                face(key,[matrix@v+base for v in points],uv)
    for sign in (-1,1):
        for band in range(3):
            group(('East' if sign==1 else 'West')+'_Border_'+str(band))
            for j in range(29):
                y=-3.6+band*6.24+rng.random()*6.24
                patch((4.55+rng.random()**2*1.77)*sign,y,rng.uniform(.31,1),rng.randint(8,18),rng.uniform(.53,1.05))
        group('Roadside_'+str(sign))
        for j in range(65):
            patch(sign*rng.uniform(5.89,26.8),rng.uniform(-4.9,15.46),rng.uniform(.3,1.69),rng.randint(8,25),rng.uniform(.6,1.47))
        for i in range(20):
            patch(sign*rng.uniform(6,26),15.08,.38,16,.91)
        for i in range(20):
            patch(sign*26.6,rng.uniform(-4.9,14.6),.5,17,1.17)
    for x,y in ((-7,11),(7,9),(-11,5),(11,7),(8,-2),(-8,-2),(22,13),(-18,13)):
        group('TreeBed_'+str(x))
        patch(x,y,1.26,74,1.1)
    group('Wall_Edges')
    for x,y in ((-4.58,23.41),(-10,23.55),(-15.65,23.59),(-17.48,24.38),(-20.22,25.58),(9.57,21.5),(19.77,21.58),(21.64,21.55),(22.91,22.64),(23.1,25.64)):
        patch(x,y,.435,18,.75,.002)
verges()
# Distant massing, service area and pipe returns. The roofline stays visible from the back lot.
group('Heat_Exchange')
for x in (-25.78,24.73):
    box('Sage',x,17.425,1.376,2.438,1.139,2.791)
    box('Iron',x,17.425,2.766,2.537,1.223,.188)
    box('Footing',x,17.425,.175,2.54,1.285,.36)
    for i in range(6):
        box('Steel',x,16.844,1.994+i*.086,1.784,.054,.041)
    for dx in (-.87,.87):
        box('Slate',x+dx,16.799,1.35,.067,.077,1.898)
    box('Stripe',x,16.815,1.467,1.043,.114,.308)
    label('ТЕПЛО','Ink',x,16.748,1.468,.87,.151)
    solid(x,17.425,1.44,2.535,1.28,2.88,kind='pipe')
    for i,k in enumerate(('Oxide','Steel','Rust')):
        xx=x-.7+.68*i
        pipe(k,(xx,45.31,7.09),(xx,45.31,.45),.248,14)
for x,y,width,h in ((-21,55,26,8),(3,60,21,11),(25,56,19,6)):
    box('ShadowBrick',x,y,h/2,width,12,h)
    box('Iron',x,y,h+.12,width+.52,12.41,.295)
    for j in range(int(width/4)):
        cx=x-width*.5+2.6+j*3.82
        window(cx,y-6.03,h-1.47,3.54,1.35,0,False)
        box('Steel',cx,y+1,h+.65,1.37,2.74,1.15)
# Gate booth, scale stops, bollards and cargo to break up the paved edge.
group('Control_Booth')
box('Green',-7.805,.749,1.154,1.095,.127,2.283)
box('Steel',-7.802,.815,1.161,.94,.045,2.16)
box('Window',-7.802,.843,1.701,.742,.025,.738)
box('Ink',-7.44,.899,1.085,.137,.087,.039)
box('Footing',-7.811,1.108,.069,1.34,.647,.14)
solid(-7.811,1.108,.069,1.34,.647,.14,kind='stop')
box('Sill',-6.36,1.203,2.87,4.291,1.044,.089)
for x in (-8.325,-4.491):
    beam('Iron',(x,.791,2.438),(x,1.642,2.868),.056)
for i in range(4):
    x=4.18+i*.826
    pipe('Stripe',(x,-2.61,.011),(x,-2.61,.902),.084,10)
    pipe('Ink',(x,-2.61,.446),(x,-2.61,.681),.087,10)
    box('Steel',x,-2.61,.043,.245,.245,.087)
solid(5.419,-2.61,.46,2.685,.187,.92,kind='bollard')
for x,y in ((-18.01,17.59),(-11.1,17.69),(-6.43,17.67),(7.22,15.87),(13.28,16.22),(18.74,16.24)):
    box('Lime',x,y,.086,1.24,.217,.177)
    box('Ink',x-.39,y,.093,.173,.221,.183)
    box('Ink',x+.39,y,.093,.173,.221,.183)
    solid(x,y,.089,1.243,.22,.181,kind='stop')
# WORKSHOP_DETAILS
complete()
