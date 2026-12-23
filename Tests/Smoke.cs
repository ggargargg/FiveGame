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
            h.received=s=>{got=s;if(s=="1 0 112")h.Send("reply");};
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
    }
}
