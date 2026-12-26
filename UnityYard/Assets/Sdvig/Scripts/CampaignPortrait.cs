using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        // The small stage is outside both play spaces. It uses the same rig and outfit as co-op.
        const int PortraitLayer=29;
        const int PortraitWidth=214,PortraitHeight=332;
        static readonly Vector3 Studio=new Vector3(384,64,-384);
        Camera portraitCamera;
        RenderTexture portrait;
        YardAvatar mannequin;
        ArmPose pose;
        Part[] picturedGear;
        Transform picturedModel;
        Renderer[] picturedParts;
        float framedAngle;
        float portraitAngle=139,pressAngle;
        bool turning;
        internal bool PortraitActive=>portraitCamera && portrait && portrait.IsCreated();

        void CreatePortrait()
        {
            var stage=CampaignLibrary.Root(null,"Примерочная");
            stage.position=Studio+new Vector3(0,.965f,-4);
            portrait=new RenderTexture(PortraitWidth*2,PortraitHeight*2,24,RenderTextureFormat.ARGB32)
            {
                name="Снаряжение игрока",antiAliasing=2,filterMode=FilterMode.Bilinear
            };
            portraitCamera=stage.gameObject.AddComponent<Camera>();
            portraitCamera.targetTexture=portrait;
            portraitCamera.clearFlags=CameraClearFlags.SolidColor;
            portraitCamera.backgroundColor=C("263530");
            portraitCamera.orthographic=true;
            portraitCamera.orthographicSize=1.045f;
            portraitCamera.cullingMask=1<<PortraitLayer;
            portraitCamera.nearClipPlane=.1f;
            portraitCamera.farClipPlane=7;
            portraitCamera.allowHDR=false;
            portraitCamera.useOcclusionCulling=false;
            void Lamp(string name,Vector3 position,Color color,float power)
            {
                var node=CampaignLibrary.Root(stage,name);
                node.position=Studio+position;
                var lamp=node.gameObject.AddComponent<Light>();
                lamp.cullingMask=1<<PortraitLayer;
                lamp.type=LightType.Point;
                lamp.color=color;
                lamp.intensity=power;
                lamp.range=6;
            }
            Lamp("Лицо",new Vector3(-1.5f,2.4f,-2.2f),C("FFEBCE"),6.5f);
            Lamp("Контур",new Vector3(1.25f,1.9f,1.1f),C("B6DCE5"),6f);
            int id=state.me.id;
            mannequin=new YardAvatar(host.prefab,id,3+(id&1),Studio,portraitAngle,true);
            mannequin.Root.GetComponent<YardFootsteps>().enabled=false;
            foreach(var renderer in mannequin.Root.GetComponentsInChildren<Renderer>(true))
            {
                renderer.gameObject.layer=PortraitLayer;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
            pose=new ArmPose(mannequin.Rig);
        }

        void RenderPortrait()
        {
            if(!portraitCamera)CreatePortrait();
            var me=state.me;
            if(!Same(picturedGear,me.gear))
            {
                if(picturedModel){picturedModel.gameObject.SetActive(false);Object.Destroy(picturedModel.gameObject);}
                picturedGear=me.gear;
                picturedModel=art.Rig(CampaignLibrary.Keys(me.gear),mannequin.Root,PortraitLayer);
                picturedModel.localPosition=new Vector3(.11f,1.145f,.33f);
                picturedModel.localRotation=Quaternion.Euler(10,-90,0);
                picturedModel.localScale=Vector3.one*.123f;
                picturedParts=picturedModel.GetComponentsInChildren<Renderer>();
                framedAngle=float.NaN;
            }
            var suit=me.outfit;
            mannequin.Sync(Studio,portraitAngle,false,false,false,suit?.jacket??true,state.manual || (suit?.backpack??true),suit?.foreman??false,stock.vest>0 || HasBody,stock.pouch>0);
            mannequin.Dress(stock.vest>0?goods[stock.chest.key].cut:0,stock.head?.id>0?goods[stock.head.key].cut:0,state.manual?stock.width:0);
            mannequin.Clothes04(System.Array.Find(state.team,m=>m.id==me.id)?.clothes);
            mannequin.Root.rotation=Quaternion.Euler(0,portraitAngle,0);
            pose.Hold(picturedModel);
            if(framedAngle!=portraitAngle)
            {
                // Leave room for the pack and for long items as the model turns sideways.
                var frame=new Bounds(Studio+Vector3.up,new Vector3(.9f,2,1));
                foreach(var part in picturedParts)frame.Encapsulate(part.bounds);
                portraitCamera.transform.position=new Vector3(frame.center.x,Studio.y+.965f,Studio.z-4);
                portraitCamera.orthographicSize=Mathf.Max(1.045f,(frame.extents.x+.065f)*PortraitHeight/PortraitWidth)/zoom04;
                framedAngle=portraitAngle;
            }
        }

        void ReleasePortrait()
        {
            if(portraitCamera)
            {
                portraitCamera.enabled=false;
                portraitCamera.targetTexture=null;
                Object.Destroy(portraitCamera.gameObject);
            }
            if(portrait){portrait.Release();Object.Destroy(portrait);}
            mannequin?.Release();
            mannequin=null;pose=null;picturedModel=null;picturedParts=null;picturedGear=null;
            portraitCamera=null;portrait=null;turning=false;
        }

        // Keep the existing clothing ids for saved selections and the bag shortcut.
        static bool WeaponRow(int i)=>i==1 || i==6;
        static int HandNumber(int i)=>i==6?2:1;
        Find HandItem(int i)=>HandNumber(i)==ActiveHand?stock.tool:stock.standby;
        bool EmptyHand(int i)=>WeaponRow(i) && HandNumber(i)!=ActiveHand && !SecondReady;
        string EquippedKey(int i)=>WeaponRow(i)?(HandItem(i)?.key??(HandNumber(i)==ActiveHand?state.me.gear[0].kind:"shift")):i==2?(stock.chest?.key??(HasBody?"coat11":"vest")):i==4?(stock.head?.key??"helm14"):i==5?(stock.ruck?.key??"bag16"):"pouch";
        string ReturnVerb(int i)=>WeaponRow(i)?"returnGear":i==2?"returnVest":i==4?"returnHelmet":i==5?"returnPack":"returnPouch";
        int EquippedId(int i)=>WeaponRow(i)?HandItem(i)?.id??0:i==2?stock.vest:i==4?(stock.head?.id??0):i==5?(stock.ruck?.id??0):stock.pouch;
        void Stow(int i,bool home)=>Exchange(ReturnVerb(i),0,slot:WeaponRow(i)?HandNumber(i):-1,fromBox:home?-2:0);

        void EquipmentColumn(bool home)
        {
            Text(378,123,214,46,Name,21,Paper);
            Fill(378,172,214,1,Rule);
            DrawPortrait();
            for(int row=0;row<(HasBody?6:3);row++)
            {
                int i=!HasBody?row+1:row==0?1:row==1?6:row;
                bool slot=WeaponRow(i),empty=EmptyHand(i);
                bool inHand=slot && HasBody && ActiveHand==HandNumber(i);
                var tool=slot?HandItem(i):null;
                string key=EquippedKey(i);
                bool equipped=EquippedId(i)!=0;
                float y=HasBody?516+38*row:522+72*row;
                float h=HasBody?36:68;
                var rect=new Rect(378,y,214,h);
                bool active=selectedSlot==i;
                bool hot=rect.Contains(mouse);
                Color back=active?SelectBg:hot?Over:PanelBg;
                if(slot && !empty && Linked(HandLinks(HandNumber(i)),hovered))
                    back=goods[hovered.key].benchOnly?BenchBg:ReadyBg;
                Fill(378,y,214,h,back);
                if(active || inHand)Fill(378,y,3,h,active?Amber:Mint);
                if(!empty)Icon(410,y+h*.5f,HasBody?35:57,goods[key]);
                string title=slot?(HasBody?HandNumber(i)+"   ":"")+(empty?"Свободно":!string.IsNullOrEmpty(tool?.title)?tool.title:ItemName(key)):i==2?"Защита":i==4?"Шлем":i==5?"Рюкзак":"Гермочехол";
                string caption=slot && HasBody?(empty?"Слот оружия":(inHand?"В руках":"Запасное")+(tool==null?"  ·  Выдача":"  ·  "+tool.integrity+"%")):
                    slot?(equipped?"Личный комплект":"Личная сборка"):
                    i==5?stock.width+" × "+stock.height+"   ·   "+PackCells(stock.width)+" яч.":
                    i==4?(equipped?ClothingLabel(stock.head):"Нет шлема"):
                    i==2 && HasBody?(equipped?ClothingLabel(stock.chest):"Выдача  ·  "+stock.loan+"%"):
                    i==2?(equipped?"Жилет":"Штатная")+"  ·  "+(home?state.me.maxShield:Mathf.CeilToInt(player.shield)):
                    !equipped?"Нет чехла":stock.secured!=0?"Занят":"Свободен";
                Text(439,y+(HasBody?-1:7),147,HasBody?20:27,title,HasBody?15:16,active?Amber:empty?Hint:Paper);
                Text(439,y+(HasBody?16:34),147,HasBody?20:25,caption,HasBody?13:14,i==2?Aqua:i==5 || inHand || i==3 && equipped?Mint:Hint);
                var e=Event.current;
                if(hot && GUI.enabled && e.type==EventType.MouseDown && e.button==0)
                {
                    if(e.control && equipped && (home || HasBody && (slot || i==2 || i==4)))Stow(i,home);
                    else{ChooseFind(0);selectedSlot=i;portraitAngle=i==5?28:145;Sound("ui",.48f);}
                    e.Use();
                }
            }
        }

        void EquippedDetails(bool home)
        {
            int i=selectedSlot;
            bool hand=WeaponRow(i);
            int number=HandNumber(i);
            var tool=hand?HandItem(i):null;
            bool equipped=EquippedId(i)>0;
            Text(987,123,388,46,hand?(HasBody?"Оружие   /   "+number:"Основной слот"):i==2?"Защита":i==4?"Шлем":i==5?"Рюкзак":"Гермочехол",22,Paper);
            if(EmptyHand(i))
            {
                Fill(987,172,388,1,Rule);
                Text(987,196,388,42,"Свободный слот",19,Hint);
                Para(987,254,380,145,"Выбери оружие "+(home?"в тайнике или на складе":"в рюкзаке или среди находок")+" и нажми «В слот "+number+"». В рейде переключай оружие клавишами 1 и 2.",17);
                return;
            }
            var kind=goods[EquippedKey(i)];
            if(stock.load is Carry load)
            {
                int grams=hand?(tool?.grams??(load.gear-(stock.standby?.grams??0)-(stock.tool?.grams??0))):i==2?load.vest-(stock.head?.grams??0):i==4?stock.head?.grams??0:i==5?kind.grams:load.pouch;
                if(grams>0)Text(1265,123,110,46,Mass(grams),17,Hint,Right);
            }
            Fill(987,172,388,1,Rule);
            Fill(987,182,388,85,PanelBg);
            Icon(1037,224,80,kind);
            Text(1092,190,264,31,i==4 && !equipped?"Нет шлема":i==2 && !equipped && !HasBody?"Штатная защита":hand && !string.IsNullOrEmpty(tool?.title)?"«"+tool.title+"»":kind.name,18,Paper);
            bool standby=hand && number!=ActiveHand;
            Text(1092,222,264,32,hand && equipped?(standby?"Запасное":"В руках")+"   /   Остаток  "+(!standby && !home?player.ammo:tool.loaded):equipped?"С собой":i==5?"Стартовый комплект":i==3 || i==4?"Нет в снаряжении":HasBody?"Выдача на одну вылазку":"Личное снаряжение",15,Hint);
            if(standby && Press(987,278,equipped?183:388,44,"Взять в руки  "+number,true,true,16))SelectHand(number);
            if(equipped && (home || HasBody && (hand || i==2 || i==4)) &&
                Press(standby?1179:987,278,standby?196:388,44,home?(privateShelf?"Вернуть в тайник":"Вернуть на склад"):"Снять в рюкзак",false,true,16))
                Stow(i,home);
            if(i==5)
            {
                PackDetails(kind,true);
                if(home && !equipped && Press(987,278,388,44,"Посмотреть у торговца"))OpenPackShop();
            }
            else if(hand)
            {
                int row=0;
                foreach(var part in standby?tool?.parts??System.Array.Empty<Part>():state.me.gear)
                {
                    if(part.id==0)continue;
                    float y=336+row++*38;
                    Text(987,y,163,36,catalog.slots[part.id].name,15,Hint);
                    Text(1150,y,225,36,ItemName(part.kind),16,Paper,Right);
                    Fill(987,y+36,388,1,Rule);
                }
                if(tool?.id>0)
                {
                    string origin=string.IsNullOrEmpty(tool.source)?"Трофей":tool.source;
                    PairText(987,650,383,origin,tool.integrity+"%   /   Вылазок   "+tool.trips,Mint,16);
                }
                else if(kind.key=="shift")
                {
                    Para(987,350,380,140,"Базовый комплект выдаётся перед вылазкой. Свой можно собрать в мастерской или забрать из тайника.");
                }
                if(home && !equipped && !standby && Press(987,278,388,44,"Открыть мастерскую"))Go(Page.Rack);
            }
            else if(i==4 && !equipped)Para(987,350,380,140,"Шлемы различаются классом защиты и шансом рикошета. В инвентаре у шлема отдельный слот.");
            else if(HasBody && (i==2 || i==4) && kind.cut!=0)
                ClothingDetails(kind,i==2?stock.chest:stock.head,false);
            else if(i==2)
            {
                PairText(987,340,380,"Максимум брони",state.me.maxShield.ToString(),Aqua,17);
                Para(987,404,380,119,HasBody?"Жилет можно сменить прямо в рейде. Для снятия нужно место в рюкзаке.":equipped?"Бронежилет даёт 20 единиц защиты. Снять его можно на базе.":"Найденный бронежилет можно надеть на базе. Он даст ещё 20 единиц защиты.");
            }
            else
            {
                Para(987,340,379,145,"Чехол сохраняет одну находку до двух ячеек при аварийном возврате. Она продолжает занимать место в рюкзаке.");
                if(home && !equipped && Press(987,278,388,44,"Изготовить гермочехол"))OpenSupply(Depot.Craft,"pouch");
                var safe=InBag(stock.secured);
                if(safe!=null && Press(987,479,388,44,"В чехле   /   "+goods[safe.key].name))ChooseFind(safe.id);
            }
            if(!home && hand && HasBody)Text(987,698,388,40,"1  /  2     Сменить оружие",15,Hint);
            else if(!home && (!HasBody || i==3 || i==5))Text(987,693,388,40,"Этот предмет меняется на базе.",15,Hint);
        }

        void DrawPortrait()
        {
            var area=new Rect(378,182,PortraitWidth,PortraitHeight);
            if(Event.current.type==EventType.Repaint && PortraitActive)
                GUI.DrawTexture(area,portrait,ScaleMode.StretchToFill,false);
            var e=Event.current;
            bool hot=area.Contains(mouse);
            if(GUI.enabled && hot && e.type==EventType.MouseDown && e.button==0 && carried==0 && fragment==0)
            {
                turning=true;pressAngle=mouse.x+portraitAngle;e.Use();
            }
            if(turning && (e.type==EventType.MouseDrag || e.type==EventType.MouseUp))
            {
                portraitAngle=pressAngle-mouse.x;
                if(e.type==EventType.MouseUp)turning=false;
                e.Use();
            }
            if(hot || turning)
            {
                Fill(area.x,area.y,area.width,26,Glass);
                Text(area.x,area.y,area.width,26,"Тяни мышью для поворота",13,Paper,Mid);
            }
        }
    }
}
