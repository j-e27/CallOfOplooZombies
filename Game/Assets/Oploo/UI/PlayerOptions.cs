using UnityEngine;

public partial class VillageWalk
{
    enum Pref { Fov, Ads, Invert, Aim, Sprint, Sync, Limit, Quality, Master, Music, Effects, Wind, Menu, Scale, Hits, Tips, Base, Resolution, Filter, Dynamic, Floor, Shadows, Grass, Reflections, Edges, Textures, Crowd, Contrast, Motion, Voices, Ringing }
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
        ("Graphics quality",0,CustomQuality,1,2,new[]{"Very low","Low","Medium","High","Ultra","Custom"},"Choose a preset or select Custom to adjust individual settings on the right."),
        ("Master volume",0,100,10,50,null,"Volume of everything in the game."),
        ("Music",0,100,10,80,null,"The score, in the menus and during the night."),
        ("Effects",0,100,10,100,null,"Guns, zombies, footsteps and everything else that happens around you."),
        ("Wind and rain",0,100,10,100,null,"The wind, rain and night sounds of the village."),
        ("Menu sounds",0,100,10,50,null,"Clicks in the menus."),
        ("HUD size",80,120,5,100,null,"Size of the points, ammo, round and other information during a match."),
        ("Show where hits come from",0,1,1,1,null,"A curved mark around the crosshair points to the zombie that hit you."),
        ("Tips for new players",0,1,1,1,null,"Short tips during a match, each shown once. Turn this off and on to see them all again."),
        ("Base preset",0,GraphicsLevel.Highest,1,2,presets,"Settings marked Auto follow this preset. Your other choices stay fixed when you change the base."),
        ("Render resolution",0,9,1,0,new[]{"Inherit","480p","720p","50%","60%","70%","75%","80%","90%","100%"},"Fixed heights cap the scene. Percentages use the screen size. Text stays sharp."),
        ("Upscaling",0,1,1,0,new[]{"Bilinear","FSR 1"},"FSR 1 sharpens lower resolutions. Bilinear is cheaper. An inherited resolution keeps its own sharpening."),
        ("Dynamic resolution",0,6,1,0,new[]{"Off","30 FPS","45 FPS","60 FPS","90 FPS","120 FPS","144 FPS"},"Adjust resolution during combat when GPU time is available. Choose a target within your frame limit."),
        ("Minimum resolution",0,4,1,1,new[]{"480p","540p","720p","900p","1080p"},"Dynamic resolution stops here or at your chosen render resolution, whichever is lower."),
        ("Shadows",0,5,1,0,new[]{"Inherit","Off","Low","Medium","High","Ultra"},"Sun distance, shadow detail and nearby lamps. Very low uses a simplified shader without shadows."),
        ("Grass",0,4,1,0,new[]{"Inherit","Off","10 m","16 m","22 m"},"Distance around you where individual grass blades appear."),
        ("Reflections",0,3,1,0,new[]{"Inherit","Off","Probes","Probes + screen"},"Probes reflect the village. Screen reflections add visible objects. Use Low or higher for lit surfaces."),
        ("Edge smoothing",0,4,1,0,new[]{"Inherit","Off","2x MSAA","2x + SMAA","4x + SMAA"},"Smooth fine outlines and leaves. More samples cost GPU time."),
        ("Textures",0,2,1,0,new[]{"Inherit","Half","Full"},"Full textures show more detail up close and use more graphics memory."),
        ("Zombie detail",0,4,1,0,new[]{"Inherit","4 m","8 m","10 m","13 m"},"Distance for full model detail. Movement and hit detection stay the same."),
        ("High contrast HUD",0,1,1,0,null,"Darken the background behind ammo, points and the round tally in bright areas."),
        ("Camera movement",0,1,1,1,null,"Your view moves with your steps, landings, shots and hits. Turn this off if it makes you dizzy. Recoil stays the same."),
        ("Survivor voices",0,100,10,80,null,"What you and your squad call out, and your breath when you are tired or hurt."),
        ("Ringing ears",0,100,10,50,null,"The high tone after an explosion close to you. At zero only the dull sound remains.")
    };
    // Rows on each settings page. Mouse sensitivity, window mode and FPS have their own storage.
    const int LookRow=-1,WindowRow=-2,FpsRow=-3;
    static readonly int[][] pages={
        new[]{LookRow,(int)Pref.Ads,(int)Pref.Fov,(int)Pref.Aim,(int)Pref.Sprint,(int)Pref.Invert},
        new int[0],
        new[]{WindowRow,(int)Pref.Quality,(int)Pref.Limit,(int)Pref.Sync,FpsRow},
        new[]{(int)Pref.Master,(int)Pref.Music,(int)Pref.Effects,(int)Pref.Voices,(int)Pref.Ringing,(int)Pref.Wind,(int)Pref.Menu},
        new[]{(int)Pref.Scale,(int)Pref.Hits,(int)Pref.Tips,(int)Pref.Contrast,(int)Pref.Motion},
    };
    static readonly int[] graphicsRows={(int)Pref.Base,(int)Pref.Resolution,(int)Pref.Filter,(int)Pref.Dynamic,(int)Pref.Floor,(int)Pref.Shadows,
            (int)Pref.Reflections,(int)Pref.Grass,(int)Pref.Edges,(int)Pref.Textures,(int)Pref.Crowd};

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
        // A preset that renders fewer lines also brings the sharpening that goes with it.
        g.FSR=On(Pref.Filter) || res==0 && g.FSR;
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
            // Only this renderer can follow rays.
            if(g.ScreenReflections && !g.Plain) g.Renderer=0;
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
    void ResetCustomGraphics()
    {
        foreach(int i in graphicsRows)
        {
            if(i==(int)Pref.Base) continue;
            values[i]=options[i].initial;
            PlayerPrefs.DeleteKey("Oploo.UI."+(Pref)i);
        }
        StoreOption((int)Pref.Base,Value(Pref.Base));
        PlayerPrefs.Save();
    }
    // Approximate the first preset from memory, CPU threads and display load.
    // Graphics inside the processor count the computer's own memory as theirs, so their name decides.
    // 0 is a weak one, 1 one of the strong recent ones, -1 a card of its own.
    static int Integrated(string card)
    {
        bool Named(string pattern)=>System.Text.RegularExpressions.Regex.IsMatch(card,pattern,System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if(Named(@"Arc.*\b[AB]\d{2,3}M?\b")) return -1;
        if(Named(@"Iris.*Xe|Intel.*Arc|Radeon.*\b[6-9][4-9]0M\b")) return 1;
        return Named(@"Intel|Adreno|Basic Render|Basic Display|Radeon.*\b\d{3}M\b|Radeon.*(Vega|R[2-7]).*Graphics|Radeon(\(TM\))? Graphics")?0:-1;
    }
    static int InitialQuality(int video,int ram,int threads,int pixels,string card="")
    {
        int inside=Integrated(card);
        if(inside>=0) return inside==1 && ram>=10000?1:0;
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
        quality>0 && seconds>=10 && frames<40*seconds;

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
        if(Value(Pref.Quality)>0 && Value(Pref.Quality)!=CustomQuality) Ask(Item.LowerQuality);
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
                InitialQuality(SystemInfo.graphicsMemorySize,SystemInfo.systemMemorySize,SystemInfo.processorCount,Screen.width*Screen.height,SystemInfo.graphicsDeviceName);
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
        // The size of the picture depends on the level, without a graphics card.
        if(GraphicsLevel.Software && Screen.fullScreen) OpenDisplay();
        // The levels differ in how far one can see.
        if(baseFogEnd>0) ApplySparrowAtmosphere();
        AudioListener.volume=OplooSave.Silent?0:Value(Pref.Master)*.01f;
        watchView.SetMix(Value(Pref.Effects)*.01f,Value(Pref.Wind)*.01f);
        watchView.VoiceLevel=Value(Pref.Voices)*.0125f;
        watchView.RingLevel=Value(Pref.Ringing)*.01f;
    }
    static bool IsGraphics(int i)=>i>=(int)Pref.Base && i<=(int)Pref.Crowd;
    bool LockedShadows(int i)=>i==(int)Pref.Shadows && GraphicsLevel.All[Value(Pref.Base)].Plain;

    const float OptionWidth=TrackWidth+92;
    // Include the padding beside the left arrow. The row title still cycles forward.
    static int OptionDirection(float offset,float width=OptionWidth)=>offset>=-24 && offset<width*.5f?-1:1;
    const float DisplayControl=212;
    float graphicsLeft;
    int OptionClick(int i,float x)=>tab==DisplayTab?
        OptionDirection(x-(IsGraphics(i)?graphicsLeft:trackLeft),DisplayControl):OptionDirection(x-trackLeft);
    int NextOption(int i,int delta)
    {
        var o=options[i];
        int n=values[i]+delta*o.step;
        // Sliders stop at their ends; short lists wrap around.
        return Ranged(i)?Mathf.Clamp(n,o.min,o.max):n>o.max?o.min:n<o.min?o.max:n;
    }
    void AdjustOption(int i,int delta)
    {
        if(LockedShadows(i) || i==(int)Pref.Limit && On(Pref.Sync) || i==(int)Pref.Floor && !On(Pref.Dynamic)) return;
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
        if(IsGraphics(i) || (i==(int)Pref.Quality && value==CustomQuality))
        {
            savedGraphics=true;
            if(i!=(int)Pref.Base) PlayerPrefs.SetInt("Oploo.UI.Base",Value(Pref.Base));
            customGraphics=null;
            values[(int)Pref.Quality]=CustomQuality;
            PlayerPrefs.SetInt("Oploo.UI.Quality",CustomQuality);
        }
        if(i==(int)Pref.Quality || IsGraphics(i)){matchTime=0;matchFrames=0;}
        values[i]=value;
        PlayerPrefs.SetInt("Oploo.UI."+(Pref)i,value);
        ApplyOptions();
    }

    void OptionsPage(float x,float y,float pw)
    {
        float help=Mathf.Max(270,pw*.3f),width=pw-help-24;
        trackLeft=x+width-24-OptionWidth;
        overlay.Board(x,y,width,24+pages[tab].Length*56,Theme.Coal);
        int shown=OptionRows(pages[tab],x,y+12,width,56,OptionWidth,pages[tab][0]);
        float hx=x+width+24;
        overlay.Board(hx,y,help,tab==4?438:250,Theme.Coal);
        OptionHelp(shown,hx,y,help);
        if(tab==4) HudPreview(hx+20,y+220,help-40);
    }

    // Keep the Display controls in the same place when the preset changes.
    void DisplayPage(float x,float y,float pw)
    {
        const float gap=18,height=452;
        float width=(pw-gap)*.5f,right=x+width+gap;
        trackLeft=x+width-24-DisplayControl;
        graphicsLeft=right+width-24-DisplayControl;
        overlay.Board(x,y,width,284,Theme.Coal);
        int shown=OptionRows(pages[DisplayTab],x,y+12,width,52,DisplayControl,(int)Pref.Quality);
        overlay.Board(right,y,width,height,Theme.Coal);
        int quality=Value(Pref.Quality);
        bool custom=quality==CustomQuality;
        Caption(right+22,y+6,width-164,42,custom?"Custom graphics":presets[quality]+" preset",23,Theme.Chalk);
        Fill(right+20,y+50,width-40,1,Theme.Line);
        if(custom)
        {
            shown=OptionRows(graphicsRows,right,y+54,width,30,DisplayControl,shown);
            Choice(Item.ResetGraphics,right+width-118,y+8,100,34,"Reset");
        }
        else
        {
            int n=0;
            foreach(int i in graphicsRows)
            {
                if(options[i].labels[0]!="Inherit") continue;
                float top=y+59+39*n++;
                Caption(right+22,top,width*.5f,39,options[i].title,19,Theme.Haze);
                overlay.Right(right+width-22,top,39,PresetLabel(i,quality),19,Theme.Chalk);
            }
            Fill(right+20,y+340,width-40,1,Theme.Line);
            Choice(Item.Customize,right+20,y+359,width-40,48,"Custom",true);
        }
        overlay.Board(x,y+298,width,height-298,Theme.Coal);
        OptionHelp(shown,x,y+298,width,true);
    }

    static string PresetLabel(int i,int quality)
    {
        var g=GraphicsLevel.All[quality];
        return (Pref)i switch
        {
            Pref.Resolution=>Mathf.RoundToInt(g.Scale*100)+"%"+(g.Lines==int.MaxValue?"":" / "+g.Lines+"p"),
            Pref.Shadows=>g.Shadows==0?"Off":g.Name,
            Pref.Grass=>g.Grass==0?"Off":g.Grass+" m",
            Pref.Reflections=>!g.Reflections?"Off":g.ScreenReflections?"Probes + screen":"Probes",
            Pref.Edges=>g.Samples==1?"Off":g.Samples+"x"+(g.Smooth?" + SMAA":" MSAA"),
            Pref.Textures=>g.SmallTextures?"Half":"Full",
            Pref.Crowd=>g.Crowd+" m",
            _=>""
        };
    }

    static string OptionTitle(int i)=>i==LookRow?"Mouse sensitivity":i==WindowRow?"Fullscreen":i==FpsRow?"Show frame rate":options[i].title;
    void OptionHelp(int i,float x,float y,float width,bool compact=false)
    {
        string text=i==LookRow?"How far the view turns when you move the mouse.":
            i==WindowRow?"Fills the whole screen without a border. F11 switches this at any time.":
            i==FpsRow?"Shows frames per second in the top left corner.":options[i].help;
        Caption(x+20,y+12,width-40,compact?36:60,OptionTitle(i),compact?21:23,Theme.Chalk);
        overlay.Paragraph(x+20,y+(compact?52:74),width-40,compact?96:150,text,compact?18:19,Theme.Haze);
    }

    int OptionRows(int[] rows,float x,float top,float width,float row,float control,int shown)
    {
        float right=x+width-24,left=right-control;
        foreach(int i in rows)
        {
            if(rows==graphicsRows && (i==(int)Pref.Base || i==(int)Pref.Shadows || i==(int)Pref.Grass))
            {
                Caption(x+24,top,width-48,20,i==(int)Pref.Base?"RESOLUTION":i==(int)Pref.Shadows?"LIGHTING":"DETAIL",14,Gold);
                top+=21;
            }
            bool over=i==LookRow?Hot(Item.Slider,x+8,top,width-16,row-4):i==WindowRow?Hot(Item.Fullscreen,x+8,top,width-16,row-4):
                i==FpsRow?Hot(Item.ShowFps,x+8,top,width-16,row-4):Hot(Item.Option,x+8,top,width-16,row-4,i);
            if(over){overlay.Board(x+8,top,width-16,row-4,Theme.Slate);overlay.Frame(x+8,top,width-16,row-4,2,Theme.Chalk);shown=i;}
            Caption(x+24,top-1,width-control-54,row-4,OptionTitle(i),row<40?18:20,Theme.Chalk);
            float cy=top+row*.5f-2;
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
                    bool floor=i==(int)Pref.Floor && !On(Pref.Dynamic);
                    bool idle=LockedShadows(i) || i==(int)Pref.Limit && On(Pref.Sync) || floor;
                    string label=floor?"Dynamic off":LockedShadows(i)?"Off on Very low":idle?"VSync on":o.labels[v];
                    if(label=="Inherit") label="Auto · "+PresetLabel(i,Value(Pref.Base));
                    var tint=idle?Theme.Haze:Gold;
                    if(!idle) overlay.Arrow(left+10,cy,15,tint,true);
                    Caption(left+19,cy-21,control-38,42,label,row<40?17:19,tint,true);
                    if(!idle) overlay.Arrow(right-10,cy,15,tint);
                }
            }
            top+=row;
        }
        return shown;
        void Slide(float cy,float t,string value)
        {
            Fill(left,cy-3,TrackWidth,6,Theme.Slate);
            Fill(left,cy-3,Mathf.Max(6,TrackWidth*t),6,Gold);
            Knob(left+TrackWidth*t,cy);
            overlay.Right(right,cy-22,42,value,21,Gold);
        }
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
        if(On(Pref.Contrast)) overlay.Wash(x,y+128,w,72,Theme.Fade(Theme.Night,.9f),w*.42f,w*.58f,true);
        overlay.Reticle(cx,cy,0,0,7*scale,1,0);
        if(On(Pref.Hits)) overlay.HurtArc(cx,cy,0,.92f,.44f*scale);
        if(On(Pref.Tips)) Caption(x+10,y+8,w-20,28,"Shoot to earn points",Px(14),Theme.Haze);
        Caption(cx-84,cy+16,168,24,"Repair",Px(14),Theme.Chalk,true);
        overlay.Right(x+w-12,y+101,28,"1,250",Px(20),Gold);
        overlay.Right(x+w-12,y+131,30,"8 / 80",Px(23),Theme.Chalk);
        overlay.PerkIcon(NightOverlay.GrenadeIcon,x+w-23,y+175,21*scale,Theme.Good);
        overlay.PerkIcon(NightOverlay.LureIcon,x+w-53,y+175,21*scale,Theme.Haze);
        overlay.Tally(x+12,y+139,3,scale*.33f);
        Fill(x+12,y+178,72*scale,5,Theme.Slate);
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
