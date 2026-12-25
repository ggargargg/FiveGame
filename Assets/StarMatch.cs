using System;
using System.Collections.Generic;

// 跳棋（中国跳棋）规则与 AI：纯 C#，不依赖 UnityEngine，可在 Tests/StarSmoke.cs 独立运行。
// 坐标：轴向 (q, r)，r 为行（-8 底 .. 8 顶），q 为列偏移；屏幕 x=(q+r/2)，行距 = √3/2。
// 棋盘 = 半径 4 的六边形（61 孔）+ 6 个四阶三角角营（各 10 孔）= 121 孔。
[Serializable]
public class StarMatch
{
    public const int Holes=121;
    public int players=2;                   // 2 / 3 / 4 / 6
    public int winner=0;                    // 0 未结束；座位号+1
    public int gone;                        // 已离场座位位掩码（联机掉线超时/退出）：棋子移除、回合跳过
    public List<int> moves=new List<int>(); // from*128+to；-1 为停一手
    public int lastFrom=-1,lastTo=-1;
    // 上一手跳跃时途中经过的孔，按先后顺序：跳板、连跳的中转落点、以及飞越的空孔。
    // 不再含起终点（起终点用 lastFrom/lastTo 标）；单步走子时为空。
    public List<int> lastVia=new List<int>();
    public int[] board=new int[Holes];      // -1 空；0..5 为座位
    public bool airJump=false;              // true：可隔空跳（隔着空位拿射线上的棋子当跳板对称跳）

    static readonly int[] holeQ=new int[Holes],holeR=new int[Holes];
    static readonly Dictionary<int,int> index=new Dictionary<int,int>(Holes*2);
    static readonly int[][] near=new int[Holes][];
    static readonly int[][] camps=new int[6][];
    static readonly int[] campOf=new int[Holes];
    static readonly int[][] dist=new int[6][];
    // 座位 0 始终分在下角（本人/先手在下方），其余座位按顺时针旋转展开。
    static readonly int[][] seatCamps={
        new[]{3,0},new[]{2,4,0},new[]{3,4,0,1},new[]{3,4,5,0,1,2}
    };
    static readonly int[] DQ={1,-1,0,0,1,-1},DR={0,0,1,-1,-1,1};

    static bool IsHole(int q,int r)
    {
        if(Math.Abs(q)<=4&&Math.Abs(r)<=4&&Math.Abs(q+r)<=4)return true;   // 中央六边形
        if(r>=5&&r<=8)return q>=-4&&q<=4-r;                               // 上角
        if(r>=-8&&r<=-5)return q>=-4-r&&q<=4;                             // 下角
        if(r>=1&&r<=4)return (q>=5-r&&q<=4)||(q>=-4-r&&q<=-5);            // 右上 / 左上
        if(r>=-4&&r<=-1)return (q>=5&&q<=4-r)||(q>=-4&&q<=-5-r);          // 右下 / 左下
        return false;
    }
    static int Camp(int q,int r)
    {
        if(r>=5)return 0;
        if(r<=-5)return 3;
        if(r>=1&&r<=4){if(q>=5-r&&q<=4)return 1;if(q>=-4-r&&q<=-5)return 5;}
        if(r>=-4&&r<=-1){if(q>=5&&q<=4-r)return 2;if(q>=-4&&q<=-5-r)return 4;}
        return -1;
    }
    static int Key(int q,int r)=>(q+16)*64+(r+8);
    static int At(int q,int r){int v;return index.TryGetValue(Key(q,r),out v)?v:-1;}

    static StarMatch()
    {
        int n=0;
        for(int r=-8;r<=8;r++)
            for(int q=-8;q<=8;q++)
                if(IsHole(q,r)){holeQ[n]=q;holeR[n]=r;index[Key(q,r)]=n;n++;}
        var lists=new List<int>[6];
        for(int c=0;c<6;c++)lists[c]=new List<int>();
        for(int h=0;h<Holes;h++){
            campOf[h]=Camp(holeQ[h],holeR[h]);
            if(campOf[h]>=0)lists[campOf[h]].Add(h);
        }
        for(int c=0;c<6;c++)camps[c]=lists[c].ToArray();
        for(int h=0;h<Holes;h++){
            var ns=new List<int>(6);
            for(int d=0;d<6;d++){
                int v=At(holeQ[h]+DQ[d],holeR[h]+DR[d]);
                if(v>=0)ns.Add(v);
            }
            near[h]=ns.ToArray();
        }
        for(int c=0;c<6;c++){
            var dj=new int[Holes];
            var queue=new Queue<int>();
            for(int h=0;h<Holes;h++)dj[h]=-1;
            foreach(int h in camps[c]){dj[h]=0;queue.Enqueue(h);}
            while(queue.Count>0){
                int p=queue.Dequeue();
                foreach(int v in near[p])if(dj[v]<0){dj[v]=dj[p]+1;queue.Enqueue(v);}
            }
            dist[c]=dj;
        }
    }

