using System.Collections.Generic;
using UnityEngine;

// The local authority owns timing, spawns, movement and damage. Inputs and
// rendering live outside this class so the same tick can later run on a host.
public sealed partial class NightWatch
{
    public enum Phase { Wave, Break, Lost }
    public sealed class Walker
    {
        public int slot,hp;
        public Vector3 position,heading;
        public float age,stagger,travel,gait,swing,fall;
        public bool critical,runner,breaching;
        public float vault;
        public float gateLift;
        // Read-only display fields for animation flinch/death (set in ResolveHit / Splash).
        public Vector3 LastHitPoint {get;private set;}
        public bool LastHitHead {get;private set;}
        public bool LastHitKilled {get;private set;}
        public float LastHitTime {get;private set;}
        internal void MarkHit(Vector3 point,bool head,bool killed)
        {
            LastHitPoint=point;LastHitHead=head;LastHitKilled=killed;LastHitTime=Time.time;
        }
        public Vector3 PoseOrigin=>position+Vector3.up*gateLift;

        public void ClearGate(bool open)
        {
            // Pathfinding stays on the ground. The mesh and hit target rise together.
            float span=2;
            if(!open)
            {
                if(Mathf.Abs(position.z-Sites[0].z)<.85f) span=Mathf.Abs(position.x-9.2f);
                if(Mathf.Abs(position.x-Sites[1].x)<1.17f) span=Mathf.Min(span,Mathf.Abs(position.z-Sites[1].z));
            }
            vault=1-Mathf.SmoothStep(0,1,span/1.1f);
            gateLift=.98f*vault;
        }
        public float Stride=>travel*(runner?2.89f:4.65f+.17f*(slot%3))+slot*2.7f;
        public float Stumble=>Mathf.Pow(Mathf.Max(0,Mathf.Sin(Stride*.34f+slot)),10)*(runner?.44f:1);
        public float Speed(int round)=>(runner?Mathf.Min(4.35f,2.88f+.14f*round):Mathf.Min(2.16f,1.43f+.089f*round))
            *(.95f+.025f*(slot%5))*(1-.38f*Stumble);

