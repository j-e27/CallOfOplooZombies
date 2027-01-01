using UnityEngine;

// The zombie farmer and his hell pigs. From about round 8 he comes along with a normal round every
// 2-3 rounds, on top of its zombies. He takes a lot of bullets and his pitchfork reaches further
// than a hand. His pigs scrape the ground, charge in a straight line and throw back whoever still
// stands in it. Once he and all his pigs are down they leave a power-up.
public sealed partial class NightWatch
{
    public const int FarmerSeed=0xB0E2;
    public const int ForkDamage=60,ChargeDamage=30,BiteDamage=25;
    public const float FarmerHealth=5,PigHealth=.75f;
    const int FarmerHealthCap=25000;
    const float ForkStart=2.3f,ForkReach=2.6f,ForkRate=.78f;
    // Seconds a pig scrapes the ground, the last part without turning along, and the longest run.
    const float ScrapeTime=.7f,ChargeTime=1.6f;
    const float ChargeSpeed=10.5f,ChargeNear=2.2f,ChargeFar=11,ChargePast=4,ChargeWidth=.8f;
    // Throws someone about 1.8 metres back. The host allows a guest 9 metres a second.
    const float KnockSpeed=7,KnockSlow=14;

    public sealed partial class Walker
    {
        public bool farmer,pig;
        // Bullets only make him flinch now and then, so he keeps coming.
        internal float steady;
        // Pig: seconds until the next charge, metres of this run and where it ends, who it hit.
        internal float rest,run,runEnd;
        internal int struck;
        // After a bite it trots away for a new run: where to, and for how long at most.
        internal Vector3 startLine;
        internal float backing;
        internal int bitten;
        // Stays with the farmer.
        internal bool herded;
        public bool Special=>farmer || pig;
        // One countdown says what a charging pig does, so the snapshots carry it without extra bytes:
        // 2.5-2 scrapes the ground, 2-1 runs, 1-.5 dazed by a wall, .5-0 out of breath.
        internal bool Charging=>pig && attack==Attack.Charge && swing>0;
        internal bool Scrapes=>Charging && swing>2;
        internal bool Runs=>Charging && swing>1 && swing<=2;
        internal bool Dazed=>Charging && swing>.5f && swing<=1;
        // Ordinary walkers keep their stride and attack. Special enemies can still flinch.
        internal void Flinch(float time)
        {
            if(hp>0)
            {
                if(!Special && !sparrow || farmer && steady>0 || Charging) return;
                steady=1.4f;
            }
            stagger=time;
            swing=0;
        }
    }

    // Round of the next visit. Known to the host only.
    public int NextFarmerRound {get;private set;}
    System.Random farmerRoll=new(FarmerSeed);
    int partyLeft,waveSize;
    bool partyOut;
    float partyWait,chargeGap;
    Vector3 partyGate,partyAt;
    internal static int PigCount(int players)=>Mathf.Min(5,3+(Mathf.Max(1,players)-1)/2);

    void ResetFarmer(int openingRound)
    {
        farmerRoll=new System.Random(FarmerSeed);
        NextFarmerRound=Mathf.Max(8,openingRound+1)+farmerRoll.Next(2);
        partyLeft=0;
        partyOut=false;
        partyWait=chargeGap=0;
        Knock=Vector3.zero;
        knockPush=Vector3.zero;
    }
    // The first third of the round is just zombies. The house alone is too small for pigs.
    bool FarmerDue=>!Versus && !partyOut && State==Phase.Wave && !SparrowRound && Round>=NextFarmerRound &&
        StreetOpen && !giant.Fighting && spawned>0 && spawned*3>=waveSize;

