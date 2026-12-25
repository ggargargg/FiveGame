using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Collections.Generic;
using UnityEngine;

// 房主权威。TCP 帧为换行分隔的 UTF-8。
// 房主支持多客端：capacity 个槽位（2 人房 = 1，6 人房 = 5），客端按加入顺序占 slot，
// 重连按 key 回到原槽位；满员回 FULL <tag> 后断开。
// 客端的帧与 "connected" 走 received；房主收到客端帧与 "connected"/"lost" 走 hostReceived(slot, line)。
public sealed class Lan : IDisposable
{
    const int Port=38951;
    const int RoomPort=Port+1, QueryPort=Port+2;
    static readonly byte[] Query=Encoding.ASCII.GetBytes("FIVE?");
    readonly HashSet<IPAddress> targets=new HashSet<IPAddress>{IPAddress.Broadcast};
    public string room="",address="",error="";
    public string tag="FIVE";   // 房间类型：FIVE 五子棋 / STAR 跳棋；大厅只列出同类型房间
    public bool Host,Connected,Lost;
    public int capacity=1;      // 房主允许的客端数（N 人房 = N-1）
    public readonly Dictionary<string,string> rooms=new Dictionary<string,string>();
    public Action<string> received;          // 客端：帧内容，或 "connected"
    public Action<int,string> hostReceived;  // 房主：slot, "connected" / "lost" / 客端帧
    public sealed class Guest
    {
        public TcpClient peer;
        public string key="",pending="";
        public float last;
        public bool connected;               // 握手完成且在线
        public int slot=-1;                  // 槽位；-1 为尚未握手
    }
    public readonly List<Guest> guests=new List<Guest>();
    TcpListener listener;
    TcpClient peer;
    Task dial;
    UdpClient udp;
    readonly string key=Guid.NewGuid().ToString("N");
    string pending="";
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
        listener.Start(Math.Max(2,capacity+1));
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
    public int OnlineGuests
    {
        get{int n=0;foreach(var g in guests)if(g.connected)n++;return n;}
    }
    public int SeatsUsed
    {
        get{int n=0;foreach(var g in guests)if(g.key!=""&&g.slot>=0)n++;return n;}
    }
    public bool GuestOnline(int slot)
    {
        foreach(var g in guests)if(g.slot==slot&&g.connected)return true;
        return false;
    }
    void Refresh()
    {
        if(!Host)return;
        bool any=false,lost=false;
        foreach(var g in guests){
            if(g.connected)any=true;
            else if(g.key!="")lost=true;
        }
        Connected=any;Lost=lost;
    }
    static void Write(TcpClient c,string line)
    {
        if(c==null)return;
        byte[] bytes=Encoding.UTF8.GetBytes(line+"\n");
        c.GetStream().Write(bytes,0,bytes.Length);
    }
    public void Send(string line)
    {
        if(Host){
            // 写失败时 DropGuest 可能触发回调里 Release 移除槽位，遍历副本避免集合被修改异常。
            foreach(var g in guests.ToArray()){
                if(!g.connected||g.peer==null)continue;
                try{Write(g.peer,line);}catch{DropGuest(g);}
            }
            return;
        }
        if(peer==null||dial!=null)return;
        try{Write(peer,line);}catch{Drop();}
    }
    public void SendTo(int slot,string line)
    {
        if(!Host)return;
        foreach(var g in guests){
            if(g.slot!=slot||!g.connected||g.peer==null)continue;
            try{Write(g.peer,line);}catch{DropGuest(g);}
            return;
        }
    }
    // 释放房主槽位（等待房间阶段客端掉线，或该座位不再保留重连）。
    public void Release(int slot)
    {
        for(int i=guests.Count-1;i>=0;i--){
            var g=guests[i];
            if(g.slot!=slot||g.key=="")continue;
            try{g.peer?.Close();}catch{}
            g.peer=null;
            guests.RemoveAt(i);
        }
        Refresh();
    }
    void Drop()
    {
        if(Connected) Lost=true;
        Connected=false;
        peer?.Close();peer=null;pending="";dial=null;
        retry=Now+2;
        if(!Host&&!Lost) error="连接失败，请检查房主 IP";
    }
    void DropGuest(Guest g)
    {
        try{g.peer?.Close();}catch{}
        g.peer=null;g.pending="";
        if(g.key==""){guests.Remove(g);Refresh();return;}
        if(g.connected){
            g.connected=false;
            Refresh();
            hostReceived?.Invoke(g.slot,"lost");
        }
        Refresh();
    }
    // 客端：握手带房间类型 G5 <tag> <key> ↔ OK <tag> <room>。类型不符回 NO <tag>，
    // 满员回 FULL <tag>，均随后断开，避免客端永远停在「正在加入房间」。
    void Frame(string s)
    {
        if(!Connected){
            if(s.StartsWith("OK ")&&s.Length==14&&s.Substring(3,4)==tag&&int.TryParse(s.Substring(8),out _)){
                room=s.Substring(8);Connected=true;
            }else if(s.StartsWith("NO ")&&s.Length==7&&s.Substring(3,4)!=tag){
                string other=s.Substring(3,4);
                Drop();
                error="对方是"+(other=="STAR"?"跳棋":"五子棋")+"房间，请切换游戏后再加入";
                return;
            }else if(s.StartsWith("FULL ")&&s.Length==9){
                Drop();
                error="房间已满，无法加入";
                return;
            }else{Drop();return;}
            Lost=false;received?.Invoke("connected");
        }
        else if(s!=".") received?.Invoke(s);
    }
    // 房主：处理新客端握手；同 key 重连沿用原槽位，新 key 分配最小空槽，满员回 FULL。
    void HostHandshake(Guest g,string s)
    {
        if(s.Length!=40||!s.StartsWith("G5 ")||s.Substring(3,4)!=tag){
            try{Write(g.peer,"NO "+tag);}catch{}
            g.key="";DropGuest(g);return;
        }
        string k=s.Substring(8);
        if(k.Length!=32){g.key="";DropGuest(g);return;}
        Guest old=null;
        foreach(var e in guests)if(e!=g&&e.key==k){old=e;break;}
        if(old!=null){
            if(old.peer!=null){try{old.peer.Close();}catch{}}
            old.peer=g.peer;old.pending="";old.last=Now;old.connected=true;
            g.peer=null;guests.Remove(g);
            try{Write(old.peer,"OK "+tag+" "+room);}catch{DropGuest(old);return;}
            Refresh();
            hostReceived?.Invoke(old.slot,"connected");
            return;
        }
        var taken=new bool[Math.Max(1,capacity)];
        foreach(var e in guests)if(e.key!=""&&e.slot>=0&&e.slot<capacity)taken[e.slot]=true;
        int slot=-1;
        for(int i=0;i<capacity;i++)if(!taken[i]){slot=i;break;}
        if(slot<0){
            try{Write(g.peer,"FULL "+tag);}catch{}
            g.key="";DropGuest(g);return;
        }
        g.key=k;g.slot=slot;g.connected=true;g.last=Now;g.pending="";
        try{Write(g.peer,"OK "+tag+" "+room);}catch{DropGuest(g);return;}
        Refresh();
        hostReceived?.Invoke(slot,"connected");
    }
    public void Tick()
    {
        try{
            bool advertOn=udp!=null&&(Host?SeatsUsed<capacity:!Connected);
            if(advertOn && Now>=advert){
                advert=Now+(Host?1:2);
                byte[] data=Host?Encoding.ASCII.GetBytes(tag+" "+room):Query;
                foreach(var target in targets){
                    try{udp.Send(data,data.Length,new IPEndPoint(target,Host?RoomPort:QueryPort));}
                    catch(SocketException ex){Warn(ex);}
                }
            }
            if(advertOn)
                for(int i=0;i<10&&udp.Available>0;i++){
                    IPEndPoint from=null;
                    string s=Encoding.ASCII.GetString(udp.Receive(ref from));
                    if(Host && s=="FIVE?" && from.Port==RoomPort){
                        var reply=Encoding.ASCII.GetBytes(tag+" "+room);
                        udp.Send(reply,reply.Length,from);
                    }
                    if(!Host&&s.Length==11&&s.StartsWith(tag+" ")&&int.TryParse(s.Substring(5),out _))
                        rooms[from.Address.ToString()]=s.Substring(5);
                }
        }catch(SocketException ex){Warn(ex);}
        if(Host){HostTick();return;}
        try{
            if(peer==null){
                if(Lost&&Now>=retry) Dial();
                return;
            }
            if(dial!=null){
                if(!dial.IsCompleted){if(Now-last>5) Drop();return;}
                dial.GetAwaiter().GetResult();dial=null;
                Send("G5 "+tag+" "+key);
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
                if(pending.Length>65536){Drop();return;}
            }
            if(Now-last>(Connected?12:5)){Drop();return;}
            if(Connected&&Now>beat){beat=Now+3;Send(".");}
        }catch(Exception){Drop();}
    }
    void HostTick()
    {
        try{
            while(listener!=null&&listener.Pending()){
                var next=listener.AcceptTcpClient();
                if(guests.Count>=capacity+4){next.Close();continue;}
                guests.Add(new Guest{peer=next,last=Now});
            }
        }catch(Exception ex){Warn(ex);}
        foreach(var g in guests.ToArray()){
            if(g.peer==null||!guests.Contains(g))continue;
            try{
                g.peer.SendTimeout=300;
                if(g.peer.Client.Poll(0,SelectMode.SelectRead)){
                    int n=g.peer.GetStream().Read(buffer,0,buffer.Length);
                    if(n==0){DropGuest(g);continue;}
                    g.last=Now;
                    g.pending+=Encoding.ASCII.GetString(buffer,0,n);
                    bool stop=false;
                    int idx;
                    while((idx=g.pending.IndexOf('\n'))>=0){
                        string line=g.pending.Substring(0,idx);g.pending=g.pending.Substring(idx+1);
                        if(g.key==""){
                            HostHandshake(g,line);
                            if(g.peer==null||!guests.Contains(g)){stop=true;break;}
                        }else if(g.connected&&line!=".")hostReceived?.Invoke(g.slot,line);
                        if(g.peer==null){stop=true;break;}
                        if(!guests.Contains(g)){stop=true;break;}
                    }
                    if(stop)continue;
                    if(g.pending.Length>65536){DropGuest(g);continue;}
                }
                if(g.peer!=null&&Now-g.last>(g.connected?12:5)){DropGuest(g);continue;}
            }catch{DropGuest(g);continue;}
        }
        if(Now>beat){
            beat=Now+3;
            foreach(var g in guests){
                if(!g.connected||g.peer==null)continue;
                try{Write(g.peer,".");}catch{}
            }
        }
    }
    public void Dispose()
    {
        listener?.Stop();listener=null;
        udp?.Close();udp=null;
        try{peer?.Close();}catch{}
        peer=null;
        foreach(var g in guests){try{g.peer?.Close();}catch{}g.peer=null;g.connected=false;}
        guests.Clear();
        Connected=false;Lost=false;
    }
}