    public static int HoleQ(int h)=>holeQ[h];
    public static int HoleR(int h)=>holeR[h];
    public static int Hole(int q,int r)=>At(q,r);
    public static int CampOf(int h)=>campOf[h];
    public static int[] CampHoles(int camp)=>camps[camp];

    public StarMatch(){Reset(2);}
    public void Reset(int count)
    {
        players=count==3?3:count==4?4:count==6?6:2;
        winner=0;gone=0;moves.Clear();lastFrom=lastTo=-1;lastVia.Clear();
        board=new int[Holes];
        for(int i=0;i<Holes;i++)board[i]=-1;
        for(int s=0;s<players;s++)foreach(int h in camps[SeatCamp(s)])board[h]=s;
    }
    // 重开一局：沿用当前人数与已离场座位（离场者不再上桌，其棋子清空、回合继续跳过）。
    public void ResetRound()
    {
        int keep=gone;
        Reset(players);
        if(keep!=0){
            gone=keep;
            for(int s=0;s<players;s++)if((keep&(1<<s))!=0)
                for(int h=0;h<Holes;h++)if(board[h]==s)board[h]=-1;
            SkipGone();
        }
    }
    public int ActiveCount
    {
        get{int n=0;for(int s=0;s<players;s++)if((gone&(1<<s))==0)n++;return n;}
    }
    int LastActive()
    {
        for(int s=players-1;s>=0;s--)if((gone&(1<<s))==0)return s;
        return 0;
    }
    // 离场：清掉该座位全部棋子并跳过其回合；只剩一名在座玩家时直接判其获胜。
    public void Eliminate(int seat)
    {
        if(winner!=0||seat<0||seat>=players||(gone&(1<<seat))!=0)return;
        for(int h=0;h<Holes;h++)if(board[h]==seat)board[h]=-1;
        gone|=1<<seat;
        if(lastTo>=0&&board[lastTo]<0){lastFrom=lastTo=-1;lastVia.Clear();}
        SkipGone();
        if(winner==0&&ActiveCount<=1)winner=LastActive()+1;
    }
    // 对局结束后离场（结算页退出/掉线）：只标记离场，不改胜负与手数、保留终局棋盘。
    public void Leave(int seat)
    {
        if(seat<0||seat>=players||(gone&(1<<seat))!=0)return;
        gone|=1<<seat;
    }
    // 轮到已离场座位时补记一手停着（-1），保证 Turn=moves.Count%players 不变式。
    void SkipGone()
    {
        while(winner==0&&(gone&(1<<(moves.Count%players)))!=0){
            moves.Add(-1);lastFrom=lastTo=-1;lastVia.Clear();
        }
    }
    public int SeatCamp(int seat)=>seatCamps[players==2?0:players==3?1:players==4?2:3][seat];
    public int GoalCamp(int seat)=>(SeatCamp(seat)+3)%6;
    public int Turn=>winner!=0?0:moves.Count%players;
    public int Remaining(int seat)
    {
        int n=0;
        foreach(int h in camps[GoalCamp(seat)])if(board[h]!=seat)n++;
        return n;
    }
    public bool Finished(int[] b,int seat)
    {
        foreach(int h in camps[GoalCamp(seat)])if(b[h]!=seat)return false;
        return true;
    }

