using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Everything drawn over the game itself: the start, pause and defeat menus, and the
// in-match HUD. Positions are in the overlay's design units, at least 1080 x 800.
public partial class VillageWalk
{
    static Color Ink=>Theme.Panel;
    static Color Gold=>Theme.Lamp;
    static Color Ember=>Theme.Danger;
    static Color Mist=>Theme.Chalk;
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
    // The key to throw with, then one icon for each one left. Returns the left edge.
    float Throwables(float right,float y,string key,int icon,int count,Color tint)
    {
        const float Size=32,Step=33;
        for(int i=0;i<Mathf.Max(1,count);i++)
        {
            float cx=right-Size*.5f-i*Step;
            if(count>0) overlay.PerkIcon(icon,cx+1.5f,y+18,Size,new Color(0,0,0,.75f));
            overlay.PerkIcon(icon,cx,y+16,Size,count>0?tint:Theme.Fade(Theme.Haze,.28f));
        }
        float left=right-Size-(Mathf.Max(1,count)-1)*Step-8-overlay.KeyWidth(key,24);
        overlay.Key(left,y+4,24,key);
        return left;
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
    void DrawFps(float y)
    {
        if(fpsSmooth<=0f) return;
        Caption(28,y,130,24,$"{Mathf.RoundToInt(fpsSmooth)} FPS",16,Theme.Haze);
    }

    void WatchHud()
    {
        targets.Clear();
        if(overlay==null)
        {
            overlay=Startup.Take();
            // The name is already in its place after loading, so the menu does not slide in.
            if(overlay!=null) menuAt=-1;
            else overlay=new NightOverlay();
        }
        TrackFps();
        bool show=!map.Visible && (paused || mode!=Mode.Walk || !hideLabels);
        overlay.Begin(show);
        if(!show) return;
        float scale=Mathf.Min(view.pixelWidth/1080f,view.pixelHeight/800f);
        if(page!=focusPage)
        {
            ResetFocus();
            focusPage=page;
            if(page!=Page.Classes) gunStage?.Clear();
        }
        bool scores=testScores || Keyboard.current?.tabKey.isPressed==true;
        bool gameplay=mode==Mode.Survive && !paused && !squadMenu && !watch.Finished && !watch.Out && !scores;
        if(gameplay) scale=Mathf.Min(scale*Value(Pref.Scale)*.01f,view.pixelWidth/1080f,view.pixelHeight/700f);
        overlay.Scale(scale);
        drawnScale=scale;
        float w=view.pixelWidth/scale,h=view.pixelHeight/scale;
        if(mode==Mode.Survive && watch.Versus && !watch.Out && !watch.Finished) Blindness(w,h);
        if(mode==Mode.Walk && !paused) ExploreHud(w,h);
        else if(page!=Page.Home)
        {
            Backdrop(w,h);
            DrawPage(w,h);
            ChatHud(w,h);
        }
        else if(squadMenu) SquadMenu(w,h);
        else if(party.playing && (scores || watch.Finished || watch.Out))
        {
            if(watch.Out && !watch.Finished && !scores)
            {
                SquadHud(w,h);
                // Lift the chat above the spectator panel.
                ChatHud(w,h-160);
            }
            else Scoreboard(w,h);
        }
        else if(mode==Mode.Menu) StartMenu(w,h);
        else if(paused) PauseMenu(w,h);
        else if(watch.Finished) DefeatMenu(w,h);
        else MatchHud(w,h);
        overlay.End();
    }

    // Night falls over the scene behind every full page.
    void Backdrop(float w,float h)
    {
        overlay.Panel(0,0,w,h,Theme.Fade(Theme.Night,mode==Mode.Menu?.68f:.82f));
    }

    void ExploreHud(float w,float h)
    {
        string place=WalkPlace();
        overlay.Sign(28,24,overlay.SignWidth(place,54),54,place);
        if(showFps) DrawFps(88);
        float x=28;
        void Hint(string key,string label)
        {
            float cap=overlay.KeyWidth(key,26),text=overlay.Measure(label,17);
            overlay.Key(x,h-52,26,key);
            Caption(x+cap+8,h-54,text+20,30,label,17,Theme.Chalk);
            x+=cap+text+32;
        }
        overlay.Wash(0,h-74,w,74,Theme.Fade(Theme.Night,.8f),w*.55f,w*.45f);
        Hint("Esc","Pause");
        Hint(KeyName(Bind.Map),"Map");
        Hint(KeyName(Bind.Light),"Day or dusk");
        Hint(KeyName(Bind.Reload),"Back to start");
        Hint(KeyName(Bind.Labels),"Hide this");
        Hint("Tab","Main menu");
    }

    const float MenuWidth=400;
    internal const float MenuEdge=.074f;
    float MenuLeft(float w)
    {
        float x=MenuEdge*w;
        if(enabled) x-=16*Mathf.Pow(1-Mathf.Clamp01((Time.unscaledTime-menuAt)/.18f),2);
        return x;
    }
    void MenuShade(float w,float h)
    {
        if(mode!=Mode.Menu) overlay.Panel(0,0,w,h,Theme.Fade(Theme.Night,.62f));
        overlay.Wash(0,0,w*.72f,h,Theme.Fade(Theme.Night,.98f),w*.28f,w*.44f);
    }

    void StartMenu(float w,float h)
    {
        MenuShade(w,h);
        float x=MenuLeft(w),y=h*.5f-318;
        overlay.GameName(x,y);
        float row=y+334;
        MenuButton(Item.Solo,x,row,"Singleplayer",true);row+=66;
        MenuButton(Item.Party,x,row,"Multiplayer",false);row+=66;
        if(party.CanRetry){MenuButton(Item.Rejoin,x,row,"Rejoin last match",false,Gold);row+=66;}
        row+=12;
        SmallButton(Item.Settings,x,row,"Settings");
        SmallButton(Item.Stats,x+134,row,"Stats");
        SmallButton(Item.Quit,x+268,row,"Quit game");
        overlay.Right(w-28,h-46,24,"Version "+Application.version,16,Theme.Haze);
    }
    void PauseMenu(float w,float h)
    {
        MenuShade(w,h);
        float x=MenuLeft(w),y=h*.5f-262;
        bool walk=mode==Mode.Walk;
        overlay.Village(x,y,66);
        Caption(x-2,y+82,600,112,"Paused",92,Theme.Chalk);
        if(walk) Caption(x,y+194,590,34,WalkPlace(),20,Theme.Haze);
        else RunLine(x,y+200,("Round",(watch.Round+(watch.State==NightWatch.Phase.Break?1:0)).ToString()),("Kills",watch.Cleared.ToString("N0")),("Points",Money(watch.Points)),
            ("Difficulty",NightWatch.LevelName(watch.Level)));
        float row=y+278;
        MenuButton(Item.Primary,x,row,"Resume",true);
        MenuButton(Item.Secondary,x,row+66,walk?"Main menu":"End run and leave",false);
        SmallButton(Item.Settings,x,row+144,"Settings");
        SmallButton(Item.Stats,x+134,row+144,"Stats");
        SmallButton(Item.Quit,x+268,row+144,"Quit game");
    }
    void DefeatMenu(float w,float h)
    {
        MenuShade(w,h);
        float x=MenuLeft(w),y=h*.5f-290;
        float sign=NightOverlay.VillageWidth(66);
        overlay.Village(x,y,66,true);
        Caption(x-2,y+80,700,112,"Game over",92,Theme.Danger);
        int lasted=Mathf.Max(0,watch.Round-1);
        Caption(x,y+180,640,38,lasted==0?"You fell in the first round":$"You survived {lasted} round{(lasted==1?"":"s")}",27,Theme.Chalk);
        RunLine(x,y+236,("Kills",Mathf.Max(0,lastRunKills).ToString("N0")),("Headshots",Mathf.Max(0,lastRunHeadshots).ToString("N0")),
            ("Points",Money(lastRunPoints)),("Time",FormatPlayTime(lastRunSeconds)),("Difficulty",NightWatch.LevelName(watch.Level)));
        if(personalBest)
        {
            overlay.Board(x+sign+18,y+17,204,34,Gold);
            Caption(x+sign+18,y+16,204,34,"New personal best",18,Theme.SignInk,true);
        }
        float row=y+326;
        MenuButton(Item.Primary,x,row,"Play again",true);
        MenuButton(Item.Secondary,x,row+66,"Main menu",false);
        SmallButton(Item.Settings,x,row+144,"Settings");
        SmallButton(Item.Stats,x+134,row+144,"Stats");
        SmallButton(Item.Quit,x+268,row+144,"Quit game");
    }
    const string Endless="endless";
    string Money(int points)=>watch.UnlimitedMoney?Endless:Mathf.Max(0,points).ToString("N0");
    void RunLine(float x,float y,params (string label,string value)[] cells)
    {
        foreach(var cell in cells)
        {
            float wide=30*1.4f;
            if(cell.value==Endless) overlay.Infinite(x-1,y+3,30,Theme.Chalk);
            else {Caption(x,y-2,160,38,cell.value,30,Theme.Chalk);wide=overlay.Measure(cell.value,30);}
            Caption(x,y+33,160,22,cell.label,16,Theme.Haze);
            x+=Mathf.Max(wide,overlay.Measure(cell.label,16))+42;
        }
    }

    static string FormatPlayTime(float seconds)
    {
        int total=Mathf.Max(0,Mathf.FloorToInt(seconds));
        int hours=total/3600,minutes=total/60%60;
        return hours>0?$"{hours}h {minutes:00}m":$"{minutes}m {total%60:00}s";
    }

    // Full records page opened with Stats (start, pause and death menus).
    void DrawRecordsPage(float x,float y,float pw)
    {
        var data=OplooSave.Current;
        float left=pw*.62f-12,right=pw-left-24,rx=x+left+24;
        void Row(float at,float top,float width,string label,string value)
        {
            Caption(at+24,top,width*.6f,42,label,19,Theme.Haze);
            overlay.Right(at+width-24,top,42,value,22,Theme.Chalk);
        }
        void Best(float at,float width,string title,int round)
        {
            overlay.Board(at,y,width,412,Theme.Panel);
            Caption(at+24,y+16,300,34,title,26,Theme.Chalk);
            overlay.DigitsRight(at+width-24,y+16,Mathf.Max(0,round).ToString(),84,Gold);
            Caption(at+24,y+62,260,28,"Highest round reached",18,Theme.Haze);
            Fill(at+24,y+132,width-48,1,Theme.Line);
        }
        int best=-1;
        for(int i=0;i<data.weaponKills.Length && i<data.weaponNames.Length;i++)
            if(best<0 || data.weaponKills[i]>data.weaponKills[best]) best=i;
        Best(x,left,"Singleplayer",data.highestRound);
        if(data.EndlessBest)
        {
            Row(x,y+140,left,"Best score","");
            overlay.Infinite(x+left-24-44,y+146,30,Theme.Chalk);
            if(data.bestEarned>0) overlay.Right(x+left-82,y+140,42,$"{data.bestEarned:N0} without endless money",17,Theme.Haze);
        }
        else Row(x,y+140,left,"Best score",Mathf.Max(0,data.bestScore).ToString("N0"));
        Row(x,y+178,left,"Kills",System.Math.Max(0L,data.totalKills).ToString("N0"));
        Row(x,y+216,left,"Headshots",System.Math.Max(0L,data.headshots).ToString("N0"));
        Row(x,y+254,left,"Runs",Mathf.Max(0,data.totalRuns).ToString("N0"));
        Row(x,y+292,left,"Time played",FormatPlayTime(data.totalPlaySeconds));
        Row(x,y+330,left,"Favourite weapon",string.IsNullOrEmpty(data.favouriteWeapon)?"None yet":data.favouriteWeapon);
        Row(x,y+368,left,"Kills with top weapon",best<0?"0":data.weaponKills[best].ToString("N0"));
        Best(rx,right,"Multiplayer",data.coopRound);
        Row(rx,y+140,right,"Kills",data.coopKills.ToString("N0"));
        Row(rx,y+178,right,"Headshots",data.coopHeads.ToString("N0"));
        Row(rx,y+216,right,"Revives",data.coopRevives.ToString("N0"));
        if(RecordNoticeActive) Caption(x,y+424,pw,34,recordNotice,19,Gold);
        PageButton(Item.ResetRecords,x+pw-190,190,"Reset stats");
    }

    // Recent hits keep the attacker's position, so the arc swings as you turn.
    readonly List<(Vector3 from,float at)> wounds=new();
    int hudHealth=-1;
    // The health bar shows up when something happens to you and leaves again when you are fine.
    const float HealthTime=3,HealthFade=.6f;
    float healthAt=-99;
    const float WoundTime=1.6f;
    void TrackWounds(float now)
    {
        wounds.RemoveAll(hit=>now-hit.at>WoundTime);
        if(hudHealth>0 && watch.Health<hudHealth)
        {
            var shooter=watch.Versus?party.people.Find(m=>m.slot==watch.HitFrom):null;
            if(shooter!=null)
            {
                if(wounds.Count>=4) wounds.RemoveAt(0);
                wounds.Add((shooter.position,now));
            }
            // Zombies and hell mussen only hurt at arm's length: prefer the one mid-swing.
            float best=4.5f;
            bool found=false;
            Vector3 from=default;
            foreach(var e in watch.Enemies)
            {
                float reach=(e.position-transform.position).magnitude-(e.swing>0?2:0);
                if(reach>=best) continue;
                best=reach;from=e.position;found=true;
            }
            // Nobody that close: then it was the giant or one of his stones.
            if(!found && watch.giant.Fighting && HousePaths.South(transform.position)){from=watch.giant.now.position;found=true;}
            if(found)
            {
                if(wounds.Count>=4) wounds.RemoveAt(0);
                wounds.Add((from,now));
            }
        }
        if(hudHealth>=0 && watch.Health!=hudHealth) healthAt=now;
        hudHealth=watch.Health;
    }
    void DrawWounds(float cx,float cy,float now)
    {
        if(!On(Pref.Hits)) return;
        foreach(var hit in wounds)
        {
            Vector3 local=transform.InverseTransformPoint(hit.from);
            float age=(now-hit.at)/WoundTime;
            overlay.HurtArc(cx,cy,Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg,.95f*(1-age*age));
        }
    }

    float giantShown=1;
    void GiantBar(float x0,float now)
    {
        var giant=watch.giant;
        const float Width=460;
        float share=giant.Share;
        // The lost part drains a moment later, so that one sees what a hit was worth.
        giantShown=share>giantShown?share:Mathf.MoveTowards(giantShown,share,Time.unscaledDeltaTime*.12f);
        overlay.Label(x0-Width/2,18,Width,30,"Tôntje d'n Giant",24,Theme.Chalk,true);
        Fill(x0-Width/2-3,50,Width+6,16,Theme.Fade(Theme.Night,.85f));
        if(giantShown>0) Fill(x0-Width/2,53,Mathf.Max(10,Width*giantShown),10,Theme.Fade(Theme.Chalk,.55f));
        var heat=giant.now.broken?Color.Lerp(Theme.Danger,Gold,.35f+.35f*Mathf.Sin(now*9)):Gold;
        if(share>0) Fill(x0-Width/2,53,Mathf.Max(10,Width*share),10,heat);
        overlay.Panel(x0-1,50,2,16,Theme.Fade(Theme.Night,.9f));
    }

    void MatchHud(float w,float h)
    {
        const float Edge=48;
        // Corners darken just enough for lettering over a bright scene; the view stays clear.
        overlay.Panel(0,0,w,h,Theme.Fade(Theme.Night,.6f),false,true);
        if(watch.Scoped(AimBlend))
        {
            bool sniper=watch.Current.Class==NightWatch.WeaponClass.Sniper;
            overlay.Scope(w,h,sniper,Mathf.InverseLerp(.8f,1,AimBlend));
            if(Zooming)
            {
                string key=KeyName(Bind.Sprint),zoom=watch.Magnification.ToString("0.#",System.Globalization.CultureInfo.InvariantCulture)+"x";
                float cap=overlay.KeyWidth(key,24),left=w/2-(cap+8+overlay.Measure(zoom,20))*.5f,top=h/2+Mathf.Min(w,h)*.32f;
                overlay.Key(left,top,24,key);
                Caption(left+cap+8,top-3,80,30,zoom,20,Theme.Chalk);
            }
        }
        float now=Time.unscaledTime,x0=w/2,y0=h/2;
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
        TrackWounds(now);
        float hurt=Mathf.Clamp01((watch.Hurt-.5f)/.6f);
        bool low=watch.Health<=watch.MaxHealth/4;
        float lowHealth=low?Mathf.Clamp01(1-watch.Health/Mathf.Max(1,watch.MaxHealth/4f)):0;
        float beat=Heartbeat(now);
        float edge=Mathf.Clamp01(hurt*.92f+lowHealth*(.10f+.26f*beat));
        if(edge>.01f) overlay.Panel(0,0,w,h,new Color(.82f,.06f,.02f,edge),false,true);
        DrawWounds(x0,y0,now);
        if(party.playing) SquadHud(w,h);
        ChatHud(w,h);

        float throb=.5f+.5f*Mathf.Sin(now*5.2f);
        if(watch.Versus) hudRound=watch.Round;
        else if(intermission)
        {
            hudRound=watch.Round;
            int countdown=Mathf.CeilToInt(Mathf.Max(0,watch.Timer));
            overlay.Banner(x0,h*.16f,watch.Round+1,
                watch.IncomingSparrow?countdown>0?$"The flock comes in {countdown}":"The flock is coming":countdown>0?$"Starts in {countdown}":null,.84f+.16f*(1-throb));
        }
        else if(watch.Round!=hudRound || hudPhase!=NightWatch.Phase.Wave)
        {
            hudRound=watch.Round;
            bannerAt=now-.2f;
        }
        if(watch.State==NightWatch.Phase.Wave && !watch.Versus && now-bannerAt<2.4f)
        {
            float age=now-bannerAt;
            overlay.Banner(x0,h*.16f,watch.Round,watch.SparrowRound?"The flock is coming":null,
                Mathf.Clamp01(age/.12f)*Mathf.Clamp01((2.4f-age)/.4f),watch.SparrowRound?"Hell mussen":null);
        }
        hudPhase=watch.State;
        if(watch.giant.Fighting) GiantBar(x0,now);

        // Bottom left: the round, then what is keeping you alive.
        bool showTally=!watch.Versus && (watch.Timer<=0 || watch.Timer>1.8f || Mathf.FloorToInt(watch.Timer/.3f)%2==0);
        if(showTally && watch.SparrowRound && watch.State==NightWatch.Phase.Wave)
        {
            // The tally counts the hell mussen still in the air.
            overlay.Digits(Edge,h-158,watch.Remaining.ToString(),82,Theme.Danger);
            Caption(Edge+overlay.Measure(watch.Remaining.ToString(),82)+14,h-106,160,24,"mussen left",18,Theme.Chalk);
        }
        else if(showTally) overlay.Tally(Edge,h-150,watch.Round+(intermission?1:0));
        if(watch.Rules.Health)
        {
            Fill(Edge-2,h-42,172,13,Theme.Fade(Theme.Night,.8f));
            Fill(Edge,h-40,168,9,Theme.Chalk);
            overlay.Infinite(Edge+180,h-47,22,Theme.Chalk);
        }
        else if(low || now-healthAt<HealthTime+HealthFade)
        {
            float seen=low?1:Mathf.Clamp01((HealthTime+HealthFade-(now-healthAt))/HealthFade);
            float full=watch.MaxHealth>NightWatch.PlayerHealth?240:168;
            var bar=low?Color.Lerp(Theme.Danger,Theme.Chalk,beat*.45f):Theme.Chalk;
            Fill(Edge-2,h-42,full+4,13,Theme.Fade(Theme.Night,.8f*seen));
            Fill(Edge,h-40,Mathf.Max(9,full*watch.Health/watch.MaxHealth),9,Theme.Fade(bar,seen));
            Caption(Edge+full+12,h-48,60,24,watch.Health.ToString(),17,Theme.Fade(bar,seen));
        }

        // Bottom right: points, then the gun in your hands.
        float right=w-Edge;
        overlay.Splash(right-190,h-286,230,120,.6f);
        if(!watch.Versus)
        {
            float kick=overlay.PointBurst(right-overlay.ScoreWidth(watch.Points,watch.UnlimitedMoney),h-232,watch,now);
            overlay.HudScore(right,h-262,watch.Points,Mathf.Max(pop*.5f,kick),watch.UnlimitedMoney);
        }
        else if(watch.Mode==NightWatch.Contest.GunGame && party.Local.tier+1<NightWatch.Ladder.Length)
        {
            string next="Next: "+ShortName(NightWatch.Ladder[party.Local.tier+1]);
            float line=overlay.Measure(next,17);
            overlay.Smear(right-line-26,h-204,line+44,30,Theme.Fade(Theme.Night,.9f));
            overlay.Right(right,h-202,26,next,17,Theme.Chalk);
        }
        if(watch.HandsEmpty) overlay.Right(right,h-172,26,"In the Pack-a-Punch",18,Theme.Chalk);
        else if(watch.Current!=null)
        {
            string label=watch.Packed?watch.Current.Packed:watch.Current.Name;
            if(watch.Fitted!=NightWatch.Mod.None) label+="  +  "+watch.ModName;
            overlay.Right(right,h-172,26,label,18,watch.Packed?Gold:Theme.Chalk);
        }
        bool empty=watch.Ammo<=0,thin=watch.Ammo<=Mathf.Max(1,watch.Capacity/4);
        if(!watch.HandsEmpty) overlay.HudAmmo(right,h-152,watch.Ammo,watch.Reserve,empty?Theme.Danger:thin?Gold:Theme.Chalk,watch.Rules.NoReloads,watch.Rules.Ammo);
        // Against other players your class decides what you throw, and in gun game there is nothing.
        float belt=right+20;
        if(watch.Mode!=NightWatch.Contest.GunGame)
        {
            int first=(int)watch.FirstThrow,second=(int)watch.SecondThrow;
            belt=watch.Versus?Throwables(right,h-62,KeyName(Bind.Decoy),ThrowIcons[second],watch.Lures,ThrowTints[second]):
                Throwables(right,h-62,KeyName(Bind.Decoy),NightOverlay.LureIcon,watch.Lures,new Color(.55f,.85f,1));
            if(!watch.Versus) first=0;
            belt=Throwables(belt-20,h-62,KeyName(Bind.Frag),ThrowIcons[first],watch.Frags,ThrowTints[first]);
        }
        if(watch.Cooking) overlay.Right(belt-12,h-62,32,$"{watch.frag.fuse:0.0}s",22,Gold);
        SupplyHud(w,h);
        GuideHud();

        // Per-gun reticle: tightens into the sights while aiming, opens with cadence
        // bloom, and warms toward red on the hit / kill frame.
        int gun=System.Array.IndexOf(NightWatch.Catalogue,watch.Current);
        if(gun<0) gun=0;
        float killAge=now-killAt,hitAge=now-hitAt;
        bool showKill=killAge>=0f && killAge<.40f;
        bool showHit=hitAge>=0f && hitAge<.22f;
        float flash=showKill?Mathf.Clamp01(1-killAge/.28f):showHit?Mathf.Clamp01(1-hitAge/.16f)*.6f:0f;
        // Aimed, the sights of the gun take over from the crosshair. A wonder weapon keeps it.
        float hip=watch.Current.Wonder?1:1-AimBlend;
        if(watch.MeleeTime<=0f && !watch.Scoped(AimBlend))
        {
            if(hip<1 && watch.Current.Class!=NightWatch.WeaponClass.Sniper)
                overlay.SightDot(x0,y0,watch.Fitted==NightWatch.Mod.Reflex,Mathf.InverseLerp(.6f,1,AimBlend),flash);
            overlay.Reticle(x0,y0,gun,AimBlend,Mathf.Tan((party.playing && !party.host?watch.sharedCone:watch.CurrentSpread)*Mathf.Deg2Rad)*h*.5f/Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f),Mathf.Lerp(.86f,.5f,AimBlend)*hip,flash);
        }
        if(showKill) overlay.Hitmarker(x0,y0,killAge,killHead,true);
        else if(showHit) overlay.Hitmarker(x0,y0,hitAge,hitHead,false);
        // Ammo trouble is told where you are already looking.
        if(watch.Reload>0)
        {
            Fill(x0-51,y0+57,102,8,Theme.Fade(Theme.Night,.75f));
            Fill(x0-49,y0+59,Mathf.Max(4,98*(1-watch.Reload/watch.ReloadDuration)),4,Theme.Chalk);
        }
        else if(thin && watch.Reserve>0 && !watch.Down)
        {
            string key=KeyName(Bind.Reload);
            float cap=overlay.KeyWidth(key,24),text=overlay.Measure("Reload",18),left=x0-(cap+8+text)*.5f;
            overlay.Key(left,y0+54,24,key,empty);
            Caption(left+cap+8,y0+51,text+20,30,"Reload",18,empty?Gold:Theme.Chalk);
        }
        else if(watch.Reserve<=0 && thin && !watch.Down)
            Caption(x0-150,y0+51,300,30,empty?"No ammo":"Low ammo",18,empty?Theme.Danger:Gold,true);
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
                if(mate==party.Local || mate.outOfPlay || !Mate(mate)) continue;
                Vector3 local=transform.InverseTransformPoint(mate.position+Vector3.up*1.2f);
                if(local.magnitude>30 || local.z>Mathf.Abs(local.x)) continue;
                var dir=new Vector2(local.x,-local.z).normalized;
                overlay.Threat(x0+dir.x*w*.43f,y0+dir.y*h*.29f,Mathf.Atan2(dir.y,-dir.x)*Mathf.Rad2Deg,Theme.Fade(Tint(mate),.9f));
            }
        if(showFps) DrawFps(watch.Versus?MinimapBottom(w)+6:22);
    }
}
