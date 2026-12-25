using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// 跳棋界面：设置页（page 8）+ 对局页（page 9）。规则在 StarMatch.cs。
public partial class InkGame
{
    const float StarW=38f,StarRowH=31f,StarCenterY=434f;     // v3 立体棋盘：孔距 38、行距 31、中心下移
    static readonly string[] starHex={"F47D28","4F8A9B","BD492F","8B6B4A","5E9C76","9A6FA8"};
    StarMatch star=new StarMatch();
    int starCount=2,starLevel=1;
    bool starAir;
    int starMode;                                    // 0 人机对战 / 1 多人轮流 / 2 联机对战
    bool starHotSeat=>starMode==1;
    bool starNetMode=>starMode==2;
    int starStickerSeat;
    float starNextAI;
    int starSel=-1;
    List<int> starMoves=new List<int>();
    Texture2D[] pegTex;
    Texture2D starBoardTex,starHoleTex,starShadowTex,starPegShadow;
    Texture2D[] starCampHoleTex;
    Texture2D starEmblem;

    // 跳棋专属徽标（Resources/StarEmblem.png，980×676）：双猫沿用五子棋徽标，棋盘换六角星盘。
    // 坐标/尺寸与原 Emblem(y,d) 完全一致：x=270-d*1.55, y=y-d*.48, w=d*3.1, h=w*338/490。
    void StarEmblem(float y,float d)
    {
        if(starEmblem==null)starEmblem=Resources.Load<Texture2D>("StarEmblem");
        if(starEmblem==null){Emblem(y,d);return;}   // 贴图缺失时退回原徽标，避免出现白块
        Box(270-d*1.55f,y-d*.48f,d*3.1f,d*3.1f*338f/490f,Color.white,starEmblem);
    }

    float StarX(int h)=>270f+(StarMatch.HoleQ(h)+StarMatch.HoleR(h)*0.5f)*StarW;
    float StarY(int h)=>StarCenterY-StarMatch.HoleR(h)*StarRowH;
    string StarName(int seat)
    {
        if(seat<0)return "";
        if(starOnline)return seat==starSeat?"你":star.players==2?"对手":"玩家"+(seat+1);
        return starHotSeat?"玩家"+(seat+1):seat==0?"你":"电脑"+seat;
    }
    void StarRefresh(){starMoves=star.LegalMoves();}
    // 玩家分上下显示：本人（本地为座位 0，联机为 starSeat）固定在下方，其余对手在上方。
    // StarExit 在 StarNet.cs（联机时需释放端口）。

