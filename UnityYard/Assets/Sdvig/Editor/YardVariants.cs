using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Sdvig.Yard.Editor
{
    public static partial class YardScene
    {
        const string CharacterMenu="Sdvig/Yard 17/Swap character";
        const string StageMenu="Sdvig/Yard 17/Swap gate and case";

        [MenuItem(CharacterMenu,true)]
        [MenuItem(StageMenu,true)]
        static bool CanSwap() => !EditorApplication.isPlayingOrWillChangePlaymode &&
            EditorSceneManager.GetActiveScene().path==ScenePath;

        static YardWalk CurrentWalk() => EditorSceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(root=>root.GetComponentsInChildren<YardWalk>()).Single();

        [MenuItem(CharacterMenu)]
        static void SwapCharacter()
        {
            var actor=CurrentWalk().worker;
            ChangeAppearance("Сменить персонажа",new Object[]{actor.skin,actor.foreman},
                ()=>actor.SetForeman(!actor.IsForeman));
        }

        [MenuItem(StageMenu)]
        static void SwapStage()
        {
            var walk=CurrentWalk();
            ChangeAppearance("Сменить ворота и ящик",
                new Object[]{walk.originalGate,walk.worksGate,walk.supply.metal,walk.supply.basket},
                ()=>walk.SetArt(!walk.worksGate.enabled));
        }

        static void ChangeAppearance(string title,Object[] targets,Action apply)
        {
            Undo.RecordObjects(targets,title);
            apply();
            foreach (var target in targets)
                if (PrefabUtility.IsPartOfPrefabInstance(target))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(target);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            SceneView.RepaintAll();
        }

        // Exercise the same editor commands in a disposable batch session. Never save a preview.
        public static void VerifyVariants()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run the variant check with -batchmode.");
            Check();
            var walk=CurrentWalk();
            var actor=walk.worker;
            var supply=walk.supply;
            var controller=actor.body.runtimeAnimatorController;
            var caseId=supply.id;
            var items=supply.bulbs.Concat(supply.bolts).Append(supply.cover.gameObject).ToArray();
            var poses=items.Select(o=>o.transform.localToWorldMatrix).ToArray();
            var collisions=Object.FindObjectsByType<Collider>(FindObjectsSortMode.InstanceID);
            var positions=collisions.Select(c=>c.transform.localToWorldMatrix).ToArray();
            bool wasForeman=actor.IsForeman, wasWorks=walk.worksGate.enabled;
            var mesh=new Mesh();
            try
            {
                for (int pass=0;pass<2;pass++)
                {
                    if (pass==1) { SwapCharacter(); SwapStage(); }
                    Physics.SyncTransforms();
                    if (actor.IsForeman!=(wasForeman ^ pass==1) || actor.skin.enabled==actor.IsForeman ||
                        walk.worksGate.enabled!=(wasWorks ^ pass==1) || walk.originalGate.enabled==walk.worksGate.enabled ||
                        supply.Metal!=walk.worksGate.enabled || supply.basket.activeSelf==supply.Metal ||
                        actor.body.runtimeAnimatorController!=controller || caseId!=supply.id ||
                        !items.SequenceEqual(supply.bulbs.Concat(supply.bolts).Append(supply.cover.gameObject)) ||
                        !poses.SequenceEqual(items.Select(o=>o.transform.localToWorldMatrix)) ||
                        !collisions.SequenceEqual(Object.FindObjectsByType<Collider>(FindObjectsSortMode.InstanceID)) ||
                        !positions.SequenceEqual(collisions.Select(c=>c.transform.localToWorldMatrix)))
                        throw new InvalidOperationException("Variant changed scene bindings, inventory or collision geometry");
                    for(int x=-1;x<=1;x++)
                        if (Physics.SphereCast(new Vector3(x,1,19),.36f,Vector3.forward,out _,15f,1))
                            throw new InvalidOperationException("Obstructed entrance at "+x);
                    var skin=actor.IsForeman?actor.foreman:actor.skin;
                    foreach (var name in new[]{"idle","walk","run","wave","carry"})
                    {
                        var clip=controller.animationClips.Single(c=>c.name==name);
                        Vector3[] previous=null;
                        float motion=0;
                        foreach (float phase in new[]{.07f,.38f,.71f})
                        {
                            clip.SampleAnimation(actor.body.gameObject,phase*clip.length);
                            skin.BakeMesh(mesh);
                            var vertices=mesh.vertices;
                            if (vertices.Length<100) throw new InvalidOperationException("Empty mesh "+name);
                            float min=10,max=-10;
                            for (int i=0;i<vertices.Length;i++)
                            {
                                var p=skin.transform.TransformPoint(vertices[i]);
                                if (!float.IsFinite(p.sqrMagnitude)) throw new InvalidOperationException("Invalid mesh "+name);
                                float y=p.y-actor.transform.position.y;
                                min=Mathf.Min(y,min);
                                max=Mathf.Max(y,max);
                                if (previous!=null) motion=Mathf.Max(motion,Vector3.Distance(previous[i],p));
                                vertices[i]=p;
                            }
                            if (min<-.16f || min>.35f || max<1.35f || max>2.65f)
                                throw new InvalidOperationException($"{name} unexpected body span {min:F2} to {max:F2}");
                            previous=vertices;
                        }
                        if (motion<.01f && name!="idle") throw new InvalidOperationException("Frozen pose "+name);
                        Debug.Log($"[Yard17] PASS {skin.name} {name} / vertex movement {motion:F3} m");
                    }
                }
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                if (actor.IsForeman!=wasForeman || walk.worksGate.enabled!=wasWorks || supply.Metal!=wasWorks)
                    throw new InvalidOperationException("Undo did not restore the appearance");
                Debug.Log($"[Yard17] PASS editor swap and undo / {collisions.Length} colliders / gate / tray and hinge");
            }
            finally { Object.DestroyImmediate(mesh); }
        }
    }
}
