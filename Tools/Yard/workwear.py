"""Wearable parts on the existing Worker skin. Blender 4.5, centimetres are expressed in metres."""
import bpy
import bmesh
from math import cos, sin, tau
from mathutils import Vector, Quaternion

def material(name, color):
    m=bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.diffuse_color=tuple((int(color[i:i+2],16)/255)**2.2 for i in (0,2,4))+(1,)
    return m

def rigged(name, rig, vertices, faces, slots, palette, bones):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(vertices,[],faces)
    mesh.update()
    for mat in palette: mesh.materials.append(mat)
    for poly,idx in zip(mesh.polygons,slots): poly.material_index=idx
    obj=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(obj)
    obj.parent=rig
    for i,weights in enumerate(bones):
        for bone,weight in weights.items():
            group='mixamorig:'+bone
            assert group in rig.data.bones,group
            g=obj.vertex_groups.get(group) or obj.vertex_groups.new(name=group)
            g.add([i],weight,'REPLACE')
    obj.modifiers.new('Worker','ARMATURE').object=rig
    return obj

def backpack(source,rig):
    before=set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=str(source))
    created=set(bpy.data.objects)-before
    bag=next(o for o in created if o.type=='MESH')
    assert [m.name.split('.')[0] for m in bag.data.materials]==['DarkBrown','Brown','Gold']
    bm=bmesh.new()
    bm.from_mesh(bag.data)
    bm.transform(bag.matrix_world)
    bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.00004)
    # Replace the two short hanging loops with straps fitted to the actual shoulders.
    todo=set(bm.verts)
    loops=[]
    while todo:
        v=todo.pop()
        stack=[v]
        group=[v]
        while stack:
            here=stack.pop()
            for e in here.link_edges:
                n=e.other_vert(here)
                if n in todo:
                    todo.remove(n)
                    stack.append(n)
                    group.append(n)
        if max(v.co.y for v in group)>.38 and min(v.co.y for v in group)>0: loops.append(group)
    assert len(loops)==2
    bmesh.ops.delete(bm,geom=loops[0]+loops[1],context='VERTS')
    bm.verts.index_update()
    bm.verts.ensure_lookup_table()
    vertices=[(-v.co.x*.485,.238-v.co.y*.34,1.135+v.co.z*.537) for v in bm.verts]
    faces=[tuple(v.index for v in face.verts) for face in bm.faces]
    slots=[face.material_index for face in bm.faces]
    weights=[{'Spine1':1} for v in vertices]
    print('Backpack body',len(vertices),'vertices',len(faces),'faces')
    bm.free()
    for o in created: bpy.data.objects.remove(o,do_unlink=True)

    def vest(x,y,z):
        top=min(1,max(0,(z-1.11)/.17))
        return {'Spine1':1-top,'Spine2':top}
    def strap(points,width,thickness,mat):
        first=len(vertices)
        for i,p in enumerate(points):
            tangent=(Vector(points[min(i+1,len(points)-1)])-Vector(points[max(i-1,0)])).normalized()
            n=tangent.cross(Vector((1,0,0))).normalized()
            side=n.cross(tangent).normalized()
            for a,b in [(-1,-1),(1,-1),(1,1),(-1,1)]:
                q=Vector(p)+side*(a*width/2)+n*(b*thickness/2)
                vertices.append(tuple(q))
                weights.append(vest(*q))
            if i==0: continue
            base=first+4*(i-1)
            for k in range(4):
                end=(k+1)%4
                faces.append((base+k,base+end,base+end+4,base+k+4))
                slots.append(mat)
        faces.extend([(first+3,first+2,first+1,first),tuple(range(len(vertices)-4,len(vertices)))])
        slots.extend([mat,mat])

    for side in (-1,1):
        path=[(.124,.226,1.313),(.136,.146,1.355),(.143,.088,1.396),(.148,.017,1.407),
              (.151,-.068,1.397),(.151,-.124,1.369),(.144,-.164,1.29),
              (.148,-.178,1.19),(.174,-.166,1.085),(.22,-.101,1.016),
              (.232,-.014,.996),(.219,.093,.968),(.152,.209,.945)]
        strap([(x*side,y,z) for x,y,z in path],.054,.024,0)
        strap([(.145*side,-.18,1.284),(.147*side,-.189,1.23)],.043,.009,3)
        strap([(.149*side,-.194,1.187),(.154*side,-.19,1.162)],.062,.018,2)
    # Reflective tabs on the flap remain visible in the shade of the loading bay.
    for side in (-1,1):
        strap([(.084*side,.353,1.267),(.084*side,.356,1.233)],.085,.009,3)
    palette=[material('BagWebbing','303938'),material('BagCanvas','616954'),
             material('BagHardware','a4a79b'),material('BagTape','f6b339')]
    return rigged('Backpack',rig,vertices,faces,slots,palette,weights)

