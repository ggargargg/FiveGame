using System;
using System.Threading;
using System.Diagnostics;
namespace UnityEngine {
    public static class Debug {public static void LogWarning(string msg)=>Console.WriteLine(msg);}
    public static class Time {
        static Stopwatch timer=Stopwatch.StartNew();
        public static float realtimeSinceStartup=>(float)timer.Elapsed.TotalSeconds;
    }
    public static class Random {public static int Range(int a,int b)=>123456;}
}
class Smoke
{
    static void Check(bool ok){if(!ok)throw new Exception("Check failed");}
    static void Main()
    {
        foreach(int step in new[]{1,15,14,16}){
            Match m=new Match();
            Check(!m.Play(-1)&&!m.Play(225));
            for(int i=0;i<4;i++){
                Check(m.Play(64+i*step));Check(!m.Play(64+i*step));Check(m.Play(i*2));
            }
            Check(m.Play(m.Think(2,new Random(0)))&&m.winner==1&&!m.Play(200));
        }
        var game=new Match();
        foreach(int p in new[]{0,13,2,14,4,15,6,16,8,17}) Check(game.Play(p));
        Check(game.winner==0);game.Undo(2);Check(game.moves.Count==8);
        var b=new Match();
        foreach(int p in new[]{0,30,2,31,4,32,6,33})b.Play(p);
        Check(b.Think(2,new Random(1))==34);
        Console.WriteLine("Rules + AI passed");
        using(var h=new Lan())using(var c=new Lan()){
            string input="";
            foreach(char ch in "10.2。0．1")input+=Lan.ValidateIPChar(input,input.Length,ch);
            Check(input=="10.2.0.1"&&Lan.ValidIP(input)&&Lan.ValidIP("192.168.100.254"));
            Check(!Lan.ValidIP("10.2")&&!Lan.ValidIP("10..2.1")&&!Lan.ValidIP("10.2.0.256"));
            Console.WriteLine("IPv4 validation passed");
            h.Create();c.Search();
            // Suppress host advertisements to test the query/reply path alone.
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            typeof(Lan).GetField("advert",flags).SetValue(h,float.MaxValue);
            var targets=(System.Collections.Generic.HashSet<System.Net.IPAddress>)
                typeof(Lan).GetField("targets",flags).GetValue(c);
            targets.Clear();targets.Add(System.Net.IPAddress.Loopback);
            for(int i=0;i<200&&!c.rooms.ContainsKey("127.0.0.1");i++){c.Tick();h.Tick();Thread.Sleep(5);}
            Check(c.rooms["127.0.0.1"]==h.room);
            Console.WriteLine("UDP query and unicast reply passed");
            c.Join("127.0.0.1");
            string got="",reply="";
            h.hostReceived=(slot,s)=>{got=s;if(s=="1 0 112")h.Send("reply");};
            c.received=s=>{reply=s;if(s=="connected")c.Send("1 0 112");};
            for(int i=0;i<500&&reply!="reply";i++){h.Tick();c.Tick();Thread.Sleep(5);}
            Check(got=="1 0 112"&&reply=="reply");
            Console.WriteLine("LAN handshake and roundtrip passed");
            var socket=(System.Net.Sockets.TcpClient)typeof(Lan).GetField("peer",
                System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(c);
            socket.Close();
            reply="";
            for(int i=0;i<1100&&reply!="reply";i++){h.Tick();c.Tick();Thread.Sleep(5);}
            Check(h.Connected&&c.Connected&&reply=="reply");
            Console.WriteLine("Reconnection passed");
        }
        // 房间类型标签：STAR 房间不能被五子棋大厅（tag=FIVE）列出，切到 STAR 后可见。
        Thread.Sleep(120);
        using(var h=new Lan())using(var c=new Lan()){
            h.tag="STAR";h.Create();c.Search();
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            typeof(Lan).GetField("advert",flags).SetValue(h,float.MaxValue);
            var targets=(System.Collections.Generic.HashSet<System.Net.IPAddress>)
                typeof(Lan).GetField("targets",flags).GetValue(c);
            targets.Clear();targets.Add(System.Net.IPAddress.Loopback);
            for(int i=0;i<80;i++){c.Tick();h.Tick();Thread.Sleep(5);}
            Check(c.rooms.Count==0);
            c.tag="STAR";
            typeof(Lan).GetField("advert",flags).SetValue(c,0f);
            for(int i=0;i<200&&!c.rooms.ContainsKey("127.0.0.1");i++){c.Tick();h.Tick();Thread.Sleep(5);}
            Check(c.rooms.ContainsKey("127.0.0.1")&&c.rooms["127.0.0.1"]==h.room);
            Console.WriteLine("LAN tag filter passed");
        }
        // 游戏类型握手：五子棋客端手输跳棋房主 IP，应收到 NO STAR 报错回大厅，不能互认连接。
        Thread.Sleep(120);
        using(var h=new Lan())using(var c=new Lan()){
            h.tag="STAR";h.Create();
            c.Join("127.0.0.1");
            c.received=s=>{};
            for(int i=0;i<400&&c.error=="";i++){h.Tick();c.Tick();Thread.Sleep(5);}
            Check(!c.Connected&&!h.Connected&&c.error.Contains("跳棋"));
            Console.WriteLine("LAN type handshake reject passed");
        }
        // 同类型（STAR↔STAR）握手应正常建立连接并拿到房间号。
        Thread.Sleep(120);
        using(var h=new Lan())using(var c=new Lan()){
            h.tag="STAR";c.tag="STAR";h.Create();
            c.Join("127.0.0.1");
            bool linked=false;c.received=s=>{if(s=="connected")linked=true;};
            for(int i=0;i<400&&!linked;i++){h.Tick();c.Tick();Thread.Sleep(5);}
            Check(linked&&c.Connected&&h.Connected&&c.room==h.room);
            Console.WriteLine("LAN same-type handshake passed");
        }
        // 多客端（3 人房 capacity=2）：两个客端各占槽位，房主广播两端都收到；满员回 FULL；
        // 槽位 0 掉线后房主收到 lost(0)，该客端同 key 重连回到原槽位。
        Thread.Sleep(120);
        using(var h=new Lan())using(var ca=new Lan())using(var cb=new Lan())using(var cc=new Lan()){
            h.tag="STAR";h.capacity=2;h.Create();
            int slots=0,lostSlot=-1;
            h.hostReceived=(slot,s)=>{
                if(s=="connected")slots|=1<<slot;
                else if(s=="lost")lostSlot=slot;
            };
            string ra="",rb="";
            ca.tag="STAR";cb.tag="STAR";cc.tag="STAR";
            ca.received=s=>ra=s;
            cb.received=s=>rb=s;
            cc.received=s=>{};
            ca.Join("127.0.0.1");cb.Join("127.0.0.1");
            for(int i=0;i<400&&(ra!="connected"||rb!="connected");i++){h.Tick();ca.Tick();cb.Tick();Thread.Sleep(5);}
            Check(slots==3&&h.OnlineGuests==2&&h.Connected&&h.SeatsUsed==2);
            h.Send("ping");
            for(int i=0;i<100&&(ra!="ping"||rb!="ping");i++){ca.Tick();cb.Tick();Thread.Sleep(5);}
            Check(ra=="ping"&&rb=="ping");
            cc.Join("127.0.0.1");
            for(int i=0;i<300&&cc.error=="";i++){h.Tick();cc.Tick();Thread.Sleep(5);}
            Check(cc.error.Contains("已满")&&!cc.Connected&&h.OnlineGuests==2);
            Lan.Guest g0=null;
            foreach(var g in h.guests)if(g.slot==0)g0=g;
            Check(g0!=null);
            g0.peer.Close();
            for(int i=0;i<200&&lostSlot!=0;i++){h.Tick();ca.Tick();Thread.Sleep(5);}
            Check(lostSlot==0&&h.OnlineGuests==1&&h.GuestOnline(1));
            slots=0;ra="";
            for(int i=0;i<1000&&!h.GuestOnline(0);i++){h.Tick();ca.Tick();Thread.Sleep(5);}
            Check(slots==1&&h.OnlineGuests==2&&ca.Connected);
            Console.WriteLine("LAN multi-guest passed");
        }
    }
}
