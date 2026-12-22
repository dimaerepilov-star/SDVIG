#if UNITY_EDITOR || SDVIG_LAB
using System;
using System.Globalization;
using UnityEngine;

namespace Sdvig.Yard
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class SettlementWalk : MonoBehaviour
    {
        public Camera eyes;
        public SettlementLive live;
        [SerializeField, Range(60,120)] float horizontalFov = 100;
        [SerializeField, Range(0,1)] float bob = .25f, tilt = .25f;
        float pitch, verticalSpeed;
        float gait, motion;
        Vector3 eyeBase, lastPosition;

        void Start()
        {
            eyeBase = eyes.transform.localPosition;
            lastPosition = transform.position;
            if (!live) return;
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-settlementFov");
            float requested = horizontalFov;
            if (index >= 0 && index + 1 < args.Length &&
                float.TryParse(args[index + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float value) &&
                !float.IsNaN(value) && !float.IsInfinity(value)) requested = value;
            ConfigureCamera(requested, Array.IndexOf(args, "-settlementNoBob") >= 0 ? 0 : bob,
                Array.IndexOf(args, "-settlementNoTilt") >= 0 ? 0 : tilt);
            Debug.Log(FormattableString.Invariant($"Settlement camera horizontal={horizontalFov:F2} vertical={eyes.fieldOfView:F4} aspect={eyes.aspect:F4} bob={bob:F2} tilt={tilt:F2}"));
        }

        public void ConfigureCamera(float horizontal, float bobStrength, float tiltStrength)
        {
            horizontalFov = Mathf.Clamp(horizontal, 60, 120);
            bob = Mathf.Clamp01(bobStrength);
            tilt = Mathf.Clamp01(tiltStrength);
            eyes.fieldOfView = 2 * Mathf.Atan(Mathf.Tan(horizontalFov * Mathf.Deg2Rad * .5f) * 9f / 16f) * Mathf.Rad2Deg;
        }
        public void LevelView()
        {
            pitch = 0;
            eyes.transform.localRotation = Quaternion.identity;
        }
        void Update()
        {
            bool focused = Application.isFocused;
            bool driving = live && live.Driving;
            if (focused && !driving && Input.GetMouseButton(1))
            {
                transform.Rotate(0, Input.GetAxis("Mouse X") * 2, 0);
                pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 2, -75, 75);
                eyes.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            }
            var direction = focused ? Vector3.ClampMagnitude(new Vector3(Input.GetAxisRaw("Horizontal"), 0,
                Input.GetAxisRaw("Vertical")), 1) : Vector3.zero;
            if (live)
            {
                live.Send(direction, transform.eulerAngles.y, pitch, focused && !driving && Input.GetMouseButtonDown(0),
                    focused && driving && Input.GetKey(KeyCode.Space));
                if (focused && !driving && Input.GetKeyDown(KeyCode.R)) live.Reload();
                if (focused && Input.GetKeyDown(KeyCode.E)) live.Interact();
            }
            else Walk(transform.TransformDirection(direction), Time.deltaTime);
        }

        void LateUpdate()
        {
            if (!live) return;
            if (live.Driving)
            {
                lastPosition = transform.position;
                eyes.transform.localPosition = eyeBase;
                eyes.transform.localRotation = Quaternion.identity;
                motion = 0;
                return;
            }
            Vector3 travel = transform.position - lastPosition;
            lastPosition = transform.position;
            float meters = new Vector2(travel.x, travel.z).magnitude;
            if (meters > 1) meters = 0;
            gait = Mathf.Repeat(gait + meters * 7.5f, 2 * Mathf.PI);
            motion = Mathf.MoveTowards(motion, Mathf.Clamp01(motion + meters * 3 - Time.deltaTime * 4), Time.deltaTime * 14);
            eyes.transform.localPosition = eyeBase + Vector3.up * (Mathf.Sin(gait * 2) * .065f * bob * motion);
            eyes.transform.localRotation = Quaternion.Euler(pitch, 0, Mathf.Sin(gait) * 3 * tilt * motion);
        }

        public void Walk(Vector3 direction, float dt)
        {
            var body = GetComponent<CharacterController>();
            verticalSpeed = body.isGrounded ? -1 : verticalSpeed + Physics.gravity.y * dt;
            body.Move((Vector3.ClampMagnitude(direction, 1) * 4.2f + Vector3.up * verticalSpeed) * dt);
        }
    }
}
#endif


