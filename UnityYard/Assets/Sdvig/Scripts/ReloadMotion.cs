using UnityEngine;

namespace Sdvig.Yard
{
    // Presentation follows the authoritative action clock. All motion is relative
    // to each model's parent. The camera, stored aim and inventory stay untouched.
    internal sealed class ReloadMotion
    {
        readonly Transform model,insert,slide;
        readonly Vector3 center;
        readonly AudioSource speaker;
        readonly YardMix mix;
        readonly AudioClip cloth,release,seat,finish,draw,snap;
        readonly bool small,localAudio;
        float phase;
        bool playing,full,endAccents;
        const float DrawAt=.741f, SnapAt=.873f;
        public float Weight {get;private set;}
        public float Phase=>phase;
        public float Lean=>Weight*(small?.39f:1f);
        public int Cycles {get;private set;}
        public int Cues {get;private set;}
        public float Displacement=>insert?insert.localPosition.magnitude:0;
        public bool Ready=>cloth && release && seat && finish && ((!slide && !localAudio) || (draw && snap));
        internal float SlideTravel=>slide?-slide.localPosition.x:0;
        internal bool IsShift=>slide;
        internal float GripError {get;set;}
        internal float ReachError {get;set;}

        public ReloadMotion(Transform model,AudioSource speaker,YardMix mix,ModelAudio bank)
        {
            this.model=model;this.speaker=speaker;this.mix=mix;
            foreach(Transform child in model)
            {
                if(!child.name.StartsWith("4/",System.StringComparison.Ordinal))continue;
                insert=child;
                center=child.GetComponent<MeshFilter>().sharedMesh.bounds.center;
                break;
            }
            small=model.name=="shift";
            // Victoria also uses the compact hand pose. Only Smena has this track.
            slide=model.Find("shift-slide");
            if(!speaker)return;
            localAudio=bank!=null;
            if(localAudio)
            {
                cloth=bank["Cloth"];
                release=bank["Out"];
                seat=bank["In"];
                finish=bank["Rustle"];
                draw=bank["Draw"];
                snap=bank["Snap"];
                return;
            }
            cloth=Resources.Load<AudioClip>("Range/Rustle");
            release=Resources.Load<AudioClip>("Range/Open");
            seat=Resources.Load<AudioClip>("Range/Close");
            finish=Resources.Load<AudioClip>("Range/Settle");
            if(slide)
            {
                draw=Resources.Load<AudioClip>("Range/ShiftDraw");
                snap=Resources.Load<AudioClip>("Range/ShiftSnap");
            }
        }

        public void Advance(float remaining,float seconds,float lag,bool muted,bool empty)
        {
            if(remaining<=0)
            {
                if(playing && insert)insert.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                if(playing && slide)slide.localPosition=Vector3.zero;
                playing=full=false;Weight=phase=0;
                return;
            }
            float t=Mathf.Clamp01(1-(remaining-Mathf.Clamp(lag,0,.05f))/Mathf.Max(.01f,seconds));
            // A reconnect may first reveal the action halfway through. Do not replay its opening.
            float last=playing?phase:Mathf.Max(0,t-.055f);
            if(!playing)
            {
                playing=true;
                full=slide && empty;
                endAccents=full || (localAudio && empty);
                Cycles++;
            }
            phase=Mathf.Max(t,last);
            if(full)slide.localPosition=Vector3.left*(.44f*Ease(DrawAt,.807f)*(1-Ease(.83f,SnapAt)));
            void Cue(float at,AudioClip sound,float gain)
            {
                if(last>=at || phase<at)return;
                Cues++;
                if(!muted && sound && mix.Effects>0)speaker.PlayOneShot(sound,mix.Effects*gain);
            }
            if(speaker)
            {
                Cue(.054f,cloth,localAudio?.85f:.16f);
                Cue(.237f,release,localAudio?.85f:.32f);
                if(localAudio)Cue(full?.393f:.461f,finish,.78f);
                Cue(full?.576f:.683f,seat,localAudio?.85f:.408f);
                if(endAccents)
                {
                    Cue(full?DrawAt:.788f,draw,localAudio?.85f:.35f);
                    Cue(full?SnapAt:.913f,snap,localAudio?.85f:.48f);
                }
                else if(!localAudio)Cue(.839f,finish,.248f);
            }
            Weight=Ease(.005f,.208f)*(1-Ease(full?.87f:.788f,.99f));
        }

