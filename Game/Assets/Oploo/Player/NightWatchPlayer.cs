using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public partial class VillageWalk
{
    enum Mode { Menu, Walk, Survive }
    Mode mode;
    NightWatch watch;
    WatchView watchView;
    double accumulated;
    bool paused;
    float normalFov,aimProgress,sprintBlend;
    Vector3 fovAnchor;
    float AimBlend=>Mathf.SmoothStep(0,1,aimProgress);
    // Camera feel only (never changes the aim vector): sprinting widens the lens a touch
    // and eases back when it drops; aiming gathers into the sights over .15 s.
    void AimView(bool held,float dt)
    {
        if(dt>0f && dt<.25f)
        {
            float speed=(transform.position-fovAnchor).magnitude/dt;
            bool sprint=mode==Mode.Survive && speed>4.8f && !held;
            sprintBlend=Mathf.MoveTowards(sprintBlend,sprint?1f:0f,dt/(sprint?.16f:.30f));
        }
        else sprintBlend=Mathf.MoveTowards(sprintBlend,0f,1f);
        fovAnchor=transform.position;
        aimProgress=Mathf.MoveTowards(aimProgress,held?1:0,dt/(watch?.AimTime??.15f));
        float ads=Mathf.SmoothStep(0f,1f,aimProgress);
        float kick=3.2f*Mathf.SmoothStep(0f,1f,sprintBlend)*(1f-ads);
        float zoom=normalFov*.68f;
        if(watch?.Current?.Class==NightWatch.WeaponClass.Sniper)
            zoom=2*Mathf.Rad2Deg*Mathf.Atan(Mathf.Tan(normalFov*Mathf.Deg2Rad*.5f)/4);
        view.fieldOfView=Mathf.Lerp(normalFov+kick,zoom,ads);
    }
    const float TickTime=1f/60;

    void Switch(Mode destination)
    {
        map.Show(false);
        squadMenu=toggledAim=toggledSprint=false;
        ResetFocus();
        watchView.Hide();
        compactVillage.Set(destination==Mode.Survive);
        mode=destination;
        watchView.StartDistrict(mode==Mode.Survive);
        AimView(false,1);
        page=Page.Home;
        targets.Clear();
        listening=-1;
        hudPoints=hudRound=-1;
        hudPhase=NightWatch.Phase.Break;
        pointsPulseAt=bannerAt=-99f;
        hudCleared=-1;
        lastHudHit=0f;
        hitAt=killAt=-99f;
        hitHead=killHead=false;
        hideLabels=paused=false;
        fireRequested=reloadRequested=meleeRequested=false;
        accumulated=0;
        fallSpeed=stride=0;
        view.nearClipPlane=.045f;
        pitch=mode==Mode.Survive?3:9;
        yaw=mode==Mode.Survive?-90:90;
        low=false;
        diveTime=0;
        body.enabled=false;
        body.height=1.84f;
        body.center=Vector3.up*.92f;
        transform.SetPositionAndRotation(start,Quaternion.Euler(0,yaw,0));
        body.enabled=true;
        foreach(var joint in limbs) joint.localRotation=Quaternion.identity;
        SetLight(mode!=Mode.Walk);
        Cursor.lockState=mode==Mode.Menu?CursorLockMode.None:CursorLockMode.Locked;
        if(mode==Mode.Survive)
        {
            watch??=new NightWatch(new HousePaths());
            watch.SceneryHit=watchView.HitFairProp;
            watch.Explosion=watchView.BlastAt;
            watch.FleshHit=watchView.BloodAt;
            watch.Players=party.playing?party.people.Count:1;
            watch.UnlimitedMoney=unlimitedMoney && !party.playing;
            // Round one has no buying window, but it opens with the starting points too.
            watch.Reset(startingRound,preRound || startingRound<=1);
            stamina=1;
            exhausted=false;
            watch.RefreshRoutes();
            runSeconds=0;
            runRecorded=false;
            watchView.Draw(watch);
        }
    }

    float runSeconds;
    bool runRecorded,personalBest;
    int lastRunKills,lastRunPoints,lastRunHeadshots;
    float lastRunSeconds;
    void RecordRun()
    {
        personalBest=watch.Round>OplooSave.Current.highestRound;
        lastRunKills=watch.Cleared;
        lastRunPoints=watch.Points;
        lastRunHeadshots=watch.Headshots;
        lastRunSeconds=runSeconds;
        var tallies=new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<NightWatch.Gear,int>>(watch.RunWeaponKills);
        tallies.Sort((a,b)=>a.Value!=b.Value?b.Value.CompareTo(a.Value):string.CompareOrdinal(a.Key.Key,b.Key.Key));
        string[] keys=new string[tallies.Count],names=new string[tallies.Count];
        long[] counts=new long[tallies.Count];
        for(int i=0;i<tallies.Count;i++)
        {
            keys[i]=tallies[i].Key.Key;
            names[i]=tallies[i].Key.Name;
            counts[i]=tallies[i].Value;
        }
        OplooSave.RecordRun(watch.Round,watch.Points,watch.Cleared,watch.Headshots,runSeconds,keys,names,counts);
    }

    void SetPaused(bool value,bool chart=false)
    {
        paused=value;
        toggledAim=toggledSprint=false;
        ResetFocus();
        page=Page.Home;
        targets.Clear();
        fireRequested=reloadRequested=meleeRequested=false;
        AimView(false,1);
        if(mode==Mode.Survive) watchView.Draw(watch);
        map.Show(value && chart,mode==Mode.Survive?watch:null);
        if(chart) map.CloseKey(KeyName(Bind.Map));
        Cursor.lockState=value?CursorLockMode.None:CursorLockMode.Locked;
    }

    bool HandleMode(Keyboard key)
    {
        if(party.playing)
        {
            if(squadMenu || key.escapeKey.wasPressedThisFrame || Gamepad.current?.startButton.wasPressedThisFrame==true){
                if(!squadMenu){
                    squadMenu=true;
                    squadButtons=0;
                    toggledAim=toggledSprint=meleeRequested=false;
                    ResetFocus();
                    Cursor.lockState=CursorLockMode.None;
                } else MenuInput(key);
                if(party.playing && !watch.Finished) SquadFrame(false,false,false,0);
                return true;
            }
            if(watch.Finished){MenuInput(key);return true;}
            return false;
        }
        if(map.Visible)
        {
            if(map.CloseClicked(Mouse.current.position.ReadValue(),Mouse.current.leftButton.wasPressedThisFrame) ||
               key.escapeKey.wasPressedThisFrame || Control(Bind.Map).wasPressedThisFrame)
            {
                SetPaused(false);
                suppressClick=true;
            }
            return true;
        }
        if(mode==Mode.Menu || paused || (mode==Mode.Survive && watch.Finished))
        {
            MenuInput(key);
            return true;
        }
        if(key.tabKey.wasPressedThisFrame){
            if(mode==Mode.Menu || mode==Mode.Walk) Switch(Mode.Menu);
            return true;
        }
        if(Gamepad.current?.startButton.wasPressedThisFrame==true){SetPaused(true);return true;}
        if(key.escapeKey.wasPressedThisFrame || Control(Bind.Map).wasPressedThisFrame)
        {
            SetPaused(true,!key.escapeKey.wasPressedThisFrame);
            return true;
        }
        return false;
    }

    bool fireRequested,reloadRequested,meleeRequested;
    void Advance(bool fire,bool reload,bool aim)
    {
        if(fire && watch.Ammo==0 && watch.Reserve==0 && watch.Reload<=0 && !watch.Out) watchView.DryFire();
        if(party.playing){SquadFrame(fire,reload,aim);return;}
        if((Control(Bind.Swap).wasPressedThisFrame || Mouse.current!=null && Mouse.current.scroll.ReadValue().y!=0) && watch.Swap())
            fireRequested=reloadRequested=meleeRequested=false;
        Interact();
        fireRequested|=fire;
        bool held=watch.Automatic && Control(Bind.Fire).isPressed;
        var direction=Quaternion.Euler(pitch,yaw,0)*Vector3.forward;
        watch.EquipmentInput(Control(Bind.Frag).wasPressedThisFrame,Control(Bind.Frag).isPressed,Control(Bind.Decoy).wasPressedThisFrame,
            transform.position,watch.Recoiled(direction));
        reloadRequested|=reload;
        meleeRequested|=Control(Bind.Melee).wasPressedThisFrame;
        int ticks=NightWatch.FrameTicks(ref accumulated,Time.deltaTime);
        if(!watch.Finished) runSeconds+=Mathf.Min(.15f,Time.deltaTime);
        while(ticks-->0)
        {
            watch.Tick(TickTime,transform.position,direction,fireRequested,reloadRequested,meleeRequested,aim,held);
            if(watch.RespawnPending)
            {
                body.enabled=false;
                transform.position=start;
                body.enabled=true;
                fallSpeed=0;
                watch.RespawnPending=false;
            }
            fireRequested=reloadRequested=meleeRequested=false;
        }
        if(watch.Finished && !runRecorded)
        {
            runRecorded=true;
            RecordRun();
        }
        FadeRoundLight(Time.deltaTime);
        AimView(aim && watch.MeleeTime<=0 && watch.Reload<=0 && !watch.Finished,watch.Finished?1:Time.deltaTime);
        watchView.Draw(watch,AimBlend);
        if(watch.Finished) Cursor.lockState=CursorLockMode.None;
    }

    static readonly Color Ink=new(.046f,.039f,.034f,.88f);
    static readonly Color Gold=new(1,.69f,.32f);
    static readonly Color Ember=new(.96f,.245f,.114f);
    static readonly Color Mist=new(.91f,.86f,.76f);
    NightOverlay overlay;
    int hudPoints=-1,hudRound=-1,hudCleared=-1;
    float pointsPulseAt=-99f,bannerAt=-99f;
    float lastHudHit,hitAt=-99f,killAt=-99f;
    bool hitHead,killHead;
    NightWatch.Phase hudPhase=NightWatch.Phase.Break;

    // Visual-only low-health heartbeat: a silent two-beat "lub-dub" at ~88 bpm. No audio.
    static float Heartbeat(float now)
    {
        const float Beat=60f/88f;
        float p=now/Beat;
        p-=Mathf.Floor(p);
        float lub=Mathf.Exp(-Mathf.Pow((p-.10f)/.055f,2f));
        float dub=Mathf.Exp(-Mathf.Pow((p-.27f)/.07f,2f));
        return Mathf.Clamp01(lub+.55f*dub);
    }
    void Fill(float x,float y,float width,float height,Color colour)
        =>overlay.Panel(x,y,width,height,colour);
    void Caption(float x,float y,float w,float h,string label,int size,Color colour,bool centre=false)
        =>overlay.Label(x,y,w,h,label,size,colour,centre);

    // Optional frame-rate readout (Settings > Display). Smoothed so the number stays
    // readable while frame times jitter.
    float fpsSmooth;
    void TrackFps()
    {
        float dt=Time.unscaledDeltaTime;
        if(dt<=0f || dt>=1f) return;
        float instant=1f/dt;
        fpsSmooth=fpsSmooth<=0f?instant:Mathf.Lerp(fpsSmooth,instant,1f-Mathf.Exp(-dt*4f));
    }
    void DrawFps()
    {
        if(fpsSmooth<=0f) return;
        Caption(44,82,130,24,$"{Mathf.RoundToInt(fpsSmooth)} FPS",15,new Color(Mist.r,Mist.g,Mist.b,.72f));
    }

    void WatchHud()
    {
        targets.Clear();
        overlay??=new NightOverlay();
        TrackFps();
        bool show=!map.Visible && (paused || mode!=Mode.Walk || !hideLabels);
        overlay.Begin(show);
        if(!show) return;
        float scale=Mathf.Min(view.pixelWidth/1080f,view.pixelHeight/800f);
        if(page!=focusPage){ResetFocus();focusPage=page;}
        bool gameplay=mode==Mode.Survive && !paused && !squadMenu && !watch.Finished && !watch.Out && Keyboard.current?.tabKey.isPressed!=true;
        if(gameplay) scale=Mathf.Min(scale*Value(Pref.Scale)*.01f,view.pixelWidth/1080f,view.pixelHeight/700f);
        overlay.Scale(scale);
        float w=view.pixelWidth/scale,h=view.pixelHeight/scale;
        if(mode==Mode.Walk && !paused)
        {
            overlay.Panel(24,22,438,53,Ink,true);
            Caption(44,22,417,53,WalkPlace(),19,Gold);
            if(showFps) DrawFps();
            overlay.Panel(24,h-70,988,48,Ink,true);
            Caption(40,h-70,953,48,$"Esc  Pause     {KeyName(Bind.Map)}  Map     {KeyName(Bind.Labels)}  Labels     {KeyName(Bind.Light)}  Light     {KeyName(Bind.Reload)}  Reset     Tab  Menu     F11  Fullscreen",16,Mist);
            overlay.End();
            return;
        }
        overlay.Panel(0,0,w,h,new Color(.028f,.012f,.008f,mode==Mode.Menu?.6f:.82f),false,true);
        if(page!=Page.Home)
        {
            DrawPage(w,h);
            ChatHud(w,h);
            overlay.End();
            return;
        }
        if(squadMenu){SquadMenu(w,h);overlay.End();return;}
        if(party.playing && (testScores || Keyboard.current?.tabKey.isPressed==true || watch.Finished || watch.Out))
        {
            if(watch.Out && !watch.Finished && Keyboard.current?.tabKey.isPressed!=true)
            {
                SquadHud(w,h);
                // Lift the chat above the spectator panel.
                ChatHud(w,h-160);
            }
            else Scoreboard(w,h);
            overlay.End();
            return;
        }
        if(mode==Mode.Menu || paused || watch.Finished)
        {
            bool menu=mode==Mode.Menu,walk=mode==Mode.Walk;
            float x=.074f*w,y=h*.5f-246;
            if(enabled) x-=16*Mathf.Pow(1-Mathf.Clamp01((Time.unscaledTime-menuAt)/.18f),2);
            if(!menu) Fill(0,0,w,h,new Color(.025f,.02f,.017f,.6f));
            overlay.Wash(0,0,w*.68f,h,new Color(.028f,.024f,.02f,.94f),w*.33f,w*.35f);
            Fill(x,y,45,4,Ember);
            Caption(x+57,y-14,480,32,"OPLOO     /     NORTH BRABANT",16,Gold);
            Caption(x,y+30,600,74,menu?"CALL OF OPLOO":walk?"EXPLORE OPLOO":"OPLOO   /   ROUND "+watch.Round,menu?56:42,Mist);
            Caption(x-3,y+87,650,115,menu?"ZOMBIES":paused?"PAUSED":"GAME OVER",menu?91:paused?91:76,Ember);
            if(walk)
                Caption(x,y+219,590,34,WalkPlace(),19,Mist);
            else if(menu) {}
            else if(paused)
                Caption(x,y+219,620,40,$"{watch.Cleared:N0} KILLS      /      {watch.Points:N0} POINTS",23,Mist);
            else
                RunSummary(x,y+219);
            float buttons=y+282;
            if(menu){
                overlay.Wash(x,buttons,490,65,new Color(.72f,.125f,.055f),172,318);
                Fill(x,buttons+5,3,55,Gold);
                Choice(Item.Solo,x,buttons,490,65,"SINGLEPLAYER",27,Color.white);
                Choice(Item.Party,x,buttons+70,490,64,"MULTIPLAYER",27,Mist);
                Fill(x,buttons+149,410,1,new Color(1,.86f,.69f,.28f));
                buttons+=48;
            }else if(paused){
                overlay.Wash(x,buttons,463,61,new Color(.69f,.155f,.062f),180,283);
                Fill(x,buttons+5,3,55,Gold);
                Choice(Item.Primary,x,buttons,463,61,"RESUME",23,Color.white);
                Choice(Item.Secondary,x,buttons+69,463,41,"Main menu",19,Mist);
            }else{
                // Game over: retry reads like any other plain menu action, not a primary button.
                Choice(Item.Primary,x,buttons,463,46,"Play again",20,Gold);
                Choice(Item.Secondary,x,buttons+54,463,41,"Main menu",19,Mist);
                if(personalBest) Caption(x+446,y+42,265,50,"NEW PERSONAL BEST",20,Gold);
            }
            Choice(Item.Settings,x,buttons+117,174,50,"Settings",19,Gold);
            Choice(Item.Stats,x+180,buttons+117,153,50,"Stats",19,Gold);
            Choice(Item.Quit,x+339,buttons+117,menu?191:140,50,"Quit game",19,Gold);
        }
        else
        {
            if(watch.Scoped(AimBlend)) overlay.Scope(w,h);
            if(party.playing) SquadHud(w,h);
            ChatHud(w,h);
            float now=Time.unscaledTime;
            bool intermission=watch.State==NightWatch.Phase.Break;
            // Hit / kill confirmation, driven by state.Hit and state.Cleared.
            if(hudCleared<0) hudCleared=watch.Cleared;
            if(watch.Cleared!=hudCleared)
            {
                if(watch.Cleared>hudCleared){killAt=now;killHead=watch.KillLabel=="HEADSHOT";}
                hudCleared=watch.Cleared;
            }
            if(watch.Hit>lastHudHit)
            {
                hitAt=now;
                hitHead=(watchView!=null && watchView.LastHitHead) || watch.KillLabel=="HEADSHOT";
            }
            lastHudHit=watch.Hit;
            if(hudPoints<0) hudPoints=watch.Points;
            if(watch.Points!=hudPoints){hudPoints=watch.Points;pointsPulseAt=now;}
            float pop=Mathf.Clamp01(1-(now-pointsPulseAt)/.3f);
            float hurt=Mathf.Clamp01((watch.Hurt-.5f)/.6f);
            float lowHealth=watch.Health<=watch.MaxHealth/4?Mathf.Clamp01(1-watch.Health/Mathf.Max(1,watch.MaxHealth/4f)):0;
            float throb=.5f+.5f*Mathf.Sin(now*5.2f);
            float beat=Heartbeat(now);
            float edge=Mathf.Clamp01(hurt*.92f+lowHealth*(.10f+.26f*beat));
            if(edge>.01f) overlay.Panel(0,0,w,h,new Color(.82f,.06f,.02f,edge),false,true);
            if(intermission)
            {
                hudRound=watch.Round;
                int countdown=Mathf.CeilToInt(Mathf.Max(0,watch.Timer));
                overlay.Banner(w*.5f,h*.225f,watch.Round+1,
                    watch.IncomingHound?"THE PACK IS COMING":countdown>0?$"INCOMING   /   {countdown}":"INCOMING",
                    .84f+.16f*(1-throb));
            }
            else if(watch.Round!=hudRound || hudPhase!=NightWatch.Phase.Wave)
            {
                hudRound=watch.Round;
                bannerAt=now-.2f;
            }
            if(watch.State==NightWatch.Phase.Wave && now-bannerAt<2.4f)
            {
                float age=now-bannerAt;
                overlay.Banner(w*.5f,h*.225f,watch.Round,watch.HoundRound?"THE PACK IS COMING":"SURVIVE",
                    Mathf.Clamp01(age/.12f)*Mathf.Clamp01((2.4f-age)/.4f),watch.HoundRound?"HOUND ROUND":null);
            }
            hudPhase=watch.State;
            bool showTally=watch.Timer<=0 || watch.Timer>1.8f || Mathf.FloorToInt(watch.Timer/.3f)%2==0;
            if(showTally && watch.HoundRound && watch.State==NightWatch.Phase.Wave)
            {
                // T6 dog round: the tally counts the hounds still to put down.
                overlay.Digits(w*.055f,h-142,watch.Remaining.ToString(),82,new Color(.9f,.075f,.035f));
                overlay.Label(w*.055f,h-170,160,20,"HOUNDS LEFT",14,new Color(Mist.r,Mist.g,Mist.b,.82f),false);
            }
            else if(showTally)
            {
                overlay.Tally(w*.055f,h-142,watch.Round+(intermission?1:0));
                overlay.Label(w*.055f,h-170,140,20,"ROUND",14,new Color(Mist.r,Mist.g,Mist.b,.82f),false);
            }
            float right=w-62;
            overlay.Splash(right-198,h-278,179,128,.48f);
            overlay.Splash(right-206,h-180,184,147,.82f);
            overlay.HudScore(right,h-258,watch.Points,pop,watch.UnlimitedMoney);
            overlay.HudAmmo(right,h-158,watch.Ammo,watch.Reserve,watch.Ammo<=2);
            string kit=watch.Cooking?$"FRAG   {watch.frag.fuse:0.0}s":$"{watch.FireMode}    FRAG {watch.Frags}    LURE {watch.Lures}";
            Caption(right-222,h-66,254,26,kit,18,watch.Cooking?Gold:Mist,true);
            overlay.FeedStack(right,h-320,watch);
            if(watch.Reload>0)
            {
                Fill(right-54,h-72,108,3,Ink);
                Fill(right-54,h-72,108*(1-watch.Reload/watch.ReloadDuration),3,Mist);
            }
            if(watch.Current!=null)
            {
                float fade=1;
                var plate=watch.Packed?new Color(Gold.r,Gold.g,Gold.b,fade):new Color(Mist.r,Mist.g,Mist.b,fade);
                string label=watch.Packed?watch.Current.Packed:watch.Current.Name;
                if(watch.Fitted!=NightWatch.Mod.None) label+=" / "+watch.ModName;
                Caption(right-222,h-40,254,26,label,17,plate,true);
            }
            SupplyHud(w,h);
            if(watch.Health<watch.MaxHealth)
            {
                bool low=watch.Health<=watch.MaxHealth/4;
                var bar=low?Color.Lerp(Ember,new Color(1,.52f,.34f),beat):Mist;
                Fill(w*.055f,h-37,132,10,Ink);
                Fill(w*.055f,h-37,132f*watch.Health/watch.MaxHealth,10,bar);
                Fill(w*.055f+132*watch.MaxHealth/4/watch.MaxHealth,h-37,2,10,new Color(Mist.r,Mist.g,Mist.b,.4f));
            }
            float x0=w/2,y0=h/2;
            // Per-gun reticle: tightens into the sights while aiming, opens with cadence
            // bloom, and warms toward red on the hit / kill frame.
            int gun=System.Array.IndexOf(NightWatch.Catalogue,watch.Current);
            if(gun<0) gun=0;
            float killAge=now-killAt,hitAge=now-hitAt;
            bool showKill=killAge>=0f && killAge<.40f;
            bool showHit=hitAge>=0f && hitAge<.22f;
            float flash=showKill?Mathf.Clamp01(1-killAge/.28f):showHit?Mathf.Clamp01(1-hitAge/.16f)*.6f:0f;
            if(watch.MeleeTime<=0f && !watch.Scoped(AimBlend))
                overlay.Reticle(x0,y0,gun,AimBlend,Mathf.Tan((party.playing && !party.host?watch.sharedCone:watch.CurrentSpread)*Mathf.Deg2Rad)*h*.5f/Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f),Mathf.Lerp(.86f,.5f,AimBlend),flash);
            if(showKill) overlay.Hitmarker(x0,y0,killAge,killHead,true);
            else if(showHit) overlay.Hitmarker(x0,y0,hitAge,hitHead,false);
            foreach(var e in watch.Enemies)
            {
                Vector3 local=transform.InverseTransformPoint(e.position);
                if(local.magnitude>5 || local.z>Mathf.Abs(local.x)) continue;
                var dir=new Vector2(local.x,-local.z).normalized;
                overlay.Threat(x0+dir.x*w*.43f,y0+dir.y*h*.29f,Mathf.Atan2(dir.y,-dir.x)*Mathf.Rad2Deg);
            }
            if(party.playing)
                foreach(var mate in party.people)
                {
                    if(mate==party.Local || mate.outOfPlay) continue;
                    Vector3 local=transform.InverseTransformPoint(mate.position+Vector3.up*1.2f);
                    if(local.magnitude>30 || local.z>Mathf.Abs(local.x)) continue;
                    var dir=new Vector2(local.x,-local.z).normalized;
                    var tint=Colours[mate.slot];tint.a=.9f;
                    overlay.Threat(x0+dir.x*w*.43f,y0+dir.y*h*.29f,Mathf.Atan2(dir.y,-dir.x)*Mathf.Rad2Deg,tint);
                }
            if(showFps) DrawFps();
        }
        overlay.End();
    }

    static string FormatPlayTime(float seconds)
    {
        int total=Mathf.Max(0,Mathf.FloorToInt(seconds));
        int hours=total/3600,minutes=total/60%60;
        return hours>0?$"{hours}h {minutes:00}m":$"{minutes}m {total%60:00}s";
    }

    // Death screen: the run that just ended, in place of the persistent records.
    void RunSummary(float x,float y)
    {
        RunCell(x,y,150,"KILLS",Mathf.Max(0,lastRunKills).ToString("N0"));
        RunCell(x+165,y,150,"POINTS",Mathf.Max(0,lastRunPoints).ToString("N0"));
        RunCell(x+330,y,150,"HEADSHOTS",Mathf.Max(0,lastRunHeadshots).ToString("N0"));
        RunCell(x+495,y,160,"RUN TIME",FormatPlayTime(lastRunSeconds));
    }

    void RunCell(float x,float y,float w,string label,string value)
    {
        Fill(x-4,y-2,w,57,Ink);
        Caption(x,y,w,20,label,16,new Color(Mist.r,Mist.g,Mist.b,.62f));
        Caption(x,y+18,w,34,value,26,Color.white);
    }

    void RecordRow(float x,float y,float width,string label,string value)
    {
        Caption(x+18,y,222,48,label,19,Mist);
        Caption(x+249,y,width-255,48,value,22,Color.white);
    }

    // Full records page opened with the STATS button (start, pause and death menus).
    void DrawRecordsPage(float x,float y)
    {
        var data=OplooSave.Current;
        Caption(x+24,y+100,880,34,"SINGLEPLAYER",19,Mist);
        float top=y+158;
        for(int i=0;i<4;i++)
        {
            Fill(x,top+i*52,450,1,new Color(1,1,1,.13f));
            Fill(x+466,top+i*52,466,1,new Color(1,1,1,.13f));
        }
        RecordRow(x,top,450,"HIGHEST ROUND",Mathf.Max(0,data.highestRound).ToString());
        RecordRow(x,top+52,450,"BEST SCORE",Mathf.Max(0,data.bestScore).ToString("N0"));
        RecordRow(x,top+104,450,"TOTAL KILLS",System.Math.Max(0L,data.totalKills).ToString("N0"));
        RecordRow(x,top+156,450,"HEADSHOTS",System.Math.Max(0L,data.headshots).ToString("N0"));
        RecordRow(x+466,top,466,"RUNS",Mathf.Max(0,data.totalRuns).ToString("N0"));
        RecordRow(x+466,top+52,466,"FAVOURITE WEAPON",string.IsNullOrEmpty(data.favouriteWeapon)?"NONE":data.favouriteWeapon);
        RecordRow(x+466,top+104,466,"TOTAL PLAY TIME",FormatPlayTime(data.totalPlaySeconds));
        Fill(x,y+386,932,1,Gold);
        int best=-1;
        for(int i=0;i<data.weaponKills.Length && i<data.weaponNames.Length;i++)
            if(best<0 || data.weaponKills[i]>data.weaponKills[best]) best=i;
        RecordRow(x+466,top+156,466,"TOP WEAPON KILLS",best<0?"0":data.weaponKills[best].ToString("N0"));
        Caption(x+18,y+397,900,38,"MULTIPLAYER",20,Gold);
        Caption(x+18,y+438,900,38,$"Best round   {data.coopRound}          Kills   {data.coopKills:N0}          Headshots   {data.coopHeads:N0}          Revives   {data.coopRevives:N0}",20,Mist);
        if(RecordNoticeActive) Caption(x+24,y+492,880,38,recordNotice,19,Gold,true);
        Choice(Item.ResetRecords,x+644,y+545,288,55,"Reset stats",18,Gold,true);
    }

    // Optional real-time mix capture using the game camera's listener.
    IEnumerator AudioPass()
    {
        yield return null;
        Switch(Mode.Survive);
        var probe=view.gameObject.AddComponent<MixProbe>();
        probe.Begin(16);
        for(int i=0;i<600;i++)
        {
            if(i==300)
            {
                body.enabled=false;
                transform.position=new Vector3(30,.08f,-24);
                body.enabled=true;
            }
            int t=i%300;
            watch.Tick(TickTime,transform.position,Vector3.forward,t==30 || t==65 || t==100,t==132);
            watchView.Draw(watch);
            LateUpdate();
            yield return new WaitForSecondsRealtime(TickTime);
        }
        Application.Quit(probe.Save()?0:1);
    }

    IEnumerator VerifySurvival()
    {
        yield return null;
        if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            // Sample records in the scripted temp save so the menus render populated.
            OplooSave.RecordRun(9,4820,213,47,5625f,new[]{"vespers","spark","op12"},
                new[]{"AK-74 RIFLE","MP5 TACTICAL","M1911 CLASSIC"},new long[]{118,72,23});
            menuPreview=true;
            Switch(Mode.Menu);
            LateUpdate();
            yield return null;
            Capture("Nightfall.png",1600,900);
            Capture("MenuWide.png",2520,1080);
            Capture("MenuCompact.png",1024,768);
            Activate(Item.Solo);
            Capture("Singleplayer.png",1600,900);
            // Capture the actual final display composite, including the native UI layer.
            LateUpdate();
            ScreenCapture.CaptureScreenshot(System.IO.Directory.Exists("Build/Captures")
                ? "Build/Captures/SingleplayerNative.png" : "SingleplayerNative.png");
            yield return null;
            Activate(Item.Custom);
            Capture("Custom.png",1600,900);
            page=Page.Stats;
            Capture("Stats.png",1600,900);
            Activate(Item.ResetRecords);
            Capture("Confirm.png",1600,900);
            Activate(Item.Cancel);
            page=Page.Party;
            Capture("Multiplayer.png",1600,900);
            page=Page.Settings;
            Capture("Settings.png",1600,900);
            Activate(Item.Tab4);
            Capture("Display.png",1600,900);
            SelectTab(5);Capture("Audio.png",1600,900);
            Capture("AudioCompact.png",1024,768);
            SelectTab(0);
        }
        // Save file checks use the scripted temp path, never the real %APPDATA% save.
        bool saveOk=OplooSave.Verify();
        // Use an isolated simulation to exercise partial refills and exhaustion.
        var supply=new NightWatch(new HousePaths());
        bool gunChecks=supply.VerifyGunplay(start);
        Switch(Mode.Survive);
        for(int i=0;i<20;i++) Walk(Vector3.zero,false,TickTime);
        float floor=transform.position.y,jumpPeak=floor;
        Stance(true,.2f);
        bool movement=body.height<1.3f && watch.EyeHeight<1 && watch.StanceSpread<1;
        Stance(false,.2f);
        fallSpeed=-4.5f;
        for(int i=0;i<60;i++)
        {
            Walk(Vector3.zero,false,TickTime);
            jumpPeak=Mathf.Max(jumpPeak,transform.position.y);
        }
        movement &= jumpPeak-floor>.48f && jumpPeak-floor<.8f && body.isGrounded;
        Vector3 launch=transform.position;
        Dive(Vector3.back);
        for(int i=0;i<60;i++)
        {
            Stance(false,TickTime);
            Walk(Vector3.zero,false,TickTime);
            watch.Tick(TickTime,transform.position,Vector3.forward,i==1);
        }
        float diveDistance=Vector3.Distance(launch,transform.position);
        movement &= diveDistance>1 && diveDistance<5 && watch.Shots==0 && !low && body.isGrounded && watch.ReadyIn==0;
        Debug.Log($"Movement jump={jumpPeak-floor} dive={diveDistance} passed={movement}");
        gunChecks &= movement;
        bool payouts=supply.VerifyBodyBlock() && gunChecks && supply.VerifyBonuses(start) && new NightWatch(new HousePaths()).VerifyTally(start)
            && new NightWatch(new HousePaths()).VerifyFeed(start) && NightWatch.VerifyHounds() && NightWatch.VerifySquadTiming();
        for(int i=0;i<5;i++) supply.Tick(TickTime,start,Vector3.up,false);
        supply.Tick(TickTime,start,Vector3.up,true);
        for(int i=0;i<90;i++) supply.Tick(TickTime,start,Vector3.up,false,i==0);
        int pistolMag=NightWatch.Catalogue[0].Size,pistolPool=NightWatch.Gear.ReserveCount(NightWatch.Catalogue[0],false,pistolMag);
        bool r1=supply.Ammo==pistolMag && supply.Reserve==pistolPool-1;
        // Keep the test player outside contact range of the spawns.
        var remote=start+Vector3.right*100;
        for(int i=0;i<3200 && (supply.Ammo>0 || supply.Reserve>0 || supply.Reload>0);i++) supply.Tick(TickTime,remote,Vector3.up,supply.Reload<=0);
        bool r2=supply.Ammo==0 && supply.Reserve==0 && supply.Reload<=0;
        // BO2: no free resupply. An empty gun with an empty reserve stays empty (no
        // auto-reload, no refill, no shot) while the trigger is held.
        int dryShots=supply.Shots;
        for(int i=0;i<600;i++) supply.Tick(TickTime,remote,Vector3.up,true);
        bool r3=supply.Ammo==0 && supply.Reserve==0 && supply.Reload<=0 && supply.Shots==dryShots;
        // Clearing a round gives no free ammo either: the pool only shrinks.
        var cleared=new NightWatch(new HousePaths());
        int clearTicks=0;
        for(;clearTicks<4000 && cleared.State==NightWatch.Phase.Wave && !cleared.Finished;clearTicks++)
        {
            var eye=start+Vector3.up*1.52f;
            Vector3 aim=Vector3.zero;
            float best=60;
            foreach(var e in cleared.Enemies)
            {
                Vector3 head=e.Skull;
                if(e.age<.65f || (head-eye).magnitude>=best || Physics.Linecast(eye,head,1)) continue;
                aim=(head-eye).normalized;
                best=(head-eye).magnitude;
            }
            cleared.Tick(TickTime,start,cleared.Compensate(aim),aim!=Vector3.zero,false,false,true);
        }
        int left=cleared.Ammo+cleared.Reserve;
        bool r4=cleared.State==NightWatch.Phase.Break && cleared.Cleared==NightWatch.SquadTotal(1,1) && left<pistolMag+pistolPool;
        for(int i=0;i<120;i++) cleared.Tick(TickTime,start,Vector3.up,false);
        bool r5=cleared.Ammo+cleared.Reserve==left;
        bool ammoOk=r1 && r2 && r3 && r4 && r5;
        Debug.Log($"Reserve test passed={ammoOk} first={r1} empty={r2} dry={r3} clear={r4} stable={r5} ammo={supply.Ammo}/{supply.Reserve} reload={supply.Reload} dryShots={supply.Shots}/{dryShots} state={cleared.State} cleared={cleared.Cleared}/{NightWatch.SquadTotal(1,1)} clear ticks={clearTicks} left={left} pool={cleared.Ammo}+{cleared.Reserve}");
        supply.Reset();
        for(int i=0;i<900 && (supply.Enemies.Count==0 || supply.Enemies[0].swing==0);i++)
            supply.Tick(TickTime,start,Vector3.forward,false);
        bool dodge=supply.Enemies.Count>0 && supply.Enemies[0].swing>0 && supply.Health==NightWatch.PlayerHealth;
        for(int i=0;i<30;i++) supply.Tick(TickTime,start+Vector3.right*3,Vector3.forward,false);
        dodge &= supply.Health==NightWatch.PlayerHealth;
        Debug.Log($"Dodge test passed={dodge}");
        startingRound=5;
        Switch(Mode.Survive);
        // Round 5 opens after BO2's two second round-start delay.
        for(int i=0;i<130;i++) watch.Tick(TickTime,start,Vector3.forward,false);
        bool custom=payouts && watch.Timer==0 && watch.State==NightWatch.Phase.Wave && watch.Enemies.Count>0 && dodge && ammoOk && watch.Round==5 && watch.Remaining==NightWatch.SquadTotal(5,1) && watch.Health==NightWatch.PlayerHealth;
        foreach(var item in NightWatch.Catalogue)
            custom &= item.LookScale(0)==1 && item.LookScale(.5f)<1 && item.LookScale(.5f)>item.LookScale(1) && item.LookScale(1)>0;
        Debug.Log($"Immediate start and ADS scales={custom}");
        custom &= SliderValue(-10)==2 && SliderValue(TrackWidth/2)==16 && SliderValue(TrackWidth+10)==30;
        if(menuPreview)
        {
            watchView.Draw(watch);
            LateUpdate();
            custom &= Capture("RoundStart.png",1600,900);
            // Render the catalogue with a separate loadout to keep the live test intact.
            var showcase=new NightWatch(new HousePaths());
            showcase.Reset(1);
            menuPreview=false;
            overlay.Begin(false);
            foreach(var gun in NightWatch.Catalogue)
            {
                showcase.Reset(1);
                showcase.SimulateLoadout(gun,false,false,false);
                for(int frame=0;frame<25;frame++) showcase.Tick(TickTime,start,Vector3.forward,false);
                custom &= showcase.ReadyIn==0 && showcase.Ammo==gun.Size;
                watchView.Draw(showcase);
                watchView.SettlePreview();
                watchView.Draw(showcase);
                // Let D3D12 submit the previous views before queuing more captures.
                yield return null;
                if(gun.Key=="op12") yield return PistolViews(showcase,start,result=>custom &= result);
                else
                {
                    custom &= Capture(gun.Key+".png",1600,900);
                    watchView.Draw(showcase,1);
                    if(gun.Class==NightWatch.WeaponClass.Sniper)
                    {
                        var live=watch;
                        watch=showcase;
                        AimView(true,1);
                        menuPreview=true;
                        custom &= watch.Scoped(AimBlend) && view.fieldOfView<normalFov*.4f;
                        custom &= Capture(gun.Key+"Aim.png",1600,900);
                        custom &= Capture("ScopeCompact.png",1024,768);
                        custom &= Capture("ScopeWide.png",2520,1080);
                        AimView(false,1);
                        showcase.PreviewAwards();
                        watchView.Draw(showcase);
                        custom &= Capture("PointsStack.png",1600,900);
                        menuPreview=false;
                        overlay.Begin(false);
                        watch=live;
                    }
                    else custom &= Capture(gun.Key+"Aim.png",1600,900);
                }
                showcase.SimulateReload();
                custom &= showcase.Reload>0;
                watchView.Draw(showcase);
                custom &= Capture(gun.Key+"Reload.png",1600,900);
            }
            showcase.Reset(1);
            // Establish the path origin before asking for reachable pickup ground.
            showcase.Tick(TickTime,start,Vector3.forward,false);
            watchView.Draw(showcase);
            watchView.SettlePreview();
            // Inspect the four modelled pickups side by side, facing the camera.
            var cameraPosition=view.transform.position;
            var cameraRotation=view.transform.rotation;
            var row=start+Vector3.forward*2;
            for(int i=0;i<4;i++)
            {
                if(!showcase.FuzzDrop(start,true)){custom=false;break;}
                var token=showcase.Pickups[i];
                token.kind=(NightWatch.Prize)i;
                token.point=row+Vector3.right*((i-1.5f)*.92f);
                token.life=20;
            }
            watchView.Draw(showcase);
            view.transform.position=start+Vector3.up*1.04f-Vector3.forward*.45f;
            view.transform.LookAt(row+Vector3.up*.6f);
            custom &= Capture("PowerUps.png",1600,900);
            view.transform.SetPositionAndRotation(cameraPosition,cameraRotation);
            menuPreview=true;
            watchView.Draw(watch);
            watchView.SettlePreview();
            SetPaused(true);
            LateUpdate();
            var before=watch.Timer;
            pointer=new Vector2(view.pixelWidth/Mathf.Min(view.pixelWidth/1080f,view.pixelHeight/800f)*.074f+60,
                view.pixelHeight/Mathf.Min(view.pixelWidth/1080f,view.pixelHeight/800f)*.5f+174);
            var button=At(pointer);
            custom &= button.item==Item.Settings;
            Activate(button.item);
            Activate(Item.Tab2);
            Capture("RepairControls.png",1600,900);
            Activate(Item.Tab1);
            Capture("Bindings.png",1600,900);
            int original=bindings[0];
            Activate(Item.Binding,0);
            custom &= !Assign(bindings[1],false) && !Assign((int)Key.Escape,false);
            int replacement=System.Array.Find(Defaults,b=>System.Array.IndexOf(bindings,b)<0);
            if(replacement==0) replacement=(int)Key.P;
            if(System.Array.IndexOf(bindings,replacement)<0)
                custom &= Assign(replacement,false) && bindings[0]==replacement;
            bindings[0]=original;
            listening=-1;
            Activate(Item.Back);
            LateUpdate();
            pointer=new Vector2(view.pixelWidth/Mathf.Min(view.pixelWidth/1080f,view.pixelHeight/800f)*.074f+186+65,
                view.pixelHeight/Mathf.Min(view.pixelWidth/1080f,view.pixelHeight/800f)*.5f-246+282+117+25);
            var stats=At(pointer);
            custom &= stats.item==Item.Stats;
            if(stats.item==Item.Stats)
            {
                Activate(stats.item);
                custom &= page==Page.Stats;
                Activate(Item.Back);
                custom &= page==Page.Home;
            }
            pointer=new Vector2(192,579);
            Capture("Pause.png",1600,900);
            custom &= paused && watch.Timer==before && watch.Round==5;
            Activate(Item.Primary);
            custom &= !paused && watch.Round==5;
        }
        startingRound=1;
        Switch(Mode.Survive);
        transform.rotation=Quaternion.identity;
        for(int i=0;i<150;i++) Walk(Vector3.left,false,TickTime);
        var street=transform.position;
        Switch(Mode.Survive);
        transform.rotation=Quaternion.identity;
        for(int i=0;i<500 && transform.position.x<39.47f;i++) Walk(Vector3.right,false,TickTime);
        bool gardenPass=transform.position.x>28f;
        Debug.Log($"Garden doorway walk passed={gardenPass} end={transform.position}");
        for(int i=0;i<210;i++) Walk(Vector3.back,false,TickTime);
        var gate=transform.position;
        bool ok=gardenPass && custom && saveOk && street.x>9.43f && street.x<9.98f && gate.z> -27.48f && gate.z< -26.9f;
        Debug.Log($"Survival boundaries street={street} gate={gate} passed={ok}");
        Switch(Mode.Survive);
        watch.Reset(5);
        bool hurdle=false,window=false,landed=false,close=false;
        int fast=0;
        var observer=new Vector3(23,.08f,-20.4f);
        for(int frame=0;frame<800 && !watch.Finished;frame++)
        {
            watch.Tick(TickTime,observer,Vector3.forward,false);
            fast=0;
            foreach(var e in watch.Enemies)
            {
                if(e.PaceAt(5)!=NightWatch.Pace.Walk) fast++;
                if(e.slot!=2) continue;
                void Snapshot(string file,Vector3 camera)
                {
                    if(!menuPreview) return;
                    watchView.Draw(watch);
                    view.transform.position=camera;
                    view.transform.LookAt(e.position+Vector3.up*1.17f);
                    ok &= Capture(file+".png",1600,900);
                }
                if(!hurdle && e.vault>.96f && e.position.x>30)
                {
                    Snapshot("Hurdle",new(28.6f,1.58f,-19.35f));
                    hurdle=true;
                }
                if(!window && e.vault>.96f && e.position.x<30)
                {
                    Snapshot("Breach",new(24.6f,1.54f,-19.96f));
                    window=true;
                }
                if(!e.breaching && e.position.x<26.2f) landed=true;
                if(landed && !close && e.position.x<25.1f)
                {
                    Snapshot("Infected",new(23.45f,1.37f,-20.58f));
                    close=true;
                }
            }
            if(close && fast>0) break;
        }
        Debug.Log($"Garden vault={hurdle} window={window} landed={landed} pursuit={close} joggers={fast}");
        ok &= NightWatch.VerifyScaling() && NightWatch.VerifyPaces() && NightWatch.VerifyCustomStart() && NightWatch.VerifySpawnView() && hurdle && window && landed && close && fast>0;
        Switch(Mode.Survive);
        bool profileCombat=menuPreview && System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-oplooCombatPerf")>=0;
        if(profileCombat)
        {
            yield return ResidentCheck(result=>ok &= result);
            Switch(Mode.Survive);
            watch.Reset(20);
            for(int i=0;i<155;i++) watch.Tick(TickTime,start,Vector3.forward,false);
            Application.targetFrameRate=-1;
            var target=RenderTexture.GetTemporary(2560,1440,24);
            view.enabled=false;
            view.targetTexture=target;
            var timer=new System.Diagnostics.Stopwatch();
            int peak=0,renders=0,wallCrossings=0;
            void CountFrame(UnityEngine.Rendering.ScriptableRenderContext context,Camera rendered)
            {
                if(rendered==view && rendered.pixelWidth==2560 && rendered.pixelHeight==1440) renders++;
            }
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering+=CountFrame;
            var previousPositions=new Vector3[24];
            for(int frame=0;frame<420;frame++)
            {
                if(frame==60) timer.Restart();
                watch.Tick(TickTime,start,Vector3.forward,false);
                peak=Mathf.Max(peak,watch.Enemies.Count);
                foreach(var walker in watch.Enemies)
                {
                    var previous=previousPositions[walker.slot];
                    if(previous!=Vector3.zero && Physics.Linecast(previous+Vector3.up,walker.position+Vector3.up,1))
                        wallCrossings++;
                    previousPositions[walker.slot]=walker.position;
                }
                watchView.Draw(watch);
                LateUpdate();
                Canvas.ForceUpdateCanvases();
                view.Render();
                yield return null;
            }
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering-=CountFrame;
            ok &= peak>=8 && renders==420 && wallCrossings==0;
            var prev=RenderTexture.active;
            RenderTexture.active=target;
            var probe=new Texture2D(1,1);
            probe.ReadPixels(new Rect(0,0,1,1),0,0,false);
            timer.Stop();
            Destroy(probe);
            RenderTexture.active=prev;
            view.targetTexture=null;
            view.enabled=true;
            RenderTexture.ReleaseTemporary(target);
            Debug.Log($"Combat 1440p offscreen {SystemInfo.graphicsDeviceName} peak={peak} renders={renders} wallCrossings={wallCrossings} fps={360/timer.Elapsed.TotalSeconds:F1}");
            Switch(Mode.Survive);
            transform.rotation=Quaternion.identity;
        }
        int tick=0;
        for(;tick<6000 && !watch.Finished;tick++)
        {
            watch.Tick(TickTime,start,Vector3.forward,false);
            if(tick==285)
            {
                watchView.Draw(watch);
                LateUpdate();
                if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    ok &= Capture("Watch.png",2560,1440);
                    Capture("Wide.png",1902,963);
                    AimView(true,.2f);
                    watchView.Draw(watch,AimBlend);
                    ok &= view.fieldOfView<normalFov;
                    Capture("Aim.png",1600,900);
                    AimView(false,.2f);
                    ok &= Mathf.Approximately(view.fieldOfView,normalFov);
                }
            }
        }
        ok &= watch.State==NightWatch.Phase.Lost;
        Debug.Log($"Loss test {watch.State} ticks={tick}");
        if(menuPreview && SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            watchView.Draw(watch);
            LateUpdate();
            ok &= Capture("Overrun.png",1600,900);
        }
        Switch(Mode.Survive);
        ok &= watch.Health==NightWatch.PlayerHealth && watch.Enemies.Count==0 && watch.Round==1;
        // BO2 balance: the starting pistol cannot clear Round 5, so the milestone run
        // is played with the loadout a real player would have bought by then: the house
        // wall MP5 packed, both upgrade perks and the field kit. Ammo is no longer free,
        // so between rounds the run buys wall ammo at the house wall with its own points.
        watch.SimulateLoadout(NightWatch.Catalogue[1],true,true,true);
        var wallBuy=new Vector3(17,.08f,-22.9f);
        var wallAim=(NightWatch.Sites[(int)NightWatch.Site.HouseWall]-wallBuy-Vector3.up*1.52f).normalized;
        int refills=0;
        int fiveRounds=0;
        for(int round=1;round<6;round++) fiveRounds+=NightWatch.SquadTotal(round,1);
        bool dayChecked=false,nightChecked=false,dawnMid=false,duskMid=false;
        int dawnTicks=0,duskTicks=0;
        float furthest=0;
        var wave=profileCombat?new WaveSample(view,overlay):null;
        for(tick=0;tick<15000 && !watch.Finished && watch.Round<6;tick++)
        {
            if(transform.position.x<37) Walk(Vector3.back,true,TickTime);
            furthest=Mathf.Max(furthest,transform.position.x);
            if(watch.State==NightWatch.Phase.Break && watch.Reserve<=2*watch.Capacity &&
               watch.Use(NightWatch.Site.HouseWall,wallBuy,wallAim,false)) refills++;
            var eye=transform.position+Vector3.up*1.52f;
            Vector3 aim=Vector3.zero;
            // Only shoot at walkers inside the current gun's hard range, holding the sights
            // so the scripted run hits like a player who actually aims.
            float best=watch.Current.MaxRange;
            foreach(var e in watch.Enemies)
            {
                Vector3 p=e.Skull;
                if(e.age<.65f || (p-eye).magnitude>=best || Physics.Linecast(eye,p,1)) continue;
                aim=(p-eye).normalized;
                best=(p-eye).magnitude;
            }
            watch.Tick(TickTime,transform.position,watch.Compensate(aim),aim!=Vector3.zero,false,false,true);
            if(wave!=null)
            {
                if(aim!=Vector3.zero)
                {
                    yaw=Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg;
                    pitch=-Mathf.Asin(Mathf.Clamp(aim.y,-1,1))*Mathf.Rad2Deg;
                }
                LateUpdate();
                watchView.Draw(watch);
                wave.Render();
                yield return null;
                wave.Frame(watch);
                if(watch.State!=NightWatch.Phase.Wave)
                {
                    ok &= wave.Complete(watch);
                    wave=null;
                    yaw=-90;pitch=0;
                }
                else wave.Resume();
            }
            else if(tick%30==0) watchView.Draw(watch);
            ok &= watch.Enemies.Count<=NightWatch.ActiveCap;
            FadeRoundLight(TickTime);
            if(!dayChecked && !sunset) dawnTicks++;
            if(dayChecked && !nightChecked && sunset) duskTicks++;
            bool mid=nightProgress>.46f && nightProgress<.54f;
            if((!dayChecked && !sunset && (nightProgress==0 || mid && !dawnMid)) ||
               (dayChecked && !nightChecked && sunset && (nightProgress==1 || mid && !duskMid)))
            {
                float oldYaw=yaw,oldPitch=pitch;
                yaw=-82;pitch=3;
                watchView.Draw(watch);
                LateUpdate();
                if(menuPreview) ok &= Capture((sunset?(mid?"DuskMid":"NextNight"):(mid?"DawnMid":"DayBreak"))+".png",1600,900);
                if(mid)
                {
                    if(sunset) duskMid=true;
                    else dawnMid=true;
                    ok &= aftermath.Dusk>.42f && aftermath.Dusk<.58f;
                }
                else if(sunset) nightChecked=true;
                else dayChecked=true;
                yaw=oldYaw;pitch=oldPitch;
            }
            if(menuPreview && watch.Round==5 && watch.State==NightWatch.Phase.Wave && watch.Ammo<watch.Capacity && watch.Hit>0)
            {
                watchView.Draw(watch);
                LateUpdate();
                ok &= Capture("RoundFive.png",2560,1440);
                menuPreview=false;
            }
        }
        if(wave!=null){wave.Complete(watch);ok=false;}
        Debug.Log($"Survival test {watch.State} round={watch.Round} cleared={watch.Cleared} health={watch.Health} ticks={tick} furthest={furthest} ammo={watch.Ammo}/{watch.Reserve} refills={refills} points={watch.Points}");
        Debug.Log($"Round lighting day={dayChecked} night={nightChecked} mid={dawnMid}/{duskMid} ticks={dawnTicks}/{duskTicks}");
        ok &= dawnMid && duskMid && Mathf.Abs(dawnTicks*TickTime-DawnSeconds)<.02f && Mathf.Abs(duskTicks*TickTime-DuskSeconds)<.02f;
        ok &= furthest>37 && dayChecked && nightChecked;
        ok &= watch.Round==6 && watch.Cleared==fiveRounds && watch.Capacity==NightWatch.Catalogue[1].PackedSize && watch.Points>750 && watch.Enemies.Count<=NightWatch.ActiveCap;
        if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            menuPreview=true;
            SetPaused(true);
            LateUpdate();
            ok &= Capture("Kills.png",1600,900);
            SetPaused(false);
        }
        ok &= VerifySupplies();
        Switch(Mode.Walk);
        ok &= mode==Mode.Walk && (transform.position-start).sqrMagnitude<.01f;
        Debug.Log($"Survival passed={ok}");
        Application.Quit(ok?0:1);
    }
}
