"""Convert downloaded art locally with Blender 4.5 in background mode. Run from repo root."""
from pathlib import Path
import sys
import bpy
import json
import struct
import math
import bmesh
import random
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0,str(Path(__file__).parent.resolve()))
SRC = ROOT / ".local/yard-src"
OUT = ROOT / "UnityYard/Assets/Sdvig/Art"
WORK = ROOT / ".local/yard-art"
WORK.mkdir(exist_ok=True, parents=True)
(OUT / 'Models').mkdir(exist_ok=True, parents=True)

def read(model):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.render.fps = 30
    bpy.ops.import_scene.gltf(filepath=str(model))
    for ob in list(s.objects):
        if ob.type=='MESH' and ob.name.startswith('Icosphere') and ob.parent is None:
            bpy.data.objects.remove(ob, do_unlink=True)
    return list(s.objects)

def export(name, anim=False):
    bpy.ops.export_scene.fbx(filepath=str(OUT / 'Models' / (name+'.fbx')),
        object_types={'MESH', 'ARMATURE'}, use_selection=False,
        use_mesh_modifiers=True, use_custom_props=False, apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=not anim,
        axis_forward='-Z', axis_up='Y', path_mode='STRIP', add_leaf_bones=False,
        bake_anim=anim, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)

def save_for_preview(name):
    bpy.ops.wm.save_as_mainfile(filepath=str(WORK / (name+'.blend')), compress=True)

def worker():
    from workwear import jacket, backpack, glove_detail, view_arms
    file=SRC/'worker.glb'
    obs=read(file)
    rig=next(o for o in obs if o.type=='ARMATURE')
    # Preserve the artist's rig, skin weights and keyframes. Keep one skinned mesh.
    bpy.ops.object.select_all(action='DESELECT')
    parts=[o for o in obs if o.type=='MESH' and o.parent==rig]
    for part in parts: part.select_set(True)
    bpy.context.view_layer.objects.active=parts[0]
    bpy.ops.object.join()
    part=bpy.context.object
    part.name='Workwear'
    assert len(part.vertex_groups) >= 19 and part.find_armature()==rig
    print('Skin:',len(part.vertex_groups),'groups',len(part.data.polygons),'faces',flush=True)
    rig.animation_data.action=None
    for t in rig.animation_data.nla_tracks:
        t.mute=True
    for act in list(bpy.data.actions):
        print('Clip:',act.name,tuple(act.frame_range),flush=True)
        if act.frame_range[1] < 2:
            bpy.data.actions.remove(act,do_unlink=True)
        else:
            act.use_fake_user=True
    extract_palette(file,'Workwear')
    coat=jacket(part,rig)
    glove_detail(part)
    bag=backpack(SRC/'backpack-quaternius.glb',rig)
    save_for_preview('Worker')
    export('Worker',True)
    view_arms(rig,part,coat,bag)
    save_for_preview('Hands')
    export('Hands',True)

def extract_palette(file,name):
    # Keep the artist's original palette at its original resolution.
    packed=file.read_bytes()
    end=20+struct.unpack_from('<I', packed, 12)[0]
    gltf=json.loads(packed[20:end])
    i=gltf['textures'][gltf['materials'][0]['pbrMetallicRoughness']['baseColorTexture']['index']]['source']
    v=gltf['bufferViews'][gltf['images'][i]['bufferView']]
    start=end+8+v.get('byteOffset',0)
    png=packed[start:start+v['byteLength']]
    assert png[:4]==b'\x89PNG'
    (OUT/'Surfaces'/(name+'.png')).write_bytes(png)