    // 设置页版式：顶部徽标缩小，三组选项收进卡一（分段滑条），卡二放规则说明。
    void StarSetup()
    {
        Head("跳棋");
        StarEmblem(116,62);
        // 卡一：对局
        Panel(26,238,488,388,C("FFFBF3"));
        StarHeading("选择人数",260);
        int[] counts={2,3,4,6};
        StarSeg(new[]{"2 人","3 人","4 人","6 人"},48,294,444,70,starCount==2?0:starCount==3?1:starCount==4?2:3,
            i=>{starCount=counts[i];});
        StarHeading("对战方式",380);
        StarSeg(new[]{"人机对战","多人轮流","联机对战"},48,414,444,70,starMode,i=>{starMode=i;});
        StarHeading("难度",500);
        StarLeft("（人机对战生效）",116,502,240,28,18,C("9C7454"));
        StarSeg(new[]{"简单","普通","困难"},48,534,444,70,starLevel,i=>{starLevel=i;},!starHotSeat&&!starNetMode);
        // 卡二：跳跃规则（仅隔子跳 / 可隔空跳）
        Panel(26,642,488,170,C("FFFBF3"));
        StarHeading("跳跃规则",664);
        StarSeg(new[]{"仅隔子跳","可隔空跳"},48,698,444,70,starAir?1:0,i=>{starAir=i==1;});
        StarLeft(starAir?"越过空位也能以棋子为轴心对称跳，落点须为空孔。":"只能越过紧邻棋子，落点须为空孔。",50,778,444,28,17,C("9C7454"));
        MainButton("开始对局",846,StartStar,true);
    }
    // 卡片内小标题：橙色短竖条 + 23 号粗体，左对齐。
    void StarHeading(string s,float top)
    {
        Panel(48,top+5,5,22,accent,false);
        StarLeft(s,63,top,320,32,23);
    }
    // Label 的 x,y 是文本框左上角，这里只把对齐改成左对齐。
    Text StarLeft(string s,float x,float y,float w,float h,int size,Color? color=null)
    {
        var t=Label(s,x,y,w,h,size,color);
        t.alignment=TextAnchor.MiddleLeft;
        return t;
    }
    // 分段滑条：浅米轨道 + 橙色高亮块（右侧白爪印）；enabled=false 时整组置灰。
    void StarSeg(string[] labels,float x,float y,float w,float h,int sel,Action<int> pick,bool enabled=true,Func<int,bool> off=null)
    {
        Panel(x,y,w,h,enabled?C("F3DEC4"):C("EFE2D0"),false);
        int n=labels.Length;
        const float pad=5,gap=5;
        float segW=(w-pad*2-gap*(n-1))/n,segH=h-pad*2;
        for(int i=0;i<n;i++){
            float sx=x+pad+i*(segW+gap),sy=y+pad;
            bool on=i==sel,live=enabled&&(off==null||!off(i));
            if(on)Panel(sx,sy,segW,segH,live?accent:C("DCC3A6"),false);
            Image hover=null;
            if(live&&!on){hover=Panel(sx,sy,segW,segH,C("FFF9F0"),false);hover.gameObject.SetActive(false);}
            bool paw=on&&live&&segW>=100;
            if(paw)PawMark(sx+segW-25,sy+segH/2-11,22,Color.white);
            Label(labels[i],sx+(paw?-9:0)+4,sy,segW-8,segH,26,
                on?(live?C("FFF7EA"):C("FFF9F0")):(live?C("7B5638"):C("B69B82")));
            if(!live)continue;
            int idx=i;   // for 循环变量闭包共享，必须拷贝一份给回调
            var hit=Box(sx,sy,segW,segH,Color.clear);
            hit.raycastTarget=true;
            Clickable(hit,()=>{pick(idx);});
            if(hover!=null)HoverEvents(hit,hover);
        }
    }
    void StartStar()
    {
        if(starNetMode){StarLobby();return;}
        starOnline=false;starSeat=0;
        star=new StarMatch();
        star.Reset(starCount);
        star.airJump=starAir;
        starReason="全部棋子抵达对岸";
        starSel=-1;picker=false;StarRefresh();
        starNextAI=Time.realtimeSinceStartup+.6f;
        Go(9);
    }
    void StarBoardView()
    {
        Head("跳棋");
        // 先画棋盘再画玩家条：棋盘卡片自带外描边和投影（向外各扩 2/5px），
        // 若后画会压住下条顶部描边，看起来像被挡住。
        StarGrid();
        StarCards();
        status=Label("",12,814,516,36,24,dark);
        if(star.winner!=0)status.text="";
        else if(starOnline){
            int off=StarOfflineSeat;
            if(off>=0){
                int left=Math.Max(0,60-(int)(Time.realtimeSinceStartup-starOffline[off]));
                status.text=(off==starSeat?"连接中断，等待重连 ":"等待"+StarName(off)+"重连 ")+left;
            }
            else if((star.gone&(1<<starSeat))!=0)status.text="你已离场，观战中";
            else if(StarWaitingRestart)status.text=StarRestartWaitText();
            else if(star.Turn!=starSeat)status.text="等待"+StarName(star.Turn)+"落子…";
            else status.text=starSel<0?"你的回合，点选棋子":"再点亮点即落子";
        }
        else if(!starHotSeat&&star.Turn!=0)status.text="电脑思考中…";
        else if(starHotSeat)status.text=starSel<0?StarName(star.Turn)+" 的回合，请点选棋子":"再点亮点即落子";
        else status.text=starSel<0?"点选棋子，再点亮点落子":"再点亮点即落子";
        // 跳棋所有模式均不提供悔棋（按钮已移除）。
        // 已请求/已同意重开：重开按钮置灰为「等待确认」，避免重复点击无反馈；已离场则不可重开。
        if(starOnline&&(star.gone&(1<<starSeat))!=0)StarDimBtn("已离场",117,862,134,60);
        else if(starOnline&&StarWaitingRestart)StarDimBtn("等待确认",117,862,134,60);
        else Btn("重开",117,862,134,60,()=>Ask("确定重新开始？",StarRestart));
        Btn("退出",289,862,134,60,()=>Ask(starOnline?"确定退出本局？退出将判负":"确定退出本局？",StarQuit));
        if(picker)Picker();
        if(star.winner!=0)StarResult();
    }
    // 等待重开确认的提示：2 人沿用「对方」，多人带投票进度 (已同意/在座人数)。
    string StarRestartWaitText()
    {
        string head=starRequest==starSeat+1?"已请求重开":"已同意重开";
        if(star.players==2)return head+"，等待对方确认…";
        int got=0,total=0;
        for(int s=0;s<star.players;s++){
            if((star.gone&(1<<s))!=0)continue;
            total++;
            if((starVotes&(1<<s))!=0)got++;
        }
        return head+"，等待其他玩家确认 ("+got+"/"+total+")…";
    }
    // 置灰按钮（等待确认 / 已离场 / 结算按钮）：与 Btn 同尺寸，不可点。
    void StarDimBtn(string s,float x,float y,float w,float h)
    {
        Panel(x,y,w,h,C("EFE2D0"));
        Label(s,x+7,y,w-14,h,Math.Min(28,(int)(h*.4)),C("B69B82"));
    }
    // 玩家分上下：本人（本地座位 0 / 联机 starSeat）固定下方；其余玩家在上方：
    // 2 人用完整玩家条，3 人及以上用一条色子计数条。
    void StarCards()
    {
        mine.bubble=null;other.bubble=null;mine.name=null;other.name=null;
        mine.seat=starSeat;
        if(starOnline){
            if(star.players==2){
                other.seat=1-starSeat;
                StarStrip(1-starSeat,74);StarStrip(starSeat,746);
            }else{
                var seats=new List<int>();
                for(int s=0;s<star.players;s++)if(s!=starSeat)seats.Add(s);
                if(!seats.Contains(other.seat))other.seat=seats[0];
                StarTopBar(seats.ToArray(),74);StarStrip(starSeat,746);
            }
            return;
        }
        int top=starStickerSeat;
        if(top<=0)top=(star.winner==0&&star.Turn>=1)?star.Turn:(star.players>1?1:-1);
        other.seat=top;
        if(star.players==2){
            StarStrip(1-starSeat,74);StarStrip(starSeat,746);
        }else{
            var seats=new List<int>();
            for(int s=1;s<star.players;s++)seats.Add(s);
            StarTopBar(seats.ToArray(),74);StarStrip(0,746);
        }
    }
    // 完整玩家条：72px 猫头像 + 25 号名字 + 36px 色子 + 分隔线 + 23 号剩余数（对齐五子棋 PlayerStrip）。
    void StarStrip(int seat,float y)
    {
        bool active=star.winner!=0?star.winner==seat+1:star.Turn==seat;
        Color ink=active?Color.white:dark;
        bool sticker=star.winner==0&&(starHotSeat||seat==starSeat);
        Panel(55,y,461,64,active?accent:paper);
        var mask=Box(18,y-4,72,72,Color.white,white);
        mask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
        var avatar=seat==starSeat?Art(stickers,19,685,101,101,18,y-4,72):Art(stickers,41,88,99,99,18,y-4,72);
        avatar.transform.SetParent(mask.transform,true);
        Text nm=Label(StarName(seat),96,y,142,64,25,ink);
        float rx=sticker?265:332;
        Box(rx,y+14,36,36,Color.white,PegTex(seat));
        Box(rx+48,y+12,1.5f,40,active?C("FFD9B8"):C("DEBB99"));
        Label("剩 "+star.Remaining(seat),rx+54,y,sticker?128:126,64,23,ink);
        Reaction r=ReactionOf(seat);
        if(r!=null){
            var panel=Panel(93,y+1,161,62,paper,false);
            r.bubble=panel.gameObject.AddComponent<CanvasGroup>();
            r.iconW=53;
            r.icon=Box(100,y+6,53,51,Color.white,Cutout(0));
            r.caption=Label("",160,y,87,64,22);
            r.icon.transform.SetParent(panel.transform,true);
            r.caption.transform.SetParent(panel.transform,true);
            r.name=nm;
            Animate(r);
        }
        if(sticker){
            // 表情按钮收进纸条右端：圆形米色底 + 圆形遮罩裁掉徽章贴图的直角底片，不再压住纸条圆角
            float bs=52,bx=454,by=y+6;
            float aw=bs-3.8f,ah=aw*112f/91f;   // 徽章直径约占裁剪图宽度 82/91，留出 4px 米色圆环
            float ax=bx+bs*.5f-43f/91f*aw,ay=by+bs*.5f-65.5f/112f*ah;
            Box(bx,by,bs,bs,C("FDF3E4"),Circle());
            var clip=Box(bx,by,bs,bs,Color.white,white);
            clip.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            var icon=Art(stickers,399,673,91,112,ax,ay,aw);
            icon.transform.SetParent(clip.transform,true);
            Tap(Box(bx-4,by-4,bs+8,bs+8,Color.clear),()=>{
                starStickerSeat=starHotSeat?star.Turn:starSeat;
                picker=true;
            });
        }
    }
    // 3 人以上顶部：一条纸卡均分色子格（seats 为座位列表，按显示顺序），当前行动格橙底白字；
    // 热座时右端带共用表情按钮。
    void StarTopBar(int[] seats,float y)
    {
        int count=seats.Length;
        bool shared=star.winner==0&&starHotSeat;
        Panel(18,y,504,64,paper);
        float area=shared?450:504,segW=area/count;
        Text activeLabel=null,anyLabel=null;
        for(int i=0;i<count;i++){
            int seat=seats[i];
            bool gone=(star.gone&(1<<seat))!=0;
            float cx=18+i*segW+segW*0.5f;
            bool on=!gone&&(star.winner!=0?star.winner==seat+1:star.Turn==seat);
            if(on)Panel(18+i*segW+3,y+5,segW-6,54,accent,false);
            if(i>0)Box(18+i*segW-.75f,y+14,1.5f,36,C("E2C39B"));
            Text lbl;
            if(gone){
                Box(cx-39,y+21,22,22,C("D9C6B0"),PegTex(seat));
                lbl=Label("离场",cx-18,y,58,64,19,C("B69B82"));
                anyLabel=lbl;
            }else if(on){
                Box(cx-40,y+20,24,24,C("FFF7EA"),Circle());
                Box(cx-38,y+22,20,20,Color.white,PegTex(seat));
                lbl=Label("剩 "+star.Remaining(seat),cx-18,y,56,64,19,Color.white);
                activeLabel=lbl;
            }else{
                Box(cx-39,y+21,22,22,Color.white,PegTex(seat));
                lbl=Label("剩 "+star.Remaining(seat),cx-18,y,58,64,19,dark);
                anyLabel=lbl;
            }
            lbl.fontStyle=FontStyle.Bold;   // Label 只在 size>=21 自动加粗，计数条 19 号需手动加粗
        }
        if(shared)Tap(Art(stickers,399,673,91,112,466,y+1,50),()=>{
            starStickerSeat=star.winner!=0?seats[0]:(star.Turn>=1?star.Turn:seats[0]);
            picker=true;
        });
        if(Array.IndexOf(seats,other.seat)>=0){
            var panel=Panel(160,y+4,220,56,paper,false);
            other.bubble=panel.gameObject.AddComponent<CanvasGroup>();
            other.iconW=40;
            other.icon=Box(168,y+10,40,40,Color.white,Cutout(0));
            other.caption=Label("",214,y+2,160,60,21);
            other.icon.transform.SetParent(panel.transform,true);
            other.caption.transform.SetParent(panel.transform,true);
            other.name=activeLabel!=null?activeLabel:anyLabel;
            Animate(other);
        }
    }
    Reaction ReactionOf(int seat)=>mine.seat==seat?mine:other.seat==seat?other:null;
    Texture2D PegTex(int s)
    {
        if(pegTex==null)pegTex=new Texture2D[6];
        if(pegTex[s]==null){
            Color baseC=C(starHex[s]);
            pegTex[s]=Paint(64,64,(x,y)=>{
                float dx=(x-31.5f)/30f,dy=(y-31.5f)/30f,r=Mathf.Sqrt(dx*dx+dy*dy);
                float gloss=Mathf.Exp(-10*((dx+.28f)*(dx+.28f)+(dy-.34f)*(dy-.34f)));
                float rim=Mathf.Clamp01((r-.76f)/.24f);
                var col=baseC*(.84f+.2f*(1-Mathf.Clamp01(r)))+Color.white*(gloss*.42f);
                col=Color.Lerp(col,Color.Lerp(baseC,dark,.55f),rim*.6f);
                float arc=Mathf.Clamp01(1f-Mathf.Abs(r-.88f)*14f)*Mathf.Clamp01((-dy-.3f)*4f);
                col=Color.Lerp(col,Color.white,arc*.22f);
                col.a=Mathf.Clamp01((1-r)*18);
                return col;
            });
        }
        return pegTex[s];
    }
    // ---- v3 立体棋盘程序化贴图：桌面投影 + 木框/凹槽/营地底色 + 凹陷棋窝 + 棋子接触阴影 ----
    static float StarRoundDist(float px,float py,float cx,float cy,float hw,float hh,float r)
    {
        float dx=Mathf.Abs(px-cx)-(hw-r),dy=Mathf.Abs(py-cy)-(hh-r);
        float ax=Mathf.Max(dx,0f),ay=Mathf.Max(dy,0f);
        return Mathf.Sqrt(ax*ax+ay*ay)+Mathf.Min(Mathf.Max(dx,dy),0f)-r;
    }
    static float StarSegDist(float px,float py,float ax,float ay,float bx,float by)
    {
        float vx=bx-ax,vy=by-ay,wx=px-ax,wy=py-ay;
        float t=Mathf.Clamp01((wx*vx+wy*vy)/(vx*vx+vy*vy));
        float dx=wx-vx*t,dy=wy-vy*t;
        return Mathf.Sqrt(dx*dx+dy*dy);
    }
    static bool StarInTri(float px,float py,float ax,float ay,float bx,float by,float cx,float cy)
    {
        float d1=(bx-ax)*(py-ay)-(by-ay)*(px-ax);
        float d2=(cx-bx)*(py-by)-(cy-by)*(px-bx);
        float d3=(ax-cx)*(py-cy)-(ay-cy)*(px-cx);
        return !((d1<0||d2<0||d3<0)&&(d1>0||d2>0||d3>0));
    }
    static float StarTriAlpha(float px,float py,float ax,float ay,float bx,float by,float cx,float cy)
    {
        float d=StarInTri(px,py,ax,ay,bx,by,cx,cy)?0f:Mathf.Min(
            Mathf.Min(StarSegDist(px,py,ax,ay,bx,by),StarSegDist(px,py,bx,by,cx,cy)),
            StarSegDist(px,py,cx,cy,ax,ay));
        return Mathf.Clamp01(1f-d/4f)*.17f;
    }
    Texture2D StarBoardTex()
    {
        if(starBoardTex!=null)return starBoardTex;
        Color rimTop=C("FBE1B8"),rimBot=C("DFA96C"),lip=C("FFF9EE"),
            trayTop=C("F6DDB9"),trayBot=C("FFFBF2"),sh=C("7A3F15"),
            trayLine=C("B27B45"),orange=C("F47D28"),teal=C("4F8A9B");
        starBoardTex=Paint(262,286,(u,v)=>{
            float px=9f+2f*u;      // 贴图 262×286 放大到 524×572，像素 (u,v) 映射回屏幕坐标
            float py=719f-2f*v;
            float d=StarRoundDist(px,py,270,434,262,286,24);
            if(d>1f)return new Color(0,0,0,0);
            var col=Color.Lerp(rimTop,rimBot,Mathf.Clamp01((py-148f)/572f));
            float td=StarRoundDist(px,py,270,434,250,274,18);
            if(td<1.5f){
                if(td>0f)col=new Color(lip.r,lip.g,lip.b,.85f);
                else{
                    col=Color.Lerp(trayTop,trayBot,Mathf.Clamp01((py-160f)/548f));
                    float topSh=Mathf.Clamp01(1f-(py-160f)/28f);
                    col=Color.Lerp(col,sh,topSh*topSh*.34f);
                    col=Color.Lerp(col,Color.white,Mathf.Clamp01((py-698f)/10f)*.55f);
                    col=Color.Lerp(col,orange,StarTriAlpha(px,py,216,574,324,574,270,664));
                    col=Color.Lerp(col,teal,StarTriAlpha(px,py,216,274,270,184,324,274));
                }
                if(Mathf.Abs(td)<1.4f)col=Color.Lerp(col,trayLine,.55f);
            }
            if(py>151f&&py<154f&&d<-3f)col=Color.Lerp(col,Color.white,.62f);
            if(Mathf.Abs(d)<2.4f)col=Color.Lerp(col,dark,.9f);
            return new Color(col.r,col.g,col.b,Mathf.Clamp01(1f-d));
        });
        return starBoardTex;
    }
    static Color StarHolePixel(int x,int y,bool ring,Color ringCol)
    {
        float scale=32f/18f;   // 贴图 32px 对应绘制尺寸 18px
        float dx=(x-15.5f)/scale,dy=(y-15.5f)/scale;
        float r=Mathf.Sqrt(dx*dx+dy*dy);
        var col=C("B98A58");float a=0f;
        if(r<=6.2f){
            float hx=dx-.3f,hy=dy+.3f;   // 亮心偏右下（Paint 的 y 向上，故 hy=dy+.3）
            float t=Mathf.Clamp01(1f-Mathf.Sqrt(hx*hx+hy*hy)*.55f);
            col=Color.Lerp(C("B98A58"),C("FDF0D8"),t);
            float arc=Mathf.Clamp01(1f-Mathf.Abs(r-5.2f)/1.1f)*Mathf.Clamp01((-dy-.25f)*3f);
            col=Color.Lerp(col,Color.white,arc*.9f);
            a=Mathf.Clamp01((6.2f-r)*3f);
        }else if(r<=6.9f){
            col=C("C89A66");a=.22f*Mathf.Clamp01((6.9f-r)/.8f);
        }
        if(ring){
            float ra=.6f*Mathf.Clamp01(1f-Mathf.Abs(r-7.1f)/.55f);
            if(ra>a){col=ringCol;a=ra;}
        }
        return new Color(col.r,col.g,col.b,a);
    }
    Texture2D StarHoleTex(int seat)
    {
        if(seat<0)return starHoleTex??(starHoleTex=Paint(32,32,(x,y)=>StarHolePixel(x,y,false,Color.white)));
        if(starCampHoleTex==null)starCampHoleTex=new Texture2D[6];
        return starCampHoleTex[seat]??(starCampHoleTex[seat]=Paint(32,32,(x,y)=>StarHolePixel(x,y,true,C(starHex[seat]))));
    }
    Texture2D StarShadowTex()
    {
        return starShadowTex??(starShadowTex=Paint(96,96,(u,v)=>{
            float dx=Mathf.Max(Mathf.Abs(u-47.5f)-38f,0f),dy=Mathf.Max(Mathf.Abs(v-47.5f)-38f,0f);
            float a=Mathf.Clamp01(1f-Mathf.Sqrt(dx*dx+dy*dy)/9f);
            return new Color(1,1,1,a*a);
        }));
    }
    Texture2D StarPegShadow()
    {
        return starPegShadow??(starPegShadow=Paint(64,64,(u,v)=>{
            float dx=(u-31.5f)/28f,dy=(v-31.5f)/11f,r=Mathf.Sqrt(dx*dx+dy*dy);
            float a=Mathf.Clamp01(1f-r);
            return new Color(1,1,1,a*a);
        }));
    }
    void StarGrid()
    {
        // 柔化投影 → 6px 深棕侧壁 → 暖木色圆角顶框 + 内凹盘面 + 营地柔化底色（烘成一张底图）
        Box(2,152,536,584,new Color(.227f,.106f,.043f,.12f),StarShadowTex());
        Panel(6,152,528,576,dark,false);
        Panel(8,154,524,572,C("A8632C"),false);
        Box(8,148,524,572,Color.white,StarBoardTex());
        if(ringTexture==null)ringTexture=Paint(96,96,(u,v)=>{
            float radius=new Vector2(u-47.5f,v-47.5f).magnitude;
            return new Color(1,1,1,Mathf.Clamp01(4-Mathf.Abs(radius-43)));
        });
        int[] campSeat=new int[6];
        for(int s=0;s<star.players;s++)campSeat[star.SeatCamp(s)]=s;
        for(int h=0;h<StarMatch.Holes;h++){
            int camp=StarMatch.CampOf(h);
            int seat=camp>=0?campSeat[camp]:-1;
            Box(StarX(h)-9,StarY(h)-9,18,18,Color.white,StarHoleTex(seat));
        }
        if(star.lastFrom>=0&&starSel<0){
            foreach(int h in new[]{star.lastFrom,star.lastTo})
                Box(StarX(h)-19,StarY(h)-19,38,38,C("C9A27A"),ringTexture);
            // 连跳的中转落点：小圆点标出（跳板与飞越空孔不标）
            foreach(int h in star.lastVia)
                Box(StarX(h)-7,StarY(h)-7,14,14,C("C9A27A"),Circle());
        }
        if(starSel>=0){
            foreach(int code in starMoves){
                if(code/128!=starSel)continue;
                int to=code%128;
                Box(StarX(to)-11,StarY(to)-11,22,22,accent,ringTexture);
                Box(StarX(to)-7,StarY(to)-7,14,14,accent,Circle());
            }
        }
        for(int h=0;h<StarMatch.Holes;h++){
            int s=star.board[h];
            if(s<0)continue;
            float x=StarX(h),y=StarY(h);
            Box(x-13,y+1.5f,26,10,new Color(.227f,.106f,.043f,.4f),StarPegShadow());
            Box(x-15,y-12.4f,30,30,Color.Lerp(C(starHex[s]),dark,.55f),Circle());
            Box(x-15,y-15,30,30,Color.white,PegTex(s));
        }
        if(starSel>=0&&star.winner==0)Box(StarX(starSel)-20,StarY(starSel)-20,40,40,accent,ringTexture);
        if(star.winner!=0)return;
        var pad=Box(10,140,520,580,Color.clear);
        pad.raycastTarget=true;
        var trigger=pad.gameObject.AddComponent<EventTrigger>();
        var entry=new EventTrigger.Entry{eventID=EventTriggerType.PointerDown};
        entry.callback.AddListener(data=>{
            if(dirty||settingsOverlay||question!=""||picker||star.winner!=0)return;
            if(starOnline){
                // 联机：只有轮到自己、连接正常、没有玩家掉线且没有待确认着法时才接受点击。
                if(!StarLinked||StarOfflineSeat>=0||star.Turn!=starSeat||starPending!=-2)return;
            }else if(!starHotSeat&&star.Turn!=0)return;
            var pointer=(PointerEventData)data;
            if(pointer.button!=PointerEventData.InputButton.Left)return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root,pointer.position,null,out var pos);
            float lx=pos.x+270,ly=495-pos.y;
            int hit=-1;
            float best=25*25;
            for(int h=0;h<StarMatch.Holes;h++){
                float dx=lx-StarX(h),dy=ly-StarY(h),d=dx*dx+dy*dy;
                if(d<best){best=d;hit=h;}
            }
            if(hit>=0)StarTap(hit);
        });
        trigger.triggers.Add(entry);
    }
    void StarTap(int h)
    {
        if(starSel>=0){
            int code=starSel*128+h;
            if(starMoves.Contains(code)){StarPlay(code);return;}
        }
        if(star.board[h]>=0){
            // 点到任意棋子（己方或对手）都清掉上一位玩家的落子标记，避免两组圆圈叠在一起看不清。
            star.lastFrom=star.lastTo=-1;
            star.lastVia.Clear();
            starSel=star.board[h]==star.Turn?(starSel==h?-1:h):-1;
        }else{
            starSel=-1;
        }
        dirty=true;
    }
    void StarPlay(int code)
    {
        if(starOnline){StarSendMove(code);return;}
        if(!star.Play(code))return;
        notice="";starSel=-1;StarRefresh();
        Click();MoveHaptic();
        starNextAI=Time.realtimeSinceStartup+.55f;
        dirty=true;
    }
    void StarResult()
    {
        var shade=Box(-width,-1500,width*3,4000,new Color(.14f,.07f,.03f,.48f));
        shade.raycastTarget=true;
        Panel(50,300,440,330,paper).raycastTarget=true;
        int w=star.winner-1;
        string title=starOnline
            ?(w==starSeat?"胜利！":star.players==2?"惜败":StarName(w)+" 获胜")
            :starHotSeat?StarName(w)+" 获胜":w==0?"胜利！":"惜败";
        Label(title,70,326,400,70,40);
        Label(starReason,70,404,400,40,23,C("B8681F"));
        int played=0;foreach(int m in star.moves)if(m>=0)played++;   // 不计离场补的 -1 停着
        Label("共 "+played+" 手",70,448,400,40,23);
        if(starOnline){
            if((star.gone&(1<<starSeat))!=0)StarDimBtn("已离场",80,520,180,72);
            else if(!StarLinked)StarDimBtn("连接已断开",80,520,180,72);
            else if(StarWaitingRestart)StarDimBtn(star.players==2?"等待对方确认":"等待确认",80,520,180,72);
            else if(star.ActiveCount<=1)StarDimBtn("对手已离开",80,520,180,72);
            else Btn("再来一局",80,520,180,72,StarRestart,true);
        }else Btn("再来一局",80,520,180,72,StartStar,true);
        Btn("返回设置",285,520,180,72,StarExit);
    }
    void StarTick()
    {
        if(star.winner!=0)return;
        float now=Time.realtimeSinceStartup;
        if(starOnline){
            int off=StarOfflineSeat;
            if(status!=null&&off>=0){
                int left=Math.Max(0,60-(int)(now-starOffline[off]));
                status.text=(off==starSeat?"连接中断，等待重连 ":"等待"+StarName(off)+"重连 ")+left;
            }
            if(!StarLinked||off>=0)return;
            if(question!=""||settingsOverlay||picker){starNextAI=now+.35f;return;}
            if(star.Turn!=starSeat||starPending!=-2)return;
            // 轮到自己但无子可走：自动停一手（房主本地执行并广播，客发着法帧）。
            if(starMoves.Count==0&&now>=starNextAI)StarSendMove(-1);
            return;
        }
        bool aiTurn=!starHotSeat&&star.Turn!=0;
        if(question!=""||settingsOverlay||picker){starNextAI=Time.realtimeSinceStartup+.35f;return;}
        if(aiTurn){
            if(Time.realtimeSinceStartup<starNextAI)return;
            int seat=star.Turn;
            int code=star.Think(starLevel,rng);
            if(code<0)star.Pass();else star.Play(code);
            notice="";starSel=-1;StarRefresh();Click();
            if(star.winner==0&&Time.realtimeSinceStartup-other.sent>6&&rng.Next(5)==0){
                starStickerSeat=seat;
                ShowSticker(other,rng.Next(tiles.Length));
            }
            starNextAI=Time.realtimeSinceStartup+.55f;
            dirty=true;
            return;
        }
        if(starMoves.Count==0&&Time.realtimeSinceStartup>=starNextAI){
            if(star.Pass()){
                starSel=-1;StarRefresh();
                notice="无子可走，停一手";
                starNextAI=Time.realtimeSinceStartup+.55f;
                dirty=true;
            }
        }
    }
}
