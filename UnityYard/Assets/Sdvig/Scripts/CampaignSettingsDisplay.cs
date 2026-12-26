using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Sdvig.Yard
{
    internal sealed partial class CampaignSettings
    {
        [Serializable] struct Video
        {
            public int width,height;
            public uint numerator,denominator;
            public FullScreenMode mode;
            internal Video(int w,int h,RefreshRate rate,FullScreenMode m)
            {
                width=w;height=h;numerator=rate.numerator;denominator=rate.denominator;mode=m;
            }
            internal RefreshRate Rate=>new RefreshRate{numerator=numerator,denominator=denominator};
            internal string Size=>width+" × "+height;
            internal string Frequency=>Rate.value.ToString("0.###")+" Гц";
            internal string Mode=>mode==FullScreenMode.Windowed?"В окне":
                mode==FullScreenMode.ExclusiveFullScreen?"Полный экран":"Без рамки";
            public override string ToString()=>Size+" · "+Frequency+" · "+Mode;
        }

        [Serializable] sealed class DisplayFile
        {
            public int schema;
            public string category;
            public Video video;
        }

        // Only a confirmed combination is durable. A crash during preview reloads the old combination.
        sealed class DisplaySession
        {
            readonly string path;
            readonly Action<Video> set;
            readonly Func<Video> read;
            internal readonly Video[] Available;
            internal Video Saved,Target;
            internal double Deadline;
            internal bool Pending;
            internal DisplaySession(string folder,Video[] available,Func<Video> current,Action<Video> apply)
            {
                path=Path.Combine(folder,"display.json");
                Available=available;read=current;set=apply;
                Saved=read();
                if(!File.Exists(path))return;
                var restored=Read(path);
                if(!Saved.Equals(restored))set(restored);
                Saved=restored;
            }
            internal Video Read(string source)
            {
                if(!Path.IsPathRooted(source) || !source.EndsWith(".json",StringComparison.OrdinalIgnoreCase) ||
                    new FileInfo(source).Length>4096)throw new InvalidDataException("Проверьте файл экрана.");
                var data=JsonUtility.FromJson<DisplayFile>(File.ReadAllText(source));
                if(data==null || data.schema!=1 || data.category!="display")throw new InvalidDataException("Несовместимый файл экрана.");
                Validate(data.video);
                return data.video;
            }
            void Validate(Video v)
            {
                if(v.width<=0 || v.height<=0 || v.denominator==0 || v.numerator==0 || !Available.Contains(v))
                    throw new InvalidDataException("Этот режим недоступен на текущем экране.");
            }
            static void Write(string file,Video v,bool replace)
            {
                if(!Path.IsPathRooted(file) || !file.EndsWith(".json",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Укажите полный путь к файлу JSON.");
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
                try
                {
                    File.WriteAllText(temp,JsonUtility.ToJson(new DisplayFile{schema=1,category="display",video=v},true));
                    if(replace && File.Exists(file))File.Replace(temp,file,null);
                    else File.Move(temp,file);
                }
                finally {if(File.Exists(temp))File.Delete(temp);}
            }
            internal void Export(string file)=>Write(file,Saved,false);
            internal void Begin(Video v,double now)
            {
                if(Pending)throw new InvalidOperationException();
                Validate(v);
                Validate(Saved);
                if(!File.Exists(path))Write(path,Saved,false);
                File.Copy(path,path+".bak",true);
                Target=v;Deadline=now+15;Pending=true;
                try {set(v);}
                catch {Rollback();throw;}
            }
            internal void Rollback()
            {
                if(!Pending)return;
                set(Saved);
                Pending=false;
            }
            internal bool Expired(double now)
            {
                if(!Pending || now<Deadline)return false;
                Rollback();
                return true;
            }
            internal void Confirm(double now)
            {
                if(!Pending || Expired(now))throw new InvalidOperationException("Время подтверждения истекло.");
                try
                {
                    if(!read().Equals(Target))throw new InvalidOperationException("Экран не принял выбранный режим.");
                    Write(path,Target,true);
                    Saved=Target;Pending=false;
                }
                catch {Rollback();throw;}
            }
        }

        DisplaySession display;
        Video choice;
        string displayError;
        static Video CurrentVideo()=>new Video(Screen.width,Screen.height,Screen.currentResolution.refreshRateRatio,Screen.fullScreenMode);
        internal void SetupDisplay(string folder,bool isolated)
        {
            if(display!=null || isolated || string.IsNullOrEmpty(folder))return;
            try
            {
                var current=CurrentVideo();
                var options=Screen.resolutions.SelectMany(r=>new[]{
                    new Video(r.width,r.height,r.refreshRateRatio,FullScreenMode.ExclusiveFullScreen),
                    new Video(r.width,r.height,current.Rate,FullScreenMode.Windowed),
                    new Video(r.width,r.height,current.Rate,FullScreenMode.FullScreenWindow)
                }).Concat(new[]{current}).Distinct().ToArray();
                display=new DisplaySession(folder,options,CurrentVideo,
                    v=>Screen.SetResolution(v.width,v.height,v.mode,v.Rate));
                choice=display.Saved;
            }
            catch(Exception ex){displayError="Параметры экрана недоступны. "+ex.Message;}
        }
        void DisplayOptions()
        {
            if(display==null)
            {
                if(tab==0)Note(displayError??"Изменение монитора отключено в изолированном запуске.");
                return;
            }
            void Cycle(Func<Video,string> field,Func<Video,bool> allowed)
            {
                var list=display.Available.Where(allowed).GroupBy(field)
                    .Select(g=>g.OrderBy(v=>v.Size==choice.Size?0:1).ThenBy(v=>Math.Abs(v.Rate.value-choice.Rate.value)).First()).ToArray();
                int index=Array.FindIndex(list,v=>field(v)==field(choice));
                if(list.Length>0)choice=list[(index+1)%list.Length];
            }
            Option(0,"size","Разрешение",choice.Size,()=>Cycle(v=>v.Size,v=>v.mode==choice.mode));
            Option(0,"rate","Частота обновления",choice.Frequency,()=>Cycle(v=>v.Frequency,v=>v.Size==choice.Size && v.mode==choice.mode),
                "Выбор частоты доступен в полноэкранном режиме. В окне действует частота рабочего стола.");
            Option(0,"mode","Режим экрана",choice.Mode,()=>Cycle(v=>v.Mode,v=>true),
                "После применения подтвердите изображение в течение 15 секунд.");
        }
        void DisplayTransfer()
        {
            if(display==null)return;
            Note("Экран этого компьютера",true);
            Note("Для отдельного переноса изображения используйте поле пути выше. Параметры экрана не входят в профиль управления.");
            if(WideButton("displayExport","Экспортировать экран"))Try(()=>{display.Export(file);message="Экран экспортирован";});
            if(WideButton("displayImport","Сравнить параметры экрана"))Try(()=>{
                if(dirty){message="Сначала примените или отмените изменения";return;}
                var next=display.Read(file);
                if(next.Equals(display.Saved)){message="Параметры совпадают";return;}
                Ask("displayImport","Проверить изображение?\n"+display.Saved+"\n→ "+next,()=>PreviewDisplay(next,null));
            });
        }
        void PreviewDisplay(Video v,Action after)
        {
            display.Begin(v,Time.realtimeSinceStartupAsDouble);
            Ask("display","",()=>{
                display.Confirm(Time.realtimeSinceStartupAsDouble);
                choice=display.Saved;
                message="Изображение сохранено";
                after?.Invoke();
            });
            TickDisplay();
        }
        void CancelDisplay()
        {
            display.Rollback();
            choice=display.Saved;
            message="Восстановлено прежнее изображение";
        }
        internal void TickDisplay()
        {
            if(display?.Pending!=true)return;
            var now=Time.realtimeSinceStartupAsDouble;
            try
            {
                if(display.Expired(now)){Dismiss();CancelDisplay();return;}
                dialog="Сохранить изображение?\n"+display.Target+"\nВозврат через "+Math.Ceiling(display.Deadline-now)+" с";
            }
            catch(Exception ex){dialog="Ошибка возврата изображения. "+ex.Message;}
        }
    }
}
