using UnityEngine;

// Hell mussen: every 4-5 rounds after the first (5-6 rounds in), a flock of hell sparrows replaces
// the walkers. The numbers are those of the BO2 dog rounds (T6 _zm_ai_dogs.gsc): health by flock
// 400 / 900 / 1300 / 1600 (cap), 6 birds a player (8 from the third flock), at most two alive a
// player, spawn spacing 3 / 2.5 / 2 / 1.5 s minus the round's progress after a 6 s opening wait.
// Unlike in BO2 a squad gets one bird for each player at a time, so the round is as busy for eight
// as it is for one. A strike is 40 damage, and the last bird down drops a guaranteed Max Ammo. NightWatch.Flight.cs
// has the way they fly.
public sealed partial class NightWatch
{
    public const int SparrowSwipe=40;
    public const int SparrowsPerPlayer=6,SparrowsPerPlayerLate=8;
    public const float SparrowCapPerPlayer=2f,SparrowOpenDelay=6f;
    // Fixed-seed schedule (never the time-seeded reward stream) so the scripted
    // tests see the same sparrow rounds every run.
    public const int SparrowSeed=0x0D06E5;
    public bool SparrowRound {get;private set;}
    public int SparrowCount {get;private set;}
    public int NextSparrowRound {get;private set;}
    public bool IncomingSparrow => State==Phase.Break && Round+1==NextSparrowRound;
    int sparrowTotal;
    Vector3 sparrowLastDown;
    bool sparrowDropped;
    System.Random sparrowRoll=new(SparrowSeed);

    public static int SparrowHealth(int count)=>count<=1?400:count==2?900:count==3?1300:1600;
    public static int SparrowTotal(int count,int players)=>Mathf.Clamp(players,1,8)*(count<3?SparrowsPerPlayer:SparrowsPerPlayerLate);
    public static float SparrowSpacing(int count)=>count<=1?3f:count==2?2.5f:count==3?2f:1.5f;

    void ResetSparrows(int openingRound)
    {
        NestAlert=0;
        nestHeat=nestWait=nestLong=0;nestSent=0;nestTold=false;
        SparrowRound=false;
        SparrowCount=0;
        sparrowTotal=0;
        sparrowDropped=false;
        sparrowLastDown=Vector3.zero;
        sparrowRoll=new System.Random(SparrowSeed);
        // Round zero never comes, so it stands for no sparrows at all.
        NextSparrowRound=Rules.Sparrows switch {
            SparrowRule.Off=>0,
            SparrowRule.Every=>openingRound,
            _=>openingRound+sparrowRoll.Next(5,7)};
    }

    void SparrowDown(Walker e)
    {
        sparrowLastDown=e.Airborne?new Vector3(e.position.x,.08f,e.position.z):e.position;
        Tumble(e);
    }

    // Scripted-test helper: jump straight into the next sparrow round with one bird diving at `eye`
    // (facing `forward`) and one circling behind it, so the survival test can capture them posed,
    // lit and graded without playing to round 6 or 7.
    internal void PreviewSparrows(Vector3 eye,Vector3 forward)
    {
        Round=NextSparrowRound;
        StartWave();
        pending=0;
        active.Clear();
        forward.y=0;
        forward=forward.sqrMagnitude<.01f?Vector3.forward:forward.normalized;
        var side=new Vector3(forward.z,0,-forward.x);
        active.Add(new Walker{position=eye+forward*6.4f+side*-1.1f+Vector3.up*3.4f,sparrow=true,runner=true,hp=SparrowHealth(1),age=2,slot=1,
            heading=-forward,velocity=(-forward+Vector3.down*.4f)*3,gait=1,wing=Wing.Stoop,wingTime=9});
        active.Add(new Walker{position=eye+forward*8.5f+side*2.6f+Vector3.up*4.6f,sparrow=true,runner=true,hp=SparrowHealth(1),age=2.4f,slot=2,
            heading=side,velocity=side*-6,gait=1,wing=Wing.Circle,wingTime=9});
    }
    // The same for the seeds: two birds and three walkers behind a pile of mussenvoer,
    // which stays in view from the side of `open`.
    internal void PreviewFeed(Vector3 at,Vector3 open)
    {
        active.Clear();
        lure.active=lure.landed=true;
        lure.food=.8f;
        lure.fuse=FeedTime;
        lure.position=at+Vector3.up*.07f;
        for(int i=0;i<5;i++)
        {
            var out_=Quaternion.Euler(0,80+i*50,0)*open;
            bool bird=i%2==1;
            active.Add(new Walker{position=at+out_*(bird?.9f:1.05f)+(bird?Vector3.up*SparrowStand:Vector3.zero),sparrow=bird,runner=bird,
                hp=1000,age=3,slot=i,heading=-out_,attack=Attack.Eat,wing=bird?Wing.Feed:default});
        }
    }

