using System;
using UnityEngine;
using UnityEngine.UI;

// 飞行棋界面：设置页（page 10）。规则在 LudoMatch.cs；对局页下一版接入。
public partial class InkGame
{
    static readonly string[] ludoHex={"F47D28","4F8A9B","BD492F","8B6B4A"};   // 橙 青 红 棕（座位 0..3）
    LudoMatch ludo=new LudoMatch();
    int ludoCount=2,ludoLevel=1;
    bool ludoHotSeat,ludoBounceFinish=true;   // true=超出反弹；false=精确点数
    int ludoTakeoff=LudoMatch.TakeoffSix;   // 0=掷 6 起飞；1=掷 2 / 4 / 6 起飞
    Texture2D ludoEmblem;

    // 飞行棋专属徽标（Resources/LudoEmblem.png，980×676）：双猫沿用五子棋徽标，棋盘换四色飞行棋盘。
    // 坐标/尺寸与原 Emblem(y,d) 公式相同：x=270-d*1.55, y=y-d*.48, w=d*3.1, h=w*338/490。
    void LudoEmblem(float y,float d)
    {
        if(ludoEmblem==null)ludoEmblem=Resources.Load<Texture2D>("LudoEmblem");
        if(ludoEmblem==null){Emblem(y,d);return;}   // 贴图缺失时退回原徽标，避免出现白块
        Box(270-d*1.55f,y-d*.48f,d*3.1f,d*3.1f*338f/490f,Color.white,ludoEmblem);
    }

    // 设置页版式（V2）：徽标 d=60、卡一 228 起（分段条高 64）、卡二两行规则（起飞条件 / 终点规则），主按钮仍在 846。
    void LudoSetup()
    {
        Head("飞行棋");
        LudoEmblem(116,60);
        // 卡一：对局
        Panel(26,228,488,336,C("FFFBF3"));
        StarHeading("选择人数",246);
        LudoLegend();
        int[] counts={2,3,4};
        StarSeg(new[]{"2 人","3 人","4 人"},48,276,444,64,ludoCount-2,i=>{ludoCount=counts[i];});
        StarHeading("对战方式",350);
        StarSeg(new[]{"人机对战","多人轮流"},48,380,444,64,ludoHotSeat?1:0,i=>{ludoHotSeat=i==1;});
        StarHeading("难度",454);
        StarLeft("（人机对战生效）",116,456,240,28,18,C("9C7454"));
        StarSeg(new[]{"简单","普通","困难"},48,484,444,64,ludoLevel,i=>{ludoLevel=i;},!ludoHotSeat);
        // 卡二：规则（起飞条件 + 终点规则）
        Panel(26,578,488,252,C("FFFBF3"));
        StarHeading("起飞条件",594);
        StarSeg(new[]{"掷 6 起飞","2 / 4 / 6 起飞"},48,624,444,64,ludoTakeoff,i=>{ludoTakeoff=i;});
        StarHeading("终点规则",698);
        StarSeg(new[]{"超出反弹","精确点数"},48,728,444,64,ludoBounceFinish?0:1,i=>{ludoBounceFinish=i==0;});
        StarLeft("其余常开：同色格跳 4 格 · 航线 10→22 · 撞子回坪再掷",50,800,444,24,15,C("9C7454"));
        MainButton("开始对局",846,StartLudo,true);
    }
    // 选择人数标题行右侧：座位配色 4 色圆点，按当前人数点亮，未启用的座位只留淡色。
    void LudoLegend()
    {
        var t=Label("座位配色",300,248,104,24,15,C("9C7454"));
        t.alignment=TextAnchor.MiddleRight;
        for(int i=0;i<4;i++){
            float cx=421+i*21,cy=260;
            bool on=i<ludoCount;
            Box(cx-8,cy-8,16,16,on?dark:C("DCC4A6"),Circle());
            Box(cx-6.4f,cy-6.4f,12.8f,12.8f,on?C(ludoHex[i]):Color.Lerp(C(ludoHex[i]),C("FFFBF3"),.7f),Circle());
        }
    }
    // 对局页下一版接入：先把设置写进引擎实例，确认字段映射可用。
    void StartLudo()
    {
        ludo=new LudoMatch();
        ludo.Reset(ludoCount);
        ludo.takeoffMode=ludoTakeoff;
        ludo.ruleBounceFinish=ludoBounceFinish;
        notice="飞行棋对局页下一版开放";
    }
}