    void TickFarmer(float dt,Vector3 player,Vector3 aim)
    {
        chargeGap=Mathf.Max(0,chargeGap-dt);
        partyWait=Mathf.Max(0,partyWait-dt);
        if(partyWait<=0 && FarmerDue)
        {
            partyWait=.5f;
            if(!FarmerGate(player,aim,out partyGate)) return;
            partyOut=true;
            partyLeft=1+PigCount(Players);
            partyAt=partyGate;
            NextFarmerRound=Round+farmerRoll.Next(1,3);
            partyWait=0;
            if(squad==null) Notify("The farmer is coming with his pigs");
            else foreach(var m in squad) m.survivor.Notify("The farmer is coming with his pigs");
        }
        if(!partyOut) return;
        if(partyLeft>0 && partyWait<=0 && active.Count-NestBirds<ActiveCap)
        {
            bool first=partyLeft==1+PigCount(Players);
            active.Add(first?Farmer(partyGate,player):Pig(partyGate,player));
            partyLeft--;
            partyWait=first?.9f:.45f;
        }
        bool alive=partyLeft>0;
        foreach(var w in active) if(w.Special){alive=true;partyAt=w.position;}
        if(alive) return;
        // Whatever killed the last of them, the reward lies where it fell.
        partyOut=false;
        if(!Landing(partyAt,out var point) && !Landing(lastPlayer,out point)) point=new Vector3(partyAt.x,.08f,partyAt.z);
        var kind=farmerRoll.Next(3) switch {0=>Prize.InstaKill,1=>Prize.DoublePoints,_=>Prize.MaxAmmo};
        pickups.Add(new Pickup{point=point,kind=kind});
    }
    Walker Farmer(Vector3 at,Vector3 player)=>new(){farmer=true,position=at,level=Level,slot=serial++,
        hp=Mathf.Min(FarmerHealthCap,Mathf.RoundToInt(Toughness(ZombieHealth(Round))*FarmerHealth*(1+.35f*(Players-1)))),
        heading=Vector3.ProjectOnPlane(player-at,Vector3.up).normalized};
    Walker Pig(Vector3 at,Vector3 player)=>new(){pig=true,runner=true,position=at,level=Level,slot=serial++,
        hp=Mathf.RoundToInt(Toughness(ZombieHealth(Round))*PigHealth),rest=.6f,
        heading=Vector3.ProjectOnPlane(player-at,Vector3.up).normalized};

    // The nearest way in that is far enough from everybody. They never climb through a window.
    bool FarmerGate(Vector3 player,Vector3 aim,out Vector3 gate)
    {
        gate=default;
        var entries=EntriesFor(player);
        for(int pass=0;pass<2;pass++)
        {
            float best=float.MaxValue;
            foreach(var spot in entries)
            {
                float near=(spot-player).magnitude;
                if(squad!=null) foreach(var m in squad)
                    if(!m.survivor.Out) near=Mathf.Min(near,(m.position-spot).magnitude);
                if(near<(pass==0?14:9) || near>=best || pass==0 && InViewClose(spot,player+Vector3.up*EyeHeight,aim) ||
                    !HousePaths.WalkerClear(spot) || !paths.Connected(spot)) continue;
                best=near;gate=spot;
            }
            if(best<float.MaxValue) return true;
        }
        return false;
    }

    // ---- the pitchfork

    // One straight thrust along the line he took when he started, so a step aside is enough.
    bool BeginThrust(Walker w,Vector3 player,float range,float perch)
    {
        if(range>ForkStart+(perch>0?PerchReach:0) || !CrowdRoom(w)) return false;
        var toward=player-w.position;
        toward.y=0;
        if(toward.sqrMagnitude<.001f || Physics.Linecast(w.position+Vector3.up*(1+(perch>0?PerchLean:0)),player+Vector3.up*(1+perch),1)) return false;
        w.attack=Attack.Thrust;
        w.strikes++;
        w.heading=w.commit=toward.normalized;
        w.bypassTime=w.stalled=w.steer=0;
        w.swing=.84f;
        return true;
    }

    // ---- the charge

