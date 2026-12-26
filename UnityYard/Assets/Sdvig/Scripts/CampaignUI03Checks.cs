using System.Collections;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        // Sample the written PNG, not a GUIStyle or the colour passed to IMGUI.
        int HudInk03(string label,Rect box,bool health=false)
        {
            var image=new Texture2D(2,2,TextureFormat.RGB24,false);
            try
            {
                if(!image.LoadImage(File.ReadAllBytes(Path.Combine(campaignFolder,label+".png"))))
                    throw new IOException("Cannot decode "+label);
                float scale=Mathf.Min(image.width/1440f,image.height/810f);
                int X(float x)=>Mathf.Clamp(Mathf.RoundToInt(image.width/2f+(x-720)*scale),0,image.width);
                int Y(float y)=>Mathf.Clamp(Mathf.RoundToInt(image.height/2f+(y-405)*scale),0,image.height);
                int left=X(box.xMin),right=X(box.xMax),top=Y(box.yMin),bottom=Y(box.yMax);
                var pixels=image.GetPixels32();
                int first=bottom,last=-1,green=0;
                Color32 peak=default;
                for(int y=top;y<bottom;y++)
                for(int x=left;x<right;x++)
                {
                    var c=pixels[(image.height-y-1)*image.width+x];
                    if(health)
                    {
                        if(c.g>green){green=c.g;peak=c;}
                    }
                    else if((c.r>=210 && c.r<=216 && c.g>=161 && c.g<=167 && c.b>=81 && c.b<=87) ||
                        (c.r>=225 && c.r<=231 && c.g>=225 && c.g<=231 && c.b>=222 && c.b<=228))
                    {first=Mathf.Min(first,y);last=Mathf.Max(last,y);}
                }
                Debug.Log($"[UI03] PNG {label} roi {left},{top}..{right},{bottom} ink={first}..{last} greenPeak={peak}");
                return health?green:Mathf.Max(0,last-first+1);
            }
            finally{UnityEngine.Object.Destroy(image);}
        }

        IEnumerator HudElementLimits03()
        {
            var local=new YardControls(Path.Combine(directory,"UI03ElementLimits"));
            float ratio=Mathf.Min(16f/9,Screen.width/(float)Screen.height);
            float w=Mathf.Min(1024,576*ratio),h=w/ratio;
            var health=new Rect(544-w/2+60*w/1440,378-h/2+762*h/810,150*w/1440,8*h/810);
            int opaque=0;
            foreach(string name in new[]{"eight-exit","scale","alpha","element-max"})
            {
                var draft=local.Draft();
                draft.central=true;
                draft.hud=new HudLayout.Data();
                var element=draft.hud.layouts[0].elements[0];
                element.scale=name=="scale"?.6f:name=="element-max"?1.8f:1;
                element.alpha=name=="alpha"?.2f:1;
                draft.hud.layouts[0].elements[1].alpha=element.alpha;
                draft.hud.layouts[0].elements[4].scale=element.scale;
                draft.hud.layouts[0].elements[8].scale=element.scale;
                string expected=JsonUtility.ToJson(draft.hud);
                string label=name=="eight-exit"?"hud-editor-eight-exit":"hud-limit-"+name;
                for(int pass=0;pass<2;pass++)
                {
                    HudLayout.Open(local,draft);
                    // The selected element's sliders must actually run at the boundary.
                    yield return new WaitForEndOfFrame();
                    yield return new WaitForEndOfFrame();
                    if(pass==0)
                    {
                        yield return ShotCampaign(label);
                        if(name=="eight-exit")
                        {
                            CheckCampaign(HudLayout.SampleSlotsVisible,"UI03 editor eight cells alongside exit");
                            if(testingDone)yield break;
                            float start=Time.unscaledTime;
                            HudLayout.StartSample();
                            HudLayout.HideSample(true);
                            yield return CareShot03("hud-editor-eight-hidden");
                            CheckCampaign(!HudLayout.SampleSlotsVisible,"UI03 editor sample hidden "+(Time.unscaledTime-start));
                            if(testingDone)yield break;
                            HudLayout.HideSample(false);
                            yield return CareShot03("hud-editor-eight-restored");
                            CheckCampaign(HudLayout.SampleSlotsVisible && Time.unscaledTime<start+3,
                                "UI03 editor sample restored "+(Time.unscaledTime-start));
                            if(testingDone)yield break;
                            yield return CareBoundary03("hud-editor-eight",()=>start+3);
                            CheckCampaign(!HudLayout.SampleSlotsVisible,"UI03 editor sample expired "+(Time.unscaledTime-start));
                            if(testingDone)yield break;
                        }
                    }
                    HudLayout.Close(true);
                    CheckCampaign(draft.hud.Valid() && draft.hud.Clone().Valid() && JsonUtility.ToJson(draft.hud)==expected,
                        $"UI03 element after Draw {name} pass={pass} scale={draft.hud.layouts[0].elements[0].scale:R} alpha={draft.hud.layouts[0].elements[0].alpha:R}");
                    if(testingDone)yield break;
                    local.Apply(draft);
                    local=new YardControls(local.Folder);
                    draft=local.Draft();
                    CheckCampaign(local.Error==null && JsonUtility.ToJson(draft.hud)==expected,"UI03 element persisted "+name+" "+pass);
                    if(testingDone)yield break;
                }
                if(name=="eight-exit")opaque=HudInk03(label,health,true);
                if(name=="alpha")
                {
                    int faded=HudInk03(label,health,true);
                    CheckCampaign(opaque>=215 && faded>65 && faded<opaque-10,$"UI03 preview health green {opaque} -> {faded}");
                    if(testingDone)yield break;
                }
            }
        }

        IEnumerator HudOverlap03()
        {
            var profile=bindings.Current;
            var original=profile.hud;
            int text=profile.text;
            var before=profile.Clone();
            string saved=JsonUtility.ToJson(profile);
            int normal=SlotInk03("hud-slots",normalSlots03);
            try
            {
                foreach(string name in new[]{"max","overlap","overlap-max","corner-min","corner-max"})
                {
                    bool corner=name.StartsWith("corner"),large=name.EndsWith("max"),center=name!="max";
                    profile.central=!corner;
                    profile.density=corner?(large?2:0):before.density;
                    profile.hints=corner?(large?175:75):before.hints;
                    profile.transparency=!corner && before.transparency;
                    profile.effects=!corner && before.effects;
                    profile.hud=new HudLayout.Data();
                    profile.text=large?200:100;
                    var layout=profile.hud.layouts[0];
                    layout.scale=large?180:corner?60:100;
                    if(center)
                    {
                        foreach(int index in new[]{2,3,4})
                        {
                            var e=layout.elements[index];
                            e.x=e.y=corner?(large?1:0):.5f;
                            if(corner)e.scale=large?1.8f:.6f;
                            e.always=index!=4;
                        }
                    }
                    HudLayout.Use(profile);
                    yield return UI01Key("B");
                    if(testingDone)yield break;
                    string label="hud-limit-"+name;
                    yield return ShotCampaign(label);
                    var slots=game.Slots03;
                    var stance=game.Stance03;
                    var ammo=game.Ammo03;
                    CheckCampaign(game.player.stance==0 && slots.width>0 && game.hudSlotsUntil>Time.unscaledTime,
                        $"UI03 {name} actual slots {slots} font={game.HandFont03}");
                    if(testingDone)yield break;
                    if(large)
                    {
                        int height=SlotInk03(label,slots);
                        CheckCampaign(normal>0 && height>normal,$"UI03 slot glyphs taller {normal} -> {height}");
                        if(testingDone)yield break;
                    }
                    if(center)
                    {
                        CheckCampaign(stance.width>0 && ammo.width>0 && !stance.Overlaps(ammo) && !slots.Overlaps(ammo) &&
                            !slots.Overlaps(stance) && HudInk03(label,stance)>0 && HudInk03(label,ammo)>0 && HudInk03(label,slots)>0,
                            $"UI03 {name} separated stance={stance} ammo={ammo} slots={slots}");
                        if(testingDone)yield break;
                    }
                }
            }
            finally
            {
                profile.hud=original;profile.text=text;profile.central=before.central;
                profile.density=before.density;profile.hints=before.hints;
                profile.transparency=before.transparency;profile.effects=before.effects;
                HudLayout.Use(profile);
            }
            yield return Until(()=>game.hudSlotsUntil<Time.unscaledTime && game.player.stance==0,"UI03 standing after layout checks",5);
            CheckCampaign(JsonUtility.ToJson(bindings.Current)==saved,"UI03 original HUD and text restored");
        }
        Rect normalSlots03;
        int SlotInk03(string label,Rect r)
        {
            // Sample only the first opaque cell. The gap shows bright sky at the top of the screen.
            r.width=r.width*.5f-12;
            r.xMin+=6;r.yMin+=4;r.yMax-=6;
            return HudInk03(label,r);
        }

        IEnumerator UI03Checks()
        {
            yield return UI03OpticsProof();
            if(testingDone)yield break;
            Camera03Proof();
            if(testingDone)yield break;
            foreach(int angle in new[]{60,120,100})
            {
                bindings.Current.camera.horizontal=angle;
                yield return new WaitForSecondsRealtime(.8f);
                yield return ShotCampaign("hud-fov-"+angle);
                float expected=bindings.Current.camera.VerticalFov;
                CheckCampaign(Mathf.Abs(walk.view.fieldOfView-expected)<.15f,"UI03 field FOV "+angle+" V "+walk.view.fieldOfView+" expected "+expected);
                if(testingDone)yield break;
            }
            OpenControls();
            yield return HudElementLimits03();
            if(testingDone)yield break;
            HudLayout.Open(bindings,settings.Draft);
            yield return ShotCampaign("hud-editor");
            float scale=Mathf.Min(Screen.width/1440f,Screen.height/810f);
            Vector2 ScreenPoint(float x,float y)=>new Vector2(Screen.width/2f+(x-720)*scale,Screen.height/2f+(y-405)*scale);
            var view=new Rect(32,90,1024,576);
            float ratio=settings.Draft.central?Mathf.Min(16f/9,Screen.width/(float)Screen.height):Screen.width/(float)Screen.height;
            float w=Mathf.Min(view.width,view.height*ratio),h=w/ratio;
            var start=ScreenPoint(view.center.x,view.center.y+(46f/810-.5f)*h);
            yield return DragAt(start,ScreenPoint(view.center.x,view.center.y),4);
            yield return ShotCampaign("hud-editor-drag");
            HudLayout.Close(true);
            var data=settings.Draft.hud;
            var moved=data.layouts[0].elements[8];
            CheckCampaign(moved.x==.5f && moved.y==.5f,"UI03 drag/snap "+moved.x+" "+moved.y);
            if(testingDone)yield break;
            var local=new YardControls(Path.Combine(directory,"UI03Layout"));
            var draft=local.Draft();
            draft.hud=data.Clone();
            draft.hud.active=1;
            draft.hud.layouts[1].scale=180;
            draft.hud.layouts[2].scale=60;
            local.Apply(draft);
            var reload=new YardControls(local.Folder);
            CheckCampaign(reload.Error==null && JsonUtility.ToJson(reload.Current.hud)==JsonUtility.ToJson(draft.hud),"UI03 persisted layouts");
            foreach(int index in new[]{1,2})
            {
                reload.Current.hud.active=index;
                HudLayout.Use(reload.Current);
                Rect sample=HudLayout.Place("ammo",new Rect(1100,710,300,66),1440,810);
                CheckCampaign(Mathf.Abs(sample.width-(index==1?540:180))<.01f,"UI03 HUD scale "+sample);
            }
            var reset=reload.Draft();
            reset.hud.active=1;
            HudLayout.Open(reload,reset);
            yield return null;
            var resetPoint=ScreenPoint(1244,647);
            yield return DragAt(resetPoint,resetPoint,1);
            yield return ShotCampaign("hud-editor-reset");
            HudLayout.Close(true);
            CheckCampaign(reset.hud.layouts[1].scale==100 && reset.hud.layouts[2].scale==60 &&
                reset.hud.layouts[0].elements[8].x==.5f,"UI03 reset only selected layout");
            if(testingDone)yield break;
            var invalid=data.Clone();invalid.version++;
            CheckCampaign(!invalid.Valid(),"UI03 reject newer HUD");
            var copy=local.Draft();
            var controlsBefore=JsonUtility.ToJson(copy);
            HudLayout.Open(local,copy);
            HudLayout.Transfer(true);
            HudLayout.Close(false);
            copy.hud=new HudLayout.Data();
            var untouched=JsonUtility.ToJson(copy);
            HudLayout.Open(local,copy);
            HudLayout.Transfer(false);
            CheckCampaign(HudLayout.Pending && JsonUtility.ToJson(copy)==untouched,"UI03 HUD import preview");
            HudLayout.Close(false);
            CheckCampaign(JsonUtility.ToJson(copy)==untouched,"UI03 HUD import cancelled");
            HudLayout.Open(local,copy);
            HudLayout.Transfer(false);HudLayout.AcceptTransfer();HudLayout.Close(true);
            CheckCampaign(JsonUtility.ToJson(copy)==controlsBefore,"UI03 HUD-only transfer");
            var exported=Path.Combine(local.Folder,"controls-transfer.json");
            local.Export(exported);
            var baseline=JsonUtility.ToJson(local.Current.hud);
            var onlyControls=local.Preview(exported,out _);
            CheckCampaign(JsonUtility.ToJson(onlyControls.hud)==baseline,"UI03 controls leave HUD unchanged");
            File.WriteAllText(Path.Combine(local.Folder,"hud.json"),JsonUtility.ToJson(invalid));
            HudLayout.Open(local,copy);HudLayout.Transfer(false);
            CheckCampaign(!HudLayout.Pending,"UI03 reject incompatible HUD file");
            HudLayout.Close(false);
            local.Apply(new YardControls.Profile{name=copy.name,bindings=copy.bindings});
            local.Restore();
            CheckCampaign(JsonUtility.ToJson(local.Current.hud)==baseline,"UI03 restore HUD from backup");
            settings.Tick(true);
            yield return null;
            CheckCampaign(!settings.Active && bindings.Current.hud.layouts[0].elements[8].x<0,"UI03 discard edited layout");
            yield return Until(()=>game.Captures,"UI03 return to field",4);
            if(testingDone)yield break;
            yield return UI01Key("C");
            yield return Until(()=>game.player.stance==1 && game.hudStanceUntil>Time.unscaledTime,"UI03 crouched",3);
            if(testingDone)yield break;
            yield return CareBoundary03("hud-stance",()=>game.hudStanceUntil);
            if(testingDone)yield break;
            yield return UI01Key("C");
            yield return Until(()=>game.player.stance==0,"UI03 standing",3);
            if(testingDone)yield break;
            yield return UI01Key("L");
            float end=game.hudAmmoUntil;
            CheckCampaign(end>Time.unscaledTime+3.4f,"UI03 ammo event "+Time.unscaledTime+" end "+end);
            if(testingDone)yield break;
            yield return ShotCampaign("hud-ammo");
            yield return UI01Key("L");
            CheckCampaign(game.hudAmmoUntil>end,"UI03 ammo repeated");
            yield return UI01Key("B");
            CheckCampaign(game.hudSlotsUntil>Time.unscaledTime+2.4f,"UI03 quick access event");
            yield return ShotCampaign("hud-slots");
            normalSlots03=game.Slots03;
            yield return CareBoundary03("hud-quick",()=>game.hudSlotsUntil);
            if(testingDone)yield break;
            yield return CareBoundary03("hud-rounds",()=>game.hudAmmoUntil);
            if(testingDone)yield break;
            yield return UI01Key("L");
            yield return UI01Key("B");
            yield return UI01Key("F3");
            yield return ShotCampaign("hud-hidden");
            yield return new WaitForSecondsRealtime(4.1f);
            yield return UI01Key("F3");
            yield return ShotCampaign("hud-expired");
            CheckCampaign(game.hudAmmoUntil<Time.unscaledTime && game.hudSlotsUntil<Time.unscaledTime,"UI03 events expired while hidden");
            if(testingDone)yield break;
            yield return HudOverlap03();
        }
    }

    internal sealed partial class Campaign
    {
        internal float PickupUntil03=>hudItems.Count==0?0:hudItems[0].until;
        internal Rect Stance03=>hudStance;
        internal Rect Ammo03=>hudAmmo;
        internal Rect Slots03=>hudSlots;
        internal int HandFont03=>hudHandFont;
    }
}