    List<int> MovesFor(int[] b,int seat)
    {
        var result=new List<int>();
        for(int h=0;h<Holes;h++){
            if(b[h]!=seat)continue;
            foreach(int v in near[h])if(b[v]<0)result.Add(h*128+v);
            var seen=new bool[Holes];
            seen[h]=true;
            Jump(b,h,h,seen,result);
        }
        return result;
    }
    // 跳：方向任意，可连续跳，可随时停在任何空落点；落点必须为空孔。
    // airJump=false（仅隔子跳）：只能越过紧邻的那一枚棋子，落点与起点相距 2 格。
    // airJump=true （可隔空跳）：沿射线遇到的第一枚棋子即可当跳板，起点到跳板之间隔着几个空孔都行，
    //                            落点 = 起点关于跳板的对称点（相距 2k 格），须在盘内且为空孔；
    //                            且落点到跳板之间也必须全是空孔——整段只许隔这一枚棋子。
    // 两种模式都是“中间必须有空可隔、落点必须为空”，跳板不分敌我。
    // 注意：生成连跳时棋盘数组 b 里原孔 from 仍留着这枚棋子，但它已经离开了，必须当作空孔，
    //       否则隔空跳会把它当成射线上的跳板，凭空“跳”出横跨全盘的假着法。
    void Jump(int[] b,int from,int p,bool[] seen,List<int> result)
    {
        for(int d=0;d<6;d++){
            int dq=DQ[d],dr=DR[d],q=holeQ[p]+dq,r=holeR[p]+dr,k=1;
            while(true){
                int pivot=At(q,r);
                if(pivot<0)break;                  // 射线出界
                if(b[pivot]>=0&&pivot!=from){
                    int to=At(holeQ[p]+2*k*dq,holeR[p]+2*k*dr);
                    if(to>=0&&!seen[to]&&b[to]<0&&ClearAfter(b,from,pivot,dq,dr,k)){
                        seen[to]=true;
                        result.Add(from*128+to);
                        Jump(b,from,to,seen,result);
                    }
                    break;                         // 跳板只认射线上遇到的第一枚棋子
                }
                if(!airJump)break;                 // 标准规则：紧邻为空不能起跳
                k++;q+=dq;r+=dr;
            }
        }
    }
    // 跳板到落点之间的 k-1 个孔必须全空：不允许一枚棋子一口气隔着两枚棋子跳过去。
    bool ClearAfter(int[] b,int from,int pivot,int dq,int dr,int k)
    {
        for(int j=1;j<k;j++){
            int mid=At(holeQ[pivot]+j*dq,holeR[pivot]+j*dr);
            if(mid>=0&&b[mid]>=0&&mid!=from)return false;
        }
        return true;
    }
    public List<int> LegalMoves()=>winner!=0?new List<int>():MovesFor(board,Turn);

    public bool Play(int code)
    {
        if(winner!=0||code<0)return false;
        int from=code/128,to=code%128;
        if(from>=Holes||to>=Holes)return false;
        if(!MovesFor(board,Turn).Contains(code))return false;
        ApplyRaw(code);
        return true;
    }
    void ApplyRaw(int code)
    {
        int from=code/128,to=code%128,seat=Turn;
        lastVia.Clear();
        // 起终点不相邻即为跳：趁 board 还是走子前状态，回推这一手途中经过的孔。
        if(!Adjacent(from,to)){
            var used=new bool[Holes];
            used[from]=true;
            FindPath(board,from,from,to,used,lastVia);
        }
        board[to]=seat;board[from]=-1;
        moves.Add(code);lastFrom=from;lastTo=to;
        if(Finished(board,seat))winner=seat+1;
        SkipGone();
    }
    bool Adjacent(int a,int b)
    {
        foreach(int v in near[a])if(v==b)return true;
        return false;
    }
    // 回推跳的路线：b 为走子前棋盘，from 视作空孔（棋子已离开）。
    // 用与 Jump 相同的单跳条件深搜 from→to，只把连跳的中转落点写进 trail（跳板与飞越空孔不记）。
    bool FindPath(int[] b,int from,int cur,int to,bool[] used,List<int> trail)
    {
        for(int d=0;d<6;d++){
            int dq=DQ[d],dr=DR[d],k=1;
            while(true){
                int pivot=At(holeQ[cur]+k*dq,holeR[cur]+k*dr);
                if(pivot<0)break;
                if(b[pivot]>=0&&pivot!=from){
                    int span=k*2;
                    int dest=At(holeQ[cur]+span*dq,holeR[cur]+span*dr);
                    if(dest>=0&&!used[dest]&&b[dest]<0&&ClearAfter(b,from,pivot,dq,dr,k)){
                        if(dest==to)return true;
                        trail.Add(dest);used[dest]=true;     // 只记连跳的中转落点
                        if(FindPath(b,from,dest,to,used,trail))return true;
                        used[dest]=false;
                        trail.RemoveAt(trail.Count-1);
                    }
                    break;
                }
                if(!airJump)break;
                k++;
            }
        }
        return false;
    }
    public bool Pass()
    {
        if(winner!=0||MovesFor(board,Turn).Count>0)return false;
        moves.Add(-1);lastFrom=lastTo=-1;lastVia.Clear();
        SkipGone();
        return true;
    }
    public bool Undo(int count)
    {
        if(count<=0||count>moves.Count)return false;
        int keep=moves.Count-count;
        var old=new List<int>(moves);
        board=new int[Holes];
        for(int i=0;i<Holes;i++)board[i]=-1;
        for(int s=0;s<players;s++)foreach(int h in camps[SeatCamp(s)])board[h]=s;
        winner=0;gone=0;moves.Clear();lastFrom=lastTo=-1;lastVia.Clear();
        for(int i=0;i<keep;i++){
            if(old[i]<0){moves.Add(-1);lastFrom=lastTo=-1;lastVia.Clear();}
            else ApplyRaw(old[i]);
        }
        return true;
    }

