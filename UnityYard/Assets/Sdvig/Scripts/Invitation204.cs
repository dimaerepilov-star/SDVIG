using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        readonly List<string> invitationHosts=new List<string>();
        string historyDirectory;
        int historyIndex;
        string HistoryFile=>Path.Combine(directory,"connections.txt");

        void LoadInvitationHistory()
        {
            if(historyDirectory==directory)return;
            historyDirectory=directory;
            invitationHosts.Clear();
            historyIndex=0;
            try
            {
                if(!File.Exists(HistoryFile) || new FileInfo(HistoryFile).Length>4096)return;
                foreach(string line in File.ReadLines(HistoryFile))
                {
                    var pair=line.Split(':');
                    if(pair.Length==2 && IPAddress.TryParse(pair[0],out var ip) && ip.AddressFamily==AddressFamily.InterNetwork &&
                        int.TryParse(pair[1],out var port) && port>0 && port<=65535 && line==ip+":"+port &&
                        !invitationHosts.Contains(line))invitationHosts.Add(line);
                    if(invitationHosts.Count==12)break;
                }
            }
            catch(Exception e) when(e is IOException || e is UnauthorizedAccessException) { }
        }

        void RememberEndpoint(string endpoint)
        {
            LoadInvitationHistory();
            invitationHosts.Remove(endpoint);
            invitationHosts.Insert(0,endpoint);
            historyIndex=0;
            if(invitationHosts.Count>12)invitationHosts.RemoveAt(12);
            try { File.WriteAllLines(HistoryFile,invitationHosts); }
            catch(Exception e) when(e is IOException || e is UnauthorizedAccessException)
            { Tell("Не удалось сохранить историю подключений."); }
        }

        void ChooseHistory()
        {
            LoadInvitationHistory();
            if(invitationHosts.Count==0)return;
            guestInvite=invitationHosts[historyIndex];
            clearFocus=true;
            error="Добавьте действующий код после # или вставьте приглашение.";
        }

        bool DrawInvitationHistory(float x,float y)
        {
            LoadInvitationHistory();
            if(invitationHosts.Count==0)return false;
            if(Button(new Rect(x,y,444,45),"История    "+invitationHosts[historyIndex]))ChooseHistory();
            if(invitationHosts.Count>1)
            {
                if(Button(new Rect(x+456,y,51,45),"‹"))historyIndex=(historyIndex+invitationHosts.Count-1)%invitationHosts.Count;
                if(Button(new Rect(x+519,y,51,45),"›"))historyIndex=(historyIndex+1)%invitationHosts.Count;
            }
            return true;
        }

        void ResolveReplacement(bool replace)
        {
            if(pendingReplacement==null)return;
            if(!replace){Leave("Вход отменён.");return;}
            var confirmation=pendingReplacement;
            pendingReplacement=null;
            walk.Capture(!menu && (!InGame || game.Captures));
            Connect(confirmation);
        }

        static Rect ReplacementButton(float x,float y,bool replace)=>new Rect(x+(replace?296:24),y+137,250,48);

        void DrawReplacement()
        {
            float x=(width-570)/2,y=(height-210)/2;
            Fill(new Rect(0,0,width,height),EntryPalette.Shade(.55f));
            Fill(new Rect(x,y,570,210),EntryPalette.Panel);
            Text(x+24,y+18,522,44,"Профиль уже в игре",26,EntryPalette.Text);
            Text(x+24,y+71,522,36,"При замене предыдущее подключение завершится.",17,EntryPalette.Secondary);
            if(Button(ReplacementButton(x,y,false),"Отмена"))ResolveReplacement(false);
            else if(Button(ReplacementButton(x,y,true),"Заменить сеанс",true))ResolveReplacement(true);

        }
    }
}
