"""Original equipment for the Yard 17 dispatch apron and three local sorting stations."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).parent.resolve()))
from industrial import box, beam, pipe, group, label, wire, pi
from yard_variants import initialize, build, bolts

def bolt_row(x,y,z,n,spacing):
    for i in range(n):
        bolts(x+i*spacing,y,z,.011)

def key(x,y,z,paint='Red',size=.035):
    pipe('Steel',(x,y,z),(x,y,z+.016),size*1.35,12)
    pipe('Ink',(x,y,z+.016),(x,y,z+.023),size*1.1,12)
    pipe(paint,(x,y,z+.022),(x,y,z+.048),size,12)

def controls(x,y,z):
    for i in range(3):
        key(x+i*.101,y,z,('Olive','Stripe','Cream')[i])
    key(x+.388,y,z,'Red',.068)

def cabinet(x,y,w):
    box('Iron',x,y,.097,w+.01,.689,.194)
    box('Green',x,y,.493,w,.715,.824)
    box('Ink',x,y-.358,.49,w-.055,.017,.716)
    box('Sage',x,y-.374,.49,w-.072,.025,.697)
    for i in range(5):
        box('Iron',x,y-.391,.21+i*.035,w-.20,.014,.017)
    box('Iron',x+w*.31,y-.414,.69,.031,.067,.153)
    for s in (-1,1):
        for h in (.28,.72):
            box('Steel',x-w*.44,y-.396,h,.048,.035,.086)

def dispatch():
    initialize()
    group('ControlCabinet')
    for s in (-1,1):
        cabinet(.39*s,.045,.737)
        box('Iron',.726*s,.312,1.52,.059,.069,1.625)
    box('Iron',0,0,.941,1.653,.912,.102)
    box('Steel',0,0,.989,1.629,.884,.038)
    box('Stripe',0,-.46,.927,1.64,.019,.049)
    # Thick industrial display, keyboard, dials, indicator lamps and a paper docket.
    box('Green',0,.153,1.415,1.565,.433,.825)
    box('Ink',-.168,-.075,1.425,1.063,.055,.676)
    box('Night',-.168,-.105,1.425,.984,.014,.599)
    for i in range(4):
        for j in range(4):
            box('Windscreen',-.539+i*.153,-.118,1.244+j*.12,.147,.008,.114)
    for i,j in enumerate((2,2,1,1)):
        x=-.539+i*.153
        z=1.244+j*.12
        box('Stripe',x,-.128,z,.154,.009,.038)
        if i==1:box('Stripe',x+.074,-.128,z-.06,.04,.011,.13)
    for i in range(3):
        z=1.581-i*.151
        box('Frost',.191,-.124,z,.144,.009,.019)
        box(('Amber','Cream','Olive')[i],.058,-.121,z,.055,.012,.062)
    box('Slate',.532,-.077,1.408,.342,.033,.663)
    for x in (.466,.601):
        for i in range(2):
            z=1.341+i*.178
            pipe('Ink',(x,-.086,z),(x,-.121,z),.061,16)
            pipe('LightSteel',(x,-.12,z),(x,-.189,z),.045,12)
            box('Night',x,-.193,z+.02,.011,.01,.036)
    for i in range(3):
        pipe(('Worklight','Amber','Red')[i],(.44+i*.093,-.09,1.664),(.44+i*.093,-.113,1.664),.019,10)
    label('КПП  17','Cream',.532,-.102,1.166,.239,.062,depth=.003)
    box('Ink',-.295,-.284,1.028,.77,.226,.041)
    for i in range(12):
        for j in range(3):
            box('Steel' if (i+j)%3 else 'Frost',-.626+.06*i,-.352+j*.063,1.056,.05,.051,.018)
    controls(.203,-.287,1.009)
    box('Cream',0,.301,2.073,1.663,.095,.406)
    box('Green',0,.241,2.073,1.599,.042,.349)
    label('ПУЛЬТ  КПП','Cream',0,.21,2.073,1.412,.191)
    box('Ink',0,.12,2.31,1.749,.516,.069)
    box('Worklight',0,-.032,2.265,1.398,.084,.031)
    bolt_row(-.703,-.468,.973,5,.352)
    for s in (-1,1):
        box('Stripe',s*.86,-.507,.014,.104,.982,.020)
    box('Stripe',0,-.945,.013,1.82,.11,.02)
    build('Dispatch17')

def tunnel(x):
    box('Green',x,0,1.521,.605,1.061,.124)
    box('Stripe',x,-.553,1.516,.62,.053,.085)
    for s in (-1,1):
        box('Green',x,.481*s,1.177,.607,.071,.604)
        box('Iron',x,.52*s,.973,.643,.052,.109)
        box('Steel',x,.527*s,1.197,.141,.029,.253)
        for i in range(4):
            box('Ink',x+.142,.522*s,1.19+i*.038,.129,.031,.015)
    for i in range(4):
        box('Iron',x-.183+i*.122,0,1.591,.041,.884,.022)
    box('Night',x+(.248 if x>0 else -.248),0,1.161,.049,.924,.625)

def conveyor():
    initialize()
    group('RollerBed')
    # Welded roller bed and adjustable feet.
    for s in (-1,1):
        for q in (-1,1):
            x=s*1.548
            y=q*.425
            pipe('Iron',(x,y,0),(x,y,.06),.122,12)
            pipe('Steel',(x,y,.06),(x,y,.19),.045,10)
            box('Stripe',x,y,.449,.145,.143,.616)
            box('Ink',x,y,.173,.166,.167,.041)
            beam('Steel',(x,y,.404),(x*.748,y,.726),.081)
        box('Iron',s*1.548,0,.273,.115,.898,.095)
        box('Green',0,s*.479,.787,3.8,.114,.221)
        box('Stripe',0,s*.538,.853,3.8,.026,.057)
        box('Steel',0,s*.445,.941,3.77,.066,.059)
        tunnel(s*1.575)
    box('Night',0,0,.665,3.688,.812,.082)
    for i in range(28):
        x=-1.795+i*.133
        pipe('LightSteel',(x,-.423,.848),(x,.423,.848),.0625,16)
        pipe('Iron',(x,-.56,.783),(x,-.54,.783),.028,9)
    for y in (-.384,.384):
        pipe('LightSteel',(-1.86,y,1.032),(1.86,y,1.032),.025,10)
        for x in (-1.132,-.456,.456,1.132):
            box('Steel',x,y,.955,.047,.045,.192)
    # Drive housing, conduit and guarded local controls.
    pipe('Iron',(.78,-.209,.465),(.78,-.626,.465),.178,16)
    for i in range(8):
        y=-.552+i*.034
        pipe('Green',(.78,y,.465),(.78,y+.017,.465),.197,16)
    pipe('Steel',(.78,-.627,.465),(.78,-.647,.465),.141,16)
    for i in range(5):box('Ink',.78,-.654,.397+i*.034,.179,.01,.013)
    wire('Ink',(-.81,-.456,.627),(.75,-.455,.439),.278,.022)
    box('Iron',-.732,-.45,.494,.755,.348,.608)
    box('Sage',-.734,-.634,.49,.695,.032,.554)
    box('Slate',-.731,-.659,.471,.56,.035,.367)
    for i,color in enumerate(('Olive','Stripe','Red')):
        x=-.909+.177*i
        pipe('Iron',(x,-.667,.53),(x,-.706,.53),.063,12)
        pipe(color,(x,-.702,.53),(x,-.748,.53),.048,12)
    label('ПУСК','Cream',-.911,-.688,.377,.142,.043,depth=.003)
    label('СТОП','Cream',-.55,-.688,.377,.139,.043,depth=.003)
    bolt_row(-1.032,-.658,.726,4,.2)
    for x in (-.749,.749):
        box('Iron',x,.452,1.294,.057,.058,.904)
    box('Iron',0,.419,1.573,1.79,.096,.406)
    box('Cream',0,.355,1.573,1.712,.05,.344)
    box('Stripe',-.595,.316,1.573,.488,.032,.345)
    label('ЛИНИЯ','Ink',.253,.316,1.570,1.04,.179)
    for i in range(1,4):
        group('Number0'+str(i))
        label('0'+str(i),'Ink',-.59,.29,1.576,.335,.207)
    group('BeaconPost')
    pipe('Iron',(-1.631,-.341,1.58),(-1.631,-.341,1.898),.034)
    for z in (1.893,2.123):
        pipe('Ink',(-1.631,-.341,z),(-1.631,-.341,z+.039),.103)
    group('Beacon')
    pipe('Amber',(-1.631,-.341,1.926),(-1.631,-.341,2.124),.091,16)
    group('RoadMark')
    for s in (-1,1):
        box('Paint',s*1.771,-1.161,.023,.09,.941,.012)
    for x in (-1.499,-1.14,1.14,1.499):
        box('Paint',x,-1.59,.023,.254,.081,.012)
    group('Package')
    box('Board',0,0,1.119,.606,.56,.415)
    box('Tape',0,0,1.33,.109,.563,.011)
    box('Tape',0,-.284,1.127,.11,.01,.415)
    box('Cream',.162,-.286,1.154,.17,.011,.112)
    for i in range(7):
        box('Ink',.109+i*.016,-.293,1.153,.005 if i%2 else .01,.005,.066)
    build('Line17')

dispatch()
conveyor()
