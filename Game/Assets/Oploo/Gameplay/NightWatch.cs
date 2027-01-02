using System.Collections.Generic;
using UnityEngine;

// The local authority owns timing, spawns, movement and damage. Inputs and
// rendering live outside this class so the same tick can later run on a host.
public sealed partial class NightWatch
{
    public enum Phase { Wave, Break, Lost }
    public sealed partial class Walker
    {
        public int slot,hp,legDamage;
        internal Difficulty level;
        public bool crawler,weakArm;
        internal Vector3 bypass,commit;
        internal float bypassTime,probeTime,stalled,stuck,trapped,leads,steer;
        internal bool tight;
        internal int strikes;
        internal Attack attack;
        internal Segment[] pose;
        internal bool poseCrawl;
        internal Track track;
        public int entry=-1;
        public float entryTime,rise;
        public Vector3 position,heading;
        internal Vector3 impact;
        public float age,stagger,travel,gait,swing,fall;
        public bool critical,runner,breaching,sparrow;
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
        public Vector3 Skull=>PoseOrigin+(pig?Flat*.62f+Vector3.up*.55f:sparrow?Way*.55f+Vector3.up*.1f:pose!=null && poseCrawl==crawler?(pose[0].a+pose[0].b)*.5f:Vector3.up*(crawler?.48f:1.59f));
        public Vector3 Flat{get{var h=new Vector3(heading.x,0,heading.z);return h.sqrMagnitude<1e-4f?Vector3.forward:h.normalized;}}
        public Vector3 PoseOrigin=>position+Vector3.up*(gateLift-Wade);
        // Bodies on their belly, on trotters or on their back keep more of themselves above the water.
        float Wade=>sparrow?0:Wading.Depth(position)*(crawler || pig?.45f:Mathf.Lerp(1,.45f,fall/.5f));

        public void ClearGate(bool open)
        {
            // Pathfinding stays on the ground. The mesh and hit target rise together.
            // A bird already flies higher than a gate.
            if(sparrow) return;
            float span=2;
            if(!open)
            {
                if(Mathf.Abs(position.z-Sites[0].z)<.85f) span=Mathf.Abs(position.x-PorchX);
                if(Mathf.Abs(position.x-Sites[1].x)<1.17f) span=Mathf.Min(span,Mathf.Abs(position.z-Sites[1].z));
            }
            vault=1-Mathf.SmoothStep(0,1,span/1.1f);
            gateLift=.98f*vault;
        }
        public Pace PaceAt(int round)=>farmer?Pace.Jog:sparrow || runner?Pace.Sprint:PaceOf(round,slot,level)==Pace.Walk?Pace.Walk:Pace.Jog;
        // Leg phase per metre, shared by the simulation and the animated legs.
        public float StepRate(int round)=>sparrow?3.1f:pig?3.6f:PaceAt(round) switch {
            Pace.Sprint=>ZombieTuning.SprintStride,Pace.Jog=>ZombieTuning.JogStride,
            _=>ZombieTuning.WalkStride+.17f*(slot%3)};
        public float Stride(int round)=>travel*StepRate(round)+slot*2.7f;
        public float Stumble(int round)=>Mathf.Pow(Mathf.Max(0,Mathf.Sin(Stride(round)*.34f+slot)),10)*(Special?0:sparrow?.2f:runner?.44f:1f);
        // Guests receive slot and distance. They can reconstruct the pull without another network timer.
        internal float PullPhase=>travel*(6.3f+.37f*(slot%5))+slot*2.4f;
        internal bool MissingCalf(int side)=>crawler && slot%3==side;
        internal float Rhythm=>.91f+.018f*((slot*7)%11);
        public float Speed(int round)
        {
            if(crawler) return .63f*Rhythm*(1-.28f*Mathf.Cos(2*PullPhase));
            float speed=pig?herded?3.2f:5.2f:sparrow?Mathf.Min(7f,4.8f+.24f*round):PaceSpeed(PaceAt(round));
            float variation=Special || sparrow?.95f+.025f*(slot%5):Rhythm*(1+.045f*Mathf.Sin(age*2.1f+slot*1.7f));
            speed*=variation*(1-.38f*Stumble(round));
            return vault>.05f && gateLift>.05f && !sparrow?Mathf.Min(speed,runner?ClimbRush:ClimbPace):speed;
        }

