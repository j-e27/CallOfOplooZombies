using UnityEngine;
using UnityEngine.Rendering.Universal;

public partial class VillageWalk
{
    enum Pref { Fov, Ads, Invert, Aim, Sprint, Sync, Limit, Shadows, Master, Effects, Wind, Menu, Scale, Resolution }
    readonly int[] values=new int[14];
    static readonly (string title,int min,int max,int step,int initial,string[] labels)[] options={
        ("Field of view",50,105,5,0,null),
        ("Aim sensitivity (%)",25,150,5,80,null),
        ("Invert vertical look",0,1,1,0,null),
        ("Aim",0,1,1,0,new[]{"Hold","Toggle"}),
        ("Sprint",0,1,1,0,new[]{"Hold","Toggle"}),
        ("Vertical sync",0,1,1,0,null),
        ("Frame rate limit",0,5,1,4,new[]{"Unlimited","30","60","120","144","240"}),
        ("Shadow distance",0,3,1,3,new[]{"Off","Short","Medium","Full"}),
        ("Master volume",0,100,10,100,null),
        ("Effects",0,100,10,100,null),
        ("Wind ambience",0,100,10,100,null),
        ("Menu sounds",0,100,10,50,null),
        ("HUD scale",80,120,5,100,null),
        ("Render scale",60,120,10,100,null)
    };
    bool toggledAim,toggledSprint;
    int Value(Pref p)=>values[(int)p];
    bool On(Pref p)=>Value(p)!=0;
    float optionCellLeft,optionCellWidth;
    AudioClip click;
    float initialFov,initialShadow,initialScale;
    void ResetLook()
    {
        ChangeLook(0,true);
        for(int i=0;i<5;i++){
            values[i]=i==0?Mathf.RoundToInt(initialFov):options[i].initial;
            PlayerPrefs.DeleteKey("Oploo.UI."+(Pref)i);
        }
        PlayerPrefs.Save();
        ApplyOptions();
    }
    void LoadOptions()
    {
        initialFov=normalFov;
        if(UniversalRenderPipeline.asset){
            initialShadow=UniversalRenderPipeline.asset.shadowDistance;
            initialScale=UniversalRenderPipeline.asset.renderScale;
        }
        for(int i=0;i<values.Length;i++){
            var o=options[i];
            int fallback=i==0?Mathf.RoundToInt(normalFov):o.initial;
            values[i]=Mathf.Clamp(Application.isBatchMode?fallback:PlayerPrefs.GetInt("Oploo.UI."+(Pref)i,fallback),o.min,o.max);
        }
        if(Application.isBatchMode) return;
        ApplyOptions();
        uiSound=gameObject.AddComponent<AudioSource>();
        uiSound.playOnAwake=false;
        click=AudioClip.Create("Menu select",1920,1,48000,false);
        var samples=new float[1920];
        for(int i=0;i<samples.Length;i++) samples[i]=.08f*Mathf.Sin(.089f*i)*Mathf.Exp(-i/350f);
        click.SetData(samples,0);
    }
    void ApplyOptions()
    {
        normalFov=Value(Pref.Fov);
        QualitySettings.vSyncCount=Value(Pref.Sync);
        Application.targetFrameRate=new[]{-1,30,60,120,144,240}[Value(Pref.Limit)];
        if(UniversalRenderPipeline.asset && !Application.isEditor){
            UniversalRenderPipeline.asset.shadowDistance=initialShadow*Value(Pref.Shadows)/3f;
            UniversalRenderPipeline.asset.renderScale=Mathf.Clamp(initialScale*Value(Pref.Resolution)*.01f,.1f,2);
        }
        AudioListener.volume=OplooSave.Silent?0:Value(Pref.Master)*.01f;
        watchView.SetMix(Value(Pref.Effects)*.01f,Value(Pref.Wind)*.01f);
    }
    void AdjustOption(int i,int delta)
    {
        var o=options[i];
        int n=values[i]+delta*o.step;
        values[i]=n>o.max?o.min:n<o.min?o.max:n;
        PlayerPrefs.SetInt("Oploo.UI."+(Pref)i,values[i]);
        PlayerPrefs.Save();
        ApplyOptions();
    }
    void OptionRows(float x,float y,int section)
    {
        optionCellLeft=x+590;optionCellWidth=325;
        int start=section==0?0:section==4?5:8;
        int end=section==0?5:section==4?8:12;
        float top=y+(section==0?318:172);
        if(section==4){
            Choice(Item.Fullscreen,x,top,932,46,"Window mode",20,Mist);
            Caption(x+590,top,325,46,Screen.fullScreen?"Borderless fullscreen":"Windowed",19,Gold,true);
            Choice(Item.ShowFps,x,top+51,932,46,"Show FPS",20,Mist);
            Caption(x+590,top+51,325,46,showFps?"On":"Off",19,Gold,true);
            top+=102;
        }
        for(int row=start;row<end+(section==4?2:0);row++,top+=section==0?44:49){
            int i=row==end?(int)Pref.Resolution:row>end?(int)Pref.Scale:row;
            var o=options[i]; int v=values[i];
            string value=o.labels!=null?o.labels[v]:o.max==1?(v==1?"On":"Off"):v+(i==0?"°":"%");
            if(i==(int)Pref.Limit && On(Pref.Sync)) value+="  (VSync active)";
            float height=section==0?40:45;
            Fill(x,top+height,932,1,new Color(1,1,1,.14f));
            bool hot=Hot(Item.Option,x,top,932,height,i);
            Caption(x+18,top,480,height,o.title,20,hot?Color.white:Mist);
            Caption(x+590,top,325,height,"<     "+value+"     >",19,Gold,true);
        }
        if(section!=0) Caption(x+216,y+545,716,55,"Click to cycle     /     Up and down to select     /     Left and right to adjust",17,Mist);
    }
}

public sealed partial class WatchView
{
    float effectsGain=1,windVolume=1;
    public void SetMix(float effects,float wind)
    {
        effectsGain=effects;
        windVolume=wind;
        sound.volume=effects;
        if(nearby!=null) foreach(var source in nearby) source.volume=effects;
        if(ambience) ambience.volume=AmbienceLevel*wind;
    }
}
