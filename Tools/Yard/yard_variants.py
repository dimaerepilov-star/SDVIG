"""Additional art for Yard 17. Reuses the existing material library and all gameplay anchors."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent.resolve()))
from industrial import *
from import_models import export,save_for_preview

def initialize():
    begin()
    pieces.clear()
    materials.clear()
    surfaces.clear()
    meta['materials'].clear()
    lib=json.loads((ART/'Layout.json').read_text(encoding='utf-8-sig'))['materials']
    for item in lib:
        tile={'Sage':2.8,'Footing':3.1,'Paint':1.4}.get(item['key'],3)
        finish(item['key'],item['tint'],item['texture'],tile,item['rough'],item['metal'],item['glow'])

def build(name,pivots=None):
    for key,areas in pieces.items():
        ob=make_mesh(key,areas)
        if pivots and key in pivots:
            p=Vector(pivots[key])
            ob.data.transform(Matrix.Translation(-p))
            ob.location=p
    bpy.context.view_layer.update()
    save_for_preview(name)
    export(name)
    print(name,len(pieces),'meshes',sum(len(m.polygons) for m in bpy.data.meshes),'faces')

def bolts(x,y,z,r=.026):
    pipe('Steel',(x,y+.012,z),(x,y-.008,z),r*1.35,10)
    pipe('Ink',(x,y-.008,z),(x,y-.017,z),r,6)

def door():
    initialize()
    group('WorkshopFront')
    # The clear width and opening height match the steel leaves in Yard.fbx.
    for sign,x,w in ((-1,-3.04,1.03),(1,4.06,1.86)):
        box('Blue',x,30.655,2,w,.155,3.98)
        for i in range(round(w/.115)):
            xx=x-w*.5+.064+i*.115
            if xx>x+w*.5-.03:break
            box('Iron',xx,30.562,1.198,.027,.038,2.284)
            box('Iron',xx,30.562,3.657,.027,.038,.548)
        for z in (.094,1.165,2.357,3.334,3.937):
            box('Iron',x,30.529,z,w,.135,.091)
            box('Steel',x,30.457,z+.027,w,.017,.016)
        for side in (-1,1):
            box('Iron',x+side*(w/2-.039),30.529,1.992,.078,.147,3.972)
        windows=2 if w<1.3 else 3
        for i in range(windows):
            xx=x+((i+.5)/windows-.5)*(w-.158)
            box('Ink',xx,30.538,2.848,(w-.128)/windows-.01,.109,.899)
            box('Frost',xx,30.479,2.848,(w-.151)/windows-.064,.026,.81)
            box('Steel',xx,30.452,2.75,(w-.151)/windows-.041,.049,.043)
        y=30.39
        xx=x-sign*(w*.5-.192)
        box('Iron',xx,y+.059,1.27,.125,.095,.46)
        pipe('LightSteel',(xx,y,1.09),(xx,y,1.443),.021,10)
        for z in (1.09,1.443): pipe('Steel',(xx,y,z),(xx,y+.076,z),.024)
        for side in (-1,1):
            for z in (.14,1.17,2.36,3.33,3.94):bolts(x+side*(w/2-.043),30.448,z,.016)
    # Fluted header and riveted enamel lettering below a folded canopy.
    box('Iron',.5,30.465,5.067,10.48,.46,2.09)
    for i in range(66):
        x=-4.675+i*.159
        box('Blue',x,30.178,5.085,.129,.143,1.975)
    box('Iron',.5,30.252,6.122,10.69,.67,.125)
    box('LightSteel',.5,30.023,4.186,10.616,.377,.135)
    box('Ink',.5,30.047,4.073,10.586,.441,.122)
    box('Iron',.99,30.081,5.149,8.205,.208,1.456)
    box('Cream',.99,29.957,5.149,8.054,.063,1.301)
    box('Blue' if west else 'Oxide',-2.311,29.911,5.149,1.452,.054,1.318)
    label('17','Cream',-2.311,29.847,5.146,1.037,.928,depth=.023)
    label('СБОРОЧНЫЙ ЦЕХ','Ink',1.711,29.877,5.166,6.024,.638,depth=.021)
    for x in (-2.945,-1.685,-1.467,4.867):
        for z in (4.603,5.686):bolts(x,29.878,z,.024)
    for i in range(29):
        x=-4.61+i*.364
        beam('Slate',(x,30.536,6.17),(x,28.674,6.01),.364,.086)
        beam('Steel',(x-.182,30.536,6.209),(x-.182,28.674,6.049),.038,.056)
    box('Iron',.497,28.636,6.005,10.721,.124,.198)
    box('Rust',.497,28.569,6.051,10.735,.044,.055)
    for x in (-4.517,-2.362,-.13,2.36,4.39,5.492):
        beam('Iron',(x,30.251,6.031),(x,28.637,5.924),.092,.106)
        box('Iron',x,29.24,5.855,.744,.377,.092)
        box('Worklight',x,29.24,5.799,.687,.292,.031)
    for side,x in ((-1,-3.57),(1,3.57)):
        box('Iron',x,30.516,1.996,.409,.354,3.994)
        box('Stripe',x,30.294,1.69,.407,.083,3.221)
        for i in range(7):
            z=.163+.424*i
            beam('Ink',(x-.182,30.247,z+.16),(x+.182,30.247,z),.028,.168)
        for z in (.083,1.467,3.247):
            for s in (-1,1):bolts(x+s*.155,30.228,z,.019)
        box('Steel',x,30.276,3.642,.317,.194,.424)
        box('Ink',x,30.155,3.642,.249,.082,.323)
        pipe('Amber',(x,30.112,3.684),(x,30.048,3.684),.088)
        for y in (29.57,31.67):
            pipe('Stripe',(x,y,0),(x,y,1.01),.104)
            for z in (.2,.64):pipe('Ink',(x,y,z),(x,y,z+.18),.106)
            box('Iron',x,y,.055,.32,.32,.11)
    for x in (-4.564,5.57):
        box('Iron',x,30.299,5.048,.153,.416,1.989)
        beam('Iron',(x,30.151,4.48),(x,28.77,5.914),.097)
        for z in (4.19,4.844,5.66):bolts(x,30.078,z)
    box('Blue',6.73,30.672,3.009,2.393,.152,1.041)
    box('Cream',6.73,30.584,3.009,2.258,.032,.913)
    label('ВХОД','Ink',6.73,30.526,3.133,1.746,.377)
    box('Rust',6.73,30.531,2.751,1.769,.036,.065)
    build('GateWorks'+suffix)

def cargo():
    initialize()
    group('Chest')
    # Recessed body with a removable tray and four folded steel corner pieces.
    box('Ink',0,0,.017,.497,.394,.033)
    for s in (-1,1):
        box('Green',0,s*.188,.135,.492,.013,.222)
        box('Green',s*.239,0,.135,.015,.382,.222)
        box('Steel',0,s*.195,.234,.502,.015,.026)
        box('Steel',s*.246,0,.234,.013,.397,.026)
        box('Iron',s*.247,0,.144,.012,.162,.062)
        pipe('LightSteel',(s*.253,-.067,.142),(s*.253,.067,.142),.009,8)
        for k in (-1,1):
            box('Iron',s*.221,k*.197,.129,.043,.012,.221)
            box('Iron',s*.246,k*.170,.129,.012,.047,.221)
            for z in (.05,.193):bolts(s*.222,k*.199,z,.005)
    for x in (-.166,.166):
        box('Ink',x,-.203,.201,.049,.011,.079)
        box('LightSteel',x,-.213,.21,.03,.013,.068)
        box('Oxide',x,-.224,.205,.038,.008,.016)
    box('Cream',0,-.2,.142,.206,.014,.091)
    label('ЯЩИК 17','Ink',0,-.21,.142,.171,.037,depth=.001)
    for z in (.052,.077):
        box('Iron',0,-.198,z,.352,.014,.008)
    group('Cover')
    box('Green',0,0,.258,.5,.398,.033)
    box('Iron',0,0,.242,.504,.401,.008)
    box('Cream',0,-.014,.236,.342,.166,.003)
    # Inside face is visible when rotated up around the rear hinge.
    def stamp(text,x,y,w,h,key):
        vs=pieces['Cover'][key][0]
        start=len(vs)
        label(text,key,x,0,0,w,h,depth=.0004)
        vs[start:]=[(u,y-z,.233+v) for u,v,z in vs[start:]]
    stamp('ЦЕХ 17',-.077,-.055,.133,.039,'Ink')
    stamp('ЗАПАС',.09,-.055,.097,.025,'Rust')
    box('Rust',0,-.019,.233,.296,.006,.001)
    stamp('ЛАМПЫ   /   ПРОВОД   /   КРЕПЁЖ',0,.024,.294,.022,'Ink')
    for x in (-.19,-.165,.165,.19):
        box('Iron',x,0,.28,.009,.276,.014)
    for x in (-.146,.146):
        pipe('Steel',(x-.044,.193,.249),(x+.044,.193,.249),.013)
    box('Ink',0,0,.275,.208,.079,.009)
    for x in (-.081,.081):box('Steel',x,0,.297,.018,.036,.04)
    box('Stripe',0,0,.319,.19,.037,.021)
    for s in (-1,1):
        box('Stripe',s*.22,-.029,.275,.026,.303,.003)
    group('Tray')
    box('Slate',0,0,.146,.436,.342,.01)
    box('Steel',.021,0,.179,.006,.34,.06)
    box('Steel',.124,.016,.179,.2,.006,.06)
    # Same world contents for either outer shell. Transparent glass is represented by frosted enamel.
    for i,y in enumerate((-.081,.081),1):
        group('Bulb'+str(i))
        x=-.123
        for a,b,r,t in [(-.077,-.064,.009,.02),(-.064,-.037,.021,.022),(-.037,-.031,.024,.024)]:
            pipe('Steel',(x+a,y,.19),(x+b,y,.19),r,12,t)
        for j in range(4):
            q=x-.064+j*.006
            pipe('LightSteel',(q,y,.19),(q+.003,y,.19),.023)
        sections=[(-.031,.022),(-.016,.025),(.006,.036),(.031,.041),(.05,.037),(.065,.025),(.073,.008)]
        for (u,r),(v,t) in zip(sections,sections[1:]):
            pipe('Cream',(x+u,y,.19),(x+v,y,.19),r,14,t)
    group('WireCoil')
    for i in range(6):
        z=.161+i*.009
        for j in range(24):
            def at(k):return (.12+.057*cos(tau*k/24),-.08+.057*sin(tau*k/24),z)
            a,b=Vector(at(j)),Vector(at(j+1))
            pipe('Rust' if i%2 else 'Red',a-(b-a)*.08,b+(b-a)*.08,.0055,6,cap=False)
    for s in (-1,1):box('Ink',.12+s*.057,-.08,.188,.021,.021,.063)
    for i in range(4):
        group('Bolt'+str(i+1))
        x=.066+i*.038
        pipe('LightSteel',(x,.044,.164),(x,.136,.164),.0064,8)
        pipe('Steel',(x,.044,.164),(x,.058,.164),.0145,6)
        for j in range(6):
            y=.102+j*.005
            pipe('Iron',(x,y,.164),(x,y+.002,.164),.0075,8)
    build('ServiceCase',{'Cover':(0,.193,.249)})

if __name__ == '__main__':
    door()
    if not west: cargo()
