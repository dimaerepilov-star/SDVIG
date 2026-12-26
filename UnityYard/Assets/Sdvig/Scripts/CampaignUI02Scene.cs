using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        bool newHeroRequired;
        string newHeroName="";
        void DrawNewHero()
        {
            if(clearFocus){GUI.FocusControl(null);clearFocus=false;}
            float x=(width-570)*.5f,y=(height-340)*.5f;
            Fill(new Rect(0,0,width,height),EntryPalette.Background);
            Text(x,y,570,50,"Новый персонаж",29,EntryPalette.Text);
            RoomLines(x,y+65,"Герой погиб навсегда. Общая база сохранена. Новый герой не наследует личные вещи, деньги, навыки и схрон.",EntryPalette.Accent,16,76);
            Text(x,y+150,570,27,"Имя нового героя",16,EntryPalette.Secondary);
            newHeroName=Entry(new Rect(x,y+181,570,48),"newHero",newHeroName,16);
            if(Button(new Rect(x,y+243,570,49),"Создать персонажа",true) && !string.IsNullOrWhiteSpace(newHeroName))
                CommandToServer("rename",text:newHeroName.Trim());
            if(!string.IsNullOrEmpty(hint))RoomLines(x,y+302,hint,Warn);
        }

        AudioSource titleMusic;
        string loadingWorld;
        internal string LoadingWorld=>loadingWorld??"Двор 17";

        WorldSlot sceneSlot;
        void SetTitleScene()
        {
            WorldSlot item=titlePage==TitlePage.Load?selection:worlds.Count==0?null:worlds[0];
            sceneSlot=item;
            StopTitleMusic();
            var snap=item?.snapshot;
            var hero=item?.hero;
            atmosphere.Preview=snap==null?(double?)null:snap.ClockMinutes;
            if(item!=null && walk.West!=item.west)walk.SelectLayout(item.west?17005:17002);
            walk.worker.Restart(walk.West,true);
            // The menu stays on the left even when the yard is mirrored.
            walk.worker.transform.SetPositionAndRotation(new Vector3(1.29f,.015f,6.45f),Quaternion.Euler(0,214,0));
            walk.worker.Visible=hero!=null;
            walk.worker.Equip(hero?.jacket==true,hero?.backpack==true,hero?.armored==true,hero?.pouch==true);
            int progress=(snap?.baseLevel??0)+(snap?.preview?.projects?.Length??0)+(snap?.preview?.garageLevel??0);
            const int hz=22050;
            var samples=new float[hz*12];
            int[] notes=progress>0?new[]{147,196,220,294}:new[]{110,165,196,220};
            for(int i=0;i<samples.Length;i++)
            {
                float t=i/(float)hz;
                float note=notes[(int)(t/3)];
                float swell=Mathf.Sin(Mathf.PI*(t%3)/3);
                samples[i]=.16f*Mathf.Sin(2*Mathf.PI*110*t)+swell*swell*(.34f*Mathf.Sin(2*Mathf.PI*note*t)+.18f*Mathf.Sin(4*Mathf.PI*note*t));
            }
            titleMusic=gameObject.AddComponent<AudioSource>();
            titleMusic.clip=AudioClip.Create("Промзона",samples.Length,1,hz,false);
            titleMusic.clip.SetData(samples,0);
            titleMusic.volume=0;
            titleMusic.loop=true;
            titleMusic.Play();
        }
        void StopTitleMusic()
        {
            if(!titleMusic)return;
            titleMusic.Stop();
            Destroy(titleMusic.clip);
            Destroy(titleMusic);
            titleMusic=null;
        }
        void RenderTitleScene()
        {
            if(sceneSlot!=(titlePage==TitlePage.Load?selection:worlds.Count==0?null:worlds[0]))SetTitleScene();
            if(titleMusic)titleMusic.volume=Mathf.MoveTowards(titleMusic.volume,walk.Muted?0:.09f*walk.Mix.Music,.2f*Time.unscaledDeltaTime);
            bool panorama=sceneSlot?.snapshot==null;
            float drift=bindings.Current.effects?Mathf.Sin(Time.unscaledTime*.09f):0;
            var eye=panorama?new Vector3(.1f,3.8f,3.32f):new Vector3(.1f,1.31f,3.32f);
            walk.view.transform.SetPositionAndRotation(eye,Quaternion.Euler(panorama?12:6.6f,-1+drift*(panorama?13:1),0));
        }

        internal static void DistrictArt(Rect area,int seed)
        {
            Color sky=EntryPalette.Panel,mist=EntryPalette.Line;
            Fill(area,sky);
            float unit=area.width/100;
            for(int i=0;i<20;i++)
            {
                float h=area.height*(.16f+.065f*Mathf.Abs((i*17+seed)%7));
                float x=area.x+i*5*unit;
                Fill(new Rect(x,area.yMax-h,unit*5,h),mist);
                if(i%4==1)Fill(new Rect(x+unit,area.y+area.height*.12f,unit*.7f,area.height*.88f),mist);
            }
            for(int i=0;i<8;i++)
            {
                float x=area.x+i*12.5f*unit;
                float h=area.height*(.18f+.07f*((i+3)%4));
                Fill(new Rect(x,area.yMax-h,12.5f*unit,h),EntryPalette.Background);
                for(int j=0;j<4;j++)Fill(new Rect(x+(1+j*3)*unit,area.yMax-h+area.height*.05f,unit*1.35f,area.height*.045f),
                    (i+j)%3==0?EntryPalette.Accent:EntryPalette.Line);
            }
        }

        void DrawEntryProgress()
        {
            float x=(width-740)*.5f,y=(height-428)*.5f;
            Fill(new Rect(0,0,width,height),EntryPalette.Background);
            DistrictArt(new Rect(x,y,740,177),opening?.west==true?5:2);
            Text(x,y+191,740,43,LoadingWorld,27,EntryPalette.Text);
            Text(x,y+240,740,31,opening==null?"Проверяем район у сервера":"Двор 17   ·   Промышленная база и выход к районам вылазок",17,EntryPalette.Secondary);
            Text(x,y+288,740,32,accepted?"Профиль принят. Получаем состояние мира.":"Соединяемся с сервером и проверяем доступ.",16,EntryPalette.Accent);
            Fill(new Rect(x,y+332,740,4),EntryPalette.Line);
            Fill(new Rect(x,y+332,accepted?493:246,4),EntryPalette.Accent);
        }
    }
}
