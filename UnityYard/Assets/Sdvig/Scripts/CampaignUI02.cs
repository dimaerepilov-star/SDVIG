using System;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        static readonly string[] modes={"Повествование","Выживание","Реализм","Без права на ошибку","Свой набор"};
        static readonly string[] ruleLabels={"Голод","Жажда","Усталость","Еда","Вода","Медикаменты","Население","Прочая добыча","Экономика","Восстановление","Сутки, мин","Сезоны","События","Опыт"};
        [Serializable] sealed class Rules
        {
            public int difficulty=1,mode=-1,hunger=100,thirst=100,fatigue=100,food=100,water=100,medicine=100,
                population=100,loot=100,economy=100,recovery=100,dayMinutes=180,seasons=100,events=100,experience=100;
            public bool keepGear;
            public int[] Values=>new[]{hunger,thirst,fatigue,food,water,medicine,population,loot,economy,recovery,dayMinutes,seasons,events,experience};
            public void Change(int index,int value)
            {
                var a=Values;
                a[index]=Mathf.Clamp(value,1,500);
                hunger=a[0];thirst=a[1];fatigue=a[2];food=a[3];water=a[4];medicine=a[5];population=a[6];
                loot=a[7];economy=a[8];recovery=a[9];dayMinutes=a[10];seasons=a[11];events=a[12];experience=a[13];
                mode=4;
            }
            public static Rules Preset(int mode)
            {
                int need=mode==0?80:mode==2 || mode==3?120:100;
                int find=mode==0?120:mode==2?80:mode==3?60:100;
                return new Rules{mode=mode,keepGear=mode==0,hunger=need,thirst=need,fatigue=need,food=find,water=find,medicine=find};
            }
            public string Trophy=>keepGear?"Шанс трофея 2%   ·   Прочность 25% исходной":"Шанс трофея 4%   ·   Исходная прочность";
            public string Loss=>mode==3?"Гибель навсегда. Новый герой не наследует вещи, деньги, навыки и схрон погибшего. Общая база останется.":
                keepGear?"После гибели личное снаряжение вернётся.":"После гибели вещи останутся в рейде. Их может забрать напарник.";
        }

#pragma warning disable 0649
        [Serializable] sealed class HeroPreview { public int id,generation; public bool jacket,backpack,armored,pouch; public string name; public string[] gear; }
        [Serializable] sealed class Preview { public int group,garageLevel; public string[] projects; public HeroPreview[] heroes; }
        [Serializable] sealed class SavedPower08 { public string[] connected,tripped; }
        [Serializable] sealed class SavedBase08 { public SavedPower08 power; }
        [Serializable] sealed class SavedLocker08 { public SavedBase08 early; }
        [Serializable] sealed class SlotSnapshot
        {
            public SavedLocker08 locker;
            public string NetworkLabel
            {
                get
                {
                    var power=locker?.early?.power;
                    if(power?.connected==null || power.tripped==null)return "Сеть — нет данных";
                    return "Под питанием "+power.connected.Length+"   ·   Выбито "+power.tripped.Length;
                }
            }
            public string worldId;
            public int version,baseLevel;
            public long shiftTicks;
            public Rules rules;
            public Preview preview;
            public double calendarMinutes;
            public double ClockMinutes=>rules!=null && rules.mode>=0 && rules.dayMinutes>0?calendarMinutes:shiftTicks/(double)ShiftCycle.Frequency;
            public ShiftCycle Clock=>new ShiftCycle(ClockMinutes);
        }
