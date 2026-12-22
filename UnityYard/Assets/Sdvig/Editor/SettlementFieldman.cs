using System;
using Sdvig.Yard;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

public static class SettlementFieldman
{
    public static Transform ViewArms(GameObject actor,Transform camera)
    {
        var view=UnityEngine.Object.Instantiate(actor,camera,false);
        view.transform.SetLocalPositionAndRotation(new Vector3(0,-1.83f,.11f),Quaternion.identity);
        foreach(var skin in view.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if(skin.name!="Body" && skin.name!="Jacket")
            {
                UnityEngine.Object.DestroyImmediate(skin.gameObject);
                continue;
            }
            var mesh=UnityEngine.Object.Instantiate(skin.sharedMesh);
            var weights=mesh.boneWeights;
            bool Arm(int vertex) => weights[vertex].boneIndex0!=0;
            for(int i=0;i<mesh.subMeshCount;i++)
            {
                var src=mesh.GetTriangles(i);
                var dst=new List<int>();
                for(int j=0;j<src.Length;j+=3)
                {
                    if(!Arm(src[j]) || !Arm(src[j+1]) || !Arm(src[j+2]))continue;
                    dst.Add(src[j]);dst.Add(src[j+1]);dst.Add(src[j+2]);
                }
                mesh.SetTriangles(dst,i,false);
            }
            skin.sharedMesh=mesh;
            skin.shadowCastingMode=ShadowCastingMode.Off;
        }
        return view.transform;
    }

    static string ReadName(BinaryReader reader) =>
        Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
    static Vector3 Point(BinaryReader reader) =>
        new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());

    public static GameObject Create()
    {
        string path=Path.GetFullPath(Path.Combine(Application.dataPath,"../../artifacts/Lab201/Fieldman"));
        using var r=new BinaryReader(File.OpenRead(Path.Combine(path,"model.bin")));
        if(r.ReadInt32()!=201) throw new InvalidDataException("Run Tools/Yard/export_fieldman.py again");
        var root=new GameObject("Fieldman 07");
        var bones=new Transform[r.ReadInt32()];
        var bind=new Matrix4x4[bones.Length];
        for(int i=0;i<bones.Length;i++)
        {
            var bone=new GameObject(ReadName(r)).transform;
            int parent=r.ReadInt32();
            bone.SetParent(i==0 ? root.transform : bones[parent],false);
            bone.position=Point(r);
            bones[i]=bone;
            bind[i]=bone.worldToLocalMatrix;
        }
        var textures=new Dictionary<string,Texture2D>();
        var mats=new Material[r.ReadInt32()];
        for(int i=0;i<mats.Length;i++)
        {
            string label=ReadName(r),file=ReadName(r);
            float repeat=r.ReadSingle();
            Vector3 tint=Point(r);
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=label};
            mat.SetColor("_BaseColor",new Color(tint.x,tint.y,tint.z).gamma);
            mat.SetFloat("_Smoothness",.23f);
            if(file.Length>0)
            {
                if(!textures.TryGetValue(file,out var tex))
                {
                    tex=new Texture2D(2,2,TextureFormat.RGBA32,true){name=file, anisoLevel=4};
                    if(!tex.LoadImage(File.ReadAllBytes(Path.Combine(path,Path.GetFileName(file)))))
                        throw new InvalidDataException(file);
                    if(tex.width%4==0 && tex.height%4==0)tex.Compress(true);
                    tex.Apply(false,true);
                    textures.Add(file,tex);
                }
                mat.SetTexture("_BaseMap",tex);
                mat.SetTextureScale("_BaseMap",Vector2.one*repeat);
            }
            mats[i]=mat;
        }
        int count=r.ReadInt32();
        for(int layer=0;layer<count;layer++)
        {
            var part=new GameObject(ReadName(r));
            part.transform.SetParent(root.transform,false);
            int size=r.ReadInt32();
            var pos=new Vector3[size]; var normals=new Vector3[size];
            var uv=new Vector2[size]; var squat=new Vector3[size];
            var weights=new BoneWeight[size];
            for(int i=0;i<size;i++)
            {
                pos[i]=Point(r);normals[i]=Point(r);
                uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle());
                // The torso travel is applied once to the whole actor, including its arm pivots.
                squat[i]=Point(r)-SettlementReplay.CrouchOffset;
                weights[i]=new BoneWeight{
                    boneIndex0=r.ReadByte(),boneIndex1=r.ReadByte(),boneIndex2=r.ReadByte(),boneIndex3=r.ReadByte(),
                    weight0=r.ReadSingle(),weight1=r.ReadSingle(),weight2=r.ReadSingle(),weight3=r.ReadSingle()};
            }
            var mesh=new Mesh{name=part.name,indexFormat=size>65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                vertices=pos,normals=normals,uv=uv,bindposes=bind,boneWeights=weights};
            var surfaces=new Material[r.ReadInt32()];
            mesh.subMeshCount=surfaces.Length;
            for(int i=0;i<surfaces.Length;i++)
            {
                surfaces[i]=mats[r.ReadInt32()];
                int[] indices=new int[r.ReadInt32()];
                for(int j=0;j<indices.Length;j++) indices[j]=r.ReadInt32();
                mesh.SetTriangles(indices,i,false);
            }
            mesh.RecalculateBounds();
            mesh.AddBlendShapeFrame("Squat",100,squat,null,null);
            // Move the face and cap together. Fade into the neck below the jaw.
            var cheek=new Vector3[size];
            var normalDelta=new Vector3[size];
            var neck=new Vector3(0,1.51f,0);
            var tilt=Quaternion.Euler(5,-9,-14);
            for(int i=0;i<size;i++)
            {
                var p=pos[i]-neck;
                float w=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.04f,.085f,p.y));
                cheek[i]=(tilt*p-p+new Vector3(.017f,-.045f,.059f))*w;
                normalDelta[i]=(tilt*normals[i]-normals[i])*w;
            }
            mesh.AddBlendShapeFrame("CheekWeld",100,cheek,normalDelta,null);
            var skin=part.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh=mesh;skin.bones=bones;skin.rootBone=bones[0];skin.sharedMaterials=surfaces;
            skin.localBounds=new Bounds(Vector3.up, new Vector3(2,2.4f,2));
        }
        if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("Unexpected Fieldman data");
        return root;
    }
}