    // Fake-player tick for the preview above: keeps the player at full health so the pack
    // never hurts the scripted run's state while the sparrows settle into their gait.
    internal void PreviewSparrowsTick(Vector3 eye,float dt)
    {
        Health=MaxHealth;
        Hurt=0;
        Tick(dt,eye,Compensate(Vector3.zero),false,false,false,true);
    }

    // How many birds come out of the clouds together: one for each player, as long as there are that
    // many left. They wait until there is room for all of them.
    int FlockSize=>Mathf.Min(pending,Mathf.Max(1,Players));
    void LaunchFlock(Vector3 player)
    {
        int birds=FlockSize,first=spawned;
        for(int i=0;i<birds;i++)
        {
            LaunchSparrow(i==0?player:Teammate(first+i,player),SparrowHealth(SparrowCount));
            spawned++;
            pending--;
        }
        spawnTime=Mathf.Max(.35f,SparrowSpacing(SparrowCount)-(float)spawned/Mathf.Max(1,sparrowTotal));
    }

    // ---- the nest at the Watermolen ----
    // The meadow is the widest place of the village, and running circles there was safe in any round.
    // Hell mussen nest there now: whoever stays too long gets a warning, and then they come for them,
    // in growing groups, on top of the normal round. Leaving calms them down.
    internal const float NestWarning=30,NestPatience=40,NestGap=10,NestPairs=30;
    // They come on top of the horde. Someone who runs circles without shooting keeps all of it alive,
    // and that is who they are for.
    const int NestCap=6;
    internal const int MostWalkers=ActiveCap+NestCap;
    // After the initial warning, time in the meadow raises both the cap and the arrival rate.
    float nestLong;
    float nestHeat,nestWait;
    int nestSent;
    bool nestTold;
    int NestBirds
    {
        get
        {
            if(SparrowRound) return 0;
            int birds=0;
            foreach(var w in active) if(w.sparrow) birds++;
            return birds;
        }
    }
    static int BirdDamage(Walker bird)=>bird.nestOwner!=null?55:SparrowSwipe;
    // The health of a bird follows the round here, because the flocks of a match may not have started yet.
    static int NestHealth(int round)=>SparrowHealth(round/5);
    static bool Camps(NightWatch who,Vector3 at)=>!who.Down && !who.Out && HousePaths.South(at);

