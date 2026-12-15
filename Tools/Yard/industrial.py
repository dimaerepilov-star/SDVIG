"""Metre-scale modular architecture for the Yard 17 scene. Run using Blender 4.5."""
from pathlib import Path
from math import sin, cos, pi, tau, radians, atan2, sqrt
from mathutils import Vector, Matrix
from collections import defaultdict
import bpy
import json
import random
import sys

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / 'UnityYard/Assets/Sdvig/Art'
SURF = ART / 'Surfaces'
SOURCE = ROOT / '.local/yard-src'
BUILD = ROOT / '.local/yard-art'
SHOTS = ROOT / '.local/shots'
# 17005 has its depot on the other side of the road. Bake the handedness at
# export so imported colliders and signs never depend on negative Unity scales.
west = '--layout-17005' in sys.argv
suffix = '17005' if west else ''
rng = random.Random(17005 if west else 17002)
meta = dict(materials=[], props=[], collisions=[], lamps=[])
materials = {}
surfaces = {}
pieces = {}
font = None
current = None
axis = (Vector((1,0,0)),Vector((0,1,0)),Vector((0,0,1)))

def begin():
    global font
    bpy.ops.wm.read_factory_settings(use_empty=True)
    font=bpy.data.fonts.load(str(SOURCE / 'RussoOne-Regular.ttf'))
    bpy.context.scene.render.fps=30

def linear(h):
    return [((int(h[i:i+2],16)/255+.055)/1.055)**2.4 for i in (0,2,4)]+[1]

def finish(name, tint, texture='', tile=3, rough=.78, metal=0, glow=0):
    entry=dict(key=name, tint=tint, texture=texture, rough=rough, metal=metal, glow=glow)
    meta['materials'].append(entry)
    mat=bpy.data.materials.new(name)
    materials[name]=mat
    surfaces[name]=tile
    mat.use_nodes=True
    mat.diffuse_color=linear(tint)
    nt=mat.node_tree
    def connect(a,b): nt.links.new(a,b)
    bsdf=nt.nodes.get("Principled BSDF")
    bsdf.inputs['Roughness'].default_value=rough
    bsdf.inputs['Metallic'].default_value=metal
    bsdf.inputs['Base Color'].default_value=linear(tint)
    if glow:
        bsdf.inputs['Emission Color'].default_value=linear(tint)
        bsdf.inputs['Emission Strength'].default_value=glow
    if not texture: return
    base=nt.nodes.new('ShaderNodeTexImage')
    texpath=SURF/(texture+'.jpg')
    if not texpath.exists(): texpath=texpath.with_suffix('.png')
    base.image=bpy.data.images.load(str(texpath),check_existing=True)
    if texpath.suffix=='.png': connect(base.outputs['Alpha'],bsdf.inputs['Alpha'])
    mix=nt.nodes.new('ShaderNodeMixRGB')
    mix.blend_type='MULTIPLY'
    mix.inputs[0].default_value=1
    mix.inputs[2].default_value=linear(tint)
    connect(base.outputs[0],mix.inputs[1])
    connect(mix.outputs[0],bsdf.inputs['Base Color'])
    normal=nt.nodes.new('ShaderNodeTexImage')
    normal.image=bpy.data.images.load(str(SURF/(texture+'_n.jpg')),check_existing=True)
    normal.image.colorspace_settings.name='Non-Color'
    n=nt.nodes.new('ShaderNodeNormalMap')
    n.inputs['Strength'].default_value=.65
    connect(normal.outputs[0],n.inputs[1])
    connect(n.outputs[0],bsdf.inputs['Normal'])

def group(name):
    global current
    current=pieces.setdefault(name,defaultdict(lambda:[[],[],[]]))

def face(key,pts,uv=None):
    if west:
        pts=[(-p[0],p[1],p[2]) for p in reversed(pts)]
        if uv is not None: uv=list(reversed(uv))
    verts,faces,tex=current[key]
    faces.append(tuple(range(len(verts),len(verts)+len(pts))))
    verts.extend(pts)
    if uv is None:
        p0,p1,p2=(Vector(p) for p in pts[:3])
        n=(p1-p0).cross(p2-p1)
        if abs(n.z)>max(abs(n.x),abs(n.y)): u,v=0,1
        else: u,v=(1,2) if abs(n.x)>abs(n.y) else (0,2)
        q=surfaces[key]
        uv=[(p[u]/q,p[v]/q) for p in pts]
    tex.extend(uv)

def make_mesh(name, areas):
    vs,fs,uv,ids=[],[],[],[]
    for i,(key,(vs0,fs0,uv0)) in enumerate(areas.items()):
        offset=len(vs)
        vs.extend(vs0)
        fs.extend(tuple(j+offset for j in f) for f in fs0)
        uv.extend(uv0)
        ids.extend([i]*len(fs0))
    m=bpy.data.meshes.new(name)
    m.from_pydata(vs,[],fs)
    for k in areas: m.materials.append(materials[k])
    m.polygons.foreach_set('material_index',ids)
    layer=m.uv_layers.new(name='SurfaceUV')
    layer.data.foreach_set('uv',[x for t in uv for x in t])
    m.update()
    ob=bpy.data.objects.new(name,m)
    bpy.context.collection.objects.link(ob)
    return ob

