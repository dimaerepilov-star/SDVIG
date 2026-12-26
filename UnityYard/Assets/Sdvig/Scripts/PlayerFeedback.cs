using System;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Sdvig.Yard
{
    internal static class PlayerFeedback
    {
        static string kind="None",utc="";
        internal static void Record(string message,string trace,LogType type)
        {
            // Neither log text nor stack frames are safe to include, even after redaction.
            if(type!=LogType.Error && type!=LogType.Exception && type!=LogType.Assert)return;
            kind=type.ToString();
            utc=DateTime.UtcNow.ToString("O");
        }

        [Serializable] sealed class Incident
        {
            public string version,playerVersion,category,occurredUtc;
        }

        [Serializable] sealed class Release { public string version; }

        static string SafeVersion(string value)
        {
            // Accept only product versions. A modified manifest must never forward arbitrary text.
            return value!=null && value.Length<=40 &&
                System.Text.RegularExpressions.Regex.IsMatch(value,@"\A[0-9]{1,4}\.[0-9]{1,4}\.[0-9]{1,4}(-(rc|alpha|beta)\.[0-9]{1,4})?\z")
                ?value:"unknown";
        }

        static string PackageVersion()
        {
            try
            {
                var file=new FileInfo(Path.Combine(Application.dataPath,"..","release.json"));
                if(file.Exists && file.Length<=4194304)
                    return SafeVersion(JsonUtility.FromJson<Release>(File.ReadAllText(file.FullName))?.version);
            }
            catch(Exception) { /* A missing or malformed manifest must not prevent a report. */ }
            return "unknown";
        }

        internal static byte[] Create(string folder)
        {
            var data=new Incident{version=PackageVersion(),playerVersion=SafeVersion(Application.version),category=kind,occurredUtc=utc};
            using var buffer=new MemoryStream();
            using(var zip=new ZipArchive(buffer,ZipArchiveMode.Create,true))
            using(var writer=new StreamWriter(zip.CreateEntry("incident.json").Open(),new UTF8Encoding(false)))
                writer.Write(JsonUtility.ToJson(data));
            var bytes=buffer.ToArray();
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder,"diagnostics.zip"),bytes);
            return bytes;
        }

        internal static async Task Send(int port,string message,byte[] attachment)
        {
            if(port<1 || port>65535 || string.IsNullOrWhiteSpace(message))throw new ArgumentException();
            using var client=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false})
                {Timeout=TimeSpan.FromSeconds(8)};
            using var form=new MultipartFormDataContent();
            form.Add(new StringContent(message,Encoding.UTF8),"message");
            if(attachment!=null)form.Add(new ByteArrayContent(attachment),"diagnostics","diagnostics.zip");
            using var result=await client.PostAsync("http://127.0.0.1:"+port+"/feedback",form);
            result.EnsureSuccessStatusCode();
        }
    }

    public sealed partial class YardCoop
    {
        string feedbackText="",feedbackPort="8789";
        bool attachReport,sendingFeedback;
        byte[] report;
        void FeedbackMenu(float x,float y)
        {
            Text(x,y+120,570,51,"Обратная связь",30,EntryPalette.Text);
            Text(x,y+185,570,36,"Локальный приёмник 127.0.0.1 • порт",17,EntryPalette.Secondary);
            feedbackPort=Entry(new Rect(x+435,y+180,135,44),"port",feedbackPort,5);
            Text(x,y+240,570,36,"Сообщение без личных данных и кодов",17,EntryPalette.Text);
            feedbackText=Entry(new Rect(x,y+280,570,44),"feedback",feedbackText,500);
            Text(x,y+344,570,36,"В архиве версии игры и клиента, тип и время ошибки.",16,EntryPalette.Secondary);
            if(Button(new Rect(x,y+392,278,44),"Создать архив"))
            {
                attachReport=false;
                report=null;
                try { report=PlayerFeedback.Create(walk.Mix.Folder);error="Создан diagnostics.zip в папке настроек."; }
                catch(Exception) { error="Не удалось создать архив."; }
            }
            if(report!=null && Button(new Rect(x+292,y+392,278,44),attachReport?"Архив приложен • убрать":"Приложить архив",attachReport))
                attachReport=!attachReport;
            if(!sendingFeedback && Button(new Rect(x,y+466,570,48),attachReport?"Отправить с архивом":"Отправить только текст",true))
                SubmitFeedback();
            if(Button(new Rect(x,y+528,570,44),"Отмена"))BackToTitle();
        }
        async void SubmitFeedback()
        {
            if(!int.TryParse(feedbackPort,out int port) || port<1 || port>65535 || string.IsNullOrWhiteSpace(feedbackText))
            { error="Укажите порт и введите сообщение.";return; }
            sendingFeedback=true;
            var selected=attachReport?report:null;
            attachReport=false;
            try
            {
                await PlayerFeedback.Send(port,feedbackText,selected);
                if(titlePage==TitlePage.Feedback) { error="Сообщение отправлено.";feedbackText=""; }
            }
            catch(Exception) { if(titlePage==TitlePage.Feedback)error="Проверьте порт и доступность локального приёмника."; }
            finally { sendingFeedback=false; }
        }
    }
}
