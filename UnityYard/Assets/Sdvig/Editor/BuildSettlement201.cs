using System;
using System.IO;
using Sdvig.Yard;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class BuildSettlement201
{
    public static void Build()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run the builder in batch mode.");
        var output = Path.GetFullPath(Path.Combine(Application.dataPath,"../../artifacts/Lab201"));
        var recording = Path.Combine(output,"events.json");
        if (!File.Exists(recording)) throw new FileNotFoundException("Missing server recording", recording);
        // Keep the source packet in memory across the build: the output directory also holds the recording.
        var bytes = File.ReadAllBytes(recording);
        SettlementWalkLab.Open();
        try { BuildScene(output, "Settlement201", replay: true); }
        finally
        {
            if (!File.Exists(recording)) File.WriteAllBytes(recording,bytes);
        }
    }

    public static void Live()
    {
        var args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-settlementOutput");
        if (!Application.isBatchMode || index < 0 || index + 1 >= args.Length)
            throw new InvalidOperationException("Run the live builder in batch mode with -settlementOutput <path>.");
        var output = Path.GetFullPath(args[index + 1]);
        var layout = SettlementWalkLab.Create(true);
        BuildScene(output, "SettlementLive", replay: false);
        File.WriteAllText(Path.Combine(output, "layout.json"), layout);
    }

    static void BuildScene(string output, string name, bool replay)
    {
        var scene = SceneManager.GetActiveScene();
        const string parent = "Assets/SdvigLabGenerated";
        if (!AssetDatabase.IsValidFolder(parent)) AssetDatabase.CreateFolder("Assets","SdvigLabGenerated");
        string dir = parent+"/"+name;
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(parent,name);
        var container = new Mesh { name=name+" geometry" };
        AssetDatabase.CreateAsset(container,AssetDatabase.GenerateUniqueAssetPath(dir+"/Geometry.asset"));
        void Keep(Object item)
        {
            if (item && !EditorUtility.IsPersistent(item)) AssetDatabase.AddObjectToAsset(item,container);
        }
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true)) Keep(filter.sharedMesh);
            foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) Keep(skin.sharedMesh);
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                foreach (var material in renderer.sharedMaterials)
                {
                    if (!material || EditorUtility.IsPersistent(material)) continue;
                    if (material.HasProperty("_BaseMap")) Keep(material.GetTexture("_BaseMap"));
                    Keep(material);
                }
        }
        if (replay)
        {
            var player = Object.FindFirstObjectByType<SettlementReplay>();
            if (!player || !player.compactShot || !Resources.Load<AudioClip>("Range/Open") ||
                !Resources.Load<AudioClip>("Range/Close") || !Resources.Load<AudioClip>("Range/First"))
                throw new InvalidDataException("Missing replay sound");
        }
        AssetDatabase.SaveAssetIfDirty(container);
        string scenePath = dir+"/"+name+".unity";
        if (!EditorSceneManager.SaveScene(scene,scenePath)) throw new IOException(scenePath);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes=new[]{scenePath}, target=BuildTarget.StandaloneWindows64,
            locationPathName=Path.Combine(output,name+".exe"), extraScriptingDefines=new[]{"SDVIG_LAB"}
        });
        if (report.summary.result!=BuildResult.Succeeded) throw new IOException(report.summary.result.ToString());
    }
}
