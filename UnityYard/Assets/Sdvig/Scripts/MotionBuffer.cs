using UnityEngine;

namespace Sdvig.Yard
{
    // At 30 Hz, keep a short history of controls the server has not yet echoed.
    // Only the camera uses the estimate. The avatar, prompts, cargo and server
    // positions remain authoritative. The cap stays inside the 0.36 m capsule.
    internal sealed class MotionBuffer
    {
        struct Sample { public int seq; public float at; public Vector3 direction; }
        readonly Sample[] inputs=new Sample[12];
        int sequence,zone,ack;
        float speed;
        Vector3 last;
        bool blocked;

        public void Clear()
        {
            zone=ack=sequence=0;
            speed=0;
            blocked=false;
            System.Array.Clear(inputs,0,inputs.Length);
        }

        public int Record(int area,float forward,float right,bool run,float yaw)
        {
            if(zone!=area || sequence==int.MaxValue){Clear();zone=area;}
            float s=Mathf.Sin(yaw),c=Mathf.Cos(yaw);
            var direction=new Vector3(s*forward+c*right,0,c*forward-s*right);
            var sample=new Sample {seq=++sequence,at=Time.unscaledTime,
                direction=Vector3.ClampMagnitude(direction,1)*(run?1.55f:1)};
            inputs[sequence%inputs.Length]=sample;
            return sequence;
        }

        public void Confirm(int area,int seen,float pace,Vector3 position)
        {
            if(zone!=area){Clear();zone=area;}
            if((position-last).sqrMagnitude>4f)ack=sequence;
            blocked=seen>0 && inputs[seen%inputs.Length].seq==seen &&
                inputs[seen%inputs.Length].direction.sqrMagnitude>.01f && (position-last).sqrMagnitude<.000001f;
            last=position;
            ack=Mathf.Max(ack,seen);
            speed=Mathf.Clamp(pace,0,8);
        }

        public Vector3 Pending()
        {
            if(blocked || ack>=sequence || speed<=0)return Vector3.zero;
            Vector3 offset=Vector3.zero;
            for(int i=sequence;i>ack && i>sequence-inputs.Length;i--)
            {
                var sample=inputs[i%inputs.Length];
                if(sample.seq!=i || Time.unscaledTime-sample.at>.32f)break;
                offset+=sample.direction;
            }
            return Vector3.ClampMagnitude(offset*(speed/30f),.22f);
        }
    }
}
