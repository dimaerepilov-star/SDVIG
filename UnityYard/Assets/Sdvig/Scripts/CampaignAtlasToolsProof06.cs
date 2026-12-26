using System;
using System.Collections;
using System.Linq;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        IEnumerator SelectAtlasZone06(int id)
        {
            for(int i=0;i<=game.atlas.sectors.Length && game.AtlasDisplayedZone!=id;i++)
                yield return PressAt(1080,142);
            CheckCampaign(game.AtlasDisplayedZone==id,"UI06 map sector "+id);
        }
        IEnumerator UnknownFloorProof06(int participant)
        {
            const string title="Шахта 806";
            var collector=game.atlas.sectors.Single(m=>m.region==8);
            int surface=game.atlas.sectors.First(m=>m.region==1).id;
            string ack=Path.Combine(Directory.GetParent(campaignFolder).Parent.FullName,"floor-seen");
            bool Hidden()=>!game.atlas.places.Any(p=>p.zone==collector.id && p.floor==-1 && (p.kind=="plan" || p.kind=="survey")) &&
                !game.atlas.sectors.Single(m=>m.id==collector.id).district.trails.Any(t=>t.kind is "tunnel" or "service");
            Campaign.AtlasPlace Mark()=>game.atlas.marks.FirstOrDefault(m=>m.zone==collector.id && m.floor==-1 && m.title==title);
            CheckCampaign(Hidden(),"UI06 no personal collector plan or tunnel geometry");
            if(testingDone)yield break;
            if(participant==1)
                game.AtlasSend("mark",new Campaign.AtlasAction{zone=collector.id,floor=-1,x=collector.width/2,z=collector.depth/2,title=title,life=2,category=5});
            yield return Until(()=>Mark()!=null,"UI06 group mark received on unknown level",30);
            if(testingDone)yield break;
            yield return SelectAtlasZone06(collector.id);
            if(testingDone)yield break;
            yield return ShotCampaign("collector-list");
            yield return PressAt(1050,472);
            CheckCampaign(game.AtlasFloor==-1 && game.atlasZoom==4 && !game.AtlasHasGeometry && Hidden(),"UI06 group mark opens blank level without learning geometry");
            if(testingDone)yield break;
            Debug.Log($"[Atlas06] unknown level receiver={participant} location={game.state.me.zone} area={collector.id} tick={game.atlas.tick}");
            yield return ShotCampaign("collector-mark-only");
            if(participant==2)File.WriteAllText(ack,"seen");
            else
            {
                yield return Until(()=>File.Exists(ack),"UI06 peer viewed unknown-level mark",30);
                if(testingDone)yield break;
                game.AtlasSend("unmark",new Campaign.AtlasAction{id=Mark().id});
            }
            yield return Until(()=>Mark()==null && game.AtlasFloor==0,"UI06 unknown layer closes after mark removal",15);
            if(testingDone)yield break;
            yield return PressAt(220,142);
            CheckCampaign(game.AtlasFloor==0 && Hidden(),"UI06 unavailable underground level remains locked");
            yield return SelectAtlasZone06(surface);
        }
        IEnumerator CollectorPlanProof06()
        {
            int home=game.AtlasDisplayedZone;
            int id=game.atlas.sectors.Single(s=>s.region==8).id;
            bool Opened()=>game.atlas.places.Any(p=>p.zone==id && p.floor==-1 && p.kind=="plan" && p.source=="Карта") &&
                game.atlas.sectors.Single(s=>s.id==id).district.trails.Any(t=>t.kind=="tunnel");
            yield return SelectAtlasZone06(id);
            if(testingDone)yield break;
            CheckCampaign(!Opened() && game.AtlasFloor==0 && !game.AtlasHasGeometry,"UI06 collector before map");
            yield return ShotCampaign("collector-before");
            yield return PressAt(1030,390);
            yield return Until(Opened,"UI06 collector actual plan and tunnel data",10);
            if(testingDone)yield break;
            yield return PressAt(220,142);
            CheckCampaign(game.AtlasFloor==-1 && game.AtlasHasGeometry,"UI06 manually selected collector plan");
            yield return ShotCampaign("collector-open");
            yield return PressAt(420,142);
            CheckCampaign(game.AtlasFloor==0 && !game.AtlasHasGeometry,"UI06 no tunnel detail on surface even after opening");
            yield return ShotCampaign("collector-surface");
            yield return SelectAtlasZone06(home);
            yield return SelectAtlasZone06(id);
            yield return PressAt(220,142);
            CheckCampaign(Opened() && game.AtlasFloor==-1 && game.AtlasHasGeometry,"UI06 collector plan retained after changing sector");
            yield return ShotCampaign("collector-return");
            yield return SelectAtlasZone06(home);
        }
        IEnumerator AtlasContext06(float x,float y)
        {
            foreach(var kind in new[]{EventType.MouseDown,EventType.MouseUp})
            {
                proofPosition=new Vector2(x,y);
                proofClick=new Event{type=kind,button=1,clickCount=1};
                yield return Until(()=>proofClick==null,"UI06 map context "+kind,3);
            }
            CheckCampaign(game.atlasTool==1,"UI06 detail mark editor");
        }
        IEnumerator AtlasToolsProof06()
        {
            yield return CollectorPlanProof06();
            if(testingDone)yield break;
            var start=game.atlas.marks.Select(m=>m.id).ToArray();
            yield return AtlasContext06(477,390);
            if(testingDone)yield break;
            game.atlasTitle="Контрольный пункт";
            yield return PressAt(1250,418);
            yield return ShotCampaign("atlas-detail");
            yield return PressAt(1034,503);
            yield return Until(()=>game.atlas.marks.Any(m=>m.title=="Контрольный пункт" && m.life==2),"UI06 permanent detail mark via pointer");
            if(testingDone)yield break;
            yield return ShotCampaign("atlas-ink");
            try
            {
                game.proofHover=new Vector2(504,440);
                ui01Keys=Array.Empty<string>();
                yield return null;yield return null;
                ui01Keys=new[]{"F6"};
                yield return new WaitForSecondsRealtime(bindings.Current.hold+.25f);
                game.proofHover=new Vector2(618,440);
                yield return new WaitForEndOfFrame();yield return new WaitForEndOfFrame();
                yield return ShotCampaign("atlas-radial");
                ui01Keys=Array.Empty<string>();yield return null;yield return null;
            }
            finally{game.proofHover=null;ui01Keys=null;}
            yield return Until(()=>game.atlas.marks.Any(m=>!start.Contains(m.id) && m.life==0 && m.category==0),"UI06 held radial mark");
            if(testingDone)yield break;
            foreach(var mark in game.atlas.marks.Where(m=>!start.Contains(m.id) && m.author==game.state.me.id))
                game.AtlasSend("unmark",new Campaign.AtlasAction{id=mark.id});
            yield return Until(()=>game.atlas.marks.All(m=>start.Contains(m.id)),"UI06 cleared two test marks");
            if(testingDone)yield break;
            for(int i=0;i<3;i++)
            {
                yield return PressAt(1000+i*121,346);
                CheckCampaign(game.atlasTool==i+2,"UI06 shape editor "+i);
                if(testingDone)yield break;
                yield return PressAt(380,325);yield return PressAt(540,370);yield return PressAt(474,508);
                CheckCampaign(game.drawing.Count==3,"UI06 pointer sequence");
                if(testingDone)yield break;
                float length=Campaign.AtlasLength(game.drawing,i==1);
                string title=game.atlasTitle="Обход № "+(i+1);
                yield return WheelStorage05(500,400,-1);
                CheckCampaign(length>0 && Campaign.AtlasLength(game.drawing,i==1)==length,"UI06 zoom preserves world distance");
                yield return ShotCampaign("atlas-shape-"+i);
                yield return PressAt(1215,310);
                yield return Until(()=>game.atlas.routes.Any(r=>r.title==title),"UI06 shape persisted "+i);
                if(testingDone)yield break;
                var route=game.atlas.routes.First(r=>r.title==title);
                CheckCampaign(route.points.Length==3 && Mathf.Abs(Campaign.AtlasLength(route.points,i==1)-length)<.01f,"UI06 saved points and length "+i);
                if(i==2)
                {
                    float row=472+40*game.AtlasPositions(game.map).Count();
                    yield return PressAt(1060,row);
                    CheckCampaign(game.selectedRoute==route.id,"UI06 open named route");
                    if(testingDone)yield break;
                    if(game.atlas.nav)
                    {
                        yield return PressAt(1060,row+40);
                        CheckCampaign(game.targetRoute==route.id && game.targetPoint==0,"UI06 first target");
                        yield return PressAt(1060,row+80);
                        CheckCampaign(game.targetRoute==route.id && game.targetPoint==1,"UI06 next target replaces first");
                        yield return ShotCampaign("atlas-target");
                    }
                }
                game.AtlasSend("unroute",new Campaign.AtlasAction{id=route.id});
                yield return Until(()=>game.atlas.routes.All(r=>r.id!=route.id),"UI06 removed test drawing "+i);
                if(testingDone)yield break;
            }
            yield return AtlasContext06(455,420);
            yield return PressAt(1220,503);
            CheckCampaign(game.fieldOrders && game.noteEditing && game.noteLink.StartsWith("place:",StringComparison.Ordinal),"UI06 private note from map");
            if(testingDone)yield break;
            game.noteTitle="Ориентир";game.noteBody="Синий шлагбаум";
            yield return PressAt(682,535);
            yield return PressAt(1150,535);
            yield return Until(()=>game.atlas.entries.Any(e=>e.kind=="note" && e.title=="Ориентир" && e.pinned),"UI06 saved pinned note");
            if(testingDone)yield break;
            game.journalSearch="шлагбаум";yield return null;
            var found=game.JournalMatches().ToArray();
            CheckCampaign(found.Length==1 && found[0].link.StartsWith("place:",StringComparison.Ordinal) && game.atlas.marks.All(m=>start.Contains(m.id)),"UI06 search and map link remain private");
            if(testingDone)yield break;
            yield return ShotCampaign("atlas-note-search");
            yield return PressAt(675,412);
            CheckCampaign(game.noteEditing,"UI06 edit found note");
            if(testingDone)yield break;
            game.noteBody="Северный шлагбаум";
            yield return PressAt(1150,535);
            yield return Until(()=>game.atlas.entries.Any(e=>e.id==found[0].id && e.text=="Северный шлагбаум"),"UI06 edited note received");
            if(testingDone)yield break;
            yield return PressAt(1140,412);
            yield return Until(()=>game.atlas.entries.All(e=>e.id!=found[0].id),"UI06 removed private note");
            if(testingDone)yield break;
            yield return PressAt(201,139);
            if(game.atlas.entries.Any(e=>e.kind=="task"))
            {
                for(int i=0;i<4;i++)yield return PressAt(615+i*196,189);
                CheckCampaign(game.atlasFilter.All(s=>!string.IsNullOrEmpty(s)),"UI06 all four task filters activated");
                yield return ShotCampaign("atlas-filters");
                yield return PressAt(201,139);
            }
            yield return PressAt(710,139);
            game.journalSearch="Новость 806";yield return null;
            var news=game.JournalMatches().SingleOrDefault();
            var history=game.atlas.entries.SingleOrDefault(e=>e.kind=="history" && e.title=="Событие 806");
            CheckCampaign(history!=null && news?.link=="entry:"+history.id,"UI06 prepared chronicle points to known event");
            if(testingDone)yield break;
            yield return ShotCampaign("chronicle-link");
            yield return PressAt(1110,365);
            CheckCampaign(game.journalTab==1 && game.journalId==history.id && game.journalSearch=="","UI06 pointer opens linked history entry");
            if(testingDone)yield break;
            yield return ShotCampaign("chronicle-event");
            yield return PressAt(823,71);
            CheckCampaign(!game.fieldOrders && game.window==Campaign.Window.Map,"UI06 return to map after tools");
        }
    }
}