def box(key,x,y,z,w,d,h,yaw=0):
    a=cos(yaw)*w*.5
    b=sin(yaw)*w*.5
    c=-sin(yaw)*d*.5
    e=cos(yaw)*d*.5
    v=[(x+i*a+j*c,y+i*b+j*e,z+k*h*.5) for k in (-1,1) for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]]
    for inds in [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]:
        face(key,[v[i] for i in inds])

def beam(key,a,b,w,h=None):
    a,b=Vector(a),Vector(b)
    f=(b-a).normalized()
    n=f.cross(axis[2] if abs(f.z)<.999 else axis[1]).normalized()
    u=f.cross(n).normalized()
    n*=w/2
    u*=(h or w)/2
    v=[p+n*i+u*j for p in (a,b) for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]]
    for inds in [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]:
        face(key,[v[i] for i in inds])

def pipe(key,a,b,r,N=12,endradius=None,cap=True):
    a,b=Vector(a),Vector(b)
    f=(b-a).normalized()
    n=f.cross(axis[2] if abs(f.z)<.97 else axis[1]).normalized()
    u=f.cross(n)
    circles=[n*cos(tau*i/N)+u*sin(tau*i/N) for i in range(N)]
    v=[a+t*r for t in circles]
    w=[b+t*(endradius or r) for t in circles]
    for i in range(N):
        j=(i+1)%N
        face(key,(v[i],v[j],w[j],w[i]))
    if cap:
        face(key,list(reversed(v)))
        face(key,w)

def wire(key,a,b,drop=.45,r=.016):
    prev=Vector(a)
    for k in range(1,13):
        t=k/12
        pos=Vector(a).lerp(b,t)-Vector((0,0,drop*4*t*(1-t)))
        pipe(key,prev,pos,r,5,cap=False)
        prev=pos

def label(text,key,x,y,z,width,height,angle=0,depth=.009):
    # Text outlines stay sharp at any resolution. Local +X follows the sign baseline.
    c=bpy.data.curves.new('Lettering','FONT')
    c.body=text
    c.font=font
    c.align_x='CENTER'
    c.align_y='CENTER'
    c.size=1
    c.resolution_u=4
    c.fill_mode='BOTH'
    c.extrude=depth
    ob=bpy.data.objects.new('Lettering',c)
    bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.update()
    mesh=ob.to_mesh()
    lo=Vector((min(v.co.x for v in mesh.vertices),min(v.co.y for v in mesh.vertices)))
    hi=Vector((max(v.co.x for v in mesh.vertices),max(v.co.y for v in mesh.vertices)))
    mid=(hi+lo)/2
    span=hi-lo
    def point(q):
        dx=(q.x-mid.x)*width/span.x*(-1 if west else 1)
        return (x+dx*cos(angle)+q.z*sin(angle),y+dx*sin(angle)-q.z*cos(angle),z+(q.y-mid.y)*height/span.y)
    pts=[point(v.co) for v in mesh.vertices]
    for poly in mesh.polygons:
        polygon=[pts[i] for i in poly.vertices]
        face(key,polygon[::-1] if west else polygon)
    ob.to_mesh_clear()
    bpy.data.objects.remove(ob,do_unlink=True)
    bpy.data.curves.remove(c)

def solid(x,y,z,w,d,h,tilt=0,angle=0,kind='wall'):
    meta['collisions'].append(dict(x=x,y=z,z=y,width=w,depth=d,height=h,tilt=tilt,yaw=angle,kind=kind))

def lamp(x,y,z,reach=7,power=3,color='ffe5bd'):
    meta['lamps'].append(dict(x=x,y=z,z=y,reach=reach,power=power,color=color))

def prop(model,x,y,z=0,scale=1,yaw=0):
    meta['props'].append(dict(model=model,x=x,y=z,z=y,scale=scale,yaw=yaw))

def complete():
    if west:
        for rec in meta['props']+meta['collisions']+meta['lamps']:
            rec['x']=-rec['x']
            if 'yaw' in rec: rec['yaw']=-rec['yaw']
    (ART/f'Layout{suffix}.json').write_text(json.dumps(meta,indent=2),encoding='utf-8')
    if '--layout-only' in sys.argv: return
    for name,p in pieces.items():
        if p: make_mesh(name,p)
    bpy.context.view_layer.update()
    path=ART/'Models'/f'Yard{suffix}.fbx'
    bpy.ops.export_scene.fbx(filepath=str(path), object_types={'MESH'},
        axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',
        bake_space_transform=True, bake_anim=False, path_mode='STRIP')
    print('Exported',len(pieces),'modules,',len(meta['props']),'props',len(meta['collisions']),'colliders.',flush=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(BUILD/f'Yard{suffix}.blend'),compress=True)
