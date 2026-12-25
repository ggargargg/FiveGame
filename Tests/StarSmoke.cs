using System;

// 独立进程测试：用 Unity 自带 Mono 的 mcs.exe 编译 Tests/StarSmoke.cs + Assets/StarMatch.cs 后运行。
class StarSmoke
{
    static void Check(bool ok){if(!ok)throw new Exception("Check failed");}
    static void Main()
    {
        // 121 孔，17 行分布
        int[] expect={1,2,3,4,13,12,11,10,9,10,11,12,13,4,3,2,1};
        int[] cnt=new int[17];
        for(int h=0;h<121;h++)cnt[StarMatch.HoleR(h)+8]++;
        for(int i=0;i<17;i++)Check(cnt[i]==expect[i]);
        for(int camp=0;camp<6;camp++)Check(StarMatch.CampHoles(camp).Length==10);

        // 2/3/4/6 人初始布局
        foreach(int n in new[]{2,3,4,6}){
            var p=new StarMatch();p.Reset(n);
            int occ=0;foreach(int v in p.board)if(v>=0)occ++;
            Check(occ==n*10);
        }

        // 单步与连跳：清空棋盘手工摆子
        var b=new StarMatch();b.Reset(2);
        for(int h=0;h<121;h++)b.board[h]=-1;
        int a=StarMatch.Hole(0,0),o=StarMatch.Hole(1,0),c=StarMatch.Hole(2,0),d=StarMatch.Hole(3,0),e=StarMatch.Hole(4,0);
        Check(a>=0&&e>=0&&o>=0&&c>=0&&d>=0);
        b.board[a]=0;b.board[o]=1;b.board[d]=1;
        var moves=b.LegalMoves();
        Check(moves.Contains(a*128+c));   // 越过 o 落到 c
        Check(moves.Contains(a*128+e));   // 连跳 o、d 落到 e
        Check(!moves.Contains(a*128+o));  // 不可落到占用格

        // 跳跃必须越过棋子：只有起点一子时，中间为空不能跳到 c/e，只能相邻单步
        var solo=new StarMatch();solo.Reset(2);
        for(int h=0;h<121;h++)solo.board[h]=-1;
        solo.board[a]=0;
        var soloMoves=solo.LegalMoves();
        Check(!soloMoves.Contains(a*128+c)&&!soloMoves.Contains(a*128+e));
        Check(soloMoves.Contains(a*128+o));   // 相邻单步仍可走
        solo.board[o]=1;
        var soloJump=solo.LegalMoves();
        Check(soloJump.Contains(a*128+c));    // 越过 o 落到 c 合法
        Check(!soloJump.Contains(a*128+o));   // 占用格不可落
        Check(!soloJump.Contains(a*128+e));   // c 为空，越过空孔不成立

        // 隔空跳（默认关闭）：同一局面下，a 与 c 相隔一枚空孔，标准规则跳不到 e
        var strict=new StarMatch();strict.Reset(2);
        for(int h=0;h<121;h++)strict.board[h]=-1;
        strict.board[a]=0;strict.board[c]=1;
        Check(!strict.LegalMoves().Contains(a*128+e));
        Check(strict.LegalMoves().Contains(a*128+o));   // 相邻单步仍在

        // 隔空跳开启：射线 a→o→c→d→e 上第一枚棋子 c（k=2）当跳板，对称落到 e（相距 4 格）
        var air=new StarMatch();air.Reset(2);air.airJump=true;
        for(int h=0;h<121;h++)air.board[h]=-1;
        air.board[a]=0;air.board[c]=1;
        var airMoves=air.LegalMoves();
        Check(airMoves.Contains(a*128+e));              // 隔着空孔对称跳
        Check(airMoves.Contains(a*128+o));              // 单步仍可走
        Check(!airMoves.Contains(a*128+c));             // 占用格不能落
        air.board[o]=1;                                 // 中间有棋子：跳板只认最近的那枚 o，落点 c 被占 → 不能跳
        var blocked=air.LegalMoves();
        Check(!blocked.Contains(a*128+c)&&!blocked.Contains(a*128+e));
        air.board[o]=-1;air.board[e]=1;                 // 对称落点被占 → 跳不过去
        Check(!air.LegalMoves().Contains(a*128+e));

        // 隔空跳 + 连跳：q=0 这一列 (0,-4)→(0,-1) 跳板跳到 (0,2)，再越过 (0,3) 落到 (0,4)
        var chain=new StarMatch();chain.Reset(2);chain.airJump=true;
        for(int h=0;h<121;h++)chain.board[h]=-1;
        int c0=StarMatch.Hole(0,-4),p1=StarMatch.Hole(0,-1),l1=StarMatch.Hole(0,2),p2=StarMatch.Hole(0,3),l2=StarMatch.Hole(0,4);
        Check(c0>=0&&p1>=0&&l1>=0&&p2>=0&&l2>=0);
        chain.board[c0]=0;chain.board[p1]=1;chain.board[p2]=1;
        var chainMoves=chain.LegalMoves();
        Check(chainMoves.Contains(c0*128+l1));          // 隔着 2 个空孔跳到 (0,2)
        Check(chainMoves.Contains(c0*128+l2));          // 再连跳一步到 (0,4)
        Check(chain.Play(c0*128+l1)&&chain.board[l1]==0&&chain.board[c0]<0);
        // 单跳无中转落点：跳板与飞越空孔都不记
        Check(chain.lastVia.Count==0);

        // 连跳：只记中转落点 (0,2)，不记跳板 (0,-1)/(0,3) 与飞越空孔
        var cg=new StarMatch();cg.Reset(2);cg.airJump=true;
        for(int h=0;h<121;h++)cg.board[h]=-1;
        cg.board[c0]=0;cg.board[p1]=1;cg.board[p2]=1;
        Check(cg.Play(c0*128+l2)&&cg.lastVia.Count==1&&cg.lastVia[0]==l1);

        // 隔空跳不许一口气隔两枚棋子：(-4,0) 以 (-2,0) 为跳板、对称落点 (0,0)，
        // 但 (-1,0) 还有一枚棋子夹在跳板与落点之间 → 该跳不成立；拿掉它才成立。
        var two=new StarMatch();two.Reset(2);two.airJump=true;
        for(int h=0;h<121;h++)two.board[h]=-1;
        int tA=StarMatch.Hole(-4,0),tP=StarMatch.Hole(-2,0),tQ=StarMatch.Hole(-1,0),tL=StarMatch.Hole(0,0);
        Check(tA>=0&&tP>=0&&tQ>=0&&tL>=0);
        two.board[tA]=0;two.board[tP]=1;two.board[tQ]=1;
        Check(!two.LegalMoves().Contains(tA*128+tL));   // 隔两枚棋子：不合法
        two.board[tQ]=-1;
        Check(two.LegalMoves().Contains(tA*128+tL));    // 只隔跳板一枚：合法
        Check(two.Play(tA*128+tL)&&two.lastVia.Count==0);   // 单跳无中转落点，跳板不标

        // 回归：连跳时原孔必须当作空孔。a(0,0) 越过 (1,0) 落 (2,0)，再越过 (2,-1) 落 (2,-2)；
        // 此时从 (2,-2) 沿 (-1,1) 方向回看，原孔 a 已空，不能把它当跳板凭空跳到 (-2,2)。
        var ghost=new StarMatch();ghost.Reset(2);ghost.airJump=true;
        for(int h=0;h<121;h++)ghost.board[h]=-1;
        int gA=StarMatch.Hole(0,0),gB=StarMatch.Hole(1,0),gC=StarMatch.Hole(2,0),gP=StarMatch.Hole(2,-1),gL=StarMatch.Hole(2,-2),gG=StarMatch.Hole(-2,2);
        Check(gA>=0&&gB>=0&&gC>=0&&gP>=0&&gL>=0&&gG>=0);
        ghost.board[gA]=0;ghost.board[gB]=1;ghost.board[gP]=1;
        var ghostMoves=ghost.LegalMoves();
        Check(ghostMoves.Contains(gA*128+gC));   // 隔子跳正常
        Check(ghostMoves.Contains(gA*128+gL));   // 连跳正常
        Check(!ghostMoves.Contains(gA*128+gG));  // 原孔不是跳板，不能幽灵跳

        // 2 人：座位 0 在下角，作为“本人始终在下方”的默认视角
        var seat=new StarMatch();seat.Reset(2);
        Check(seat.SeatCamp(0)==3&&seat.SeatCamp(1)==0&&seat.GoalCamp(0)==0);

        // 正常开局：落子与悔棋恢复
        var m=new StarMatch();m.Reset(2);
        var first=m.LegalMoves();
        Check(first.Count>0);
        int mv=first[0],from=mv/128;
        Check(m.board[from]==0);
        Check(!m.Play(from*128+from));
        Check(m.Play(mv)&&m.board[from]<0&&m.moves.Count==1&&m.Turn==1);
        Check(m.Undo(1)&&m.board[from]==0&&m.moves.Count==0&&m.lastFrom<0);

        // 胜负：九子已在对岸，最后一子单步进营
        // 注意：CampHoles 按扫描顺序排列，末位 goal[9] 是角尖，只与营内两孔相邻，营外任何一子都无法单步进到它；
        // 所以“单步进营”必须选靠中央的 goal[0]（r=5 那排，与中央六边形隔一格相望）。
        var w=new StarMatch();w.Reset(2);
        for(int h=0;h<121;h++)w.board[h]=-1;
        int[] goal=StarMatch.CampHoles(w.GoalCamp(0));
        int need=goal[0],spot=-1;
        for(int i=1;i<10;i++)w.board[goal[i]]=0;
        for(int h=0;h<121;h++){
            if(w.board[h]>=0||h==need)continue;
            w.board[h]=0;
            if(w.LegalMoves().Contains(h*128+need)){spot=h;break;}
            w.board[h]=-1;
        }
        Check(spot>=0);
        Check(w.Play(spot*128+need)&&w.winner==1&&!w.Play(spot*128+need));

        // AI：三档都能给出合法着法
        foreach(int lv in new[]{0,1,2}){
            var st=new StarMatch();st.Reset(2);
            int pick=st.Think(lv,new Random(3));
            Check(pick>=0&&st.Play(pick));
        }
        // 简单档自对弈 30 手应全程合法
        var g=new StarMatch();g.Reset(2);
        var rng=new Random(11);
        for(int i=0;i<30&&g.winner==0;i++){
            int pick=g.Think(0,rng);
            if(pick<0)Check(g.Pass());else Check(g.Play(pick));
        }
        // 离场：3 人局座位 1 在轮到自己前离场 → 棋子清空、回合跳过，直接轮到座位 2。
        var el=new StarMatch();el.Reset(3);
        Check(el.Turn==0&&el.ActiveCount==3&&el.gone==0);
        int mv0=el.LegalMoves()[0];
        Check(el.Play(mv0)&&el.Turn==1);
        el.Eliminate(1);
        foreach(int v in el.board)Check(v!=1);
        Check(el.ActiveCount==2&&(el.gone&2)!=0&&el.Turn==2&&el.winner==0);
        Check(el.LegalMoves().Count>0);
        // 再淘汰座位 2：只剩座位 0，判座位 0 胜。
        el.Eliminate(2);
        Check(el.ActiveCount==1&&el.winner==1&&!el.Play(el.LegalMoves().Count>0?el.LegalMoves()[0]:0));
        // 重开保持人数与离场座位：4 人局淘汰 1、3 号后重开，只剩 0、2 号各 10 子且由 0 号先手。
        var rr=new StarMatch();rr.Reset(4);rr.Eliminate(1);rr.Eliminate(3);
        rr.ResetRound();
        Check(rr.players==4&&rr.gone==((1<<1)|(1<<3))&&rr.winner==0);
        int left=0;foreach(int v in rr.board)if(v>=0)left++;
        Check(left==20&&rr.Turn==0&&rr.LegalMoves().Count>0);
        // 2 人局一人离场即判对方胜。
        var duo=new StarMatch();duo.Reset(2);
        duo.Eliminate(1);
        Check(duo.winner==1&&duo.Turn==0);
        // 结算页离场（Leave）：只标 gone，不改胜负与手数、保留终局棋盘，且重复调用幂等。
        var fin=new StarMatch();fin.Reset(3);
        Check(fin.Play(fin.LegalMoves()[0]));
        int before=fin.moves.Count,occBefore=0;
        foreach(int v in fin.board)if(v>=0)occBefore++;
        fin.Leave(2);fin.Leave(2);
        int occAfter=0;foreach(int v in fin.board)if(v>=0)occAfter++;
        Check((fin.gone&(1<<2))!=0&&fin.winner==0&&fin.moves.Count==before&&fin.ActiveCount==2&&occAfter==occBefore);
        Console.WriteLine("Star rules + AI passed");
    }
}
