using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    [Serializable] internal sealed class Camera03
    {
        public int horizontal=100,bob=25,roll=25;
        public int normal=100,free=100,aim=100,mini=100,iris=100,horizon=100,vehicle=100,vertical=100;
        public bool invertX,invertY;
        internal Camera03 Clone()=>(Camera03)MemberwiseClone();
        static bool Percent(int v)=>v>=1 && v<=500;
        internal bool Valid=>horizontal>=60 && horizontal<=120 && bob>=0 && bob<=100 && roll>=0 && roll<=100 &&
            Percent(normal) && Percent(free) && Percent(aim) && Percent(mini) && Percent(iris) && Percent(horizon) &&
            Percent(vehicle) && Percent(vertical);
        internal float VerticalFov=>2*Mathf.Atan(Mathf.Tan(horizontal*.5f*Mathf.Deg2Rad)*9f/16f)*Mathf.Rad2Deg;
        internal static Vector2 Read()=>new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"));
        internal static Vector2 Head(Vector2 delta,float pitch)=>new Vector2(Mathf.Clamp(delta.x,-100,100),
            Mathf.Clamp(delta.y,-82-pitch,82-pitch));
        internal Vector2 Delta(Vector2 raw,bool head,bool aiming,string optic,bool driving=false)
        {
            int factor=driving?vehicle:head?free:!aiming?normal:
                optic=="mini"?mini:optic=="iris"?iris:optic=="horizon"?horizon:aim;
            float gain=(aiming && !head && !driving?1f:2.1f)*factor*.01f;
            return new Vector2(raw.x*(invertX?-gain:gain),raw.y*(invertY?gain:-gain)*vertical*.01f);
        }
        internal Vector3 Bob(float stride,float swing)=>new Vector3(Mathf.Sin(stride)*.009f,
            -Mathf.Cos(stride*2)*.006f,0)*swing*(bob*.01f);
        internal float Roll(float stride,float swing)=>Mathf.Sin(stride)*2f*swing*(roll*.01f);
    }

    internal sealed partial class Campaign
    {
        internal Vector2 head03;
        bool Aim03=>Captures && !Busy && !HudConsumesInput && !Bindings.Held("freeLook") &&
            (proofAim || (!host.CampaignTesting || host.ui01Keys!=null) && Bindings.Held(KeyCode.Mouse1)) &&
            player.down<=0 && player.reload<=0;
        internal void Mouse03(Vector2 raw,bool free,bool aiming,Vector2 keys=default)
        {
            if(host.settings.Active || HudLayout.Editing || !Captures || HudConsumesInput)return;
            var delta=Bindings.Current.camera.Delta(raw,free,aiming,look?[3])+keys;
            if(free){head03=Camera03.Head(head03+delta,tilt);return;}
            head03=Vector2.zero;
            Look(yaw+delta.x,Mathf.Clamp(tilt+delta.y,-75,75));
        }
    }

    internal sealed partial class CampaignSettings
    {
        readonly Dictionary<string,string> cameraFields=new Dictionary<string,string>();
        void CameraOptions()
        {
            var c=Draft.camera;
            if(Matches(2,"resetCamera","Сбросить камеру и мышь"))
            {
                matches++;
                if(WideButton("resetCamera","Сбросить камеру и мышь"))
                    Ask("reset","Вернуть исходные параметры обзора и мыши?",()=>{
                        Draft.camera=new Camera03();cameraFields.Clear();dirty=true;
                    });
            }
            Number(2,"fov","Обзор по горизонтали · 16:9",c.horizontal,60,120,1,v=>c.horizontal=v,"°");
            Number(2,"bob","Покачивание при ходьбе",c.bob,0,100,5,v=>c.bob=v);
            Number(2,"roll","Наклон при ходьбе",c.roll,0,100,5,v=>c.roll=v);
            Option(2,"invertX","Инверсия X",State(c.invertX),()=>c.invertX=!c.invertX);
            Option(2,"invertY","Инверсия Y",State(c.invertY),()=>c.invertY=!c.invertY);
            Sensitivity("normal","Обычный обзор",c.normal,v=>c.normal=v);
            Sensitivity("vertical","Вертикальная чувствительность",c.vertical,v=>c.vertical=v);
            Sensitivity("free","Свободный взгляд",c.free,v=>c.free=v);
            Sensitivity("aim","Прицеливание без оптики",c.aim,v=>c.aim=v);
            Sensitivity("mini","Блик · 49°",c.mini,v=>c.mini=v);
            Sensitivity("iris","Открытый прицел · 44°",c.iris,v=>c.iris=v);
            Sensitivity("horizon","Меридиан · 25°",c.horizon,v=>c.horizon=v);
            Sensitivity("vehicle","Обзор в транспорте",c.vehicle,v=>c.vehicle=v);
        }

        void Sensitivity(string key,string title,int value,Action<int> set)
        {
            string id="mouse:"+key;
            if(!Matches(2,id,title,"Мышь чувствительность"))return;
            float w=Mathf.Min(bodyWidth*.34f,Mathf.Max(104*scale,textStyle.fontSize*4f));
            float labelWidth=bodyWidth-row-w-gap*2;
            float h=Height(title+" · %",labelWidth);
            Star(id,h);
            Text(new Rect(row+gap,top,labelWidth,h),title+" · %",ink);
            if(!cameraFields.TryGetValue(id,out string before) || GUI.GetNameOfFocusedControl()!=id)
                before=value.ToString();
            string next=Field(id,new Rect(bodyWidth-w,top,w,h),before,3);
            cameraFields[id]=next;
            if(next!=before && int.TryParse(next,out int n) && n>=1 && n<=500){set(n);dirty=true;}
            top+=h+gap;
            if(!int.TryParse(next,out int entered) || entered<1 || entered>500)
                Note("Введите от 1 до 500. Сохранится "+value+" %.");
        }
    }

    public sealed partial class YardCoop
    {
        Vector2 hubHead03;
        float hubStride03;
        internal void Camera03Proof()
        {
            var local=new YardControls(Path.Combine(directory,"camera03-"+Guid.NewGuid().ToString("N")));
            var p=local.Draft();
            var c=p.camera;
            CheckCampaign(c.horizontal==100 && c.bob==25 && c.roll==25 && !c.invertX && !c.invertY,"UI03 defaults");
            foreach(int h in new[]{60,100,120})
            {
                c.horizontal=h;
                foreach(float aspect in new[]{1920f/1080,2560f/1080,1920f/1080})
                {
                    float actual=Camera.VerticalToHorizontalFieldOfView(c.VerticalFov,aspect);
                    double expected=2*Math.Atan(Math.Tan(h*Math.PI/360)*aspect*9/16)*180/Math.PI;
                    CheckCampaign(Math.Abs(actual-expected)<.001,"UI03 projection "+h+" "+aspect+" "+actual);
                }
            }
            c.bob=0;
            CheckCampaign(c.Bob(1,1)==Vector3.zero && c.Roll(1,1)!=0,"UI03 bob off");
            c.bob=25;c.roll=0;
            CheckCampaign(c.Bob(1,1)!=Vector3.zero && c.Roll(1,1)==0,"UI03 roll off");
            c.bob=0;
            CheckCampaign(c.Bob(1,1)==Vector3.zero && c.Roll(1,1)==0,"UI03 both off");
            c.normal=125;c.free=75;c.vertical=50;c.aim=80;c.mini=90;c.iris=70;c.horizon=60;c.vehicle=110;
            Vector2 raw=new Vector2(2,4);
            void Measure(Camera03 data,bool free,bool aim,string optic,float gain,bool vehicle=false)
            {
                Vector2 v=data.Delta(raw,free,aim,optic,vehicle);
                var expected=new Vector2(data.invertX?-2:2,data.invertY?2:-2)*gain;
                CheckCampaign((v-expected).magnitude<.001f && (data.Delta(raw*3,free,aim,optic,vehicle)-v*3).magnitude<.001f,
                    "UI03 mouse "+optic+" "+v+" expected "+expected);
            }
            Measure(c,false,false,null,2.625f);
            c.invertX=true;Measure(c,true,false,null,1.575f);
            c.invertX=false;c.invertY=true;Measure(c,false,true,null,.8f);
            Measure(c,false,true,"mini",.9f);Measure(c,false,true,"iris",.7f);Measure(c,false,true,"horizon",.6f);
            Measure(c,false,false,null,2.31f,true);
            local.Apply(p);
            local.Create("Другой",false);
            CheckCampaign(local.Current.camera.normal==100,"UI03 separate profile");
            local.Select(p.name);
            var reloaded=new YardControls(local.Folder);
            CheckCampaign(reloaded.Error==null && JsonUtility.ToJson(reloaded.Current.camera)==JsonUtility.ToJson(c),"UI03 persisted camera");
            Measure(reloaded.Current.camera,false,true,"horizon",.6f);
            var before=game.CameraAngle;
            game.Mouse03(raw,true,false);
            CheckCampaign(game.head03.sqrMagnitude>0 && game.CameraAngle==before,"UI03 head independent of movement");
            game.Mouse03(Vector2.zero,false,false);
            CheckCampaign(game.head03==Vector2.zero && game.CameraAngle==before,"UI03 head release");
            Debug.Log("UI03 Camera03Proof PASS · synthetic deltas, projection math, isolated profiles, vehicle math only");
        }
    }
}
