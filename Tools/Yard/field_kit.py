"""Fitted accessories for the existing PolyMolly armature. Run after import_models.py worker."""
import math
import sys
from pathlib import Path
import bpy

sys.path.insert(0, str(Path(__file__).parent.resolve()))
from kit_skin import Tailoring, torso, OUT, WORK

apron = Tailoring()
apron.shell([(.985,.196,.182,.142),(1.01,.233,.204,.178),(1.098,.231,.199,.174),
             (1.201,.234,.195,.175),(1.267,.216,.18,.166),(1.305,.18,.156,.148),
             (1.326,.16,.124,.12)],0)
apron.shell([(.993,.221,.195,.169),(1.005,.24,.212,.185),
             (1.043,.24,.212,.185),(1.055,.228,.199,.17)],1)
apron.panel((0,-.181,1.168),(.271,.059,.245),1,.028)
apron.panel((0,-.195,1.168),(.244,.045,.223),0,.021)
for sign in (-1,1):
    apron.panel((sign*.144,-.152,1.292),(.066,.04,.198),1,.013,(-21,0,0))
    apron.panel((sign*.144,-.184,1.262),(.075,.016,.04),2,.005,(-21,0,0))
    apron.panel((sign*.145,-.005,1.387),(.069,.241,.058),0,.02)
    apron.panel((sign*.145,.133,1.312),(.067,.041,.164),1,.009,(16,0,0))
    apron.panel((sign*.179,-.142,1.087),(.08,.042,.136),2,.011,(0,0,39*sign))
    for z in (1.085,1.122,1.159):
        apron.panel((sign*.064,-.216,z),(.11,.013,.021),2,.002)
    apron.panel((sign*.065,-.216,1.245),(.093,.013,.015),5,.002)
    apron.panel((sign*.073,.17,1.198),(.111,.017,.032),5)
apron.panel((0,-.221,1.204),(.178,.012,.032),1)
apron.panel((0,-.215,1.023),(.081,.023,.043),3)
apron.panel((0,-.231,1.023),(.046,.012,.025),1)
for i in (-1,0,1):
    apron.panel((i*.028,-.229,1.205),(.012,.006,.023),7,.001,(0,27,0))
apron.save('Overvest',torso)

pouch = Tailoring()
pouch.shell([(.903,.225,.183,.161),(.915,.242,.2,.175),(.95,.242,.2,.175),(.969,.218,.183,.159)],1)
# Move the case round the hip, keeping the leg joint and the main pack clear.
def pocket(x, y, z, w, d, h, mat, r=.006):
    c,s=math.cos(.68),math.sin(.68)
    pouch.panel((-.172+c*x+s*y,-.156-s*x+c*y,z),(w,d,h),mat,r,(0,0,-39))
pocket(0,0,.894,.178,.092,.164,1,.018)
pocket(0,-.017,.89,.173,.092,.138,4,.012)
pocket(0,-.028,.95,.181,.093,.047,0,.012)
pocket(0,-.071,.937,.17,.012,.016,1)
pocket(0,-.065,.891,.133,.018,.031,5)
for x in (-.056,.056):
    pocket(x,-.076,.902,.026,.013,.114,1)
    pocket(x,-.084,.919,.033,.009,.02,3)
pouch.save('DryCase',lambda *p:{'Hips':1})

eyes = Tailoring()
for sign in (-1,1):
    def side(x,y,z,w,d,h,mat,r=.003,angle=0):
        eyes.panel((x*sign,y,z),(w,d,h),mat,r,(0,0,angle*sign))
    side(.071,-.152,1.624,.133,.028,.076,1,.012,8)
    side(.071,-.163,1.624,.113,.019,.055,6,.008,8)
    side(.065,-.173,1.641,.076,.004,.005,5,.001,8)
    side(.14,-.077,1.642,.017,.141,.017,1,.003,-6)
    side(.171,-.004,1.61,.038,.117,.138,1,.014)
    side(.192,-.004,1.61,.034,.099,.12,4,.015)
    side(.209,-.004,1.61,.013,.062,.073,1,.006)
    side(.18,-.002,1.687,.02,.038,.109,1,.005)
    side(.218,-.004,1.61,.009,.041,.013,7,.003)
eyes.panel((0,-.156,1.639),(.047,.022,.021),1)
eyes.save('Visor',lambda *p:{'Head':1})
bpy.ops.wm.save_as_mainfile(filepath=str(WORK / 'FieldKit.blend'), compress=True)
bpy.ops.export_scene.fbx(filepath=str(OUT / 'FieldKit.fbx'), object_types={'ARMATURE','MESH'},
    use_mesh_modifiers=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
    axis_forward='-Z', axis_up='Y', add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
