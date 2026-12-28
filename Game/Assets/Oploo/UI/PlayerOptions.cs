using UnityEngine;

public partial class VillageWalk
{
    enum Pref { Fov, Ads, Invert, Aim, Sprint, Sync, Limit, Quality, Master, Music, Effects, Wind, Menu, Scale, Hits, Tips, Base, Resolution, Filter, Dynamic, Floor, Shadows, Grass, Reflections, Edges, Textures, Crowd }
    readonly int[] values=new int[options.Length];
    static int CustomQuality=>GraphicsLevel.All.Length;
    static readonly string[] presets=System.Array.ConvertAll(GraphicsLevel.All,level=>level.Name);
    static readonly int[] targetsFPS={0,30,45,60,90,120,144};
    static readonly int[] minimumLines={480,540,720,900,1080};
    GraphicsLevel customGraphics;
    bool savedGraphics;
    static readonly (string title,int min,int max,int step,int initial,string[] labels,string help)[] options={
        ("Field of view",50,105,5,60,null,"How much of the scene you see. A wider view shows more to the sides but makes everything look smaller."),
        ("Aiming speed",25,150,5,50,null,"Mouse speed while you aim down sights, compared with your normal mouse speed."),
        ("Invert vertical look",0,1,1,0,null,"Moving the mouse up looks down, like a flight stick."),
        ("Aim down sights",0,1,1,0,new[]{"Hold","Toggle"},"Hold aims while the button is down. Toggle switches with each press."),
        ("Sprint",0,1,1,0,new[]{"Hold","Toggle"},"Hold sprints while the key is down. Toggle switches with each press."),
        ("Vertical sync",0,1,1,0,null,"Matches the game to your monitor to stop tearing. It replaces the frame rate limit and can add a little input delay."),
        ("Frame rate limit",0,5,1,4,new[]{"Unlimited","30","60","120","144","240"},"A lower limit keeps the PC cooler and quieter."),
        ("Graphics quality",0,CustomQuality,1,2,new[]{"Very low","Low","Medium","High","Ultra","Custom"},"Choose a preset or your saved Custom setup. Edit it under Custom graphics."),
        ("Master volume",0,100,10,50,null,"Volume of everything in the game."),
        ("Music",0,100,10,80,null,"The score, in the menus and during the night."),
        ("Effects",0,100,10,100,null,"Guns, zombies, footsteps and everything else that happens around you."),
        ("Wind and rain",0,100,10,100,null,"The wind, rain and night sounds of the village."),
        ("Menu sounds",0,100,10,50,null,"Clicks in the menus."),
        ("HUD size",80,120,5,100,null,"Size of the points, ammo, round and other information during a match."),
        ("Show where hits come from",0,1,1,1,null,"A curved mark around the crosshair points to the zombie that hit you."),
        ("Tips for new players",0,1,1,1,null,"Short tips during a match, each shown once. Turn this off and on to see them all again."),
        ("Base preset",0,GraphicsLevel.Highest,1,2,presets,"Editing here activates Custom. Base supplies every setting marked Inherit. Your five presets stay unchanged."),
        ("Render resolution",0,9,1,0,new[]{"Inherit","480p","720p","50%","60%","70%","75%","80%","90%","100%"},"Fixed heights cap the scene. Percentages use the screen size. Text stays sharp."),
        ("Upscaling",0,1,1,0,new[]{"Bilinear","FSR 1"},"FSR 1 sharpens lower resolutions where supported. Bilinear is cheaper."),
        ("Dynamic resolution",0,6,1,0,new[]{"Off","30 FPS","45 FPS","60 FPS","90 FPS","120 FPS","144 FPS"},"Adjust resolution during combat when GPU time is available. Choose a target within your frame limit."),
        ("Minimum resolution",0,4,1,1,new[]{"480p","540p","720p","900p","1080p"},"Dynamic resolution stops here or at your chosen render resolution, whichever is lower."),
        ("Shadows",0,5,1,0,new[]{"Inherit","Off","Low","Medium","High","Ultra"},"Sun distance, shadow detail and nearby lamps. Very low uses a simplified shader without shadows."),
        ("Grass",0,4,1,0,new[]{"Inherit","Off","10 m","16 m","22 m"},"Distance around you where individual grass blades appear."),
        ("Reflections",0,3,1,0,new[]{"Inherit","Off","Probes","Probes + screen"},"Probes reflect the village. Screen reflections add visible objects. Use Low or higher for lit surfaces."),
        ("Edge smoothing",0,4,1,0,new[]{"Inherit","Off","2x MSAA","2x + SMAA","4x + SMAA"},"Smooth fine outlines and leaves. More samples cost GPU time."),
        ("Textures",0,2,1,0,new[]{"Inherit","Half","Full"},"Full textures show more detail up close and use more graphics memory."),
        ("Zombie detail",0,4,1,0,new[]{"Inherit","4 m","8 m","10 m","13 m"},"Distance for full model detail. Movement and hit detection stay the same.")
    };
    // Rows on each settings page. Mouse sensitivity, window mode and FPS have their own storage.
    const int LookRow=-1,WindowRow=-2,FpsRow=-3;
    static readonly int[][] pages={
        new[]{LookRow,(int)Pref.Ads,(int)Pref.Fov,(int)Pref.Aim,(int)Pref.Sprint,(int)Pref.Invert},
        new int[0],
        new[]{WindowRow,(int)Pref.Quality,(int)Pref.Limit,(int)Pref.Sync,FpsRow},
        new[]{(int)Pref.Master,(int)Pref.Music,(int)Pref.Effects,(int)Pref.Wind,(int)Pref.Menu},
        new[]{(int)Pref.Scale,(int)Pref.Hits,(int)Pref.Tips},
        new[]{(int)Pref.Base,(int)Pref.Resolution,(int)Pref.Filter,(int)Pref.Dynamic,(int)Pref.Floor,(int)Pref.Shadows,
            (int)Pref.Grass,(int)Pref.Reflections,(int)Pref.Edges,(int)Pref.Textures,(int)Pref.Crowd}};