    // True while the pig is busy with a charge.
    bool PigStep(Walker w,Vector3 player,NightWatch victim,bool rider,float dt)
    {
        w.rest=Mathf.Max(0,w.rest-dt);
        var to=player-w.position;
        to.y=0;
        if(!w.Charging)
        {
            float distance=to.magnitude;
            if(w.strikes!=w.bitten && w.swing<=0)
            {
                w.bitten=w.strikes;
                if(!LureActive && !rider && w.position.y<=.09f && StartLine(w,player,out w.startLine)) w.backing=2;
            }
            if(w.backing>0)
            {
                w.backing=LureActive || rider?0:w.backing-dt;
                if(BackOff(w,player,dt)) return true;
                w.backing=0;
            }
            if(w.rest>0 || chargeGap>0 || w.swing>0 || LureActive || rider || victim.Down || distance<ChargeNear || distance>ChargeFar ||
                w.position.y>.09f || player.y>.09f || victim.Perch>0 || !paths.CanPass(w.position,player)) return false;
            chargeGap=.6f;
            w.attack=Attack.Charge;
            w.swing=2.5f;
            w.struck=0;
            w.bypassTime=w.stalled=w.steer=w.stuck=0;
            w.commit=w.Flat;
            return true;
        }
        if(w.Scrapes)
        {
            // Food goes before anger, but a pig that already runs does not stop for it.
            if(LureActive){w.swing=0;return false;}
            if(w.swing>2.15f && to.sqrMagnitude>.01f) w.heading=Vector3.RotateTowards(w.Flat,to.normalized,dt*6,1);
            w.commit=w.Flat;
            w.swing=Mathf.Max(2,w.swing-dt*.5f/ScrapeTime);
            w.run=0;
            w.runEnd=Mathf.Clamp(to.magnitude+ChargePast,6,ChargeFar+ChargePast);
            return true;
        }
        if(w.Runs){Charge(w,dt);return true;}
        w.swing=Mathf.Max(0,w.swing-dt*(w.Dazed?.5f/.8f:.5f/1.2f));
        if(w.swing<=0){w.attack=Attack.Lunge;w.rest=.5f+.25f*(w.slot%4);}
        return true;
    }
    // A free place some metres from the player, with a clear line to both, on the side of the pig.
    bool StartLine(Walker w,Vector3 player,out Vector3 spot)
    {
        spot=default;
        float best=float.MinValue;
        for(int i=0;i<10;i++)
        {
            var out1=Quaternion.Euler(0,i*36+w.slot*17,0)*Vector3.forward;
            for(float far=7;far>4;far-=1.5f)
            {
                var at=player+out1*far;
                at.y=.08f;
                float score=far-(at-w.position).magnitude*.6f;
                if(score<=best || !paths.CanPass(player,at) || !paths.CanPass(w.position,at)) continue;
                best=score;spot=at;
                break;
            }
        }
        return best>float.MinValue;
    }
    bool BackOff(Walker w,Vector3 player,float dt)
    {
        var way=w.startLine-w.position;
        way.y=0;
        if(way.sqrMagnitude<.3f || w.backing<=0) return false;
        w.heading=Vector3.RotateTowards(w.heading,way.normalized,dt*8,1);
        var step=CrowdStep(w,way,player,dt,false);
        if(step==w.position) return false;
        w.travel+=Vector3.Distance(step,w.position);
        w.gait=Mathf.Min(1,w.gait+dt*8);
        w.position=step;
        w.ClearGate(StreetOpen);
        return true;
    }
    void Charge(Walker w,float dt)
    {
        w.swing-=dt/ChargeTime;
        float speed=Mathf.Lerp(4,ChargeSpeed,w.run/2);
        var from=w.position;
        var dest=from+w.commit*(speed*dt);
        bool wall=!paths.CanPass(from,dest);
        if(!wall)
        {
            w.position=dest;
            w.travel+=speed*dt;
            w.run+=speed*dt;
            w.gait=1;
            w.ClearGate(StreetOpen);
            if(squad==null) Trample(w,from,this,lastPlayer,1);
            else foreach(var m in squad) if(!m.survivor.Out) Trample(w,from,m.survivor,m.position,1<<m.slot);
            Scatter(w);
        }
        if(wall || w.run>=w.runEnd || w.swing<=1.01f) w.swing=wall && speed>7?1:.5f;
    }
    void Trample(Walker w,Vector3 from,NightWatch s,Vector3 feet,int bit)
    {
        if(s.Down || (w.struck&bit)!=0 || Mathf.Abs(feet.y-w.position.y)>.7f || bus.Now.Holds(feet)) return;
        var off=feet-from;
        off.y=0;
        // The snout is ahead of its middle.
        float along=Mathf.Clamp(Vector3.Dot(off,w.commit),-.2f,(w.position-from).magnitude+.45f);
        var aside=off-w.commit*along;
        if(aside.sqrMagnitude>ChargeWidth*ChargeWidth ||
            Physics.Linecast(w.position+Vector3.up*.6f,feet+Vector3.up*.6f,1,QueryTriggerInteraction.Ignore)) return;
        w.struck|=bit;
        if(s.Hurt<=0) s.StrikePlayer(Strength(ChargeDamage));
        if(!s.Down && !s.Finished) s.KnockBack((w.commit+Vector3.ClampMagnitude(aside,.6f)).normalized*KnockSpeed);
    }
    // Zombies in its way are knocked aside.
    void Scatter(Walker w)
    {
        foreach(var o in active)
        {
            if(o==w || o.Special || o.sparrow || !CrowdMobile(o) || o.stagger>.2f) continue;
            var off=o.position-w.position;
            off.y=0;
            float along=Vector3.Dot(off,w.commit);
            if(along<-.3f || along>.9f || (off-w.commit*along).sqrMagnitude>.42f) continue;
            var side=Vector3.Cross(Vector3.up,w.commit);
            o.shove=(side*(Vector3.Dot(off,side)<0?-1:1)+w.commit*.5f).normalized*4;
            o.stagger=.6f;
            o.swing=0;
        }
    }

