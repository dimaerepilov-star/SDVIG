using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Sdvig.Yard
{
    internal sealed partial class YardControls
    {
        [Serializable] internal sealed class Binding
        {
            public string id,title,category,primary,secondary="",mode="Press";
            internal Binding Clone() => (Binding)MemberwiseClone();
        }

        [Serializable] internal sealed class Profile
        {
            public string name="Основной";
            public Binding[] bindings;
            public float hold=.35f,dbl=.3f;
            public int ui=100,text=100,hints=100,cursor=100,density=1;
            public int ownGrid=100,lootGrid=100,baseGrid=100,folded04,pinned04;
            public int atlasLayers=127,atlasDefaults;
            public string sort04="size";
            public int discardMode04,discardLimit04=10000;
            public bool central,effects=true,transparency=true,blur,noise;
            public bool threshold06,indicator06=true,binaural06=true,limiter06=true;
            public int sensitivity06=8,local06=100,receive06=100,level06=1,visible06=7,alerts06=7,first06,dynamics06;
            public string microphone06="",output06="";
            public Camera03 camera=new Camera03();
            public HudLayout.Data hud=new HudLayout.Data();
            public string[] favorites=Array.Empty<string>();
            internal Profile Clone()
            {
                var copy=(Profile)MemberwiseClone();
                copy.camera=camera?.Clone()??new Camera03();
                copy.hud=hud?.Clone()??new HudLayout.Data();
                copy.bindings=bindings.Select(b=>b.Clone()).ToArray();
                copy.favorites=(string[])favorites.Clone();
                return copy;
            }
        }

        sealed class Command
        {
            internal readonly Binding initial;
            internal readonly string[] contexts;
            internal Command(string id,string title,string category,string key,string contexts)
            {
                initial=new Binding{id=id,title=title,category=category,primary=key};
                if(id=="rotate")initial.secondary="Mouse1";
                this.contexts=contexts.Split(' ');
            }
        }

        const string Move="Движение",Fight="Бой",World="Взаимодействие",Windows="Окна",Bench="Мастерская",Lines="Выбор линии";
        const string Play="field hub",Sections="field pack care map base report orders skills bench rack";
        static readonly Command[] commands={
            new Command("forward","Вперёд",Move,"W",Play+" pack"),
            new Command("back","Назад",Move,"S",Play+" pack"),
            new Command("left","Влево",Move,"A",Play+" pack"),
            new Command("right","Вправо",Move,"D",Play+" pack"),
            new Command("run","Бег и усиленное действие",Move,"Shift",Play),
            new Command("lookLeft","Взгляд влево",Move,"LeftArrow",Play),
            new Command("lookRight","Взгляд вправо",Move,"RightArrow",Play),
            new Command("lookUp","Взгляд вверх",Move,"UpArrow",Play),
            new Command("lookDown","Взгляд вниз",Move,"DownArrow",Play),
            new Command("crouch","Присесть",Move,"C",Play),
            new Command("prone","Лечь",Move,"Z",Play),
            new Command("jump","Прыжок",Move,"Space",Play),
            new Command("aim","Прицеливание",Fight,"Mouse1","field"),
            new Command("fire","Огонь",Fight,"Mouse0","field"),
            new Command("reload","Перезарядить",Fight,"R","field"),
            new Command("hand1","Первая рука",Fight,"Alpha1","field"),
            new Command("hand2","Вторая рука",Fight,"Alpha2","field"),
            new Command("heal","Лечение",Fight,"H","field"),
            new Command("interact","Взаимодействие",World,"F","field pack hub"),
            new Command("extract","Выход или возврат",World,"E","field"),
            new Command("cancel","Прервать действие",World,"X","field"),
            new Command("drag","Тащить или нести",World,"T","field"),
            new Command("rotate","Повернуть предмет",World,"R","pack"),
            new Command("quickMove","Быстрый перенос",World,"Ctrl+Mouse0","pack base"),
            new Command("highlight","Подсветка",World,"Shift","pack"),
            new Command("settings","Настройки",Windows,"F10",Sections+" hub lines modal menu"),
            new Command("inspect","Осмотр",World,"Mouse1","hub"),
            new Command("menu","Меню",Windows,"F2",Sections+" hub lines modal menu"),
            new Command("help","Справка",Windows,"F1",Sections+" hub lines modal"),
            new Command("pack","Снаряжение",Windows,"Tab",Sections),
            new Command("care","Здоровье",Windows,"I",Sections),
            new Command("map","Карта",Windows,"M",Sections),
            new Command("orders","Задания",Windows,"K",Sections),
            new Command("skills","Навыки",Windows,"P",Sections),
            new Command("hud","Отображение интерфейса",Windows,"F3","field"),
            new Command("level","Сменить этаж",Windows,"Q","map base"),
            new Command("home","На базу",Windows,"G","base bench rack pack hub"),
            new Command("garage","Гараж",Windows,"J","base bench rack"),
            new Command("station","Рабочее место",Windows,"Y","hub"),
            new Command("hubHud","Интерфейс поселения",Windows,"H","hub"),
            new Command("mute","Отключить звук",Windows,"M","hub"),
            new Command("view","Свободный взгляд в поселении",Windows,"V","hub"),
            new Command("inspection","Проверка задания",Windows,"Q","hub"),
            new Command("outfitNext","Следующая одежда",Windows,"J","hub"),
            new Command("outfitPrev","Предыдущая одежда",Windows,"B","hub"),
            new Command("worker","Сменить работника",Windows,"N","hub"),
            new Command("art","Сменить оформление",Windows,"F3","hub"),
            new Command("unload","Разгрузить",World,"T","hub"),
            new Command("hubAction","Осмотр или терминал",World,"E","hub dispatch"),
            new Command("nextRound","Следующий раунд",World,"R","hub"),
            new Command("dispatch","Диспетчерская",Windows,"Tab","hub dispatch"),
            new Command("activatePad","Подтвердить на цифровой панели",Lines,"KeypadEnter","dispatch"),
            new Command("dispatchLeft","Выбор влево",Lines,"LeftArrow","dispatch"),
            new Command("dispatchRight","Выбор вправо",Lines,"RightArrow","dispatch"),
            new Command("dispatchUp","Выбор вверх",Lines,"UpArrow","dispatch menu"),
            new Command("dispatchDown","Выбор вниз",Lines,"DownArrow","dispatch menu"),
            new Command("dispatchSpace","Действие на схеме",Lines,"Space","dispatch"),
            new Command("guide","Памятка",Lines,"H","lines dispatch"),
            new Command("start","Начать",Lines,"Return","lines dispatch menu"),
            new Command("line1","Линия 1",Lines,"Alpha1","lines dispatch"),
            new Command("line2","Линия 2",Lines,"Alpha2","lines dispatch"),
            new Command("line3","Линия 3",Lines,"Alpha3","lines dispatch"),
            new Command("undo","Отменить операцию",Bench,"Ctrl+Z","bench rack"),
            new Command("delete","Удалить деталь",Bench,"Delete","bench"),
            new Command("zoomIn","Приблизить",Bench,"WheelUp","bench rack"),
            new Command("zoomOut","Отдалить",Bench,"WheelDown","bench rack"),
            new Command("orbit","Вращать обзор",Bench,"Mouse1","bench rack"),
            new Command("grab","Взять деталь или вращать",Bench,"Mouse0","bench rack"),
            new Command("freeLook","Свободный взгляд в вылазке",Move,"V","field"),
            new Command("checkAmmo","Проверить магазин",Fight,"L","field"),
            new Command("quickSlots","Показать оружейные ячейки",Fight,"B","field"),
            new Command("group","Группа",Windows,"F9","base field bench rack modal"),
            new Command("progress","Ход задания",Windows,"N","field"),
            new Command("use1","Быстрый слот 1",Fight,"Alpha3","field pack"),
            new Command("use2","Быстрый слот 2",Fight,"Alpha4","field pack"),
            new Command("use3","Быстрый слот 3",Fight,"Alpha5","field pack"),
            new Command("use4","Быстрый слот 4",Fight,"Alpha6","field pack"),
            new Command("use5","Быстрый слот 5",Fight,"Alpha7","field pack"),
            new Command("use6","Быстрый слот 6",Fight,"Alpha8","field pack"),
            new Command("use7","Быстрый слот 7",Fight,"Alpha9","field pack"),
            new Command("use8","Быстрый слот 8",Fight,"Alpha0","field pack"),
            new Command("wear04","Быстро надеть",World,"Alt+Mouse0","pack"),
            new Command("discard04","Выбросить",World,"Delete","pack"),
            new Command("dropPack04","Сбросить рюкзак",World,"J","field"),
            new Command("putPack04","Поднять рюкзак",World,"U","field"),
            new Command("atlasMark","Отметка на карте",World,"F6","map"),
            new Command("chat06","Текстовый чат",Windows,"Return","field base bench rack chat"),
            new Command("nextChat06","Канал чата",Windows,"Tab","chat"),
            new Command("talk06","Местная речь",World,"O","field base"),
            new Command("radio06","Передача по рации",World,"Y","field base"),
            new Command("tune06","Настройка рации",Windows,"F11","field base"),
            new Command("level06","Громкость речи",World,"F7","field base"),
            new Command("channel06","Канал рации",World,"F5","field base"),
            new Command("wheel06","Быстрые команды",World,"F4","field base"),
            new Command("action060","Держать позицию",World,"Keypad1","field base"),
            new Command("action061","Вперёд",World,"Keypad2","field base"),
            new Command("action062","Нужна помощь",World,"Keypad3","field base"),
            new Command("action063","Подойди",World,"Keypad4","field base"),
            new Command("action064","Жест · стоп",World,"Keypad5","field base"),
            new Command("action065","Жест · за мной",World,"Keypad6","field base")
        };
        static readonly Dictionary<string,Command> byId=commands.ToDictionary(c=>c.initial.id);
        static Binding[] Defaults()=>commands.Select(c=>c.initial.Clone()).ToArray();
        static bool Overlap(string a,string b)=>byId[a].contexts.Intersect(byId[b].contexts).Any();

        internal static string Bind(Profile p,string id,int slot,string chord,bool replace=false)
        {
            if(slot!=0 && slot!=1)throw new ArgumentOutOfRangeException(nameof(slot));
            var target=p.bindings.Single(b=>b.id==id);
            chord=Canonical(chord);
            CheckMode(target.mode,chord);
            var conflicts=new List<string>();
            foreach(var b in p.bindings)
            {
                if(chord=="" || !Overlap(id,b.id))continue;
                bool first=(b!=target || slot!=0) && b.primary==chord;
                bool second=(b!=target || slot!=1) && b.secondary==chord;
                if(first || second)conflicts.Add(b.title);
                if(replace && first)b.primary="";
                if(replace && second)b.secondary="";
            }
            if(!replace && conflicts.Count>0)return string.Join(", ",conflicts);
            if(slot==0)target.primary=chord;
            else target.secondary=chord;
            return null;
        }

        static void CheckMode(string mode,string chord)
        {
            if(mode=="Hold" && !string.IsNullOrEmpty(chord) && Wheel(chord.Split('+').Last()))
                throw new InvalidOperationException("Прокрутку колеса нельзя удерживать. Выберите другой режим или замените прокрутку кнопкой.");
        }

        internal static void SetMode(Binding b,string mode)
        {
            CheckMode(mode,b.primary);
            CheckMode(mode,b.secondary);
            b.mode=mode;
        }

        internal static string Reset(Profile p,string id=null,string category=null,bool replace=false)
        {
            bool Selected(Binding b)=>(id==null || b.id==id) && (category==null || b.category==category);
            var selected=p.bindings.Where(Selected).ToArray();
            if(!replace && selected.Length!=p.bindings.Length)
            {
                var conflicts=new List<string>();
                foreach(var other in p.bindings.Where(b=>!Selected(b)))
                {
                    foreach(var b in selected)
                    {
                        if(!Overlap(other.id,b.id))continue;
                        var original=byId[b.id].initial;
                        if(Uses(original.primary) || Uses(original.secondary))
                            conflicts.Add(b.title+" → "+other.title);
                    }
                    bool Uses(string key)=>key!="" && (other.primary==key || other.secondary==key);
                }
                if(conflicts.Count>0)return string.Join(", ",conflicts);
            }
            foreach(var b in selected)
            {
                b.mode="Press";
                var original=byId[b.id].initial;
                Bind(p,b.id,0,original.primary,true);
                Bind(p,b.id,1,original.secondary,true);
            }
            if(id==null && category==null){p.hold=.35f;p.dbl=.3f;}
            return null;
        }

        static string Key(string key)=>key switch {
            "LeftControl" or "RightControl"=>"Ctrl",
            "LeftShift" or "RightShift"=>"Shift",
            "LeftAlt" or "RightAlt"=>"Alt",
            _=>key
        };
        static readonly KeyCode[] keys=Enum.GetValues(typeof(KeyCode)).Cast<KeyCode>()
            .Where(k=>k!=KeyCode.None && k!=KeyCode.Escape && (int)k<=(int)KeyCode.Mouse6).Distinct().ToArray();
        static readonly Dictionary<KeyCode,string> names=keys.ToDictionary(k=>k,k=>Key(k.ToString()));
        static readonly HashSet<string> allowed=new HashSet<string>(names.Values){"WheelUp","WheelDown"};
        static bool Wheel(string s)=>s=="WheelUp" || s=="WheelDown";
        static int Rank(string s)=>s=="Ctrl"?0:s=="Shift"?1:s=="Alt"?2:3;
        static string Canonical(string chord)
        {
            if(chord=="")return "";
            var parts=chord.Split('+').Select(Key).ToArray();
            if(parts.Length>5 || parts.Distinct().Count()!=parts.Length || parts.Any(k=>!allowed.Contains(k)) ||
                parts.Take(parts.Length-1).Any(Wheel))throw new ArgumentException("Недопустимая комбинация");
            return string.Join("+",parts.Take(parts.Length-1).OrderBy(Rank).ThenBy(k=>k,StringComparer.Ordinal).Concat(parts.Skip(parts.Length-1)));
        }
        internal static string Label(string chord)
        {
            if(string.IsNullOrEmpty(chord))return "—";
            return string.Join("+",chord.Split('+').Select(k=>k switch {
                "WheelUp"=>"Колесо ↑","WheelDown"=>"Колесо ↓","Return"=>"Enter","Space"=>"Пробел",
                "LeftArrow"=>"←","RightArrow"=>"→","UpArrow"=>"↑","DownArrow"=>"↓",
                _ when k.StartsWith("Mouse") && k.Length==6=>"Mouse "+(k[5]-'0'+1),
                _ when k.StartsWith("Alpha")=>k.Substring(5), _=>k
            }));
        }
        static string Id(KeyCode k,string context)
        {
            if(!names.TryGetValue(k,out var key))return null;
            foreach(var c in commands)
                if(c.initial.primary==key && Array.IndexOf(c.contexts,context)>=0)return c.initial.id;
            return null;
        }
        internal string Hint(KeyCode k,string context="field")=>Hint(Id(k,context));
        internal string Hint(string id)
        {
            var b=Array.Find(Current.bindings,x=>x.id==id);
            if(b==null)return "—";
            if(b.primary=="")return Label(b.secondary);
            return Label(b.primary)+(b.secondary==""?"":" / "+Label(b.secondary));
        }
    }
}