    GraphicsLevel CustomGraphics()
    {
        var g=GraphicsLevel.All[Value(Pref.Base)].Copy();
        g.Name="Custom";
        int res=Value(Pref.Resolution);
        if(res!=0)
        {
            g.Lines=res==1?480:res==2?720:int.MaxValue;
            g.Scale=new[]{1f,1,1,.5f,.6f,.7f,.75f,.8f,.9f,1}[res];
        }
        g.FSR=On(Pref.Filter);
        g.TargetFPS=targetsFPS[Value(Pref.Dynamic)];
        g.MinimumLines=minimumLines[Value(Pref.Floor)];
        if(On(Pref.Shadows) && !g.Plain)
        {
            var s=GraphicsLevel.All[Value(Pref.Shadows)-1];
            g.Shadows=s.Shadows;
            g.Cascades=s.Cascades;
            g.ShadowMap=s.ShadowMap;
            g.Lamps=s.Lamps;
        }
        if(On(Pref.Grass)) g.Grass=new[]{0,0,10,16,22}[Value(Pref.Grass)];
        if(On(Pref.Reflections))
        {
            g.Reflections=Value(Pref.Reflections)>=2;
            g.ScreenReflections=Value(Pref.Reflections)==3;
            g.Mirrors=g.Reflections;
        }
        if(On(Pref.Edges))
        {
            g.Samples=new[]{1,1,2,2,4}[Value(Pref.Edges)];
            g.Smooth=Value(Pref.Edges)>=3;
        }
        if(On(Pref.Textures)) g.SmallTextures=Value(Pref.Textures)==1;
        if(On(Pref.Crowd)) g.Crowd=new[]{0,4,8,10,13}[Value(Pref.Crowd)];
        return g;
    }
    static bool Ranged(int i)=>options[i].labels==null && options[i].max>1;
    // The look sliders rest in the middle. Each half is spread evenly over its own side.
    static float OnTrack(int value,int min,float middle,int max)
        =>value<=middle?.5f*Mathf.InverseLerp(min,middle,value):.5f+.5f*Mathf.InverseLerp(middle,max,value);
    static float OffTrack(float t,int min,float middle,int max)
        =>t<.5f?Mathf.Lerp(min,middle,t*2):Mathf.Lerp(middle,max,t*2-1);
    static float Halfway(int i)=>i==(int)Pref.Fov || i==(int)Pref.Ads?options[i].initial:(options[i].min+options[i].max)*.5f;
    bool toggledAim,toggledSprint;
    int Value(Pref p)=>values[(int)p];
    bool On(Pref p)=>Value(p)!=0;
    AudioClip click,hover;
    void ResetOptions(int section)
    {
        customGraphics=null;
        if(section==5) savedGraphics=false;
        foreach(int i in pages[section])
        {
            if(i==FpsRow && showFps) ToggleShowFps();
            if(i<0) continue;
            values[i]=options[i].initial;
            if(i==(int)Pref.Quality) PlayerPrefs.SetInt("Oploo.UI.Quality",values[i]);
            else PlayerPrefs.DeleteKey("Oploo.UI."+(Pref)i);
        }
        if(!savedGraphics && Value(Pref.Quality)!=CustomQuality) values[(int)Pref.Base]=Value(Pref.Quality);
        PlayerPrefs.Save();
        ApplyOptions();
    }
    // Approximate the first preset from memory, CPU threads and display load.
    static int InitialQuality(int video,int ram,int threads,int pixels)
    {
        if(video<=0 || ram<=0 || threads<=0) return 2;
        if(video<1500 || ram<6000) return 0;
        if(video<3500 || ram<10000 || threads<4) return 1;
        int tier=video>=11000 && ram>=15000 && threads>=12?4:
            video>=6500 && ram>=15000 && threads>=8?3:2;
        return pixels>5000000?tier-1:tier;
    }