    // Zero is safe, positive counts down, -1 means the nest is active.
    internal sbyte NestAlert {get;private set;}
    void TickNest(float dt)
    {
        bool enabled=!Versus && giant.Open && Rules.Sparrows!=SparrowRule.Off && !SparrowRound && !giant.Fighting;
        sbyte alert=enabled && State==Phase.Wave && nestHeat>=NestWarning?
            (sbyte)(nestHeat>=NestPatience?-1:Mathf.CeilToInt(NestPatience-nestHeat)): (sbyte)0;
        NestAlert=Camps(this,lastPlayer)?alert:(sbyte)0;
        if(squad!=null) foreach(var m in squad)
            m.survivor.NestAlert=Camps(m.survivor,m.position)?alert:(sbyte)0;
        for(int i=active.Count-1;i>=0;i--)
        {
            var bird=active[i];
            if(bird.nestOwner==null) continue;
            bool stays=enabled && (squad==null?Camps(this,lastPlayer):
                squad.Exists(m=>m.survivor==bird.nestOwner && Camps(m.survivor,m.position)));
            if(stays && bird.departing==0) continue;
            if(bird.departing==0)
            {
                Unhook(bird);
                bird.wing=Wing.Climb;
                bird.swing=0;
                bird.velocity=Vector3.up*10+bird.heading*4;
                bird.heading=bird.velocity.normalized;
            }
            bird.departing+=dt;
            Glide(bird,bird.velocity,0,dt);
            if(bird.departing>=1.6f) active.RemoveAt(i);
        }
        if(!enabled)
        {
            nestHeat=nestWait=nestLong=0;nestSent=0;nestTold=false;
            return;
        }
        int guests=0;
        if(squad==null) guests=Camps(this,lastPlayer)?1:0;
        else foreach(var m in squad) if(Camps(m.survivor,m.position)) guests++;
        nestWait=Mathf.Max(0,nestWait-dt);
        if(guests==0)
        {
            nestHeat=Mathf.Max(0,nestHeat-dt*2);
            if(nestHeat<=0){nestLong=nestSent=0;nestTold=false;}
            return;
        }
        // The break neither helps nor hurts: walking to the bench of the giant takes time.
        if(State!=Phase.Wave) return;
        if(nestHeat>=NestPatience) nestLong+=dt;
        nestHeat=Mathf.Min(NestPatience,nestHeat+dt);
        if(nestHeat>=NestWarning && !nestTold)
        {
            nestTold=true;
            if(squad==null) WarnNest();
            else foreach(var m in squad) if(Camps(m.survivor,m.position)) m.survivor.WarnNest();
        }
        if(nestHeat<NestPatience || nestWait>0 || active.Count>=MostWalkers ||
            NestBirds>=Mathf.Min(NestCap,guests*(1+Mathf.FloorToInt(nestLong/NestPairs)))) return;
        // Everyone who stays gets their own.
        var at=lastPlayer;
        var owner=this;
        if(squad!=null)
        {
            int pick=nestSent%guests;
            foreach(var m in squad) if(Camps(m.survivor,m.position) && pick--==0){at=m.position;owner=m.survivor;break;}
        }
        LaunchSparrow(at,NestHealth(Round));
        active[^1].nestOwner=owner;
        nestSent++;
        nestWait=Mathf.Max(4,NestGap-2*Mathf.Floor(nestLong/NestPairs))/guests;
        if(squad==null) NestArrival();
        else foreach(var m in squad) if(Camps(m.survivor,m.position)) m.survivor.NestArrival();
    }
    const string NestNotice="Hell mussen incoming!  LEAVE THE AREA!";
    void NestArrival()
    {
        Notify(NestNotice);
        MessageLeft=2;
    }

    void WarnNest()
    {
        Notify("Hell mussen nest here. LEAVE THE AREA!");
        MessageLeft=4;
    }

    // Use full health even after body hits, and compare in long to avoid rounding at the threshold.
    const int CrawlPercent=45;
    void LegWound(Walker e)
    {
        if(e.hp<=0 || e.sparrow || e.Special || e.legDamage==0) return;
        if(100L*e.legDamage>=(long)CrawlPercent*Toughness(ZombieHealth(Round))) e.crawler=true;
    }

    // The round's guaranteed reward: the last bird down drops Max Ammo where it fell.
    void MaxAmmoDrop(Vector3 position)
    {
        // A bird can come down on a roof or in a garden out of reach.
        if(!Landing(position,out var point) && !Landing(lastPlayer,out point)) point=new Vector3(position.x,.08f,position.z);
        pickups.Add(new Pickup{point=point,kind=Prize.MaxAmmo,life=26.5f});
    }

