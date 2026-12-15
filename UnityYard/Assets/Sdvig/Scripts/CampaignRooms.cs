using UnityEngine;
using Object=UnityEngine.Object;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        int room,roomVersion=-1,renderStart;
        BaseInterior interior;
        RenderTexture roomPicture;
        internal bool RoomReady=>roomPicture && roomPicture.IsCreated() && interior==null;
        const int Lounge=0,Warehouse=1,Medical=2,Journal=3;

        void ReleaseRooms()
        {
            interior?.Dispose();interior=null;
            if(roomPicture){roomPicture.Release();Object.Destroy(roomPicture);}
            roomPicture=null;roomVersion=-1;
        }
        void UpdateRooms()
        {
            if(page!=Page.Base || depot!=Depot.Overview || state==null || room==Journal)
            {
                if(roomPicture || interior!=null)ReleaseRooms();
                return;
            }
            bool lights=Project("lights"),shelves=Project("shelves"),clinic=Project("clinic"),lift=Project("lift");
            int version=room+4*state.baseLevel+(lights?32:0)+(shelves?64:0)+(clinic?128:0)+(lift?256:0);
            if(version!=roomVersion || !roomPicture || !roomPicture.IsCreated())
            {
                ReleaseRooms();
                roomVersion=version;
                roomPicture=new RenderTexture(1432,808,24,RenderTextureFormat.ARGB32)
                {name="Помещение базы",antiAliasing=2,filterMode=FilterMode.Bilinear};
                roomPicture.Create();
                interior=new BaseInterior(art,walk,roomPicture,room,state.baseLevel,lights,shelves,clinic,lift);
                renderStart=Time.frameCount;
            }
            // Keep only the rendered view. No camera, lights or room mesh stay active in the menu.
            if(interior!=null && Time.frameCount>renderStart+1){interior.Dispose();interior=null;}
        }

        void RoomDesk()
        {
            Fill(674,182,716,514,PanelBg);
            if(Tab(674,182,196,54,"Мастерская",room==Lounge,16))room=Lounge;
            if(Tab(870,182,151,54,"Склад",room==Warehouse,16))room=Warehouse;
            if(Tab(1021,182,198,54,"Медпункт",room==Medical,16))room=Medical;
            if(Tab(1219,182,171,54,"Журнал",room==Journal,16))room=Journal;
            if(room==Journal)
            {
                if(state.log.Length==0)Para(706,269,609,96,"Здесь появятся выполненные задания, доставки и улучшения.");
                for(int i=0;i<state.log.Length;i++)
                {
                    float y=250+55*i;
                    Fill(708,y,644,1,Rule);
                    Text(708,y+3,636,49,state.log[i],16,i==0?Mint:Hint,Left,true);
                }
                return;
            }
            if(roomPicture && (roomVersion&3)==room && Time.frameCount>renderStart)
                GUI.DrawTexture(new Rect(674,236,716,404),roomPicture,ScaleMode.ScaleToFit,false);
            string key=room==Medical?"clinic":room==Warehouse?"shelves":"lights";
            bool built=Project(key);
            string description=room==Medical?(built?"Две аптечки на вылазку":"Нет запаса медикаментов"):
                room==Warehouse?(built?"Скидка   −"+Rubles.Format(Rubles.ShelfDiscount):"Стеллаж не собран"):
                built?"Освещение работает":"Освещение не подключено";
            Text(697,643,338,50,description,16,built?Mint:Hint);
            if(room==Warehouse)
            {
                bool free=Project("lift");
                if(Press(1037,650,179,36,free?"Лифт бесплатный":"Лифт по пропуску",false,true,14))
                    OpenSupply(Depot.Projects,"lift");
            }
            if(Press(1223,650,151,36,"Улучшения",false,true,15))OpenSupply(Depot.Projects,key);
        }
    }
}
