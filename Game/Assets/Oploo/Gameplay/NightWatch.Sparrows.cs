using UnityEngine;

// Hell mussen: every 4-5 rounds after the first (5-6 rounds in), a flock of hell sparrows replaces
// the walkers. The numbers are those of the BO2 dog rounds (T6 _zm_ai_dogs.gsc): health by flock
// 400 / 900 / 1300 / 1600 (cap), 6 birds a player (8 from the third flock), at most two alive a
// player, spawn spacing 3 / 2.5 / 2 / 1.5 s minus the round's progress after a 6 s opening wait,
// 40 damage a strike, and the last bird down drops a guaranteed Max Ammo. NightWatch.Flight.cs
// has the way they fly.
public sealed partial class NightWatch
{
    public const int SparrowSwipe=40;
    public const int SparrowsPerPlayer=6,SparrowsPerPlayerLate=8;
    public const float SparrowCapPerPlayer=2f,SparrowOpenDelay=6f,SparrowBreak=8f;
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

    // Leg wounds topple a walker; a bird flies on.
    void LegWound(Walker e)
    {
        if(e.hp>0 && !e.sparrow && !e.Special && e.legDamage>=Mathf.Min(185,Toughness(ZombieHealth(Round))*.34f)) e.crawler=true;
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
                Mathf.Abs(w.Timer-SparrowBreak)<.001f && w.NextSparrowRound>=first+4 && w.NextSparrowRound<=first+5;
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
        return numbers & schedule & pack & roundOk & bite & w.VerifyFlight();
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
        bool ok=dive && roof && lands && reaches && feeds && falls;
        Debug.Log($"Sparrow flight dive={dive} (still {still.strikes}/{still.dives}, warned {still.warning:F2} s, running {running.strikes}/{running.dives}) "+
            $"roof={roof} lands={lands} reaches={reaches} ({inside:F0} s) feeds={feeds} (arrived {arrived:F1}, ate {ate:F1}) falls={falls} passed={ok}");
        return ok;
    }
}