    internal static bool VerifySparrows()
    {
        var bird=new Body{sparrow=true,way=Vector3.forward,flat=Vector3.forward};
        bool Hit(Vector3 from,Vector3 direction,ZoneHit expected)
        {
            float range=5;
            return Intersect(bird,from,direction,ref range,out var zone) && zone==expected;
        }
        bool margin=Hit(new(-2,.34f,0),Vector3.right,ZoneHit.Torso)
            && Hit(new(-2,.33f,.62f),Vector3.right,ZoneHit.Head)
            && Hit(new(1.34f,.1f,-2),Vector3.forward,ZoneHit.Arm);
        float limit=5;
        margin &= !Intersect(bird,new(1.5f,.1f,-2),Vector3.forward,ref limit,out _);
        bird.tucked=true;
        margin &= !Intersect(bird,new(.8f,.1f,-2),Vector3.forward,ref limit,out _);
        Debug.Log($"Sparrow hit margins passed={margin}");
        bool numbers=SparrowHealth(1)==400 && SparrowHealth(2)==900 && SparrowHealth(3)==1300 &&
            SparrowHealth(4)==1600 && SparrowHealth(9)==1600 &&
            SparrowTotal(1,1)==6 && SparrowTotal(2,1)==6 && SparrowTotal(3,1)==8 && SparrowTotal(1,2)==12 &&
            SparrowTotal(3,4)==32 && SparrowSpacing(1)==3f && SparrowSpacing(2)==2.5f &&
            SparrowSpacing(3)==2f && SparrowSpacing(4)==1.5f;
        var w=new NightWatch(new HousePaths());
        // Opening rounds are walker rounds; the first sparrow round lands 5 or 6 rounds in.
        bool schedule=w.NextSparrowRound>=6 && w.NextSparrowRound<=7 && !w.SparrowRound;
        for(int r=1;r<w.NextSparrowRound;r++)
        {
            w.Round=r;
            w.StartWave();
            schedule &= !w.SparrowRound && w.Remaining==SquadTotal(r,1);
        }
        int first=w.NextSparrowRound;
        w.Round=first;
        w.StartWave();
        schedule &= w.SparrowRound && w.SparrowCount==1 && w.State==Phase.Wave &&
            w.Remaining==SparrowTotal(1,1) && Mathf.Abs(w.spawnTime-SparrowOpenDelay)<.001f;
        // Sparrows are runners with the BO2 health; the pack sizes follow the alive cap, and
        // a sparrow round never rolls a random drop.
        var start=new Vector3(14,.08f,-18.5f);
        w.Tick(1f/60,start,Vector3.forward,false);
        bool pack=true,roundOk=false;
        int born=0,peak=0;
        float firstAt=-1;
        var seen=new System.Collections.Generic.HashSet<int>();
        w.dropReady=true;
        w.Drop(start);
        pack &= w.Pickups.Count==0;
        for(int i=0;i<60*120 && w.State==Phase.Wave; i++)
        {
            w.Health=w.MaxHealth;
            w.Hurt=0;
            w.Tick(1f/60,start,Vector3.forward,false);
            peak=Mathf.Max(peak,w.Enemies.Count);
            foreach(var e in w.Enemies)
                if(seen.Add(e.slot))
                {
                    born++;
                    if(firstAt<0) firstAt=i/60f;
                    pack &= e.position.y>15 && e.sparrow && e.runner && e.hp==SparrowHealth(1) && !e.breaching && e.entry<0;
                }
            // Let the pair come closer, then thin it so the next one can spawn;
            // once the last one has spawned, put the remainder down.
            if(w.Enemies.Count>0 && (w.Enemies.Count>=2 || w.pending==0) && w.Enemies[0].age>4f)
                w.ResolveHit(w.Enemies[0],false,false,1f,99999);
        }
        string sparrowWhy="no break";
        if(w.State==Phase.Break)
        {
            bool dropped=w.Pickups.Count==1 && w.Pickups[0].kind==Prize.MaxAmmo && w.Reachable(w.Pickups[0].point);
            roundOk=born==6 && peak<=2 && firstAt>=SparrowOpenDelay-.05f && dropped &&
                Mathf.Abs(w.Timer-BetweenRounds)<.001f && w.NextSparrowRound>=first+4 && w.NextSparrowRound<=first+5;
            sparrowWhy=$"born={born==6} peak={peak<=2} first={firstAt>=SparrowOpenDelay-.05f}({firstAt:F2}) dropped={dropped}[n={w.Pickups.Count},reach={(w.Pickups.Count>0&&w.Reachable(w.Pickups[0].point))},kind={(w.Pickups.Count>0?w.Pickups[0].kind.ToString():"-")}] timer={w.Timer} next={w.NextSparrowRound-first}";
        }
        // The strike of a low bird: 40 a swipe, darting in from beyond a walker's reach.
        w.Reset();
        w.spawnTime=999;
        w.pending=0;
        // Clear of the stairs in the living room.
        var open=start+Vector3.back*1.5f;
        var low=new Walker{position=open+Vector3.forward*2.1f,sparrow=true,runner=true,wing=Wing.Low,gateLift=SparrowHover,
            hp=SparrowHealth(1),age=1,slot=1,heading=Vector3.back};
        w.active.Add(low);
        bool bite=w.BeginAttack(low,open,2.1f,0) && low.attack==Attack.Lunge;
        w.Health=w.MaxHealth;
        w.Hurt=0;
        for(int i=0;i<60 && low.swing>.45f;i++) w.ResolveAttack(low,open,1f/60,w);
        bite &= w.Health==w.MaxHealth-SparrowSwipe && w.Hurt>0;
        var skull=low.Skull-low.position;
        pack &= skull.y>.5f && skull.z<-.3f;
        w.Reset();
        w.spawnTime=999;
        w.pending=0;
        var legs=new Walker{position=open+Vector3.forward*3,hp=SparrowHealth(1),sparrow=true,runner=true,age=1};
        w.active.Add(legs);
        legs.legDamage=9999;
        w.LegWound(legs);
        pack &= !legs.crawler;
        Debug.Log($"Sparrows numbers={numbers} schedule={schedule} pack={pack} born={born} peak={peak} first={firstAt:F1} round={roundOk} bite={bite} why={sparrowWhy}");
        w.Reset();
        return margin & numbers & schedule & pack & roundOk & bite & VerifyFlock() & VerifyNest() & w.VerifyFlight();
    }

