using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class SectorView
    {
        Transform cargo,canopy;
        Flight flight;
        float landedAt;
        void FlightUpdate(Flight next)
        {
            if(next==null || next.duration<=0)
            {
                if(flight!=null)cargo.gameObject.SetActive(false);
                flight=null;
                return;
            }
            if(!cargo)BuildDrop();
            if(next.box==0 && (flight==null || flight.box!=0))
            {
                if(!cargo.gameObject.activeSelf)cargo.gameObject.SetActive(true);
                sail.time=Mathf.Clamp(next.duration-next.left,0,sail.clip.length-.05f);
                sail.Play();
            }
            if(next.box>0 && flight is {box:0})
            {
                landedAt=Time.unscaledTime;
                walk.Mix.Touchdown(landingSound);
            }
            else if(flight==null || next.box==0)landedAt=-10;
            flight=next;
            if(!cargo.gameObject.activeSelf)cargo.gameObject.SetActive(true);
            AnimateDrop();
        }

        // Reconstruct from the server clock. A late observer sees the same height
        // and a paused connection cannot make a second lootable container.
        void AnimateDrop()
        {
            float left=flight.box==0?Mathf.Max(0,flight.left-Mathf.Min(.4f,Time.unscaledTime-receivedAt)):0;
            float t=left/flight.duration;
            float sway=Mathf.SmoothStep(0,1,Mathf.Min(1,left*.8f));
            float phase=(flight.duration-left)*1.21f;
            float touchdown=Time.unscaledTime-landedAt;
            sail.volume=walk.Mix.Silent?0:walk.Mix.Environment*.34f;
            var wind=new Vector3(t*7.7f+sway*.79f*Mathf.Sin(phase),t*51.5f,-3.6f*t+sway*.38f*Mathf.Cos(phase));
            if(touchdown<.32f)wind.y+=.078f*Mathf.Sin(touchdown*9.817f);
            cargo.SetPositionAndRotation(flight.Pos+wind,
                Quaternion.Euler(sway*3.1f*Mathf.Cos(phase),18+22*t,sway*5.2f*Mathf.Sin(phase)));
            bool show=flight.box==0 || touchdown<1.6f;
            if(canopy.gameObject.activeSelf!=show)canopy.gameObject.SetActive(show);
            if(!show)return;
            float fold=flight.box==0?0:Mathf.SmoothStep(0,1,touchdown/1.6f);
            canopy.localPosition=new Vector3(fold*1.14f,1.14f-fold*.91f,fold*1.54f);
            canopy.localRotation=Quaternion.Euler(1.7f*sway*Mathf.Cos(phase)+fold*12,0,-2.1f*sway*Mathf.Sin(phase));
            canopy.localScale=new Vector3(1-.82f*fold,1-.99f*fold,1-.86f*fold);
        }

        AudioSource landingSound,sail;
        AudioSource Spatial(float near,float far)
        {
            var source=cargo.gameObject.AddComponent<AudioSource>();
            source.playOnAwake=false;
            source.spatialBlend=1;
            source.rolloffMode=AudioRolloffMode.Linear;
            source.dopplerLevel=.12f;
            source.minDistance=near;
            source.maxDistance=far;
            return source;
        }
        void BuildDrop()
        {
            cargo=CampaignLibrary.Root(root,"Эйрдроп");
            landingSound=Spatial(3,42);
            sail=Spatial(8,78);
            sail.clip=Resources.Load<AudioClip>("Foley/Canopy/Canopy-01");
            var crate=new SectorGeometry(art,cargo,meshes,walk.lettering);
            // Slatted skid, sheet-metal cases, waterproof cover and two tension bands.
            for(int i=-1;i<=1;i++)crate.Box("GloveGrip",i*.59f,.064f,0,.15f,.127f,1.24f);
            for(int i=-2;i<=2;i++)crate.Box("Crate",0,.159f,i*.245f,1.62f,.068f,.228f);
            for(int n=0;n<2;n++)
            {
                float y=.391f+n*.4f;
                crate.Box(n==0?"KitCanvas":"BagCanvas",0,y,0,1.5f,.39f,1.12f);
                crate.Box("BagHardware",0,y+.142f,0,1.54f,.05f,1.163f);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    crate.Box("Ink",0,y+.003f,sign*.563f,.29f,.119f,.035f);
                    crate.Box("LightSteel",0,y+.017f,sign*.588f,.21f,.036f,.037f);
                    for(int i=-1;i<=1;i++)crate.Box("KitFold",sign*.754f,y,i*.24f,.033f,.246f,.063f);
                }
            }
            crate.Box("KitOrange",0,1.034f,0,1.57f,.155f,1.185f);
            for(int side=-1;side<=1;side+=2)
            {
                crate.Box("BagWebbing",side*.532f,.645f,0,.103f,1.03f,1.228f);
                crate.Box("BagTape",side*.532f,.65f,0,.057f,1.04f,1.239f);
                crate.Box("BagWebbing",0,.647f,side*.37f,1.607f,1.012f,.106f);
                crate.Box("Cream",0,.662f,side*.37f,1.614f,1.001f,.045f);
                crate.Box("Rust",0,.959f,.589f*side,1.043f,.074f,.013f);
                crate.Sign("А-17",new Vector3(0,.789f,.611f*side),.471f,.18f,Quaternion.Euler(0,side>0?180:0,0),"Iron");
                for(int end=-1;end<=1;end+=2)
                {
                    crate.Box("Iron",side*.532f,.66f,end*.621f,.15f,.149f,.03f);
                    crate.Box("JacketTape",side*.532f,.66f,end*.639f,.097f,.037f,.024f);
                }
            }
            crate.Flush("Груз на поддоне");
            canopy=CampaignLibrary.Root(cargo,"Парашют");
            var fabric=new SectorGeometry(art,canopy,meshes,walk.lettering);
            const int panels=16,rings=7,pleats=4;
            Vector3 Dome(int i,int j)
            {
                float a=i*Mathf.PI*2/(panels*pleats);
                float b=.066f+j*1.474f/rings;
                float bulge=Mathf.Sin((i%pleats)*Mathf.PI/pleats);
                float r=(3.61f+.164f*bulge)*Mathf.Sin(b);
                return new Vector3(Mathf.Cos(a)*r,5.74f+2.25f*Mathf.Cos(b)+.117f*bulge*Mathf.Sin(b),Mathf.Sin(a)*r);
            }
            for(int i=0;i<panels*pleats;i++)
            {
                string color=(i/pleats)%4<2?"KitOrange":"Cream";
                for(int j=0;j<rings;j++)
                {
                    var a=Dome(i,j);var b=Dome(i+1,j);var c=Dome(i+1,j+1);var d=Dome(i,j+1);
                    string paint=j==rings-1?"Red":color;
                    fabric.Triangle(paint,a,b,c);fabric.Triangle(paint,a,c,d);
                    fabric.Triangle(paint,a,b,c,true);fabric.Triangle(paint,a,c,d,true);
                    if(i%pleats==0)fabric.Rail("JacketTape",a,d,.023f);
                }
                if(i%pleats!=0)continue;
                var rim=Dome(i,rings);
                float angle=Mathf.Floor(i/(pleats*4))*Mathf.PI/2+Mathf.PI/4;
                var riser=new Vector3(Mathf.Sign(Mathf.Cos(angle))*.532f,0,Mathf.Sign(Mathf.Sin(angle))*.37f);
                var joint=Vector3.up*1.21f+1.54f*riser;
                fabric.Rail("BagWebbing",rim,joint,.034f);
                if(i%(pleats*4)==0)fabric.Rail("BagWebbing",joint,riser,.044f);
            }
            fabric.Flush("Купол и стропы");
        }
    }
}
