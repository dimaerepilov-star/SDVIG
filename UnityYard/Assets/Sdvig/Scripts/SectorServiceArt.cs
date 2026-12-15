using UnityEngine;
using static Sdvig.Yard.SectorGeometry;

namespace Sdvig.Yard
{
    internal sealed partial class SectorView
    {
        // The small parts sit on the floor. Keep them on their own renderers so the
        // existing site lifetime removes them immediately after a shared pickup.
        void ServicePart(Transform parent,string key)
        {
            void Ring(Vector3 center,float radius,float thickness,float height,string material,int count=20)
            {
                float width=2*(radius+thickness*.31f)*Mathf.Tan(Mathf.PI/count);
                for(int i=0;i<count;i++)
                {
                    var q=Turn(Mathf.PI*2*i/count);
                    g.Box(material,center+q*Vector3.forward*radius,width,height,thickness,q);
                }
            }
            if(key=="powerCell")
            {
                g.Box("Ink",0,.137f,0,.49f,.267f,.266f);
                g.Box("Slate",0,.27f,0,.513f,.053f,.292f);
                g.Box("Steel",0,.39f,0,.252f,.037f,.041f);
                for(int i=-1;i<=1;i+=2)
                {
                    g.Box("Iron",i*.112f,.34f,0,.028f,.105f,.041f);
                    g.Column(i<0?"Steel":"KitOrange",new Vector3(i*.185f,.292f,.074f),.045f,.031f,.024f);
                    g.Box("Stripe",0,.142f,i*.135f,.39f,.128f,.006f);
                    g.Box("Ink",-.146f,.139f,i*.14f,.058f,.014f,.005f);
                    g.Box("Ink",.146f,.139f,i*.14f,.058f,.014f,.005f);
                    g.Box("Ink",.146f,.139f,i*.14f,.014f,.058f,.005f);
                    for(int j=0;j<3;j++)
                        g.Box("Ink",new Vector3(.048f*(j-1),.142f,.14f*i),.024f,.09f,.005f,Quaternion.Euler(0,0,-29));
                }
            }
            else if(key=="airFilter")
            {
                g.Column("Ink",Vector3.zero,.26f,.125f,.125f);
                var center=Vector3.up*.218f;
                Ring(center,.123f,.019f,.396f,"Iron");
                Ring(center,.151f,.041f,.38f,"Tape");
                for(int j=0;j<26;j++)
                {
                    var q=Turn(Mathf.PI*2*j/26);
                    g.Box("JacketTape",center+q*Vector3.forward*.175f,.017f,.38f,.024f,q);
                }
                Ring(Vector3.up*.035f,.154f,.084f,.064f,"KitOrange");
                Ring(Vector3.up*.408f,.154f,.084f,.064f,"KitOrange");
            }
            else
            {
                var a=new Vector3(-.097f,.027f,-.062f);
                var b=new Vector3(.096f,.074f,.031f);
                Ring(a,.142f,.067f,.048f,"Ink");
                Ring(a+Vector3.up*.023f,.156f,.012f,.008f,"Steel");
                Ring(b,.125f,.061f,.047f,"Iron");
                Ring(b+Vector3.up*.023f,.139f,.012f,.008f,"Stripe");
            }
            g.Flush(key).transform.SetParent(parent,false);
        }

