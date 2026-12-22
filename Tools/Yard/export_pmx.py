"""Convert the supplied OBJ into two indexed meshes for the private Unity lab."""
import struct
from pathlib import Path

root = Path(__file__).resolve().parents[2] / "artifacts"
source = root / "Fieldman/FullBody-07/16-PMX/beretta_pmx/source/pmx_obj.obj"
positions, normals, uv = [], [], []
parts = {"pmx": {}, "mag": {}}
indices = {name: [] for name in parts}
name = None
for line in source.read_text().splitlines():
    if not line.strip():
        continue
    tag, *values = line.split()
    if tag == "o":
        name = values[0]
    elif tag == "v":
        x,y,z = map(float, values)
        positions.append((-z,y,1.795326-x))
    elif tag == "vn":
        x,y,z = map(float, values)
        normals.append((-z,y,-x))
    elif tag == "vt":
        uv.append(tuple(map(float,values[:2])))
    elif tag == "f" and name in parts:
        table = parts[name]
        face = [table.setdefault(v,len(table)) for v in values]
        for i in range(2,len(face)):
            indices[name].extend((face[0],face[i],face[i-1]))

with (root / "Lab201/Fieldman/pmx.bin").open("wb") as stream:
    for name, table in parts.items():
        if not table:
            raise ValueError(name)
        stream.write(struct.pack("<ii",len(table),len(indices[name])))
        for v in table:
            p,t,n = (int(k)-1 for k in v.split("/"))
            stream.write(struct.pack("<8f",*positions[p],*normals[n],*uv[t]))
        stream.write(struct.pack(f"<{len(indices[name])}i",*indices[name]))
        print(name,len(table),len(indices[name])//3)
