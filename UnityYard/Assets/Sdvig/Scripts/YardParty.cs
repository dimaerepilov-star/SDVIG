using System;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        enum ShiftTab { Session, Visit, Sound }
        ShiftTab shiftPage;
        [Serializable] sealed class RoomMessage
        {
            public string type,text,network;
            public int id;
            public bool take;
        }
#pragma warning disable 0649
        [Serializable] sealed class RoomView
        {
            public string address,invitation,error;
            public ShiftAddress.Route[] routes;
        }
        [Serializable] sealed class Pulse
        {
            public int online,id;
            public long shiftTicks;
            public double calendarMinutes;
            public int dayMinutes;
            public bool saving;
            public Person[] team;
        }
#pragma warning restore 0649
        RoomView room;
        Person[] roster=Array.Empty<Person>();
        string guestInvite="",roomNote,proofInvitation;
        bool openOnArrival,waitingRoom,startWest,saveOk=true,clearFocus;
        int selectedRoute,pingSerial,online,latency=-1,framesMeasured,measuredFps;
        long lastBytesIn,lastBytesOut;
        float nextPing,pingStart,refreshDue,statsSince,rxRate,txRate,copiedUntil,confirmUntil;
        bool Sharing=>!string.IsNullOrEmpty(room?.invitation);
        internal readonly MotionBuffer motion=new MotionBuffer();
        internal Vector3 CameraLead=>menu || dispatch || string.IsNullOrEmpty(access) || latency<45
            ?Vector3.zero:motion.Pending()*Mathf.InverseLerp(45,90,latency);

        void SelectShift(ShiftTab tab)
        {
            shiftPage=tab;
            clearFocus=true;
            confirmUntil=copiedUntil=0;
            roomNote=null;
            if(Ready && socket.MainGame && tab==ShiftTab.Session)
            {
                nextPing=0;
                if(socket.Managed && !waitingRoom)RequestRoom("list");
            }
        }

        void ResetRoom()
        {
            room=null;
            waitingRoom=openOnArrival=false;
            roomNote=null;
            saveOk=true;
            selectedRoute=online=0;
            copiedUntil=confirmUntil=0;
            latency=-1;
            roster=Array.Empty<Person>();
        }

        void StartShift()
        {
            error=null;
            if(!LocalCampaign(Environment.GetCommandLineArgs(),startWest))return;
            Join();
            openOnArrival=Playing;
        }

        void VisitShift()
        {
            var raw=guestInvite.Trim();
            if(!ShiftAddress.Parse(raw,out var endpoint,out var code,out var problem)){error=problem;return;}
            LoadInvitationHistory();
            if(code.Length==0 && invitationHosts.Contains(endpoint))
            {error="Для входа из истории нужно действующее приглашение.";return;}
            if(code.Length==0){error="Нужен адрес с действующим кодом приглашения.";return;}
            if(Playing)Leave();
            loadingWorld="Мир друга";
            expectedWorld=null;
            address=raw;
            Join();
        }

        void JoinedRoom()
        {
            if(!string.IsNullOrEmpty(access))
            {
                RememberEndpoint(host);
                guestInvite="";
            }
            nextPing=0;
            framesMeasured=measuredFps=0;
            lastBytesIn=lastBytesOut=0;
            rxRate=txRate=0;
            statsSince=Time.realtimeSinceStartup;
            if(menu && socket.Managed)RequestRoom("list");
        }

        void RequestRoom(string action)
        {
            if(!accepted || !socket.Managed || waitingRoom)return;
            string network="";
            if(action=="open")
            {
                if(room?.routes==null || selectedRoute<0 || selectedRoute>=room.routes.Length)return;
                network=room.routes[selectedRoute].ip;
            }
            socket.Send(JsonUtility.ToJson(new RoomMessage{type="room",text=action,id=selectedRoute,network=network}));
            waitingRoom=true;
            refreshDue=Time.unscaledTime+8f;
            roomNote=null;
            confirmUntil=copiedUntil=0;
        }

        bool ReceiveRoom(string type,string data)
        {
            if(type=="roomClosed")
            {
                guestInvite="";
                Leave("Хозяин закрыл вход. Для продолжения попроси новое приглашение.");
                return true;
            }
            if(type=="pong")
            {
                var reply=JsonUtility.FromJson<Pulse>(data);
                if(reply.id==pingSerial)
                {
                    latency=Mathf.Max(1,Mathf.RoundToInt((Time.realtimeSinceStartup-pingStart)*1000));
                    online=reply.online;
                    atmosphere?.Synchronize(reply.shiftTicks,latency,reply.calendarMinutes,reply.dayMinutes);
                    if(reply.team!=null)roster=reply.team;
                    saveOk=reply.saving;
                }
                deadline=Time.unscaledTime+8f;
                return true;
            }
            if(type!="room")return false;
            if(!socket.Managed)return true;
            var old=room;
            room=JsonUtility.FromJson<RoomView>(data);
            waitingRoom=false;
            string keep=Sharing?room.address:old?.routes!=null && selectedRoute<old.routes.Length?old.routes[selectedRoute].ip:"";
            selectedRoute=Math.Max(0,Array.FindIndex(room.routes,r=>r.ip==keep));
            roomNote=room.error;
            nextPing=0;
            return true;
        }

        void UpdateRoom()
        {
            if(openOnArrival && Ready){openOnArrival=false;Open();}
            float now=Time.realtimeSinceStartup;
            if(now>=nextPing)
            {
                pingStart=now;
                nextPing=now+(menu?1f:2f);
                socket.Send(JsonUtility.ToJson(new RoomMessage{type="ping",id=++pingSerial,take=menu}));
            }
            if(waitingRoom && Time.unscaledTime>=refreshDue)
            {
                waitingRoom=false;
                roomNote="Сервер не ответил. Обнови список сетей.";
            }
            framesMeasured++;
            float span=now-statsSince;
            if(span<1)return;
            long rx=socket.ReceivedBytes,tx=socket.SentBytes;
            rxRate=(rx-lastBytesIn)/(1024f*span);
            txRate=(tx-lastBytesOut)/(1024f*span);
            measuredFps=Mathf.RoundToInt(framesMeasured/span);
            lastBytesIn=rx;lastBytesOut=tx;
            framesMeasured=0;statsSince=now;
        }

        void CopyInvitation()
        {
            if(!Sharing)return;
            if(campaignTest)proofInvitation=room.invitation;
            else GUIUtility.systemCopyBuffer=room.invitation;
            copiedUntil=Time.unscaledTime+4f;
        }

        void PasteInvitation()
        {
            var raw=campaignTest?proofInvitation:GUIUtility.systemCopyBuffer;
            if(!ShiftAddress.Parse(raw,out _,out _,out var problem))
            {
                guestInvite="";
                error=problem;
            }
            else {guestInvite=raw.Trim();error=null;}
            clearFocus=true;
        }

        string CrewPlace(int zone)
        {
            if(zone==Campus || zone==Yard)return "Двор у КПП";
            if(zone==0)return "База";
            if(zone<0)return "Полигон";
            var map=game?.state?.missions;
            return map==null?"Сектор "+zone:Array.Find(map,m=>m.id==zone)?.goal switch
            {
                "sorting"=>"Сортировочная",
                _=>"Сектор "+zone
            };
        }
    }
}
