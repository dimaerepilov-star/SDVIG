"""Optional shells for both of the existing PolyMolly workers. Blender 4.5."""
import sys
from pathlib import Path
import bpy

sys.path.insert(0, str(Path(__file__).parent.resolve()))
from kit_skin import Tailoring, torso, OUT, WORK

def cover(name, sloped):
    piece=Tailoring()
    piece.shell([(1.686,.147,.154,.144),(1.712,.191,.176,.174),
                 (1.749,.206,.214,.2),(1.801,.196,.204,.185),
                 (1.854,.168,.176,.158),(1.891,.113,.127,.109),
                 (1.905,.048,.051,.043)],0)
    piece.shell([(1.712,.187,.19,.167),(1.724,.207,.23,.191),
                 (1.753,.208,.241,.194),(1.761,.202,.205,.187)],1)
    piece.panel((0,-.199,1.735),(.261,.143,.036),0,.012,(4,0,0))
    piece.panel((0,-.253,1.727),(.23,.036,.02),1,.005,(5,0,0))
    piece.panel((0,-.21,1.762),(.093,.018,.059),1,.008,(-12,0,0))
    piece.panel((0,-.221,1.766),(.072,.009,.032),2,.006,(-12,0,0))
    for s in (-1,1):
        piece.panel((s*.18,-.114,1.752),(.046,.125,.056),1,.009,(0,-5*s,27*s))
        piece.panel((s*.205,-.041,1.752),(.026,.097,.059),0,.008,(0,-6*s,0))
        piece.panel((s*.21,.026,1.717),(.025,.062,.11),1,.007)
        piece.panel((s*.224,.026,1.739),(.011,.025,.022),3,.003)
        if sloped:
            piece.panel((s*.135,.103,1.774),(.042,.178,.036),2,.01,(3,-2*s,41*s))
            piece.panel((s*.101,-.099,1.859),(.027,.075,.014),1,.005,(31,-25*s,18*s))
        else:
            piece.panel((s*.139,.114,1.687),(.12,.14,.157),0,.025,(-8,-7*s,32*s))
            piece.panel((s*.126,.172,1.697),(.063,.037,.073),1,.009,(-5,0,-33*s))
    piece.panel((0,.168,1.72),(.231,.055,.121 if sloped else .19),0,.019)
    piece.panel((0,.202,1.731),(.127,.017,.052),1,.006)
    piece.panel((0,.212,1.733),(.081,.007,.019),5,.003)
    piece.save(name,lambda *p:{'Head':1})

cover("Cap",True)
cover("Guard",False)

yoke=Tailoring()
for s in (-1,1):
    yoke.panel((s*.193,-.047,1.354),(.139,.235,.106),0,.026,(0,20*s,0))
    yoke.panel((s*.201,-.079,1.388),(.122,.175,.052),2,.015,(-12,20*s,0))
    yoke.panel((s*.18,-.171,1.329),(.09,.036,.073),1,.01,(-19,22*s,12*s))
    yoke.panel((s*.184,-.189,1.334),(.059,.014,.037),3,.006,(-23,22*s,12*s))
yoke.panel((0,-.175,1.012),(.366,.116,.138),0,.02)
yoke.panel((0,-.237,1.006),(.279,.022,.068),1,.01)
yoke.panel((0,-.251,1.009),(.147,.012,.024),2,.005)
yoke.save('Yoke',torso)

guard=Tailoring()
for s in (-1,1):
    guard.panel((s*.14,-.002,1.432),(.059,.227,.129),1,.021,(-8,6*s,0))
    guard.panel((s*.145,-.026,1.417),(.069,.212,.106),0,.017,(-8,6*s,0))
    guard.panel((s*.224,-.052,1.158),(.074,.239,.253),1,.019,(0,3*s,12*s))
    guard.panel((s*.245,-.097,1.144),(.063,.156,.197),0,.012,(0,3*s,15*s))
    for z in (1.08,1.15,1.208):
        guard.panel((s*.257,-.113,z),(.061,.157,.038),2,.006,(0,0,16*s))
guard.panel((0,.127,1.424),(.263,.063,.133),0,.021)
guard.panel((0,-.163,1.354),(.186,.062,.088),1,.015,(-27,0,0))
guard.panel((0,-.189,1.358),(.122,.021,.053),2,.008,(-27,0,0))
guard.save('Collar',torso)

# Matching additions to the existing Quaternius pack. Bind to the same bone as
# its canvas so they stay aligned during crouch, turns and prone movement.
for large in (False,True):
    extra=Tailoring()
    color=0 if large else 2
    for s in (-1,1):
        x=s*(.191 if large else .174)
        extra.panel((x,.247,1.072),(.11 if large else .079,.165,.254 if large else .193),color,.022)
        extra.panel((x,.246,1.178 if large else 1.149),(.119 if large else .088,.173,.055),1,.012)
        extra.panel((x,.337,1.136),(.041,.021,.083),1,.005)
        extra.panel((x,.35,1.143),(.036,.012,.029),7,.004)
    extra.panel((0,.362,1.072),(.292,.096,.182 if large else .132),color,.022)
    extra.panel((0,.41,1.1),(.239,.014,.015),1,.002)
    extra.panel((.088,.42,1.085),(.018,.008,.037),3,.003)
    if large:
        extra.panel((0,.263,1.392),(.519,.18,.16),0,.056)
        for s in (-1,1):
            extra.panel((s*.137,.264,1.392),(.043,.189,.169),1,.011)
            extra.panel((s*.137,.364,1.389),(.045,.018,.026),3,.003)
            extra.panel((s*.258,.264,1.392),(.013,.105,.095),2,.006)
        for k in range(3):
            extra.panel((k*.04-.04,.414,1.042),(.025,.009,.024),7,.003)
    extra.save('Trek' if large else 'Hike',lambda *pos:{'Spine1':1})

output=OUT.parent/'Resources'
output.mkdir(exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=str(WORK/'Outerwear.blend'), compress=True)
bpy.ops.export_scene.fbx(filepath=str(output/'Outerwear.fbx'),object_types={'ARMATURE','MESH'},
    use_mesh_modifiers=True,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
    axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=False,path_mode='STRIP')
