using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public partial class VillageWalk
{
    enum Mode { Menu, Walk, Survive }
    Mode mode;
    WatchView.SchoolRoute schoolRoute;
    NightWatch watch;
    WatchView watchView;
    double accumulated;
    bool paused;
    float normalFov,aimProgress,sprintBlend;
    Vector3 fovAnchor;
    float AimBlend=>Mathf.SmoothStep(0,1,aimProgress);
    // Camera feel only (never changes the aim vector): sprinting widens the lens a touch
    // and eases back when it drops; aiming gathers into the sights over .15 s.
    void AimView(bool held,float dt,NightWatch hands=null)
    {
        hands??=watch;
        if(dt>0f && dt<.25f)
        {
            float speed=(transform.position-fovAnchor).magnitude/dt;
            bool sprint=mode==Mode.Survive && speed>4.8f && !held;
            sprintBlend=Mathf.MoveTowards(sprintBlend,sprint?1f:0f,dt/(sprint?.16f:.30f));
        }
        else sprintBlend=Mathf.MoveTowards(sprintBlend,0f,1f);
        fovAnchor=transform.position;
        aimProgress=Mathf.MoveTowards(aimProgress,held?1:0,dt/(hands?.AimTime??.15f));
        float ads=Mathf.SmoothStep(0f,1f,aimProgress);
        float kick=3.2f*Mathf.SmoothStep(0f,1f,sprintBlend)*(1f-ads);
        float zoom=hands?.Current==null?0:hands.Magnification;
        view.fieldOfView=Mathf.Lerp(normalFov+kick,
            zoom>0?2*Mathf.Rad2Deg*Mathf.Atan(Mathf.Tan(normalFov*Mathf.Deg2Rad*.5f)/zoom):normalFov*.68f,ads);
        float punch=1+wide/60;
        view.fieldOfView*=punch;
        // Only the world comes closer through a scope. The gun itself keeps its size.
        watchView.FitView(view.fieldOfView,Mathf.Lerp(WatchView.StandardFov+kick,WatchView.StandardFov*.68f,ads)*punch);
    }
    // With a variable scope at the eye the scroll wheel zooms. Otherwise it changes weapons.
    bool Zooming=>mode==Mode.Survive && watch.Fitted==NightWatch.Mod.Zoom && watch.Scoped(AimBlend);
    float zoomedAt;
    struct SwapInput
    {
        float nextSwap,nextScroll;
        public bool Pressed(float now,bool key,bool wheel)
        {
            bool first=now>=nextScroll;
            if(wheel) nextScroll=now+.12f;
            if(now<nextSwap || !(key || (wheel && first))) return false;
            nextSwap=now+.15f;
            return true;
        }
    }
    SwapInput swapInput;
    bool SwapPressed()=>swapInput.Pressed(Time.unscaledTime,Control(Bind.Swap).wasPressedThisFrame,WheelSwap());
    bool WheelSwap()
    {
        float turn=Mouse.current==null?0:Mouse.current.scroll.ReadValue().y;
        if(turn==0) return false;
        // What is left of a spin does not throw the rifle away when you stop aiming.
        if(!Zooming) return Time.unscaledTime-zoomedAt>.25f;
        // A smooth wheel reports one notch in several small steps.
        if(Time.unscaledTime-zoomedAt>.09f) watch.Zoom(turn>0?1:-1);
        zoomedAt=Time.unscaledTime;
        return false;
    }
    const float TickTime=1f/60;

    // For measurements: everything that stands in the village when someone walks through it.
    internal void Stroll()=>Switch(Mode.Walk);

    void Switch(Mode destination)
    {
        supplyNotes.Clear();lastSupplyNote=null;supplyUntil=0;
        seenBroken=-1;striding=false;
        ClearFilms();
        waitSprintRelease=false;
        if(mode==Mode.Survive && destination!=Mode.Survive) FinishPerformance();
        if(destination==Mode.Survive){matchTime=0;matchFrames=0;performancePending=false;}
        map.ClearWaypoint();
        map.Show(false);
        squadMenu=toggledAim=toggledSprint=false;
        ResetFocus();
        watchView.Hide();
        compactVillage.Set(destination==Mode.Survive);
        watchView.ShowCover(destination!=Mode.Walk);
        // The wrecks and window frames follow the map at once, before the next LateUpdate.
        watchView.DrawVillageLook(Time.time);
        mode=destination;
        if(mode!=Mode.Menu && schoolRoute==null)
        {
            schoolRoute=new WatchView.SchoolRoute();
            schoolRoute.FollowStreet(finish);
            // The district came after the quality level was set, so give it that level too.
            GraphicsLevel.Paint();
        }
        schoolRoute?.Show(mode!=Mode.Menu,mode==Mode.Survive);
        BeginForecast();
        watchView.StartDistrict(mode==Mode.Survive);
        AimView(false,1);
        page=Page.Home;
        targets.Clear();
        listening=-1;
        guide.Stop();
        hudPoints=hudRound=hudHealth=-1;
        healthAt=-99;
        hudPhase=NightWatch.Phase.Break;
        pointsPulseAt=bannerAt=-99f;
        hudCleared=-1;
        lastHudHit=0f;
        hitAt=killAt=-99f;
        hitHead=killHead=false;
        hidePlayer=hideLabels=paused=false;
        fireRequested=reloadRequested=meleeRequested=false;
        accumulated=0;
        ResetFlight();
        StandStill();
        view.nearClipPlane=.02f;
        pitch=mode==Mode.Survive?3:9;
        yaw=mode==Mode.Survive?-90:90;
        low=false;
        body.enabled=false;
        body.height=1.84f;
        body.center=Vector3.up*.92f;
        transform.SetPositionAndRotation(start,Quaternion.Euler(0,yaw,0));
        body.enabled=true;
        if(mode==Mode.Walk) explorer.Explore(Vector3.zero,0,0);
        if(mode==Mode.Survive) GraphicsLevel.Paint();
        SetLight(mode!=Mode.Walk);
        Cursor.lockState=mode==Mode.Menu?CursorLockMode.None:CursorLockMode.Locked;
        if(mode==Mode.Survive)
        {
            BeginReport();
            watch??=new NightWatch(new HousePaths());
            watch.SceneryHit=watchView.HitFairProp;
            watch.Explosion=watchView.BlastAt;
            watch.PlaceHull=pose=>{watchView.PlaceBus(pose);Physics.SyncTransforms();};
            watch.FleshHit=watchView.BloodAt;
            watch.BronzeHit=watchView.StrikeBronze;
            watch.Players=party.playing?party.people.Count:1;
            watch.Rules=party.playing?PlainRules(party.level):rules;
            // Round one has no buying window, but it opens with the starting points too.
            watch.Reset(startingRound,preRound || startingRound<=1);
            stamina=1;
            exhausted=false;
            watch.RefreshRoutes();
            runSeconds=0;
            runRecorded=false;
            savedBreak=-1;
            if(resuming!=null)
            {
                var saved=resuming;
                resuming=null;
                watch.RestoreSolo(saved);
                runSeconds=saved.seconds;
                yaw=saved.match.seats[0].yaw;pitch=saved.pitch;
                body.enabled=false;
                transform.SetPositionAndRotation(saved.match.seats[0].at,Quaternion.Euler(0,yaw,0));
                body.enabled=true;
                fallSpeed=0;
                StandStill();
                savedBreak=watch.Round;
            }
            watchView.Draw(watch);
        }
    }

    float runSeconds;
    bool runRecorded,personalBest;
    float bestAt;
    int lastRunKills,lastRunPoints,lastRunHeadshots;
    float lastRunSeconds;
    // Keep the entry point across retries, even if all custom options were left at defaults.
    bool customRun;
    bool CustomMatch=>!party.playing && (customRun || startingRound>1 || rules.Money || rules.Health || rules.NoReloads || rules.Ammo ||
        rules.Sparrows!=NightWatch.SparrowRule.Normal);
    void RecordRun()
    {
        bestAt=Time.unscaledTime;
        personalBest=!CustomMatch && watch.Round>OplooSave.Current.highestRound;
        lastRunKills=watch.Cleared;
        lastRunPoints=watch.Points;
        lastRunHeadshots=watch.Headshots;
        lastRunSeconds=runSeconds;
        if(CustomMatch) return;
        if(StandardSolo) ForgetSolo();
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
        var profile=OplooSave.Current;
        profile.countedBirds=profile.countedBus=0;
        profile.Track(watch,"",watch.Level==NightWatch.Difficulty.Normal?0:1,watch.Round);
        if(watch.pistolOnly) profile.pistolBest=Mathf.Max(profile.pistolBest,watch.Round);
        OplooSave.RecordRun(watch.Round,watch.Points,watch.Cleared,watch.Headshots,runSeconds,keys,names,counts);
        FinishReport();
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
        if(value && chart && guide.OpenedMap()) StoreGuide();
        if(chart) map.CloseKey(KeyName(Bind.Map));
        Cursor.lockState=value?CursorLockMode.None:CursorLockMode.Locked;
    }

    bool HandleMode(Keyboard key)
    {
        if(party.playing)
        {
            if(page==Page.Report && watch.Finished){MenuInput(key);return true;}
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
            if(watch.Finished)
            {
                Cursor.lockState=CursorLockMode.None;
                if(watch.Versus && PlayKillcam())
                {
                    if(Control(Bind.Interact).wasPressedThisFrame) EndReplay();
                }
                else MenuInput(key);
                return true;
            }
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
        if(mode==Mode.Survive && key.tabKey.wasPressedThisFrame) return true;
        if(Gamepad.current?.startButton.wasPressedThisFrame==true){SetPaused(true);return true;}
        if(key.escapeKey.wasPressedThisFrame || Control(Bind.Map).wasPressedThisFrame)
        {
            SetPaused(true,!key.escapeKey.wasPressedThisFrame);
            return true;
        }
        return false;
    }

    bool fireRequested,reloadRequested,meleeRequested,lungeRequested;
    void Advance(bool fire,bool reload,bool aim)
    {
        if(watch.Drinking || watchView.Drinking) fire=reload=aim=false;
        if(fire && watch.Ammo==0 && watch.Reserve==0 && watch.Reload<=0 && !watch.Out && !watch.HandsEmpty) watchView.DryFire();
        if(party.playing){SquadFrame(fire,reload,aim);return;}
        if(!watchView.Drinking && SwapPressed() && watch.Swap())
            fireRequested=reloadRequested=meleeRequested=false;
        if(!watch.Drinking && !watchView.Drinking) Interact();
        fireRequested|=fire;
        bool held=watch.Automatic && Control(Bind.Fire).isPressed;
        var direction=Quaternion.Euler(pitch,yaw,0)*Vector3.forward;
        if(!watchView.Drinking) watch.EquipmentInput(Control(Bind.Frag).wasPressedThisFrame,Control(Bind.Frag).isPressed,Control(Bind.Decoy).wasPressedThisFrame,
            transform.position,watch.Recoiled(direction));
        reloadRequested|=reload;
        if(MeleePressed){meleeRequested=true;lungeRequested=forwardKnife;}
        if(watch.Drinking || watchView.Drinking) fireRequested=reloadRequested=meleeRequested=held=lungeRequested=false;
        TakeSeat();
        watch.SettleRiders();
        int ticks=NightWatch.FrameTicks(ref accumulated,Time.deltaTime);
        if(!watch.Finished) runSeconds+=Mathf.Min(.15f,Time.deltaTime);
        while(ticks-->0)
        {
            watch.Tick(TickTime,TickPosition,direction,fireRequested,reloadRequested,meleeRequested,aim,held,lungeRequested);
            if(watch.RespawnPending)
            {
                body.enabled=false;
                transform.position=start;
                body.enabled=true;
                fallSpeed=0;
                StandStill();
                watch.RespawnPending=false;
            }
            fireRequested=reloadRequested=meleeRequested=false;
        }
        watch.ShowRiders((float)accumulated);
        MoveWithBus();
        if(!watch.Finished && !CustomMatch && !OplooSave.Scripted && watch.State==NightWatch.Phase.Break &&
            watch.Round!=savedBreak && SaveSolo()) savedBreak=watch.Round;
        TrackProgress(Time.deltaTime);
        if(watch.Finished && !runRecorded)
        {
            runRecorded=true;
            RecordRun();
        }
        FadeRoundLight(Time.deltaTime);
        AimView(aim && watch.MeleeTime<=0 && watch.Reload<=0 && !watch.Finished && !watch.HandsEmpty,watch.Finished?1:Time.deltaTime);
        watchView.Draw(watch,AimBlend);
        if(watch.Finished) Cursor.lockState=CursorLockMode.None;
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
            var sample=new MatchReport(OplooSave.Current,"");
            OplooSave.RecordRun(9,4820,213,47,5625f,new[]{"vespers","spark","op12"},
                new[]{"AK-74 RIFLE","MP5 TACTICAL","M1911 CLASSIC"},new long[]{118,72,23});
            OplooSave.Current.CreditWeapon(0,false,23,5);
            OplooSave.Current.CreditWeapon(1,false,72,12);
            OplooSave.Current.CreditWeapon(3,false,118,30);
            menuPreview=true;
            Switch(Mode.Menu);
            LateUpdate();
            yield return null;
            Capture("Nightfall.png",1600,900);
            Capture("MenuWide.png",2520,1080);
            Capture("MenuCompact.png",1024,768);
            // Exercise the same hit boxes used by mouse navigation in both directions.
            var savedPointer=pointer;
            focus=-1;
            WatchHud();
            foreach(var pair in new[]{(Item.Solo,Item.Party),(Item.Party,Item.Secondary),(Item.Secondary,Item.Party)})
            {
                var from=targets.Find(t=>t.item==pair.Item1).bounds;
                var to=targets.Find(t=>t.item==pair.Item2).bounds;
                pointer=from.center;
                WatchHud();
                pointer=(from.center+to.center)*.5f;
                WatchHud();
                if(At(pointer).item!=Item.None || retained.item!=pair.Item1 || menuIdle)
                    throw new System.InvalidOperationException("Menu gap changed focus or accepted a click");
                pointer=to.center;
                WatchHud();
                if(heardTarget.item!=pair.Item2 || retained.item!=Item.None)
                    throw new System.InvalidOperationException("Menu pointer failed to change selection");
            }
            pointer=savedPointer;
            focus=1;
            Capture("MultiplayerPreview.png",1600,900);
            focus=2;
            Capture("ExplorePreview.png",1024,768);
            Activate(Item.Solo);
            Capture("Singleplayer.png",1600,900);
            focus=0;
            // Capture the actual final display composite, including the native UI layer.
            LateUpdate();
            if(!Application.isBatchMode) ScreenCapture.CaptureScreenshot(System.IO.Directory.Exists("Build/Captures")
                ? "Build/Captures/SingleplayerNative.png" : "SingleplayerNative.png");
            yield return null;
            Activate(Item.Custom);
            Capture("Custom.png",1600,900);
            Capture("CustomCompact.png",1024,768);
            Activate(Item.Stats);
            Capture("ProfileOverview.png",1024,768);
            Activate(Item.Career,6);
            Capture("Leaderboard.png",1024,768);
            Activate(Item.Career,0);
            Capture("Stats.png",1600,900);
            Capture("StatsCompact.png",1024,768);
            for(int i=1;i<=2;i++)
            {
                Activate(Item.Career,i);LateUpdate();Capture($"Career{i}.png",1280,720);
            }
            Activate(Item.WeaponType);
            Capture("WeaponFilter.png",1024,768);
            if(targets.FindAll(t=>t.item==Item.WeaponGroup).Count!=WeaponTypes.Length)
                throw new System.InvalidOperationException("Weapon dropdown is missing categories");
            foreach(int group in new[]{7,8})
            {
                Activate(Item.WeaponGroup,group);
                Capture(group==7?"WonderWeapons.png":"LaunchersSpecials.png",1024,768);
                if(arsenal.Count!=2 || arsenal.Exists(row=>group==7?!NightWatch.Catalogue[row.gun].Wonder:!NightWatch.Catalogue[row.gun].LadderOnly))
                    throw new System.InvalidOperationException("Unexpected weapon group "+group);
                Activate(Item.WeaponType);
            }
            Activate(Item.WeaponGroup,0);
            WatchHud();
            Activate(Item.CamoGun,0);
            Capture("Career4.png",1280,720);
            Activate(Item.CamoMode,5);
            Capture("Mastery.png",1024,768);
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-oplooCamoReview")>=0)
            {
                Activate(Item.CamoGun,3);
                foreach(int finish in new[]{3,SaveData.Diamond})
                {
                    Restore(Item.Paint,finish);
                    WatchHud();
                    Capture(SaveData.FinishLabel(finish)+"Preview.png",1920,1080);
                }
                Activate(Item.CamoGun,0);
            }
            Activate(Item.CamoMode,0);
            Activate(Item.Back);
            Activate(Item.WeaponPage,1);
            WatchHud();
            int chosenGun=targets.Find(t=>t.item==Item.CamoGun).index;
            Activate(Item.CamoGun,chosenGun);
            Restore(Item.Paint,4);
            WatchHud();
            MoveFocus(0,1);
            if(focus<0 || targets[focus].item!=Item.Paint || targets[focus].index!=6)
                throw new System.InvalidOperationException("Camo navigation lost its column");
            MoveFocus(1,0);
            if(targets[focus].index!=7) throw new System.InvalidOperationException("Camo navigation lost its row");
            Activate(Item.Back);
            WatchHud();
            if(careerTab!=2 || weaponPage!=1 || focus<0 || targets[focus].item!=Item.CamoGun || targets[focus].index!=chosenGun)
                throw new System.InvalidOperationException("Weapon list did not restore the selection");
            Activate(Item.WeaponPage,-1);
            Activate(Item.CamoGun,3);
            Activate(Item.Paint,5);
            Activate(Item.CamoPage,3);
            Capture("WeaponCamos.png",1024,768);
            Activate(Item.CamoPage,4);
            Capture("VersusCamos.png",1600,900);
            OpenClasses();
            string original=classes[kit].Name;
            classes[kit].Name="Undo check";
            Activate(Item.ClassReset);
            Capture("ClassUndo.png",1024,768);
            Activate(Item.ClassUndo);
            if(classes[kit].Name!="Undo check") throw new System.InvalidOperationException("Class undo failed");
            classes[kit].Name=original;
            Activate(Item.ClassCamo,1);
            Capture("ClassCamo.png",1600,900);
            Activate(Item.ClassCamo,2);
            if(NightWatch.Catalogue[camoGun]!=classes[kit].Side) throw new System.InvalidOperationException("Secondary camo failed");
            Activate(Item.Back);
            Activate(Item.Back);
            Activate(Item.CamoPage,0);
            Activate(Item.Career,0);
            SaveData.MatchRecord Played(int i)=>new(){match="demo"+i,when=1767225600+i*5400,round=4+i*3,players=1+i%4,level=-(i%2),kills=40+i*61,heads=12+i*20,
                points=900,seconds=420+i*260,gun="AK-47",gunKills=20+i*30,xp=500+i*700,quests=i%4,
                stats=new NightWatch.RunStats{fired=300+i*90,landed=170+i*55,dealt=30000+i*52000,taken=i*120,blasts=i*4,knives=i*3,unhurt=3,streak=12+i*6,farthest=18+i*4.5f,earned=5200+i*6100,metres=600+i*410}};
            sample.Finish(OplooSave.Current,false,Played(5));
            if(sample.xp!=2615 || sample.Unlocks.Count<5 || sample.Next.Count==0)
                throw new System.InvalidOperationException("Solo after-action totals");
            foreach(int count in new[]{0,10})
            {
                var demo=new SaveData();
                lastReport=new MatchReport(demo,"");
                demo.CreditWeapon(0,false,count,0);
                demo.totalKills=count;
                lastReport.Finish(demo,false);
                Activate(Item.Report);
                Capture(count==0?"ReportEmpty.png":"ReportOne.png",1024,768);
                if(lastReport.Unlocks.Count!=count/10 || targets.Exists(t=>t.item==Item.RewardPage))
                    throw new System.InvalidOperationException("Unexpected reward pagination");
                Activate(Item.Back);
            }
            lastReport=sample;
            Activate(Item.Report);
            Capture("AfterAction.png",1600,900);
            Activate(Item.ReportTab,1);
            Capture("ReportStatistics.png",1600,900);
            Capture("ReportStatisticsCompact.png",1024,768);
            Activate(Item.ReportTab,0);
            Activate(Item.RewardPage,1);
            Capture("AfterActionCompact.png",1024,768);
            Activate(Item.Reward,RewardRows);
            Capture("RewardPreview.png",1024,768);
            Activate(Item.Back);
            WatchHud();
            if(rewardPage!=1 || focus<0 || targets[focus].item!=Item.Reward || targets[focus].index!=RewardRows)
                throw new System.InvalidOperationException("Report lost its reward");
            Activate(Item.Back);
            Capture("ProfileReport.png",1024,768);
            lastReport=null;
            // A full history, a card with something on it and two pages of the diary, without touching the save.
            var mine=OplooSave.Current;
            string untouched=JsonUtility.ToJson(mine);
            for(int i=0;i<9;i++) mine.AddRecord(Played(i));
            mine.pages=17;mine.gnomeQuests=1;
            Activate(Item.Career,7);
            Capture("History.png",1600,900);
            Capture("HistoryCompact.png",1024,768);
            Activate(Item.HistoryPick,2);
            Capture("HistoryMatch.png",1600,900);
            Activate(Item.Back);
            WatchHud();
            if(!targets.Exists(t=>t.item==Item.HistoryPick)) throw new System.InvalidOperationException("Match history lost its list");
            Activate(Item.Career,8);
            Activate(Item.RewardPick,11);
            if(mine.emblem!=11) throw new System.InvalidOperationException("Emblem was not put on");
            Capture("PlayerCard.png",1600,900);
            Capture("PlayerCardCompact.png",1024,768);
            Activate(Item.RewardKind,3);
            Activate(Item.RewardPick,6);
            Capture("PlayerGloves.png",1600,900);
            Activate(Item.Career,9);
            Capture("Diary.png",1600,900);
            Capture("DiaryCompact.png",1024,768);
            JsonUtility.FromJsonOverwrite(untouched,mine);
            OplooSave.Save();
            GloveRig.Dress();
            Activate(Item.Career,5);
            Capture("ManageProfile.png",1024,768);
            Activate(Item.ResetRecords);
            Capture("Confirm.png",1600,900);
            if(focus!=0 || targets[focus].item!=Item.Cancel) throw new System.InvalidOperationException("Unsafe reset focus");
            Activate(Item.Cancel);
            page=Page.Party;
            Capture("Multiplayer.png",1600,900);
            // Exercise a full discovery response without contacting the session service.
            for(int i=0;i<60;i++) party.rooms.Add(new OplooParty.Room {
                key="test"+i,name="Oploo "+(i+1),open=5,version=Application.version,
                mode=i%2==0?"Zombies":"Team Deathmatch"});
            party.rooms[2]=new OplooParty.Room{key="outdated",name="Earlier build",version="0.1.12",open=3};
            Capture("RoomBrowser.png",1024,768);
            TurnRooms(roomPages-1);
            Capture("RoomBrowserLast.png",1600,900);
            bool accessible=targets.Exists(t=>t.item==Item.Room && t.index==59);
            Activate(Item.RoomMode);
            Activate(Item.Joinable);
            Capture("RoomFilter.png",1024,768);
            if(visibleRooms.Count!=29 || visibleRooms.Contains(2) || visibleRooms.Contains(1))
                throw new System.InvalidOperationException("Room filters changed compatibility or mode");
            roomMode=0;
            joinableOnly=false;
            party.rooms.Clear();
            roomPage=0;
            if(!accessible) throw new System.InvalidOperationException("Last room was unreachable");
            page=Page.Settings;
            Capture("Settings.png",1600,900);
            Activate(Item.Reset);
            if(page!=Page.Confirm) throw new System.InvalidOperationException("Settings reset without confirmation");
            Capture("ConfirmSettings.png",1600,900);
            Activate(Item.Cancel);
            SelectTab(KeysTab);Capture("Keys.png",1600,900);
            Activate(Item.Tab2);
            Capture("Display.png",1600,900);
            Capture("DisplayCompact.png",1024,768);
            if(tab!=DisplayTab || !targets.Exists(t=>t.item==Item.Customize) || targets.Exists(t=>t.item==Item.ResetGraphics))
                throw new System.InvalidOperationException("Display preset controls");
            int preset=Value(Pref.Quality);
            values[(int)Pref.Quality]=CustomQuality;
            Capture("CustomGraphics.png",1600,900);
            Capture("CustomGraphicsCompact.png",1024,768);
            foreach(int i in graphicsRows)
                if(!targets.Exists(t=>t.item==Item.Option && t.index==i))
                    throw new System.InvalidOperationException("Missing graphics control "+i);
            if(OptionClick((int)Pref.Quality,trackLeft+10)!=-1 || OptionClick((int)Pref.Base,graphicsLeft+10)!=-1 ||
                OptionClick((int)Pref.Base,graphicsLeft+DisplayControl-10)!=1)
                throw new System.InvalidOperationException("Display arrow positions");
            Activate(Item.ResetGraphics);
            if(page!=Page.Confirm || pending!=Item.ResetGraphics) throw new System.InvalidOperationException("Custom reset confirmation");
            Activate(Item.Cancel);
            values[(int)Pref.Quality]=preset;
            CheckGraphics();
            SelectTab(4);Capture("HudSettings.png",1600,900);
            Capture("ColoursCompact.png",1024,768);
            SelectTab(3);Capture("Audio.png",1600,900);
            Capture("AudioCompact.png",1024,768);
            SelectTab(0);
        }
        Trial.Mark("menus",true);
        // Save file checks use the scripted temp path, never the real %APPDATA% save.
        bool saveOk=OplooSave.Verify();
        var reportData=new SaveData();
        var coopReport=new MatchReport(reportData,"squad");
        reportData.AddSquad("squad",3,20,5,1);
        reportData.AddSquad("squad",5,40,9,2);
        coopReport.Finish(reportData,false);
        var versusReport=new MatchReport(reportData,"versus");
        reportData.AddVersus("versus",true,10,2);
        versusReport.Finish(reportData,true);
        saveOk &= coopReport.xp==545 && versusReport.xp==460 && versusReport.earned[3]==100;

        // An unmodified round-one Custom match and its retry must both leave the save intact.
        string snapshot=JsonUtility.ToJson(OplooSave.Current);
        page=Page.Custom;
        Activate(Item.Start);
        RecordRun();
        Activate(Item.Primary);
        RecordRun();
        saveOk &= CustomMatch && currentReport==null && !personalBest && snapshot==JsonUtility.ToJson(OplooSave.Current);
        Switch(Mode.Menu);
        Activate(Item.Primary);
        saveOk &= !CustomMatch;
        watch.StageResidents(24);
        watch.SimulateLoadout(NightWatch.Catalogue[12],true,false,false);
        int beforeResume=watch.Ammo;
        bool continued=SaveSolo() && SaveSolo();
        Switch(Mode.Menu);
        Activate(Item.Solo);
        if(menuPreview) Capture("Continue.png",1024,768);
        continued &= checkpoint!=null;
        Activate(Item.ContinueRun);
        continued &= !CustomMatch && watch.Round==20 && watch.Enemies.Count==24 &&
            watch.Current==NightWatch.Catalogue[12] && watch.Ammo==beforeResume && !watch.InSquad;
        Debug.Log($"Solo checkpoint passed={continued}");
        saveOk &= continued && ForgetSolo();
        Switch(Mode.Menu);
        Activate(Item.Primary);
        // Use an isolated simulation to exercise partial refills and exhaustion.
        var supply=new NightWatch(new HousePaths());
        bool gunChecks=supply.VerifyGunplay(start);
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
        movement &= !low && Defaults[(int)Bind.Melee]==(int)Key.C;
        Debug.Log($"Movement jump={jumpPeak-floor} passed={movement}");
        gunChecks &= movement;
        bool payouts=Trial.Check("bodies",supply.VerifyBodyBlock) & gunChecks & Trial.Check("bonuses",()=>supply.VerifyBonuses(start));
        Trial.Mark("save and guns",payouts && saveOk);
        payouts &= RunParts("tally","feed","spread","sparrows","farmer","timing","foresight","footwork","versus","bots","upstairs");
        Trial.Mark("rules",payouts && saveOk);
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
        if(menuPreview)
        {
            // The HUD with every endless option on, and with one supply of ammo left to count.
            startingRound=1;
            rules=new NightWatch.MatchRules{Money=true,Health=true,Ammo=true,Sparrows=NightWatch.SparrowRule.Every};
            for(int i=0;i<3;i++)
            {
                if(i>0) rules.NoReloads=true;
                if(i>1) rules.Ammo=false;
                Switch(Mode.Survive);
                for(int t=0;t<30;t++) watch.Tick(TickTime,start,Vector3.forward,false);
                watchView.Draw(watch);
                LateUpdate();
                Capture(new[]{"EndlessReserve.png","EndlessAmmo.png","NoReloads.png"}[i],1600,900);
            }
            rules=NightWatch.MatchRules.Default;
        }
        startingRound=5;
        Switch(Mode.Survive);
        // Round 5 opens after BO2's two second round-start delay.
        for(int i=0;i<130;i++) watch.Tick(TickTime,start,Vector3.forward,false);
        bool custom=payouts && watch.Timer==0 && watch.State==NightWatch.Phase.Wave && watch.Enemies.Count>0 && dodge && ammoOk && watch.Round==5 && watch.Remaining==NightWatch.SquadTotal(5,1) && watch.Health==NightWatch.PlayerHealth;
        foreach(var item in NightWatch.Catalogue)
            custom &= item.LookScale(0)==1 && item.LookScale(.5f)<1 && item.LookScale(.5f)>item.LookScale(1) && item.LookScale(1)>0;
        Debug.Log($"Immediate start and ADS scales={custom}");
        var input=new SwapInput();
        bool swaps=input.Pressed(0,false,true) && !input.Pressed(.1f,false,true) && !input.Pressed(.18f,false,true)
            && input.Pressed(.4f,true,true) && !input.Pressed(.41f,true,false) && input.Pressed(.6f,true,false);
        Debug.Log($"Swap input passed={swaps}");
        custom &= swaps;
        custom &= SliderValue(-10)==2 && SliderValue(TrackWidth/2)==PlayerPrefsDefault && SliderValue(TrackWidth+10)==30;
        if(menuPreview)
        {
            watchView.Draw(watch);
            LateUpdate();
            custom &= Capture("RoundStart.png",1600,900);
            custom &= DangerViews();
            custom &= VerifyGuide();
            foreach(var tip in new[]{Guide.Tip.Shoot,Guide.Tip.Power,Guide.Tip.Juggernog})
            {
                guidePreview=tip;
                custom &= Capture($"Tip{tip}.png",1600,900);
            }
            custom &= Capture("TipCompact.png",1024,768);
            guidePreview=null;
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
                if((gun.Key=="op12" || gun.Key=="vespers") &&
                    System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-oplooCamoReview")>=0)
                {
                    int slot=System.Array.IndexOf(NightWatch.Catalogue,gun);
                    var rows=OplooSave.Current.progress;
                    int saved=rows[slot].paint;
                    try
                    {
                        foreach(int paint in new[]{3,SaveData.Diamond,38,39})
                        {
                            rows[slot].paint=paint;
                            watchView.Draw(showcase,1);
                            string label=gun.Key+SaveData.FinishLabel(paint);
                            custom &= Capture(label+"Sight.png",1600,900);
                            var rotation=view.transform.rotation;
                            try
                            {
                                view.transform.rotation=rotation*Quaternion.Euler(-16,62,0);
                                custom &= Capture(label+"Shade.png",1600,900);
                            }
                            finally {view.transform.rotation=rotation;}
                        }
                    }
                    finally {rows[slot].paint=saved;watchView.Draw(showcase);}
                }
                if(gun.Key=="op12") yield return PistolViews(showcase,start,result=>custom &= result);
                else
                {
                    custom &= Capture(gun.Key+".png",1600,900);
                    // Optional inspection pass on the actual first-person model, isolated from the real save.
                    if(gun.Key=="vespers" && System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-oplooCamoReview")>=0)
                    {
                        var progress=OplooSave.Current.progress;
                        int index=System.Array.IndexOf(NightWatch.Catalogue,gun),originalPaint=progress[index].paint;
                        try
                        {
                            foreach(int finish in new[]{1,2,3,SaveData.Diamond})
                            {
                                progress[index].paint=finish;
                                watchView.Draw(showcase);
                                custom &= Capture(SaveData.FinishLabel(finish)+".png",2560,1440);
                                yield return null;
                            }
                            for(int id=0;id<SaveData.Camos.Length;id++)
                            {
                                progress[index].paint=id+4;
                                watchView.Draw(showcase);
                                custom &= Capture($"Finish{id:00}.png",1280,720);
                                yield return null;
                                if(id==SaveData.Camos.Length-1)
                                {
                                    yield return new WaitForSecondsRealtime(.42f);
                                    custom &= Capture("GlintLater.png",1280,720);
                                }
                            }
                        }
                        finally {progress[index].paint=originalPaint;}
                    }
                    watchView.Draw(showcase,1);
                    if(gun.Class==NightWatch.WeaponClass.Sniper)
                    {
                        var live=watch;
                        watch=showcase;
                        AimView(true,1);
                        menuPreview=true;
                        custom &= watch.Scoped(AimBlend) && view.fieldOfView<normalFov*.4f;
                        custom &= Capture(gun.Key+"Aim.png",1600,900);
                        // The scope and the points board look the same with every sniper rifle.
                        bool once=gun.Key=="reiger";
                        if(once) custom &= Capture("ScopeCompact.png",1024,768) && Capture("ScopeWide.png",2520,1080);
                        AimView(false,1);
                        if(once)
                        {
                            showcase.PreviewAwards();
                            // The title of the round would cover the board when the test is quick.
                            bannerAt=-99;
                            watchView.Draw(showcase);
                            custom &= Capture("PointsStack.png",1600,900);
                        }
                        menuPreview=false;
                        overlay.Begin(false);
                        watch=live;
                    }
                    else custom &= Capture(gun.Key+"Aim.png",1600,900);
                    custom &= SightViews(showcase);
                }
                if(gun.Key=="schar")
                {
                    showcase.Tick(TickTime,start,view.transform.forward,true);
                    watchView.Draw(showcase);
                    custom &= showcase.Shots>0 && Capture("SCARFlash.png",1600,900);
                }
                showcase.SimulateReload();
                custom &= showcase.Reload>0;
                watchView.Draw(showcase);
                custom &= Capture(gun.Key+"Reload.png",1600,900);
            }
            yield return watchView.VerifyShotEffects(showcase,start,result=>custom &= result);
            yield return RayGunViews(showcase,start,result=>custom &= result);
            yield return WiekslagViews(showcase,start,result=>custom &= result);
            showcase.Reset(1);
            // Establish the path origin before asking for reachable pickup ground.
            showcase.Tick(TickTime,start,Vector3.forward,false);
            watchView.Draw(showcase);
            watchView.SettlePreview();
            // Inspect the four modelled pickups side by side, facing the camera.
            var cameraPosition=view.transform.position;
            var cameraRotation=view.transform.rotation;
            var row=start+Vector3.forward*1.52f;
            for(int i=0;i<4;i++)
            {
                if(!showcase.FuzzDrop(start,true)){custom=false;break;}
                var token=showcase.Pickups[i];
                token.kind=(NightWatch.Prize)i;
                token.point=row+Vector3.right*((i-1.5f)*.92f);
                token.life=20;
            }
            watchView.Draw(showcase);
            view.transform.position=row+Vector3.up*1.04f-Vector3.forward*2.52f;
            view.transform.LookAt(row+Vector3.up*.6f);
            custom &= Capture("PowerUps.png",1600,900);
            if(showcase.Pickups.Count==4)
            {
                showcase.Pickups[1].kind=NightWatch.Prize.Carpenter;
                view.transform.position=row+Vector3.left*.46f+Vector3.up*.92f-Vector3.forward*1.38f;
                view.transform.LookAt(row+Vector3.left*.46f+Vector3.up*.77f);
                watchView.Draw(showcase);
                custom &= Capture("Carpenter.png",1600,900);
            }
            view.transform.SetPositionAndRotation(cameraPosition,cameraRotation);
            menuPreview=true;
            watchView.Draw(watch);
            watchView.SettlePreview();
            SetPaused(true);
            LateUpdate();
            var before=watch.Timer;
            pointer=Centre(Item.Settings);
            var button=At(pointer);
            custom &= button.item==Item.Settings;
            Activate(button.item);
            Activate(Item.Tab1);
            Capture("Bindings.png",1600,900);
            custom &= InitialQuality(1024,8000,4,2073600)==0 && InitialQuality(4096,16000,8,2073600)==2 &&
                InitialQuality(12000,32000,16,2073600)==4 && RecommendLower(2,399,10) &&
                InitialQuality(8100,16000,8,2073600,"Intel(R) UHD Graphics 620")==0 && InitialQuality(8100,16000,8,2073600,"AMD Radeon(TM) Graphics")==0 &&
                InitialQuality(8100,16000,8,2073600,"Intel(R) Iris(R) Xe Graphics")==1 && InitialQuality(8100,16000,12,2073600,"Intel(R) Arc(TM) A750 Graphics")==3 &&
                InitialQuality(16300,32000,16,2073600,"AMD Radeon RX 6900 XT")==4 && InitialQuality(6000,16000,12,2073600,"NVIDIA GeForce RTX 3060 Laptop GPU")==2 &&
                RecommendLower(1,300,10) && !RecommendLower(0,300,10) && !RecommendLower(4,400,10);
            int original=bindings[0];
            Activate(Item.Binding,0);
            custom &= !Assign((int)Key.Escape,false) && Assign(bindings[1],false) && SharedBinding(0) && SharedBinding(1);
            custom &= Defaults[(int)Bind.AltMelee]==Side1;
            LateUpdate();
            Restore(Item.Binding,0);
            WatchHud();
            Capture("SharedKeys.png",1280,720);
            Activate(Item.Binding,0);
            int replacement=System.Array.Find(Defaults,b=>System.Array.IndexOf(bindings,b)<0);
            if(replacement==0) replacement=(int)Key.P;
            if(System.Array.IndexOf(bindings,replacement)<0)
                custom &= Assign(replacement,false) && bindings[0]==replacement;
            bindings[0]=original;
            listening=-1;
            Activate(Item.Back);
            LateUpdate();
            if(Value(Pref.Quality)>1 && Value(Pref.Quality)!=CustomQuality)
            {
                slowFps=32;
                Ask(Item.LowerQuality);
                LateUpdate();
                custom &= Capture("QualityAdvice.png",1280,720);
                Activate(Item.Cancel);
                LateUpdate();
            }
            pointer=Centre(Item.Stats);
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
        Trial.Mark("ammo, tips and arsenal",custom && saveOk);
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
        ok &= RunParts("scaling","paces","swings","custom","rules","spawns") && hurdle && window && landed && close && fast>0;
        Switch(Mode.Survive);
        if(menuPreview && SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            yield return CrawlerCheck(result=>ok &= result);
            Switch(Mode.Survive);
        }
        bool profileCombat=menuPreview && System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-oplooCombatPerf")>=0;
        if(profileCombat)
        {
            yield return ResidentCheck(result=>ok &= result);
            yield return BodyCheck(result=>ok &= result);
            Switch(Mode.Survive);
            watch.Reset(20);
            // Warm up to a representative crowd even when the spawn interval changes.
            for(int i=0;i<900 && watch.Enemies.Count<8 && !watch.Finished;i++)
            {
                watch.HoldHorde();
                watch.Tick(TickTime,start,Vector3.forward,false);
            }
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
            var previousPositions=new System.Collections.Generic.Dictionary<int,Vector3>();
            for(int frame=0;frame<420;frame++)
            {
                if(frame==60) timer.Restart();
                watch.HoldHorde();
                watch.Tick(TickTime,start,Vector3.forward,false);
                peak=Mathf.Max(peak,watch.Enemies.Count);
                foreach(var walker in watch.Enemies)
                {
                    previousPositions.TryGetValue(walker.slot,out var previous);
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
        Trial.Mark("garden",ok);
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
        Trial.Mark("five rounds",ok);
        if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            menuPreview=true;
            SetPaused(true);
            LateUpdate();
            ok &= Capture("Kills.png",1600,900);
            SetPaused(false);
            // Hell mussen: two birds over an open place at night with the ember atmosphere and
            // grade running, captured after a short settle so feather and air embers show.
            Vector3 origin=transform.position,clear=Vector3.zero;
            for(int a=0;a<12;a++)
            {
                var dir=Quaternion.Euler(0,a*30f,0)*Vector3.forward;
                var side=new Vector3(dir.z,0,-dir.x);
                var p0=origin+dir*4.4f+side*-.75f;
                var p1=origin+dir*6.2f+side*1.0f;
                if(Physics.Linecast(origin+Vector3.up*1.5f,p0+Vector3.up*.5f,1)) continue;
                if(Physics.Linecast(origin+Vector3.up*1.5f,p1+Vector3.up*.5f,1)) continue;
                if(Physics.Linecast(p0+Vector3.up*.5f,p1+Vector3.up*.5f,1)) continue;
                if(Physics.CheckSphere(p0+Vector3.up*.85f,.45f,1)) continue;
                if(Physics.CheckSphere(p1+Vector3.up*.85f,.45f,1)) continue;
                if(!Physics.Raycast(p0+Vector3.up*.5f,Vector3.down,out _,1.2f,1)) continue;
                if(!Physics.Raycast(p1+Vector3.up*.5f,Vector3.down,out _,1.2f,1)) continue;
                if(clear!=Vector3.zero) continue;
                clear=dir;
            }
            if(clear!=Vector3.zero)
            {
                yaw=Mathf.Atan2(clear.x,clear.z)*Mathf.Rad2Deg;
                pitch=-19;
                SetLight(true);
                nightProgress=1;
                ApplyLight(1);
                watch.PreviewSparrows(origin,clear);
                for(int f=0;f<18;f++) watch.PreviewSparrowsTick(transform.position,TickTime);
                sparrowBlend=1f;
                ApplySparrowAtmosphere();
                for(int f=0;f<45;f++)
                {
                    watchView.Draw(watch);
                    LateUpdate();
                    yield return null;
                }
                ok &= Capture("Sparrows.png",1600,900);
                // Birds and walkers at a heap of mussenvoer.
                watch.PreviewFeed(origin+clear*2.7f,-clear);
                pitch=27;
                for(int f=0;f<70;f++)
                {
                    watchView.Draw(watch);
                    LateUpdate();
                    yield return null;
                }
                ok &= Capture("Mussenvoer.png",1600,900);
                watch.Reset();
                sparrowBlend=0f;
                ApplySparrowAtmosphere();
                // The farmer thrusts, one pig scrapes the ground and one is on its way.
                watch.PreviewFarmer(origin,clear);
                pitch=6;
                for(int f=0;f<45;f++)
                {
                    watchView.Draw(watch);
                    LateUpdate();
                    yield return null;
                }
                ok &= Capture("Farmer.png",1600,900);
                watch.Reset();
            }
            else Debug.Log("Sparrow and farmer captures skipped: no clear lane");
        }
        Trial.Mark("animals",ok);
        ok &= RunParts("supplies","bus","giant","stats","history","quests");
        Trial.Mark("supplies, bus and giant",ok);
        Switch(Mode.Walk);
        ok &= mode==Mode.Walk && (transform.position-start).sqrMagnitude<.01f;
        body.enabled=false;
        transform.SetPositionAndRotation(WatchView.SchoolRoute.Along(-6)+Vector3.up*.12f,Quaternion.LookRotation(new(-.8f,0,-.6f)));
        body.enabled=true;
        for(int i=0;i<120;i++) Walk(Vector3.forward,true,1f/60);
        bool extension=Vector3.Distance(transform.position,WatchView.SchoolRoute.Along(8))<.5f;
        TapJump(1);
        Walk(Vector3.zero,false,.1f);
        extension &= !flying && transform.position.y>.22f;
        TapJump(1.2f);
        for(int i=0;i<60;i++) Fly(Vector3.up,true,1f/60);
        extension &= flying && transform.position.y>21;
        TapJump(3);TapJump(3.2f);
        extension &= !flying;
        for(int i=0;i<150;i++) Walk(Vector3.zero,false,1f/60);
        extension &= body.isGrounded;
        TapJump(7);TapJump(7.2f);
        for(int i=0;i<60;i++) Fly(Vector3.up,false,1f/60);
        extension &= flying && transform.position.y>7;
        for(int i=0;i<180 && flying;i++) Fly(Vector3.down,false,1f/60);
        extension &= !flying && body.isGrounded;
        // Continue through the junction and along Deken Schmerlingstraat to the school gate.
        for(int i=0;i<129;i++) Walk(Vector3.forward,true,1f/60);
        transform.rotation=Quaternion.LookRotation(new(-.6f,0,.8f));
        for(int i=0;i<146;i++) Walk(Vector3.forward,true,1f/60);
        transform.rotation=Quaternion.LookRotation(new(-.8f,0,-.6f));
        for(int i=0;i<203;i++) Walk(Vector3.forward,true,1f/60);
        transform.rotation=Quaternion.LookRotation(Vector3.left);
        for(int i=0;i<468;i++) Walk(Vector3.forward,true,1f/60);
        extension &= Vector3.Distance(transform.position,new Vector3(-222,0,-203.4f)+WatchView.SchoolRoute.Offset)<.6f;
        var schoolGate=transform.position;
        // Run through the two interiors in both directions. Use the same
        // controller as Explore to catch blocked thresholds and low lintels.
        foreach(var (along,side,steps) in new[]{(69,7,154),(101,14,120)})
        {
            var entry=WatchView.SchoolRoute.Along(along,side);
            var direction=(WatchView.SchoolRoute.Along(along,side+1)-entry).normalized;
            body.enabled=false;
            transform.SetPositionAndRotation(entry+Vector3.up*.1f,Quaternion.LookRotation(direction));
            body.enabled=true;
            for(int i=0;i<steps;i++) Walk(Vector3.forward,true,1f/60);
            bool through=Vector3.Distance(transform.position,entry+direction*(steps*7f/60))<.42f;
            transform.rotation=Quaternion.LookRotation(-direction);
            for(int i=0;i<steps;i++) Walk(Vector3.forward,true,1f/60);
            through &= Vector3.Distance(transform.position,entry)<.42f;
            Debug.Log($"Vloetweg interior {along} round trip={through}");
            extension &= through;
        }
        body.enabled=false;
        transform.position=schoolGate;
        body.enabled=true;
        Debug.Log($"School route and flight passed={extension} at {transform.position}");
        ok &= extension;
        if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            map.Show(true);
            ok &= Capture("SchoolMap.png",1600,900);
            map.Show(false);
            body.enabled=false;
            transform.SetPositionAndRotation(new Vector3(12,.15f,148),Quaternion.identity);
            body.enabled=true;
            yaw=0;pitch=8;
            LateUpdate();
            ok &= Capture("ExploreSquare.png",1600,900);
            for(int i=0;i<24;i++) Walk(Vector3.right,false,1f/60);
            LateUpdate();
            ok &= Capture("ExploreStrafe.png",1600,900);
            hidePlayer=true;
            LateUpdate();
            foreach(var part in avatar) ok &= !part.enabled;
            ok &= Capture("ExploreHidden.png",1600,900);
            hidePlayer=false;
            void StreetShot(string file,Vector3 from,Vector3 to)
            {
                body.enabled=false;
                transform.position=from-Vector3.up*1.52f;
                body.enabled=true;
                view.transform.position=from;
                view.transform.LookAt(to);
                WatchHud();
                ok &= Capture(file+".png",1600,900);
            }
            void DistrictShot(string file,Vector3 from,Vector3 to)
                =>StreetShot(file,from+WatchView.SchoolRoute.Offset,to+WatchView.SchoolRoute.Offset);
            StreetShot("GrotestraatDay",new Vector3(-21,0,-79)+Vector3.up*3,
                WatchView.SchoolRoute.Start);
            StreetShot("Vloetweg",WatchView.SchoolRoute.Along(42)+Vector3.up*2,WatchView.SchoolRoute.Along(73)+Vector3.up*2);
            StreetShot("StreetNames",WatchView.SchoolRoute.Along(25,-1)+Vector3.up*1.75f,WatchView.SchoolRoute.Along(28.3f,-4.76f)+Vector3.up*2.7f);
            StreetShot("ChurchShelter",Shuttle.AtStop(1).Position-CompactVillage.Shift+new Vector3(-3,1.7f,0),Shuttle.AtStop(1).Position-CompactVillage.Shift+new Vector3(5,1.6f,2));
            StreetShot("Wielertroon",WatchView.SchoolRoute.Along(34,4)+Vector3.up*1.8f,WatchView.SchoolRoute.Monument+Vector3.up*3.55f);
            DistrictShot("School",new(-224,2,-202),new(-222,2,-219));
            StreetShot("VloetwegGardens",WatchView.SchoolRoute.Along(105,4)+Vector3.up*2,WatchView.SchoolRoute.Along(104,-10)+Vector3.up*3);
            DistrictShot("Allotments",new(-133,1.75f,-255),new(-141,1.55f,-239));
            DistrictShot("SchoolDistrict",new(-190,122,-237),new(-190,0,-236));
            StreetShot("AVIA",WatchView.SchoolRoute.Along(105,-4)+Vector3.up*2,WatchView.SchoolRoute.Along(107,8)+Vector3.up*2);
            StreetShot("SuperPlus",WatchView.SchoolRoute.Along(69,4)+Vector3.up*2,WatchView.SchoolRoute.Along(68,-9)+Vector3.up*2);
            DistrictShot("Chapel",new(-252,1.9f,-272),new(-261,1.64f,-271));
            DistrictShot("Playground",new(-250,2,-232),new(-231,2,-234));
            StreetShot("Cafe",WatchView.SchoolRoute.Along(73,-4)+Vector3.up*2,WatchView.SchoolRoute.Along(73,12)+Vector3.up*3);
            void Detail(string file,float x,float z,float height,float targetX,float targetZ,float targetHeight)
                =>StreetShot(file,WatchView.SchoolRoute.Along(x,z)+Vector3.up*height,
                    WatchView.SchoolRoute.Along(targetX,targetZ)+Vector3.up*targetHeight);
            Detail("PinDay",107.59f,7.22f,1.53f,107.59f,8.35f,1.55f);
            Detail("BikeDetail",40.55f,-3.36f,1.31f,42.71f,-6.12f,.75f);
            Detail("WorkshopDay",101,19.7f,1.68f,103.3f,23,1.36f);
            DistrictShot("MatthiasEntrance",new(-209.3f,1.62f,-208.78f),new(-214.6f,2.81f,-217));
            StreetShot("NeijeWaard",WatchView.SchoolRoute.Along(86,-3)+Vector3.up*2,WatchView.SchoolRoute.Along(74,11)+Vector3.up*3.82f);
            StreetShot("TerraceClose",WatchView.SchoolRoute.Along(81,2)+Vector3.up*1.72f,WatchView.SchoolRoute.Along(73,8)+Vector3.up*2.09f);
            StreetShot("Joosten",WatchView.SchoolRoute.Along(111,-6)+Vector3.up*2.33f,WatchView.SchoolRoute.Along(111,11)+Vector3.up*3.75f);
            DistrictShot("SchoolCourt",new(-247,3.8f,-245),new(-239,1.25f,-241));
            DistrictShot("Blauwstraat",new(-248,2,-226),new(-260,2,-238));
            StreetShot("VloetwegStop",WatchView.SchoolRoute.Along(Shuttle.Vloetweg-3,-2)+Vector3.up*1.8f,WatchView.SchoolRoute.Along(Shuttle.Vloetweg,6)+Vector3.up*1.52f);
            StreetShot("GP",WatchView.SchoolRoute.Along(131,-1)+Vector3.up*2,WatchView.SchoolRoute.Along(135,15)+Vector3.up*2);
            StreetShot("ErmensGarden",WatchView.SchoolRoute.Along(32,-12.1f)+Vector3.up*2.35f,WatchView.SchoolRoute.Along(40,-9)+Vector3.up*2.65f);
            DistrictShot("HedgeClose",new(-257.2f,1.62f,-266),new(-261,.95f,-268));
            DistrictShot("ShedClose",new(-133,1.7f,-241.2f),new(-130.2f,1.2f,-237));
            DistrictShot("KitchenGarden",new(-139,1.9f,-277),new(-134,.3f,-271.5f));
            Detail("BorderClose",37,1.6f,1.62f,34,4.18f,.3f);
            StreetShot("Bikes",WatchView.SchoolRoute.Along(48,4)+Vector3.up*2,WatchView.SchoolRoute.Along(44,-6)+Vector3.up*2);
            SetLight(true);
            Detail("PinNight",107.59f,7.22f,1.53f,107.59f,8.35f,1.55f);
            Detail("WorkshopNight",101,19.7f,1.68f,103.3f,23,1.36f);
            Detail("BikeShopNight",48,4,2,44,-6,2);
            StreetShot("TerraceNight",WatchView.SchoolRoute.Along(72,-3)+Vector3.up*2,WatchView.SchoolRoute.Along(73,11)+Vector3.up*2.25f);
            StreetShot("StationNight",WatchView.SchoolRoute.Along(100,-3)+Vector3.up*2,WatchView.SchoolRoute.Along(105,10)+Vector3.up*2);
            StreetShot("CafeInside",WatchView.SchoolRoute.Along(69,11.7f)+Vector3.up*1.75f,WatchView.SchoolRoute.Along(69,19)+Vector3.up*1.37f);
            Detail("CafeBar",69,11.9f,1.62f,71.6f,13.3f,1.4f);
            Detail("CafeBooth",69,15,1.62f,72.2f,17,.75f);
            StreetShot("GarageInside",WatchView.SchoolRoute.Along(101,16)+Vector3.up*1.75f,WatchView.SchoolRoute.Along(101,24)+Vector3.up*1.37f);
        }
        Trial.Mark("school district",ok);
        Debug.Log($"Survival passed={ok} failed={Trial.Failures}");
        Application.Quit(ok?0:1);
    }
}
