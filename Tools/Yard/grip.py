"""Make a close-up reach from the worker's original skinned right sleeve and glove."""
from pathlib import Path
import sys
from math import pi, atan2, sin
import bmesh
import bpy
from mathutils import Quaternion, Vector

sys.path.insert(0,str(Path(__file__).parent.resolve()))
from import_models import WORK, export, save_for_preview

bpy.ops.wm.open_mainfile(filepath=str(WORK/'Hands.blend'))
rig=next(o for o in bpy.data.objects if o.type=='ARMATURE')
rig.animation_data_clear()
for action in list(bpy.data.actions):
    bpy.data.actions.remove(action,do_unlink=True)
for bone in rig.pose.bones:
    bone.matrix_basis.identity()
for name in ('Gloves','Sleeves'):
    mesh=bpy.data.objects[name].data
    bm=bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.co.x>0],context='VERTS')
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()

# Keep the grip side against the rim while the elbow and shoulder turn upwards.
# A socket on the original glove follows the skin through the baked clip.
def aim(x,y,pitch,twist):
    return (Quaternion((0,0,1),pi+atan2(y,x)) @ Quaternion((0,1,0),pitch)
            @ Quaternion((-1,0,0),twist))

palm=aim(.76,-.66,-.14,.24)
hand=rig.data.bones['mixamorig:RightHand']
tips=[v.co.copy() for v in bpy.data.objects['Gloves'].data.vertices if v.co.x<-.735]
tip=max(tips,key=lambda v: (palm @ (v-hand.head_local)).x)
bpy.context.view_layer.objects.active=rig
rig.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
socket=rig.data.edit_bones.new('CaseTouch')
socket.parent=rig.data.edit_bones['mixamorig:RightHand']
socket.head=tip
socket.tail=tip+Vector((0,0,.014))
socket.use_deform=False
bpy.ops.object.mode_set(mode='OBJECT')

act=bpy.data.actions.new('reach')
act.use_fake_user=True
rig.animation_data_create().action=act
previous={}
for frame in range(31):
    t=frame/30
    lift=sin(t*pi*.76)
    swing=sin(t*pi)
    upper=aim(.23+.41*swing,-.8,-.39+.5*lift,.17)
    fore=aim(.59-.12*swing,-.73,-.34+.58*t,.24+.12*lift)
    parent=Quaternion()
    for part,world in [('Arm',upper),('ForeArm',fore),('Hand',palm)]:
        b=rig.pose.bones['mixamorig:Right'+part]
        b.rotation_mode='QUATERNION'
        rest=b.bone.matrix_local.to_quaternion()
        local=rest.inverted() @ parent.inverted() @ world @ rest
        if part in previous and previous[part].dot(local)<0: local.negate()
        b.rotation_quaternion=local
        b.keyframe_insert(data_path='rotation_quaternion',frame=frame,group=b.name)
        parent=world
        previous[part]=local

# Measure the socket against the deformed glove in three poses before export.
for frame in (0,15,30):
    bpy.context.scene.frame_set(frame)
    graph=bpy.context.evaluated_depsgraph_get()
    glove=bpy.data.objects['Gloves'].evaluated_get(graph)
    point=rig.pose.bones['CaseTouch'].head
    error=min((glove.matrix_world @ v.co-point).length for v in glove.data.vertices)
    high=max((glove.matrix_world @ v.co).x-point.x for v in glove.data.vertices)
    print('Grip',frame,'contact error',round(error,6),'protrusion',round(high,6))
    assert error<.002 and high<.003
bpy.context.scene.frame_set(0)
save_for_preview('Grip')
export('Grip',True)
