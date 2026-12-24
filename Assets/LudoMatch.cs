using System;
using System.Collections.Generic;

// 飞行棋（中国飞行棋）规则引擎：纯 C#，不依赖 UnityEngine，可在 Tests/LudoSmoke.cs 独立运行。
// 每架飞机的 pos：-1 停机坪；0..51 跑道进度（相对己方起点）；52..57 终点跑道；58 终点。
// 跑道 52 格，颜色 = 绝对格号 % 4，座位 s 的起点 = 绝对格 s*13，因此己方同色格恰为进度 % 4 == 0。
[Serializable]
public class LudoMatch
{
    public const int Track=52,HomeStart=52,HomeLen=6,Goal=58,Planes=4,MaxPlayers=4;
    public int players=4;
    public int[] pos=new int[MaxPlayers*Planes];
    public int turn;        // 当前玩家 0..players-1
    public int dice;        // 0 未掷；1..6 已掷待走
    public int winner;      // 0 未结束；1..players
    public int sixes;       // 本轮连续掷出 6 的次数
    public int lastMoved=-1;// 本轮最后一次移动的飞机（player*4+plane）
    public bool ruleBounceFinish=true;  // 终点规则：true=超出终点按点数折返反弹（默认）；false=必须精确点数到达，超出不可选
    public bool ruleSameColor=true;     // 落到己方同色格前进 4 格
    public bool ruleShortcut=true;      // 虚线航线：进度 10 → 22
    public bool ruleCaptureExtra=true;  // 撞子后再掷一次
    public bool ruleStack=true;         // 同色可叠放（否则不可落到己方棋子所在格）
    public bool ruleThreeSixes=true;    // 连续三个 6：最后一次移动的飞机回坪并换人
    public const int TakeoffSix=0,TakeoffEven=1;
    public int takeoffMode=TakeoffSix;  // 起飞点数：TakeoffSix=掷 6 起飞；TakeoffEven=掷 2 / 4 / 6 起飞

    public LudoMatch(){Reset(4);}
    public void Reset(int count)
    {
        players=Math.Max(2,Math.Min(MaxPlayers,count));
        pos=new int[MaxPlayers*Planes];
        for(int i=0;i<pos.Length;i++)pos[i]=-1;
        turn=0;dice=0;winner=0;sixes=0;lastMoved=-1;
    }
    public int Absolute(int seat,int progress)=>(seat*13+progress)%Track;

    bool CanTakeoff(int d)=>takeoffMode==TakeoffEven?d==2||d==4||d==6:d==6;
    static int Step(int p,int d){
        int t=p+d;
        return t>Goal?Goal-(t-Goal):t;
    }
    // 一次移动的最终落点：起飞落到起点格；已出坪则走 d 步（含反弹），再结算同色跳与虚线航线。
    public int Landing(int seat,int idx,int d)
    {
        int p=pos[idx];
        if(p<0)return 0;              // 起飞直接落起点格，不触发同色跳与航线
        int land=Step(p,d);
        if(ruleSameColor&&land<Track&&land%4==0&&land+4<=51)land+=4;
        if(ruleShortcut&&land==10)land=22;
        return land;
    }
    public List<int> Options()
    {
        var list=new List<int>();
        if(winner!=0||dice<=0)return list;
        int seat=turn;
        for(int k=0;k<Planes;k++){
            int idx=seat*Planes+k,p=pos[idx];
            if(p==Goal)continue;
            if(p<0&&!CanTakeoff(dice))continue;
            if(p>=0&&!ruleBounceFinish&&p+dice>Goal)continue;
            int land=Landing(seat,idx,dice);
            if(!ruleStack&&land<Track){
                bool own=false;
                for(int j=0;j<Planes;j++){
                    int oi=seat*Planes+j;
                    if(oi!=idx&&pos[oi]==land)own=true;
                }
                if(own)continue;
            }
            list.Add(idx);
        }
        return list;
    }
    // 掷骰：由外部（随机数或测试）给出点数，便于联机与回放。
    public bool Roll(int value)
    {
        if(winner!=0||dice!=0||value<1||value>6)return false;
        dice=value;
        if(value==6)sixes++;else sixes=0;
        if(ruleThreeSixes&&sixes>=3){
            if(lastMoved>=0&&pos[lastMoved]>=0&&pos[lastMoved]<Goal)pos[lastMoved]=-1;
            NextTurn();
            return true;
        }
        if(Options().Count==0)NextTurn();
        return true;
    }
    public int RollDice(Random rng)
    {
        int v=rng.Next(1,7);
        Roll(v);
        return v;
    }
    public bool Move(int idx)
    {
        if(winner!=0||dice<=0)return false;
        if(idx<0||idx>=players*Planes)return false;
        if(!Options().Contains(idx))return false;
        int seat=turn;
        int land=Landing(seat,idx,dice);
        pos[idx]=land;
        bool captured=false;
        if(land<Track){
            int abs=Absolute(seat,land);
            for(int o=0;o<players;o++){
                if(o==seat)continue;
                int rel=(abs-o*13+52)%52;
                for(int j=0;j<Planes;j++){
                    int oi=o*Planes+j;
                    if(pos[oi]==rel){pos[oi]=-1;captured=true;}
                }
            }
        }
        lastMoved=idx;
        bool finished=land==Goal;
        if(finished){
            bool all=true;
            for(int j=0;j<Planes;j++)if(pos[seat*Planes+j]!=Goal){all=false;break;}
            if(all){winner=seat+1;dice=0;return true;}
        }
        bool extra=dice==6||(captured&&ruleCaptureExtra)||finished;
        if(extra)dice=0;else NextTurn();
        return true;
    }
    void NextTurn(){dice=0;sixes=0;turn=(turn+1)%players;}
}