    // ---- thrown back. The rules say how hard, whoever moves the body carries it out: the player's
    // own steps, those of a bot, or those on the computer of a guest.

    internal Vector3 Knock {get;private set;}
    internal byte KnockCount {get;private set;}
    Vector3 knockPush;
    int knockSeen=-1;
    internal bool Knocked=>knockPush!=Vector3.zero;
    void KnockBack(Vector3 push){if(knockSeen<0) knockSeen=KnockCount;Knock=push;KnockCount++;}
    internal Vector3 TakeKnock(Vector3 step,float dt)
    {
        // Whoever joins only feels what happens from then on.
        if(knockSeen<0) knockSeen=KnockCount;
        if(knockSeen!=KnockCount){knockSeen=KnockCount;knockPush=Knock;}
        if(Down) knockPush=Vector3.zero;
        if(knockPush==Vector3.zero) return step;
        step=step*.25f+knockPush*dt;
        knockPush=Vector3.MoveTowards(knockPush,Vector3.zero,KnockSlow*dt);
        return step;
    }

    // ---- tests

    // The farmer and two pigs ahead of `eye` for the survival test's picture: one scrapes, one runs.
    internal void PreviewFarmer(Vector3 eye,Vector3 forward)
    {
        forward.y=0;
        forward=forward.sqrMagnitude<.01f?Vector3.forward:forward.normalized;
        var side=new Vector3(forward.z,0,-forward.x);
        active.Clear();
        pending=partyLeft=0;
        partyOut=false;
        active.Add(new Walker{farmer=true,position=eye+forward*4.6f+side*.9f,hp=5000,age=3,slot=1,heading=-forward,gait=.6f,
            attack=Attack.Thrust,swing=.6f});
        active.Add(new Walker{pig=true,position=eye+forward*3.7f-side*.95f,hp=500,age=3,slot=2,heading=(-forward+side*.5f).normalized,
            attack=Attack.Charge,swing=2.25f});
        active.Add(new Walker{pig=true,position=eye+forward*6.8f-side*.6f,hp=500,age=3,slot=3,heading=(-forward-side*.25f).normalized,
            attack=Attack.Charge,swing=1.5f,gait=1,travel=.7f});
    }