    int matchFrames,slowFps;
    float matchTime;
    bool performancePending;
    static bool RecommendLower(int quality,int frames,float seconds)=>
        quality>1 && seconds>=10 && frames<40*seconds;

    void FinishPerformance()
    {
        if(Value(Pref.Quality)!=CustomQuality && RecommendLower(Value(Pref.Quality),matchFrames,matchTime))
        {
            slowFps=Mathf.FloorToInt(matchFrames/matchTime);
            performancePending=true;
        }
        matchFrames=0;
        matchTime=0;
    }

    void TrackPerformance()
    {
        if(OplooSave.Scripted || Application.isBatchMode) return;
        if(mode==Mode.Survive && !watch.Finished)
        {
            if(Application.isFocused && !paused && !squadMenu && !map.Visible && !watch.Waiting &&
               !watch.Out && Time.unscaledDeltaTime>0 && Time.unscaledDeltaTime<1)
            {
                GraphicsLevel.Adapt(view);
                matchTime+=Time.unscaledDeltaTime;
                matchFrames++;
            }
            return;
        }
        if(mode==Mode.Survive && matchFrames>0) FinishPerformance();
        if(!performancePending || chatting || party.Migrating || party.busy || page!=Page.Home && page!=Page.Party) return;
        performancePending=false;
        if(Value(Pref.Quality)>1 && Value(Pref.Quality)!=CustomQuality) Ask(Item.LowerQuality);
    }

    void LoadOptions()
    {
        for(int i=0;i<values.Length;i++){
            var o=options[i];
            values[i]=Mathf.Clamp(Application.isBatchMode?o.initial:PlayerPrefs.GetInt("Oploo.UI."+(Pref)i,o.initial),o.min,o.max);
        }
        int asked=GraphicsLevel.Asked;
        if(Application.isBatchMode && asked<0) asked=GraphicsLevel.Highest;
        if(asked>=0) values[(int)Pref.Quality]=asked;
        else if(!OplooSave.Scripted && !PlayerPrefs.HasKey("Oploo.UI.Quality"))
        {
            int preset=System.IO.File.Exists(OplooSave.RealPath)?options[(int)Pref.Quality].initial:
                InitialQuality(SystemInfo.graphicsMemorySize,SystemInfo.systemMemorySize,SystemInfo.processorCount,Screen.width*Screen.height);
            values[(int)Pref.Quality]=preset;
            PlayerPrefs.SetInt("Oploo.UI.Quality",preset);
            PlayerPrefs.Save();
        }
        savedGraphics=!Application.isBatchMode && PlayerPrefs.HasKey("Oploo.UI.Base");
        if(!savedGraphics && Value(Pref.Quality)!=CustomQuality) values[(int)Pref.Base]=Value(Pref.Quality);
        if(Application.isBatchMode)
        {
            GraphicsLevel.Use(Value(Pref.Quality),view);
            if(baseFogEnd>0) ApplySparrowAtmosphere();
            return;
        }
        LoadGuide();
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
        QualitySettings.vSyncCount=Value(Pref.Sync);
        Application.targetFrameRate=new[]{-1,30,60,120,144,240}[Value(Pref.Limit)];
        if(Value(Pref.Quality)==CustomQuality) GraphicsLevel.Use(customGraphics??=CustomGraphics(),view);
        else GraphicsLevel.Use(Value(Pref.Quality),view);
        // The levels differ in how far one can see.
        if(baseFogEnd>0) ApplySparrowAtmosphere();
        AudioListener.volume=OplooSave.Silent?0:Value(Pref.Master)*.01f;
        watchView.SetMix(Value(Pref.Effects)*.01f,Value(Pref.Wind)*.01f);
    }
    bool LockedShadows(int i)=>i==(int)Pref.Shadows && GraphicsLevel.All[Value(Pref.Base)].Plain;