        // A single, authored one-way link. Stay on the floor between the two jumps.
        public void CrossGarden(float dt,int round)
        {
            heading=Vector3.left;
            float x=position.x;
            float centre=x>29.45f?31.5f:27.36f;
            float span=centre>30?1.12f:1.04f;
            float speed=Mathf.Abs(x-centre)<span?(runner?2.5f:1.76f):Speed(round);
            float next=Mathf.Max(26.19f,x-speed*dt);
            travel+=x-next;
            gait=1;
            float u=Mathf.Clamp01(1-Mathf.Abs(next-centre)/span);
            vault=u*(2-u);
            position=new Vector3(next,.08f+vault*(centre>30?.8f:1.01f),-21);
            breaching=next>26.19f;
        }
    }
    public int Ammo {get;private set;}
    public int Reserve {get;private set;}
    // One right-HUD note: a hit/kill award and the time left before it fades.
    // Awards runs oldest-first so the newest note is always the last entry.
    public readonly struct AwardNote
    {
        public readonly int Award;
        public readonly string Label;
        public readonly float Time;
        public AwardNote(int award,string label,float time){Award=award;Label=label;Time=time;}
    }
    public const float AwardLife=.6f;
    public const int AwardCap=12;
    public IReadOnlyList<AwardNote> Awards=>awards;
    readonly List<AwardNote> awards=new();
    // Newest note, under the old names the hit-marker and HUD readers use.
    public int Award=>awards.Count>0?awards[awards.Count-1].Award:0;
    public float AwardTime=>awards.Count>0?awards[awards.Count-1].Time:0f;
    public string KillLabel=>awards.Count>0?awards[awards.Count-1].Label:"";
    void NoteAward(int award,string label)
    {
        if(awards.Count>=AwardCap) awards.RemoveAt(0);
        awards.Add(new AwardNote(award,label,AwardLife));
    }
    public IReadOnlyList<Walker> Fallen=>fallen;
    readonly List<Walker> fallen=new();
    public int Points {get;private set;}
    public int Capacity => Current.Magazine(Packed);
    public float Reload {get;private set;}
    public float MeleeTime {get;private set;}
    public float Hit {get;private set;}
    public int Shots {get;private set;}
    public const float Delay=.16f;
    // BO2 numbers. Health climbs by a flat 100 to Round 9, then by 10% a round.
    // Base damage never scales with the round, so guns drop off on their own.
    public const int ActiveCap=24,PlayerHealth=150,MeleeDamage=150,ZombieSwipe=50;
    public const float DropStart=8,DropEnd=28;
    // Deterministic spread stream: a fixed-seed xorshift, never UnityEngine.Random,
    // so the scripted survival run resolves the same pellet offsets every time.
    public const uint ShotSeed=0x2F6E2B1;
    float aimHold,motionGrace;
    bool moving, hasLastPlayer;
    Vector3 lastPlayer;
    // Effective cone half-angle (degrees) for the next shot: hip cone wider while
    // moving, collapsed to the ADS cone when the trigger is held to the shoulder.
    public float CurrentSpread {
        get {
            var gun=Current;
            if(gun==null) return 0f;
            float deg=gun.HipSpread*(moving?1.4f:1f);
            return deg*Mathf.Lerp(1f,gun.AdsSpread,aimHold);
        }
    }
    // Fuzz harness probe (`-oplooFuzz`): read-only view of the walker flow field.
    internal bool FuzzPathConnected(Vector3 p)=>paths.Connected(p);
    public bool DoubleTap=>Has(3);
    public bool Deadshot=>Has(4);
    public static int ZombieHealth(int round)=>
        round<10?150+100*(round-1):Mathf.RoundToInt(950*Mathf.Pow(1.1f,round-9));
    // Solo totals observed in play to Round 9, then the community fit for round 10+.
    // A larger squad only multiplies how many zombies a round sends, never their health.
    public int Players=1;
    // BO2 (_zm.gsc): 24 alive at once, 24 + squad bonus as the round total, cut by an
    // early-round factor until round 6, then the 10%+ boost from round 10.
    public const int AiPerPlayer=6;
    public const float BetweenRounds=10,RoundStartDelay=2;
    public static int SquadTotal(int round,int players)
    {
        players=Mathf.Clamp(players,1,4);
        float multiplier=Mathf.Max(1,round/5f);
        if(round>=10) multiplier*=round*.15f;
        int max=ActiveCap+(players==1?Mathf.FloorToInt(.5f*AiPerPlayer*multiplier)
            :Mathf.FloorToInt((players-1)*AiPerPlayer*multiplier));
        return round<2?Mathf.FloorToInt(max*.25f):
            round<3?Mathf.FloorToInt(max*.3f):
            round<4?Mathf.FloorToInt(max*.5f):
            round<5?Mathf.FloorToInt(max*.7f):
            round<6?Mathf.FloorToInt(max*.9f):max;
    }
    public Phase State { get; private set; }
    public int Health { get; private set; }
    public int Round { get; private set; }
    public int Cleared { get; private set; }
    public float Timer { get; private set; }
    public float Cooldown { get; private set; }
    public float Hurt { get; private set; }
    public int Remaining => pending+active.Count;
    public bool Finished => State==Phase.Lost;
    // Reads only for the records screen: counted alongside kills, never consulted by the simulation.
    public int Headshots {get;private set;}
    public IReadOnlyDictionary<Gear,int> RunWeaponKills=>runWeaponKills;
    readonly Dictionary<Gear,int> runWeaponKills=new();
    void RecordKill(Gear weapon,bool headshot)
    {
        runWeaponKills.TryGetValue(weapon,out int prior);
        runWeaponKills[weapon]=prior+1;
        if(headshot) Headshots++;
    }
    public IReadOnlyList<Walker> Enemies=>active;
    readonly List<Walker> active=new();
    readonly HousePaths paths;
    int pending,serial;
    float spawnTime;
    public static readonly Vector3[] Entries={
        new(5,.08f,-18.8f), new(39.6f,.08f,-31),
        new(43.6f,.08f,-17), new(12,.08f,-16.2f)
    };

