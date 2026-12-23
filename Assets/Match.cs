using System;
using System.Collections.Generic;

[Serializable]
public class Match
{
    public List<int> moves = new List<int>();
    public int winner, black = 1, ready, offer, sender, round = 1;
    public string reason = "";
    public float seconds = 60, elapsed;
    public int Turn => moves.Count % 2 + 1;
    public int Seat(int color) => color == 1 ? black : 3-black;
    public int[] Board()
    {
        var b = new int[225];
        for(int i=0;i<moves.Count;i++) b[moves[i]]=1+i%2;
        return b;
    }
    static readonly int[] DX={1,0,1,1}, DY={0,1,1,-1};
    static int Run(int[] b,int p,int c,int d,out int open)
    {
        int n=1;
        open=0;
        for(int sign=-1;sign<=1;sign+=2)
        {
            int x=p%15,y=p/15;
            while(true)
            {
                x+=sign*DX[d]; y+=sign*DY[d];
                if(x<0||x>=15||y<0||y>=15) break;
                int v=b[y*15+x];
                if(v!=c){ if(v==0) open++; break; }
                n++;
            }
        }
        return n;
    }
    public static List<int> Line(int[] b,int p)
    {
        var result=new List<int>();
        for(int d=0;d<4;d++)
        {
            if(Run(b,p,b[p],d,out _) < 5) continue;
            result.Add(p);
            for(int sign=-1;sign<=1;sign+=2)
            {
                int x=p%15,y=p/15;
                while(true)
                {
                    x+=sign*DX[d]; y+=sign*DY[d];
                    if(x<0||x>=15||y<0||y>=15||b[y*15+x]!=b[p]) break;
                    result.Add(y*15+x);
                }
            }
            break;
        }
        return result;
    }
    public bool Play(int p)
    {
        if(winner!=0||p<0||p>=225||moves.Contains(p)||offer!=0) return false;
        int c=Turn;
        moves.Add(p);
        seconds=60;
        if(Line(Board(),p).Count>0) Finish(c,"五子连珠");
        else if(moves.Count==225) Finish(3,"满盘和棋");
        return true;
    }
    public void Finish(int c,string why){ winner=c;reason=why;offer=0; }
    public void Undo(int count)
    {
        moves.RemoveRange(moves.Count-count,count);
        offer=0;seconds=60;
    }
    static int Score(int[] b,int p,int c)
    {
        int score=0;
        for(int d=0;d<4;d++)
        {
            int n=Run(b,p,c,d,out int o);
            if(n>=5) return 1000000;
            if(o==0) continue;
            score+=n==4?(o==2?50000:6000):n==3?(o==2?1500:160):n==2?o*26:o;
        }
        return score;
    }
    public int Think(int level,Random rng)
    {
        if(moves.Count==0) return 112;
        int[] b=Board();
        int best=-1,value=int.MinValue;
        for(int p=0;p<225;p++)
        {
            if(b[p]!=0) continue;
            int attack=Score(b,p,Turn),block=Score(b,p,3-Turn);
            if(attack>=1000000) return p;
            int s=attack*11+block*10+rng.Next(level==0?18000:level==1?420:12);
            if(level==2 && block<1000000)
            {
                b[p]=Turn;
                int danger=0;
                for(int j=0;j<225;j++) if(b[j]==0)
                    danger=Math.Max(danger,Score(b,j,3-Turn));
                b[p]=0;
                s-=danger*5;
            }
            if(s>value){value=s;best=p;}
        }
        return best;
    }
}
