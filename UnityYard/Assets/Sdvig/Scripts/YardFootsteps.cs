using UnityEngine;

namespace Sdvig.Yard
{
    // Use real travel rather than held keys. Walls, gestures and camera changes stay silent.
    [RequireComponent(typeof(CharacterController),typeof(AudioSource))]
    public sealed class YardFootsteps : MonoBehaviour
    {
        // -12 dB relative to the original footfalls, independently of other effects.
        internal const float Gain=.25118864f;
        public int Steps { get; private set; }
        CharacterController motor;
        AudioSource sound;
        Vector3 last;
        float distance;
        YardWorker worker;
        YardWalk walk;
        internal CampaignData.Sector Sector {get; set;}
        internal bool Networked { get; set; }

        void Awake()
        {
            walk=FindFirstObjectByType<YardWalk>();
            motor=GetComponent<CharacterController>();
            sound=GetComponent<AudioSource>();
            worker=GetComponent<YardWorker>();
            last=transform.position;
        }

        void LateUpdate()
        {
            Vector3 delta=transform.position-last;
            last=transform.position;
            delta.y=0;
            float metres=delta.magnitude;
            string motion=worker?worker.Motion:null;
            if (motion=="jump" || (!Networked && (!motor.enabled || !motor.isGrounded)) || metres>.65f)
            {
                distance=0;
                return;
            }
            if (metres<.0005f) return;
            bool fast=worker?motion=="run":metres>Time.deltaTime*4.7f;
            float stride=worker?YardGait.Metres(motion)*.5f:(fast?1.97f:1.43f);
            if(stride<=0){distance=0;return;}
            distance+=metres;
            if (distance<stride) return;
            distance%=stride;
            Steps++;
            if(!walk || walk.Mix.Steps<=0 || walk.Muted)return;
            var floor=Sector==null?YardMix.Yard(last,walk.West):YardMix.Field(Sector,last);
            sound.pitch=fast?1.025f:1f;
            walk.Mix.Footstep(sound,floor,Steps,motion=="crawl"?.175f:motion=="sneak"?.36f:fast?1f:.76f,motion=="crawl");
        }
    }
}