    static readonly Vector3[] StreetEntries={new(3,.08f,-33),new(32,.08f,-35),new(-2,.08f,-16),new(5,.08f,-26)};
    static readonly Vector3[] MillEntries={new(1,.08f,-43),new(-28,.08f,-56),new(-42,.08f,-66),
        new(-52,.08f,-59),new(-41,.08f,-50),new(-17,.08f,-64)};

    static readonly Vector3[] ChurchEntries={new(14,.08f,29),new(10,.08f,43),new(31,.08f,29),
        new(49,.08f,29),new(61,.08f,38),new(66,.08f,44),new(59,.08f,51),new(70,.08f,50)};
    static readonly Vector3[] RoadEntries={new(1,.08f,-9),new(3,.08f,7),new(4,.08f,20),new(5,.08f,28)};
    public NightWatch(HousePaths paths)
    {
        this.paths=paths;
        Reset();
    }
    public void Reset(int firstRound=1)
    {
        ResetGear();
        ResetRewards();
        ResetSites();
        active.Clear();
        fallen.Clear();
        Reserve=4*Capacity;
        awards.Clear();
        Round=firstRound;
        serial=Cleared=0;
        StartWave();
        Ammo=Capacity;
        Points=Shots=0;
        MeleeTime=Hit=Reload=Cooldown=Hurt=0;
        aimHold=motionGrace=0;
        moving=false;
        hasLastPlayer=false;
        lastPlayer=Vector3.zero;
        Health=PlayerHealth;
        Headshots=0;
        runWeaponKills.Clear();
    }

    static bool Runner(int round,int ordinal,int players)
    {
        int count=SquadTotal(round,players);
        int fast=Mathf.RoundToInt(count*Mathf.Clamp((round-2)*.09f,0,.8f));
        return (ordinal+1)*fast/count!=ordinal*fast/count;
    }

    internal static bool VerifyScaling()
    {
        bool health=ZombieHealth(1)==150 && ZombieHealth(9)==950 && ZombieHealth(10)==1045 &&
            ZombieHealth(20)==2710 && ZombieHealth(30)==7030;
        bool totals=SquadTotal(1,1)==6 && SquadTotal(1,2)==7 && SquadTotal(1,3)==9 && SquadTotal(1,4)==10 &&
            SquadTotal(5,1)==24 && SquadTotal(9,1)==29 && SquadTotal(9,4)==56 &&
            SquadTotal(10,1)==33 && SquadTotal(20,1)==60 && SquadTotal(20,4)==240;
        Debug.Log($"BO2 scale health={health} totals={totals} HP1/9/10/20={ZombieHealth(1)}/{ZombieHealth(9)}/{ZombieHealth(10)}/{ZombieHealth(20)} round20 squad={SquadTotal(20,1)}/{SquadTotal(20,4)} cap={ActiveCap}");
        return health && totals;
    }

    internal static bool VerifyRunners()
    {
        int prior=0;
        for(int round=1;round<=15;round++)
        {
            int fast=0;
            for(int i=0;i<SquadTotal(round,1);i++) if(Runner(round,i,1)) fast++;
            if(round<=2?fast!=0:fast<=prior) return false;
            prior=fast;
        }
        return true;
    }

    void StartWave()
    {
        State=Phase.Wave;
        Timer=0;
        roundDrops=0;
        // BO2 waits two seconds before the first arrival; the opening round still starts at once.
        spawnTime=Round>1?RoundStartDelay:0;
        pending=SquadTotal(Round,Players);
    }

