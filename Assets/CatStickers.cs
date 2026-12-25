using System;
using UnityEngine;
using UnityEngine.UI;

public partial class InkGame
{
    // Source rectangles use top-left coordinates from the two 1536 x 1024 atlases.
    RawImage Art(Texture atlas,int sx,int sy,int sw,int sh,float x,float y,float w)
    {
        var img=Box(x,y,w,w*sh/sw,Color.white,atlas);
        img.uvRect=new Rect(sx/1536f,1-(sy+sh)/1024f,sw/1536f,sh/1024f);
        return img;
    }
    void Tap(Graphic image,Action action)
    {
        image.raycastTarget=true;
        Clickable(image,action);
    }

    static readonly string[] captions={"你好","好棋","哈哈","震惊","思考","呜呜"};
    static readonly RectInt[] tiles={
        new RectInt(531,608,152,128),new RectInt(688,613,162,123),new RectInt(856,610,151,126),
        new RectInt(530,788,154,140),new RectInt(692,785,150,143),new RectInt(851,793,161,135)
    };
    static Texture2D[] cutouts;
    Texture2D Cutout(int id)
    {
        if(cutouts==null){
            cutouts=new Texture2D[tiles.Length];
            for(int i=0;i<cutouts.Length;i++)cutouts[i]=Resources.Load<Texture2D>("StickerCut"+i);
        }
        return cutouts[id];
    }
    bool picker;
    Text pickerTitle;
    class Reaction
    {
        public int id,seat=-1;
        public float sent=-10,iconW=53;
        public CanvasGroup bubble;
        public RawImage icon;
        public Text name,caption;
    }
    readonly Reaction mine=new Reaction(),other=new Reaction();
    void ResetStickers()
    {
        picker=false;
        mine.sent=other.sent=-10;
        mine.seat=other.seat=-1;
    }
    void PlayerStrip(bool self)
    {
        float y=self?700:79;
        var r=self?mine:other;
        bool chat=mode==2;
        int c=self?me:3-me;
        Panel(55,y,chat?365:461,64,paper);
        var mask=Box(18,y-4,72,72,Color.white,white);
        mask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
        var avatar=self?Art(stickers,19,685,101,101,18,y-4,72):
            Art(stickers,41,88,99,99,18,y-4,72);
        avatar.transform.SetParent(mask.transform,true);
        r.name=Label(mode==0?(c==1?"玩家一":"玩家二"):self?"我":mode==1?"电脑":"小墨",96,y,142,64,25);
        float right=chat?265:332;
        Box(right,y+14,36,36,Color.white,c==1?black:white);
        Box(right+48,y+12,1.5f,40,C("DEBB99"));
        var timer=Label("",right+54,y,chat?96:126,64,23);
        if(self)bottom=timer;else top=timer;
        if(!chat)return;
        if(self)Tap(Art(stickers,399,673,91,112,443,y-15,75),()=>{
            if(net.Connected&&game.offer==0)picker=true;
        });
        var panel=Panel(93,y+1,161,62,paper,false);
        r.bubble=panel.gameObject.AddComponent<CanvasGroup>();
        r.icon=Box(100,y+6,53,51,Color.white,Cutout(0));
        r.caption=Label("",160,y,87,64,22);
        r.icon.transform.SetParent(panel.transform,true);
        r.caption.transform.SetParent(panel.transform,true);
        Animate(r);
    }
    void Picker()
    {
        var shade=Box(-width,-1500,width*3,4000,new Color(.14f,.07f,.03f,.48f));
        Tap(shade,()=>picker=false);
        Panel(7,475,526,518,paper).raycastTarget=true;
        pickerTitle=Label("猫咪表情",75,486,390,66,33);
        Btn("×",463,489,54,50,()=>picker=false);
        for(int i=0;i<tiles.Length;i++){
            int id=i;
            var t=tiles[i];
            float x=23+i%3*169,y=564+i/3*203;
            Art(stickers,t.x,t.y,t.width,t.height,x,y+133-148f*t.height/t.width,148);
            Label(captions[i],x,y+136,148,45,26);
            Tap(Box(x,y-10,148,192,Color.clear),()=>SendSticker(id));
        }
    }
    void SendSticker(int id)
    {
        if(page==9){
            if(starOnline){
                // 联机：发给对方，本地立即显示；对方回包由 StarReceiveSticker 处理。
                if(!StarLinked||star.winner!=0||Time.realtimeSinceStartup-mine.sent<1.2f)return;
                net.Send($"CAT {starRound} {starSeat} {id}");
                ShowSticker(mine,id);picker=false;dirty=true;
                return;
            }
            // 跳棋本地对局：本人走下方玩家条，其余座位走上方对手条/计数条。
            if(star.winner!=0||Time.realtimeSinceStartup-mine.sent<1.2f)return;
            Reaction r=starStickerSeat==starSeat?mine:other;
            if(r.bubble==null)return;
            ShowSticker(r,id);
            picker=false;
            return;
        }
        if(!net.Connected||Time.realtimeSinceStartup-mine.sent<2)return;
        net.Send($"CAT {game.round} {id}");
        if(net.Connected)ShowSticker(mine,id);
        picker=false;
    }
    void ReceiveSticker(string packet)
    {
        if(mode!=2||page!=5||!net.Connected||packet.Length>24)return;
        var parts=packet.Split(' ');
        if(parts.Length==3&&int.TryParse(parts[1],out int round)&&round==game.round&&
            int.TryParse(parts[2],out int id)&&id>=0&&id<tiles.Length&&
            Time.realtimeSinceStartup-other.sent>=1.8f)ShowSticker(other,id);
    }
    void ShowSticker(Reaction r,int id)
    {
        r.sent=Time.realtimeSinceStartup;
        r.id=id;
        Animate(r);
    }
    void Animate(Reaction r)
    {
        if(!r.bubble)return;
        float t=Time.realtimeSinceStartup-r.sent;
        bool show=t<3;
        r.name.enabled=!show;
        r.bubble.gameObject.SetActive(show);
        if(!show)return;
        var rect=tiles[r.id];
        r.icon.texture=Cutout(r.id);
        r.icon.uvRect=new Rect(0,0,1,1);
        r.icon.rectTransform.sizeDelta=new Vector2(r.iconW,r.iconW*rect.height/rect.width);
        r.caption.text=captions[r.id];
        r.bubble.alpha=Mathf.Clamp01((3-t)/.35f);
        float s;
        if(t<.16f){float p=t/.16f;s=.72f+.66f*(1-(1-p)*(1-p));}
        else if(t<.28f){float p=(t-.16f)/.12f;s=1.38f-.44f*(p*p*(3-2*p));}
        else if(t<.40f){float p=(t-.28f)/.12f;s=.94f+.06f*(1-(1-p)*(1-p));}
        else s=1f;
        r.bubble.transform.localScale=Vector3.one*s;
    }
    void UpdateStickers()
    {
        if(mode!=2&&page!=9)return;
        Animate(mine);Animate(other);
        if(!picker)return;
        if(page==9){
            if(question!=""||star.winner!=0||(starOnline&&!StarLinked)){picker=false;dirty=true;return;}
        }else if(!net.Connected||question!=""||game.offer!=0){picker=false;dirty=true;return;}
        float left=2-(Time.realtimeSinceStartup-mine.sent);
        if(pickerTitle)pickerTitle.text=left>0?$"稍等 {Mathf.CeilToInt(left)} 秒":"猫咪表情";
    }
}