    internal static bool VerifyFarmer()
    {
        const float dt=1f/60;
        var yard=new Vector3(3,.08f,-24);
        NightWatch Match(int round,int players=1)
        {
            var m=new NightWatch(new HousePaths()){Players=players};
            m.Reset(round);
            m.StreetOpen=true;
            m.pending=0;m.spawned=0;
            return m;
        }
        void Rest(NightWatch m){m.Health=m.MaxHealth;m.Hurt=0;}

        // First visit in round 8 or 9, then every 3 or 4 rounds, never with the hell mussen.
        var w=new NightWatch(new HousePaths());
        bool schedule=w.NextFarmerRound is 8 or 9 && PigCount(1)==3 && PigCount(3)==4 && PigCount(8)==5;
        w.StreetOpen=true;
        int visits=0,last=0;
        for(int r=1;r<=30;r++)
        {
            w.Round=r;
            w.StartWave();
            w.spawned=w.waveSize;
            schedule &= w.partyLeft==0;
            if(!w.FarmerDue) continue;
            schedule &= !w.SparrowRound && r>=8 && (last==0 || r-last>=1);
            w.NextFarmerRound=r+w.farmerRoll.Next(1,3);
            last=r;visits++;
        }
        schedule &= visits>=10 && visits<=23;

        // The whole group comes in, on top of the round, and the round waits for it.
        w=Match(20);
        w.SparrowRound=false;
        w.State=Phase.Wave;
        w.waveSize=3;w.spawned=1;
        w.NextFarmerRound=20;
        w.active.Add(new Walker{slot=900,position=yard+Vector3.right*3,hp=1,age=0});
        bool party=w.FarmerDue,far=true;
        int farmers=0,pigs=0,most=0;
        var seen=new System.Collections.Generic.HashSet<int>();
        for(int i=0;i<60*6;i++)
        {
            Rest(w);
            w.Tick(dt,yard,Vector3.forward,false);
            if(w.State!=Phase.Wave) party=false;
            most=Mathf.Max(most,w.active.Count);
            foreach(var e in w.active)
            {
                if(!e.Special || !seen.Add(e.slot)) continue;
                far &= (e.position-yard).magnitude>8.5f;
                if(e.farmer) {farmers++;far &= e.hp==5*ZombieHealth(20);} else pigs++;
            }
        }
        party &= farmers==1 && pigs==3 && most==5 && far && w.pickups.Count==0;
        // The reward comes with the last of them, whatever killed them.
        foreach(var e in w.active.ToArray())
        {
            if(!e.Special) continue;
            party &= w.pickups.Count==0;
            w.ResolveHit(e,false,false,5,99999);
            Rest(w);
            w.Tick(dt,yard,Vector3.forward,false);
        }
        bool reward=w.pickups.Count==1 && w.pickups[0].kind is Prize.InstaKill or Prize.DoublePoints or Prize.MaxAmmo &&
            w.Reachable(w.pickups[0].point) && !w.partyOut && w.NextFarmerRound is 21 or 22;

        // One thrust from beyond a hand's reach. Standing still hurts, a step aside does not.
        int Thrust(float range,float aside,out bool began)
        {
            var m=Match(9);
            var at=new Vector3(0,200,0);
            var f=new Walker{farmer=true,position=at,hp=4000,age=2,slot=1,heading=Vector3.forward};
            m.active.Add(f);
            m.lastPlayer=at+Vector3.forward*range;
            Rest(m);
            began=m.BeginAttack(f,m.lastPlayer,range,0);
            for(int i=0;i<90 && f.swing>0;i++) m.ResolveAttack(f,m.lastPlayer+Vector3.right*Mathf.Min(aside,i*dt*3.6f),dt,m);
            return m.MaxHealth-m.Health;
        }
        bool fork=Thrust(2.25f,0,out bool reaches)==ForkDamage && reaches && Thrust(2.25f,2,out _)==0 && Thrust(2.7f,0,out reaches)==0 && !reaches;
        var walker=new Walker{hp=500,age=2,position=yard};
        w.ResolveHit(walker,false,false,5,10);
        fork &= walker.hp==490 && walker.stagger<=0;
        // Bullets do not stop him every time.
        w=Match(9);
        var tank=new Walker{farmer=true,position=yard,hp=4000,age=2,slot=1,heading=Vector3.forward,legDamage=5000};
        w.active.Add(tank);
        int stops=0;
        for(int i=0;i<60;i++)
        {
            tank.stagger=0;tank.swing=.5f;
            w.ResolveHit(tank,false,false,5,10);
            if(tank.swing==0) stops++;
            tank.steady-=.1f;
        }
        w.LegWound(tank);
        w.BlastWound(tank,yard,10,.9f,null);
        fork &= stops>=3 && stops<=6 && !tank.crawler && tank.hp==4000-610;

        // The snout catches normal backpedalling. A sprint still opens a gap.
        int Bite(float speed)
        {
            var m=Match(9);
            Rest(m);
            var pig=m.Pig(yard,yard+Vector3.forward);
            pig.age=2;
            m.active.Add(pig);
            if(!m.BeginAttack(pig,yard+Vector3.forward*1.39f,1.39f,0)) return -1;
            for(int i=1;i<=60 && pig.swing>.45f;i++)
                m.ResolveAttack(pig,yard+Vector3.forward*(1.39f+speed*i*dt),dt,m);
            return m.MaxHealth-m.Health;
        }
        bool bites=Bite(3.6f)==BiteDamage && Bite(7)==0;

        // A charge: a warning, a straight line, one hit, a push, and out of breath behind the player.
        (int damage,Vector3 push,float warned,float passed) Run(float dodge)
        {
            var m=Match(9);
            var at=new Vector3(3,.08f,-30);
            // Up the street, the longest free line.
            var target=at+Vector3.forward*8;
            var pig=new Walker{pig=true,runner=true,position=at,hp=600,age=2,slot=1,heading=Vector3.forward};
            m.active.Add(pig);
            Rest(m);
            m.lastPlayer=target;
            float warned=0;
            for(int i=0;i<60*4;i++)
            {
                m.lastPlayer=target;
                if(!m.PigStep(pig,target,m,false,dt) || pig.swing<=.5f) break;
                if(pig.Scrapes) warned+=dt;
                else target.x=Mathf.MoveTowards(target.x,at.x+dodge,7*dt);
            }
            return (m.MaxHealth-m.Health,m.Knock,warned,pig.position.z-target.z);
        }
        var still=Run(0);
        var jumped=Run(1.6f);
        bool charge=still.damage==ChargeDamage && still.push.z>6 && still.push.magnitude<=KnockSpeed+.01f &&
            Mathf.Abs(still.warned-ScrapeTime)<.05f && still.passed>2 && still.passed<5 && jumped.damage==0 && jumped.push==Vector3.zero;
        // The push moves a player less than two metres and never faster than the host accepts.
        w=Match(9);
        w.TakeKnock(Vector3.zero,dt);
        w.KnockBack(Vector3.forward*KnockSpeed);
        float slid=0,fastest=0;
        for(int i=0;i<90;i++)
        {
            float step=w.TakeKnock(Vector3.forward*(3.6f*dt),dt).z;
            if(w.Knocked){slid+=step;fastest=Mathf.Max(fastest,step/dt);}
        }
        charge &= slid>1.4f && slid<2.6f && fastest<9 && !w.Knocked;

        // Mussenvoer: the farmer and a pig both come and eat, and nobody gets hurt.
        w=Match(9);
        w.State=Phase.Wave;
        var eater=new Walker{pig=true,runner=true,position=yard+Vector3.back*4,hp=600,age=2,slot=1,heading=Vector3.forward};
        var guest=new Walker{farmer=true,position=yard+Vector3.back*3+Vector3.left,hp=4000,age=2,slot=2,heading=Vector3.forward};
        w.active.Add(eater);w.active.Add(guest);
        w.partyOut=true;
        w.lure.active=w.lure.landed=true;
        w.lure.food=1;
        w.lure.fuse=FeedTime*2;
        w.lure.position=yard+Vector3.back*2+Vector3.up*.07f;
        Rest(w);
        for(int i=0;i<60*2;i++) w.Tick(dt,yard+Vector3.forward,Vector3.forward,false);
        bool feeds=eater.attack==Attack.Eat && guest.attack==Attack.Eat && w.Health==w.MaxHealth;

        bool ok=bites && schedule && party && reward && fork && charge && feeds;
        Debug.Log($"Farmer bites={bites} schedule={schedule} ({visits}) party={party} ({farmers}/{pigs}, most {most}) reward={reward} fork={fork} (flinched {stops}) "+
            $"charge={charge} ({still.damage}/{jumped.damage}, warned {still.warned:F2} s, past {still.passed:F1} m, slid {slid:F1} m) feeds={feeds} passed={ok}");
        return ok;
    }
}