    // 人机：等级 0 贪心一手；1 两层极大极小；2 三层极大极小（均带 α-β 剪枝）。
    // 3/4/6 人采用贪心 + 对最强对手的差值评估，避免多人心态问题。
    public int Think(int level,Random rng)
    {
        var ms=MovesFor(board,Turn);
        if(ms.Count==0)return -1;
        if(ms.Count==1)return ms[0];
        int me=Turn,best=ms[0];
        Order(board,ms,me);
        if(players==2){
            int depth=level<=0?1:level==1?2:3;
            int bestVal=int.MinValue+1,alpha=int.MinValue+1,beta=int.MaxValue;
            foreach(int mv in ms){
                int[] nb=Next(board,mv);
                int v=depth<=1?Evaluate(nb,me):Search(nb,1-me,me,depth-1,alpha,beta);
                if(v>bestVal||(v==bestVal&&rng.Next(4)==0)){bestVal=v;best=mv;}
                if(v>alpha)alpha=v;
            }
            return best;
        }
        int top=int.MinValue+1;
        foreach(int mv in ms){
            int v=Evaluate(Next(board,mv),me);
            if(v>top||(v==top&&rng.Next(4)==0)){top=v;best=mv;}
        }
        return best;
    }
    int Search(int[] b,int turn,int me,int depth,int alpha,int beta)
    {
        if(depth<=0)return Evaluate(b,me);
        var ms=MovesFor(b,turn);
        if(ms.Count==0)return Search(b,1-turn,me,depth-1,alpha,beta);
        Order(b,ms,turn);
        if(turn==me){
            int best=int.MinValue+1;
            foreach(int mv in ms){
                int v=Search(Next(b,mv),1-turn,me,depth-1,alpha,beta);
                if(v>best)best=v;
                if(v>alpha)alpha=v;
                if(alpha>=beta)break;
            }
            return best;
        }
        int worst=int.MaxValue;
        foreach(int mv in ms){
            int v=Search(Next(b,mv),1-turn,me,depth-1,alpha,beta);
            if(v<worst)worst=v;
            if(v<beta)beta=v;
            if(alpha>=beta)break;
        }
        return worst;
    }
    static int[] Next(int[] b,int code)
    {
        var nb=(int[])b.Clone();
        int from=code/128,to=code%128;
        nb[to]=nb[from];nb[from]=-1;
        return nb;
    }
    int Evaluate(int[] b,int me)
    {
        if(Finished(b,me))return 100000;
        int rival=int.MinValue+1;
        for(int s=0;s<players;s++){
            if(s==me)continue;
            if(Finished(b,s))return -100000;
            int v=Score(b,s);
            if(v>rival)rival=v;
        }
        return Score(b,me)-rival;
    }
    int Score(int[] b,int seat)
    {
        int goal=GoalCamp(seat),start=SeatCamp(seat),s=0;
        for(int h=0;h<Holes;h++){
            if(b[h]!=seat)continue;
            s+=100+(40-dist[goal][h])*6;
            if(campOf[h]==goal)s+=60;
            if(campOf[h]==start)s-=20;
        }
        return s;
    }
    // 着法排序：优先大步前进的着法，提高 α-β 剪枝效率。
    void Order(int[] b,List<int> ms,int seat)
    {
        int goal=GoalCamp(seat);
        var keys=new int[ms.Count];
        for(int i=0;i<ms.Count;i++){
            int code=ms[i];
            keys[i]=dist[goal][code/128]-dist[goal][code%128];
        }
        for(int i=1;i<ms.Count;i++){
            int code=ms[i],k=keys[i],j=i-1;
            while(j>=0&&keys[j]<k){ms[j+1]=ms[j];keys[j+1]=keys[j];j--;}
            ms[j+1]=code;keys[j+1]=k;
        }
    }
}
