using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Sdvig.Yard;
using Sdvig.Yard.Editor;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

internal static class SettlementCampaignBuild
{
    internal static BuildReport Build(BuildPlayerOptions options)
    {
        const string parent="Assets/Sdvig";
        string folder=AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(parent,"CampaignBuild-"+Guid.NewGuid().ToString("N")));
        if(string.IsNullOrEmpty(folder))throw new IOException("Unable to create the campaign build folder.");
        Scene lab=default, yard=default;
        try
        {
            string layout=SettlementWalkLab.Create(true,out var landscape,out var live);
            lab=landscape.gameObject.scene;
            using var sha=SHA256.Create();
            string hash=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(layout))).Replace("-","");
            var weather=landscape.GetComponent<SettlementAtmosphere>();
            var canopies=weather.canopies;
            var lamps=weather.lamps;
            Object.DestroyImmediate(weather);
            var light=live.interior.GetComponentInChildren<Light>(true);
            var interior=new GameObject("Интерьер подъезда").transform;
            interior.SetParent(landscape,false);
            interior.position=live.interior.transform.position;
            light.transform.SetParent(interior,true);
            // Campaign collision and line of sight use exactly the server boxes.
            foreach(var collider in landscape.GetComponentsInChildren<Collider>(true))Object.DestroyImmediate(collider);
            var template=landscape.gameObject.AddComponent<CampaignSettlement>();
            template.Configure(hash,interior.gameObject,lamps,canopies);
            var assets=new Mesh{name="Settlement campaign geometry"};
            AssetDatabase.CreateAsset(assets,folder+"/Geometry.asset");
            void Keep(Object item)
            {
                if(item && !EditorUtility.IsPersistent(item))AssetDatabase.AddObjectToAsset(item,assets);
            }
            foreach(var filter in landscape.GetComponentsInChildren<MeshFilter>(true))Keep(filter.sharedMesh);
            foreach(var renderer in landscape.GetComponentsInChildren<Renderer>(true))
                foreach(var material in renderer.sharedMaterials)
                {
                    if(material && material.HasProperty("_BaseMap"))Keep(material.GetTexture("_BaseMap"));
                    Keep(material);
                }
            AssetDatabase.SaveAssetIfDirty(assets);

            yard=EditorSceneManager.OpenScene(options.scenes[0],OpenSceneMode.Additive);
            SceneManager.MoveGameObjectToScene(landscape.gameObject,yard);
            SceneManager.SetActiveScene(yard);
            Object.FindFirstObjectByType<YardWalk>().GetComponent<YardCoop>().settlementTemplate=template;
            landscape.gameObject.SetActive(false);
            EditorSceneManager.CloseScene(lab,true);
            string campaignScene=folder+"/Campaign.unity";
            if(!EditorSceneManager.SaveScene(yard,campaignScene,true))throw new IOException(campaignScene);
            options.scenes=new[]{campaignScene};
            var result=BuildPipeline.BuildPlayer(options);
            if(result.summary.result==BuildResult.Succeeded)
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(options.locationPathName),"settlement-layout.json"),layout);
            return result;
        }
        finally
        {
            if(lab.IsValid() && lab.isLoaded)EditorSceneManager.CloseScene(lab,true);
            if(yard.IsValid() && yard.isLoaded)EditorSceneManager.OpenScene(YardScene.ScenePath,OpenSceneMode.Single);
            AssetDatabase.DeleteAsset(folder);
        }
    }
}