    // The one damage rule: flat base damage per shot, a drop-off between two ranges,
    // class headshot multipliers, pellets, and Double Tap II on bullets but never on
    // explosives. Nothing here reads the round number.
    public int Blast(Shot shot,float distance,bool critical)
    {
        float t=Mathf.Clamp01((distance-DropStart)/(DropEnd-DropStart));
        float hit=Mathf.Lerp(shot.Close,shot.Far,t);
        if(critical) hit*=shot.Head*(Deadshot?2:1);
        if(DoubleTap && !shot.Explosive) hit*=2;
        return Mathf.Max(1,Mathf.RoundToInt(hit))*shot.Pellets;
    }
    public Shot FireShot()=>Current.Fire(Packed);
    // One pellet's damage: the Blast rule without the pellet tally, with the gun's
    // own falloff window (same 8/28 shape for rifles/pistols, tighter for shotguns
    // and stretched out for the sniper). Rounds to at least one point.
    public int PelletDamage(Gear gun,Shot shot,float distance,bool critical)
    {
        float t=Mathf.Clamp01((distance-gun.FalloffStart)/Mathf.Max(.01f,gun.FalloffEnd-gun.FalloffStart));
        float hit=Mathf.Lerp(shot.Close,shot.Far,t);
        if(critical) hit*=shot.Head*(Deadshot?2:1);
        if(DoubleTap && !shot.Explosive) hit*=2;
        return Mathf.Max(1,Mathf.RoundToInt(hit));
    }
    static uint ShotMix(uint x){x^=x<<13;x^=x>>17;x^=x<<5;return x;}
    // Deterministic offset inside the current cone: uniform in the disc, angular
    // radius sqrt(u), so every pellet/bullet lands in the cone half-angle.
    internal static Vector3 SpreadAim(Vector3 aim,float coneDeg,ref uint state)
    {
        Vector3 axis=aim.normalized;
        if(coneDeg<=0f) return axis;
        if(state==0) state=ShotSeed;
        state=ShotMix(state);
        float u=Mathf.Sqrt((state&0xFFFFFF)/(float)0x1000000);
        state=ShotMix(state);
        float theta=(state&0xFFFFFF)/(float)0x1000000*Mathf.PI*2;
        float slope=Mathf.Tan(u*coneDeg*Mathf.Deg2Rad);
        Vector3 right=Vector3.Cross(Vector3.up,axis);
        if(right.sqrMagnitude<1e-5f) right=Vector3.Cross(Vector3.forward,axis);
        right.Normalize();
        Vector3 up=Vector3.Cross(axis,right);
        return (axis+right*(Mathf.Cos(theta)*slope)+up*(Mathf.Sin(theta)*slope)).normalized;
    }
    // Double Tap II fires a third faster and doubles bullet damage.
    public float FireDelay=>Current.Cadence(Packed)*(DoubleTap?.75f:1);
    // A packed round with a splash radius wears down the crowd around the target.
    void Splash(Vector3 point,float radius,Walker ignore)
    {
        for(int i=active.Count-1;i>=0;i--)
        {
            var other=active[i];
            if(other==ignore || (other.PoseOrigin-point).sqrMagnitude>radius*radius) continue;
            int shrapnel=Instant>0?other.hp:Mathf.Max(1,Mathf.RoundToInt(
                Blast(FireShot(),Vector3.Distance(other.position,point),false)*.6f));
            other.hp-=shrapnel;
            other.stagger=.19f;
            other.MarkHit(point,false,other.hp<=0);
            if(other.hp>0) continue;
            active.RemoveAt(i);
            Cleared++;
            RecordKill(Current,false);
            Drop(other.position);
            fallen.Add(other);
            // BO2 pays 50 for an explosive kill and never for the blast damage itself.
            Earn((Double>0?2:1)*50);
        }
    }

    void ResolveHit(Walker target,bool critical,bool melee,float distance,int damage)
    {
        Hit=.12f;
        target.hp-=Instant>0?target.hp:damage;
        target.stagger=.19f;
        target.critical=critical;
        target.swing=0;
        target.MarkHit(target.PoseOrigin+new Vector3(target.heading.x,0,target.heading.z).normalized*.2f+Vector3.up*(critical?1.55f:1.15f),critical,target.hp<=0);
        int award=10;
        string label="";
        if(target.hp<=0)
        {
            active.Remove(target);
            Cleared++;
            Drop(target.position);
            award=melee?130:critical?100:60;
            label=melee?"MELEE":critical?"HEADSHOT":"";
            if(!melee) RecordKill(Current,critical);
            fallen.Add(target);
        }
        if(!melee && FireShot().Splash>0) Splash(target.PoseOrigin,FireShot().Splash,target);
        if(Double>0) award*=2;
        Earn(award);
        NoteAward(award,label);
    }

