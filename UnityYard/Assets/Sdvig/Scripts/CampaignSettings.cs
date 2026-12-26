using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        internal readonly CampaignSettings settings=new CampaignSettings();
    }

    internal sealed partial class CampaignSettings
    {
        internal bool Active { get; private set; }
        internal YardControls.Profile Draft { get; private set; }
        internal string Modal { get; private set; }
        internal bool SearchFocused { get; private set; }
        internal string Search
        {
            get=>query;
            set { if(query!=value){query=value??"";scroll=Vector2.zero;} }
        }
        internal readonly Dictionary<string,Rect> Bounds=new Dictionary<string,Rect>();
        static readonly string[] tabs={"Экран","Графика","Камера","Звук","Управление","Интерфейс","Доступность","Голосовая связь","Профили","Избранное"};
        static readonly string[] modes={"Press","Hold","Double","Toggle"};
        static readonly string[] modeTitles={"Нажатие","Удержание","Двойное нажатие","Переключение"};
        readonly int[] levels=new int[5];
        YardControls controls;
        YardWalk walk;
        string query="",message="",name="",file="",dialog="",captureId;
        int tab,slot,armedFrame,motion;
        bool muted,dirty;
        float opened;
        internal float Transition=>Draft.effects?Mathf.Clamp01((Time.unscaledTime-opened)/.125f):1;
        Action confirm;
        Vector2 scroll,navScroll,modalScroll;

        internal void Open(YardControls source,YardWalk owner)
        {
            if(Active)return;
            controls=source;
            walk=owner;
            controls.Cancel();
            pressed=clicked=null;
            SearchFocused=false;
            Active=true;
            opened=Time.unscaledTime;
            tab=4;
            query=name="";
            file=string.IsNullOrEmpty(source.Folder)?"":Path.Combine(source.Folder,"controls-transfer.json");
            scroll=navScroll=Vector2.zero;
            Snapshot();
            message=controls.Error??"";
            dismissFocus=true;
        }

        void Snapshot()
        {
            Draft=controls.Draft();
            cameraFields.Clear();
            if(display!=null)choice=display.Saved;
            for(int i=0;i<levels.Length;i++)levels[i]=walk.Mix[(YardMix.Bus)i];
            motion=walk.Mix.CameraMotion;
            muted=walk.Muted;
            dirty=false;
        }

        void Cancel(bool exit)
        {
            for(int i=0;i<levels.Length;i++)walk.Mix.Set((YardMix.Bus)i,levels[i]);
            walk.Mix.SetMotion(motion);
            walk.PreviewSound(muted);
            Snapshot();
            message="Изменения отменены";
            if(!exit)return;
            controls.Cancel();
            Active=false;
            SearchFocused=false;
            Bounds.Clear();
            ClearBlur();
            CursorScale(controls.Current.cursor);
        }

        void Apply()
        {
            if(!dirty)return;
            if(display!=null && !choice.Equals(display.Saved)){PreviewDisplay(choice,Apply);return;}
            controls.Apply(Draft);
            if(motion!=walk.Mix.CameraMotion || muted!=walk.Muted ||
                Array.Exists(new[]{0,1,2,3,4},i=>levels[i]!=walk.Mix[(YardMix.Bus)i]))
            {
                walk.Mix.Save();
                if(walk.Mix.ProfileError!=null){message=walk.Mix.ProfileError;return;}
            }
            Snapshot();
            message="Настройки применены";
        }

        void Try(Action action)
        {
            try { action(); }
            catch(Exception ex)
            {
                Dismiss();
                message="Операция не выполнена. "+ex.Message;
                Ask("details",message,null);
            }
        }

        internal void LostFocus()
        {
            if(!Active)return;
            pressed=clicked=null;
            SearchFocused=false;
            if(Modal=="capture")Dismiss();
            dismissFocus=true;
            controls.Cancel();
        }

        internal void Tick()=>Tick(Input.GetKeyDown(KeyCode.Escape));

        internal void Tick(bool escapeDown)
        {
            if(!Active || HudLayout.Editing)return;
            TickDisplay();
            if(escapeDown)
            {
                if(Modal!=null)Dismiss();
                else Cancel(true);
                return;
            }
            if(Modal=="capture" && Time.frameCount>armedFrame && Application.isFocused)
                Try(()=>Capture(YardControls.Capture()));
        }

        void Ask(string kind,string text,Action action)
        {
            SearchFocused=false;
            pressed=clicked=null;
            Modal=kind;
            dialog=text;
            confirm=action;
            modalScroll=Vector2.zero;
            dismissFocus=true;
            Bounds.Clear();
        }

        void Dismiss(bool accepting=false)
        {
            pressed=clicked=null;
            Modal=null;
            if(!accepting && display?.Pending==true)CancelDisplay();
            confirm=null;
            dismissFocus=true;
            Bounds.Clear();
        }

        void StartCapture(YardControls.Binding b,int index)
        {
            captureId=b.id;
            slot=index;
            armedFrame=Time.frameCount;
            Ask("capture",b.title+"  /  "+(index==0?"Основная":"Дополнительная")+
                "\nНажмите клавишу, кнопку мыши или прокрутите колесо. Для сочетания удерживайте первую клавишу.\nEsc отменяет ввод.",null);
        }

        void ResetBindings(string id=null,string category=null)
        {
            string conflicts=YardControls.Reset(Draft,id,category);
            if(string.IsNullOrEmpty(conflicts)){dirty=true;return;}
            Ask("conflict","Сброс затронет другие назначения\n"+conflicts+
                "\nСнять эти привязки и продолжить сброс?",()=>{
                    YardControls.Reset(Draft,id,category,true);
                    dirty=true;
                });
        }

        void CycleMode(YardControls.Binding binding,int index)
        {
            string next=modes[(index+1)%modes.Length];
            try { YardControls.SetMode(binding,next);dirty=true; }
            catch(InvalidOperationException ex) when(next=="Hold")
            {
                Ask("mode",ex.Message+"\nПерейти к двойному нажатию?",()=>{
                    YardControls.SetMode(binding,"Double");
                    dirty=true;
                });
            }
        }

        internal void Capture(string chord)
        {
            if(!Active || Modal!="capture" || string.IsNullOrEmpty(chord))return;
            Try(()=>{
                string conflict=YardControls.Bind(Draft,captureId,slot,chord);
                if(string.IsNullOrEmpty(conflict)){dirty=true;Dismiss();return;}
                Ask("conflict",YardControls.Label(chord)+" уже используется\n"+conflict+
                    "\nЗаменить пересекающиеся назначения?",()=>{
                        YardControls.Bind(Draft,captureId,slot,chord,true);
                        dirty=true;
                    });
            });
        }

        void ProfileAction(Action action)
        {
            if(dirty){message="Сначала примените или отмените изменения";return;}
            Try(()=>{action();Snapshot();message="Профиль обновлён";});
        }

        void Import()
        {
            if(dirty){message="Сначала примените или отмените изменения";return;}
            Try(()=>{
                var next=controls.Preview(file,out string diff);
                Ask("import","Перенести управление в профиль «"+Draft.name+"»?\n"+diff,()=>{
                    controls.Apply(next);
                    Snapshot();
                    message="Управление перенесено";
                });
            });
        }

        bool Matches(int section,string id,string title,string extra="")
        {
            if(!string.IsNullOrWhiteSpace(query))
                return (title+" "+extra).IndexOf(query.Trim(),StringComparison.OrdinalIgnoreCase)>=0;
            return tab==section || tab==9 && Array.IndexOf(Draft.favorites,id)>=0;
        }

        void Favorite(string id)
        {
            var favorites=new List<string>(Draft.favorites);
            if(!favorites.Remove(id))favorites.Add(id);
            Draft.favorites=favorites.ToArray();
            dirty=true;
        }
    }
}
