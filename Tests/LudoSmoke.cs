using System;

// 独立进程测试：用 Unity 自带 Mono 的 mcs.exe 编译 Tests/LudoSmoke.cs + Assets/LudoMatch.cs 后运行。
class LudoSmoke
{
    static void Check(bool ok){if(!ok)throw new Exception("Check failed");}
    static LudoMatch Game(){var g=new LudoMatch();g.Reset(2);return g;}
    static void Set(LudoMatch g,int seat,int plane,int p){g.pos[seat*4+plane]=p;}
    static void Main()
    {
        // 停机坪：非 6 不能起飞，无子可动自动换人
        var g=Game();
        Check(g.Roll(3));
        Check(g.dice==0&&g.turn==1);
        Check(!g.Roll(0)&&!g.Roll(7));

        // 掷 6 起飞并再掷一次
        g=Game();
        Check(g.Roll(6));
        Check(g.Options().Contains(0));
        Check(!g.Roll(6));
        Check(g.Move(0));
        Check(g.pos[0]==0&&g.turn==0&&g.dice==0);

        // 同色跳：进度 3 + 1 = 4 为同色格，再进 4 → 8
        g=Game();Set(g,0,0,3);
        Check(g.Roll(1)&&g.Move(0));
        Check(g.pos[0]==8);

        // 终点道口前的同色格不再跳
        g=Game();Set(g,0,0,47);
        Check(g.Roll(1)&&g.Move(0));
        Check(g.pos[0]==48);

        // 虚线航线：进度 10 → 22
        g=Game();Set(g,0,0,7);
        Check(g.Roll(3)&&g.Move(0));
        Check(g.pos[0]==22);

        // 撞子：敌机回坪并再掷一次
        g=Game();Set(g,0,0,2);Set(g,1,0,44);
        Check(g.Absolute(1,44)==5);
        Check(g.Roll(3)&&g.Move(0));
        Check(g.pos[0]==5&&g.pos[4]==-1&&g.turn==0&&g.dice==0);

        // 终点超出反弹；精确到终点可再掷
        g=Game();Set(g,0,0,56);
        Check(g.Roll(5)&&g.Move(0));
        Check(g.pos[0]==55);
        g=Game();Set(g,0,0,56);
        Check(g.Roll(2)&&g.Move(0));
        Check(g.pos[0]==58&&g.turn==0&&g.dice==0);

        // 关闭反弹规则后，超出的着法不可选
        g=Game();g.ruleBounceFinish=false;Set(g,0,0,56);
        Check(g.Roll(5));
        Check(g.Options().Count==0&&g.turn==1&&g.dice==0);

        // 叠子开关
        g=Game();g.ruleStack=false;Set(g,0,0,1);Set(g,0,1,2);
        Check(g.Roll(1));
        Check(!g.Options().Contains(0)&&g.Options().Contains(1));
        g=Game();Set(g,0,0,1);Set(g,0,1,2);
        Check(g.Roll(1)&&g.Options().Contains(0));

        // 连续三个 6：最后一次移动的飞机回坪并换人
        g=Game();
        Check(g.Roll(6)&&g.Move(0)&&g.pos[0]==0&&g.turn==0);
        Check(g.Roll(6)&&g.Move(0)&&g.pos[0]==6&&g.turn==0);
        Check(g.Roll(6));
        Check(g.pos[0]==-1&&g.turn==1&&g.dice==0);

        // 起飞落在起点格可撞掉对方停在起点格的飞机
        g=Game();Set(g,1,0,39);
        Check(g.Absolute(1,39)==0);
        Check(g.Roll(6)&&g.Move(0));
        Check(g.pos[0]==0&&g.pos[4]==-1);

        // 起飞条件：2 / 4 / 6 起飞时，2、4、6 可起飞，1、3、5 不可（自动换人）
        g=Game();g.takeoffMode=LudoMatch.TakeoffEven;
        foreach(int d in new[]{2,4,6}){
            var h=Game();h.takeoffMode=LudoMatch.TakeoffEven;
            Check(h.Roll(d));
            Check(h.Options().Contains(0)&&h.turn==0);
            Check(h.Move(0)&&h.pos[0]==0);
            Check(d==6?h.turn==0:h.turn==1);
        }
        foreach(int d in new[]{1,3,5}){
            var h=Game();h.takeoffMode=LudoMatch.TakeoffEven;
            Check(h.Roll(d));
            Check(h.dice==0&&h.turn==1&&h.pos[0]==-1);
        }
        // 掷 6 起飞（默认）时 2、4 不可起飞
        g=Game();
        Check(g.takeoffMode==LudoMatch.TakeoffSix);
        Check(g.Roll(2)&&g.dice==0&&g.turn==1);
        g=Game();Check(g.Roll(4)&&g.dice==0&&g.turn==1);

        // 四机齐到终点判胜
        g=Game();Set(g,0,0,58);Set(g,0,1,58);Set(g,0,2,58);Set(g,0,3,56);
        Check(g.Roll(2));
        var o=g.Options();
        Check(o.Count==1&&o[0]==3);
        Check(g.Move(3)&&g.winner==1&&g.pos[3]==58);
        Check(!g.Roll(6)&&!g.Move(3));

        // 四人重置
        g=new LudoMatch();g.Reset(4);
        Check(g.players==4&&g.pos.Length==16);
        foreach(int p in g.pos)Check(p==-1);

        Console.WriteLine("Ludo rules passed");
    }
}