    internal bool VerifyTally(Vector3 player)
    {
        player.y=.08f;
        // Headshot kill with the starter pistol.
        Reset();
        spawnTime=2;
        active.Add(new Walker{position=player+Vector3.forward,hp=ZombieHealth(1),age=1});
        Tick(.22f,player,Vector3.forward,true);
        bool ok=Headshots==1 && Cleared==1 && runWeaponKills.TryGetValue(Current,out int heads) && heads==1;
        // Body shots are not headshots.
        Reset();
        spawnTime=2;
        active.Add(new Walker{position=player+Vector3.forward,hp=ZombieHealth(1),age=1});
        for(int i=0;i<2;i++) Tick(.22f,player,new Vector3(0,-.45f,1).normalized,true);
        ok &= Headshots==0 && Cleared==1 && runWeaponKills.TryGetValue(Current,out int body) && body==1;
        // Melee counts as a kill but not toward a weapon.
        Reset();
        spawnTime=2;
        active.Add(new Walker{position=player+Vector3.forward,hp=ZombieHealth(1),age=1});
        Tick(.22f,player,Vector3.forward,true,false,true);
        ok &= Headshots==0 && Cleared==1 && runWeaponKills.Count==0;
        Reset();
        Debug.Log($"Headshot and weapon tally={ok}");
        return ok;
    }

    // The right-HUD feed keeps every hit/kill note still inside its lifetime, so a
    // shotgun spread or a burst of kills stacks rows instead of overwriting one.
    internal bool VerifyFeed(Vector3 player)
    {
        player.y=.08f;
        // Two body hits in the same tick: two +10 notes, oldest first, newest last.
        Reset();
        spawnTime=2;
        var a=new Walker{position=player+Vector3.forward*5,hp=ZombieHealth(1),age=1};
        var b=new Walker{position=player+Vector3.forward*5+Vector3.right*.4f,hp=ZombieHealth(1),age=1};
        active.Add(a);
        active.Add(b);
        ResolveHit(a,false,false,5,10);
        ResolveHit(b,false,false,5,10);
        bool ok=Awards.Count==2 && Awards[0].Award==10 && Awards[1].Award==10 &&
            Awards[0].Label=="" && Awards[1].Label=="" &&
            Mathf.Abs(Awards[0].Time-AwardLife)<.0001f && Mathf.Abs(Awards[1].Time-AwardLife)<.0001f &&
            Award==10 && Mathf.Abs(AwardTime-AwardLife)<.0001f && KillLabel=="";
        bool c1=ok;
        // Two kills in one tick under Double Tap: body +60 and headshot +100 both double.
        Reset();
        spawnTime=2;
        Double=2;
        a=new Walker{position=player+Vector3.forward*5,hp=1,age=1};
        b=new Walker{position=player+Vector3.forward*5+Vector3.right*.4f,hp=1,age=1};
        active.Add(a);
        active.Add(b);
        ResolveHit(a,false,false,5,10);
        ResolveHit(b,true,false,5,10);
        ok &= Awards.Count==2 && Awards[0].Award==120 && Awards[1].Award==200 &&
            Awards[0].Label=="" && Awards[1].Label=="HEADSHOT" &&
            Award==200 && KillLabel=="HEADSHOT" && Points==320;
        bool c2=ok;
        // Lifetimes run on simulation dt: both notes age together, the older one
        // expires after its .6 s while a later note keeps its own remaining life.
        Reset();
        spawnTime=2;
        a=new Walker{position=player+Vector3.forward*5,hp=ZombieHealth(1),age=1};
        active.Add(a);
        ResolveHit(a,false,false,5,10);
        for(int i=0;i<4;i++) Tick(.1f,player,Vector3.zero,false);
        ok &= Awards.Count==1 && Mathf.Abs(Awards[0].Time-.2f)<.001f && Award==10;
        bool c3a=ok;
        b=new Walker{position=player+Vector3.forward*5+Vector3.right*.4f,hp=ZombieHealth(1),age=1};
        active.Add(b);
        ResolveHit(b,false,false,5,10);
        for(int i=0;i<3;i++) Tick(.1f,player,Vector3.zero,false);
        ok &= Awards.Count==1 && Mathf.Abs(Awards[0].Time-.3f)<.001f && Award==10 && Awards[0].Label=="";
        bool c3b=ok;
        // A fourth step clears the float residue: 0.6f - 4 * 0.1f can land a hair above zero.
        for(int i=0;i<4;i++) Tick(.1f,player,Vector3.zero,false);
        ok &= Awards.Count==0 && Award==0 && AwardTime==0 && KillLabel=="";
        bool c3c=ok;
        // Bounded history: once AwardCap notes are alive the oldest drops off.
        Reset();
        spawnTime=2;
        a=new Walker{position=player+Vector3.forward*5,hp=1,age=1};
        active.Add(a);
        ResolveHit(a,false,true,5,10);
        for(int i=0;i<AwardCap;i++)
        {
            var w=new Walker{position=player+Vector3.forward*5,hp=100000,age=1};
            active.Add(w);
            ResolveHit(w,false,false,5,10);
        }
        bool capped=Awards.Count==AwardCap && Award==10 && KillLabel=="";
        foreach(var note in Awards) capped &= note.Award==10 && note.Label=="";
        ok &= capped;
        Reset();
        Debug.Log($"Award feed passed={ok} hits={c1} doubled={c2} aged={c3a} staggered={c3b} expired={c3c} capped={capped} count={Awards.Count}");
        return ok;
    }

