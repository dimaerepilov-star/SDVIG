using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        int planSeed;
        BoxCollider[] footprints;
        readonly Vector2[] crewPins=new Vector2[4];

        // Separate overlapping badges without moving the actual survey point.
        Vector2 Separate(Vector2 origin,int count,float size)
        {
            for(int i=0;i<count;i++)
            {
                var delta=origin-crewPins[i];
                if(delta.sqrMagnitude>=size*size)continue;
                float angle=Mathf.Atan2(delta.y,delta.x);
                for(float radius=size*.72f;radius<1.6f*size;radius+=.42f*size)
                for(int k=0;k<8;k++)
                {
                    float a=angle+(k%2==0?-1:1)*((k+1)/2)*Mathf.PI/4;
                    var point=origin+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius;
                    if(point.x<589 || point.x>1035 || point.y<155 || point.y>506) continue;
                    bool clear=true;
                    for(int j=0;j<count;j++)
                        if((point-crewPins[j]).sqrMagnitude<size*size){clear=false;break;}
                    if(clear)return point;
                }
                break;
            }
            return origin;
        }

        void DrawShiftPlan()
        {
            if (planSeed!=walk.Seed)
            {
                planSeed=walk.Seed;
                footprints=(walk.West?walk.west:walk.east).root.GetComponentsInChildren<BoxCollider>(true);
            }
            Text(578,92,225,38,"Двор "+walk.Seed,22,Paper);
            Text(803,92,243,38,Playing?"На смене   "+state.team.Length+" / 4":"Одиночная смена",16,Amber,TextAnchor.MiddleRight);
            const float size=6.9f;
            float side=walk.West?-1:1;
            Vector2 Project(float x,float z) => new Vector2(812+x*size,464-z*size);
            var map=new Rect(578,140,468,376);
            Fill(map,Recess);
            Color floor=new Color(.144f,.202f,.18f);
            Color pavement=new Color(.206f,.267f,.225f);
            Color wall=new Color(.61f,.67f,.60f);
            void Floor(float x,float z,float w,float h,Color c)
            {
                var a=Project(x*side,z);
                Fill(new Rect(a.x-w*size/2,a.y-h*size/2,w*size,h*size),c);
            }
            Floor(0,8.35f,54,27.3f,floor);
            Floor(-10.45f,23,13.1f,2,floor);
            Floor(0,26.5f,18,9,floor);
            Floor(.5f,37,17,12,pavement);
            Floor(15.7f,walk.West?27:26.5f,13.4f,walk.West?10:9,pavement);
            if(walk.West) Floor(18,38,18,12,pavement);
            Floor(0,13,6.35f,36,new Color(.19f,.247f,.21f));
            for(int i=0;i<8;i++) Floor(0,2.4f+3.4f*i,.18f,1.52f,Rim);
            void Rotate(float angle,Vector2 p)
            {
                GUI.matrix=GUI.matrix*Matrix4x4.TRS(p,Quaternion.Euler(0,0,angle),Vector3.one)*Matrix4x4.Translate(-p);
            }
            if(Event.current.type==EventType.Repaint) foreach(var shape in footprints)
            {
                var bounds=shape.bounds;
                if(bounds.min.y>1.3f || bounds.max.y<.34f) continue;
                float w=shape.size.x*size,h=shape.size.z*size;
                if(w<1.6f && h<1.6f) continue;
                var p=Project(bounds.center.x,bounds.center.z);
                bool barrier=(w>11 || h>11) && (w<5 || h<5);
                var matrix=GUI.matrix;
                float angle=shape.transform.eulerAngles.y;
                if(Mathf.Abs(angle)>.1f) Rotate(angle,p);
                Fill(new Rect(p.x-w/2,p.y-h/2,Mathf.Max(2,w),Mathf.Max(2,h)),barrier?wall:Rim);
                GUI.matrix=matrix;
            }
            float labelX=812-120*side;
            Text(labelX-60,155,120,24,"ЦЕХ",14,Faint,TextAnchor.MiddleCenter);
            Fill(new Rect(Mathf.Min(812-24*side,labelX),177,96,1.3f),Rim);
            if(walk.West) Text(637,184,100,25,"ПРИЁМКА",12,Faint,TextAnchor.MiddleCenter);
            for (int id=0;id<=3;id++)
            {
                var s=YardStation.At(id,walk.West);
                var p=Project(s.X,s.Z);
                float dx=id==0?-35*side:id==1?-18*side:id==2?-16*side:0;
                float dy=id==3?-18:id==1?-13:0;
                int w=id==0?49:29;
                var r=new Rect(p.x+dx-w/2f,p.y+dy-12,w,24);
                Color tint=id==0?Faint:walk.Job.lines[id-1].Running?Good:id==selected?Gold:Amber;
                Fill(new Rect(r.x-2,r.y-2,r.width+4,r.height+4),Recess);
                Fill(r,tint);
                Text(r.x,r.y,r.width,r.height,id==0?"КПП":"0"+id,15,Recess,TextAnchor.MiddleCenter);
                if(id>0 && GUI.Button(r,GUIContent.none,GUIStyle.none)) SelectLine(id);
            }

            int placed=0;
            void Pin(Vector3 position,float angle,Color color,bool local)
            {
                if(Event.current.type!=EventType.Repaint) return;
                var origin=Project(position.x,position.z);
                var p=Separate(origin,placed,23);
                crewPins[placed++]=p;
                var matrix=GUI.matrix;
                if(p!=origin)
                {
                    Vector2 delta=p-origin;
                    Rotate(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,origin);
                    Fill(new Rect(origin.x,origin.y-1,delta.magnitude,2),color);
                    GUI.matrix=matrix;
                }
                Rotate(angle,p);
                for(int i=0;i<6;i++) Fill(new Rect(p.x-i,p.y-16+i,1+2*i,1.4f),color);
                GUI.matrix=matrix;
                Fill(new Rect(p.x-8,p.y-8,16,16),local?Paper:Recess);
                Fill(new Rect(p.x-6,p.y-6,12,12),color);
                if(local) Fill(new Rect(p.x-2,p.y-2,4,4),Recess);
            }
            void Legend(int index,Color color,string name,string area)
            {
                float x=578+(index%2)*237,y=528+(index/2)*31;
                Fill(new Rect(x,y+8,11,11),color);
                Text(x+21,y,129,26,name,name.Length>12?12:15,Paper);
                Text(x+148,y,82,26,area,13,Faint,TextAnchor.MiddleRight);
            }
            if (!Playing)
            {
                var color=YardAvatar.Vest(1);
                Pin(walk.PlayerPosition,walk.Facing,color,true);
                Legend(0,color,"Вы",Station==0?"КПП":Station>0?"Линия 0"+Station:"");
                Text(578,559,467,27,"1, 2, 3   Выбрать линию       Tab   Вернуться во двор",15,Faint);
                return;
            }
            Pin(own.Position,heading,YardAvatar.Vest(own.Uniform),true);
            int index=0;
            foreach(var member in state.team)
            {
                if(member.zone!=LocalYard)Legend(index++,Faint,member.name,RemoteArea(member.zone));
                else foreach(var actor in crew)
                {
                    if(actor.Id!=member.id)continue;
                    Color color=YardAvatar.Vest(actor.Uniform);
                    if(actor!=own)Pin(actor.Position,actor.Bearing,color,false);
                    Legend(index++,color,actor==own?"Вы":member.name,actor.Area);
                }
            }
        }
    }
}
