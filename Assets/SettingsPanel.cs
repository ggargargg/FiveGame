using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public partial class InkGame
{
    const float UiScale=540f/941;
    const float UiTop=(990-1672*UiScale)/2;
    Texture2D settingsArt,circleTex,pawKnob,pawMarkTex;
    Texture2D PawMarkTex(){
        if(!pawMarkTex)pawMarkTex=Paint(96,96,(x,y)=>{
            float dx=x-47.5f,dy=y-47.5f;
            float pad=Mathf.Clamp01((1-Mathf.Sqrt(Mathf.Pow(dx/17f,2)+Mathf.Pow((dy+13f)/13f,2)))*13);
            float toes=0;
            foreach(var t in new[]{new Vector2(-20,12),new Vector2(-7,22),new Vector2(7,22),new Vector2(20,12)}){
                float d=Mathf.Sqrt(Mathf.Pow(dx-t.x,2)+Mathf.Pow(dy-t.y,2));
                toes=Mathf.Max(toes,Mathf.Clamp01(7-d));
            }
            return new Color(1,1,1,Mathf.Max(pad,toes));
        });
        return pawMarkTex;
    }
    RawImage PawMark(float x,float y,float size,Color c)=>Box(x,y,size,size,c,PawMarkTex());
    Texture2D Circle(){
        if(!circleTex)circleTex=Paint(64,64,(x,y)=>{
            float r=new Vector2(x-31.5f,y-31.5f).magnitude;
            return new Color(1,1,1,Mathf.Clamp01((32-r)/2));
        });
        return circleTex;
    }
    Texture2D PawKnob(){
        if(!pawKnob)pawKnob=Paint(96,96,(x,y)=>{
            float dx=x-47.5f,dy=y-47.5f,r=Mathf.Sqrt(dx*dx+dy*dy);
            float disc=Mathf.Clamp01(45.5f-r);
            float ring=Mathf.Clamp01(2.2f-Mathf.Abs(r-41.5f));
            float pad=Mathf.Clamp01((1-Mathf.Sqrt(Mathf.Pow(dx/17f,2)+Mathf.Pow((dy+13f)/13f,2)))*13);
            float toes=0;
            foreach(var t in new[]{new Vector2(-20,12),new Vector2(-7,22),new Vector2(7,22),new Vector2(20,12)}){
                float d=Mathf.Sqrt(Mathf.Pow(dx-t.x,2)+Mathf.Pow(dy-t.y,2));
                toes=Mathf.Max(toes,Mathf.Clamp01(7-d));
            }
            float paw=Mathf.Max(pad,toes);
            var col=Color.Lerp(new Color(1,.98f,.95f),accent,ring);
            col=Color.Lerp(col,C("FF881E"),paw);
            return new Color(col.r,col.g,col.b,disc);
        });
        return pawKnob;
    }
    void Capsule(float x,float y,float w,float h,Color c){
        var circle=Circle();
        if(w<=h){Box(x,y,w,h,c,circle);return;}
        Box(x,y,h,h,c,circle);
        Box(x+w-h,y,h,h,c,circle);
        Box(x+h/2-1,y,w-h+2,h,c);
    }
    string VolumeKey(int channel)=>channel==0?"musicPercent":"stonePercent";
    int VolumePercent(int channel)=>Mathf.Clamp(PlayerPrefs.GetInt(VolumeKey(channel),Pref(channel)*20),0,100);

    // Coordinates refer to the illustration. Interactive regions keep the same
    // transform as the art on all screens, including phones with insets.
    RawImage Tile(float x,float y,float w,float h,int sx,int sy,int sw,int sh)
    {
        var g=Box(x*UiScale,UiTop+y*UiScale,w*UiScale,h*UiScale,Color.white,settingsArt);
        g.uvRect=new Rect(sx/941f,1-(sy+sh)/1672f,sw/941f,sh/1672f);
        return g;
    }
    RawImage Region(float x,float y,float w,float h)=>
        Box(x*UiScale,UiTop+y*UiScale,w*UiScale,h*UiScale,Color.clear);

    // In-match settings use the same paper-card language as the sticker picker,
    // not the full-screen illustration used outside a match.
    void SettingsOverlay()
    {
        var shade=Box(-width,-1500,width*3,4000,new Color(.14f,.07f,.03f,.48f));
        Tap(shade,()=>{settingsOverlay=false;});
        Panel(40,190,460,480,paper).raycastTarget=true;
        Label("设置",64,208,220,60,32);
        Btn("×",440,214,44,44,()=>{settingsOverlay=false;});
        Box(64,276,412,2,C("E2B58B"));
        SimpleVolumeBar(0,"背景音乐",298);
        SimpleVolumeBar(1,"落子音效",398);
        SimpleSwitch(2,"震动反馈",508);
        Btn("继续对局",64,590,412,60,()=>{settingsOverlay=false;},true);
    }
    void SimpleVolumeBar(int channel,string title,float y)
    {
        const float left=70,right=470,h=16;
        Label(title,64,y,220,40,24);
        var percent=Label("",380,y,96,40,24,C("EC7315"));
        float cy=y+54;
        Capsule(left,cy,right-left,h,C("E2B58B"));
        var fillL=Box(left,cy,h,h,C("FF881E"),Circle());
        var fillM=Box(left,cy,0,h,C("FF881E"));
        var fillR=Box(left,cy,h,h,C("FF881E"),Circle());
        var knob=Box(left,cy-14,44,44,Color.white,PawKnob());
        int value=VolumePercent(channel);
        void RenderValue(){
            float span=(right-left)*value/100f;
            percent.text=value+"%";
            fillL.rectTransform.anchoredPosition=new Vector2(left+h/2-270,495-cy-h/2);
            fillM.rectTransform.sizeDelta=new Vector2(Mathf.Max(0,span-h+2),h);
            fillM.rectTransform.anchoredPosition=new Vector2(left+span/2-270,495-cy-h/2);
            fillR.rectTransform.anchoredPosition=new Vector2(left+Mathf.Max(h,span)-h/2-270,495-cy-h/2);
            knob.rectTransform.anchoredPosition=new Vector2(left+span-270,495-cy-8);
        }
        RenderValue();
        var pad=Box(56,cy-20,428,56,Color.clear);
        pad.raycastTarget=true;
        var trigger=pad.gameObject.AddComponent<EventTrigger>();
        int? owner=null;
        foreach(var type in new[]{EventTriggerType.PointerDown,EventTriggerType.Drag,EventTriggerType.PointerUp}){
            var entry=new EventTrigger.Entry{eventID=type};
            entry.callback.AddListener(data=>{
                var touch=(PointerEventData)data;
                if(type==EventTriggerType.PointerDown&&!owner.HasValue)owner=touch.pointerId;
                if(owner!=touch.pointerId)return;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root,touch.position,null,out var pos);
                value=Mathf.RoundToInt(100*Mathf.InverseLerp(left,right,pos.x+270));
                RenderValue();
                PlayerPrefs.SetInt(VolumeKey(channel),value);
                if(channel==0)music.volume=value*.005f;
                bool release=type==EventTriggerType.PointerUp;
                knob.rectTransform.localScale=Vector3.one*(release?1:1.08f);
                if(release){
                    owner=null;
                    PlayerPrefs.Save();
                    if(channel==1&&value>0)Click();
                }
            });
            trigger.triggers.Add(entry);
        }
    }
    void SimpleSwitch(int key,string title,float y)
    {
        bool enabled=Pref(key)==1;
        Label(title,64,y,220,52,24);
        Panel(400,y+9,76,34,enabled?accent:C("D9C4AE"),false);
        Panel(enabled?442:406,y+12,28,28,Color.white,false);
        Tap(Box(56,y-4,428,64,Color.clear),()=>{
            PlayerPrefs.SetInt(PrefKey(key),enabled?0:1);
            PlayerPrefs.Save();
        });
    }
    void Settings()
    {
        if(!settingsArt)settingsArt=Resources.Load<Texture2D>("SettingsCats");
        Tile(0,0,941,1672,0,0,941,1672);
        Tap(Region(16,6,143,130),Back);
        VolumeBar(0,530);
        VolumeBar(1,773);
        SettingSwitch(2,967);
        SettingSwitch(4,1237);
        Tap(Region(150,1357,640,143),()=>{
            for(int i=0;i<5;i++)PlayerPrefs.DeleteKey(PrefKey(i));
            for(int i=0;i<2;i++)PlayerPrefs.DeleteKey(VolumeKey(i));
            PlayerPrefs.Save();
        });
    }
    void SettingSwitch(int key,int y)
    {
        bool enabled=Pref(key)==1;
        Tile(711,y-52,185,104,711,enabled?1185:915,185,104);
        Tap(Region(48,y-58,850,116),()=>{
            PlayerPrefs.SetInt(PrefKey(key),enabled?0:1);
            PlayerPrefs.Save();
        });
    }
    void VolumeBar(int channel,int y)
    {
        const float left=165*UiScale,right=765*UiScale;
        float cy=UiTop+y*UiScale;
        // Replace sample values and tracks with independent controls.
        Tile(680,y-145,211,93,522,409,114,48);
        Tile(132,y-51,666,106,523,408,108,52);
        var percent=Label("",397,cy-77,132,45,31,C("EC7315"));
        Panel(left-12,cy-12,right-left+24,24,C("E2B58B"),false);
        Panel(left-10,cy-10,right-left+20,20,C("F6DCC1"),false);
        var fill=Panel(left-10,cy-10,20,20,C("FF881E"),false);
        var knob=Box(0,cy-25,50,50,Color.white,white);
        knob.gameObject.AddComponent<Mask>().showMaskGraphic=false;
        var paw=Tile(0,y-44,88,88,499,486,88,88);
        paw.transform.SetParent(knob.transform,false);
        paw.rectTransform.anchoredPosition=Vector2.zero;
        int value=VolumePercent(channel);
        void RenderValue(){
            float span=(right-left)*value/100f;
            percent.text=value+"%";
            fill.rectTransform.sizeDelta=new Vector2(span+20,20);
            fill.rectTransform.anchoredPosition=new Vector2(left+span/2-270,495-cy);
            knob.rectTransform.anchoredPosition=new Vector2(left+span-270,495-cy);
        }
        RenderValue();
        var pad=Region(48,y-53,850,109);
        pad.raycastTarget=true;
        var trigger=pad.gameObject.AddComponent<EventTrigger>();
        int? owner=null;
        foreach(var type in new[]{EventTriggerType.PointerDown,EventTriggerType.Drag,EventTriggerType.PointerUp}){
            var entry=new EventTrigger.Entry{eventID=type};
            entry.callback.AddListener(data=>{
                var touch=(PointerEventData)data;
                if(type==EventTriggerType.PointerDown&&!owner.HasValue)owner=touch.pointerId;
                if(owner!=touch.pointerId)return;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root,touch.position,null,out var pos);
                value=Mathf.RoundToInt(100*Mathf.InverseLerp(left,right,pos.x+270));
                RenderValue();
                PlayerPrefs.SetInt(VolumeKey(channel),value);
                if(channel==0)music.volume=value*.005f;
                bool release=type==EventTriggerType.PointerUp;
                knob.rectTransform.localScale=Vector3.one*(release?1:1.08f);
                if(release){
                    owner=null;
                    PlayerPrefs.Save();
                    if(channel==1&&value>0)Click();
                }
            });
            trigger.triggers.Add(entry);
        }
    }
}
