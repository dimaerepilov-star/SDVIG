using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Sdvig.Yard.CampaignData;
using P=Sdvig.Yard.EntryPalette;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        Camera lens04;
        Transform exhibit04;
        RenderTexture photo04;
        Renderer[] pieces04;
        Vector3 angles04;
        Vector2 pan04;
        float magnification04;
        int subject04;
        string module04;
        internal void Inspect04(int id)
        {
            var f=Find04(id);
            if(f?.known!=true || !(f.parts?.Length>0)){Note04("Для этой вещи доступен базовый осмотр");return;}
            EndInspect04();
            subject04=id;ResetInspect04();
            var origin04=Studio+Vector3.right*35;
            var stage=CampaignLibrary.Root(null,"Осмотр экземпляра");
            stage.position=origin04+Vector3.back*14;
            photo04=new RenderTexture(1120,600,24,RenderTextureFormat.ARGB32){antiAliasing=2};
            lens04=stage.gameObject.AddComponent<Camera>();
            lens04.orthographic=true;lens04.cullingMask=1<<PortraitLayer;
            lens04.targetTexture=photo04;lens04.clearFlags=CameraClearFlags.SolidColor;
            lens04.backgroundColor=P.Panel;lens04.farClipPlane=32;lens04.allowHDR=false;
            lens04.useOcclusionCulling=false;
            foreach(int side in new[]{-1,1})
            {
                var lamp=CampaignLibrary.Root(stage,"Рассеянный свет");
                lamp.position=origin04+new Vector3(side*3,4,-4);
                var light=lamp.gameObject.AddComponent<Light>();
                light.cullingMask=1<<PortraitLayer;light.type=LightType.Point;
                light.color=Color.white;light.intensity=18;light.range=14;
            }
            exhibit04=art.Rig(CampaignLibrary.Keys(f.parts),stage,PortraitLayer);
            exhibit04.position=origin04;
            pieces04=exhibit04.GetComponentsInChildren<Renderer>(true);
        }
        void ResetInspect04(){angles04=new Vector3(6,165,0);pan04=Vector2.zero;magnification04=1;module04=null;}
        void EndInspect04()
        {
            if(lens04){lens04.enabled=false;lens04.targetTexture=null;UnityEngine.Object.Destroy(lens04.gameObject);}
            if(photo04){photo04.Release();UnityEngine.Object.Destroy(photo04);}
            lens04=null;photo04=null;subject04=0;pieces04=null;exhibit04=null;
        }
        void InspectWindow04()
        {
            var f=Find04(subject04);
            if(f?.known!=true || !lens04){EndInspect04();return;}
            var r=new Rect(169,142,840,450);
            var e=Event.current;
            if(r.Contains(mouse))
            {
                if(e.type==EventType.ScrollWheel){magnification04=Mathf.Clamp(magnification04-e.delta.y*.08f,.4f,5);e.Use();}
                if(e.type==EventType.MouseDrag)
                {
                    if(e.button==1)pan04+=e.delta;
                    else if(e.shift)angles04.z+=e.delta.x;
                    else angles04+=new Vector3(e.delta.y,-e.delta.x,0);
                    e.Use();
                }
            }
            exhibit04.rotation=Quaternion.Euler(angles04);
            var bounds=new Bounds();bool first=true;
            foreach(var piece in pieces04)
            {
                piece.enabled=module04==null || piece.name==module04;
                if(!piece.enabled)continue;
                if(first){bounds=piece.bounds;first=false;}else bounds.Encapsulate(piece.bounds);
            }
            lens04.orthographicSize=Mathf.Max(.08f,Mathf.Max(bounds.extents.y,bounds.extents.x/r.width*r.height)*1.25f)/magnification04;
            var offset=new Vector3(-pan04.x,pan04.y,0)*(2*lens04.orthographicSize/r.height);
            var center=Studio+Vector3.right*35;
            exhibit04.position+=center-bounds.center+offset;
            Fill(151,80,1138,580,P.Background);
            T04(169,91,790,42,Name04(f)+State04(f),20);
            if(B04(1018,90,120,40,"Сбросить"))ResetInspect04();
            if(B04(1145,90,125,40,"Закрыть")){EndInspect04();return;}
            GUI.DrawTexture(r,photo04,ScaleMode.ScaleToFit,false);
            if(B04(1018,143,252,36,"Вся сборка",module04==null))module04=null;
            int row=0;
            foreach(var part in f.parts.Where(a=>a!=null).Take(9))
            {
                string key=pieces04.FirstOrDefault(p=>p.name.StartsWith(part.id+"/",StringComparison.Ordinal))?.name;
                if(B04(1018,185+row++*43,252,39,ItemName(part.kind),key!=null && key==module04,key!=null))module04=key;
            }
            T04(169,600,1090,48,"ЛКМ   Вращать       Shift + ЛКМ   Наклон       ПКМ   Сдвиг       Колесо   Масштаб",16,P.Secondary);
        }
    }
}
