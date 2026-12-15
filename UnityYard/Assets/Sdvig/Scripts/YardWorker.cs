using UnityEngine;
using UnityEngine.Rendering;

namespace Sdvig.Yard
{
    // One loop has two footfalls. Worker walk/run were authored for the local
    // controller (1.75 and 4.7 m/s, 30 and 21 frames at 30 Hz). In locomotion.py
    // the crouched ankle traverses +/- .229 m. Crawl keeps the existing .51 m sound interval.
    internal struct YardGait
    {
        internal static float Metres(string state)=>state switch
        {
            "walk"=>1.75f,"run"=>4.7f*21/30,"sneak"=>4*.229f,"crawl"=>1.02f,_=>0
        };
        internal static float Duration(Animator rig,string name)
        {
            foreach(var clip in rig.runtimeAnimatorController.animationClips)
                if(clip.name==name)return clip.length;
            return 1;
        }
        float pending,filtered;
        internal float Speed {get;private set;}
        internal bool Running {get;private set;}
        internal void Advance(Vector3 travel,float dt)
        {
            travel.y=0;
            if(dt<=0 || dt>.25f || travel.sqrMagnitude>4){this=default;return;}
            // Integrate distance over a short window, including frames between
            // network snapshots. Never convert a teleport to a flurry of steps.
            pending+=travel.magnitude;
            float blend=1-Mathf.Exp(-dt/.055f);
            float portion=pending*blend;
            pending-=portion;
            filtered+=portion;
            float consumed=filtered*blend;
            filtered-=consumed;
            Speed=consumed/dt;
            Running=Speed>(Running?2.45f:2.9f);
        }
        internal float Cycles(string state)
        {
            float length=Metres(state);
            return length>0?Speed/length:0;
        }
    }

    // Geometry and movement clips are imported. The controller only selects states and paths.
    [RequireComponent(typeof(CharacterController))]
    public sealed class YardWorker : MonoBehaviour
    {
        public Animator body;
        public SkinnedMeshRenderer skin, foreman, jacket, backpack, overvest, dryCase, visor;
        public bool IsForeman => foreman.enabled;
        public Vector3[] route;
        CharacterController motor;
        int target;
        float wait;
        float wave;
        float blocked, fall;
        bool onShift = true;
        string motion;
        YardGait gait;
        float duration;
        internal bool Running=>gait.Running;
        internal float Cycles=>gait.Cycles(motion);

        internal void MatchTravel(Vector3 travel,float dt)
        {
            gait.Advance(travel,dt);
            body.speed=duration>0?Mathf.Clamp(Cycles*duration,.18f,2.1f):1;
        }

        public string Motion => motion;
        public CharacterController Motor => motor;
        public bool Visible
        {
            get => skin.shadowCastingMode != ShadowCastingMode.ShadowsOnly;
            set
            {
                if (Visible == value) return;
                var mode = value ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
                skin.shadowCastingMode = foreman.shadowCastingMode = jacket.shadowCastingMode = backpack.shadowCastingMode = mode;
                overvest.shadowCastingMode = dryCase.shadowCastingMode = visor.shadowCastingMode = mode;
            }
        }

        public void Equip(bool coat, bool bag, bool armored=false, bool pouch=false)
        {
            if (jacket.enabled != coat) jacket.enabled = coat;
            if (backpack.enabled != bag) backpack.enabled = bag;
            if (overvest.enabled != armored) overvest.enabled=armored;
            if (dryCase.enabled != pouch) dryCase.enabled=pouch;
        }

        public void SetForeman(bool enabled)
        {
            if (IsForeman==enabled && skin.enabled!=enabled) return;
            foreman.enabled=enabled;
            skin.enabled=!enabled;
        }

        void Awake()
        {
            motor = GetComponent<CharacterController>();
            body.applyRootMotion = false;
            body.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            wait = 10f;
        }

        public void TakeControl()
        {
            onShift = false;
            wave = 0f;
            Play("idle");
        }

        internal void Restart(bool west,bool controlled)
        {
            int side=west?-1:1;
            transform.SetPositionAndRotation(new Vector3(1.29f*side,.015f,6.45f),
                Quaternion.Euler(0,controlled?0:191*side,0));
            if (route.Length>0 && route[0].x*side<0)
                for(int i=0;i<route.Length;i++) route[i].x=-route[i].x;
            target=0;
            blocked=wave=fall=0;
            wait=10;
            onShift=!controlled;
            Play("idle");
        }

        public void Greet()
        {
            if (wave > 0) return;
            wave = 1.94f;
            wait = Mathf.Max(wait, 2.8f);
        }

        internal void Play(string state,float offset=0)
        {
            if (state == motion && offset==0) return;
            body.speed=1;
            duration=YardGait.Metres(state)>0?YardGait.Duration(body,state):0;
            float blend=offset>0?.043f:state is "jump" or "land"?.07f:
                state is "lie" or "rise" or "lower" or "stand" or "liefull" or "risefull"?.092f:.16f;
            body.CrossFadeInFixedTime("Base Layer." + state,blend,0,offset);
            motion = state;
        }

        public void Step(Vector3 velocity, Vector3 observer, float dt)
        {
            Vector3 face = velocity;
            float speed = velocity.magnitude;
            if (!onShift && speed > .1f) wave = 0f;
            if (wave > 0)
            {
                wave -= dt;
                velocity = Vector3.zero;
                face = observer - transform.position;
                Play("wave");
            }
            else Play(speed > 3 ? "run" : speed > .1f ? "walk" : "idle");

            face.y = 0;
            if (face.sqrMagnitude > .002f)
            {
                var wanted = Quaternion.LookRotation(face);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, wanted, dt * 370);
            }
            if (motor.enabled)
            {
                var before=transform.position;
                fall = motor.isGrounded || fall > -1f ? -2.8f : Mathf.Max(fall - 18f*dt,-25f);
                motor.Move((velocity + Vector3.up * fall) * dt);
                MatchTravel(transform.position-before,dt);
            }
        }

        public void Patrol(Vector3 observer, float dt)
        {
            var move = Vector3.zero;
            if (onShift && route != null && route.Length > 0)
            {
                var delta = route[target] - transform.position;
                delta.y = 0;
                var visitor = observer - transform.position;
                visitor.y = 0;
                if (wait > 0) wait -= dt;
                else if (delta.sqrMagnitude < .04f || blocked > 1)
                {
                    target = (target + 1) % route.Length;
                    wait = 2.9f;
                    blocked = 0;
                }
                else if (visitor.sqrMagnitude > 1.8f || Vector3.Dot(visitor, delta) < 0)
                    move = delta.normalized * 1.43f;
            }
            var prev = transform.position;
            Step(move, observer, dt);
            if (move.sqrMagnitude > 0 && Vector3.Distance(prev,transform.position) < dt * .12f)
                blocked += dt;
            else blocked = 0;
        }
    }
}
