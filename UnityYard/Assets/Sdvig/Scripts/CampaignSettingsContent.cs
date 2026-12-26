using System;
using UnityEngine;

namespace Sdvig.Yard
{
    internal sealed partial class CampaignSettings
    {
        static readonly string[] channels={"Общая громкость","Шаги","Окружение","Эффекты","Музыка"};
        static readonly string[] densities={"Минимальная","Стандартная","Расширенная"};
        static string State(bool value)=>value?"Вкл.  ✓":"Выкл.";

        void Content()
        {
            var p=Draft;
            if(!string.IsNullOrWhiteSpace(query))Note("Результаты во всех разделах",true);
            DisplayOptions();
            Option(0,"central","Центральная рабочая область",State(p.central),()=>p.central=!p.central,
                "На широком экране ограничивает меню форматом 16:9. Обзор мира сохраняется.");
            CameraOptions();
            if(Matches(5,"hudEditor","Редактор HUD"))
            {
                matches++;
                if(WideButton("hudEditor","Редактор HUD")){HudLayout.Open(controls,Draft);dirty=true;}
            }
            Number(2,"motion","Тряска камеры",walk.Mix.CameraMotion,0,100,5,walk.Mix.SetMotion);
            for(int i=0;i<channels.Length;i++)
            {
                var bus=(YardMix.Bus)i;
                Number(3,"sound:"+i,channels[i],walk.Mix[bus],0,100,5,v=>walk.Mix.Set(bus,v));
            }
            Option(3,"silent","Отключить звук",State(walk.Muted),()=>walk.PreviewSound(!walk.Muted));
            Option(7,"vox06","Местная речь",p.threshold06?"По порогу":"По кнопке",()=>p.threshold06=!p.threshold06,
                "По порогу микрофон активен в игре. Радиопередача включается отдельно.");
            Number(7,"sensitivity06","Порог микрофона, %",p.sensitivity06,1,100,1,v=>p.sensitivity06=v);
            Option(7,"indicator06","Индикация говорящего",State(p.indicator06),()=>p.indicator06=!p.indicator06);
            Option(7,"mic06","Микрофон",string.IsNullOrEmpty(p.microphone06)?"По умолчанию":p.microphone06,()=>{
                if(walk.AutomatedInput)return;
                var devices=Microphone.devices;
                int next=Array.IndexOf(devices,p.microphone06)+1;
                p.microphone06=next<devices.Length?devices[next]:"";
            });
            Option(7,"endpoint06","Выход речи и рации",string.IsNullOrEmpty(p.output06)?"Основной":p.output06,()=>{
                if(!walk.AutomatedInput)p.output06=VoiceDevice06.Next(p.output06);
            });
            Number(7,"local06","Местная речь, %",p.local06,0,100,5,v=>p.local06=v);
            Number(7,"receive06","Приём рации, %",p.receive06,0,100,5,v=>p.receive06=v);
            Option(7,"spatial06","Разница времени прихода к ушам",State(p.binaural06),()=>p.binaural06=!p.binaural06);
            Option(7,"limiter06","Ограничитель пиков",State(p.limiter06),()=>p.limiter06=!p.limiter06);
            Option(7,"range06","Динамика речи",new[]{"Обычная","Сжатая","Расширенная"}[p.dynamics06],()=>p.dynamics06=(p.dynamics06+1)%3);
            Commands();
            Number(5,"ui","Масштаб интерфейса",p.ui,75,150,5,v=>p.ui=v);
            Option(5,"density","Плотность меню",densities[p.density],()=>p.density=(p.density+1)%3,
                "Расширенный вид показывает диапазоны и сравнение с сохранёнными назначениями.");
            Option(5,"transparency","Прозрачность панелей",State(p.transparency),()=>p.transparency=!p.transparency);
            Option(5,"noise","Лёгкий шум панелей",State(p.noise),()=>p.noise=!p.noise);
            Option(5,"blur","Локальное размытие",State(p.blur),()=>p.blur=!p.blur,
                "Работает при включённой прозрачности. Повышает нагрузку на видеокарту.");
            Number(6,"text","Размер текста",p.text,80,200,5,v=>p.text=v);
            Number(6,"hints","Размер подсказок",p.hints,75,175,5,v=>p.hints=v);
            if(Matches(6,"hints","Размер подсказок"))
            {
                int font=textStyle.fontSize;
                textStyle.fontSize=Mathf.Max(10,Mathf.RoundToInt(16*scale*100/p.ui*p.hints*.01f));
                var interact=Array.Find(p.bindings,b=>b.id=="interact");
                if(interact!=null)Note("["+YardControls.Label(interact.primary)+"]  Взаимодействие");
                textStyle.fontSize=font;
            }
            Number(6,"cursor","Размер курсора",p.cursor,75,200,5,v=>p.cursor=v);
            Option(6,"effects","Анимация переходов",State(p.effects),()=>p.effects=!p.effects,
                "Отключите движение при открытии меню. Ввод доступен сразу.");
            if(Matches(8,"profiles","Профили","Создать Копировать Переименовать Экспорт Импорт Восстановить"))
                Profiles();
        }

        bool WideButton(string id,string title)
        {
            float h=Height(title,bodyWidth);
            bool pressed=Button(id,new Rect(0,top,bodyWidth,h),title);
            top+=h+gap;
            return pressed;
        }

