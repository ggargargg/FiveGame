using System;
using System.Collections.Generic;
using UnityEngine;

// 跳棋联机（2/3/4/6 人，房主权威，复用 Lan.cs 的多客端 TCP + UDP 发现）。
// 房主座位 0，客端按加入顺序占座位 1..N-1；客端槽位 slot 对应座位 slot+1。
// 帧：
//   房主→客  Y <seat> <players>             告知客端座位与总人数（握手后、重连后各发一次）
//   房主→客  S <base64(StarNetState)>       全量状态（含轮次、重开请求/投票、结束原因）
//   客→房主  M <round> <moveCount> <code>   着法，code=from*128+to，-1 为停一手
//   客→房主  R <round>                      请求重开（房主置 request=发起者座位+1 并广播）
//   客→房主  A <round> / D <round>          同意 / 拒绝重开（在座玩家全部同意才重开）
//   客→房主  Q <round>                      退出（该座位离场；只剩一人时判其获胜）
//   双向     CAT <round> <seat> <id>        表情（客端发给房主，房主转发给其他客端）
[Serializable]
public class StarNetState
{
    public StarMatch game;
    public int round,request,votes;   // request=重开发起者座位+1；votes=已同意座位位掩码
    public string reason="";
}

public partial class InkGame
{
    int netGame;                    // 0 五子棋 / 1 跳棋：大厅与收包分流
    bool starOnline;                // 当前处于联机对局（含结算）
    int starSeat,starRound=1,starRequest,starVotes,starVoted,starTotal;
    int starPending=-2;
    string starReason="全部棋子抵达对岸";
    readonly float[] starOffline={-1,-1,-1,-1,-1,-1};   // 各座位掉线起始时间，-1 在线
    bool starAskRestart;
    bool StarLinked=>net!=null&&net.Connected;
    // 掉线暂停：任一在座玩家掉线都暂停对局并倒计时 60 秒，超时由房主判其离场。
    // 已离场座位不再算掉线：否则退出后立刻断开的连接会把房主永远卡在「等待重连」。
    int StarOfflineSeat
    {
        get{
            for(int s=0;s<star.players;s++)
                if((star.gone&(1<<s))==0&&starOffline[s]>=0)return s;
            return -1;
        }
    }
    // 已发起或已同意重开、等待其他在座玩家确认。
    bool StarWaitingRestart=>starRequest!=0&&(starRequest==starSeat+1||starVoted==starRequest);
    // 重开投票已凑齐：在座玩家全部同意，且至少还有两人在座（只剩自己时不再重开）。
    bool StarRestartReady=>starRequest!=0&&star.ActiveCount>1&&(starVotes&StarActiveMask)==StarActiveMask;
    int StarActiveMask
    {
        get{int m=0;for(int s=0;s<star.players;s++)if((star.gone&(1<<s))==0)m|=1<<s;return m;}
    }
    void StarClearOffline(){for(int i=0;i<6;i++)starOffline[i]=-1;}