    // A squad gets its birds in groups, never more than two a player, and none are lost.
    static bool VerifyFlock()
    {
        const float dt=1f/60;
        var start=new Vector3(14,.08f,-18.5f);
        bool ok=true;
        var took=new float[9];
        foreach(int players in new[]{1,2,4,8})
        {
            var w=new NightWatch(new HousePaths()){Players=players};
            w.Round=w.NextSparrowRound;
            w.StartWave();
            int born=0,peak=0,group=0,serial=w.serial;
            float time=0;
            for(;time<200 && w.State==Phase.Wave;time+=dt)
            {
                w.Health=w.MaxHealth;
                w.Hurt=0;
                w.Tick(dt,start,Vector3.forward,false);
                group=Mathf.Max(group,w.serial-serial);
                born+=w.serial-serial;
                serial=w.serial;
                peak=Mathf.Max(peak,w.Enemies.Count);
                // Every bird lives for five seconds.
                for(int i=w.active.Count-1;i>=0;i--) if(w.active[i].age>5) w.ResolveHit(w.active[i],false,false,1,99999);
            }
            took[players]=time;
            ok &= w.State==Phase.Break && born==SparrowTotal(1,players) && group==players && peak<=players*SparrowCapPerPlayer &&
                Mathf.Abs(w.Timer-BetweenRounds)<.001f;
        }
        ok &= took[8]<took[1]+2;
        Debug.Log($"Sparrow flock={ok} seconds 1/2/4/8={took[1]:F0}/{took[2]:F0}/{took[4]:F0}/{took[8]:F0}");
        return ok;
    }

