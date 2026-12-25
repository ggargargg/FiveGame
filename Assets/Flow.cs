using UnityEngine;
using System;
public partial class InkGame
{
    int netSeat=>net.Host?1:2;
    int pendingMove=-1;
    void MoveHaptic()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if(Pref(2)!=1)return;
        try{
            using var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity=player.GetStatic<AndroidJavaObject>("currentActivity");
            using var motor=activity.Call<AndroidJavaObject>("getSystemService","vibrator");
            if(motor==null||!motor.Call<bool>("hasVibrator"))return;
            using var version=new AndroidJavaClass("android.os.Build$VERSION");
            if(version.GetStatic<int>("SDK_INT")>=26&&motor.Call<bool>("hasAmplitudeControl")){
                using var effects=new AndroidJavaClass("android.os.VibrationEffect");
                using var pulse=effects.CallStatic<AndroidJavaObject>("createOneShot",15L,45);
                motor.Call("vibrate",pulse);
            }else motor.Call("vibrate",8L);
        }catch(AndroidJavaException e){Debug.LogWarning("落子震动不可用 "+e.Message);}
#endif
    }
    void Home(){net?.Dispose();net=null;offline=-1;settingsOverlay=false;starSel=-1;game=new Match();netGame=0;starOnline=false;Go(7);}
    void Back()
    {
        if(picker){picker=false;dirty=true;return;}
        if(question!=""){question="";accept=null;var d=decline;decline=null;d?.Invoke();dirty=true;return;}
        if(settingsOverlay){settingsOverlay=false;dirty=true;return;}
        if(page==5)Ask("确定退出本局？",()=>{Command(-3);Home();});
        else if(page==9){
            if(star.winner==0)Ask(starOnline?"确定退出本局？退出将判负":"确定退出本局？",StarQuit);
            else StarExit();
        }
        else if(page==2||page==3){if(netGame==1)StarExit();else Home();}
        else Home();
    }
    void Ask(string s,Action a,Action d=null){question=s;accept=a;decline=d;dirty=true;}
    void StartGame(int m)
    {
        ClearPreview();
        game=new Match();mode=m;me=m==1?side:1;
        nextAI=Time.realtimeSinceStartup+.55f;
        Go(5);
    }
    void Lobby()
    {
        Home();net=new Lan();net.received=Receive;net.hostReceived=ReceiveHost;Go(2);
        try{net.Search();}catch{notice="自动搜索不可用，请输入 IP";}
    }
    void Connect(string address)
    {
        try{
            if(address==null){
                net.Dispose();net=new Lan();net.tag=netGame==1?"STAR":"FIVE";
                net.capacity=netGame==1?Math.Max(1,starCount-1):1;
                net.received=Receive;net.hostReceived=ReceiveHost;net.Create();
            }else{
                if(!Lan.ValidIP(address.Trim())){notice="请输入完整的 IPv4 地址，例如 10.2.0.1";dirty=true;return;}
                net.Join(address.Trim());
            }
            Go(3);
        }catch{if(netGame==1)StarLobby();else Lobby();notice="请检查 IP 或端口占用";}
    }
    void Request(int cmd)
    {
        if(game.offer!=0||cmd==-1&&(game.moves.Count==0||mode==1&&game.moves.Count==1&&me==2))return;
        if(mode==2)Command(cmd);
        else Ask(cmd==-1?"确认悔棋？":"确认和棋？",()=>Command(cmd));
    }
    void Command(int cmd)
    {
        if(mode==2&&!net.Host){
            if(cmd>=0)pendingMove=cmd;
            net.Send($"{game.round} {game.moves.Count} {cmd}");
            return;
        }
        Apply(cmd,1);
    }
    void Apply(int cmd,int seat)
    {
        if(page==6&&cmd==-6&&game.winner!=0){
            if(mode==2){
                game.ready|=seat;
                if(game.ready!=3){Sync();return;}
            }
            var old=game;StartGame(mode);
            game.round=old.round+1;game.black=3-old.black;
            if(mode==1)me=side=3-side;
            if(mode==2)me=game.Seat(1);
            Sync();return;
        }
        if(page!=5||game.winner!=0)return;
        if(cmd>=0){
            if(mode==2&&game.Seat(game.Turn)!=seat)return;
            int color=game.Turn;
            if(!game.Play(cmd))return;
            ClearPreview();
            // 同机双人时 me 固定为黑棋，只有先手播放音效。
            if(color==me)Click();
            nextAI=Time.realtimeSinceStartup+.5f;
            if(mode==0||color==me)MoveHaptic();
        }else if(cmd==-3)game.Finish(mode==0?3-game.Turn:mode==1?3-me:3-game.Seat(seat),"认输");
        else if((cmd==-1||cmd==-2)&&game.offer==0){
            if(cmd==-1&&game.moves.Count==0)return;
            if(mode==2){game.sender=seat;game.offer=cmd;}
            else if(cmd==-2)game.Finish(3,"双方同意和棋");
            else {ClearPreview();game.Undo(mode==1&&game.Turn==me?2:1);}
        }else if((cmd==-4||cmd==-5)&&game.offer!=0&&seat!=game.sender){
            if(cmd==-4){
                if(game.offer==-2)game.Finish(3,"双方同意和棋");
                else {ClearPreview();game.Undo(game.Seat(game.Turn)==game.sender?Math.Min(2,game.moves.Count):1);}
            }
            game.offer=0;question="";
        }
        Sync();
    }
    void Sync()
    {
        if(mode==2&&net.Host&&net.Connected)
            net.Send(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(game))));
        if(game.winner!=0){
            Go(6);
        }else if(mode==2&&game.offer!=0&&game.sender!=netSeat)
            Ask(game.offer==-1?"对手请求悔棋":"对手请求和棋",()=>Command(-4));
        dirty=true;
    }
    void Receive(string s)
    {
        if(netGame==1){StarReceive(s);return;}
        if(s.StartsWith("CAT ",StringComparison.Ordinal)){ReceiveSticker(s);return;}
        if(s=="connected"){
            ClearPreview();
            offline=-1;
            return;
        }
        var state=JsonUtility.FromJson<Match>(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(s)));
        if(state.moves==null||state.moves.Count>225||state.moves.Exists(p=>p<0||p>=225))throw new FormatException();
        me=state.Seat(2);
        // 客户端等房主确认新棋步，落子后 Turn 已切换到对方。
        if(state.round==game.round&&state.moves.Count==game.moves.Count+1&&3-state.Turn==me){
            Click();
            if(pendingMove==state.moves[state.moves.Count-1])MoveHaptic();
        }
        if(state.round!=game.round||state.moves.Count!=game.moves.Count)ClearPreview();
        pendingMove=-1;
        game=state;mode=2;Go(5);Sync();
    }
    // 房主：客端连接事件与帧（slot 为客端槽位；五子棋 2 人房固定 0，跳棋座位 = slot+1）。
    void ReceiveHost(int slot,string s)
    {
        if(netGame==1){StarHostReceive(slot,s);return;}
        if(s=="connected"){
            ClearPreview();
            offline=-1;
            if(page==3){StartGame(2);Sync();}
            return;
        }
        if(s.StartsWith("CAT ",StringComparison.Ordinal)){ReceiveSticker(s);return;}
        var parts=s.Split(' ');
        if(parts.Length==3&&int.TryParse(parts[0],out int r)&&game.round==r&&
            int.TryParse(parts[1],out int n)&&n==game.moves.Count&&int.TryParse(parts[2],out int cmd))
            Apply(cmd,2);
    }
    double previous;
    int roomsSeen;
    void Update()
    {
        if(safe!=Screen.safeArea)Layout();
        float now=Time.realtimeSinceStartup;
        float dt=(float)(Time.realtimeSinceStartupAsDouble-previous);
        previous=Time.realtimeSinceStartupAsDouble;
        if(Input.GetKeyDown(KeyCode.Escape))Back();
        if(net!=null){
            net.Tick();
            if(net.error!=""){var e=net.error;if(netGame==1)StarLobby();else Lobby();notice=e;}
            if(roomsSeen!=net.rooms.Count){roomsSeen=net.rooms.Count;dirty=true;}
            if(netGame==1)StarNetTick(now);
            else{
                if(net.Lost&&offline<0){ClearPreview();offline=now;dirty=true;}
                if(offline>=0&&now-offline>=60){
                    if(page==5){game.Finish(net.Host?me:3,net.Host?"对方掉线":"连接中断");Sync();}
                    net.Dispose();net=new Lan();
                    offline=-1;
                }
            }
        }
        if(page==5){
            if(offline<0){game.elapsed+=dt;game.seconds-=dt;}
            if(game.seconds<=0&&(mode!=2||net.Host)){
                game.Finish(3-game.Turn,"落子超时");Sync();
            }else if(mode==1&&game.Turn!=me&&now>=nextAI&&question=="")Command(game.Think(level,rng));
            Clock();
            UpdateStickers();
        }
        if(page==9){StarTick();UpdateStickers();}
        if(dirty)Draw();
    }
}