def foreman():
    """Fit the second artist mesh to the original bind pose. Keep its actual head, hair and clothes."""
    from workwear import select_faces
    file=SRC/'site-foreman-f.glb'
    extract_palette(file,'Foreman')
    bpy.ops.wm.open_mainfile(filepath=str(WORK/'Worker.blend'))
    rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
    worker=bpy.data.objects['Workwear']
    existing=set(bpy.data.objects)
    clips=set(bpy.data.actions)
    bpy.ops.import_scene.gltf(filepath=str(file))
    incoming=set(bpy.data.objects)-existing
    other=next(o for o in incoming if o.type=='ARMATURE')
    assert set(rig.data.bones.keys())==set(other.data.bones.keys())
    # Issue both workers the same gloves, sleeves, high-visibility vest palette and bag.
    arms=select_faces(worker,'Uniform',lambda slot,p: slot in (0,1,2,5,6,7,8,9) or (slot in (14,15) and abs(p.x)>.241))
    parts=[o for o in incoming if o.type=='MESH' and o.parent==other and
           not o.name.startswith(('upperArm','lowerArm','hand'))]
    bpy.ops.object.select_all(action='DESELECT')
    for obj in parts: obj.select_set(True)
    bpy.context.view_layer.objects.active=next(o for o in parts if o.name.startswith('hips'))
    bpy.ops.object.join()
    body=bpy.context.object
    assert (body.matrix_world.translation.length<.0001 and abs(body.matrix_world.to_scale().x-1)<.0001)
    body.parent=rig
    for modifier in body.modifiers:
        if modifier.type=='ARMATURE': modifier.object=rig
    assert body.find_armature()==rig
    cloth=body.data.materials[0]
    assert cloth!=worker.data.materials[0]
    cloth.name='ForemanCloth'
    # Keep whole cloth panels. Cutting the shirt across triangulated shoulders leaves a torn seam.
    bm=bmesh.new()
    bm.from_mesh(body.data)
    uv=bm.loops.layers.uv.active
    bmesh.ops.delete(bm,geom=[f for f in bm.faces if int(f.loops[0][uv].uv.x*32) in (0,1,4,5,6,7,8)],context='FACES')
    bm.to_mesh(body.data)
    bm.free()
    # Grade the torso to fit the common shoulder and hip anchors, preserve the face proportions.
    for v in body.data.vertices:
        x,y,z=v.co
        waist=max(0,min(1,(z-.76)/.19))
        head=max(0,min(1,(z-1.305)/.105))
        v.co=(x*((1.12+.066*waist)*(1-head)+1.053*head),
              y*((1.14+.073*waist)*(1-head)+1.06*head),z*1.79/1.69)
    arms.data.materials.append(cloth)
    palette=arms.data.uv_layers.active.data
    for f in arms.data.polygons:
        if int(32*palette[f.loop_indices[0]].uv.x) in (1,9):
            f.material_index=len(arms.data.materials)-1
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=body
    arms.select_set(True)
    body.select_set(True)
    bpy.ops.object.join()
    bpy.data.objects.remove(worker,do_unlink=True)
    body.name='Workwear'
    body.data.name='Foreman'
    for obj in list(bpy.data.objects):
        if obj not in existing and obj!=body: bpy.data.objects.remove(obj,do_unlink=True)
    for clip in list(bpy.data.actions):
        if clip not in clips:bpy.data.actions.remove(clip,do_unlink=True)
    assert all(v.groups for v in body.data.vertices)
    print('Foreman',len(body.data.polygons),'faces',len(body.vertex_groups),'groups',list(body.data.materials.keys()))
    save_for_preview('Foreman')
    export('Foreman',True)

def decimate(mesh,pct):
    bpy.context.view_layer.objects.active=mesh
    bpy.ops.object.select_all(action='DESELECT')
    mesh.select_set(True)
    m=mesh.modifiers.new('Distance','DECIMATE')
    m.ratio=pct
    m.use_collapse_triangulate=True
    bpy.ops.object.modifier_apply(modifier=m.name)
    print('optimized',mesh.name,len(mesh.data.polygons),flush=True)

def simplify_tree(mesh, far=False):
    """Keep connected branch geometry and thin out complete leaf islands at a distance."""
    data=bmesh.new()
    data.from_mesh(mesh.data)
    if mesh.data.polygons:
        rng=random.Random(17002)
        seen=set()
        remove=[]
        for face in data.faces:
            if face.material_index!=1 or face in seen:
                continue
            todo=[face]
            cluster=set()
            while todo:
                f=todo.pop()
                if f in seen: continue
                seen.add(f)
                cluster.update(f.verts)
                for v in f.verts:
                    todo.extend(n for n in v.link_faces if n not in seen and n.material_index==1)
            if len(cluster)<80:
                if rng.random()<(.825 if far else 0):
                    remove.extend(cluster)
                else:
                    center=sum((v.co for v in cluster),Vector())/len(cluster)
                    for v in cluster:
                        v.co=center+(v.co-center)*(2.1 if far else 2.55)
        bmesh.ops.delete(data,geom=remove,context='VERTS')
    bmesh.ops.delete(data,geom=[v for v in data.verts if not v.link_faces],context='VERTS')
    data.to_mesh(mesh.data)
    data.free()
    mesh.data.update()
    print('tree LOD',far,len(mesh.data.vertices),len(mesh.data.polygons),flush=True)

def export_tree(mesh):
    simplify_tree(mesh)
    save_for_preview('TreeFinal')
    export('Tree')
    simplify_tree(mesh,True)
    mesh.name='TreeFar'
    export('TreeFar')