    // Staying at the Watermolen brings birds after a warning; leaving in time, the break, a custom
    // match without mussen and the fight with the giant do not.
    static bool VerifyNest()
    {
        const float dt=1f/60;
        var meadow=new Vector3(4,.08f,-125);
        var street=new Vector3(2,.08f,-25);
        NightWatch Match(SparrowRule rule=SparrowRule.Normal)
        {
            var rules=MatchRules.Default;
            rules.Sparrows=rule;
            var w=new NightWatch(new HousePaths()){Rules=rules};
            w.Reset(2);
            w.giant.Open=true;
            w.pending=0;
            return w;
        }
        int Stay(NightWatch w,Vector3 at,float seconds)
        {
            w.lastPlayer=at;
            int before=w.serial;
            for(float t=0;t<seconds;t+=dt) w.TickNest(dt);
            return w.serial-before;
        }
        var w=Match();
        bool ok=Stay(w,meadow,NestWarning-1)==0 && !w.nestTold && Stay(w,meadow,2)==0 && w.nestTold;
        ok &= Stay(w,meadow,NestPatience-NestWarning)==1 && w.active.Exists(b=>b.sparrow && b.hp==SparrowHealth(1));
        // One bird at a time first. It has to be shot before the next one comes.
        ok &= Stay(w,meadow,NestGap*2)==0;
        for(int i=0;i<2;i++){w.active.Clear();ok &= Stay(w,meadow,NestGap-1)==1;}
        w.active.Clear();
        ok &= Stay(w,meadow,NestGap*2)==2;
        // A full horde does not keep them away, and they take no place of it.
        var full=Match();
        for(int i=0;i<ActiveCap;i++) full.active.Add(new Walker{slot=full.serial++,hp=1000,position=street});
        ok &= Stay(full,meadow,NestPatience+1)==1 && full.active.Count==ActiveCap+1 && full.NestBirds==1;
        ok &= Stay(full,meadow,NestPairs-3)==0;
        ok &= Stay(full,meadow,300)==NestCap-1 && full.NestBirds==NestCap && BirdDamage(full.active[^1])==55;
        // Away from there it calms down, and the warning comes again.
        float height=w.active[0].position.y;
        ok &= Stay(w,street,.5f)==0 && w.active[0].position.y>height && w.NestAlert==0;
        ok &= Stay(w,street,NestPatience)==0 && w.active.Count==0 && w.nestHeat==0 && !w.nestTold;
        w.active.Clear();
        ok &= Stay(w,meadow,NestPatience-1)==0;
        w.State=Phase.Break;
        ok &= Stay(w,meadow,60)==0;
        ok &= Stay(Match(SparrowRule.Off),meadow,120)==0;
        w=Match();
        w.giant.Open=false;
        ok &= Stay(w,meadow,120)==0;
        w=Match();
        w.SparrowRound=true;
        ok &= Stay(w,meadow,120)==0;
        // They stay in their own round: no Max Ammo, and the normal pause.
        w=Match();
        Stay(w,meadow,NestPatience+1);
        int score=w.Points;
        ok &= w.NestAlert==-1;
        w.ResolveHit(w.active[0],false,false,1,1);
        while(w.active.Count>0) w.ResolveHit(w.active[0],false,false,1,99999);
        ok &= w.Points==score;
        w.nestWait=0;
        w.TickNest(dt);
        var target=w.active[0];
        w.BlastWound(target,target.position,99999,1,null);
        ok &= w.Points==score;
        w.Tick(dt,meadow,Vector3.forward,false);
        ok &= w.State==Phase.Break && !w.pickups.Exists(p=>p.kind==Prize.MaxAmmo);
        Debug.Log($"Sparrow nest={ok}");
        return ok;
    }

