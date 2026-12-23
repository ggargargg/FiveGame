using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public partial class InkGame : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot(){new GameObject("云舟五子棋").AddComponent<InkGame>();}
    RectTransform root;
    Font font;
    Texture2D cats,stickers,black,white,wood;
    Sprite rounded;
    static readonly Color paper=C("FFF5E6"), dark=C("492412"),accent=C("F47D28"),red=C("BD492F");
    static Color C(string s){ColorUtility.TryParseHtmlString("#"+s,out var c);return c;}
    AudioSource sound,music;
    AudioClip stone;
    float width;
    int page,level=1,side=1,mode,me=1;
    string notice="",ip="",question="";
    Action accept;
    Match game=new Match();
    Lan net;
    Text status,top,bottom;
    float nextAI,offline=-1;
    bool dirty=true;
    readonly System.Random rng=new System.Random();
    static Texture2D Paint(int w,int h,Func<int,int,Color> draw)
    {
        var t=new Texture2D(w,h,TextureFormat.RGBA32,false);
        var pixels=new Color[w*h];
        for(int i=0;i<pixels.Length;i++) pixels[i]=draw(i%w,i/w);
        t.SetPixels(pixels);t.wrapMode=TextureWrapMode.Clamp;t.Apply(false,true);return t;
    }
    static Texture2D Stone(bool light)=>Paint(96,96,(x,y)=>{
        float a=(x-47.5f)/46,b=(y-47.5f)/46,r=a*a+b*b;
        float gloss=Mathf.Exp(-13*((a+.32f)*(a+.32f)+(b-.44f)*(b-.44f)));
        float v=(light?.97f:.16f)+b*.11f-r*(light?.21f:.12f)+gloss*.42f;
        return new Color(v,v*.99f,v*(light?.95f:1),Mathf.Clamp01((1-r)*24));
    });
    string musicPath;
    static string MusicForPage(int page,int mode)
    {
        if(page==0)return "Audio/猫棋主界面_menu";
        if(page>=1&&page<=4)return "Audio/猫棋主界面_room";
        if(mode==0||mode==1)return "Audio/猫棋慢摇_BGM1";
        if(mode==2)return "Audio/猫棋慢摇_BGM";
        return null;
    }
    void UpdateMusic()
    {
        music.volume=Pref(0)*.1f;
        string target=MusicForPage(page,mode);
        if(target==musicPath)return;
        musicPath=target;
        music.Stop();
        music.clip=target==null?null:Resources.Load<AudioClip>(target);
        if(music.clip!=null)music.Play();
    }
    void Start()
    {
        Application.targetFrameRate=60;
        Application.runInBackground=true;
        Screen.orientation=ScreenOrientation.Portrait;
        font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","Noto Sans CJK SC","sans-serif","Droid Sans Fallback","Arial"},64);
        cats=Resources.Load<Texture2D>("Cats");
        stickers=Resources.Load<Texture2D>("Stickers");
        black=Stone(false);white=Stone(true);
        wood=Paint(512,512,(x,y)=>Color.Lerp(C("EBC793"),C("FFEDC6"),.7f*y/512+.3f*Mathf.PerlinNoise(x*.08f,y*.005f)));
        var corners=Paint(96,96,(x,y)=>{
            var delta=new Vector2(Mathf.Max(0,Mathf.Abs(x-47.5f)-9),Mathf.Max(0,Mathf.Abs(y-47.5f)-9));
            return new Color(1,1,1,Mathf.Clamp01(38.5f-delta.magnitude));
        });
        rounded=Sprite.Create(corners,new Rect(0,0,96,96),Vector2.one*.5f,200,0,SpriteMeshType.FullRect,Vector4.one*43);
        sound=gameObject.AddComponent<AudioSource>();music=gameObject.AddComponent<AudioSource>();
        stone=Resources.Load<AudioClip>("Audio/cat");
        music.loop=true;
        // Remove only the legacy match archive on upgrade.
        if(PlayerPrefs.HasKey("book")){
            PlayerPrefs.DeleteKey("book");
            PlayerPrefs.Save();
        }
        new GameObject("触控",typeof(EventSystem),typeof(StandaloneInputModule));
        var canvas=new GameObject("画布",typeof(Canvas),typeof(GraphicRaycaster)).GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        root=new GameObject("界面",typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(canvas.transform,false);
        Layout();
    }
    Rect safe;
    void Layout()
    {
        safe=Screen.safeArea;
        float scale=Mathf.Min(safe.width/540,safe.height/990);
        root.anchorMin=root.anchorMax=Vector2.zero;
        root.anchoredPosition=safe.center;
        width=safe.width/scale;
        root.sizeDelta=new Vector2(540,990);
        root.localScale=Vector3.one*scale;
        dirty=true;
    }
    T Add<T>(float x,float y,float w,float h) where T:Graphic
    {
        var g=new GameObject(typeof(T).Name,typeof(RectTransform)).AddComponent<T>();
        var r=g.rectTransform;r.SetParent(root,false);r.sizeDelta=new Vector2(w,h);
        r.anchoredPosition=new Vector2(x+w/2-270,495-y-h/2);
        g.raycastTarget=false;return g;
    }
    RawImage Box(float x,float y,float w,float h,Color c,Texture t=null)
    {
        var g=Add<RawImage>(x,y,w,h);g.texture=t;g.color=c;return g;
    }
    Image Panel(float x,float y,float w,float h,Color color,bool shadow=true)
    {
        if(shadow){
            Panel(x-2,y+3,w+4,h+4,C("E9C59E"),false);
            Panel(x-2,y-2,w+4,h+4,dark,false);
        }
        var g=Add<Image>(x,y,w,h);
        g.sprite=rounded;g.type=Image.Type.Sliced;g.color=color;return g;
    }
    void Emblem(float y,float d)
    {
        Art(cats,12,285,490,338,270-d*1.55f,y-d*.48f,d*3.1f);
    }
    Text Label(string s,float x,float y,float w,float h,int size=26,Color? color=null)
    {
        var g=Add<Text>(x-w/2,y-h/2,w*2,h*2);g.rectTransform.localScale=Vector3.one*.5f;
        g.font=font;g.text=s;g.fontSize=size*2;
        if(size>=21)g.fontStyle=FontStyle.Bold;
        g.color=color??dark;g.alignment=TextAnchor.MiddleCenter;
        g.resizeTextForBestFit=true;g.resizeTextMinSize=22;g.resizeTextMaxSize=size*2;
        return g;
    }
    Button Btn(string s,float x,float y,float w,float h,Action action,bool active=false)
    {
        var g=Panel(x,y,w,h,active?accent:paper);
        g.raycastTarget=true;
        var b=g.gameObject.AddComponent<Button>();b.targetGraphic=g;
        b.onClick.AddListener(()=>{action();dirty=true;});
        Label(s,x+7,y,w-14,h,Math.Min(28,(int)(h*.4)),active?Color.white:dark);
        return b;
    }
    void MainButton(string s,int y,Action a,bool primary=false)=>Btn(s,54,y,432,77,a,primary);
    void Head(string title)
    {
        Btn("",16,10,60,60,Back);
        foreach(int k in new[]{1,-1}) Box(38,38+5*k,16,3,dark).rectTransform.localEulerAngles=new Vector3(0,0,-45*k);
        Label(title,80,8,380,64,34);
        if(page==1)Btn("设置",454,12,74,54,()=>Go(4));
    }
    void Go(int p){
        if(p!=5||page!=5)ResetStickers();
        notice=question="";page=p;dirty=true;
    }
    void Draw()
    {
        ClearPreview();
        dirty=false;
        foreach(Transform t in root){t.gameObject.SetActive(false);Destroy(t.gameObject);}
        Box(-width,-Screen.height/root.localScale.x,width*3,3*Screen.height/root.localScale.x,paper);
        status=top=bottom=null;
        UpdateMusic();
        if(page==0){
            Art(cats,5,58,500,568,20,45,500);
            Box(436,42,84,33,paper);
            Tap(Art(cats,419,9,81,76,446,2,75),()=>Go(4));
            Tap(Art(cats,28,634,456,109,42,626,456),Lobby);
            Tap(Art(cats,28,747,456,109,42,739,456),()=>Go(1));
            Tap(Art(cats,28,860,456,103,42,852,456),()=>StartGame(0));
        }else if(page==1){
            Head("人机对战");Emblem(174,105);
            Label("选择难度",0,338,540,64,27);
            for(int i=0;i<3;i++){int j=i;MainButton(new[]{"简单","普通","困难"}[i],430+i*93,()=>level=j,level==i);}
            Btn("执黑",54,730,207,70,()=>side=1,side==1);
            Btn("执白",279,730,207,70,()=>side=2,side==2);
            MainButton("开始对局",838,()=>StartGame(1),true);
        }else if(page==4) Settings();
        else if(page==2||page==3)Rooms();
        else if(page==5)BoardView();
        else if(page==6)Result();
        if(notice!=""){Box(18,926,504,55,paper);Label(notice,20,926,500,55,22,red);}
        if(question!=""){
            Box(-200,-200,940,1390,new Color(0,0,0,.5f)).raycastTarget=true;
            Panel(32,342,476,284,paper);
            Label(question,50,376,440,90,29);
            Btn("取消",70,506,186,72,()=>{question="";if(game.offer!=0&&page==5)Command(-5);});
            Btn("确定",284,506,186,72,()=>{question="";accept();},true);
        }
    }
    int Pref(int n)=>PlayerPrefs.GetInt("p"+n,n<2?3:n==3?0:1);
    void Settings()
    {
        Head("游戏设置");Panel(18,248,504,566,new Color(1,1,1,.84f));
        string[] names={"背景音乐","落子音效","震动反馈","落子方式","末手标记"};
        for(int i=0;i<5;i++){
            int j=i,v=Pref(i),y=286+i*104;
            Label(names[i],25,y,210,70);
            if(i==3){Label("双击落子",275,y,212,70,24);continue;}
            Btn(i<2?(v==0?"关闭":v+" / 5"):v==1?"开启":"关闭",275,y,212,70,
                ()=>{PlayerPrefs.SetInt("p"+j,(v+1)%(j<2?6:2));PlayerPrefs.Save();if(j==1)Click();},v>0);
        }
        MainButton("恢复默认",840,()=>{for(int i=0;i<5;i++)PlayerPrefs.DeleteKey("p"+i);PlayerPrefs.Save();});
    }
    void Click(){sound.PlayOneShot(stone,Pref(1)*.18f);}
    void OnDestroy(){net?.Dispose();}
}
