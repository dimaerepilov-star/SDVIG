using System.IO;
using Sdvig.Yard;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class BuildStreetLab
{
    public static void Build()
    {
        if(!Application.isBatchMode)throw new System.InvalidOperationException("Run the lab builder in batch mode.");
        SettlementLab.Validate(SettlementLab.Create());
        var cam=StreetStudy.CreateStudy();
        cam.gameObject.AddComponent<StreetBaseline>();
        const string dir="Assets/SdvigLabGenerated";
        if(!AssetDatabase.IsValidFolder(dir))AssetDatabase.CreateFolder("Assets","SdvigLabGenerated");
        var volume=Object.FindFirstObjectByType<Volume>();
        var profile=volume.sharedProfile;
        AssetDatabase.CreateAsset(profile,dir+"/Study.asset");
        void Keep(Object obj)
        {
            if(obj && !EditorUtility.IsPersistent(obj))AssetDatabase.AddObjectToAsset(obj,profile);
        }
        foreach(var c in profile.components)Keep(c);
        foreach(var mesh in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))Keep(mesh.sharedMesh);
        foreach(var renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            foreach(var material in renderer.sharedMaterials)Keep(material);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssetIfDirty(profile);
        const string scene=dir+"/Baseline.unity";
        if(!EditorSceneManager.SaveScene(cam.gameObject.scene,scene))throw new IOException(scene);
        string dest=Path.GetFullPath("../artifacts/Lab2000/StreetLab.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(dest));
        var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
            scenes=new[]{scene},target=BuildTarget.StandaloneWindows64,locationPathName=dest,
            extraScriptingDefines=new[]{"SDVIG_LAB"}});
        if(result.summary.result!=BuildResult.Succeeded)throw new IOException(result.summary.result.ToString());
    }
}