def select_faces(source,name,keep):
    out=source.copy()
    out.data=source.data.copy()
    out.name=name
    out.data.name=name
    bpy.context.collection.objects.link(out)
    bm=bmesh.new()
    bm.from_mesh(out.data)
    uv=bm.loops.layers.uv.active
    assert uv is not None
    def chosen(face):
        index=int(32*face.loops[0][uv].uv.x)
        return keep(index,face.calc_center_median())
    bmesh.ops.delete(bm,geom=[f for f in bm.faces if not chosen(f)],context='FACES')
    bm.to_mesh(out.data)
    bm.free()
    out.data.update()
    return out

def jacket(part,rig):
    # Reuse the imported arm topology and skin weights under a fitted outer layer.
    sleeves=select_faces(part,'Jacket',lambda slot,p: slot==9 or (slot==1 and p.z>1.17 and abs(p.x)>.175) or (slot==14 and abs(p.x)>.244))
    mesh=sleeves.data
    mesh.materials.clear()
    cloth=material('JacketCloth','435957')
    trim=material('JacketTrim','293635')
    tape=material('JacketTape','b7c7c1')
    for m in (cloth,trim,tape): mesh.materials.append(m)
    for v in mesh.vertices:
        x=abs(v.co.x)
        f=1.08 if x<.416 else 1.25
        v.co.y*=f
        v.co.z=1.311+(v.co.z-1.311)*f
    # Cut the reflective piping into the cloth itself so it always uses the same skin weights.
    bm=bmesh.new()
    bm.from_mesh(mesh)
    stripes=((.322,.354),(.575,.599))
    for sign in (-1,1):
        for limits in stripes:
            for x in limits:
                bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],
                    plane_co=(sign*x,0,0),plane_no=(1,0,0),dist=.00001)
    for face in bm.faces:
        x=abs(face.calc_center_median().x)
        face.material_index=2 if any(a<x<b for a,b in stripes) else 0
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    vertices,faces,slots,weights=[],[],[],[]
    def band(points,mat,bone):
        count=12
        base=len(vertices)
        for p in points:
            for i in range(count):
                vertices.append(p(i*tau/count))
                weights.append({bone:1})
        for row in range(len(points)-1):
            for i in range(count):
                a=base+row*count+i
                b=base+row*count+(i+1)%count
                faces.append((a,b,b+count,a+count))
                slots.append(mat)
    for sign,side in ((1,'Left'),(-1,'Right')):
        def ring(x,r):
            return lambda a:(sign*x,r*cos(a),1.311+sign*r*sin(a))
        band([ring(.624,.068),ring(.636,.071),ring(.665,.064),ring(.674,.046)],1,side+'ForeArm')
    def collar(z,x,y):
        return lambda a:(x*cos(a),y*sin(a)+.008,z)
    band([collar(1.335,.15,.118),collar(1.395,.139,.121),collar(1.436,.115,.104),
          collar(1.434,.093,.087),collar(1.369,.096,.089)],1,'Spine2')
    detail=rigged('JacketTrim',rig,vertices,faces,slots,[cloth,trim,tape],weights)
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=sleeves
    sleeves.select_set(True)
    detail.select_set(True)
    bpy.ops.object.join()
    print('Jacket',len(sleeves.data.vertices),'vertices',len(sleeves.data.polygons),'faces')
    return sleeves

