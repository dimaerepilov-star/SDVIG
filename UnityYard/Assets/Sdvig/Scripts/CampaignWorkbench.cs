using System;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using Object=UnityEngine.Object;
using static Sdvig.Yard.CampaignData;
using static Sdvig.Yard.SectorGeometry;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {

        bool Rack=>page==Page.Rack;
        bool AtTable=>page==Page.Bag || Rack;
        Part[] Parts=>Rack?state.rack:state.bench;
        int Revision=>Rack?state.rackRevision:state.revision;
        Part[] pending,undo;
        int seenRevision,undoAt,slot,selectedPart,axis;
        bool pendingUndo,dragging,rotating,links=true;
        Fit preview;
        Part[] draft;
        Transform showroom,display;
        readonly Dictionary<int,Transform> pieces=new Dictionary<int,Transform>();
        Vector3 origin=new Vector3(480,24,160),dragOffset;
        Vector2 orbit;
        internal void RotateForProof(float angle){if(host.CampaignTesting)orbit.x=angle;}
        float zoom,remoteUntil,sentPreview;
        Part remote;
        string planName="",otherName="",invalid;
        int deleteId;
        Color sky;
        CameraClearFlags flags;
        float oldSize;
        Quaternion spin=>Quaternion.Euler(orbit.y,orbit.x,0);
        string ItemName(string key)
        {
            if(string.IsNullOrEmpty(key))return "Снять";
            if(key=="core")return "Основа";
            return Array.Find(catalog.variants,m=>m.key==key)?.name??Array.Find(catalog.modules,m=>m.key==key)?.name??key;
        }
        internal static bool Same(Part[] a,Part[] b,bool compareWear=true)
        {
            if(a==null || b==null || a.Length!=b.Length)return false;
            for(int i=0;i<a.Length;i++)
            {
                var p=a[i];var q=b[i];
                if(p.kind!=q.kind || p.id!=q.id || (compareWear && p.id==0 && CampaignLibrary.WearStage(p.wear)!=CampaignLibrary.WearStage(q.wear)) ||
                    Mathf.Abs(p.x-q.x)+Mathf.Abs(p.y-q.y)+Mathf.Abs(p.z-q.z)>.0005f ||
                    p.turn!=q.turn || p.tilt!=q.tilt || p.angle!=q.angle)return false;
            }
            return true;
        }
        void ShowTable()
        {
            var cam=walk.view;
            flags=cam.clearFlags;sky=cam.backgroundColor;oldSize=cam.orthographicSize;
            cam.orthographic=true;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=C("202924");
            showroom=CampaignLibrary.Root(null,"Стол мастерской");
            void Lamp(string name,Vector3 pos,Color c,float strength)
            {
                var t=CampaignLibrary.Root(showroom,name);t.position=origin+pos;
                var l=t.gameObject.AddComponent<Light>();l.type=LightType.Point;l.color=c;l.intensity=strength;l.range=13;
            }
            Lamp("Заполнение",new Vector3(-2,3,-3),C("FFDFAD"),16);
            Lamp("Контур",new Vector3(1,2,2),C("B6DAE8"),23);
            selectedPart=0;axis=0;slot=0;seenRevision=Revision;
            DefaultAngle();Rebuild();
        }
        void DefaultAngle(){orbit=Rack?new Vector2(-9,7):new Vector2(9,7);zoom=1;}
        void CloseWorkshop()
        {
            if(showroom)
            {
                showroom.gameObject.SetActive(false);Object.Destroy(showroom.gameObject);
                if(walk && walk.view)
                {
                    var cam=walk.view;cam.orthographic=false;cam.orthographicSize=oldSize;
                    cam.clearFlags=flags;cam.backgroundColor=sky;
                }
            }
            showroom=null;display=null;pieces.Clear();preview=null;draft=null;remote=null;
            undo=pending=null;pendingUndo=dragging=rotating=false;invalid=null;deleteId=0;
        }
        void PreviewCamera()
        {
            if(!walk.view)return;
            if(collection)
            {
                walk.view.transform.SetPositionAndRotation(origin+Vector3.back*12,Quaternion.identity);
                walk.view.orthographicSize=CollectionSize;
                return;
            }
            if(!showroom)
            {
                walk.view.transform.SetPositionAndRotation(new Vector3(0,3.3f,2),Quaternion.Euler(3,0,0));
                return;
            }
            walk.view.transform.SetPositionAndRotation(origin+new Vector3(0,Rack?-.83f:-.58f,-10),Quaternion.identity);
            walk.view.orthographicSize=4.23f*Mathf.Max(1,1.77778f/walk.view.aspect)/zoom;
            if(display)display.localRotation=spin;
        }
        internal bool PlatformPreview=>Rack && preview?.slot==0 && preview.preview?.Length>0;
        string[] WorkshopKeys()
        {
            var keys=CampaignLibrary.Keys(state.rack);
            if(preview?.preview?.Length>0)
            {
                Array.Clear(keys,0,keys.Length);
                foreach(var key in preview.preview)keys[Array.Find(catalog.variants,v=>v.key==key).slot]=key;
            }
            return keys;
        }
        void Rebuild()
        {
            if(!showroom)return;
            if(display){display.gameObject.SetActive(false);Object.Destroy(display.gameObject);}
            display=CampaignLibrary.Root(showroom,"Образец");
            display.position=origin;display.localRotation=spin;
            pieces.Clear();
            if(Rack)
            {
                var model=art.Rig(WorkshopKeys(),display);
                var shape=(preview?.preview?.Length>0?preview.stats:state.rackStats).model;
                model.localPosition=Vector3.left*(shape.back+shape.tip)*.5f;
                display.localScale=Vector3.one*Mathf.Min(.96f,7.04f/(shape.tip-shape.back));
            }
            else
            {
                foreach(var p in draft??state.bench)
                {
                    var piece=art.Piece(p.kind,display);
                    SetPart(piece,p);
                    pieces[p.id]=piece;
                }
                if(!pieces.ContainsKey(selectedPart))selectedPart=0;
            }
        }
        static Vector3 Position(Part p)=>new Vector3(p.x,p.y,-p.z);
        static void SetPart(Transform t,Part p)
        {
            t.localPosition=Position(p);
            t.localRotation=Quaternion.AngleAxis(p.angle,Vector3.forward)*Quaternion.AngleAxis(-p.turn,Vector3.up)*Quaternion.AngleAxis(-p.tilt,Vector3.right);
            t.localScale=Vector3.one*.91f;
        }
        void CheckWorkshop()
        {
            if(!AtTable || !showroom || Revision==seenRevision)return;
            if(pending!=null && !pendingUndo && Revision==seenRevision+1 && Same(pending,Parts))undoAt=Revision;
            else {undoAt=0;undo=null;}
            pending=null;seenRevision=Revision;pendingUndo=false;
            preview=null;dragging=false;invalid=null;draft=null;remote=null;
            Rebuild();Sound("edit",.44f);
        }
        void PendingFailed()
        {
            if(!AtTable || !showroom)return;
            pending=null;pendingUndo=false;draft=null;dragging=false;invalid=null;preview=null;Rebuild();
        }
        void RemotePart(int id,Part p)
        {
            if(page!=Page.Bag || p==null)return;
            remote=p;remoteUntil=Time.unscaledTime+.55f;
            otherName=state.team.FirstOrDefault(m=>m.id==id)?.name??"Напарник";
        }
        void EditParts(Part[] next,bool back=false)
        {
            if(pending!=null || Same(next,Parts))return;
            if(!back)undo=Parts;
            pendingUndo=back;pending=next;
            Command("edit",rev:Revision,parts:next,modern:Rack);
        }
        void Undo()
        { if(undo!=null && undoAt==Revision)EditParts(undo,true); }
        internal void FitPreview(Fit item)
        {
            preview=item;Rebuild();
        }
        internal void ConfirmFit()
        {
            if(preview?.preview?.Length>0 && pending==null)
            {
                var next=Array.ConvertAll(preview.preview,key=>new Part{kind=key,id=Array.Find(catalog.variants,v=>v.key==key).slot});
                if(Same(next,state.rack)){preview=null;Rebuild();return;}
                pending=next;undo=state.rack;pendingUndo=false;
                Command("fit",preview.slot,preview.key,Revision,modern:true);
            }
        }
        string ValidateBag(Part[] parts)
        {
            if(parts.Length>catalog.limit)return "Всё место занято.";
            foreach(var a in parts)
            {
                if(Mathf.Abs(a.x)>3.5f || Mathf.Abs(a.y)>2 || Mathf.Abs(a.z)>1.5f)return "За границей стола";
                foreach(var b in parts)
                    if(a.id<b.id && Vector3.Distance(Position(a),Position(b))<catalog.clearance)return "Предметы пересекаются";
            }
            var linked=new HashSet<int>{0};
            int prior;
            do {
                prior=linked.Count;
                foreach(var a in parts)foreach(var b in parts)
                    if(linked.Contains(b.id) && Vector3.Distance(Position(a),Position(b))<=catalog.reach)linked.Add(a.id);
            }while(linked.Count>prior);
            return linked.Count==parts.Length?null:"Стропа не дотянется до соседней вещи.";
        }
        void ChangeBag(Part[] next)
        {
            var issue=ValidateBag(next);
            if(issue!=null){Say(issue,true);return;}
            EditParts(next);
        }
        internal void AddPart(string kind)
        {
            foreach(var p in state.bench.OrderBy(a=>a.id==selectedPart?0:1))
            for(int k=0;k<12;k++)
            {
                float angle=Mathf.PI*k/6;
                var next=new Part{kind=kind,id=state.bench.Max(q=>q.id)+1,x=p.x+Mathf.Cos(angle)*1.17f,y=p.y+Mathf.Sin(angle)*1.17f,z=p.z};
                var candidate=state.bench.Append(next).ToArray();
                if(ValidateBag(candidate)!=null)continue;
                selectedPart=next.id;EditParts(candidate);return;
            }
            Say("Для этой вещи нужно освободить место.",true);
        }
        void Adjust(int rotation,float depth=0)
        {
            if(selectedPart==0)return;
            var next=Array.ConvertAll(state.bench,p=>p.Copy());
            var item=Array.Find(next,p=>p.id==selectedPart);if(item==null)return;
            int Step(int x)=>Mathf.RoundToInt(Mathf.DeltaAngle(0,x+rotation));
            if(axis==0)item.angle=Step(item.angle);
            if(axis==1)item.tilt=Step(item.tilt);
            if(axis==2)item.turn=Step(item.turn);
            item.z=Mathf.Clamp(item.z+depth,-1.5f,1.5f);
            ChangeBag(next);
        }
        void RemovePart(){if(selectedPart!=0)ChangeBag(state.bench.Where(p=>p.id!=selectedPart).ToArray());}
        Vector2 Project(Vector3 point)
        {
            var p=walk.view.WorldToScreenPoint(point);
            return new Vector2(p.x/ui-left,(Screen.height-p.y)/ui-top);
        }
        Vector3 OnTable(float localZ)
        {
            var r=walk.view.ScreenPointToRay(Input.mousePosition);
            var plane=new Plane(display.forward,display.TransformPoint(0,0,localZ));
            return plane.Raycast(r,out float t)?display.InverseTransformPoint(r.GetPoint(t)):Vector3.zero;
        }
        void WorkshopInput()
        {
            if(!showroom || !display || ui<=0)return;
            if((Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl)) && Input.GetKeyDown(KeyCode.Z))Undo();
            if(!Rack && Input.GetKeyDown(KeyCode.Delete))RemovePart();
            var pt=new Vector2(Input.mousePosition.x/ui-left,(Screen.height-Input.mousePosition.y)/ui-top);
            bool inside=new Rect(335,151,771,432).Contains(pt);
            if(inside)
            {
                zoom=Mathf.Clamp(zoom+Input.mouseScrollDelta.y*.08f,.69f,1.46f);
                if(Input.GetMouseButtonDown(1) || Rack && Input.GetMouseButtonDown(0))rotating=true;
                if(!Rack && Input.GetMouseButtonDown(0) && pending==null)
                {
                    int id=0;float dist=63*zoom;
                    foreach(var pair in pieces)
                    {
                        var d=Vector2.Distance(Project(pair.Value.position),pt);
                        if(d<dist){id=pair.Key;dist=d;}
                    }
                    selectedPart=id;
                    if(id>0)
                    {
                        dragging=true;
                        draft=Array.ConvertAll(state.bench,p=>p.Copy());
                        var tr=pieces[id];
                        dragOffset=tr.localPosition-OnTable(tr.localPosition.z);
                    }
                    else rotating=true;
                }
            }
            if(rotating)
            {
                if(!Input.GetMouseButton(1)&&!Input.GetMouseButton(0))rotating=false;
                else
                {
                    orbit.x+=Input.GetAxisRaw("Mouse X")*4;
                    orbit.y=Mathf.Clamp(orbit.y-Input.GetAxisRaw("Mouse Y")*3,-53,53);
                    if(!Rack)orbit.x=Mathf.Clamp(orbit.x,-62,62);
                }
            }
            if(!dragging)return;
            var heldPart=Array.Find(draft,p=>p.id==selectedPart);
            Vector3 pos=OnTable(-heldPart.z)+dragOffset;
            heldPart.x=Mathf.Clamp(pos.x,-3.5f,3.5f);heldPart.y=Mathf.Clamp(pos.y,-2,2);
            SetPart(pieces[selectedPart],heldPart);
            invalid=ValidateBag(draft);
            if(sentPreview<Time.unscaledTime)
            {
                Command("preview",rev:Revision,pointer:heldPart);sentPreview=Time.unscaledTime+.075f;
            }
            if(!Input.GetMouseButton(0))
            {
                dragging=false;
                if(invalid==null)EditParts(draft);else Say(invalid,true);
                draft=null;invalid=null;Rebuild();
            }
        }
        void ReleasePreview()
        {
            if(lens)Object.Destroy(lens);
        }
    }
}
