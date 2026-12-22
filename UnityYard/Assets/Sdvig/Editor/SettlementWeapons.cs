using System.IO;
using Sdvig.Yard;
using UnityEngine;

public static class SettlementWeapons
{
    static GameObject template;
    public static Transform Create(Transform parent,Vector3 position,bool firstPerson)
    {
        if(firstPerson || !template)
        {
            var dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../../artifacts"));
            using var reader=new BinaryReader(File.OpenRead(Path.Combine(dir,"Lab201/Fieldman/pmx.bin")));
            template=new GameObject("compact");
            Vector3 ReadPoint()=>new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            foreach(string part in new[]{"pmx","magazine"})
            {
                var obj=new GameObject(part=="pmx"?"Beretta PMX":"4/magazine");
                obj.transform.SetParent(template.transform,false);
                int n=reader.ReadInt32(),m=reader.ReadInt32();
                var vertices=new Vector3[n];var normals=new Vector3[n];var uv=new Vector2[n];
                for(int i=0;i<n;i++)
                {
                    vertices[i]=ReadPoint()/.123f;
                    normals[i]=ReadPoint();
                    uv[i]=new Vector2(reader.ReadSingle(),reader.ReadSingle());
                }
                var triangles=new int[m];
                for(int i=0;i<m;i++)triangles[i]=reader.ReadInt32();
                var mesh=new Mesh{name=part,vertices=vertices,normals=normals,uv=uv,triangles=triangles};
                mesh.RecalculateBounds();
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=part};
                var tex=new Texture2D(2,2,TextureFormat.RGBA32,true){name=part+" albedo",anisoLevel=8};
                var file=Path.Combine(dir,"Fieldman/FullBody-07/16-PMX/beretta_pmx/textures/base",part+"_BaseColor.png");
                if(!tex.LoadImage(File.ReadAllBytes(file)))throw new InvalidDataException(file);
                tex.Compress(true);tex.Apply(false,true);
                mat.SetTexture("_BaseMap",tex);
                mat.SetFloat("_Smoothness",.32f);
                obj.AddComponent<MeshRenderer>().sharedMaterial=mat;
            }
        }
        var rig=(firstPerson?template:Object.Instantiate(template)).transform;
        rig.name="compact";
        rig.SetParent(parent,false);
        rig.localPosition=position;
        rig.localRotation=Quaternion.Euler(0,-90,0);
        rig.localScale=Vector3.one*.123f;
        return rig;
    }
}