        void ServiceRooms()
        {
            // The pump house has two permanent tanks at the north stair.
            foreach(int side in new[]{-1,1})
            {
                string paint=side<0?"Blue":"Oxide";
                float x=72+side*5;
                g.Column("Iron",P(x,3.35f,14),.21f,.31f,.31f);
                g.Column(paint,P(x,3.55f,14),.34f,.134f,.134f);
                g.Box(paint,72+side*2.58f,3.89f,14,5.16f,.21f,.21f);
                g.Box(paint,P(72+side*2.58f,3.89f,14),5.16f,.21f,.21f,Quaternion.Euler(45,0,0));
                for(int j=0;j<4;j++)
                {
                    float post=72+side*(.66f+j*1.35f);
                    g.Box("Iron",post,4.07f,14,.082f,.4f,.115f);
                    g.Box("Steel",post,3.89f,14,.137f,.32f,.32f);
                }
                g.Box("Iron",x,2.44f,12.875f,.97f,.61f,.104f);
                g.Box(paint,x,2.44f,12.805f,.912f,.55f,.051f);
                for(int j=0;j<4;j++)
                    g.Box(j==3?"RunLamp":"Steel",x-.295f+j*.19f,2.43f,12.766f,.103f,.177f,.047f);
            }
            g.Box("Iron",72,3.9f,14,.54f,.5f,.5f);
            g.Sign("ГАЛЕРЕЯ",P(72,3.29f,13.89f),3.4f,.63f,Quaternion.Euler(0,180,0),"Green");
            // Dispatch wall with a process diagram, work tickets and two data trunks.
            var rotation=Quaternion.Euler(0,-90,0);
            var board=P(10.24f,1.66f,48.75f);
            void Plate(string key,float x,float y,float depth,float w,float h)=>
                g.Box(key,board+rotation*new Vector3(x,y,-depth),w,h,.036f,rotation);
            Plate("Iron",0,0,0,4.45f,1.55f);
            Plate("Slate",0,0,.026f,4.34f,1.45f);
            for(int j=0;j<3;j++)
            {
                float y=.399f-j*.391f;
                Plate("Steel",-1.92f,y,.057f,.188f,.153f);
                Plate(j==1?"Stripe":"Tape",-.71f,y,.058f,2.21f,.047f);
                for(int k=0;k<3;k++)Plate(j==k?"RunLamp":"Iron",-1.51f+k*.721f,y,.087f,.203f,.201f);
                Plate("Tape",.89f+j*.42f,.057f,.06f,.37f,.71f);
                for(int k=0;k<4;k++)Plate("Slate",.89f+j*.42f,.245f-.107f*k,.086f,k==3?.15f:.27f,.04f);
            }
            foreach(float z in new[]{46.17f,46.36f})
            {
                g.Box("Steel",10.247f,2.51f,z,.095f,4.94f,.082f);
                for(int j=0;j<4;j++)g.Box("Iron",10.244f,.42f+j*1.32f,z,.158f,.096f,.137f);
            }
            g.Sign("ДИСПЕТЧЕРСКАЯ",board+Vector3.up*1.077f,4.37f,.47f,rotation,"Blue");
            // Overhead trolley rails stay clear of both doors and the stair to the gallery.
            foreach(int side in new[]{-1,1})
            {
                float x=123+side*7.42f;
                g.Box("Iron",x,4.5f,46,.218f,.26f,23.42f);
                for(int j=0;j<6;j++)g.Box("Steel",x,4.728f,35.65f+j*4.12f,.32f,.57f,.228f);
            }
            g.Box("Stripe",123,4.185f,44,15.46f,.48f,.5f);
            for(int j=0;j<12;j++)
                g.Box("Iron",P(123+(j<6?-7.41f:4.83f)+(j%6)*.5f,4.185f,44),.242f,.495f,.524f,Quaternion.Euler(0,0,-23));
            g.Box("Iron",126,3.955f,44,1.16f,.4f,1.12f);
            g.Box("Oxide",126,3.704f,44,.923f,.337f,.835f);
            g.Box("Steel",126,3.255f,44,.103f,.62f,.117f);
            g.Box("Stripe",126,2.943f,44,.521f,.254f,.273f);
            g.Box("Iron",126,2.943f,44,.211f,.26f,.281f);
        }

        // Suspended ventilation and feeds share the roof batch. Stay above the
        // doors, trim to each polygonal bay and keep the service deck clear.
        void ServiceBeam(float left,float right,float z,int bay)
        {
            float span=right-left-.52f,x=(left+right)*.5f;
            if(span<5)return;
            bool plant=bay%2==0;
            g.Box(plant?"Steel":"Slate",x,4.35f,z,span,.36f,.42f);
            g.Box("Iron",x,4.18f,z,span,.044f,.47f);
            g.Box(plant?"Oxide":"Blue",x,4.03f,z,span,.116f,.116f);
            int hooks=Mathf.Max(2,Mathf.CeilToInt(span/3.6f));
            for(int j=0;j<=hooks;j++)
            {
                float post=left+.37f+(span-.22f)*j/hooks;
                g.Box("Iron",post,4.48f,z,.07f,.97f,.079f);
                g.Box("Iron",post,4.356f,z,.087f,.412f,.475f);
                g.Box("Steel",post,4.025f,z,.13f,.176f,.18f);
            }
            float vent=x+(plant?-1:1)*span*.29f;
            g.Box("Steel",vent,4.305f,z,1.56f,.594f,.69f);
            g.Box("Iron",vent,3.994f,z,1.37f,.049f,.6f);
            for(int j=-5;j<=5;j++)
                g.Box("Slate",P(vent+j*.114f,3.965f,z),.07f,.064f,.54f,Quaternion.Euler(0,0,26));
            for(int side=-1;side<=1;side+=2)
            {
                g.Box("Iron",vent+side*.735f,4.308f,z,.069f,.634f,.726f);
                g.Box("Stripe",vent-.466f,4.32f,z+side*.352f,.272f,.198f,.019f);
                for(int j=0;j<3;j++)
                    g.Box("Slate",vent+.175f,4.23f+j*.094f,z+side*.352f,.714f,.045f,.021f);
            }
        }
    }
}
