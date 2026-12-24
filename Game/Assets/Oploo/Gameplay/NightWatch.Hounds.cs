using UnityEngine;

// BO2 hellhound rounds (T6 _zm_ai_dogs.gsc): every 4-5 rounds after the first
// (5-6 rounds in), a wave of hounds replaces the walkers. The numbers are the
// T6 scripts': health by hound round 400 / 900 / 1300 / 1600 (cap), 6 hounds a
// player (8 from the third hound round), at most two alive a player, spawn
// spacing 3 / 2.5 / 2 / 1.5 s minus the round's progress after a 6 s opening
// wait, 40 damage a bite, and the last hound down drops a guaranteed Max Ammo.
public sealed partial class NightWatch
{
    public const int HoundSwipe=40;
    public const int HoundsPerPlayer=6,HoundsPerPlayerLate=8;
    public const float HoundCapPerPlayer=2f,HoundOpenDelay=6f,HoundBreak=8f;
    // Fixed-seed schedule (never the time-seeded reward stream) so the scripted
    // tests see the same hound rounds every run.
    public const int HoundSeed=0x0D06E5;
    public bool HoundRound {get;private set;}
    public int HoundCount {get;private set;}
    public int NextHoundRound {get;private set;}
    public bool IncomingHound => State==Phase.Break && Round+1==NextHoundRound;
    int houndTotal;
    Vector3 houndLastDown;
    bool houndDropped;
    System.Random houndRoll=new(HoundSeed);

    public static int HoundHealth(int count)=>count<=1?400:count==2?900:count==3?1300:1600;
    public static int HoundTotal(int count,int players)=>Mathf.Clamp(players,1,8)*(count<3?HoundsPerPlayer:HoundsPerPlayerLate);
    public static float HoundSpacing(int count)=>count<=1?3f:count==2?2.5f:count==3?2f:1.5f;

    void ResetHounds(int openingRound)
    {
        HoundRound=false;
        HoundCount=0;
        houndTotal=0;
        houndDropped=false;
        houndLastDown=Vector3.zero;
        houndRoll=new System.Random(HoundSeed);
        // Round zero never comes, so it stands for no hounds at all.
        NextHoundRound=Rules.Hounds switch {
            HoundRule.Off=>0,
            HoundRule.Every=>openingRound,
            _=>openingRound+houndRoll.Next(5,7)};
    }

    void HoundDown(Walker e)=>houndLastDown=e.position;

    // Scripted-test helper: jump straight into the next hound round with a two-hound pack
    // already on the ground ahead of `eye` (facing `forward`), so the survival test can
    // capture the hound look posed, lit and graded without playing to round 6 or 7.
    internal void PreviewHounds(Vector3 eye,Vector3 forward)
    {
        Round=NextHoundRound;
        StartWave();
        pending=0;
        active.Clear();
        forward.y=0;
        forward=forward.sqrMagnitude<.01f?Vector3.forward:forward.normalized;
        var side=new Vector3(forward.z,0,-forward.x);
        for(int i=0;i<2;i++)
        {
            var p=eye+forward*(i==0?4.4f:6.2f)+side*(i==0?-.75f:1.0f);
            if(Physics.Raycast(p+Vector3.up*1.4f,Vector3.down,out var hit,3f,1,QueryTriggerInteraction.Ignore)) p.y=hit.point.y;
            active.Add(new Walker{position=p,hound=true,runner=true,hp=HoundHealth(1),age=2f,slot=i+1,
                heading=-forward,travel=i==0?1.1f:2.4f,gait=1});
        }
    }

    // Fake-player tick for the preview above: keeps the player at full health so the pack
    // never hurts the scripted run's state while the hounds settle into their gait.
    internal void PreviewHoundsTick(Vector3 eye,float dt)
    {
        Health=MaxHealth;
        Hurt=0;
        Tick(dt,eye,Compensate(Vector3.zero),false,false,false,true);
    }

    // Leg wounds topple a walker; a hound keeps running on a torn leg.
    void LegWound(Walker e)
    {
        if(e.hp>0 && !e.hound && e.legDamage>=Mathf.Min(185,Toughness(ZombieHealth(Round))*.34f)) e.crawler=true;
    }

    // The round's guaranteed reward: the last hound down drops Max Ammo where it fell.
    void MaxAmmoDrop(Vector3 position)
    {
        if(!Landing(position,out var point)) point=new Vector3(position.x,.08f,position.z);
        pickups.Add(new Pickup{point=point,kind=Prize.MaxAmmo,life=26.5f});
    }