#pragma warning restore 0649
        [Serializable] sealed class LastVisit { public string id; public int hero,profile; public long at; }
        WorldSlot opening,selection;
        int menuFocus;
        // Set only by the isolated IMGUI proof. Hover must never commit a selection.
        Vector2? proofHover;
        bool continueCardVisible;
        bool editRules;
        string VisitPath(WorldSlot item)=>Path.Combine(directory,"visit-"+item.Key+".json");
        void RememberLocal(Person person)
        {
            if(opening==null || !string.IsNullOrEmpty(access) || !Guid.TryParse(socket.World,out var id))return;
            var item=opening;
            opening=null;
            if(item.Named && item.id!=id.ToString("N"))return;
            try
            {
                Directory.CreateDirectory(directory);
                if(item.Named)
                {
                    string folder=Path.Combine(CampaignRoot,"Worlds",item.id);
                    string pending=Path.Combine(folder,"slot.pending.json");
                    if(File.Exists(pending))File.Move(pending,Path.Combine(folder,"slot.json"));
                }
                var record=new LastVisit{id=id.ToString("N"),hero=person.id,profile=slot,at=DateTime.UtcNow.Ticks};
                string path=VisitPath(item);
                File.WriteAllText(path+".tmp",JsonUtility.ToJson(record));
                if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);
            }
            catch(Exception e) when(e is IOException || e is UnauthorizedAccessException){Tell("Историю входа не удалось сохранить.");}
        }
        void ReadSnapshot(WorldSlot item,string save)
        {
            var snapshot=JsonUtility.FromJson<SlotSnapshot>(File.ReadAllText(save));
            if(snapshot==null || !Guid.TryParse(snapshot.worldId,out var id) || id==Guid.Empty ||
                item.Named && id.ToString("N")!=item.id) {item.problem="Идентификатор мира не совпадает с сохранением.";return;}
            item.snapshot=snapshot;
            var rules=snapshot.rules;
            if(rules!=null && rules.difficulty>=0 && rules.difficulty<=2)
            {item.difficulty=rules.difficulty;item.keepGear=rules.keepGear;}
            if(rules!=null && rules.mode>=0 && rules.mode<modes.Length && rules.dayMinutes>0)
            {item.rules=rules;item.keepGear=rules.keepGear;}
            string path=VisitPath(item);
            if(!File.Exists(path))return;
            var visit=JsonUtility.FromJson<LastVisit>(File.ReadAllText(path));
            if(visit==null || visit.id!=id.ToString("N") || visit.profile!=item.profile || visit.at<=0 || visit.at>DateTime.MaxValue.Ticks)return;
            item.visited=new DateTime(visit.at,DateTimeKind.Utc);
            if(snapshot.preview?.heroes!=null)item.hero=Array.Find(snapshot.preview.heroes,h=>h!=null && h.id==visit.hero);
        }

        void TitleInput()
        {
            if(KeyDown(KeyCode.Escape) || bindings.Down("menu")){BackToTitle();return;}
            int move=bindings.Down("dispatchUp")?-1:bindings.Down("dispatchDown")?1:0;
            bool accept=bindings.Down("start");
            if(titlePage==TitlePage.Home)
            {
                if(move!=0)do menuFocus=(menuFocus+move+6)%6;while(worlds.Count==0 && (menuFocus==0 || menuFocus==2));
                if(accept)ChooseHome(menuFocus);
            }
            else if(titlePage==TitlePage.Load && worlds.Count>0)
            {
                if(move!=0)
                {
                    int i=(worlds.IndexOf(selection)+move+worlds.Count)%worlds.Count;
                    selection=worlds[i];listPage=i/5;
                }
                if(accept)PlaySlot(selection,false);
            }
            else if(accept && titlePage==TitlePage.Create)NextCreation();
            else if(accept && titlePage==TitlePage.Character)PlaySlot(draft,true);
        }
        void ChooseHome(int index)
        {
            clearFocus=true;error=null;
            switch(index)
            {
                case 0:if(worlds.Count>0)PlaySlot(worlds[0],false);break;
                case 1:
                    draft=new WorldSlot{title="Смена "+(worlds.Count+1),rules=Rules.Preset(1)};
                    slot=1;nickname="";editRules=expanded=false;
                    inviteAfterStart=Array.IndexOf(Environment.GetCommandLineArgs(),"-startCoop")>=0;
                    titlePage=TitlePage.Create;break;
                case 2:if(worlds.Count>0){listPage=0;selection=worlds[0];titlePage=TitlePage.Load;}break;
                case 3:titlePage=TitlePage.Visit;break;
                case 4:OpenControls();break;
                case 5:Application.Quit();break;
            }
        }
        void NextCreation()
        {
            if(string.IsNullOrWhiteSpace(draft.title)){error="Укажи название мира.";return;}
            if(editRules){PlaySlot(draft,false);return;}
            clearFocus=true;error=null;titlePage=TitlePage.Character;
        }
    }
}
