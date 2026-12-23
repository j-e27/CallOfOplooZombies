using UnityEngine;
using UnityEngine.Rendering.Universal;

public partial class VillageWalk
{
    enum Pref { Fov, Ads, Invert, Aim, Sprint, Sync, Limit, Shadows, Master, Music, Effects, Wind, Menu, Scale, Resolution, Vision, Crosshair, Hits }
    readonly int[] values=new int[18];
    static readonly (string title,int min,int max,int step,int initial,string[] labels,string help)[] options={
        ("Field of view",50,105,5,0,null,"How much of the scene you see. A wider view shows more to the sides but makes everything look smaller."),
        ("Aiming speed",25,150,5,80,null,"Mouse speed while you aim down sights, compared with your normal mouse speed."),
        ("Invert vertical look",0,1,1,0,null,"Moving the mouse up looks down, like a flight stick."),
        ("Aim down sights",0,1,1,0,new[]{"Hold","Toggle"},"Hold aims while the button is down. Toggle switches with each press."),
        ("Sprint",0,1,1,0,new[]{"Hold","Toggle"},"Hold sprints while the key is down. Toggle switches with each press."),
        ("Vertical sync",0,1,1,0,null,"Matches the game to your monitor to stop tearing. It replaces the frame rate limit and can add a little input delay."),
        ("Frame rate limit",0,5,1,4,new[]{"Unlimited","30","60","120","144","240"},"A lower limit keeps the PC cooler and quieter."),
        ("Shadow distance",0,3,1,3,new[]{"Off","Short","Medium","Full"},"How far away shadows are drawn. Lower this first if the game runs slowly."),
        ("Master volume",0,100,10,100,null,"Volume of everything in the game."),
        ("Music",0,100,10,80,null,"The score, in the menus and during the night."),
        ("Effects",0,100,10,100,null,"Guns, zombies, footsteps and everything else that happens around you."),
        ("Wind and rain",0,100,10,100,null,"The wind, rain and night sounds of the village."),
        ("Menu sounds",0,100,10,50,null,"Clicks in the menus."),
        ("HUD size",80,120,5,100,null,"Size of the points, ammo, round and other information during a match."),
        ("Render scale",60,120,10,100,null,"Resolution of the 3D scene. Below 100% runs faster but looks softer. Text stays sharp."),
        ("Colours",0,2,1,0,Theme.Schemes,"Changes the colours for danger, points and teammates so they are easier to tell apart if you are colour-blind."),
        ("Crosshair colour",0,4,1,0,Theme.CrosshairNames,"Pick the one you see best against the dark village."),
        ("Show where hits come from",0,1,1,1,null,"A curved mark around the crosshair points to the zombie that hit you.")
    };
    // Rows on each settings page. Mouse sensitivity, window mode and FPS have their own storage.
    const int LookRow=-1,WindowRow=-2,FpsRow=-3;
    static readonly int[][] pages={
        new[]{LookRow,(int)Pref.Ads,(int)Pref.Fov,(int)Pref.Aim,(int)Pref.Sprint,(int)Pref.Invert},
        new int[0],
        new[]{WindowRow,(int)Pref.Resolution,(int)Pref.Shadows,(int)Pref.Limit,(int)Pref.Sync,FpsRow},
        new[]{(int)Pref.Master,(int)Pref.Music,(int)Pref.Effects,(int)Pref.Wind,(int)Pref.Menu},
        new[]{(int)Pref.Scale,(int)Pref.Vision,(int)Pref.Crosshair,(int)Pref.Hits}};
    static bool Ranged(int i)=>options[i].labels==null && options[i].max>1;
    bool toggledAim,toggledSprint;
    int Value(Pref p)=>values[(int)p];
    bool On(Pref p)=>Value(p)!=0;
    AudioClip click,hover;
    float initialFov,initialShadow,initialScale;
    void ResetOptions(int section)
    {
        foreach(int i in pages[section])
        {
            if(i==FpsRow && showFps) ToggleShowFps();
            if(i<0) continue;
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
        click=Resources.Load<AudioClip>("Audio/ui_select_1");
        hover=Resources.Load<AudioClip>("Audio/ui_move_1");
        BuildMusic();
    }
    void ApplyOptions()
    {
        normalFov=Value(Pref.Fov);
        Theme.Scheme=Value(Pref.Vision);
        Theme.CrosshairTint=Value(Pref.Crosshair);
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
        // Sliders stop at their ends; short lists wrap around.
        StoreOption(i,Ranged(i)?Mathf.Clamp(n,o.min,o.max):n>o.max?o.min:n<o.min?o.max:n);
        PlayerPrefs.Save();
    }
    void SlideOption(int i,float t)
    {
        var o=options[i];
        int n=o.min+Mathf.RoundToInt(Mathf.Clamp01(t)*(o.max-o.min)/o.step)*o.step;
        if(n!=values[i]) StoreOption(i,n);
    }
    void StoreOption(int i,int value)
    {
        values[i]=value;
        PlayerPrefs.SetInt("Oploo.UI."+(Pref)i,value);
        ApplyOptions();
    }

    void OptionsPage(float x,float y,float pw)
    {
        const float Row=56,Control=TrackWidth+92;
        float help=Mathf.Max(270,pw*.3f),width=pw-help-24;
        trackLeft=x+width-24-Control;
        overlay.Round(x,y,width,450,12,Theme.Panel);
        int shown=int.MinValue;
        float top=y+12;
        foreach(int i in pages[tab])
        {
            bool over=i==LookRow?Hot(Item.Slider,x+8,top,width-16,Row-4):i==WindowRow?Hot(Item.Fullscreen,x+8,top,width-16,Row-4):
                i==FpsRow?Hot(Item.ShowFps,x+8,top,width-16,Row-4):Hot(Item.Option,x+8,top,width-16,Row-4,i);
            if(over){overlay.Round(x+8,top,width-16,Row-4,9,Theme.Fade(Theme.Sign,.85f));shown=i;}
            string title=i==LookRow?"Mouse sensitivity":i==WindowRow?"Fullscreen":i==FpsRow?"Show frame rate":options[i].title;
            Caption(x+24,top-1,width-Control-60,Row-4,title,20,Theme.Chalk);
            float cy=top+Row*.5f-2,right=x+width-24;
            if(i==LookRow) Slide(cy,Mathf.InverseLerp(2,30,sensitivity),sensitivity.ToString());
            else if(i==WindowRow) Switcher(right,cy,Screen.fullScreen);
            else if(i==FpsRow) Switcher(right,cy,showFps);
            else
            {
                var o=options[i];int v=values[i];
                if(Ranged(i)) Slide(cy,(v-o.min)/(float)(o.max-o.min),v+(i==0?"°":"%"));
                else if(o.labels==null) Switcher(right,cy,v==1);
                else
                {
                    bool idle=i==(int)Pref.Limit && On(Pref.Sync);
                    var tint=idle?Theme.Fade(Theme.Haze,.6f):Gold;
                    overlay.Arrow(trackLeft+10,cy,15,tint,true);
                    Caption(trackLeft+24,cy-22,Control-48,42,idle?"Set by vertical sync":o.labels[v],19,tint,true);
                    overlay.Arrow(right-10,cy,15,tint);
                }
            }
            top+=Row;
        }
        void Slide(float cy,float t,string value)
        {
            overlay.Round(trackLeft,cy-3,TrackWidth,6,3,Theme.Track);
            overlay.Round(trackLeft,cy-3,Mathf.Max(6,TrackWidth*t),6,3,Gold);
            overlay.Round(trackLeft+TrackWidth*t-9,cy-9,18,18,9,Theme.Chalk);
            overlay.Right(x+width-24,cy-22,42,value,21,Gold);
        }

        // The selected row explains itself here, so no setting needs guessing.
        float hx=x+width+24,hw=help-40;
        overlay.Round(hx,y,help,450,12,Theme.Panel);
        hx+=20;
        bool looks=tab==4;
        if(shown==int.MinValue)
            Caption(hx,y+14,hw,60,looks?"Preview":"Point at a setting to see what it does.",looks?23:19,looks?Theme.Chalk:Theme.Haze);
        else
        {
            string title=shown==LookRow?"Mouse sensitivity":shown==WindowRow?"Fullscreen":shown==FpsRow?"Show frame rate":options[shown].title;
            string text=shown==LookRow?"How far the view turns when you move the mouse.":
                shown==WindowRow?"Fills the whole screen without a border. F11 switches this at any time.":
                shown==FpsRow?"Shows frames per second in the top left corner.":options[shown].help;
            Caption(hx,y+14,hw,60,title,23,Theme.Chalk);
            Paragraph(hx,y+74,hw,text);
        }
        if(looks) ColourPreview(hx,y+(shown==int.MinValue?86:236),hw);
    }
    void Paragraph(float x,float y,float w,string text)=>overlay.Paragraph(x,y,w,150,text,19,Theme.Haze);

    // The real HUD colours, so the effect of a choice shows without starting a match.
    void ColourPreview(float x,float y,float w)
    {
        overlay.Round(x,y,w,98,9,new Color(.13f,.16f,.2f));
        overlay.Reticle(x+w*.5f,y+49,0,0,10,1,0);
        if(On(Pref.Hits)) overlay.HurtArc(x+w*.5f,y+49+66,0,.95f);
        Caption(x,y+106,w*.5f,28,"Danger",18,Theme.Danger);
        Caption(x+w*.5f,y+106,w*.5f,28,"1,500 points",18,Gold);
        float dot=(w-7*6)/8;
        for(int i=0;i<8;i++) overlay.Round(x+i*(dot+6),y+142,dot,16,5,Theme.Team[i]);
        Caption(x,y+162,w,26,"Teammates",17,Theme.Haze);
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
