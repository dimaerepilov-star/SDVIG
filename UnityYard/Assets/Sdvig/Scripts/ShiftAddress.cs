using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

// Shared by the standalone server and Unity. Only a selected, active IPv4
// interface is offered. A VPN prefix alone is not evidence that a VPN exists.
namespace Sdvig.Yard
{
    public static class ShiftAddress
    {
        public const string Protocol="sdvig-campaign-v7";
        public const string Version="1.9.3-beta.3";
        public const string Local="127.0.0.1";
        public const int East=8827, West=8828;

        [Serializable]
        public sealed class Route
        {
            public string name,ip;
            public Route(string name,string ip){this.name=name;this.ip=ip;}
        }

        public static string Network(IPAddress ip,string adapter)
        {
            if(ip.AddressFamily!=AddressFamily.InterNetwork)return "";
            var a=ip.GetAddressBytes();
            if(a[0]==26 && Has(adapter,"radmin"))return "Radmin VPN";
            if(a[0]==25 && Has(adapter,"hamachi"))return "Hamachi";
            if(a[0]==100 && a[1]>=64 && a[1]<=127 && Has(adapter,"tailscale"))return "Tailscale";
            if(a[0]==10 || a[0]==192 && a[1]==168 || a[0]==172 && a[1]>=16 && a[1]<=31)
            {
                if(Has(adapter,"zerotier"))return "ZeroTier";
                if(Has(adapter,"wireguard"))return "WireGuard";
                return "Локальная сеть";
            }
            return "";
        }

        static bool Has(string name,string tag) => name.IndexOf(tag,StringComparison.OrdinalIgnoreCase)>=0;

        public static Route[] Interfaces()
        {
            var list=new List<Route>();
            try
            {
                foreach(var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if(nic.OperationalStatus!=OperationalStatus.Up || nic.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
                    string label=nic.Name+" "+nic.Description;
                    if(Has(label,"virtualbox host-only") || Has(label,"vethernet (wsl") ||
                       Has(label,"vethernet (default switch)") || Has(label,"vmware network adapter"))continue;
                    foreach(var entry in nic.GetIPProperties().UnicastAddresses)
                    {
                        var ip=entry.Address;
                        string network=Network(ip,label);
                        if(network.Length==0)continue;
                        string value=ip.ToString();
                        if(!list.Exists(r=>r.ip==value))list.Add(new Route(network,value));
                    }
                }
            }
            catch(Exception e) when(e is NetworkInformationException || e is SocketException ||
                e is NotSupportedException || e is NotImplementedException || e is System.Security.SecurityException) { }
            list.Sort((a,b)=>{
                int Rank(string name)=>name=="Radmin VPN"?0:name=="Локальная сеть"?2:1;
                int order=Rank(a.name).CompareTo(Rank(b.name));
                return order!=0?order:string.CompareOrdinal(a.ip,b.ip);
            });
            return list.ToArray();
        }

        public static string Invite(string ip,int port,string key) => "sdvig://"+ip+":"+port+"/#"+key;

        public static bool Parse(string input,out string host,out string key,out string error,Route[] available=null!)
        {
            host=key="";
            error="Вставь приглашение целиком или укажи адрес сервера на этом ПК.";
            if(string.IsNullOrWhiteSpace(input) || input.Length>160)return false;
            string raw=input.Trim();
            foreach(char c in raw)if(c<=32 || c>126 || c=='\\' || c=='%')return false;
            bool shared=raw.StartsWith("sdvig://",StringComparison.OrdinalIgnoreCase);
            if(shared)raw=raw.Substring(8);
            else if(raw.StartsWith("http://",StringComparison.OrdinalIgnoreCase))raw=raw.Substring(7);
            int hash=raw.IndexOf('#');
            string code=hash<0?"":raw.Substring(hash+1);
            if(code.Length!=0 && ((code.Length!=16 && code.Length!=32) || !Array.TrueForAll(code.ToCharArray(),Uri.IsHexDigit)))return false;
            if((hash>=0 || shared) && code.Length==0)return false;
            string endpoint=hash<0?raw:raw.Substring(0,hash);
            if(endpoint.EndsWith("/",StringComparison.Ordinal))endpoint=endpoint.Substring(0,endpoint.Length-1);
            var pair=endpoint.Split(':');
            int port=East;
            if(pair.Length>2 || (pair.Length==2 && (pair[1].Length>5 || !int.TryParse(pair[1],System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,out port) || port<1 || port>65535)))return false;
            string name=string.Equals(pair[0],"localhost",StringComparison.OrdinalIgnoreCase)?Local:pair[0];
            if(!IPAddress.TryParse(name,out var ip) || ip.ToString()!=name || ip.AddressFamily!=AddressFamily.InterNetwork)return false;
            if(name!=Local)
            {
                if(code.Length==0){error="Не хватает кода входа. Попроси друга скопировать приглашение в меню F2.";return false;}
                if(Network(ip,"")=="")
                {
                    string vpn=Network(ip,"Radmin Hamachi Tailscale");
                    if(vpn=="")return false;
                    if(!Array.Exists(available??Interfaces(),r=>r.name==vpn))
                    {
                        error="Подключись к сети друга в "+vpn+" и повтори вход.";
                        return false;
                    }
                }
            }
            host=name+":"+port;
            key=code;
            error="";
            return true;
        }
    }
}
