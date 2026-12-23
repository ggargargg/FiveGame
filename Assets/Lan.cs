using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Collections.Generic;
using UnityEngine;

// Only the host accepts commands. TCP frames are newline-delimited UTF-8.
public sealed class Lan : IDisposable
{
    const int Port=38951;
    const int RoomPort=Port+1, QueryPort=Port+2;
    static readonly byte[] Query=Encoding.ASCII.GetBytes("FIVE?");
    readonly HashSet<IPAddress> targets=new HashSet<IPAddress>{IPAddress.Broadcast};
    public string room="",address="",error="";
    public bool Host,Connected,Lost;
    public readonly Dictionary<string,string> rooms=new Dictionary<string,string>();
    public Action<string> received;
    TcpListener listener;
    TcpClient peer;
    Task dial;
    UdpClient udp;
    readonly string key=Guid.NewGuid().ToString("N");
    string guest="",pending="";
    readonly byte[] buffer=new byte[4096];
    float last,beat,retry,advert;
    string DiscoverInterfaces()
    {
        var list=new List<string>();
        try{
            foreach(var net in NetworkInterface.GetAllNetworkInterfaces()){
                try{
                    var props=net.GetIPProperties();
                    foreach(var a in props.UnicastAddresses){
                        if(a.Address.AddressFamily!=AddressFamily.InterNetwork||IPAddress.IsLoopback(a.Address))continue;
                        list.Add(a.Address.ToString());
                        var b=a.Address.GetAddressBytes();
                        if(!Private(b))continue;
                        var mask=a.IPv4Mask?.GetAddressBytes();
                        if(mask==null||mask[0]==0||mask[3]>=254)continue;
                        for(int i=0;i<4;i++)b[i]|=(byte)~mask[i];
                        targets.Add(new IPAddress(b));
                    }
                    if(!Host && (net.NetworkInterfaceType==NetworkInterfaceType.Wireless80211 ||
                        net.Name.StartsWith("wlan",StringComparison.OrdinalIgnoreCase)))
                        foreach(var g in props.GatewayAddresses)
                            if(g.Address.AddressFamily==AddressFamily.InterNetwork && Private(g.Address.GetAddressBytes()))
                                targets.Add(g.Address);
                }catch(Exception ex){Warn(ex);}
            }
        }catch(Exception ex){Warn(ex);}
        return string.Join("  ",list);
    }
    static bool Private(byte[] b)=>b[0]==10 || (b[0]==172 && b[1]>=16 && b[1]<=31) ||
        (b[0]==192 && b[1]==168);
    bool warned;
    void Warn(Exception ex)
    {
        if(warned)return;
        warned=true;
        Debug.LogWarning("局域网发现异常 "+ex.Message);
    }
    public void Search()
    {
        rooms.Clear();
        DiscoverInterfaces();
        if(udp==null) udp=new UdpClient(RoomPort){EnableBroadcast=true};
        udp.Client.Blocking=false;
    }
    public void Create()
    {
        Host=true;
        room=UnityEngine.Random.Range(100000,1000000).ToString();
        listener=new TcpListener(IPAddress.Any,Port);
        listener.Start(2);
        address=DiscoverInterfaces();
        try{udp=new UdpClient(QueryPort){EnableBroadcast=true};}
        catch(SocketException ex){
            Warn(ex);
            udp=new UdpClient(){EnableBroadcast=true};
        }
        udp.Client.Blocking=false;
    }
    public static char ValidateIPChar(string text,int index,char c)
    {
        if(c>='0'&&c<='9')return c;
        return c=='.'||c=='。'||c=='．'?'.':'\0';
    }
    public static bool ValidIP(string ip)
    {
        var parts=ip.Split('.');
        if(parts.Length!=4)return false;
        foreach(var p in parts){
            if(p.Length==0||p.Length>3||(p.Length>1&&p[0]=='0'))return false;
            foreach(char c in p)if(c<'0'||c>'9')return false;
            if(!byte.TryParse(p,out _))return false;
        }
        return true;
    }
    public void Join(string ip)
    {
        if(!ValidIP(ip))
            throw new ArgumentException();
        address=ip;
        udp?.Close();udp=null;
        Dial();
    }
    float Now=>Time.realtimeSinceStartup;
    void Dial()
    {
        peer=new TcpClient();
        last=Now;
        dial=peer.ConnectAsync(IPAddress.Parse(address),Port);
    }
    public void Send(string line)
    {
        if(peer==null||dial!=null) return;
        try{
            byte[] bytes=Encoding.UTF8.GetBytes(line+"\n");
            peer.GetStream().Write(bytes,0,bytes.Length);
        }catch{Drop();}
    }
    void Drop()
    {
        if(Connected) Lost=true;
        Connected=false;
        peer?.Close();peer=null;pending="";dial=null;
        retry=Now+2;
        if(!Host&&!Lost) error="连接失败，请检查房主 IP";
    }
    void Frame(string s)
    {
        if(!Connected)
        {
            if(Host && s.StartsWith("G5 ") && s.Length==35 && (guest==""||guest==s.Substring(3))){
                guest=s.Substring(3);
                Connected=true;Send("OK "+room);
            }else if(!Host && s.StartsWith("OK ")&&s.Length==9){
                room=s.Substring(3);Connected=true;
            }else{Drop();return;}
            Lost=false;received?.Invoke("connected");
        }
        else if(s!=".") received?.Invoke(s);
    }
    public void Tick()
    {
        try{
            if(udp!=null && guest=="" && Now>=advert){
                advert=Now+(Host?1:2);
                byte[] data=Host?Encoding.ASCII.GetBytes("FIVE "+room):Query;
                foreach(var target in targets){
                    try{udp.Send(data,data.Length,new IPEndPoint(target,Host?RoomPort:QueryPort));}
                    catch(SocketException ex){Warn(ex);}
                }
            }
            if(udp!=null && guest=="")
                for(int i=0;i<10&&udp.Available>0;i++){
                    IPEndPoint from=null;
                    string s=Encoding.ASCII.GetString(udp.Receive(ref from));
                    if(Host && s=="FIVE?" && from.Port==RoomPort){
                        var reply=Encoding.ASCII.GetBytes("FIVE "+room);
                        udp.Send(reply,reply.Length,from);
                    }
                    if(!Host&&s.StartsWith("FIVE ")&&s.Length==11&&int.TryParse(s.Substring(5),out _))
                        rooms[from.Address.ToString()]=s.Substring(5);
                }
        }catch(SocketException ex){Warn(ex);}
        try{
            if(Host&&listener.Pending()){
                var next=listener.AcceptTcpClient();
                if(peer!=null) next.Close();
                else{peer=next;last=Now;}
            }
            if(peer==null){
                if(!Host&&Lost&&Now>=retry) Dial();
                return;
            }
            if(dial!=null){
                if(!dial.IsCompleted){if(Now-last>5) Drop();return;}
                dial.GetAwaiter().GetResult();dial=null;
                Send("G5 "+key);
                if(peer==null)return;
            }
            peer.SendTimeout=300;
            if(peer.Client.Poll(0,SelectMode.SelectRead)){
                int n=peer.GetStream().Read(buffer,0,buffer.Length);
                if(n==0){Drop();return;}
                last=Now;
                pending+=Encoding.ASCII.GetString(buffer,0,n);
                int i;
                while((i=pending.IndexOf('\n'))>=0){
                    string line=pending.Substring(0,i);pending=pending.Substring(i+1);
                    Frame(line);if(peer==null)return;
                }
                if(pending.Length>8192){Drop();return;}
            }
            if(Now-last>(Connected?12:5)){Drop();return;}
            if(Connected&&Now>beat){beat=Now+3;Send(".");}
        }catch(Exception){Drop();}
    }
    public void Dispose(){listener?.Stop();udp?.Close();peer?.Close();peer=null;Connected=false;}
}
