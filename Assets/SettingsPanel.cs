using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public partial class InkGame
{
    const float UiScale=540f/941;
    const float UiTop=(990-1672*UiScale)/2;
    Texture2D settingsArt;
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