        void Profiles()
        {
            matches++;
            Note("Активный профиль · "+Draft.name,true);
            Note("Операции с профилями сохраняются сразу. Сначала примените или отмените предпросмотр.");
            foreach(string item in controls.Names)
                if(item!=Draft.name && WideButton("select:"+item,"Перейти в «"+item+"»"))
                    ProfileAction(()=>controls.Select(item));
            Note("Новое имя профиля");
            name=Field("name",new Rect(0,top,bodyWidth,row),name,40);
            top+=row+gap;
            if(WideButton("create","Создать профиль"))ProfileAction(()=>controls.Create(name,false));
            if(WideButton("copy","Копировать текущий профиль"))ProfileAction(()=>controls.Create(name,true));
            if(WideButton("rename","Переименовать текущий профиль"))ProfileAction(()=>controls.Rename(name));
            Note("Перенос управления",true);
            Note("Для экспорта задайте новый файл JSON. Он содержит назначения и интервалы. Звук, камера и прогресс останутся прежними.");
            file=Field("file",new Rect(0,top,bodyWidth,row),file,512);
            top+=row+gap;
            if(WideButton("export","Экспортировать управление"))
            {
                if(dirty)message="Сначала примените или отмените изменения";
                else Try(()=>{controls.Export(file);message="Управление экспортировано";});
            }
            if(WideButton("import","Сравнить перед импортом"))Import();
            DisplayTransfer();
            if(walk.Mix.ProfilePath!=null)
            {
                Note("Звук и камера",true);
                Note(walk.Mix.Portable?"Переносимый режим · рядом с игрой":"Профиль Windows · для переносимого режима запустите игру с --portable");
                if(WideButton("mixExport","Экспортировать звук и камеру"))Try(()=>{
                    if(dirty){message="Сначала примените или отмените изменения";return;}
                    if(System.IO.File.Exists(file))throw new System.IO.IOException("Выберите новое имя файла.");
                    walk.Mix.Export(file);
                    message="Звук и камера экспортированы";
                });
                if(WideButton("mixImport","Сравнить звук и камеру"))Try(()=>{
                    if(dirty){message="Сначала примените или отмените изменения";return;}
                    var apply=walk.Mix.PreviewProfile(file,channels,out string diff);
                    Ask("mixImport","Перенести звук и камеру?\n"+diff,()=>{
                        apply();
                        walk.PreviewSound(walk.Mix.Silent);
                        Snapshot();
                        message="Звук и камера перенесены";
                    });
                });
            }
            if(WideButton("restore","Восстановить резервную копию"))
                Ask("restore","Вернуть предыдущие настройки профиля?",()=>ProfileAction(()=>controls.Restore()));
        }

        void Slot(YardControls.Binding binding,int index,Rect area,string value)
        {
            var e=Event.current;
            if(e.type==EventType.MouseDown && e.button==1 && area.Contains(e.mousePosition) &&
                clip.Contains(e.mousePosition+origin))
            {
                YardControls.Bind(Draft,binding.id,index,"");
                dirty=true;
                e.Use();
            }
            if(Button("bind:"+binding.id+":"+index,area,value))StartCapture(binding,index);
        }

        void Commands()
        {
            bool full=tab==4 && string.IsNullOrWhiteSpace(query);
            if(full)
            {
                if(Draft.density!=0)Note("Выберите основную или дополнительную привязку. Режим меняется нажатием. Правая кнопка мыши снимает привязку.");
                if(WideButton("reset:all","Сбросить всё управление"))
                    Ask("reset","Вернуть исходные назначения, режимы и интервалы?",()=>ResetBindings());
            }
            Number(4,"hold","Длительность удержания",Mathf.RoundToInt(Draft.hold*1000),50,5000,50,v=>Draft.hold=v*.001f," мс");
            Number(4,"dbl","Интервал двойного нажатия",Mathf.RoundToInt(Draft.dbl*1000),50,5000,50,v=>Draft.dbl=v*.001f," мс");
            string last=null;
            for(int i=0;i<Draft.bindings.Length;i++)
            {
                var b=Draft.bindings[i];
                string first=YardControls.Label(b.primary),second=YardControls.Label(b.secondary);
                int mode=Math.Max(0,Array.IndexOf(modes,b.mode));
                if(!Matches(4,b.id,b.title,first+" "+second+" "+modeTitles[mode]+" "+b.category))continue;
                if(b.category!=last)
                {
                    last=b.category;
                    Note(last,true);
                    if(full && WideButton("category:"+last,"Сбросить раздел «"+last+"»"))
                        Ask("reset","Вернуть исходные назначения раздела «"+b.category+"»?",()=>ResetBindings(category:b.category));
                }
                float w=(bodyWidth-row-gap*4)/4;
                float h=Mathf.Max(Height(first,w),Height(second,w),Height(modeTitles[mode],w),Height("Сброс",w));
                float titleHeight=Height(b.title,bodyWidth-row-gap);
                Star(b.id,titleHeight);
                Text(new Rect(row+gap,top,bodyWidth-row-gap,titleHeight),b.title,ink);
                top+=titleHeight+gap;
                float x=row+gap;
                Slot(b,0,new Rect(x,top,w,h),first);
                Slot(b,1,new Rect(x+w+gap,top,w,h),second);
                if(Button("mode:"+b.id,new Rect(x+2*(w+gap),top,w,h),modeTitles[mode]))
                    Try(()=>CycleMode(b,mode));
                if(Button("reset:"+b.id,new Rect(x+3*(w+gap),top,w,h),"Сброс"))
                    Try(()=>ResetBindings(b.id));
                top+=h+gap;
                if(Draft.density==2)
                {
                    var original=controls.Current.bindings[i];
                    Note("Сохранено · "+YardControls.Label(original.primary)+" / "+YardControls.Label(original.secondary));
                }
                Paint(new Rect(0,top,bodyWidth,1),line);
                top+=gap;
            }
        }
    }
}
