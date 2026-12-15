"""Common bind-pose and closed mesh helpers for wearable art exports."""
from pathlib import Path
import math
import sys
import bpy
import bmesh
from mathutils import Vector, Euler

sys.path.insert(0, str(Path(__file__).parent.resolve()))
from workwear import material, rigged

ROOT = Path(__file__).resolve().parents[2]
WORK = ROOT / ".local/yard-art"
OUT = ROOT / "UnityYard/Assets/Sdvig/Art/Models"
bpy.ops.wm.open_mainfile(filepath=str(WORK / "Worker.blend"))
rig = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
for o in list(bpy.context.scene.objects):
    if o != rig:
        bpy.data.objects.remove(o, do_unlink=True)
rig.animation_data_clear()

palette = [
    material('KitCanvas', '495958'), material('KitRubber', '222e30'),
    material('KitFold', '687b76'), material('BagHardware', 'a4a79b'),
    material('KitOrange', 'd7652e'), material('JacketTape', 'b7c7c1'),
    material('KitLens', '3a5d67'), material('BagTape', 'f6b339')]

def torso(x, y, z):
    low = max(0, min(1, (1.117-z)/.16))
    high = max(0, min(1, (z-1.121)/.145))
    return {'Spine':low, 'Spine1':1-low-high, 'Spine2':high}

class Tailoring:
    def __init__(self):
        self.mesh = bmesh.new()

    def panel(self, center, size, mat, radius=.004, angles=(0,0,0)):
        bm = self.mesh
        vertices = bmesh.ops.create_cube(bm, size=1)['verts']
        rot = Euler(tuple(math.radians(a) for a in angles)).to_matrix()
        for v in vertices:
            v.co = Vector(center) + rot @ Vector([v.co[i]*s for i,s in enumerate(size)])
        edges = {e for v in vertices for e in v.link_edges}
        for face in {f for v in vertices for f in v.link_faces}:
            face.material_index = mat
        if radius:
            bmesh.ops.bevel(bm, geom=list(edges), offset=min(radius,.44*min(size)), segments=1,
                            affect='EDGES', material=mat)

    def shell(self, rows, mat):
        # A cross section follows the hexagonal low-poly silhouette of the imported torso.
        bm = self.mesh
        def face(verts):
            bm.faces.new(verts).material_index = mat
        count = 16
        rings = []
        for z, w, front, back in rows:
            def power(a):
                return math.copysign(abs(a)**.81,a)
            row = []
            for i in range(count):
                a = math.tau*i/count
                y = power(math.sin(a))
                row.append(bm.verts.new((power(math.cos(a))*w,y*(front if y<0 else back),z)))
            if rings:
                for i in range(count):
                    face([rings[-1][i-1], rings[-1][i], row[i], row[i-1]])
            rings.append(row)
        face(list(reversed(rings[0])))
        face(rings[-1])

    def save(self, name, skin):
        bm = self.mesh
        bm.verts.index_update()
        bm.verts.ensure_lookup_table()
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        assert all(e.is_manifold for e in bm.edges), name
        vertices = [tuple(v.co) for v in bm.verts]
        faces = [tuple(v.index for v in f.verts) for f in bm.faces]
        selected = sorted(set(f.material_index for f in bm.faces))
        slots = [selected.index(f.material_index) for f in bm.faces]
        weights = [{k:v for k,v in skin(*p).items() if v>.00001} for p in vertices]
        rigged(name,rig,vertices,faces,slots,[palette[i] for i in selected],weights)
        print(name,len(vertices),'vertices',len(faces),'faces')
        bm.free()
