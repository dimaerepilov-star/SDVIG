using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Sdvig.Yard
{
    // One instance per connection. Only plain JSON crosses the thread boundary.
    internal sealed class YardSocket : IDisposable
    {
        public const string Protocol = "yard17-v1", Campaign = ShiftAddress.Protocol;
        public const string Main="127.0.0.1:8827",MainWest="127.0.0.1:8828";
        public bool MainGame { get; private set; }
        public bool Managed { get; private set; }
        public int Seed { get; private set; }
        long bytesIn,bytesOut;
        public long ReceivedBytes => Interlocked.Read(ref bytesIn);
        public long SentBytes => Interlocked.Read(ref bytesOut);
        public const string Local = "127.0.0.1:8817", LocalWest = "127.0.0.1:8818";
        public const string InviteRequired="Нужно полное приглашение из меню хозяина смены.";
        public const string WrongWorld = "По этому адресу нет совместимого сервера «Двор 17».";
        [Serializable] internal class Welcome { public string yard, worldId, token; public bool outfits, supplies, campaign, managed, guest; public int seed; }

        readonly ConcurrentQueue<string> incoming = new ConcurrentQueue<string>();
        readonly ConcurrentQueue<string> outgoing = new ConcurrentQueue<string>();
        readonly SemaphoreSlim pending = new SemaphoreSlim(0);
        readonly CancellationTokenSource stop = new CancellationTokenSource();
        readonly ClientWebSocket socket = new ClientWebSocket();
        readonly Task pump;
        readonly string host, access, directory, expectedWorld, replacement;
        readonly int slot;
        string profile;
        public string World { get; private set; }
        public string Error { get; private set; }
        public bool Closed => pump.IsCompleted;

        static bool Hex(string value, int length) =>
            value != null && value.Length == length && Array.TrueForAll(value.ToCharArray(), Uri.IsHexDigit);

        public static bool Address(string input, out string host, out string access) =>
            ShiftAddress.Parse(input,out host,out access,out _);

        public YardSocket(string host, string access, string directory, int slot, string expectedWorld=null, string replacement=null)
        {
            this.replacement = replacement;
            this.expectedWorld=expectedWorld;
            this.host = host;
            this.access = access;
            this.directory = directory;
            this.slot = slot;
            pump = Task.Run(Run);
        }

        public bool Read(out string message) => incoming.TryDequeue(out message);

        public void Send(string message)
        {
            if (stop.IsCancellationRequested || Closed) return;
            if (outgoing.Count >= 90) { Dispose(); return; }
            outgoing.Enqueue(message);
            pending.Release();
        }

        public bool Accept(Welcome hello)
        {
            if ((MainGame ? !hello.campaign : hello.yard != Protocol) || hello.worldId != World || !Hex(hello.token,40)) return false;
            Directory.CreateDirectory(directory);
            File.WriteAllText(profile,hello.token);
            return true;
        }

        async Task Run()
        {
            var ct = stop.Token;
            try
            {
                stop.CancelAfter(6000);
                string origin = "http://" + host;
                using (var http = new HttpClient(new HttpClientHandler { UseProxy=false, AllowAutoRedirect=false }))
                {
                    http.MaxResponseContentBufferSize = 4096;
                    using var response = await http.GetAsync(origin+"/yard-info",ct);
                    if (!response.IsSuccessStatusCode) { Error=WrongWorld; return; }
                    var info = JsonUtility.FromJson<Welcome>(await response.Content.ReadAsStringAsync());
                    if (info?.yard!=null && info.yard.StartsWith("sdvig-campaign-") && info.yard!=Campaign)
                    { Error="Версии отличаются. Запустите одну и ту же сборку на обоих ПК."; return; }
                    if (info == null || (info.yard!=Protocol && info.yard!=Campaign) || !Guid.TryParseExact(info.worldId,"D",out var id))
                    { Error=WrongWorld; return; }
                    if(!string.IsNullOrEmpty(expectedWorld) && id.ToString("N")!=expectedWorld)
                    { Error="Адрес занят другим миром. Закрой предыдущую смену и попробуй снова.";return; }
                    MainGame=info.yard==Campaign;
                    Managed=MainGame && info.managed && host.StartsWith("127.0.0.1:",StringComparison.Ordinal);
                    Seed=info.seed;
                    if(info.guest && access.Length==0){ Error=InviteRequired;return; }
                    World = info.worldId;
                    profile = Path.Combine(directory,host.Replace(':','-')+"-"+id.ToString("N")+"-"+slot+".txt");
                }
                string from=profile;
                if(MainGame && !File.Exists(from) && (host==Main || host==MainWest))
                {
                    // Only local profiles for the identical world and player slot can follow an import.
                    string suffix="-"+Guid.Parse(World).ToString("N")+"-"+slot+".txt";
                    foreach(string previous in host==Main?new[]{"127.0.0.1:8807",Local}:new[]{"127.0.0.1:8808",LocalWest})
                    {
                        var candidate=Path.Combine(directory,previous.Replace(':','-')+suffix);
                        if(File.Exists(candidate)){from=candidate;break;}
                    }
                }
                string token = File.Exists(from) ? File.ReadAllText(from).Trim() : "";
                if (token.Length!=0 && !Hex(token,40)) { Error="Файл профиля повреждён. Выберите другой номер."; return; }
                socket.Options.SetRequestHeader("Origin",origin);
                socket.Options.Proxy = null;
                await socket.ConnectAsync(new Uri("ws://"+host+"/play"),ct);
                var confirmation = replacement==null ? "" : ",\"replaceSession\":\""+replacement+"\"";
                await Write("{\"token\":\""+token+"\",\"access\":\""+access+"\",\"search\":true,\"sections\":"+(MainGame?"true":"false")+",\"compact\":true,\"campaign\":"+(MainGame?"true":"false")+confirmation+"}",ct);
                stop.CancelAfter(Timeout.Infinite);
                var read = Receive(ct);
                var write = Transmit(ct);
                await Task.WhenAny(read,write);
                stop.Cancel();
                socket.Abort();
                await Task.WhenAll(read,write);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                // Never log a URI, login, world packet or invitation.
                if (ex is ArgumentException) Error=WrongWorld;
                else if (ex is UnauthorizedAccessException) Error="Не удалось прочитать профиль на этом компьютере.";
                else if (!stop.IsCancellationRequested) Debug.LogWarning("[YardNet] "+ex.GetType().Name);
            }
            finally
            {
                stop.Cancel();
                socket.Dispose();
            }
        }

        async Task Receive(CancellationToken ct)
        {
            byte[] buffer = new byte[8192];
            using var packet = new MemoryStream();
            while (!ct.IsCancellationRequested)
            {
                var chunk = await socket.ReceiveAsync(new ArraySegment<byte>(buffer),ct);
                if (chunk.MessageType != WebSocketMessageType.Text || packet.Length+chunk.Count>1024*1024) return;
                Interlocked.Add(ref bytesIn,chunk.Count);
                packet.Write(buffer,0,chunk.Count);
                if (!chunk.EndOfMessage) continue;
                if (incoming.Count>=200) return;
                incoming.Enqueue(Encoding.UTF8.GetString(packet.GetBuffer(),0,(int)packet.Length));
                packet.SetLength(0);
            }
        }

        Task Write(string data, CancellationToken ct)
        {
            var bytes=Encoding.UTF8.GetBytes(data);
            Interlocked.Add(ref bytesOut,bytes.Length);
            return socket.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,ct);
        }

        async Task Transmit(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                await pending.WaitAsync(ct);
                if (outgoing.TryDequeue(out var data)) await Write(data,ct);
            }
        }

        public void Dispose()
        {
            if (!stop.IsCancellationRequested) stop.Cancel();
        }
    }
}
