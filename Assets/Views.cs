using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;
using System.Linq;
public partial class InkGame
{
    int preview=-1;
    RawImage ghost,ring;
    Texture2D ringTexture;
    void ClearPreview()
    {
        preview=-1;
        pendingMove=-1;
        if(ghost)ghost.enabled=false;
        if(ring)ring.enabled=false;
    }
    void OnApplicationFocus(bool focused){if(!focused)dirty=true;}
    void Grid(int y,int size,bool playable)
    {
        int count=game.moves.Count;
        float gap=size/15f,x=270-size*.5f+gap*.5f,z=y+gap*.5f;
        Panel(x-gap*.5f-7,y-7,size+14,size+14,paper);
        Box(x-gap*.5f,y,size,size,Color.white,wood);
        for(int i=0;i<15;i++){
            Box(x-.6f,z+i*gap-.6f,gap*14+1.2f,1.2f,C("916F4A"));
            Box(x+i*gap-.6f,z,1.2f,gap*14,C("916F4A"));
        }
        foreach(int p in new[]{48,56,112,168,176})
            Box(x+p%15*gap-4,z+p/15*gap-4,8,8,dark,black);
        int last=count==0?-1:game.moves[count-1];
        var line=last>=0&&game.winner!=0?Match.Line(game.Board(),last):null;
        for(int i=0;i<count;i++){
            int p=game.moves[i];
            float a=x+p%15*gap,b=z+p/15*gap,d=gap*.96f;
            Box(a-d/2+1,b-d/2+2,d,d,new Color(0,0,0,.42f),black);
            Box(a-d/2,b-d/2,d,d,Color.white,i%2==0?black:white);
            if(line!=null&&line.Contains(p))Box(a-4,b-4,8,8,C("FF8645"),white);
            else if(last==p&&Pref(4)==1)Box(a-4,b-4,8,8,red,white);
        }
        if(!playable)return;
        ghost=Box(0,0,gap,gap,new Color(1,1,1,.55f),game.Turn==1?black:white);
        if(!ringTexture)ringTexture=Paint(96,96,(u,v)=>{
            float radius=new Vector2(u-47.5f,v-47.5f).magnitude;
            return new Color(1,1,1,Mathf.Clamp01(4-Mathf.Abs(radius-43)));
        });
        ring=Box(0,0,gap,gap,accent,ringTexture);
        void ShowSelection(){
            ghost.enabled=ring.enabled=preview>=0;
            if(preview<0)return;
            ghost.rectTransform.anchoredPosition=ring.rectTransform.anchoredPosition=
                new Vector2(x+preview%15*gap-270,495-z-preview/15*gap);
        }
        ShowSelection();
        var pad=Box(270-size/2,y,size,size,Color.clear);
        pad.raycastTarget=true;
        var trigger=pad.gameObject.AddComponent<EventTrigger>();
        int pressed=-1;
        foreach(var type in new[]{EventTriggerType.PointerDown,EventTriggerType.Drag,EventTriggerType.PointerUp}){
            var entry=new EventTrigger.Entry{eventID=type};
            entry.callback.AddListener(data=>{
                var pointer=(PointerEventData)data;
                if(pointer.button!=PointerEventData.InputButton.Left)return;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root,pointer.position,null,out var pos);
                int a=Mathf.RoundToInt((pos.x+270-x)/gap),b=Mathf.RoundToInt((495-pos.y-z)/gap);
                int p=a+b*15;
                if(dirty||picker||settingsOverlay||question!=""||Input.touchCount>1||!CanMove()||a<0||b<0||a>=15||b>=15||game.moves.Contains(p)){
                    pressed=-1;return;
                }
                if(type==EventTriggerType.PointerDown){
                    pressed=p;return;
                }
                if(pressed!=p||type==EventTriggerType.Drag||pointer.dragging){
                    pressed=-1;return;
                }
                if(type!=EventTriggerType.PointerUp)return;
                pressed=-1;
                if(preview==p){
                    ClearPreview();
                    Command(p);
                    return;
                }
                preview=p;
                ShowSelection();
            });
            trigger.triggers.Add(entry);
        }
    }
    bool CanMove()=>pendingMove<0&&game.winner==0&&game.offer==0&&(mode==0||game.Turn==me)&&(mode!=2||net.Connected);
    void BoardView()
    {
        Head(mode==2?"房间号 "+net.room:ModeName(mode));
        PlayerStrip(false);
        PlayerStrip(true);
        status=Label("",12,768,516,55,24,dark);
        Grid(160,520,true);
        Btn("悔棋",22,833,153,75,()=>Request(-1));
        Btn("求和",194,833,153,75,()=>Request(-2));
        Btn("认输",365,833,153,75,()=>Ask("确定认输？",()=>Command(-3)));
        Clock();
        if(mode==2&&picker)Picker();
    }
    void Clock()
    {
        if(!status||page!=5)return;
        string Player(int c){
            int s=game.Turn==c?Mathf.Max(0,Mathf.CeilToInt(game.seconds)):60;
            return $"{s/60:00}:{s%60:00}";
        }
        top.text=Player(3-me);bottom.text=Player(me);
        status.text=offline>=0?"连接中断，等待重连 "+Math.Max(0,60-(int)(Time.realtimeSinceStartup-offline)):
            game.offer!=0?"正在等待答复":preview>=0?"再点同一位置确认":
            mode==0?(game.Turn==1?"黑棋 · 请选择位置":"白棋 · 请选择位置"):CanMove()?"请选择落子位置":"等待对方落子";
    }
    string ModeName(int m)=>new[]{"本地双人","人机对战","局域网对战"}[m];
    string Outcome(Match g,int m,int c)=>g.winner==3?"和棋":m==0?(g.winner==1?"黑胜":"白胜"):g.winner==c?"胜利":"惜败";
    void Result()
    {
        string title=Outcome(game,mode,me);
        if(title=="胜利")Art(cats,1060,5,447,254,115,4,310);
        else{
            var t=tiles[title=="惜败"?5:2];
            Art(stickers,t.x,t.y,t.width,t.height,208,0,124);
            Label(title,0,112,540,70,51);
        }
        Grid(211,420,false);
        int seconds=(int)game.elapsed;
        Label(game.reason+"  "+game.moves.Count+" 手",22,653,250,62,23);
        Box(270,673,1,23,new Color(0,.3f,.25f,.35f));
        Label($"用时   {seconds/60:00}:{seconds%60:00}",278,653,210,62,24);
        if(mode!=2||net.Connected) MainButton(mode==2&&(game.ready&netSeat)!=0?"等待对方确认":"再来一局",743,()=>Command(-6),true);
        MainButton("返回首页",839,Home);
    }
    void Rooms()
    {
        Head(page==2?(netGame==1?"联机对战":"局域网对战"):netGame==1&&starCount>2?"等待玩家":"等待对手");
        if(netGame==1)StarEmblem(162,108);else Emblem(162,108);
        if(page==3){
            Label(net.Host?"房间号  "+net.room:"正在连接",0,397,540,82,36,dark);
            Label(net.address,18,500,504,92,24);
            string sub;
            if(netGame==1)
                sub=net.Host?starCount+" 人联机 · 已加入 "+(net.OnlineGuests+1)+"/"+starCount+"，等待玩家加入"
                    :starSeat>=0?"已加入 · 座位 "+(starSeat+1)+"（共 "+starTotal+" 人），等待开始":"正在加入房间";
            else sub="请连接同一局域网";
            Label(sub,0,635,540,66);
            MainButton("离开房间",802,()=>{if(netGame==1)StarExit();else Home();});return;
        }
        MainButton("创建房间",382,()=>Connect(null),true);
        Label("附近的房间",18,470,236,60);
        Btn("刷新",380,475,124,54,()=>{if(netGame==1)StarLobby();else Lobby();});
        int y=540;
        foreach(var pair in net.rooms.Take(3)){
            Btn(pair.Value+"    "+pair.Key+"    加入",25,y,490,63,()=>Connect(pair.Key));y+=71;
        }
        var bg=Panel(24,778,316,72,paper);bg.raycastTarget=true;
        var field=bg.gameObject.AddComponent<InputField>();
        field.textComponent=Label("",37,778,290,72,26);
        field.placeholder=Label("输入房主 IP",37,778,290,72,24,Color.gray);
        field.keyboardType=TouchScreenKeyboardType.Default;
        field.onValidateInput=Lan.ValidateIPChar;
        field.characterLimit=15;
        field.text=ip;field.onValueChanged.AddListener(s=>ip=s);
        Btn("加入",356,778,160,72,()=>Connect(ip),true);
    }
}
