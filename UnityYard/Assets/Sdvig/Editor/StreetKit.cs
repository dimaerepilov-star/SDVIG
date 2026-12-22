using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

public static class StreetKit
{
    const string Surfaces = "Assets/Sdvig/Art/Surfaces/";
    static readonly Dictionary<Vector3, Mesh> cubes = new();
    public static Texture2D Texture(string name) =>
        AssetDatabase.LoadAssetAtPath<Texture2D>(Surfaces + name + ".jpg");

    public static Material Mat(string name, Color color, string textureHint=null, float tile=2f, float smooth=.25f)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) {name=name};
        m.SetColor("_BaseColor",color);
        m.SetFloat("_Smoothness",smooth);
        if (textureHint == null) return m;
        var tex = textureHint switch {
            "brick" => "red_brick_03", "asphalt" => "worn_asphalt", "wall" => "factory_wall",
            "concrete" => "dirty_concrete", _ => textureHint
        };
        m.SetTexture("_BaseMap",Texture(tex));
        m.SetTextureScale("_BaseMap",Vector2.one/tile);
        m.SetTexture("_BumpMap",Texture(tex+"_n"));
        m.EnableKeyword("_NORMALMAP");
        return m;
    }

    // Reuse a metre-mapped mesh for all identical elements of the facades.
    public static GameObject Box(Transform parent,string name,Vector3 position,Vector3 size,Material material)
    {
        if (!cubes.TryGetValue(size,out var mesh) || !mesh)
        {
            mesh=Object.Instantiate(Resources.GetBuiltinResource<Mesh>("Cube.fbx"));
            var p=mesh.vertices;
            var n=mesh.normals;
            var uv=mesh.uv;
            for(int i=0;i<p.Length;i++)
            {
                var dimensions = Mathf.Abs(n[i].y)>.5f ? new Vector2(size.x,size.z) :
                    new Vector2(Mathf.Abs(n[i].x)>.5f ? size.z : size.x,size.y);
                uv[i]=Vector2.Scale(uv[i],dimensions);
            }
            mesh.uv=uv;
            cubes[size]=mesh;
        }
        var g=Place(parent,name,mesh,material);
        g.transform.localPosition=position;
        g.transform.localScale=size;
        return g;
    }

    public static GameObject Place(Transform parent,string name,Mesh mesh, Material material)
    {
        var g=new GameObject(name);
        g.transform.SetParent(parent,false);
        g.AddComponent<MeshFilter>().sharedMesh=mesh;
        g.AddComponent<MeshRenderer>().sharedMaterial=material;
        return g;
    }
}