        // A single, authored one-way link. Stay on the floor between the two jumps.
        public void CrossGarden(float dt,int round)
        {
            heading=Vector3.left;
            float x=position.x;
            float centre=x>29.45f?31.5f:27.36f;
            float span=centre>30?1.12f:1.04f;
            float speed=Mathf.Abs(x-centre)<span?(runner?ClimbRush:ClimbPace):Speed(round);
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
    void AgeAwards(float dt)
    {
        for(int i=awards.Count-1;i>=0;i--)
        {
            var note=awards[i];
            float left=note.Time-dt;
            if(left<=0){awards.RemoveAt(i);continue;}
            awards[i]=new AwardNote(note.Award,note.Label,left);
        }
    }

    void NoteAward(int award,string label)
    {
        if(awards.Count>=AwardCap) awards.RemoveAt(0);
        awards.Add(new AwardNote(award,label,AwardLife));
    }
    public IReadOnlyList<Walker> Fallen=>fallen;
    readonly List<Walker> fallen=new();
    public int Points {get;private set;}
    public int Capacity => MagSize(Current,Packed,Fitted);
    public float Reload {get;private set;}
    public float MeleeTime {get;private set;}
    public float Hit {get;private set;}
    public int Shots {get;private set;}
    public const float Delay=.16f;
    // BO2 numbers. Health climbs by a flat 100 to Round 9, then by 13% a round through 30.
    // Base damage never scales with the round, so guns drop off on their own.
    public const int ActiveCap=24,PlayerHealth=100,MeleeDamage=150,ZombieSwipe=50;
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
            if(Fitted==Mod.Grip) deg*=.78f;
            return deg*StanceSpread*(1+bloom)*Mathf.Lerp(Deadshot?.65f:1f,gun.AdsSpread*(Fitted is Mod.Reflex or Mod.Scope?.55f:1f),aimHold);
        }
    }
    // Fuzz harness probe (`-oplooFuzz`): read-only view of the walker flow field.
    internal bool FuzzPathConnected(Vector3 p)=>paths.Connected(p);
    public bool DoubleTap=>Has(2);
    public bool Deadshot=>Has(3);
    // Keep the original progression through 30. Each later wave closes 22% of the remaining
    // gap to a full upgraded AN-94 magazine of close body hits with Double Tap.
    const int LateHealth=18000;
    public static int ZombieHealth(int round)
    {
        if(round<10) return 150+100*(round-1);
        if(round<=30) return Mathf.RoundToInt(950*Mathf.Pow(1.13f,round-9));
        return LateHealth-Mathf.RoundToInt((LateHealth-12370)*Mathf.Pow(.78f,round-30));
    }
    // Solo totals observed in play to Round 9, then the community fit for round 10+.
    // A larger squad only multiplies how many zombies a round sends, never their health.
    public int Players=1;
    // BO2 (_zm.gsc): 24 alive at once, 24 + squad bonus as the round total, cut by an
    // early-round factor until round 6, then the 10%+ boost from round 10.
    public const int AiPerPlayer=6;
    public const float BetweenRounds=10,RoundStartDelay=2;
    public static int SquadTotal(int round,int players)
    {
        players=Mathf.Clamp(players,1,8);
        float multiplier=Mathf.Max(1,round/5f);
        if(round>=10) multiplier*=round*.15f;
        // Beyond four players the 24-walker cap limits simultaneous pressure.
        // Taper later waves instead of extending the queue by a full horde per guest.
        float extra=players-1-Mathf.Max(0,players-4)*.5f*Mathf.Clamp01((round-5)/10f);
        int max=ActiveCap+(players==1?Mathf.FloorToInt(.5f*AiPerPlayer*multiplier)
            :Mathf.FloorToInt(extra*AiPerPlayer*multiplier));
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
    public int Remaining => pending+partyLeft+active.Count;
    public bool Finished => State==Phase.Lost;
    // Reads only for the records screen: counted alongside kills, never consulted by the simulation.
    public int Headshots {get;private set;}
    public IReadOnlyDictionary<Gear,int> RunWeaponKills=>runWeaponKills;
    readonly Dictionary<Gear,int> runWeaponKills=new();
    internal readonly int[] weaponHeads=new int[Catalogue.Length];
    void RecordKill(Gear weapon,bool headshot)
    {
        runWeaponKills.TryGetValue(weapon,out int prior);
        runWeaponKills[weapon]=prior+1;
        if(headshot)
        {
            Headshots++;
            weaponHeads[System.Array.IndexOf(Catalogue,weapon)]++;
        }
    }
    public IReadOnlyList<Walker> Enemies=>active;
    readonly List<Walker> active=new();
    readonly HousePaths paths;
    int pending,serial;
    float spawnTime;
    public static readonly Vector3[] Entries={
        new(5,.08f,-18.8f), new(39.6f,.08f,-31),
        new(41,.08f,-17), new(12,.08f,-16.2f)
    };

    static readonly Vector3[] StreetEntries={new(3,.08f,-33),new(32,.08f,-35),new(-2,.08f,-16),new(5,.08f,-26)};
    static readonly Vector3[] MillEntries={new(1,.08f,-43),new(-28,.08f,-56),new(-40,.08f,-65),
        new(-49.8f,.08f,-59),new(-43,.08f,-52),new(-14,.08f,-64),new(-36.5f,.08f,-55.5f),new(-36,.08f,-65.5f)};

    // The church blocks the way between its lawn and the graveyard, so each side has its own
    // entries. One shared list left walkers up to 100 m from the player.
    static readonly Vector3[] LawnEntries={new(14,.08f,29),new(4.5f,.08f,34),new(3,.08f,45),
        new(12.5f,.08f,56),new(17,.08f,58.5f),new(25,.08f,59),new(45,.08f,58.5f)};
    static readonly Vector3[] GraveEntries={new(49,.08f,29),new(57,.08f,33),new(62.5f,.08f,33),
        new(71.5f,.08f,37),new(72,.08f,46),new(59,.08f,51),new(70,.08f,50),new(58,.08f,61)};
    static readonly Vector3[] MeadowEntries={new(-12,.08f,-78),new(-4,.08f,-91),new(-13,.08f,-121),new(-14,.08f,-134),
        new(-6,.08f,-146),new(9,.08f,-146),new(13,.08f,-112),new(26,.08f,-125.5f),
        new(-9,.08f,-96),new(-1,.08f,-104),new(-13.5f,.08f,-111.5f)};
    static readonly Vector3[] SchoolEntries=SchoolSpawns();
    static Vector3[] SchoolSpawns()
    {
        var list=new System.Collections.Generic.List<Vector3>();
        for(int i=14;i<156;i+=14)
            list.Add(WatchView.SchoolRoute.Along(i,i%3==0?0:i%4==0?2:-2)+Vector3.up*.08f);
        for(int i=171;i<251;i+=14) list.Add(new Vector3(-i,.08f,-203)+WatchView.SchoolRoute.Offset);
        for(int i=216;i<290;i+=14) list.Add(new Vector3(-250,.08f,-i)+WatchView.SchoolRoute.Offset);
        return list.ToArray();
    }
    // The bus lane, both pavements and the passages through the shops all
    // belong to one connected district. Keep the two pools distinct so the
    // original street points remain available for transfers and as a fallback.
    static readonly Vector3[] SchoolFlanks=FlankPoints();
    static Vector3[] FlankPoints()
    {
        var list=new System.Collections.Generic.List<Vector3>();
        var lift=Vector3.up*.08f;
        void Add(float along,float side)=>list.Add(WatchView.SchoolRoute.Along(along,side)+lift);
        // Mill approach, monument garden, shop driveways and the two open businesses.
        foreach(var (along,side) in new (float,float)[]{
            (12,6),(20,-7),(23,-13),(30,6),(38,-9),(43,7),(54,-6),(56,8),
            (61,-6),(65,8),(69,14),(69,22),(75,-7),(80,7),(88,-7),(94,7),
            (101,20),(101,25),(105,-8),(109,9),(118,-6),(124,7),(130,-7),
            (136,10),(143,-7),(150,6)})
            Add(along,side);
        // Alternate sides of Deken Schmerlingstraat and Blauwstraat.
        for(int i=173;i<249;i+=12)
            list.Add(new Vector3(-i,.08f,i%24<12?-197:-210)+WatchView.SchoolRoute.Offset);
        for(int i=216;i<286;i+=12)
            list.Add(new Vector3(i%24<12?-243:-256,.08f,-i)+WatchView.SchoolRoute.Offset);
        return list.ToArray();
    }

    int DistrictEntry(Vector3[] pool,Vector3 player,Vector3 aim,int turn)
    {
        int best=-1;
        float score=float.MaxValue;
        // Vary the approach even if the player holds one spot for a whole wave.
        float reach=14+(turn*7)%11;
        for(int i=0;i<pool.Length;i++)
        {
            int k=(turn+i)%pool.Length;
            var p=pool[k];
            float distance=Vector3.Distance(p,player);
            if(distance<9 || distance>35 || InViewClose(p,player+Vector3.up*EyeHeight,aim)) continue;
            float cost=Mathf.Abs(distance-reach);
            if(cost>=score || !paths.Connected(p) || !HousePaths.WalkerClear(p,.31f)) continue;
            if(squad!=null && !Lonely(p,9)) continue;
            foreach(var w in active)
            {
                float gap=(w.position-p).sqrMagnitude;
                if(gap<2.25f){cost=float.MaxValue;break;}
                if(gap<36) cost+=8;
            }
            if(cost>=score) continue;
            best=k;
            score=cost;
        }
        return best;
    }

    const float MeadowReach=38;
    static bool GraveSide(Vector3 p)=>p.x>54 || p.x>40 && p.z<36;
    static readonly Vector3[] LinkEntries={
        new(-18,.08f,-77),new(-34,.08f,-78),new(-45,.08f,-83),
        new(-57,.08f,-92),new(-71,.08f,-103)
    };
    Vector3[] EntriesFor(Vector3 player)=>
        VillageBoundary.OnRoad(player)?LinkEntries:
        HousePaths.AtSchool(player)?SchoolEntries:
        ChurchOpen && player.z> -12.6f?player.z<=26?RoadEntries:GraveSide(player)?GraveEntries:LawnEntries:
        giant.Open && HousePaths.South(player)?MeadowEntries:
        MillOpen && player.z< -37.4f?MillEntries:
        StreetOpen && (player.x<8.6f || player.z< -28)?StreetEntries:Entries;
    static readonly Vector3[] RoadEntries={new(1,.08f,-9),new(3,.08f,7),new(4,.08f,20),new(5,.08f,28)};
    // A late join initializes personal equipment without closing routes for the live squad.
    readonly bool ownsWorld;
    public NightWatch(HousePaths paths):this(paths,true){}
    NightWatch(HousePaths paths,bool ownsWorld)
    {
        this.ownsWorld=ownsWorld;
        this.paths=paths;
        Reset();
    }
    // BO2 opens every run with 500 points. A custom match that opens on a later round adds
    // shopping money and a pre-round buying window (no walkers) instead of dropping the
    // player straight in.
    public const int OpeningPoints=500;
    public static int StartingPoints(int round)=>OpeningPoints+500*Mathf.Max(0,round-1);
    // Nobody needs more than a minute, however late the match starts.
    public static float StartingBuyTime(int round)=>round<=1?0:Mathf.Min(60,Mathf.Ceil((BetweenRounds+2f*(round-1))/5f)*5f);
    public void Reset(int firstRound=1,bool preRound=false)
    {
        squad=null;Down=Out=false;Bleed=0;Downs=0;
        if(ownsWorld)
        {
            paths.Limit(null);
            paths.SetMill(false);
            paths.SetNorth(false,false);
            paths.SetSouth(false);
            paths.Park(null);
            ResetBus();
            quests.Clear();
            questsDealt=false;
        }
        ResetVersus();
        ResetGunplay();
        ResetTiming();
        pursuitVelocity=Vector3.zero;
        GrabTime=0;
        ResetDefences();
        attachmentSeed=System.Guid.NewGuid().GetHashCode();
        ResetGear();
        ResetRewards();
        ResetSites();
        ResetSparrows(firstRound);
        ResetFarmer(firstRound);
        ResetGiant();
        active.Clear();
        fallen.Clear();
        Reserve=Gear.ReserveCount(Current,Packed,Capacity);
        awards.Clear();
        Round=firstRound;
        serial=Cleared=0;
        if(preRound && firstRound>1)
        {
            // Break before the opening wave: the next tick past Timer opens firstRound.
            Round=firstRound-1;
            State=Phase.Break;
            Timer=StartingBuyTime(firstRound);
            pending=0;
            spawned=0;
        }
        else StartWave();
        Ammo=Capacity;
        Shots=0;
        Points=preRound?StartingPoints(firstRound):0;
        if(UnlimitedMoney) Points=UnlimitedPoints;
        MeleeTime=Hit=Reload=Cooldown=Hurt=0;
        aimHold=motionGrace=0;
        moving=false;
        hasLastPlayer=false;
        lastPlayer=Vector3.zero;
        Health=PlayerHealth;
        Headshots=0;
        runWeaponKills.Clear();
        System.Array.Clear(weaponHeads,0,weaponHeads.Length);
        stats=new();
        CareerReset();
    }

    internal static bool VerifyScaling()
    {
        bool health=ZombieHealth(1)==150 && ZombieHealth(9)==950 && ZombieHealth(10)==1074 &&
            ZombieHealth(20)==3644 && ZombieHealth(30)==12370;
        for(int wave=31;wave<=120;wave++)
            health &= ZombieHealth(wave)>=ZombieHealth(wave-1) && ZombieHealth(wave)<=LateHealth;
        var report=new System.Text.StringBuilder();
        foreach(var gun in Catalogue)
        {
            var shot=gun.Upgraded;
            if(gun.Wonder || gun.LadderOnly || shot.Explosive) continue;
            int head=Mathf.RoundToInt(shot.Close*shot.Head*2)*shot.Pellets;
            int hits=Mathf.CeilToInt(LateHealth/(float)head);
            report.Append($"{gun.Key}={hits}/{gun.PackedSize} ");
            health &= hits<=gun.PackedSize;
        }
        Debug.Log($"Late rounds HP40/50/100={ZombieHealth(40)}/{ZombieHealth(50)}/{ZombieHealth(100)} packed close headshots with Double Tap per magazine {report}passed={health}");
        bool totals=SquadTotal(1,1)==6 && SquadTotal(1,2)==7 && SquadTotal(1,3)==9 && SquadTotal(1,4)==10 &&
            SquadTotal(5,1)==24 && SquadTotal(9,1)==29 && SquadTotal(9,4)==56 &&
            SquadTotal(10,1)==33 && SquadTotal(20,1)==60 && SquadTotal(20,4)==240 && SquadTotal(1,8)==16 && SquadTotal(20,8)==384;
        for(int size=2;size<=8;size++)
        for(int wave=1;wave<=40;wave++)
        {
            totals &= SquadTotal(wave,size)>=SquadTotal(wave,size-1);
            totals &= SpawnSpacing(wave,size)<SpawnSpacing(wave,size-1);
            if(wave>1) totals &= SquadTotal(wave,size)>=SquadTotal(wave-1,size);
        }
        Debug.Log($"BO2 scale health={health} totals={totals} HP1/9/10/20={ZombieHealth(1)}/{ZombieHealth(9)}/{ZombieHealth(10)}/{ZombieHealth(20)} round20 squad={SquadTotal(20,1)}/{SquadTotal(20,4)} cap={ActiveCap}");
        return health && totals && VerifyCrowdFrame();
    }

    internal static bool VerifyCustomStart()
    {
        var watch=new NightWatch(new HousePaths());
        var spot=new Vector3(1,.08f,-18.5f);
        watch.Reset(15,true);
        bool ok=watch.Round==14 && watch.State==Phase.Break && watch.Points==StartingPoints(15) &&
            watch.Timer==StartingBuyTime(15) && watch.Enemies.Count==0 && watch.Remaining==0;
        float buy=watch.Timer;
        for(int i=0;i<60;i++) watch.Tick(1f/60,spot,Vector3.forward,false);
        ok &= watch.Round==14 && watch.State==Phase.Break && watch.Points==StartingPoints(15) && Mathf.Abs(watch.Timer-(buy-1))<.05f;
        for(int i=0;i<2600;i++) watch.Tick(1f/60,spot,Vector3.forward,false);
        ok &= watch.Round==15 && watch.State==Phase.Wave && watch.Points==StartingPoints(15) && watch.Enemies.Count<=ActiveCap;
        var plain=new NightWatch(new HousePaths());
        plain.Reset(15);
        ok &= plain.Round==15 && plain.State==Phase.Wave && plain.Points==0 && plain.Timer==0;
        Debug.Log($"Custom start round15 points={StartingPoints(15)} buy={StartingBuyTime(15)} round={watch.Round} state={watch.State} passed={ok}");
        return ok;
    }

    static float SpawnSpacing(int round,int players)=>
        Mathf.Max(.08f,2*Mathf.Pow(.95f,round-1))/(1+.22f*(players-1));

    // A walker appearing in plain sight a few metres ahead reads as a pop-in, so
    // close spawn points inside the player's view cone are passed over. Only the
    // near band is checked: a spawn 20 m away down the street is not a pop-in, and
    // leaving far entries alone keeps a full courtyard from starving the wave.
    public const float SpawnClearDistance=12f,SpawnClearDot=.42f;
    bool InViewClose(Vector3 spawn,Vector3 eye,Vector3 aim)
    {
        Vector3 d=spawn-eye;
        if(d.x*d.x+d.z*d.z>SpawnClearDistance*SpawnClearDistance) return false;
        Vector3 facing=new(aim.x,0,aim.z);
        if(facing.sqrMagnitude<.0004f) return false;
        return Vector3.Dot(new Vector3(d.x,0,d.z).normalized,facing.normalized)>SpawnClearDot;
    }
    // Scripted check for the close-view rule: the geometry helper itself, that a
    // player staring at the only open near entry still gets a walker (the pass-1
    // fallback), and that a far entry straight ahead is not treated as a pop-in.
    internal static bool VerifySpawnView()
    {
        int SpawnedAt(Vector3 spot,Vector3 aim)
        {
            var watch=new NightWatch(new HousePaths());
            watch.Reset();
            watch.Tick(1f/60,spot,aim,false);
            if(watch.Enemies.Count==0) return -1;
            var p=watch.Enemies[0].position;
            int best=-1;float bestD=float.MaxValue;
            for(int i=0;i<Entries.Length;i++)
            {
                float d=(Entries[i]-p).sqrMagnitude;
                if(d<bestD){bestD=d;best=i;}
            }
            return bestD<.25f?best:-1;
        }
        var probe=new NightWatch(new HousePaths());
        var near=new Vector3(10,.08f,-22f);
        var eye=near+Vector3.up*probe.EyeHeight;
        var far=new Vector3(25,.08f,-24f);
        var toNear=(Entries[0]-new Vector3(near.x,eye.y,near.z));
        var toFar=(Entries[0]-new Vector3(far.x,eye.y,far.z));
        bool geometry=probe.InViewClose(Entries[0],eye,toNear) && !probe.InViewClose(Entries[0],eye,-toNear) &&
            !probe.InViewClose(Entries[0],eye+Vector3.right*15,toFar);
        int facing=SpawnedAt(near,toNear);
        int turned=SpawnedAt(near,-toNear);
        int distant=SpawnedAt(far,toFar);
        bool notStarved=facing>=0;
        bool nearClear=turned==0 && facing!=0;
        bool farKept=distant==0;
        Debug.Log($"Spawn view clear geometry={geometry} notStarved={notStarved} nearClear={nearClear} farKept={farKept} facing={facing} turned={turned} distant={distant} band={SpawnClearDistance} dot={SpawnClearDot}");
        return geometry && notStarved && nearClear && farKept;
    }

    // The place of a player on their feet, a different one for every turn.
    Vector3 Teammate(int turn,Vector3 alone)
    {
        if(squad!=null)
            for(int j=0;j<squad.Count;j++)
            {
                var mate=squad[(turn+j)%squad.Count];
                if(!mate.survivor.Down) return mate.position;
            }
        return alone;
    }

    int spawned;
    void StartWave()
    {
        State=Phase.Wave;
        Timer=0;
        roundDrops=0;
        spawned=0;
        SparrowRound=Round==NextSparrowRound;
        if(SparrowRound)
        {
            // T6: dog_round_start announces, waits 6 s, then the pack comes in.
            // A pack every round grows with the round number instead of the number of packs.
            SparrowCount=Rules.Sparrows==SparrowRule.Every?Round:SparrowCount+1;
            sparrowTotal=pending=SparrowTotal(SparrowCount,Players);
            sparrowDropped=false;
            sparrowLastDown=Vector3.zero;
            spawnTime=SparrowOpenDelay;
            return;
        }
        // BO2 waits two seconds before the first arrival; the opening round still starts at once.
        spawnTime=Round>1?RoundStartDelay:0;
        waveSize=pending=SquadTotal(Round,Players);
    }

    // The one damage rule: flat base damage per shot, a drop-off between two ranges,
    // class headshot multipliers, pellets, and Double Tap II on bullets but never on
    // explosives. Nothing here reads the round number.
    public int Blast(Shot shot,float distance,bool critical)
    {
        float t=Mathf.Clamp01((distance-DropStart)/(DropEnd-DropStart));
        float hit=Mathf.Lerp(shot.Close,shot.Far,t);
        if(critical) hit*=shot.Head;
        if(DoubleTap && !shot.Explosive) hit*=2;
        return Mathf.Max(1,Mathf.RoundToInt(hit))*shot.Pellets;
    }
    internal System.Action<NightWatch,RaycastHit> SceneryHit;
    public Shot FireShot()=>Current.Fire(Packed);
    // One pellet's damage: the Blast rule without the pellet tally, with the gun's
    // own falloff window (same 8/28 shape for rifles/pistols, tighter for shotguns
    // and stretched out for the sniper). Rounds to at least one point.
    public int PelletDamage(Gear gun,Shot shot,float distance,bool critical)
    {
        float t=Mathf.Clamp01((distance/RangeScale-gun.FalloffStart)/Mathf.Max(.01f,gun.FalloffEnd-gun.FalloffStart));
        float hit=Mathf.Lerp(shot.Close,shot.Far,t);
        if(critical) hit*=shot.Head;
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
    public float FireDelay=>Current.Cadence(Packed)*TapRate;
    void ResolveHit(Walker target,bool critical,bool melee,float distance,int damage)
    {
        if(target.rival!=null){Wound(target.rival,damage,critical,melee?KnifeKill:GunIndex);if(melee) FleshHit?.Invoke(BlastCentre(target)+Vector3.up*.3f,false,target.hp<=0,true);return;}
        Hit=.12f;
        NoteDamage(damage,target.hp);
        target.hp-=Instant>0?target.hp:damage;
        target.Flinch(.19f);
        target.critical=critical;
        target.MarkHit(target.PoseOrigin+new Vector3(target.heading.x,0,target.heading.z).normalized*.2f+Vector3.up*(target.sparrow?0:target.pig?.5f:critical?1.55f:1.15f),critical,target.hp<=0);
        if(melee) FleshHit?.Invoke(target.LastHitPoint,false,target.hp<=0,true);
        int award=10;
        string label="HIT";
        if(target.hp<=0)
        {
            active.Remove(target);
            Cleared++;
            // T6: a sparrow round rolls no random drops; the last sparrow down leaves the Max Ammo.
            if(target.sparrow){birdKills++;SparrowDown(target);} else if(!target.Special) Drop(target.position);
            award=melee?130:critical?100:60;
            label=melee?"MELEE":critical?"HEADSHOT":"KILL";
            if(!melee) RecordKill(Current,critical);
            stats.Kill();
            if(melee) stats.knives++;
            else if(Current.Class!=WeaponClass.Energy) stats.farthest=Mathf.Max(stats.farthest,distance);
            fallen.Add(target);
        }

        if(target.nestOwner!=null) return;
        if(Double>0) award*=2;
        Earn(award,label);
    }

    internal bool VerifyTally(Vector3 player)
    {
        player.y=.08f;
        // Headshot kill with the starter pistol: three rounds on a Round 1 walker.
        Reset();
        spawnTime=2;
        active.Add(new Walker{position=player+Vector3.forward,hp=ZombieHealth(1),age=1});
        for(int i=0;i<3;i++) Tick(.22f,player,Vector3.forward,true);
        bool ok=Headshots==1 && Cleared==1 && runWeaponKills.TryGetValue(Current,out int heads) && heads==1;
        // Body shots are not headshots.
        Reset();
        spawnTime=2;
        active.Add(new Walker{position=player+Vector3.forward,hp=ZombieHealth(1),age=1});
        for(int i=0;i<8;i++) Tick(.22f,player,new Vector3(0,-.45f,1).normalized,true);
        ok &= Headshots==0 && Cleared==1 && runWeaponKills.TryGetValue(Current,out int body) && body==1;
        // Melee counts as a kill but not toward a weapon.
        Reset();
        spawnTime=2;
        active.Add(new Walker{position=player+Vector3.forward,hp=ZombieHealth(1),age=1});
        Tick(.22f,player,Vector3.forward,true,false,true);
        ok &= Headshots==0 && Cleared==1 && runWeaponKills.Count==0 && KillLabel=="MELEE";
        // Measure the reach at torso height and the next legal press at 60 Hz.
        Reset();
        spawnTime=2;
        lastPlayer=player;
        var near=new Walker{position=player+Vector3.forward*1.59f,hp=300,age=1};
        var far=new Walker{position=player+Vector3.forward*1.61f,hp=300,age=1};
        active.Add(far);
        Knife(Vector3.forward);
        bool reach=far.hp==300;
        MeleeTime=0;
        active.Add(near);
        Knife(Vector3.forward);
        reach &= near.hp==150;
        active.Clear();
        int ticks=0;
        while(MeleeTime>0 && ticks<60){Tick(1f/60,player,Vector3.forward,false);ticks++;}
        ok &= reach && ticks==33;
        far.position=player+Vector3.forward*2.21f;
        active.Add(far);
        Knife(Vector3.forward,true);
        bool lunged=far.hp==300;
        MeleeTime=0;
        far.position=player+Vector3.forward*2.19f;
        Knife(Vector3.forward,true);
        lunged &= far.hp==150 && MeleeTime==LungeTime;
        active.Clear();
        int longTicks=0;
        Vector3 step=Vector3.zero;
        while(MeleeTime>0 && longTicks<60)
        {
            step+=KnifeStep(1f/60);
            Tick(1f/60,player,Vector3.forward,false);
            longTicks++;
        }
        ok &= lunged && longTicks==48 && Mathf.Abs(step.z-.6f)<.001f;
        Debug.Log($"Knife range={reach} cooldown ticks={ticks} lunge={lunged} ticks={longTicks} step={step.z:F2}");
        // A knife cancels a reload without transferring rounds.
        Reset();
        spawnTime=2;
        Ammo-=2;
        Sprinting=true;
        CarryWeapon(.13f);
        Tick(.01f,player,Vector3.forward,false,true,false);
        ok &= !Sprinting && Reload>0 && MeleeTime==0;
        float reloading=Reload;
        Tick(.1f,player,Vector3.forward,false);
        ok &= Mathf.Abs(Reload-reloading+.1f)<.001f;
        Tick(.01f,player,Vector3.forward,false,false,true);
        ok &= Reload==0 && Ammo==Capacity-2 && MeleeTime>0;
        Ammo--;
        ReloadTick(.01f,true,false);
        ok &= Reload==0 && MeleeTime>0;
        // Sprinting holds the gun down, never the knife or the grenade hand.
        Reset();
        spawnTime=2;
        CarryWeapon(.13f);
        Tick(.01f,player,Vector3.forward,true,false,true);
        ok &= Shots==0 && MeleeTime>0;
        Reset();
        CarryWeapon(.13f);
        EquipmentInput(true,true,false,player,Vector3.forward);
        ok &= Cooking && Frags==1;
        Reset();
        LowerWeapon(.13f);
        Knife(Vector3.forward);
        ok &= MeleeTime==0;
        // Emptying the magazine on the last walker of a round still reloads.
        Reset();
        pending=0;
        Ammo=1;
        active.Add(new Walker{position=player+Vector3.forward,hp=1,age=1});
        Tick(.01f,player,Vector3.forward,true);
        ok &= State==Phase.Break && Ammo==0 && Reload>0;
        ReloadTick(Reload,false,false);
        ok &= Ammo==Capacity;
        Reset();
        Debug.Log($"Headshot and weapon tally={ok}");
        return ok;
    }

    internal void PreviewHealth(int health)=>Health=health;

    // The right-HUD feed keeps every hit/kill note still inside its lifetime, so a
    // shotgun spread or a burst of kills stacks rows instead of overwriting one.
    internal void PreviewAwards()
    {
        foreach(int value in new[]{10,10,10,60,100,10,400})
        {
            AgeAwards(.045f);
            Earn(value,"PREVIEW");
        }
    }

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
            Awards[0].Label=="HIT" && Awards[1].Label=="HIT" &&
            Mathf.Abs(Awards[0].Time-AwardLife)<.0001f && Mathf.Abs(Awards[1].Time-AwardLife)<.0001f &&
            Award==10 && Mathf.Abs(AwardTime-AwardLife)<.0001f && KillLabel=="HIT";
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
            Awards[0].Label=="KILL" && Awards[1].Label=="HEADSHOT" &&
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
        ok &= Awards.Count==1 && Mathf.Abs(Awards[0].Time-.3f)<.001f && Award==10 && Awards[0].Label=="HIT";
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
        bool capped=Awards.Count==AwardCap && Award==10 && KillLabel=="HIT";
        foreach(var note in Awards) capped &= note.Award==10 && note.Label=="HIT";
        ok &= capped;
        Reset();
        Debug.Log($"Award feed passed={ok} hits={c1} doubled={c2} aged={c3a} staggered={c3b} expired={c3c} capped={capped} count={Awards.Count}");
        return ok;
    }

    internal bool VerifyBonuses(Vector3 player)
    {
        player.y=.08f;
        // Round 1 walkers carry 150 health, so the OP-12 needs eight body shots, three
        // headshots, and the knife is worth exactly one walker. Each hit before the kill adds 10.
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
        bool ok=Check(false,false,false,130,8) && Check(false,true,false,120,3) && Check(true,false,false,130,1)
            && Check(false,false,true,260,8) && Check(true,false,true,260,1) && Check(false,true,true,240,3)
            && Check(true,false,false,0,1,3);
        Reset();
        Debug.Log($"Melee, headshot and bonus payouts={ok}");
        return ok;
    }

    public void Tick(float dt,Vector3 player,Vector3 aim,bool fire,bool reload=false,bool melee=false,bool aimed=false,bool held=false,bool lunge=false)
    {
        if(Finished) return;
        if(Drinking) fire=reload=melee=aimed=held=lunge=false;
        StepBus(dt,ref player);
        if(dt>0f && hasLastPlayer)
        {
            // Do not widen the cone from vertical motion or flicker on catch-up ticks.
            Vector3 delta=player-lastPlayer;
            delta.y=0;
            pursuitVelocity=Vector3.Lerp(pursuitVelocity,Vector3.ClampMagnitude(delta/dt,8),1-Mathf.Exp(-dt*6));
            motionGrace=delta.sqrMagnitude>dt*dt?.065f:Mathf.Max(0,motionGrace-dt);
            moving=motionGrace>0;
        }
        lastPlayer=player;
        hasLastPlayer=true;
        aimHold=Mathf.MoveTowards(aimHold,aimed && Reload<=0 && MeleeTime<=0 && !HandsEmpty?1f:0f,dt>0f?dt/AimTime:1f);
        TickKnife(dt);
        CheckHouseDrop(player);
        TrackVillage(player);
        TickSites(dt);
        TickRewards(dt,player);
        if(UnlimitedMoney && Points<UnlimitedPoints) Points=UnlimitedPoints;
        if(!Down) TickRecovery(dt,player);
        TickHazards(dt,player);
        TickQuests(dt);
        // Walking up to the pump before mill power is on explains why it is dead.
        if(Drained || Powered) pumpNoticed=false;
        else if(!pumpNoticed && Vector3.Distance(player,Pump)<2.35f)
        {
            pumpNoticed=true;
            Notify("Pump needs mill power");
        }
        else if(pumpNoticed && Vector3.Distance(player,Pump)>3.2f) pumpNoticed=false;
        if(Finished) return;
        player=Stand(player,out Perch);
        Hurt=Mathf.Max(0,Hurt-dt);
        GrabTime=Mathf.Max(0,GrabTime-dt);
        Timers(dt);
        TickEquipment(dt);
        if(Finished || RespawnPending) return;
        Hit=Mathf.Max(0,Hit-dt);
        AgeAwards(dt);
        for(int i=fallen.Count-1;i>=0;i--)
        {
            fallen[i].fall+=dt;
            if(fallen[i].plunge>0) Plunge(fallen[i],dt);
            Sail(fallen[i],dt);
            if(fallen[i].fall>=BodyLife(fallen[i])) fallen.RemoveAt(i);
        }
        FeedMagazine();
        if(!Out) ReloadTick(dt,reload,fire);
        TickGiant(dt);
        if(Finished || RespawnPending) return;
        if(State==Phase.Break && (Timer-=dt)<=0)
        {
            Round++;
            ReturnSquad();
            Frags=MaxFrags;
            StartWave();
        }
        Vector3 lead=Down?LivingPosition(player):player;
        // Switch the route off the bus as soon as any living passenger gets out.
        if(squad!=null && bus.Now.Holds(lead))
            foreach(var m in squad)
                if(!m.survivor.Down && !bus.Now.Holds(m.position))
                {
                    lead=Stand(m.position,out m.survivor.Perch);
                    break;
                }
        paths.SetRuin(StreetOpen);
        var pursuit=LureActive?DecoyPosition:bus.Now.Holds(lead)?BusTarget:lead;
        Vector3? otherDistrict=null;
        if(squad!=null)
            foreach(var mate in squad)
                if(!mate.survivor.Down && !mate.survivor.Out && HousePaths.AtSchool(mate.position)!=HousePaths.AtSchool(pursuit))
                {
                    otherDistrict=bus.Now.Holds(mate.position)?BusTarget:Stand(mate.position,out _);
                    break;
                }
        paths.Track(pursuit,otherDistrict);
        if(!otherDistrict.HasValue && !LureActive) TransferStragglers(lead,dt);
        var localFeet=player;
        player=lead;
        spawnTime-=dt;
        Ambush(dt);
        Regroup(dt,lead);
        // 24 walkers at once; the rest of the round waits in reserve and feeds in as
        // the herd thins, so a lone survivor lets the player breathe.
        // T6: two alive a player; the next birds wait until enough of them have fallen.
        bool full=SparrowRound && active.Count+FlockSize>Mathf.CeilToInt(Players*SparrowCapPerPlayer);
        if(State==Phase.Wave && pending>0 && spawnTime<=0 && full) spawnTime=.4f;
        if(State==Phase.Wave && pending>0 && spawnTime<=0 && active.Count-NestBirds<HordeCap-partyLeft && !full)
        {
            // Rotate through living teammates and avoid favouring the host's district.
            // Do not retry the same blocked district indefinitely.
            int retry=Mathf.FloorToInt(-spawnTime*2);
            player=Teammate(spawned+retry,player);
            int entrances=Mathf.Min(4,(Round<3?2:Round<4?3:4)+(Players-1)/3);
            var entries=EntriesFor(player);
            // A parked shuttle can cover a district's only connected entries.
            if(retry>=4 && entries!=SchoolEntries) entries=(retry%5) switch
            {
                0 when ChurchOpen=>RoadEntries,
                1 when ChurchOpen=>LawnEntries,
                2 when MillOpen=>MillEntries,
                3 when StreetOpen=>StreetEntries,
                _=>entries
            };
            if(entries!=Entries || retry>=2) entrances=entries.Length;
            int index=serial%entrances;
            bool district=entries==SchoolEntries;
            if(district && !SparrowRound)
            {
                // Rotate by squad cycle so one player doesn't always get the street.
                int turn=spawned/Mathf.Max(1,Players);
                var preferred=turn%2==0?SchoolEntries:SchoolFlanks;
                int pick=DistrictEntry(preferred,player,aim,turn);
                if(pick<0)
                {
                    preferred=preferred==SchoolEntries?SchoolFlanks:SchoolEntries;
                    pick=DistrictEntry(preferred,player,aim,turn);
                }
                if(pick>=0)
                {
                    entries=preferred;
                    index=pick;
                    entrances=entries.Length;
                }
            }
            Vector3 eye=player+Vector3.up*EyeHeight;
            // Birds need no way in: they come out of the sky.
            bool placed=SparrowRound;
            if(placed) LaunchFlock(player);
            // Pass 0 skips close entries in the player's view; pass 1 drops that rule
            // so a player staring at the only open entry still gets walkers.
            for(int pass=0;pass<2 && !placed;pass++)
            for(int i=0;i<entrances;i++)
            {
                var spawn=entries[(index+i)%entrances];
                if(entries==RoadEntries && Mathf.Abs(spawn.z-player.z)>44) continue;
                // The meadow is long. From its far end a walker would trail behind for most of the round.
                if((district || entries==LinkEntries) && (spawn-player).sqrMagnitude>55*55) continue;
                if(entries==MeadowEntries && (spawn-player).sqrMagnitude>MeadowReach*MeadowReach) continue;
                if((spawn-player).sqrMagnitude<(entries==Entries?25:81) || Physics.CheckCapsule(spawn+Vector3.up*.39f,spawn+Vector3.up*1.39f,.31f,1) || !paths.Connected(spawn)) continue;
                if(pass==0 && InViewClose(spawn,eye,aim)) continue;
                int ordinal=spawned;
                bool breach=retry<2 && entries==Entries && Round>=2 && ordinal%4==2 && player.x<26 &&
                    !active.Exists(w=>w.breaching);
                if(breach) spawn=new Vector3(35.6f,.08f,-21);
                var arrival=new Walker{position=spawn,runner=PaceOf(Round,serial,Level)==Pace.Sprint,breaching=breach,level=Level,
                    hp=Toughness(ZombieHealth(Round)),slot=serial++,heading=Vector3.ProjectOnPlane(player-spawn,Vector3.up).normalized};
                if(!breach && retry<2)
                {
                    RouteArrival(arrival,player,ordinal);
                    if(arrival.position==spawn) FromBelow(arrival);
                }
                if(squad!=null)
                {
                    bool exposed=false;
                    float radius=spawnTime< -2?1.8f:4;
                    if(arrival.rise>0 && arrival.position.y>5) radius=1.8f;
                    foreach(var mate in squad)
                        if(!mate.survivor.Down && (mate.position-arrival.position).sqrMagnitude<radius*radius) exposed=true;
                    if(exposed){serial--;continue;}
                }
                spawned++;
                active.Add(arrival);
                pending--;
                // BO2 pacing: one spawn every two seconds on Round 1, tightening by 5%
                // a round until it reaches the floor.
                spawnTime=SpawnSpacing(Round,Players)*SpawnPace;
                placed=true;
                break;
            }
        }
        TickFarmer(dt,player,aim);
        TickNest(dt);
        player=localFeet;
        diveGap=Mathf.Max(0,diveGap-dt);
        if(melee) Knife(aim,lunge);
        if(!Out) Trigger(lastPlayer+Vector3.up*EyeHeight,aim,fire,held);
        if(Finished || RespawnPending) return;
        PrepareTargets();
        var ownerPosition=player;
        bool herder=partyOut && active.Exists(w=>w.farmer);
        foreach(var enemy in active)
        {
            player=ownerPosition;
            enemy.age+=dt;
            enemy.stagger-=dt;
            enemy.steady-=dt;
            enemy.gait=Mathf.MoveTowards(enemy.gait,0,dt*6);
            if(enemy.entry>=0 && enemy.age<.65f) enemy.gateLift=-1.24f*(1-Mathf.SmoothStep(0,1,enemy.age/.65f));
            if(enemy.aboard)
            {
                TickAboard(enemy,dt);
                if(Finished || RespawnPending) return;
                continue;
            }
            if(enemy.departing>0) continue;
            if(enemy.Airborne)
            {
                Soar(enemy,dt);
                if(Finished || RespawnPending) return;
                continue;
            }
            if(enemy.plunge>0){Plunge(enemy,dt);continue;}
            if(enemy.sparrow && FlyLow(enemy,dt)) continue;
            if(enemy.shove!=Vector3.zero) Reel(enemy,dt);
            if(enemy.stagger>0 || enemy.age<.65f) continue;
            if(EntryStep(enemy,dt,player)){if(Finished) return;continue;}
            if(enemy.breaching){enemy.CrossGarden(dt,Round);continue;}
            var victim=Victim(enemy,lead,ref player);
            if(!enemy.Special && TryBoard(enemy)) continue;
            // Someone in the bus is out of reach from the street.
            bool rider=bus.Now.Holds(player);
            if(rider){player=ApproachBus(enemy);enemy.swing=0;}
            if(enemy.pig)
            {
                // With the farmer around they stay near him until they are close.
                enemy.herded=herder && (player-enemy.position).sqrMagnitude>196;
                if(PigStep(enemy,player,victim,rider,dt))
                {
                    if(Finished || RespawnPending) return;
                    continue;
                }
            }
            if(!enemy.sparrow && AtBoards(enemy,dt))
            {
                enemy.attack=Attack.Board;
                continue;
            }
            if(enemy.attack==Attack.Board || LureActive) enemy.swing=0;
            if(enemy.swing>0)
            {
                ResolveAttack(enemy,player,dt,victim);
                if(Finished || RespawnPending) return;
                continue;
            }
            Vector3 target=LureActive?DecoyPosition:player;
            float distance=Vector3.Distance(enemy.position,target);
            if(LureActive && distance<FeedReach){Nibble(enemy,target,dt);continue;}
            if(enemy.attack==Attack.Eat) enemy.attack=Attack.Left;
            if(!LureActive && !rider && BeginAttack(enemy,player,distance,victim.Perch)) continue;
            if(HousePaths.StepOff(enemy.position,target)) enemy.position.y=Mathf.MoveTowards(enemy.position.y,.08f,dt*2);
            Upstairs.Lift(ref enemy.position);
            var goal=paths.Aim(enemy.position,target,!LureActive && victim.Perch>0);
            enemy.rank=paths.Rank;
            if(goal==Upstairs.Drop && Upstairs.On(enemy.position)){enemy.plunge=.01f;enemy.swing=0;continue;}
            bool direct=(goal-target).sqrMagnitude<.001f;
            if(CrowdMobile(enemy) && goal.y<=.09f && distance>1.18f)
                goal=Steer(enemy,goal,target,direct,dt);
            var delta=goal-enemy.position;
            var horizontal=new Vector3(delta.x,0,delta.z);
            if(horizontal.sqrMagnitude>.0001f)
                enemy.heading=Vector3.RotateTowards(enemy.heading,horizontal.normalized,dt*8,1);
            if(distance>.72f)
            {
                bool atPlayer=(goal-player).sqrMagnitude<.001f;
                var step=CrowdStep(enemy,delta,player,dt,atPlayer);
                float progress=Vector3.Dot(step-enemy.position,delta.normalized);
                enemy.stalled=progress<enemy.Speed(Round)*dt*.25f?enemy.stalled+dt:0;
                if(step==enemy.position) enemy.stuck+=dt;
                else enemy.stuck=enemy.trapped=0;
                if(enemy.stuck>StuckTime && Unstick(enemy,dt,target)) continue;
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
        CrowdSettle(dt,Out?lead:ownerPosition);
        if(State!=Phase.Wave || Remaining>0 || giant.Fighting) return;
        EndVillageWave();
        // No free resupply between rounds: ammo only comes from wall buys and MAX AMMO.
        // A reload in progress carries on into the break.
        if(SparrowRound && !sparrowDropped)
        {
            // T6 dog_round_aftermath: the last sparrow down drops full ammo, and the day begins as after any round.
            sparrowDropped=true;
            MaxAmmoDrop(sparrowLastDown==Vector3.zero?ownerPosition:sparrowLastDown);
            NextSparrowRound=Round+(Rules.Sparrows==SparrowRule.Every?1:sparrowRoll.Next(4,6));
        }
        State=Phase.Break;
        Timer=BetweenRounds;
    }
}
