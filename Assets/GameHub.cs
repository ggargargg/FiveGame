using System;
using UnityEngine;
using UnityEngine.UI;

// 合集首页（page 7）：五子棋 / 跳棋 / 飞行棋 三个入口。
// 沿用五子棋首页的纸卡 + 橙色主按钮语言：纸底卡、悬浮换暖纸色并出现爪印。
public partial class InkGame
{
    Texture2D hubStarTex,hubLudoTex;

    void Hub()
    {
        Label("云舟棋舍",20,42,500,66,42);
        Label("猫咪陪你来一局",20,108,500,38,23,C("B8681F"));
        Emblem(188,96);
        HubCard(382,"五子棋","15 路连珠 · 人机 / 双人 / 联机",0,()=>Go(0));
        HubCard(550,"跳棋","121 孔星盘 · 2/3/4/6 人",1,()=>Go(8));
        HubCard(718,"飞行棋","四色跑道 · 2/3/4 人 · 撞子回坪",2,()=>Go(10));
    }
    void HubCard(float y,string title,string sub,int icon,Action a)
    {
        const float x=42,w=456,h=148;
        Panel(x,y,w,h,paper);
        var hover=Panel(x,y,w,h,C("FFE6CC"),false);
        hover.gameObject.SetActive(false);
        if(icon==0)HubGomokuIcon(x+24,y+24);
        else HubCardIcon(x,y,icon==1);
        Label(title,x+144,y+20,w-170,54,32);
        Label(sub,x+144,y+76,w-170,44,20,dark);
        var paw=PawMark(x+w-46,y+h/2-17,34,accent);
        paw.gameObject.SetActive(false);
        var hit=Box(x,y,w,h,Color.clear);
        hit.raycastTarget=true;
        Clickable(hit,a);
        HoverEvents(hit,hover,paw);
    }
    void HubGomokuIcon(float x,float y)
    {
        Box(x,y,100,100,Color.white,wood);
        for(int i=0;i<5;i++){
            Box(x+14+i*18,y+10,1.4f,80,C("916F4A"));
            Box(x+10,y+14+i*18,80,1.4f,C("916F4A"));
        }
        Box(x+3,y+21,22,22,Color.white,black);
        Box(x+21,y+39,22,22,Color.white,white);
        Box(x+39,y+21,22,22,Color.white,black);
        Box(x+39,y+57,22,22,Color.white,white);
        Box(x+57,y+39,22,22,Color.white,black);
    }
    static Color Over(Color dst,int x,int y,float cx,float cy,float r,Color src)
    {
        float dx=x-cx,dy=y-cy;
        float a=Mathf.Clamp01(r-Mathf.Sqrt(dx*dx+dy*dy));
        return a<=0?dst:Color.Lerp(dst,src,a);
    }
    Texture2D HubStarTex()
    {
        if(!hubStarTex)hubStarTex=Paint(100,100,(x,y)=>{
            var c=new Color(0,0,0,0);
            for(int s=0;s<6;s++){
                float ang=(90-s*60)*Mathf.Deg2Rad;
                c=Over(c,x,y,50+33*Mathf.Cos(ang),50-33*Mathf.Sin(ang),10.5f,C(starHex[s]));
            }
            return c;
        });
        return hubStarTex;
    }
    // 跳棋 / 飞行棋卡片图标：优先用各自徽标贴图（StarEmblem / LudoEmblem）按原比例缩到 116×80，
    // 落在同一图标格（中心 x+74、y+74）；贴图缺失时退回程序化方图。
    void HubCardIcon(float x,float y,bool star)
    {
        Texture2D tex=null;
        if(star){
            if(starEmblem==null)starEmblem=Resources.Load<Texture2D>("StarEmblem");
            tex=starEmblem;
        }else{
            if(ludoEmblem==null)ludoEmblem=Resources.Load<Texture2D>("LudoEmblem");
            tex=ludoEmblem;
        }
        if(tex!=null)Box(x+16,y+34,116,116*338f/490f,Color.white,tex);
        else Box(x+24,y+24,100,100,Color.white,star?HubStarTex():HubLudoTex());
    }
    Texture2D HubLudoTex()
    {
        if(!hubLudoTex)hubLudoTex=Paint(100,100,(x,y)=>{
            var c=new Color(0,0,0,0);
            c=Over(c,x,y,24,24,13,C("F47D28"));
            c=Over(c,x,y,76,24,13,C("4F8A9B"));
            c=Over(c,x,y,24,76,13,C("BD492F"));
            c=Over(c,x,y,76,76,13,C("8B6B4A"));
            float d=Mathf.Sqrt((x-50)*(x-50)+(y-50)*(y-50));
            if(d<=17)c=Over(c,x,y,50,50,17,d>14.5f?dark:Color.white);
            c=Over(c,x,y,50,43,2.8f,dark);
            c=Over(c,x,y,50,50,2.8f,dark);
            c=Over(c,x,y,50,57,2.8f,dark);
            return c;
        });
        return hubLudoTex;
    }
}