    const float OptionWidth=TrackWidth+92;
    // Include the padding beside the left arrow. The row title still cycles forward.
    static int OptionDirection(float offset)=>offset>=-24 && offset<OptionWidth*.5f?-1:1;
    int NextOption(int i,int delta)
    {
        var o=options[i];
        int n=values[i]+delta*o.step;
        // Sliders stop at their ends; short lists wrap around.
        return Ranged(i)?Mathf.Clamp(n,o.min,o.max):n>o.max?o.min:n<o.min?o.max:n;
    }
    void AdjustOption(int i,int delta)
    {
        if(LockedShadows(i) || i==(int)Pref.Limit && On(Pref.Sync)) return;
        StoreOption(i,NextOption(i,delta));
        if(i==(int)Pref.Tips && On(Pref.Tips)) RestartGuide();
        PlayerPrefs.Save();
    }
    void SlideOption(int i,float t)
    {
        var o=options[i];
        int n=Mathf.RoundToInt(OffTrack(t,o.min,Halfway(i),o.max)/o.step)*o.step;
        if(n!=values[i]) StoreOption(i,n);
    }
    void StoreOption(int i,int value)
    {
        if(i==(int)Pref.Quality && value!=CustomQuality && !savedGraphics)
        {
            values[(int)Pref.Base]=value;
            customGraphics=null;
        }
        if(i>=(int)Pref.Base || (i==(int)Pref.Quality && value==CustomQuality))
        {
            savedGraphics=true;
            if(i!=(int)Pref.Base) PlayerPrefs.SetInt("Oploo.UI.Base",Value(Pref.Base));
            customGraphics=null;
            values[(int)Pref.Quality]=CustomQuality;
            PlayerPrefs.SetInt("Oploo.UI.Quality",CustomQuality);
        }
        if(i==(int)Pref.Quality || i>=(int)Pref.Base){matchTime=0;matchFrames=0;}
        values[i]=value;
        PlayerPrefs.SetInt("Oploo.UI."+(Pref)i,value);
        ApplyOptions();
    }