        float Ease(float from,float to)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,phase));
        float Beat(float start,float mid,float end)=>Ease(start,mid)*(1-Ease(mid,end));
        public void Apply(float swing,float bob,float extraHeight)
        {
            if(!playing)return;
            float drift=Ease(.17f,.55f);
            float lift=Beat(.07f,.18f,.36f);
            float settle=full?Beat(.53f,.59f,.663f):Beat(.635f,.697f,.773f);
            float sway=Beat(.27f,.47f,.678f);
            float leave=Beat(.765f,.82f,.974f);
            // A shallow three-quarter pose. Pivot at the model centre instead of
            // rotating the whole mesh about its far endpoint near the camera.
            Vector3 anchor=slide?new Vector3(.085f,.039f,.483f):
                small?new Vector3(.138f,-.012f,.445f):new Vector3(.203f,.017f,.534f);
            anchor+=new Vector3(.011f*lift+.017f*sway-.016f*settle-.018f*leave,
                .021f*lift-.009f*drift+.017f*settle-.013f*leave+.32f*bob,
                -.021f*lift+.015f*drift+.021f*leave-.012f*settle);
            var turn=Quaternion.Euler(-15f-5f*drift-3f*settle,-114.5f-3.5f*sway+7.5f*leave,
                12f+4f*lift-2.7f*drift+2.8f*settle-.8f*swing);
            if(full)
            {
                float show=Ease(.55f,.729f)*(1-Ease(.864f,.965f));
                float accent=Beat(.842f,SnapAt,.931f);
                anchor+=new Vector3(-.054f*show,.013f*show+.008f*accent,-.002f*show);
                turn=Quaternion.Slerp(turn,Quaternion.Euler(-12,-152,22+4*accent),show);
            }
            model.SetLocalPositionAndRotation(Vector3.Lerp(model.localPosition,anchor,Weight),
                Quaternion.Slerp(model.localRotation,turn,Weight));
            // Hide the exchange below the frame even with a taller overlay lens.
            MoveInsert(2.34f+3.3f*extraHeight);
        }

        // Movement is smaller in world space so the model stays near the torso.
        public void Observe(Vector3 hold,float low)
        {
            var rest=Quaternion.Euler(10,-90,0);
            float amount=Weight*(1-.83f*low);
            float dip=Beat(.25f,.46f,.68f);
            model.SetLocalPositionAndRotation(hold+new Vector3(-.046f,.06f-.047f*dip,.04f)*amount,
                Quaternion.Slerp(rest,Quaternion.Euler(-14,-111,10-8*dip),amount));
            if(playing)MoveInsert(1.75f);
        }

        void MoveInsert(float depth)
        {
            if(!insert)return;
            if(model.name=="compact" && insert.name=="4/magazine")
            {
                float drop=Ease(.215f,.345f)-Ease(.535f,.735f);
                float sweep=Beat(.345f,.49f,.65f);
                var angle=Quaternion.Euler(0,12*sweep,-16*sweep);
                var offset=new Vector3(-.10f*drop-1.10f*sweep,-1.29f*drop-.79f*sweep,.57f*sweep);
                insert.SetLocalPositionAndRotation(center+offset-angle*center,angle);
                return;
            }
            if(slide)
            {
                float outTime=Ease(.222f,full?.368f:.425f);
                float inTime=Ease(full?.397f:.48f,full?.584f:.691f);
                var drop=outTime-inTime;
                var sweep=Beat(.26f,full?.406f:.492f,full?.552f:.649f);
                var angle=Quaternion.Euler(-9*sweep,17*sweep,-6*sweep);
                var offset=new Vector3(-.12f*drop,-depth*drop,.49f*sweep);
                insert.SetLocalPositionAndRotation(center+offset-angle*center,angle);
                return;
            }
            // The outgoing and incoming arcs must read as two distinct gestures.
            float outSide=Ease(.252f,.465f);
            float inSide=Ease(.487f,.695f);
            float low=outSide-inSide;
            float travel=Ease(.246f,.454f)-Ease(.505f,.689f);
            float incoming=Beat(.426f,.53f,.68f);
            var arc=Quaternion.Euler(-12f*low+7f*incoming,19f*low-22f*incoming,-11f*travel+9f*incoming);
            Vector3 off=new Vector3(-.13f*low+.13f*incoming,-depth*travel,.53f*low+.31f*incoming);
            insert.SetLocalPositionAndRotation(center+off-arc*center,arc);
        }

        public Vector3 RightWrist(Vector3 rest)
        {
            if(small)return rest;
            return Vector3.Lerp(rest,model.TransformPoint(new Vector3(-1.53f,-.839f,.083f)),Weight);
        }

        public Vector3 LeftWrist(Vector3 rest)
        {
            if(slide)
            {
                var low=insert.TransformPoint(new Vector3(-.76f,-1.23f,.32f));
                float follow=Ease(.043f,.215f)*(1-Ease(full?.593f:.714f,full?.733f:.921f));
                var wrist=Vector3.Lerp(rest,low,follow);
                if(!full)return wrist;
                float touch=Ease(.592f,DrawAt)*(1-Ease(.838f,.972f));
                var high=slide.TransformPoint(new Vector3(-.55f,-.116f,.675f));
                float arcOut=Beat(.59f,.663f,.742f)+Beat(.837f,.899f,.975f);
                return Vector3.Lerp(wrist,high,touch)+model.TransformVector(Vector3.forward*(.32f*arcOut));
            }
            float reach=Ease(.054f,.217f)*(1-Ease(.734f,.905f));
            if(reach<=0)return rest;
            if(model.name=="compact" && insert && insert.name=="4/magazine")
                return Vector3.Lerp(rest,insert.TransformPoint(center+new Vector3(-.65f,-.40f,.25f)),reach);
            var grip=insert?insert.TransformPoint(center+new Vector3(-.4f,-.024f,.336f)):
                model.TransformPoint(new Vector3(-.69f,-.71f,.22f));
            Vector3 arc=new Vector3(-.045f*Beat(.06f,.146f,.224f)-.061f*Beat(.72f,.811f,.914f),
                -.029f*Beat(.07f,.168f,.228f)-.037f*Beat(.738f,.808f,.914f),0);
            if(!insert)arc+=new Vector3(-.094f,-.21f,-.064f)*Beat(.23f,.46f,.688f);
            return Vector3.Lerp(rest,grip,reach)+model.parent.TransformVector(arc);
        }
    }
}
