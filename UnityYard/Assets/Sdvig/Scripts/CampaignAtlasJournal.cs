using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using UnityEngine;
using P=Sdvig.Yard.EntryPalette;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        static readonly string[] journalKinds={"task","history","dossier","news","note","order","vote"};
        static readonly string[] journalTitles={"Активные","История","Досье","Хроника","Заметки","Заказы","Общие решения"};
        static readonly string[] filterTitles={"Район","Фракция","Статус","Тип"};
        static readonly string[] wireFields={"title","text","detail","source"};
        static readonly string[] fieldNames={"Заголовок","Текст","Подробности","Источник"};
        internal string journalSearch="",noteLink="",noteTitle="",noteBody="";
        internal readonly string[] atlasFilter={"","","",""};
        internal bool noteEditing,notePinned;
        internal int noteId;
        internal AtlasAction shareAction;
        int shareField,sharePeer;
        bool journalDetail,leaveConfirm;
        Vector2 journalList,journalBody,voteScroll;
        static string FilterValue(AtlasEntry e,int i)=>i switch
        {0=>Status(e.zone),1=>e.faction,2=>e.status,_=>e.type};
        internal IEnumerable<AtlasEntry> JournalMatches()
        {
            if(atlas==null)yield break;
            foreach(var e in atlas.entries.Where(e=>e.kind==journalKinds[journalTab]).OrderByDescending(e=>e.pinned).ThenByDescending(e=>e.tick))
            {
                if(!string.IsNullOrWhiteSpace(journalSearch) &&
                    string.Join(" ",e.title,e.text,e.source,e.detail,e.status,e.faction).IndexOf(journalSearch.Trim(),StringComparison.OrdinalIgnoreCase)<0)continue;
                if(journalTab<=1 && Enumerable.Range(0,4).Any(i=>atlasFilter[i]!="" && FilterValue(e,i)!=atlasFilter[i]))continue;
                yield return e;
            }
        }
        internal void SelectJournal(AtlasEntry entry)
        {
            if(entry==null || !atlas.entries.Any(e=>e.id==entry.id))return;
            int tab=Array.IndexOf(journalKinds,entry.kind);
            if(tab<0)return;
            CloseAtlasEditor();journalTab=tab;journalSearch="";journalId=entry.id;journalDetail=true;
            journalBody=journalList=Vector2.zero;Array.Fill(atlasFilter,"");
        }
        internal void BeginNote(AtlasEntry note)
        {
            CloseAtlasEditor();journalTab=4;noteEditing=true;noteId=note?.id??0;noteLink=note?.link??"";
            noteTitle=note?.title??"";noteBody=note?.text??"";notePinned=note?.pinned??false;
            journalBody=Vector2.zero;
        }
        internal void SaveAtlasNote()
        {
            AtlasSend("note",new AtlasAction{id=noteId,title=noteTitle,text=noteBody,link=noteLink,pinned=notePinned});
            journalId=noteId;journalSearch="";noteEditing=false;unfocus=true;
        }
        void NoteEditor()
        {
            AtlasText(576,230,698,38,"ЛИЧНАЯ ЗАМЕТКА    /    доступна только вам",18,P.Accent);
            noteTitle=Edit(576,274,705,38,"atlas-note-title",noteTitle,80);
            Fill(576,322,705,134,P.Panel);
            GUI.SetNextControlName("atlas-note-body");
            var style=new GUIStyle(inputStyle){wordWrap=true,alignment=TextAnchor.UpperLeft};
            noteBody=GUI.TextArea(new Rect(582,328,693,122),noteBody,1000,style);
            var choices=new List<(string key,string title)>{("","Без привязки")};
            if(noteLink.StartsWith("place:"))choices.Add((noteLink,"Точка на карте • "+noteLink.Substring(6)));
            foreach(var e in atlas.entries.Where(e=>e.kind is "task" or "dossier"))choices.Add(("entry:"+e.id,e.title));
            foreach(var item in (stock?.bag??Array.Empty<Find>()).Concat(stock?.personal??Array.Empty<Find>()).Where(i=>i!=null))
                choices.Add(("item:"+item.id,goods.TryGetValue(item.key,out var def)?def.name:item.key));
            int idx=choices.FindIndex(c=>c.key==noteLink);
            if(AtlasButton(576,466,705,38,"Привязка   /   "+(idx<0?"Недоступна":choices[idx].title)+"   ›"))
                noteLink=choices[(idx+1)%choices.Count].key;
            if(AtlasButton(576,516,222,40,notePinned?"Закреплена":"Закрепить",notePinned))notePinned=!notePinned;
            if(AtlasButton(804,516,222,40,"Отмена"))CloseAtlasEditor();
            if(AtlasButton(1032,516,249,40,"Сохранить",true,!string.IsNullOrWhiteSpace(noteBody)))SaveAtlasNote();
        }
        void AtlasJournal()
        {
            for(int i=0;i<journalTitles.Length;i++)
                if(AtlasButton(125+i*170,118,166,42,journalTitles[i],journalTab==i))
                {
                    CloseAtlasEditor();journalTab=i;journalId=0;journalDetail=false;journalSearch="";
                    Array.Fill(atlasFilter,"");journalList=journalBody=Vector2.zero;
                    if(i==6)decisionAlert=false;
                }
            if(journalTab==5 && state.early?.orders!=null){Orders07(true);return;}
            if(journalTab==6){Decisions();return;}
            AtlasText(125,170,75,38,"Поиск",15,P.Secondary);
            journalSearch=Edit(197,170,322,38,"atlas-search",journalSearch,100);
            if(journalTab<=1)
            {
                for(int i=0;i<4;i++)
                {
                    var opts=atlas.entries.Where(e=>e.kind==journalKinds[journalTab]).Select(e=>FilterValue(e,i))
                        .Where(s=>!string.IsNullOrEmpty(s)).Distinct().Prepend("").ToArray();
                    if(AtlasButton(530+i*196,170,191,38,(atlasFilter[i]==""?filterTitles[i]:atlasFilter[i])+"  ›",atlasFilter[i]!=""))
                    {atlasFilter[i]=opts[(Array.IndexOf(opts,atlasFilter[i])+1)%opts.Length];journalList=Vector2.zero;}
                }
            }
            else if(journalTab==4 && AtlasButton(1063,170,246,38,"+ Личная заметка",true))BeginNote(null);
            var entries=JournalMatches().ToArray();
            var current=entries.FirstOrDefault(e=>e.id==journalId)??entries.FirstOrDefault();
            journalList=AtlasBegin(new Rect(125,221,412,456),journalList,new Rect(0,0,410,entries.Length*62));
            if(entries.Length==0)AtlasText(8,8,388,42,"Нет доступных записей",16,P.Secondary);
            for(int i=0;i<entries.Length;i++)
            {
                var e=entries[i];
                if(AtlasButton(0,i*62,408,57,(e.pinned?"•  ":"")+(string.IsNullOrEmpty(e.title)?e.text:e.title),e==current && !noteEditing))
                {
                    CloseAtlasEditor();journalId=e.id;journalBody=Vector2.zero;journalDetail=false;
                }
            }
            AtlasEnd(ref journalList);
            Fill(550,222,1,455,P.Line);
            if(noteEditing){NoteEditor();return;}
            if(shareAction!=null){SharePreview();return;}
            if(current==null){AtlasText(576,235,696,44,"Измените запрос или выберите другой раздел.",16,P.Secondary);return;}
            var rows=current.items??Array.Empty<AtlasItem>();
            float textHeight=FieldHeight(current.text),detailHeight=FieldHeight(current.detail);
            float content=350+textHeight+(journalDetail?detailHeight+rows.Length*90+110:0);
            journalBody=AtlasBegin(new Rect(570,220,741,458),journalBody,new Rect(0,0,732,content));
            AtlasText(0,0,725,38,current.title,21,P.Accent);
            AtlasText(0,40,725,30,string.Join("    •    ",new[]{current.status,current.source,current.faction,current.type,
                current.tick>0?Clock((int)(current.tick/30)):""}.Where(s=>!string.IsNullOrEmpty(s))),15,P.Secondary);
            AtlasText(0,78,720,textHeight,current.text,17,P.Text,TextAnchor.UpperLeft,true);
            float y=84+textHeight;
            if(AtlasButton(0,y,210,35,journalDetail?"Свернуть":"Подробности",journalDetail))journalDetail=!journalDetail;
            if(current.zone!=0 && AtlasButton(216,y,180,35,"На карту"))
            {atlasZone=current.zone;fieldOrders=false;level=0;follow=0;}
            if(!string.IsNullOrEmpty(current.link))
            {
                var link=current.link.Split(':');
                if(link.Length==2 && link[0]=="entry" && int.TryParse(link[1],out int id))
                {
                    var linked=atlas.entries.FirstOrDefault(e=>e.id==id);
                    if(linked!=null && AtlasButton(403,y,318,35,"Открыть • "+linked.title))SelectJournal(linked);
                }
                else if(link.Length==4 && link[0]=="place" && int.TryParse(link[1],out int area) &&
                    float.TryParse(link[2],NumberStyles.Float,CultureInfo.InvariantCulture,out float px) &&
                    float.TryParse(link[3],NumberStyles.Float,CultureInfo.InvariantCulture,out float pz) &&
                    AtlasButton(403,y,318,35,"Открыть место • "+Status(area)))
                {
                    linkedPlace=atlasZone=area;linkedPosition=new Vector2(px,pz);centerLinkedPlace=true;
                    level=0;fieldOrders=false;follow=0;
                }
                else if(link.Length==2 && link[0]=="item")AtlasText(403,y,318,35,"Предмет № "+link[1],15,P.Secondary);
            }
            y+=45;
            if(journalDetail)
            {
                AtlasText(0,y,724,detailHeight,current.detail,16,P.Text,TextAnchor.UpperLeft,true);y+=detailHeight;
                foreach(var item in rows)
                {
                    AtlasText(0,y,722,29,(goods.TryGetValue(item.key,out var def)?def.name:item.key)+"    /    Сдано "+item.given+" из "+item.needed,16,P.Accent);
                    AtlasText(0,y+33,722,35,"При себе "+item.carried+"    •    Схрон "+item.stash+"    •    Общий склад "+item.common+(item.stale?"    /    Последние сведения":""),15,P.Secondary);
                    y+=90;
                }
            }
            if(current.kind=="note")
            {
                if(AtlasButton(0,y,226,36,"Изменить"))BeginNote(current);
                if(AtlasButton(232,y,226,36,current.pinned?"Открепить":"Закрепить"))
                    AtlasSend("note",new AtlasAction{id=current.id,title=current.title,text=current.text,link=current.link,pinned=!current.pinned});
                if(AtlasButton(464,y,226,36,"Удалить"))AtlasSend("remove",new AtlasAction{id=current.id});
                y+=46;
            }
            var peers=atlas.members.Where(a=>a.active && a.id!=state.me.id).ToArray();
            if(peers.Length>0)
            {
                sharePeer=Mathf.Clamp(sharePeer,0,peers.Length-1);
                AtlasText(0,y,720,32,"Передать одно поле напарнику",15,P.Secondary);y+=36;
                if(AtlasButton(0,y,221,37,peers[sharePeer].name+"  ›"))sharePeer=(sharePeer+1)%peers.Length;
                if(AtlasButton(227,y,215,37,fieldNames[shareField]+"  ›"))shareField=(shareField+1)%4;
                string val=shareField switch{0=>current.title,1=>current.text,2=>current.detail,_=>current.source};
                if(AtlasButton(448,y,270,37,"Предпросмотр",false,!string.IsNullOrWhiteSpace(val)))
                {
                    shareAction=new AtlasAction{id=current.id,peer=peers[sharePeer].id,field=wireFields[shareField],preview=val};
                    atlas.preview="";AtlasSend("preview",shareAction);journalBody=Vector2.zero;
                }
            }
            AtlasEnd(ref journalBody);
        }
        static float FieldHeight(string s)=>string.IsNullOrEmpty(s)?0:Mathf.Max(44,(s.Split('\n').Sum(line=>Mathf.Max(1,Mathf.CeilToInt(line.Length/62f))))*25+12);
        void SharePreview()
        {
            bool ready=shareAction.preview==atlas.preview && !string.IsNullOrWhiteSpace(atlas.preview);
            AtlasText(576,225,710,42,"ПОЛУЧАТЕЛЬ    /    "+AtlasName(shareAction.peer),19,P.Accent);
            string shown=ready?atlas.preview:"Ожидание подтверждения сервера…";
            float height=FieldHeight(shown);
            journalBody=AtlasBegin(new Rect(576,280,716,302),journalBody,new Rect(0,0,712,height));
            AtlasText(0,0,700,height,shown,17,P.Text,TextAnchor.UpperLeft,true);
            AtlasEnd(ref journalBody);
            if(AtlasButton(576,595,345,44,"Отмена")){CloseAtlasEditor();return;}
            if(AtlasButton(931,595,345,44,"Передать только это поле",true,ready))
            {AtlasSend("share",shareAction);shareAction=null;}
        }

        void Decisions()
        {
            float height=atlas.decisions.Sum(d=>136+42*(d.votes?.Length??0))+atlas.members.Length*46+98;
            voteScroll=AtlasBegin(new Rect(125,178,1186,570),voteScroll,new Rect(0,0,1180,height));
            float y=0;
            foreach(var d in atlas.decisions.OrderBy(d=>d.result!=0))
            {
                AtlasText(0,y,1170,36,d.title+"    /    "+(d.result==0?"Требуется единогласие":d.options[d.result-1]),20,P.Accent);y+=38;
                AtlasText(0,y,1170,31,d.text,16);y+=35;
                foreach(var vote in d.votes??Array.Empty<AtlasMember>())
                {
                    AtlasText(12,y,480,38,vote.name+(vote.online?"":"   •   отсутствует"),16,P.Secondary);
                    AtlasText(505,y,640,38,vote.choice==0?"Ожидается голос":d.options[vote.choice-1],16);
                    y+=42;
                }
                if(d.result==0)
                {
                    int mine=d.votes?.FirstOrDefault(v=>v.id==state.me.id)?.choice??0;
                    for(int i=0;i<d.options.Length;i++)
                        if(AtlasButton(i*385,y,375,42,d.options[i],mine==i+1))AtlasSend("vote",new AtlasAction{id=d.id,choice=i+1});
                    if(AtlasButton(770,y,375,42,"Отложить и вернуться в игру")){Open(Window.None);break;}
                }
                y+=63;
            }
            AtlasText(0,y,1170,42,"СОСТАВ КАМПАНИИ    /    исключение требует согласия всех остальных",16,P.Secondary);y+=48;
            var me=atlas.members.FirstOrDefault(a=>a.id==state.me.id);
            foreach(var a in atlas.members)
            {
                AtlasText(0,y,465,40,a.name+"    /    "+(!a.active?"Вне состава":a.online?"В сети":"Отсутствует"),16);
                if(a==me && a.active)
                {
                    if(AtlasButton(480,y,450,38,leaveConfirm?"Подтвердить выход из кампании":"Покинуть состав",leaveConfirm))
                    {if(leaveConfirm)AtlasSend("leave");leaveConfirm=!leaveConfirm;}
                }
                else if(a==me && a.invited)
                {if(AtlasButton(480,y,450,38,"Принять приглашение"))AtlasSend("return");}
                else if(me?.active==true)
                {
                    if(AtlasButton(480,y,450,38,a.active?a.approved?"Голос за исключение учтён":"Голосовать за исключение":
                        a.invited?"Приглашение отправлено":"Пригласить снова",false,a.active?!a.approved:!a.invited))
                        AtlasSend(a.active?"exclude":"invite",new AtlasAction{peer=a.id});
                }
                y+=46;
            }
            AtlasEnd(ref voteScroll);
        }
    }
}