    void OptionsPage(float x,float y,float pw)
    {
        float Row=tab==5?39:56;
        float help=Mathf.Max(270,pw*.3f),width=pw-help-24;
        trackLeft=x+width-24-OptionWidth;
        overlay.Board(x,y,width,24+pages[tab].Length*Row,Theme.Panel);
        int shown=int.MinValue;
        float top=y+12;
        foreach(int i in pages[tab])
        {
            bool over=i==LookRow?Hot(Item.Slider,x+8,top,width-16,Row-4):i==WindowRow?Hot(Item.Fullscreen,x+8,top,width-16,Row-4):
                i==FpsRow?Hot(Item.ShowFps,x+8,top,width-16,Row-4):Hot(Item.Option,x+8,top,width-16,Row-4,i);
            if(over){overlay.Board(x+8,top,width-16,Row-4,Theme.Fade(Theme.Sign,.85f));shown=i;}
            string title=i==LookRow?"Mouse sensitivity":i==WindowRow?"Fullscreen":i==FpsRow?"Show frame rate":options[i].title;
            Caption(x+24,top-1,width-OptionWidth-60,Row-4,title,20,Theme.Chalk);
            float cy=top+Row*.5f-2,right=x+width-24;
            if(i==LookRow) Slide(cy,OnTrack(sensitivity,LookMin,PlayerPrefsDefault,LookMax),sensitivity.ToString());
            else if(i==WindowRow) Switcher(right,cy,Screen.fullScreen);
            else if(i==FpsRow) Switcher(right,cy,showFps);
            else
            {
                var o=options[i];int v=values[i];
                if(Ranged(i)) Slide(cy,OnTrack(v,o.min,Halfway(i),o.max),v+(i==0?"°":"%"));
                else if(o.labels==null) Switcher(right,cy,v==1);
                else
                {
                    bool idle=LockedShadows(i) || i==(int)Pref.Limit && On(Pref.Sync);
                    string label=LockedShadows(i)?"Off on Very low":idle?"Set by vertical sync":o.labels[v];
                    var tint=idle?Theme.Fade(Theme.Haze,.6f):Gold;
                    overlay.Arrow(trackLeft+10,cy,15,tint,true);
                    Caption(trackLeft+24,cy-22,OptionWidth-48,42,label,19,tint,true);
                    overlay.Arrow(right-10,cy,15,tint);
                }
            }
            top+=Row;
        }
        void Slide(float cy,float t,string value)
        {
            Fill(trackLeft,cy-3,TrackWidth,6,Theme.Track);
            Fill(trackLeft,cy-3,Mathf.Max(6,TrackWidth*t),6,Gold);
            Knob(trackLeft+TrackWidth*t,cy);
            overlay.Right(x+width-24,cy-22,42,value,21,Gold);
        }

        // The selected row explains itself here, so no setting needs guessing.
        float hx=x+width+24,hw=help-40;
        overlay.Board(hx,y,help,tab==4?438:250,Theme.Panel);
        hx+=20;
        bool looks=tab==4;
        if(shown==int.MinValue) shown=pages[tab][0];
        {
            string title=shown==LookRow?"Mouse sensitivity":shown==WindowRow?"Fullscreen":shown==FpsRow?"Show frame rate":options[shown].title;
            string text=shown==LookRow?"How far the view turns when you move the mouse.":
                shown==WindowRow?"Fills the whole screen without a border. F11 switches this at any time.":
                shown==FpsRow?"Shows frames per second in the top left corner.":options[shown].help;
            Caption(hx,y+14,hw,60,title,23,Theme.Chalk);
            Paragraph(hx,y+74,hw,text);
        }
        if(tab==5)
        {
            overlay.Board(hx-20,y+262,help,140,Theme.Panel);
            Caption(hx,y+272,hw,36,"Using "+GraphicsLevel.Current.Name,21,Gold);
            Paragraph(hx,y+310,hw,"Edits activate Custom. Switch back to a preset in Display.");
        }
        if(looks) HudPreview(hx,y+220,hw);
    }
    void Paragraph(float x,float y,float w,string text)=>overlay.Paragraph(x,y,w,150,text,19,Theme.Haze);

    // The real crosshair and hit mark, so the choice shows without starting a match.
    void HudPreview(float x,float y,float w)
    {
        float scale=Value(Pref.Scale)*.01f;
        int Px(float size)=>Mathf.RoundToInt(size*scale);
        float cx=x+w*.5f,cy=y+94;
        Caption(x,y-38,w,30,"HUD preview",18,Theme.Haze);
        overlay.Board(x,y,w,194,new Color(.12f,.16f,.23f));
        overlay.Reticle(cx,cy,0,0,7*scale,1,0);
        if(On(Pref.Hits)) overlay.HurtArc(cx,cy,0,.92f,.44f*scale);
        if(On(Pref.Tips)) Caption(x+10,y+8,w-20,28,"Shoot to earn points",Px(14),Theme.Haze);
        Caption(cx-84,cy+16,168,24,"Repair",Px(14),Theme.Chalk,true);
        overlay.Right(x+w-12,y+101,28,"1,250",Px(20),Gold);
        overlay.Right(x+w-12,y+131,30,"8 / 80",Px(23),Theme.Chalk);
        overlay.PerkIcon(NightOverlay.GrenadeIcon,x+w-23,y+175,21*scale,Theme.Good);
        overlay.PerkIcon(NightOverlay.LureIcon,x+w-53,y+175,21*scale,Theme.Haze);
        overlay.Tally(x+12,y+139,3,scale*.33f);
        Fill(x+12,y+178,72*scale,5,Theme.Track);
        Fill(x+12,y+178,48*scale,5,Theme.Chalk);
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
