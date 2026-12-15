using UnityEngine;

namespace Sdvig.Yard
{
    // Only the eye camera sees these skinned meshes. The world body still casts its own shadow.
    [RequireComponent(typeof(Camera))]
    public sealed class YardHands : MonoBehaviour
    {
        public Animator rig;
        public SkinnedMeshRenderer sleeves, gloves;
        string motion;
        float duration;
        Camera overlay;
        Vector3 seated;
        internal float ExtraHeight {get;private set;}
        int width, height;

        void FitView()
        {
            if (Screen.width==width && Screen.height==height) return;
            width=Screen.width;
            height=Screen.height;
            if (!overlay) overlay=GetComponent<Camera>();
            // Keep the glove inside the frame on narrower displays without changing the world lens.
            float expand=Mathf.Clamp((16f/9f)*height/Mathf.Max(width,1),1,1.8f);
            overlay.fieldOfView=2*Mathf.Atan(Mathf.Tan(27f*Mathf.Deg2Rad)*expand)*Mathf.Rad2Deg;
            ExtraHeight=expand-1;
            seated=Vector3.down*(1.51f+.217f*ExtraHeight);
        }

        public void Show(bool visible, string state = null, bool jacket = false, float lean=0,float cycles=0)
        {
            if (gameObject.activeSelf != visible)
            {
                motion = null;
                gameObject.SetActive(visible);
            }
            if (!visible) return;
            FitView();
            // The first-person mesh has no torso, so supply its shoulder motion here.
            rig.transform.localPosition=seated+new Vector3(.036f,-.015f+.115f*ExtraHeight,.204f)*lean;
            if (sleeves.enabled != jacket) sleeves.enabled = jacket;
            state ??= "idle";
            if(state!=motion)duration=YardGait.Metres(state)>0?YardGait.Duration(rig,state):0;
            rig.speed=duration>0?Mathf.Clamp(cycles*duration,.18f,2.1f):1;
            if (state == motion) return;
            if (motion == null) rig.Play("Base Layer." + state, 0, 0f);
            else rig.CrossFadeInFixedTime("Base Layer." + state, .13f, 0);
            motion = state;
        }
    }
}