    void StarLobby()
    {
        net?.Dispose();
        net=new Lan();net.tag="STAR";net.capacity=Math.Max(1,starCount-1);
        net.received=Receive;net.hostReceived=StarHostReceive;netGame=1;
        starOnline=false;offline=-1;starSel=-1;starMoves.Clear();picker=false;settingsOverlay=false;
        starSeat=0;starRequest=0;starVotes=0;starVoted=0;starTotal=0;starAskRestart=false;StarClearOffline();
        Go(2);
        try{net.Search();}catch{notice="自动搜索不可用，请输入 IP";dirty=true;}
    }
    // 房主凑齐 starCount-1 个客端后开局：座位 0 = 房主，客端占座位 1..N-1。
    void StarBeginHost()
    {
        starOnline=true;starSeat=0;star=new StarMatch();star.Reset(starCount);star.airJump=starAir;
        starRound=1;starRequest=0;starVotes=0;starVoted=0;starPending=-2;starReason="全部棋子抵达对岸";
        starAskRestart=false;StarClearOffline();starSel=-1;picker=false;notice="";StarRefresh();
        starNextAI=Time.realtimeSinceStartup+.6f;
        Go(9);StarSync();
    }
    void StarSync()
    {
        if(!starOnline||net==null||!net.Host||!net.Connected)return;
        var st=new StarNetState{game=star,round=starRound,request=starRequest,votes=starVotes,reason=starReason};
        net.Send("S "+Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(st))));
    }
    // 房主本地落子并广播；客只发着法帧，等房主回状态后才更新棋盘。
    void StarSendMove(int code)
    {
        if(!starOnline||!StarLinked)return;
        notice="";
        if(net.Host){
            bool ok=code<0?star.Pass():star.Play(code);
            if(!ok){StarSync();return;}
            starSel=-1;StarRefresh();
            if(code>=0){Click();MoveHaptic();}else notice="无子可走，停一手";
            starNextAI=Time.realtimeSinceStartup+.6f;
            StarSync();dirty=true;
        }else{
            if(starPending!=-2)return;
            starPending=code;starSel=-1;
            net.Send($"M {starRound} {star.moves.Count} {code}");
            starNextAI=Time.realtimeSinceStartup+.8f;
            if(code<0)notice="无子可走，停一手";
            dirty=true;
        }
    }
    void StarResetRound()
    {
        starSel=-1;picker=false;notice="";starPending=-2;
        if(starAskRestart){question="";starAskRestart=false;}
        star.ResetRound();   // airJump 与已离场座位保持不变
        starRound++;starRequest=0;starVotes=0;starVoted=0;starReason="全部棋子抵达对岸";
        StarRefresh();starNextAI=Time.realtimeSinceStartup+.6f;
        StarSync();dirty=true;
    }
    void StarRequestRestart()
    {
        // 只剩自己一人（对手全部退出/掉线离场）时不再重开，避免进入单人无法结束的局面。
        if(!StarLinked||starRequest!=0||star.ActiveCount<=1)return;
        if(net.Host){
            starRequest=starSeat+1;starVotes=1<<starSeat;starVoted=0;
            if(StarRestartReady){StarResetRound();return;}
            StarSync();dirty=true;
        }else net.Send($"R {starRound}");
    }
    void StarRestart(){if(starOnline)StarRequestRestart();else StartStar();}
    void StarQuit()
    {
        if(starOnline&&star.winner==0&&StarLinked){
            if(net.Host){
                // 房主退出后无人权威：2 人判客端胜；多人按剩余棋子最少者判胜，先广播终局状态再退出。
                int best=-1,bestRem=int.MaxValue;
                for(int s=0;s<star.players;s++){
                    if(s==starSeat||(star.gone&(1<<s))!=0)continue;
                    int rem=star.Remaining(s);
                    if(rem<bestRem){bestRem=rem;best=s;}
                }
                star.winner=(best>=0?best:starSeat)+1;
                starReason=star.players==2?"对方退出":"房主退出";
                StarSync();
            }else net.Send($"Q {starRound}");
        }
        StarExit();
    }
    void StarAnswerRestart(bool yes)
    {
        if(!StarLinked)return;
        starAskRestart=false;
        if(net.Host){
            if(starRequest==0||starRequest==starSeat+1)return;
            if(yes){
                starVotes|=1<<starSeat;
                if(StarRestartReady){StarResetRound();return;}
                starVoted=starRequest;
            }else{starRequest=0;starVotes=0;starVoted=0;}
            StarSync();dirty=true;
        }else{
            if(starRequest==0||starRequest==starSeat+1)return;
            starVoted=starRequest;
            net.Send($"{(yes?"A":"D")} {starRound}");
            if(yes)starSel=-1;
            dirty=true;
        }
    }
    void StarTimeout()
    {
        if(star.winner!=0)return;
        star.winner=1;starReason="连接中断";   // 以房主结果为准：房主（座位 0）胜
        starSel=-1;picker=false;question="";starAskRestart=false;dirty=true;
    }
    // 某座位退出/掉线超时：清掉其棋子并跳过其回合；只剩一人时判其获胜（2 人即对方胜）。
    // 结算页（winner!=0）也走这里：只标离场、保留终局棋盘，好把该座位从重开投票里剔除。
    void StarEliminate(int seat,string why)
    {
        if(!starOnline||seat<=0||seat>=star.players||(star.gone&(1<<seat))!=0)return;
        bool over=star.winner!=0;
        if(over)star.Leave(seat);else star.Eliminate(seat);
        starOffline[seat]=-1;
        starSel=-1;
        if(!over){
            if(star.winner!=0)
                starReason=star.players==2?(why=="退出"?"对方退出":"对方掉线"):(why=="退出"?"其他玩家退出":"其他玩家掉线");
            else notice=StarName(seat)+" "+why+"，已离场";
        }
        // 发起者离场或只剩一人：取消未完成的重开请求，避免永远停在「等待确认」。
        if(starRequest==seat+1||star.ActiveCount<=1){
            starRequest=0;starVotes=0;starVoted=0;
            if(starAskRestart){question="";starAskRestart=false;}
        }
        StarRefresh();
        if(StarRestartReady){StarResetRound();return;}
        StarSync();dirty=true;
    }
    // 掉线检测与超时处理（房主按座位逐一倒计时；客端只关心自己与房主的连接）。
    void StarNetTick(float now)
    {
        if(net==null||!starOnline)return;
        if(net.Host){
            // 结算页也要倒计时：有人直接关掉应用时，超时后从重开投票里剔除，避免房主永远等不齐。
            for(int s=1;s<star.players;s++){
                if((star.gone&(1<<s))!=0||starOffline[s]<0)continue;
                if(now-starOffline[s]>=60)StarEliminate(s,"掉线");
            }
            return;
        }
        if(page!=9&&net.Lost){net.error="与房主的连接已断开";return;}
        if(starSeat<0)return;
        if(net.Lost&&starOffline[starSeat]<0)starOffline[starSeat]=now;
        if(starOffline[starSeat]>=0&&now-starOffline[starSeat]>=60){
            // 已离场的观战者掉线不再判「连接中断」，以房主结果为准。
            if(star.winner==0&&(star.gone&(1<<starSeat))==0)StarTimeout();
            net.Dispose();net=null;
            offline=-1;
        }
    }
    // 客端收到的帧。
    void StarReceive(string s)
    {
        if(s=="connected"){
            offline=-1;
            if(!starOnline){starOnline=true;starSeat=-1;starTotal=0;starPending=-2;StarClearOffline();}
            if(starSeat>=0)starOffline[starSeat]=-1;
            dirty=true;return;
        }
        if(s.StartsWith("CAT ",StringComparison.Ordinal)){StarReceiveSticker(s);return;}
        if(s.StartsWith("Y ",StringComparison.Ordinal)){StarReceiveSeat(s);return;}
        if(s.StartsWith("S ",StringComparison.Ordinal)){StarApplyState(s.Substring(2));return;}
        if(s.StartsWith("Q ",StringComparison.Ordinal)&&star.winner==0&&
            int.TryParse(s.Substring(2),out int qr)&&qr==starRound){
            star.winner=starSeat+1;starReason="对方退出";starSel=-1;picker=false;dirty=true;
        }
    }
    void StarReceiveSeat(string s)
    {
        var p=s.Split(' ');
        if(p.Length!=3||!int.TryParse(p[1],out int seat)||!int.TryParse(p[2],out int total))return;
        if(total!=2&&total!=3&&total!=4&&total!=6)return;
        if(seat<1||seat>=total)return;
        starSeat=seat;starTotal=total;starOnline=true;starOffline[seat]=-1;offline=-1;dirty=true;
    }
    // 房主：客端连接事件与帧（slot 为客端槽位，座位 = slot+1）。
    void StarHostReceive(int slot,string s)
    {
        if(net==null||!net.Host)return;
        int seat=slot+1;
        if(s=="connected"){
            offline=-1;
            if(starOnline&&seat<star.players){
                // 对局中重连：补发座位与当前状态
                net.SendTo(slot,$"Y {seat} {star.players}");
                starOffline[seat]=-1;StarSync();dirty=true;return;
            }
            if(!starOnline&&seat<starCount){
                net.SendTo(slot,$"Y {seat} {starCount}");
                if(net.OnlineGuests==starCount-1&&(page==2||page==3))StarBeginHost();
                else dirty=true;
            }
            return;
        }
        if(s=="lost"){
            if(!starOnline){net.Release(slot);dirty=true;return;}   // 等待房间：直接释放槽位
            // 已离场座位（退出/超时）断线不再计入掉线，避免把对局卡在等待重连。
            if(seat<star.players&&(star.gone&(1<<seat))==0&&starOffline[seat]<0){starOffline[seat]=Time.realtimeSinceStartup;dirty=true;}
            return;
        }
        if(s.StartsWith("CAT ",StringComparison.Ordinal)){
            var cp=s.Split(' ');
            if(cp.Length==4&&int.TryParse(cp[2],out int cs)&&cs==seat){StarReceiveSticker(s);net.Send(s);}
            return;
        }
        var p=s.Split(' ');
        if(p.Length==4&&p[0]=="M"){
            int r=0,n=0,code=0;
            bool valid=int.TryParse(p[1],out r)&&r==starRound&&
                int.TryParse(p[2],out n)&&n==star.moves.Count&&int.TryParse(p[3],out code);
            if(!valid||star.winner!=0||star.Turn!=seat||code<-1||code>=StarMatch.Holes*128){StarSync();return;}
            if(!(code<0?star.Pass():star.Play(code))){StarSync();return;}   // 非法着法：回发当前状态让客端对齐
            starSel=-1;notice="";StarRefresh();if(code>=0)Click();
            StarSync();dirty=true;return;
        }
        if(p.Length==2&&int.TryParse(p[1],out int rr)&&rr==starRound){
            bool active=(star.gone&(1<<seat))==0;   // 已离场座位不再参与重开投票
            if(p[0]=="R"&&active&&starRequest==0){
                starRequest=seat+1;starVotes=1<<seat;starVoted=0;
                if(seat!=starSeat&&question==""){starSel=-1;picker=false;settingsOverlay=false;
                    starAskRestart=true;
                    Ask(StarName(seat)+"请求重新开始",()=>StarAnswerRestart(true),()=>StarAnswerRestart(false));}
                StarSync();dirty=true;
            }else if(p[0]=="A"&&active&&starRequest!=0&&starRequest!=seat+1){
                starVotes|=1<<seat;
                if(StarRestartReady)StarResetRound();
                else{StarSync();dirty=true;}
            }else if(p[0]=="D"&&active&&starRequest!=0&&starRequest!=seat+1){
                starRequest=0;starVotes=0;starVoted=0;
                if(starAskRestart){question="";starAskRestart=false;}
                StarSync();dirty=true;
            }else if(p[0]=="Q"&&star.winner==0)StarEliminate(seat,"退出");
        }
    }
    void StarApplyState(string body)
    {
        StarNetState st;
        try{st=JsonUtility.FromJson<StarNetState>(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(body)));}
        catch{return;}
        if(st==null||st.game==null)return;
        var g=st.game;
        if(starSeat<0)return;
        if(g.players!=2&&g.players!=3&&g.players!=4&&g.players!=6)return;
        if(g.board==null||g.board.Length!=StarMatch.Holes||g.moves==null||g.moves.Count>20000)return;
        if(g.winner<0||g.winner>g.players||st.round<1||st.request<0||st.request>g.players||
            st.votes<0||st.votes>=(1<<g.players)||g.gone<0||g.gone>=(1<<g.players))return;
        foreach(int m in g.moves)
            if(m!=-1&&(m<0||m/128>=StarMatch.Holes||m%128>=StarMatch.Holes))return;
        bool sameRound=st.round==starRound;
        if(sameRound&&g.moves.Count<star.moves.Count)return;
        bool newMove=sameRound&&g.moves.Count==star.moves.Count+1;
        int last=newMove?g.moves[g.moves.Count-1]:-2;
        if(!sameRound){question="";starAskRestart=false;notice="";starSel=-1;picker=false;starVoted=0;}
        if(newMove){if(last>=0)Click();if(last>=0&&starPending!=-2&&last==starPending)MoveHaptic();notice="";}
        else if(sameRound&&starPending!=-2)starNextAI=Time.realtimeSinceStartup+1f;   // 着法被拒：稍后再试，避免空转
        starPending=-2;
        starOffline[starSeat]=-1;offline=-1;
        star=g;starRound=st.round;starRequest=st.request;starVotes=st.votes;
        starReason=string.IsNullOrEmpty(st.reason)?"全部棋子抵达对岸":st.reason;
        StarRefresh();
        if(page!=9){Go(9);starNextAI=Time.realtimeSinceStartup+.6f;}
        // 重开请求：由别的玩家发起且自己尚未答复时弹确认（结算页同样弹，避免卡在结果页）。
        if(starRequest!=0&&starRequest!=starSeat+1&&starVoted!=starRequest&&question==""){
            starSel=-1;picker=false;settingsOverlay=false;
            starAskRestart=true;
            Ask(StarName(starRequest-1)+"请求重新开始",()=>StarAnswerRestart(true),()=>StarAnswerRestart(false));
        }
        if(starRequest==0){
            starVoted=0;
            if(starAskRestart){question="";starAskRestart=false;}
        }
        dirty=true;
    }
    void StarReceiveSticker(string s)
    {
        if(!starOnline||star.winner!=0)return;
        var p=s.Split(' ');
        if(p.Length!=4||!int.TryParse(p[1],out int r)||r!=starRound)return;
        if(!int.TryParse(p[2],out int seat)||seat==starSeat||seat<0||seat>=star.players)return;
        if(!int.TryParse(p[3],out int id)||id<0||id>=tiles.Length)return;
        if(Time.realtimeSinceStartup-other.sent<1.8f)return;
        // 3 人以上：把气泡挪到发表情的座位（需要重绘才能挂到对应色子格上）。
        if(star.players>2&&other.seat!=seat){other.seat=seat;dirty=true;}
        var rx=ReactionOf(seat);
        if(rx!=null)ShowSticker(rx,id);
    }
    // 退出联机/本地跳棋对局：释放端口并回到跳棋设置页。
    void StarExit()
    {
        if(net!=null){net.Dispose();net=null;}
        starOnline=false;starSeat=0;netGame=0;offline=-1;
        starRequest=0;starVotes=0;starVoted=0;starTotal=0;starPending=-2;starSel=-1;starMoves.Clear();
        starAskRestart=false;StarClearOffline();
        picker=false;question="";accept=null;decline=null;
        Go(8);
    }
}
