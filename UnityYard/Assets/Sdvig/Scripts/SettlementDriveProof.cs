#if UNITY_EDITOR || SDVIG_LAB
using System;
using UnityEngine;

namespace Sdvig.Yard
{
    // Drives the same movement and interaction messages as the manual controls.
    internal sealed class SettlementDriveProof
    {
        readonly bool driver;
        int phase;
        float originX, originZ, resumeAfter;
        bool ready;

        public SettlementDriveProof(bool driver) { this.driver = driver; }

        public void Update(SettlementLive live, SettlementLive.TruckState truck, Vector2 feet, bool observerReady,
            ref Vector3 input, ref float yaw, ref bool brake)
        {
            input = Vector3.zero;
            brake = false;
            if (!driver)
            {
                var target = new Vector2(118, 219);
                var delta = target - feet;
                yaw = Mathf.Atan2(truck.x - feet.x, feet.y - truck.z) * Mathf.Rad2Deg;
                if (delta.magnitude > .16f && !ready) input = Walk(delta, yaw);
                else if (!ready)
                {
                    ready = true;
                    Debug.Log(FormattableString.Invariant($"Settlement drive proof observer x={feet.x:F4} z={feet.y:F4}"));
                }
                return;
            }

            yaw = truck.yaw * Mathf.Rad2Deg;
            switch (phase)
            {
                case 0:
                    if (!observerReady) return;
                    var delta = new Vector2(truck.doorX, truck.doorZ) - feet;
                    if (delta.magnitude > .6f) input = Walk(delta, yaw);
                    else
                    {
                        originX = truck.x;
                        originZ = truck.z;
                        live.Interact();
                        phase = 1;
                    }
                    break;
                case 1:
                    if (!live.Driving) return;
                    if (truck.blocked && truck.action == "stoppedAtObstacle")
                    {
                        brake = true;
                        live.Interact();
                        phase = 2;
                        return;
                    }
                    float progress = originZ - truck.z;
                    float curve = progress < 13 ? .24f * Mathf.Sin(progress * 2 * Mathf.PI / 13) : 0;
                    float targetYaw = curve - .11f * (truck.x - originX);
                    input = new Vector3(Mathf.Clamp((targetYaw - truck.yaw) / .12f, -1, 1), 0, 1);
                    break;
                case 2:
                    brake = true;
                    if (truck.action != "exitBlocked" || !live.Driving) return;
                    Debug.Log(FormattableString.Invariant($"Settlement drive proof exit blocked driver={truck.driver} z={truck.z:F4}"));
                    resumeAfter = Time.unscaledTime + .45f;
                    phase = 3;
                    break;
                case 3:
                    if (Time.unscaledTime < resumeAfter) return;
                    if (truck.z < 218f) input = new Vector3(0, 0, -.55f);
                    else
                    {
                        brake = true;
                        if (Mathf.Abs(truck.speed) > .05f) return;
                        live.Interact();
                        phase = 4;
                    }
                    break;
                case 4:
                    if (truck.action != "exited" || live.Driving) return;
                    Debug.Log(FormattableString.Invariant($"Settlement drive proof complete exitX={feet.x:F4} exitZ={feet.y:F4}"));
                    phase = 5;
                    break;
            }
        }

        static Vector3 Walk(Vector2 delta, float yaw)
        {
            var world = new Vector3(delta.x, 0, -delta.y);
            return Quaternion.Euler(0, -yaw, 0) * Vector3.ClampMagnitude(world * 3, 1);
        }
    }
}
#endif
