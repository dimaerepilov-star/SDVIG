#if UNITY_EDITOR || SDVIG_LAB
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed class SettlementCombatView : MonoBehaviour
    {
        public Transform rig;
        public bool firstPerson;
        public AudioClip shot;
        AudioClip reloadStart, reloadEnd;
        AudioSource speaker;
        ReloadMotion motion;
        ArmPose arms;
        Transform leftHand, rightHand;
        Vector3 restPosition;
        Quaternion restRotation;
        float kick, duration, remaining;
        public float Pitch { get; set; }
        public float ReloadPhase => motion.Phase;
        public float Kick => kick;

        void Awake()
        {
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            speaker = gameObject.AddComponent<AudioSource>();
            speaker.spatialBlend = firstPerson ? 0 : 1;
            speaker.rolloffMode = AudioRolloffMode.Linear;
            speaker.maxDistance = 60;
            reloadStart = Resources.Load<AudioClip>("Range/Open");
            reloadEnd = Resources.Load<AudioClip>("Range/Close");
            motion = new ReloadMotion(transform, null, default, null);
            arms = new ArmPose(rig);
            leftHand = rig.Find("Root/LeftArm/LeftForeArm/LeftHand");
            rightHand = rig.Find("Root/RightArm/RightForeArm/RightHand");
        }

        public string Present(string kind, float seconds)
        {
            AudioClip clip;
            switch (kind)
            {
                case "shot":
                    kick = 1;
                    clip = shot;
                    break;
                case "reloadStart":
                    remaining = duration = seconds;
                    clip = reloadStart;
                    break;
                case "reloadEnd":
                    remaining = duration = 0;
                    clip = reloadEnd;
                    break;
                default: return "";
            }
            if (clip) speaker.PlayOneShot(clip, firstPerson ? .245f : .17f);
            return clip ? clip.name : "";
        }

        void LateUpdate()
        {
            transform.SetLocalPositionAndRotation(restPosition, restRotation);
            motion.Advance(remaining, duration, 0, true, false);
            if (firstPerson) motion.Apply(0, 0, 0);
            else motion.Observe(restPosition, 0);
            var rotation = Quaternion.Euler((firstPerson ? 0 : Pitch) - 7 * kick, 0, 0);
            transform.localRotation = rotation * transform.localRotation;
            if (kick > 0) transform.localPosition += Vector3.back * (.028f * kick);
            arms.Hold(transform, firstPerson: firstPerson, reloading: motion,
                support: new Vector3(.735f,-.065f,.52f), grip: new Vector3(-1.97f,-.425f,-.21f));
            var grip = transform.rotation * Quaternion.Euler(0,90,0);
            if (leftHand) leftHand.rotation = grip * Quaternion.Euler(0,90*(1-motion.Weight),Mathf.Lerp(76,8,motion.Weight)) *
                Quaternion.Euler(-90,0,0);
            if (rightHand) rightHand.rotation = grip * Quaternion.Euler(-84,0,0);
            remaining = Mathf.Max(0, remaining - Time.unscaledDeltaTime);
            kick = Mathf.MoveTowards(kick, 0, Time.unscaledDeltaTime * 7);
        }
    }
}
#endif