    internal static bool VerifyHounds()
    {
        bool numbers=HoundHealth(1)==400 && HoundHealth(2)==900 && HoundHealth(3)==1300 &&
            HoundHealth(4)==1600 && HoundHealth(9)==1600 &&
            HoundTotal(1,1)==6 && HoundTotal(2,1)==6 && HoundTotal(3,1)==8 && HoundTotal(1,2)==12 &&
            HoundTotal(3,4)==32 && HoundSpacing(1)==3f && HoundSpacing(2)==2.5f &&
            HoundSpacing(3)==2f && HoundSpacing(4)==1.5f;
        var w=new NightWatch(new HousePaths());
        // Opening rounds are walker rounds; the first hound round lands 5 or 6 rounds in.
        bool schedule=w.NextHoundRound>=6 && w.NextHoundRound<=7 && !w.HoundRound;
        for(int r=1;r<w.NextHoundRound;r++)
        {
            w.Round=r;
            w.StartWave();
            schedule &= !w.HoundRound && w.Remaining==SquadTotal(r,1);
        }
        int first=w.NextHoundRound;
        w.Round=first;
        w.StartWave();
        schedule &= w.HoundRound && w.HoundCount==1 && w.State==Phase.Wave &&
            w.Remaining==HoundTotal(1,1) && Mathf.Abs(w.spawnTime-HoundOpenDelay)<.001f;
        // Hounds are runners with the BO2 health; the pack sizes follow the alive cap, and
        // a hound round never rolls a random drop.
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
                    pack &= e.hound && e.runner && e.hp==HoundHealth(1) && !e.breaching && e.entry<0;
                }
            // Let the pair close in and bite, then thin it so the next hound can spawn;
            // once the last one has spawned, put the remainder down.
            if(w.Enemies.Count>0 && (w.Enemies.Count>=2 || w.pending==0) && w.Enemies[0].age>4f)
                w.ResolveHit(w.Enemies[0],false,false,1f,99999);
        }
        string houndWhy="no break";
        if(w.State==Phase.Break)
        {
            bool dropped=w.Pickups.Count==1 && w.Pickups[0].kind==Prize.MaxAmmo && w.Reachable(w.Pickups[0].point);
            roundOk=born==6 && peak<=2 && firstAt>=HoundOpenDelay-.05f && dropped &&
                Mathf.Abs(w.Timer-HoundBreak)<.001f && w.NextHoundRound>=first+4 && w.NextHoundRound<=first+5;
            houndWhy=$"born={born==6} peak={peak<=2} first={firstAt>=HoundOpenDelay-.05f}({firstAt:F2}) dropped={dropped}[n={w.Pickups.Count},reach={(w.Pickups.Count>0&&w.Reachable(w.Pickups[0].point))},kind={(w.Pickups.Count>0?w.Pickups[0].kind.ToString():"-")}] timer={w.Timer} next={w.NextHoundRound-first}";
        }
        // The bite: 40 a swipe, lunging in from beyond a walker's reach.
        w.Reset();
        w.spawnTime=999;
        w.pending=0;
        var hound=new Walker{position=start+Vector3.forward*2.1f,hound=true,runner=true,hp=HoundHealth(1),age=1,slot=1,heading=Vector3.back};
        w.active.Add(hound);
        bool bite=w.BeginAttack(hound,start,2.1f,0) && hound.attack==Attack.Lunge;
        w.Health=w.MaxHealth;
        w.Hurt=0;
        for(int i=0;i<60 && hound.swing>.45f;i++) w.ResolveAttack(hound,start,1f/60,w);
        bite &= w.Health==w.MaxHealth-HoundSwipe && w.Hurt>0;
        // A hound's skull is its head, and it never crawls down to a floor pose.
        var skull=hound.Skull-hound.position;
        pack &= skull.y>.5f && skull.z<-.3f;
        w.Reset();
        w.spawnTime=999;
        w.pending=0;
        var legs=new Walker{position=start+Vector3.forward*3,hp=HoundHealth(1),hound=true,runner=true,age=1};
        w.active.Add(legs);
        legs.legDamage=9999;
        w.LegWound(legs);
        pack &= !legs.crawler;
        Debug.Log($"Hounds numbers={numbers} schedule={schedule} pack={pack} born={born} peak={peak} first={firstAt:F1} round={roundOk} bite={bite} why={houndWhy}");
        w.Reset();
        return numbers && schedule && pack && roundOk && bite;
    }
}
