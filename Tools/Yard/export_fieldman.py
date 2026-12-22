"""Blender 4.5: run on 17-Final/SDVIG_Fieldman_07.blend, without saving changes."""
import bpy as b
from pathlib import Path
import struct
from collections import defaultdict
import numpy as np

out = Path(__file__).resolve().parents[2] / "artifacts/Lab201/Fieldman"
out.mkdir(parents=True, exist_ok=True)
s = b.context.scene
s.frame_set(1)
switch = b.data.objects["PMX • ON"]
switch["PMX"] = False
switch.update_tag()
b.context.view_layer.update()
dg = b.context.evaluated_depsgraph_get()
bones = [("Root", 0, (0,0,0))]
indices = {}
for side, name in [('R','Right'),('L','Left')]:
    rig = b.data.objects["Pose."+side]
    parent = 0
    for part, label in [('UpperArm','Arm'),('Forearm','ForeArm'),('Hand','Hand')]:
        key = part+'.'+side
        p = rig.matrix_world @ rig.pose.bones[key].head
        indices[key] = len(bones)
        bones.append((name+label, parent, (-p.x, p.z, -p.y)))
        parent = indices[key]
    indices['Twist.'+side] = indices['Forearm.'+side]
    for finger in ('Thumb','Index','Middle','Ring','Little'):
        parent=indices['Hand.'+side]
        for j in ('1','2','3'):
            key = finger+j+'.'+side
            p = rig.matrix_world @ rig.pose.bones[key].head
            indices[key]=len(bones)
            bones.append((name+finger+j,parent,(-p.x,p.z,-p.y)))
            parent=indices[key]

materials = {}
def material(m):
    if m.name in materials: return materials[m.name][0]
    nodes=m.node_tree.nodes
    bs=next(n for n in nodes if n.type=='BSDF_PRINCIPLED')
    color=bs.inputs['Base Color']
    rgb=tuple(color.default_value[:3])
    tile=1
    tex=''
    if color.is_linked:
        src=color.links[0].from_node
        img=next((x.image for x in nodes if x.type=='TEX_IMAGE' and x.image.colorspace_settings.name=='sRGB'),None)
        if img:
            tex=img.name
            if src.type=='VECT_MATH':
                tile=next(n.inputs['Scale'].default_value for n in nodes if n.type=='VECT_MATH' and not n.inputs['Scale'].is_linked)
                mean=next(n.inputs[2].default_value for n in nodes if n.type=='MAP_RANGE')/2
                rgb=tuple(x/mean for x in src.inputs[0].default_value)
            else: rgb=(1,1,1)
            path=out/tex
            if not path.exists():
                if img.packed_file: path.write_bytes(img.packed_file.data)
                else: img.save(filepath=str(path),save_copy=True)
    value=(len(materials),tex,tile,*rgb)
    materials[m.name]=value
    return value[0]

groups=defaultdict(list)
for obj in s.objects:
    if obj.type!='MESH' or obj.hide_render or obj.name.startswith('16'): continue
    part=obj.users_collection[0].name.split(' ')[-1]
    if obj.name.startswith('13'):part='Face'
    groups[part].append(obj)
# One welded mesh per layer, static materials and indexed corners.
def collect(obj):
    o=obj.evaluated_get(dg)
    m=o.data
    m.calc_loop_triangles()
    uv=m.uv_layers.active
    weights=[]
    for v in m.vertices:
        influence=defaultdict(float)
        for g in v.groups:
            influence[indices.get(o.vertex_groups[g.group].name,0)] += g.weight
        total=sum(influence.values())
        if total<.999: influence[0]+=1-total
        a=sorted(influence.items(),key=lambda x:-x[1])[:4]
        a.extend([(0,0)]*(4-len(a)))
        weights.append(([k for k,w in a],[w/sum(q for _,q in a) for k,w in a]))
    points=[o.matrix_world@v.co for v in m.vertices]
    tris=defaultdict(list)
    for t in m.loop_triangles:
        tris[material(m.materials[t.material_index])].extend(t.loops)
    return points,weights,tris,[(l.vertex_index,tuple(uv.data[l.index].uv) if uv else (0,0),tuple(m.corner_normals[l.index].vector)) for l in m.loops],o.matrix_world.to_3x3().inverted().transposed()
data={o:collect(o) for obs in groups.values() for o in obs}
s.frame_set(6)
b.context.view_layer.update()
def string(x):
    buf=x.encode()
    f.write(struct.pack('<i',len(buf))+buf)
with (out/'model.bin').open('wb') as f:
    def write(fmt,*args): f.write(struct.pack('<'+fmt,*args))
    write('ii',201,len(bones))
    for label,parent,p in bones:
        string(label);write('i3f',parent,*p)
    write('i',len(materials))
    for label,(_,tex,*values) in materials.items():
        string(label);string(tex);write('4f',*values)
    write('i',len(groups))
    from mathutils import Vector
    for part,obs in groups.items():
        verts=[];sub=defaultdict(list)
        for obj in obs:
            points,weights,tris,loops,normal=data[obj]
            o=obj.evaluated_get(dg)
            posed=[o.matrix_world@v.co for v in o.data.vertices]
            assert len(posed)==len(points),obj.name
            lookup={}
            for mat,order in tris.items():
                for index in order:
                    key=loops[index]
                    if key not in lookup:
                        i,uv,n=key
                        p=points[i];d=posed[i]-p
                        n=(normal@Vector(n)).normalized()
                        ids,ww=weights[i]
                        lookup[key]=len(verts)
                        verts.append(struct.pack('<11f4B4f',-p.x,p.z,-p.y,-n.x,n.z,-n.y,*uv,-d.x,d.z,-d.y,*ids,*ww))
                    sub[mat].append(lookup[key])
        string(part);write('i',len(verts));f.write(b''.join(verts));write('i',len(sub))
        for mat,order in sub.items():
            write('ii',mat,len(order))
            f.write(np.asarray(order,dtype='<i4').reshape(-1,3)[:,::-1].tobytes())
        print(part,len(verts),len(sub))
print(out)