    // Dives in the open, the way in under a roof, the seeds and the fall of a dead bird.
    bool VerifyFlight()
    {
        const float dt=1f/60;
        var open=new Vector3(0,200,0);
        void Clean()
        {
            Reset();
            spawnTime=999;pending=0;
            active.Clear();fallen.Clear();
        }
        Walker Bird(Vector3 at)
        {
            var bird=new Walker{position=at,sparrow=true,runner=true,hp=400,age=1,slot=1,heading=Vector3.back,wingTime=.5f};
            active.Add(bird);
            return bird;
        }
        // Standing still: several dives in half a minute, each with a warning, each worth 40.
        (int strikes,int dives,float warning) Attacked(float run)
        {
            Clean();
            lastPlayer=open;
            var bird=Bird(open+new Vector3(3,20,22));
            int strikes=0,dives=0;
            float warning=9,since=0;
            for(int i=0;i<60*30;i++)
            {
                var was=bird.wing;
                Health=MaxHealth;
                Hurt=0;
                bird.age+=dt;
                diveGap=Mathf.Max(0,diveGap-dt);
                // Runs from side to side.
                lastPlayer+=Vector3.right*(run*dt*(i/90%2==0?1:-1));
                Soar(bird,dt);
                since+=dt;
                if(was!=Wing.Stoop && bird.wing==Wing.Stoop){since=0;dives++;}
                if(Health<MaxHealth)
                {
                    strikes+=Health==MaxHealth-SparrowSwipe?1:100;
                    warning=Mathf.Min(warning,since);
                }
            }
            return (strikes,dives,warning);
        }
        var still=Attacked(0);
        var running=Attacked(6);
        bool dive=still.strikes>=4 && still.strikes<=12 && still.strikes>=still.dives-1 && still.warning>.8f &&
            running.dives>=4 && running.strikes<=running.dives;
        // Inside the house it lands outside, flies in low and still reaches the player.
        Clean();
        var room=Windows[0].point+Windows[0].normal*1.6f;
        room.y=.08f;
        bool roof=Roofed(room) && !Roofed(open),lands=false,reaches=false;
        var guest=Bird(room+new Vector3(4,18,-14));
        float inside=0;
        for(int i=0;i<60*60 && !reaches;i++)
        {
            Health=MaxHealth;
            Hurt=0;
            Tick(dt,room,Vector3.forward,false);
            lands|=guest.wing==Wing.Low;
            reaches=lands && Health<MaxHealth;
            inside+=dt;
        }
        // The seeds come first: it lands beside them, eats, and only then goes back to the player.
        Clean();
        lastPlayer=open+Vector3.right*5;
        var hungry=Bird(open+new Vector3(3,9,8));
        lure.active=lure.landed=true;
        lure.food=1;
        lure.fuse=FeedTime*2;
        lure.position=open;
        float ate=0,arrived=0;
        bool spared=true;
        for(int i=0;i<60*20 && lure.active;i++)
        {
            Soar(hungry,dt);
            if(hungry.attack==Attack.Eat) ate+=dt; else if(ate==0) arrived+=dt;
            TickEquipment(dt);
            spared &= Health==MaxHealth;
        }
        Soar(hungry,dt);
        bool feeds=spared && arrived<5 && Mathf.Abs(ate-FeedTime)<.2f && hungry.wing==Wing.Climb && hungry.attack!=Attack.Eat;
        // A walker eats too, and leaves the player next to it alone.
        Clean();
        var yard=new Vector3(14,.08f,-18.5f);
        var walker=new Walker{position=yard+Vector3.right*.8f,hp=1000,age=2,slot=1,heading=Vector3.left};
        active.Add(walker);
        lure.active=lure.landed=true;
        lure.food=1;
        lure.fuse=FeedTime*2;
        lure.position=yard+Vector3.up*.07f;
        for(int i=0;i<60*3;i++) Tick(dt,yard+Vector3.left*.9f,Vector3.forward,false);
        feeds &= walker.attack==Attack.Eat && Health==MaxHealth && lure.food<.7f && lure.food>.4f;
        for(int i=0;i<60*8 && Health==MaxHealth;i++) Tick(dt,yard+Vector3.left*.9f,Vector3.forward,false);
        feeds &= !lure.active && Health<MaxHealth;
        // Shot out of the sky it comes down on the ground below.
        Clean();
        var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.position=open-Vector3.up*.5f;
        floor.transform.localScale=new Vector3(60,1,60);
        Physics.SyncTransforms();
        var dead=Bird(open+Vector3.up*8);
        dead.velocity=Vector3.forward*7;
        ResolveHit(dead,false,false,5,9999);
        for(int i=0;i<60*2.5f;i++) Sail(dead,dt);
        bool falls=fallen.Contains(dead) && Mathf.Abs(dead.position.y-open.y)<.05f && dead.position.z>2 && dead.position.z<14;
        floor.SetActive(false);
        Object.Destroy(floor);
        Reset();
        // Drive a stuck bird against the mill ceiling and into each roof from above.
        bool Held(float x,float y,float direction,float limit)
        {
            var bird=new Walker{position=MillPoint(x,y,0),snag=1.6f};
            for(int i=0;i<180;i++)
            {
                Glide(bird,Vector3.up*(direction*8),30,1f/60);
                if(direction*(bird.position.y-limit)>0) return false;
            }
            return true;
        }
        bool mill=Roofed(MillPoint(0,.08f,0)) && Held(0,1,1,2.51f) &&
            Held(0,18,-1,15.65f) && !Clear(MillPoint(3.2f,5,0),MillPoint(3.2f,1,0),.3f);
        var tent=new Vector3(-9.85f,0,-67);
        bool canvas=true;
        foreach(float side in new[]{-1f,1f})
        {
            var panel=tent+Quaternion.Euler(0,107,0)*Vector3.forward*side;
            canvas &= !Clear(panel+Vector3.up*5,panel+Vector3.up*2,.35f) &&
                !Clear(panel+Vector3.up*2,panel+Vector3.up*5,.35f);
        }
        Debug.Log($"Sparrow mill roofs={mill} tent={canvas}");
        bool ok=mill && canvas && dive && roof && lands && reaches && feeds && falls;
        Debug.Log($"Sparrow flight dive={dive} (still {still.strikes}/{still.dives}, warned {still.warning:F2} s, running {running.strikes}/{running.dives}) "+
            $"roof={roof} lands={lands} reaches={reaches} ({inside:F0} s) feeds={feeds} (arrived {arrived:F1}, ate {ate:F1}) falls={falls} passed={ok}");
        return ok;
    }
}
