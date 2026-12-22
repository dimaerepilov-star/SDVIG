using System;
using System.Linq;
using Sdvig.Yard;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SettlementRouteProof
{
    const float Dt = 1f / 60;

    static void Require(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("Settlement route: " + detail);
    }

    [MenuItem("Sdvig/Labs/Verify settlement physics route")]
    public static void Run()
    {
        Require(!Application.isPlaying, "open the proof in Edit Mode");
        var previous = SceneManager.GetActiveScene();
        SettlementWalkLab.Open();
        var scene = SceneManager.GetActiveScene();
        Require(scene != previous, "lab opening cancelled");
        var drive = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SettlementDrive>()).Single();
        var walker = drive.walker;
        var body = walker.GetComponent<CharacterController>();
        var plan = SettlementLab.Create();
        Vector3 Point(string id)
        {
            var p = plan.Single(v => v.id == id);
            return new Vector3(p.x, 0, -p.z);
        }
        void Interact()
        {
            Physics.SyncTransforms();
            drive.ApplyControls(0, 0, true, Dt);
        }
        void Drive(int frames)
        {
            for (int i = 0; i < frames; i++) drive.ApplyControls(1, 0, false, Dt);
            Physics.SyncTransforms();
        }
        void WalkTo(Vector3 goal)
        {
            for (int i = 0; i < 4000; i++)
            {
                var delta = goal - walker.transform.position;
                delta.y = 0;
                if (delta.magnitude < .08f)
                {
                    Require(Mathf.Abs(walker.transform.position.y) < .3f, "walker off ground");
                    return;
                }
                walker.Walk(delta.normalized, Dt);
            }
            throw new InvalidOperationException("Walk blocked en route to " + goal + " at " + walker.transform.position);
        }

        Interact();
        Require(!body.enabled && !walker.enabled && walker.eyes.transform.IsChildOf(drive.transform), "boarding");
        var obstacle = new GameObject("Route proof obstacle").AddComponent<BoxCollider>();
        try
        {
            obstacle.size = new Vector3(6, 3, 1);
            obstacle.transform.position = drive.start + new Vector3(0, 1.5f, 10);
            Physics.SyncTransforms();
            Drive(120);
            float gap = obstacle.bounds.min.z - drive.hull.bounds.max.z;
            Require(gap >= -.001f && gap < .2f, "truck did not stop at obstacle");
            obstacle.enabled = false;
            Physics.SyncTransforms();
            Drive(1400);
            Require(Vector3.Distance(drive.transform.position, Point("north")) < .02f, "north endpoint");
            Vector3 door = drive.transform.position - drive.transform.right * (SettlementDriveRoute.HalfWidth + .8f);
            obstacle.size = Vector3.one;
            obstacle.transform.position = door + Vector3.up;
            obstacle.enabled = true;
            Interact();
            Require(!body.enabled && walker.transform.parent == drive.transform, "blocked exit accepted");
            obstacle.enabled = false;
            Interact();
            Require(body.enabled && walker.enabled && walker.transform.parent == null &&
                Vector3.Distance(walker.transform.position, door) < .2f, "clear exit failed");
            WalkTo(Point("yard"));
            WalkTo(Point("entry") + Vector3.back * 3);
            WalkTo(Point("entry"));
            WalkTo(Point("flat"));
            Debug.Log("PASS SettlementRouteProof boarding, obstacle, north, blocked/clear exit, yard, door, flat");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(obstacle.gameObject);
        }
    }
}
