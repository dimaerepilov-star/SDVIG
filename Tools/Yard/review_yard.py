"""Render the production meshes for art review before opening Unity."""
import bpy, sys, json, os
from math import radians
from mathutils import Vector
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent.resolve()))
from industrial import ART, BUILD, SHOTS, SURF, linear
args=sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.open_mainfile(filepath=str(BUILD/'Yard.blend'))
sc=bpy.context.scene
sc.render.engine='CYCLES'
sc.cycles.samples=6
sc.cycles.max_bounces=4
sc.cycles.use_denoising=True
sc.render.resolution_x=1440
sc.render.resolution_y=810
sc.render.resolution_percentage=100
sc.view_settings.view_transform='AgX'
sc.view_settings.look='AgX - Medium High Contrast'
sc.view_settings.exposure=.08
world=sc.world=bpy.data.worlds.new("Sky")
world.use_nodes=True
nt=world.node_tree
env=nt.nodes.new('ShaderNodeTexEnvironment')
env.image=bpy.data.images.load(str(SURF/'Kloofendal.hdr'))
nt.links.new(env.outputs[0],nt.nodes['Background'].inputs[0])
nt.nodes['Background'].inputs[1].default_value=.87
bpy.ops.object.light_add(type='SUN')
sun=bpy.context.object
sun.rotation_euler=Vector((.79,.73,-1.035)).to_track_quat('-Z','Y').to_euler()
sun.data.energy=3.45
sun.data.angle=radians(2.4)
sun.data.color=(1,.846,.661)
layout=json.loads((ART/'Layout.json').read_text())
for p in layout['lamps']:
    bpy.ops.object.light_add(type='POINT',location=(p['x'],p['z'],p['y']))
    ob=bpy.context.object
    ob.data.color=linear(p['color'])[:3]
    ob.data.energy=p['power']*115
    ob.data.shadow_soft_size=.39

def append(name):
    with bpy.data.libraries.load(str(BUILD/(name+'.blend'))) as (src,dst):
        dst.objects=src.objects
    return dst.objects

for key in ('Crate','Drum','Tree'):
    original=next(o for o in append('TreeFinal' if key=='Tree' else key) if o.type=='MESH')
    for p in layout['props']:
        if p['model']!=key:continue
        ob=original.copy()
        bpy.context.collection.objects.link(ob)
        ob.location=(p['x'],p['z'],p['y'])
        ob.scale=(p['scale'],)*3
        ob.rotation_euler.z=radians(p['yaw'])
worker=append('Worker')
for ob in worker:bpy.context.collection.objects.link(ob)
rig=next(o for o in worker if o.type=='ARMATURE')
for t in rig.animation_data.nla_tracks:t.mute=t.name!='idle'
rig.parent.location=(1.29,6.45,.006)
rig.parent.rotation_mode='XYZ'
rig.parent.rotation_euler.z=radians(-12)
sc.frame_set(21)
bpy.ops.object.camera_add()
cam=sc.camera=bpy.context.object
cam.data.clip_start=.045
cam.data.clip_end=350
def snap(name,p,t,lens):
    cam.location=p
    cam.rotation_euler=(Vector(t)-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.lens=lens
    sc.render.filepath=str(SHOTS/(args[0]+'-'+name+'.png'))
    bpy.ops.render.render(write_still=True)

views={'arrival':((0,0,1.63),(0,22,3.12),25),
       'front':((-1,12,1.68),(.3,29,3.95),25),
       'entry':((.7,23.1,1.68),(-.37,33.5,2.77),21),
       'interior':((-2.3,39.6,1.63),(1.2,29.3,1.88),19),
       'overhead':((29,-21,23),(-.7,21,3.3),35),
       'portrait':((.12,2.44,1.4),(1.1,5.2,1.08),32)}
for name in args[1:]: snap(name,*views[name])