def prop(name,exportname):
    obs=read(SRC/name/(name+'.gltf'))
    mesh=next(o for o in obs if o.type=='MESH')
    mesh.name=exportname
    print(name,len(mesh.data.polygons),'faces',tuple(mesh.dimensions),tuple(mesh.location),flush=True)
    if name=='tree_small_02':
        decimate(mesh,0.023)
        save_for_preview(exportname)
        export_tree(mesh)
    else:
        save_for_preview(exportname)
        export(exportname)
def verges():
    """Pack the separate CC0 grass channels into a single RGBA cutout texture for URP."""
    import numpy as np
    folder=SRC/'grass_bermuda_01'
    albedo=bpy.data.images.load(str(folder/'textures/grass_bermuda_01_diff_1k.jpg'))
    mask=bpy.data.images.load(str(folder/'grass_alpha.jpg'))
    mask.colorspace_settings.name='Non-Color'
    assert albedo.size[:]==mask.size[:]
    rgba=np.empty(len(albedo.pixels),dtype=np.float32)
    alpha=np.empty_like(rgba)
    albedo.pixels.foreach_get(rgba)
    mask.pixels.foreach_get(alpha)
    rgba[3::4]=alpha[::4]
    packed=bpy.data.images.new('Grass',width=albedo.size[0],height=albedo.size[1],alpha=True)
    packed.alpha_mode='STRAIGHT'
    packed.pixels.foreach_set(rgba)
    packed.filepath_raw=str(OUT/'Surfaces/grass_bermuda_01.png')
    packed.file_format='PNG'
    packed.save()
    assert Path(packed.filepath_raw).read_bytes()[25]==6, 'Atlas has no cutout channel'

def transport(name,model):
    obs=read(SRC/'car-kit'/(name+'.glb'))
    bpy.ops.object.select_all(action='DESELECT')
    parts=[o for o in obs if o.type=='MESH']
    assert len(parts)==5
    for part in parts: part.select_set(True)
    bpy.context.view_layer.objects.active=next(o for o in parts if o.name=='body')
    bpy.ops.object.join()
    truck=bpy.context.object
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    truck.name=model
    # Map the source's palette bands onto the same glass, metal and paint as the yard.
    mesh=truck.data
    slots={'colormap':0}
    def slot(key):
        if key not in slots:
            slots[key]=len(mesh.materials)
            mesh.materials.append(bpy.data.materials.get(key) or bpy.data.materials.new(key))
        return slots[key]
    for f in mesh.polygons:
        uv=mesh.uv_layers.active.data[f.loop_start].uv
        u,v=int(uv.x*8),int(uv.y*8)
        if u==0: key='Windscreen'
        elif u==1: key='colormap'
        elif u==2: key='Night' if v>=2 else 'Red'
        elif u==3 and v>=4: key='Blue'
        elif u==7: key='VanPaint'
        elif u==5: key='Steel'
        elif u==6: key='LightSteel'
        else: key='Iron'
        f.material_index=slot(key)
    save_for_preview(model)
    export(model)
if __name__=='__main__':
    args=sys.argv[sys.argv.index('--')+1:]
    if 'grass' in args: verges()
    if 'vehicles' in args:
        transport('truck','Truck')
        transport('van','Van')
    if 'worker' in args: worker()
    if 'foreman' in args: foreman()
    if 'props' in args:
        prop('plastic_crate_02','Crate')
        prop('barrel_03','Drum')
    if 'tree' in args: prop('tree_small_02','Tree')
    if 'branches' in args:
        # Keep the outline of woody branches instead of collapsing them along with leaves.
        bpy.ops.wm.open_mainfile(filepath=str(WORK/'Tree.blend'))
        base=bpy.data.objects['Tree']
        bm=bmesh.new()
        bm.from_mesh(base.data)
        bmesh.ops.delete(bm,geom=[f for f in bm.faces if f.material_index!=1],context='FACES')
        bm.to_mesh(base.data)
        bm.free()
        file=SRC/'tree_small_02/tree_small_02.gltf'
        doc=json.loads(file.read_text())
        doc['meshes'][0]['primitives']=[p for p in doc['meshes'][0]['primitives'] if p['material']!=1]
        filtered=file.with_name('branches.gltf')
        filtered.write_text(json.dumps(doc))
        before=set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=str(filtered))
        wood=next(o for o in bpy.data.objects if o not in before and o.type=='MESH')
        for s in wood.material_slots:
            s.material=bpy.data.materials[s.material.name.split('.')[0]]
        decimate(wood,.12)
        bpy.ops.object.select_all(action='DESELECT')
        for ob in (base,wood): ob.select_set(True)
        bpy.context.view_layer.objects.active=base
        bpy.ops.object.join()
        export_tree(base)
    if 'lod' in args:
        bpy.ops.wm.open_mainfile(filepath=str(WORK/'Tree.blend'))
        export_tree(bpy.data.objects['Tree'])
