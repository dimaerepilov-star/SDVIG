#if UNITY_EDITOR || SDVIG_LAB
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed class SettlementDrive : MonoBehaviour
    {
        public SettlementWalk walker;
        public BoxCollider hull;
        public Vector3 start, finish;
        bool occupied;

        void Update()
        {
            ApplyControls(Input.GetAxisRaw("Vertical"), Input.GetAxisRaw("Horizontal"), Input.GetKeyDown(KeyCode.E), Time.deltaTime);
        }

        public void ApplyControls(float throttle, float steer, bool interact, float dt)
        {
            var body = walker.GetComponent<CharacterController>();
            var pose = new SettlementDriveRoute { X = transform.position.x, Z = transform.position.z, Heading = transform.eulerAngles.y };
            Vector3 step = new Vector3(pose.DoorX, 0, pose.DoorZ);
            step.y = .12f;
            if (interact)
            {
                if (occupied)
                {
                    if (Physics.CheckCapsule(step + Vector3.up * body.radius,
                        step + Vector3.up * (body.height - body.radius), body.radius)) return;
                    walker.transform.SetParent(null, true);
                    walker.transform.position = step;
                    body.enabled = walker.enabled = true;
                    occupied = false;
                }
                else if (Vector3.Distance(walker.transform.position, step) < 1.8f)
                {
                    body.enabled = walker.enabled = false;
                    walker.transform.SetParent(transform, false);
                    walker.transform.localPosition = new Vector3(0, 3, -2);
                    walker.transform.localRotation = Quaternion.identity;
                    walker.LevelView();
                    occupied = true;
                }
                return;
            }
            if (!occupied) return;


            if (throttle == 0) return;
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt * 60));
            int mask = ~(1 << gameObject.layer);
            for (int i = 0; i < steps; i++)
            {
                var next = pose.Advance(throttle, steer, dt / steps, start.x, start.z, finish.z);
                var delta = new Vector3(next.X - pose.X, 0, next.Z - pose.Z);
                if (delta.sqrMagnitude == 0) break;
                var rotation = Quaternion.Euler(0, next.Heading, 0);
                var center = transform.position + rotation * hull.center;
                var half = hull.size * .5f;
                if (Physics.CheckBox(center, half, rotation, mask, QueryTriggerInteraction.Ignore) ||
                    Physics.BoxCast(center, half, delta.normalized, rotation, delta.magnitude, mask, QueryTriggerInteraction.Ignore))
                    break;
                transform.SetPositionAndRotation(transform.position + delta, rotation);
                pose = next;
            }
        }
    }
}
#endif