    internal bool VerifyBonuses(Vector3 player)
    {
        player.y=.08f;
        // Round 1 walkers carry 150 health, so the OP-12 needs two body shots, one
        // headshot, and the knife is worth exactly one walker.
        bool Check(bool melee,bool head,bool doubled,int expected,int hits,float distance=1)
        {
            Reset();
            spawnTime=2;
            if(doubled) Double=2;
            active.Add(new Walker{position=player+Vector3.forward*distance,hp=ZombieHealth(1),age=1});
            var aim=head||melee?Vector3.forward:new Vector3(0,-.45f,1).normalized;
            for(int i=0;i<hits;i++) Tick(.22f,player,aim,true,false,melee);
            return Points==expected && Cleared==(expected>0?1:0) && Ammo==Capacity-(melee?0:hits);
        }
        bool ok=Check(false,false,false,70,2) && Check(false,true,false,100,1) && Check(true,false,false,130,1)
            && Check(false,false,true,140,2) && Check(true,false,true,260,1) && Check(false,true,true,200,1)
            && Check(true,false,false,0,1,3);
        Reset();
        Debug.Log($"Melee, headshot and bonus payouts={ok}");
        return ok;
    }

    public void Tick(float dt,Vector3 player,Vector3 aim,bool fire,bool reload=false,bool melee=false,bool aimed=false)
    {
        if(Finished) return;
        if(dt>0f && hasLastPlayer)
        {
            // Do not widen the cone from vertical motion or flicker on catch-up ticks.
            Vector3 delta=player-lastPlayer;
            delta.y=0;
            motionGrace=delta.sqrMagnitude>dt*dt?.065f:Mathf.Max(0,motionGrace-dt);
            moving=motionGrace>0;
        }
        lastPlayer=player;
        hasLastPlayer=true;
        aimHold=Mathf.MoveTowards(aimHold,aimed && Reload<=0 && MeleeTime<=0?1f:0f,dt>0f?dt/.15f:1f);
        MeleeTime=Mathf.Max(0,MeleeTime-dt);
        TickSites(dt);
        TickRewards(dt,player);
        if(player.y<.3f || !(MillOpen && player.z< -40 || ChurchOpen && player.z>20)) player.y=.08f;
        Hurt=Mathf.Max(0,Hurt-dt);
        Cooldown=Mathf.Max(0,Cooldown-dt);
        Hit=Mathf.Max(0,Hit-dt);
        for(int i=awards.Count-1;i>=0;i--)
        {
            var note=awards[i];
            float left=note.Time-dt;
            if(left<=0){awards.RemoveAt(i);continue;}
            awards[i]=new AwardNote(note.Award,note.Label,left);
        }
        for(int i=fallen.Count-1;i>=0;i--)
        {
            fallen[i].fall+=dt;
            if(fallen[i].fall>=2) fallen.RemoveAt(i);
        }
        if(reload && Ammo<Capacity && Reserve>0 && Reload<=0) BeginReload();
        if(Reload>0)
        {
            Reload=Mathf.Max(0,Reload-dt);
            if(Reload==0)
            {
                int transfer=Mathf.Min(Capacity-Ammo,Reserve);
                Ammo+=transfer;
                Reserve-=transfer;
            }
        }
        if(State==Phase.Break && (Timer-=dt)<=0)
        {
            Round++;
            StartWave();
        }
        paths.Track(player);
        spawnTime-=dt;
        // 24 walkers at once; the rest of the round waits in reserve and feeds in as
        // the herd thins, so a lone survivor lets the player breathe.
        if(State==Phase.Wave && pending>0 && spawnTime<=0 && active.Count<ActiveCap)
        {
            int entrances=Round<3?2:Round<4?3:4;
            var entries=Entries;
            if(ChurchOpen && player.z> -12.6f) entries=player.z>26?ChurchEntries:RoadEntries;
            else if(MillOpen && player.z< -37.4f) entries=MillEntries;
            else if(StreetOpen && (player.x<8.6f || player.z< -28)) entries=StreetEntries;
            if(entries!=Entries) entrances=entries.Length;
            int index=serial%entrances;
            for(int i=0;i<entrances;i++)
            {
                var spawn=entries[(index+i)%entrances];
                if(entries==RoadEntries && Mathf.Abs(spawn.z-player.z)>44) continue;
                if((spawn-player).sqrMagnitude<(entries==Entries?25:81) || Physics.CheckCapsule(spawn+Vector3.up*.39f,spawn+Vector3.up*1.39f,.31f,1) || !paths.Connected(spawn)) continue;
                int ordinal=SquadTotal(Round,Players)-pending;
                bool breach=entries==Entries && Round>=2 && ordinal%4==2 && player.x<26 &&
                    !active.Exists(w=>w.breaching);
                if(breach) spawn=new Vector3(35.6f,.08f,-21);
                active.Add(new Walker{position=spawn,runner=Runner(Round,ordinal,Players),breaching=breach,hp=ZombieHealth(Round),slot=serial++,heading=Vector3.ProjectOnPlane(player-spawn,Vector3.up).normalized});
                pending--;
                // BO2 pacing: one spawn every two seconds on Round 1, tightening by 5%
                // a round until it reaches the floor.
                spawnTime=Mathf.Max(.08f,2*Mathf.Pow(.95f,Round-1));
                break;
            }
        }
        if(melee && MeleeTime<=0)
        {
            MeleeTime=.52f;
            Walker nearest=null;
            float best=1.85f;
            var from=player+Vector3.up*1.25f;
            foreach(var e in active)
            {
                var delta=e.position+Vector3.up*1.25f-from;
                float distance=delta.magnitude;
                if(e.age<.5f || distance>=best || Vector3.Dot(delta,aim)<.65f*distance ||
                    Physics.Linecast(from,from+delta,1,QueryTriggerInteraction.Ignore)) continue;
                nearest=e;
                best=distance;
            }
            if(nearest!=null) ResolveHit(nearest,false,true,best,MeleeDamage);
        }
        if(MeleeTime<=0 && fire && Ammo>0 && Cooldown<=0 && Reload<=0)
        {
            Shots++;
            Cooldown=FireDelay;
            // BO2: no free bullets. An empty gun with an empty reserve stays empty.
            if(--Ammo==0 && Reserve>0) BeginReload();
            var gun=Current;
            var shot=FireShot();
            Vector3 eye=player+Vector3.up*1.52f;
            float cone=CurrentSpread;
            uint state=ShotSeed^((uint)Shots*0x9E3779B9u);
            // Every pellet is its own spread ray, capped at the gun's MaxRange: past
            // it nothing lands. Hits on the same walker from one blast are summed so
            // a point-blank shotgun still pays a single damage award.
            var tally=new Dictionary<Walker,int>();
            var heads=new HashSet<Walker>();
            for(int pellet=0;pellet<shot.Pellets;pellet++)
            {
                Vector3 dir=SpreadAim(aim,cone,ref state);
                float best=Physics.Raycast(eye,dir,out var wall,gun.MaxRange,1)?wall.distance:gun.MaxRange;
                Walker target=null;
                bool critical=false;
                foreach(var e in active)
                {
                    if(e.age<.5f) continue;
                    var offset=e.PoseOrigin-eye;
                    float along=Vector3.Dot(new Vector3(offset.x,0,offset.z),new Vector3(dir.x,0,dir.z))/
                        Mathf.Max(.001f,1-dir.y*dir.y);
                    if(along<=0 || along>=best) continue;
                    Vector3 p=dir*along-offset;
                    if(p.y<.03f || p.y>1.86f || p.x*p.x+p.z*p.z>.115f) continue;
                    best=along;
                    target=e;
                    critical=p.y>1.4f;
                }
                if(target==null) continue;
                int damage=PelletDamage(gun,shot,best,critical);
                tally.TryGetValue(target,out int prior);
                tally[target]=prior+damage;
                if(critical) heads.Add(target);
            }
            foreach(var pair in tally)
                ResolveHit(pair.Key,heads.Contains(pair.Key),false,Vector3.Distance(pair.Key.position,player),pair.Value);
        }
        foreach(var enemy in active)
        {
            enemy.age+=dt;
            enemy.stagger-=dt;
            enemy.gait=Mathf.MoveTowards(enemy.gait,0,dt*6);
            if(enemy.stagger>0 || enemy.age<.65f) continue;
            if(enemy.breaching){enemy.CrossGarden(dt,Round);continue;}
            var goal=paths.Aim(enemy.position,player);
            var delta=goal-enemy.position;
            var horizontal=new Vector3(delta.x,0,delta.z);
            if(horizontal.sqrMagnitude>.0001f && enemy.swing<=0)
                enemy.heading=Vector3.RotateTowards(enemy.heading,horizontal.normalized,dt*8,1);
            if(AtBoards(enemy,dt)) continue;
            float distance=Vector3.Distance(enemy.position,player);
            if(enemy.swing>0)
            {
                float before=enemy.swing;
                enemy.swing=Mathf.Max(0,before-dt);
                if(before>.45f && enemy.swing<=.45f && distance<1.32f && Hurt<=0 &&
                   !Physics.Linecast(enemy.position+Vector3.up,player+Vector3.up,1))
                {
                    Damage(ZombieSwipe);
                    if(Health==0 && Revives>0)
                    {
                        Revives--;
                        Health=MaxHealth;
                        Hurt=3;
                        Notify(Revives>0?$"Quick Revive   /   {Revives} left":"Quick Revive   /   Last rescue used");
                    }
                    if(Health==0){State=Phase.Lost;return;}
                }
                continue;
            }
            // Only a walker with room around it commits to the swipe (the ring of
            // attackers forms with bodies apart; the packed ones keep jockeying).
            if(distance<1.17f && !Physics.Linecast(enemy.position+Vector3.up,player+Vector3.up,1) && CrowdRoom(enemy))
            {
                enemy.swing=.84f;
                continue;
            }
            if(distance>.72f)
            {
                bool atPlayer=(goal.x-player.x)*(goal.x-player.x)+(goal.z-player.z)*(goal.z-player.z)<.0001f;
                var step=CrowdStep(enemy,delta,player,dt,atPlayer);
                if(step!=enemy.position)
                {
                    float moved=Vector3.Distance(step,enemy.position);
                    enemy.travel+=moved;
                    enemy.gait=Mathf.Min(1,enemy.gait+Mathf.Min(dt*14,moved*12));
                    enemy.position=step;
                    enemy.ClearGate(StreetOpen);
                }
            }
        }
        CrowdSettle(dt,player);
        if(State!=Phase.Wave || Remaining>0) return;
        // No free resupply between rounds: ammo only comes from wall buys and MAX AMMO.
        Reload=0;
        State=Phase.Break;
        Timer=BetweenRounds;
    }
}
