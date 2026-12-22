using System;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class SectorView
    {
        AudioSource voice;

        // Rendered sector meshes have no physics colliders. Test the same oriented
        // blocks that arrived with the scene, even outside a streamed render cell.
        bool VoiceBlocked(Vector3 from,Vector3 to,int[] open)
        {
            Vector3 delta=to-from;
            float distance=delta.magnitude;
            foreach(var b in site.blocks)
            {
                if(b.y>Mathf.Max(from.y,to.y) || b.y+b.h<Mathf.Min(from.y,to.y) ||
                    b.gate!=0 && Array.IndexOf(open,b.gate)>=0)continue;
                Vector3 center=b.Pos+Vector3.up*(b.h*.5f);
                var local=Quaternion.Inverse(SectorGeometry.Turn(b.angle));
                var box=new Bounds(Vector3.zero,new Vector3(b.w,b.h,b.d));
                if(box.IntersectRay(new Ray(local*(from-center),local*delta),out float entry) && entry<distance)return true;
            }
            if(site.district?.decks!=null && Mathf.Abs(delta.y)>.001f)
                foreach(var deck in site.district.decks)
                {
                    float t=(deck.y-from.y)/delta.y;
                    if(t>0 && t<1 && deck.Contains(from.x+t*delta.x,-from.z-t*delta.z))return true;
                }
            return false;
        }

        internal bool HearVoice(Target speaker,Actor listener,int[] open,bool muted,out bool played)
        {
            played=false;
            var ears=listener.Pos+Vector3.up*(listener.stance==2?.44f:listener.stance==1?1.13f:1.55f);
            var mouth=speaker.Pos;
            if(speaker.rival.mode is "cover" or "rest" or "flinch")mouth.y-=.42f;
            if((ears-mouth).sqrMagnitude>=16*16 || VoiceBlocked(ears,mouth,open))return false;
            // Captions remain available with muted effects or a missing clip.
            if(muted || walk.Mix.Silent || walk.Mix.Effects<=0)return true;
            var clip=Resources.Load<AudioClip>("PatrolVoice/"+speaker.rival.reaction);
            if(!clip)return true;
            if(!voice)
            {
                voice=CampaignLibrary.Root(root,"Голос патруля").gameObject.AddComponent<AudioSource>();
                voice.playOnAwake=false;
                voice.spatialBlend=1;
                voice.rolloffMode=AudioRolloffMode.Linear;
                voice.minDistance=2;
                voice.maxDistance=16;
                voice.dopplerLevel=0;
            }
            voice.transform.position=mouth;
            voice.clip=clip;
            voice.volume=.83f*walk.Mix.Effects;
            voice.pitch=.93f+.035f*(speaker.id%4);
            voice.Play();
            played=true;
            return true;
        }
    }
}
