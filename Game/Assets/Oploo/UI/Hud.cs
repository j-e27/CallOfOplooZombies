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
        const float Size=36,Step=38;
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
        // Only retain visual focus. Clicks still use At(pointer) and the true hit boxes.
        retained=default;
        menuIdle=focus<0 && At(pointer).item==Item.None;
        if(menuIdle && heardTarget.item!=Item.None)
            foreach(var t in targets)
            {
                if((t.item,t.index)!=heardTarget) continue;
                var area=t.bounds;
                area.xMin-=12;area.xMax+=12;area.yMin-=16;area.yMax+=16;
                if(!area.Contains(pointer)) continue;
                retained=heardTarget;
                menuIdle=false;
                break;
            }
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
        else if(replayEye!=null && (watch.Finished || !scores)) ReplayHud(w,h);
        else if(party.playing && (scores || watch.Finished || watch.Out))
        {
            if(watch.Out && !watch.Finished && !scores)
            {
                if(spectating!=null && watch.Versus)
                {
                    if(spectatorGun.Scoped(AimBlend))
                        overlay.Scope(w,h,spectatorGun.Current.Class==NightWatch.WeaponClass.Sniper,Mathf.InverseLerp(.8f,1,AimBlend));
                    else if(spectatorGun.Fitted==NightWatch.Mod.Reflex)
                        overlay.SightDot(w*.5f,h*.5f,true,Mathf.InverseLerp(.6f,1,AimBlend),0);
                }
                SquadHud(w,h);
                // Lift the chat above the spectator panel.
                ChatHud(w,h-160);
            }
            else Scoreboard(w,h);
        }
        else if(mode==Mode.Menu) StartMenu(w,h);
        else if(paused) PauseMenu(w,h);
        else if(watch.Finished) DefeatMenu(w,h);
        else
        {
            MatchHud(w,h);
            var coach=watch.bus;
            if(!coach.DoorsOpen && coach.Shown.Holds(transform.position) && coach.State==Shuttle.Stage.Riding)
            {
                float fade=Mathf.InverseLerp(2.1f,.45f,Mathf.Abs(coach.Shown.Route+52));
                if(fade>0)
                {
                    Fill(0,0,w,h,Theme.Fade(Theme.Night,fade));
                    Caption(0,h*.46f,w,52,"23   /   "+Shuttle.Names[coach.Target],32,Theme.Fade(Mist,fade),true);
                }
            }
        }
        if(page==Page.Home && mode!=Mode.Menu)
        {
            if(paused || squadMenu || mode==Mode.Survive && watch.Finished && !party.playing) OnlineButton(w-28,h-90);
            else if(party.Unread)
                overlay.Right(w-32,106,32,"Message or invite   /   Esc  >  Online",17,Gold);
        }
        overlay.End();
    }

    // Night falls over the scene behind every full page.
    void Backdrop(float w,float h)
    {
        if(mode==Mode.Menu) overlay.MenuMill(w,h);
        overlay.Panel(0,0,w,h,Theme.Fade(Theme.Coal,.86f));
    }

    void WaypointHud(float w,float h)
    {
        string note=map.WaypointNote();
        if(note==null) return;
        float width=overlay.Measure(note,18)+36;
        overlay.Board((w-width)*.5f,h-124,width,36,Theme.Fade(Theme.Night,.8f));
        Caption((w-width)*.5f,h-124,width,36,note,18,Gold,true);
    }
    void ExploreHud(float w,float h)
    {
        WaypointHud(w,h);
        string place=WalkPlace();
        overlay.Sign(28,24,overlay.SignWidth(place,54),54,place);
        if(showFps) DrawFps(88);
        bool twoRows=flying && w<1260;
        float x=28,baseline=h-(twoRows?89:52);
        void Hint(string key,string label)
        {
            float cap=overlay.KeyWidth(key,26),text=overlay.Measure(label,17);
            overlay.Key(x,baseline,26,key);
            Caption(x+cap+8,baseline-2,text+20,30,label,17,Theme.Chalk);
            x+=cap+text+32;
        }
        overlay.Wash(0,baseline-22,w,h-baseline+22,Theme.Fade(Theme.Night,.8f),w*.55f,w*.45f);
        Hint("Esc","Pause");
        Hint(KeyName(Bind.Map),"Map");
        if(flying)
        {
            Hint(KeyName(Bind.Jump),"Up / tap twice to drop");
            Hint(KeyName(Bind.Crouch),"Down");
            Hint(KeyName(Bind.Sprint),"Boost");
            if(twoRows){x=28;baseline=h-52;}
        }
        else Hint(KeyName(Bind.Jump),"Tap twice to fly");
        Hint(KeyName(Bind.Light),"Day or dusk");
        Hint(KeyName(Bind.Reload),flying?"Reset":"Back to start");
        Hint(KeyName(Bind.Labels),"Hide HUD");
        Hint(KeyName(Bind.Player),hidePlayer?"Show player":"Hide player");
    }

    const float MenuWidth=400;
    internal static float HomeLeft(float w)=>Mathf.Min(80,w*.03f);
    internal static float TitleScale(float w)=>Mathf.Clamp(w*.29f/400,.93f,1.18f);
    float MenuLeft(float w)
    {
        float x=HomeLeft(w);
        if(enabled) x-=16*Mathf.Pow(1-Mathf.Clamp01((Time.unscaledTime-menuAt)/.18f),2);
        return x;
    }
    void MenuShade(float w,float h)
    {
        bool home=mode==Mode.Menu;
        if(home) overlay.MenuMill(w,h);
        else overlay.Panel(0,0,w,h,Theme.Fade(Theme.Coal,.62f));
        float bottom=HomeLeft(w)+(home?365*TitleScale(w):540);
        overlay.Slant(-114,0,bottom+114,h,112,Theme.Coal);
        overlay.Slant(bottom,0,8,h,112,Theme.Red);
    }

    void StartMenu(float w,float h)
    {
        MenuShade(w,h);
        float x=MenuLeft(w),y=h*.5f-320,size=TitleScale(w);
        overlay.GameName(x,y,size);
        float row=y+272,width=346*size;
        bool retry=party.CanRetry;
        if(retry) row-=26;
        float extras=row+(retry?316:258);
        bool Play(Item item,int i)=>Hot(item,x+18-i*8,row+i*62,width,58);
        bool solo=Play(Item.Solo,0),multi=Play(Item.Party,1),walk=Play(Item.Secondary,2);
        bool stats=Play(Item.Stats,3),rejoin=retry && Play(Item.Rejoin,4);
        bool settings=HomeIcon(Item.Settings,x,extras);
        bool quit=Hot(Item.Quit,x+160,extras,112,44);
        solo |= !(multi || walk || rejoin || settings || stats || quit);
        ActionBar(x+18,row,width,"SINGLEPLAYER",solo,Theme.Bone);
        ActionBar(x+10,row+62,width,"MULTIPLAYER",multi,Theme.Bone);
        ActionBar(x+2,row+124,width,"EXPLORE OPLOO",walk,Theme.Bone);
        ActionBar(x-6,row+186,width,"PROFILE",stats,Theme.Bone);
        overlay.Slant(x+width-148,row+198,88,34,5,Theme.Coal);
        Caption(x+width-148,row+198,88,34,$"LV {OplooSave.Current.Rank}",17,Gold,true);
        if(retry) ActionBar(x-14,row+248,width,"REJOIN LAST MATCH",rejoin,Gold);
        if(quit) overlay.Slant(x+157,extras,112,44,6,Theme.Red);
        Caption(x+160,extras,112,44,"Quit game",18,quit?Theme.Bone:Theme.Haze,true);
        string hint=multi?"Form a squad or play with bots":walk?"Explore the village at your own pace":
            rejoin?"Return to your last match":settings?"Settings":stats?"Stats, challenges and weapon camos":quit?"Exit to desktop":"Survive the night on your own";
        if(padMenu) Caption(x,h-100,346,28,"D-pad   Move     A   Select     B   Back",17,Theme.Haze);
        Caption(x,h-74,340,32,hint,18,new Color(.97f,.76f,.58f));
        overlay.Panel(w-332,48,262,36,Theme.Coal);
        overlay.Panel(w-332,48,6,36,Theme.Red);
        Caption(w-326,48,256,36,"DE  KORENBLOEM    /    OPLOO",18,Theme.Bone,true);
        OnlineButton(w-28,h-90);
        overlay.Right(w-28,h-46,24,"Version "+Application.version,16,Theme.Haze);
    }
    bool HomeIcon(Item item,float x,float y)
    {
        bool over=Hot(item,x,y,147,44);
        if(over) overlay.Slant(x-3,y,147,44,6,Theme.Red);
        Caption(x+46,y,97,44,"Settings",20,Theme.Bone);
        for(int i=0;i<3;i++)
        {
            if(item==Item.Settings)
            {
                overlay.Panel(x+13,y+13+8*i,24,2,Theme.Bone);
                overlay.Panel(x+17+9*(i%2),y+11+8*i,5,6,Theme.Bone);
            }
            else overlay.Frame(x+14+8*i,y+22-6*i,5,10+6*i,1.5f,Theme.Bone);
        }
        return over;
    }
    void PauseMenu(float w,float h)
    {
        MenuShade(w,h);
        float x=MenuLeft(w),y=h*.5f-262;
        bool walk=mode==Mode.Walk;
        overlay.GameName(x,y-12,.43f);
        Caption(x-2,y+82,600,112,"Paused",92,Theme.Chalk);
        if(walk) Caption(x,y+194,590,34,WalkPlace(),20,Theme.Haze);
        else RunLine(x,y+200,("Round",(watch.Round+(watch.State==NightWatch.Phase.Break?1:0)).ToString()),("Kills",watch.Cleared.ToString("N0")),("Points",Money(watch.Points)),
            ("Difficulty",NightWatch.LevelName(watch.Level)));
        float row=y+278;
        MenuButton(Item.Primary,x,row,"Resume",true);
        MenuButton(Item.Secondary,x,row+66,walk?"Main menu":"End run and leave",false);
        SmallButton(Item.Settings,x,row+144,"Settings");
        SmallButton(Item.Stats,x+134,row+144,"Profile");
        SmallButton(Item.Quit,x+268,row+144,"Quit game");
    }
    void DefeatMenu(float w,float h)
    {
        MenuShade(w,h);
        float x=MenuLeft(w),y=h*.5f-290;
        overlay.GameName(x,y-12,.43f);
        Caption(x-2,y+80,700,112,"Game over",92,Theme.Danger);
        int lasted=Mathf.Max(0,watch.Round-1);
        Caption(x,y+180,640,38,lasted==0?"You fell in the first round":$"You survived {lasted} round{(lasted==1?"":"s")}",27,Theme.Chalk);
        RunLine(x,y+236,("Kills",Mathf.Max(0,lastRunKills).ToString("N0")),("Headshots",Mathf.Max(0,lastRunHeadshots).ToString("N0")),
            ("Points",Money(lastRunPoints)),("Time",FormatPlayTime(lastRunSeconds)),("Difficulty",NightWatch.LevelName(watch.Level)));
        if(personalBest)
        {
            float age=Mathf.Clamp01((Time.unscaledTime-bestAt)/.45f);
            float lift=16*(1-age)*(1-age);
            overlay.Plaque(x+190,y+13+lift,244,42,Gold,Theme.Chalk);
            Caption(x+190,y+12+lift,244,42,$"New best   /   Round {watch.Round}",19,Theme.Coal,true);
        }
        if(watch.Current!=null)
            Caption(x,y+302,660,28,"Last weapon   "+(watch.Packed?watch.Current.Packed:watch.Current.Name),18,Theme.Haze);
        float row=y+350;
        if(CustomMatch) Caption(x,row+196,460,40,"Practice match   /   No stats or XP",18,Theme.Haze);
        else ReportButton(x,row+196,400,46);
        MenuButton(Item.Primary,x,row,"Play again",true);
        MenuButton(Item.Secondary,x,row+66,"Main menu",false);
        SmallButton(Item.Settings,x,row+144,"Settings");
        SmallButton(Item.Stats,x+134,row+144,"Profile");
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
            x+=Mathf.Max(wide,overlay.Measure(cell.label,16))+50;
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
        if(!RecordNoticeActive)
        {
            float span=(pw-132)/5;
            for(int i=0;i<5;i++)
                Choice(Item.Career,x+132+i*span,footer,span-7,46,
                    i switch{0=>"Stats",1=>"Challenges",2=>"Weapons",3=>"Records",_=>"Camos"},i==careerTab,index:i);
        }
        if(careerTab!=0 && !RecordNoticeActive){CareerPanel(x,y,pw);return;}
        var data=OplooSave.Current;
        float cell=(pw-32)/3;
        float left=cell,right=cell,rx=x+cell+16,vx=rx+cell+16;
        CareerHeader(x,y,pw,data);
        void Column(float at,float width,string name)
        {
            overlay.Board(at,y+115,width,204,Theme.Coal);
            Caption(at+24,y+120,width-48,40,name,25,Theme.Chalk);
            Fill(at+24,y+162,width-48,1,Theme.Line);
        }
        void Row(float at,float width,int row,string title,string value)
        {
            float top=y+166+row*36;
            Caption(at+18,top,width*.48f,36,title,18,Theme.Haze);
            overlay.Right(at+width-18,top,36,value,value.Length>10?16:20,Theme.Chalk);
        }
        Column(x,left,"Singleplayer");
        Row(x,left,0,"Best round",data.highestRound.ToString("N0"));
        Row(x,left,1,"Kills",data.totalKills.ToString("N0"));
        Row(x,left,2,"Headshots",data.headshots.ToString("N0"));
        Row(x,left,3,"Best score",data.bestScore.ToString("N0"));
        Column(rx,right,"Co-op zombies");
        Row(rx,right,0,"Best round",data.coopRound.ToString("N0"));
        Row(rx,right,1,"Kills",data.coopKills.ToString("N0"));
        Row(rx,right,2,"Headshots",data.coopHeads.ToString("N0"));
        Row(rx,right,3,"Revives",data.coopRevives.ToString("N0"));
        Column(vx,cell,"Versus");
        Row(vx,cell,0,"Matches",data.versusMatches.ToString("N0"));
        Row(vx,cell,1,"Wins",data.versusWins.ToString("N0"));
        Row(vx,cell,2,"Kills",data.versusKills.ToString("N0"));
        Row(vx,cell,3,"Headshots",data.versusHeadshots.ToString("N0"));
        overlay.Board(x,y+330,pw,48,Theme.Coal);
        string average=data.totalRuns>0?((double)data.totalKills/data.totalRuns).ToString("N1"):"-";
        Fitted(x+18,y+330,cell-28,48,$"Solo runs    {data.totalRuns:N0}",18,Theme.Haze);
        Fitted(rx+18,y+330,cell-28,48,"Solo playtime    "+FormatPlayTime(data.totalPlaySeconds),18,Theme.Haze);
        Fitted(vx+18,y+330,cell-28,48,"Kills per run    "+average,18,Theme.Haze);
        int best=-1;
        for(int i=0;i<NightWatch.Catalogue.Length;i++)
            if(!NightWatch.Catalogue[i].Wonder && data.WeaponKills(i)>0 && (best<0 || data.WeaponKills(i)>data.WeaponKills(best))) best=i;
        overlay.Board(x,y+389,pw,121,Theme.Coal);
        if(best<0)
        {
            Caption(x+24,y+403,pw-260,45,"Your first pattern",25,Gold);
            Caption(x+24,y+449,pw-260,35,"Get 50 Zombie kills with one weapon to unlock Peat Moss.",18,Theme.Haze);
            Choice(Item.Career,x+pw-211,y+425,192,48,"View weapons",index:2);
        }
        else
        {
            bool over=Hot(Item.CamoGun,x,y+389,pw,121,best);
            if(over) overlay.Frame(x,y+389,pw,121,2,Theme.Chalk);
            stage.Hurry=menuPreview;
            Portrait(stage.Gun(best,NightWatch.Mod.None,2.4f),x+12,y+399,240,100);
            Fitted(x+272,y+404,pw*.6f-282,30,$"Favourite   /   {data.WeaponKills(best):N0} kills",17,Theme.Haze);
            Fitted(x+272,y+433,pw*.6f-282,34,NightWatch.Catalogue[best].Name,23,Theme.Chalk);
            Fitted(x+272,y+468,pw*.6f-282,30,"Equipped   /   "+data.FinishName(best),17,Gold);
            int next=NextPattern(best).goal;
            Fitted(x+pw*.61f,y+404,pw*.39f-48,30,next<0?"Collection":next>=24?"Next   /   Multiplayer":"Next   /   Zombies",17,Theme.Haze);
            Fitted(x+pw*.61f,y+433,pw*.39f-48,34,next<0?"All patterns earned":SaveData.Camos[next].Name,22,Gold);
            Fitted(x+pw*.61f,y+468,pw*.39f-56,30,next<0?"View collection":GoalText(next,data.progress[best]),17,Theme.Haze);
            overlay.Arrow(x+pw-24,y+449,16,Theme.Chalk);
        }
        if(RecordNoticeActive) Caption(x+160,footer,pw-380,46,recordNotice,19,Gold,true);
    }

    // Recent hits keep the attacker's position, so the arc swings as you turn.
    readonly List<(Vector3 from,float at)> wounds=new();
    int hudHealth=-1;
    // The health bar shows up when something happens to you and leaves again when you are fine.
    const float HealthTime=.45f,HealthFade=.45f;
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
            float angle=Mathf.Atan2(local.x,local.z);
            overlay.HurtArc(cx,cy,angle*Mathf.Rad2Deg,.95f*(1-age*age));
            if(local.z<0 && age<.75f && hit==wounds[^1])
                Caption(cx+Mathf.Sin(angle)*105-55,cy-Mathf.Cos(angle)*105,110,24,"Behind",16,Theme.Fade(Theme.Danger,1-age),true);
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
        // A dark stroke behind the name, or it is lost against a bright sky.
        float name=overlay.Measure("Tôntje d'n Reus",24);
        overlay.Smear(x0-name*.5f-34,17,name+68,32,Theme.Fade(Theme.Night,.94f));
        overlay.Label(x0-Width/2,18,Width,30,"Tôntje d'n Reus",24,Theme.Chalk,true);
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
        DrawSignals(w,h);
        TrackWounds(now);
        float hurt=Mathf.Clamp01((watch.Hurt-.5f)/.6f);
        float beat=Heartbeat(now);
        overlay.Blood(w,h,danger,beat);
        if(hurt>.01f) overlay.Panel(0,0,w,h,new Color(.82f,.06f,.02f,hurt*.92f),false,true);
        DrawWounds(x0,y0,now);
        revivePrompt=false;
        if(party.playing) SquadHud(w,h);
        ChatHud(w,h);

        var prompt=ActivePrompt(out var site,out float repair);
        bool interacting=revivePrompt || prompt.HasValue;
        float throb=.5f+.5f*Mathf.Sin(now*5.2f);
        if(interacting || watch.Versus || watch.Down || watch.RecoveryTime>0) hudRound=watch.Round;
        else if(intermission)
        {
            hudRound=watch.Round;
            int countdown=Mathf.CeilToInt(Mathf.Max(0,watch.Timer));
            overlay.Banner(x0,h*.095f,watch.Round+1,
                watch.IncomingSparrow?countdown>0?$"The flock comes in {countdown}":"The flock is coming":countdown>0?$"Starts in {countdown}":null,.84f+.16f*(1-throb));
        }
        else if(watch.Round!=hudRound || hudPhase!=NightWatch.Phase.Wave)
        {
            hudRound=watch.Round;
            bannerAt=now-.2f;
        }
        if(!interacting && watch.State==NightWatch.Phase.Wave && !watch.Versus && !watch.Down && watch.RecoveryTime<=0 && now-bannerAt<1.85f)
        {
            float age=now-bannerAt;
            overlay.Banner(x0,h*.095f,watch.Round,watch.SparrowRound?"The flock is coming":null,
                Mathf.Clamp01(age/.12f)*Mathf.Clamp01((1.85f-age)/.4f),watch.SparrowRound?"Hell mussen":null);
        }
        hudPhase=watch.State;
        if(watch.giant.Fighting) GiantBar(x0,now);

        // Bottom left: the round, then what is keeping you alive.
        bool showTally=!watch.Versus && (interacting || watch.Timer<=0 || watch.Timer>1.8f || Mathf.FloorToInt(watch.Timer/.3f)%2==0);
        if(showTally && watch.SparrowRound && watch.State==NightWatch.Phase.Wave)
        {
            // The tally counts the hell mussen still in the air.
            overlay.Digits(Edge,h-158,watch.Remaining.ToString(),82,Theme.Danger);
            Caption(Edge+overlay.Measure(watch.Remaining.ToString(),82)+14,h-106,160,24,"mussen left",18,Theme.Chalk);
        }
        else if(showTally) overlay.Tally(Edge,h-150,watch.Round+(intermission?1:0));
        if(!watch.Rules.Health && (watch.Health<watch.MaxHealth || now-healthAt<HealthTime+HealthFade))
        {
            float seen=watch.Health<watch.MaxHealth?1:Mathf.Clamp01((HealthTime+HealthFade-(now-healthAt))/HealthFade);
            float full=watch.MaxHealth>NightWatch.PlayerHealth?240:168;
            float fraction=Mathf.Clamp01((float)watch.Health/watch.MaxHealth);
            Color bar=Color.Lerp(Theme.Danger,Theme.Chalk,Mathf.SmoothStep(0,1,(fraction-.2f)*1.8f));
            bar=Color.Lerp(bar,Theme.Chalk,danger*beat*.35f);
            Fill(Edge-2,h-42,full+4,13,Theme.Fade(Theme.Night,.8f*seen));
            Fill(Edge,h-40,full*fraction,9,Theme.Fade(bar,seen));
        }

        // Bottom right: points, then the gun in your hands.
        float right=w-Edge;
        var shade=Theme.Fade(Theme.Night,On(Pref.Contrast)?.9f:.55f);
        float depth=watch.Versus?186:272;
        overlay.Wash(w-355,h-depth,355,depth,shade,176,179,true);
        if(!watch.Versus) overlay.Wash(0,h-168,248,168,shade,80,168);
        overlay.Splash(right-190,h-286,230,120,.6f);
        if(!watch.Versus)
        {
            if(watch.FreePacks>0)
            {
                overlay.Board(right-246,h-307,246,34,Theme.Panel);
                Caption(right-246,h-307,246,34,$"Free Pack-a-Punch  ×{watch.FreePacks}",19,Gold,true);
            }
            if(watch.NestAlert!=0)
            {
                string warning=watch.NestAlert>0?$"Hell mussen in {watch.NestAlert}s":"Hell mussen attacking";
                overlay.Board(x0-225,h*.18f,450,70,new Color(.32f,.035f,.018f,.94f));
                Caption(x0-225,h*.18f,450,38,"LEAVE THE OPEN AREA!",27,Theme.Chalk,true);
                Caption(x0-186,h*.18f+35,372,30,warning,19,Gold,true);
            }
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
            overlay.Right(right+1,h-173,28,label,20,Theme.Night);
            overlay.Right(right,h-175,28,label,20,watch.Packed?Gold:Theme.Chalk);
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
            belt=Throwables(belt-28,h-62,KeyName(Bind.Frag),ThrowIcons[first],watch.Frags,ThrowTints[first]);
        }
        if(watch.Cooking) overlay.Right(belt-12,h-62,32,$"{watch.frag.fuse:0.0}s",22,Gold);
        if(!interacting && !watch.Down && !watch.Versus && watch.RecoveryTime<=0) WaypointHud(w,h);
        SupplyHud(w,h,prompt,site,repair);
        if(!watch.Down && !interacting) GuideHud();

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
        if(!revivePrompt && watch.Reload>0)
        {
            Fill(x0-51,y0+57,102,8,Theme.Fade(Theme.Night,.75f));
            Fill(x0-49,y0+59,Mathf.Max(4,98*(1-watch.Reload/watch.ReloadDuration)),4,Theme.Chalk);
        }
        else if(!revivePrompt && thin && watch.Reserve>0 && !watch.Down)
        {
            string key=KeyName(Bind.Reload);
            float cap=overlay.KeyWidth(key,24),text=overlay.Measure("Reload",18),left=x0-(cap+8+text)*.5f;
            overlay.Key(left,y0+54,24,key,empty);
            Caption(left+cap+8,y0+51,text+20,30,"Reload",18,empty?Gold:Theme.Chalk);
        }
        else if(!revivePrompt && watch.Reserve<=0 && thin && !watch.Down)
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