def glove_detail(part):
    """Split the worker's existing mitten faces for leather, ribbing and palm grip."""
    leather=material('GloveLeather','bd7d3c')
    pad=material('GloveGrip','303837')
    thread=material('GloveSeam','e8b464')
    mesh=part.data
    for m in (leather,pad,thread): mesh.materials.append(m)
    index=len(mesh.materials)-3
    bm=bmesh.new()
    bm.from_mesh(mesh)
    uv=bm.loops.layers.uv.active
    for f in bm.faces:
        if int(f.loops[0][uv].uv.x*32)==15: f.material_index=index
    def split(point,normal):
        faces=[f for f in bm.faces if f.material_index==index]
        edges={e for f in faces for e in f.edges}
        verts={v for f in faces for v in f.verts}
        bmesh.ops.bisect_plane(bm,geom=faces+list(edges)+list(verts),
            plane_co=point,plane_no=normal,dist=.00002)
    for sign in (-1,1):
        for x in (.691,.697,.714,.744,.753,.763,.768):
            split((sign*x,0,1.311),(sign,0,.17))
    for y in (-.023,0,.023):
        for edge in (-.0016,0,.0016): split((0,y+edge,0),(0,1,0))
    for f in bm.faces:
        if f.material_index!=index: continue
        x,y,z=f.calc_center_median()
        z-=1.311
        u=abs(x)+z*.17
        if u<.714 or z<-.024 or u>.768 or y<-.039:
            f.material_index=index+1
        if .691<u<.697 or (.744<u<.753 and z>0 and abs(y)<.033):
            f.material_index=index+2
        if u>.744 and any(abs(y-mid)<.00161 for mid in (-.023,0,.023)): f.material_index=index+1
    for v in bm.verts:
        x,y,z=v.co
        if abs(x)>.743 and any(abs(y-mid)<.00003 for mid in (-.023,0,.023)):
            u=min(1,(abs(x)-.743)/.024)
            v.co.z-=u*(z-1.305)*.105
            v.co.x-=u*(.004 if x>0 else -.004)
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()

def view_arms(rig,part,coat,bag):
    """Keep the original gloves, skin and bones. Only re-pose them for the eye camera."""
    gloves=select_faces(part,'Gloves',lambda slot,p: slot in (1,9,14,15) and abs(p.x)>.244)
    sleeves=select_faces(coat,'Sleeves',lambda slot,p: abs(p.x)>.225)
    for model in (gloves,sleeves):
        assert model.find_armature()==rig
        assert all(v.groups for v in model.data.vertices)
    for obj in (part,coat,bag): bpy.data.objects.remove(obj,do_unlink=True)
    rig.animation_data_clear()
    for act in list(bpy.data.actions): bpy.data.actions.remove(act,do_unlink=True)
    for bone in rig.pose.bones: bone.matrix_basis.identity()
    anim=rig.animation_data_create()
    for name,length in (('idle',120),('walk',30),('run',21),('wave',60),('carry',30)):
        action=bpy.data.actions.new(name)
        action.use_fake_user=True
        anim.action=action
        previous={}
        for frame in range(length+1):
            t=frame/length
            breath=sin(t*tau)
            for sign,side in ((1,'Left'),(-1,'Right')):
                swing={'walk':.56,'run':1}.get(name,0)*breath*sign
                lift=.015 if name=='run' else 0
                upper=Vector((sign*(.046-.024*swing),-.217-.045*swing,-.103+.06*swing+.006*breath+lift))
                fore=Vector((-sign*(.071+.018*swing),-.168,.091+.046*swing+lift))
                palm=Vector((-sign*.031,-.103,.026+.018*swing))
                if name=='wave' and sign<0:
                    u=min(1,t*5,(1-t)*5)
                    u=u*u*(3-2*u)
                    sway=sin((t-.2)*tau*3)
                    upper=upper.lerp(Vector((-.063,-.25,-.025)),u)
                    fore=fore.lerp(Vector((.086+sway*.049,-.129,.151)),u)
                    palm=palm.lerp(Vector((.017+sway*.067,-.036,.123)),u)
                if name=='carry':
                    fore=Vector((-sign*.097,-.203,.107))
                    palm=Vector((-sign*.115,-.018,.063))
                parent=Quaternion()
                for segment,direction in (('Arm',upper),('ForeArm',fore),('Hand',palm)):
                    bone=rig.pose.bones['mixamorig:'+side+segment]
                    bone.rotation_mode='QUATERNION'
                    bind=bone.bone.matrix_local.to_quaternion()
                    world=Vector((sign,0,0)).rotation_difference(direction.normalized())
                    twist={'Arm':0,'ForeArm':.33,'Hand':.89}[segment]
                    world=Quaternion(direction.normalized(),-sign*twist) @ world
                    local=bind.inverted() @ parent.inverted() @ world @ bind
                    if bone.name in previous and previous[bone.name].dot(local)<0: local.negate()
                    previous[bone.name]=local
                    bone.rotation_quaternion=local
                    bone.keyframe_insert(data_path='rotation_quaternion',frame=frame,group=bone.name)
                    parent=world
    anim.action=bpy.data.actions['idle']
    bpy.context.scene.frame_set(0)
    print('View arms',len(gloves.data.polygons),'faces +',len(sleeves.data.polygons),'sleeve faces')
