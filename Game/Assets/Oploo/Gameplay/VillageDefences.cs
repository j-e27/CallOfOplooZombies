using UnityEngine;

public sealed partial class NightWatch
{
    // Floor anchors in the compact map. Normal points into the defended room.
    public readonly struct Breach
    {
        public readonly Vector3 point,normal;
        public readonly string area;
        public Breach(string area,Vector3 point,Vector3 normal)
        {
            this.area=area;
            this.point=new Vector3(point.x,.08f,point.z);
            this.normal=normal;
        }
    }
    public static Breach[] Windows=>Layout.All;
    static class Layout
    {
    internal static readonly Breach[] All={
        new("House",new(11.45f,0,-27.24f),Vector3.forward),
        new("House",new(17.1f,0,-27.24f),Vector3.forward),
        new("Kitchen",new(21.6f,0,-22.05f),Vector3.forward),
        new("Kitchen",new(24.7f,0,-22.05f),Vector3.forward),
        new("Hedge",new(31,0,-27.19f),Vector3.forward),
        new("Hedge",new(36,0,-27.19f),Vector3.forward),
        new("Church",ChurchPoint(11,0,4.91f),-Aisle),
        new("Church",ChurchPoint(15,0,-4.91f),Aisle),
        new("Mill",MillPoint(-2.61f,0,-2.61f),MillRotation*new Vector3(1,0,1).normalized),
        new("Mill",MillPoint(2.61f,0,-2.61f),MillRotation*new Vector3(-1,0,1).normalized)
    };
    }
    public static readonly Vector3 Pump=new(-19,1,-57), Meal=new(-.75f,1.58f,-60.72f);
    public static Vector3 Rope=>ChurchPoint(4,1,1.8f);
    public static Vector3 DropExit=>ChurchPoint(.3f,5.46f,.5f);
    public readonly int[] fitted=new int[Windows.Length];
    public const string MealName="Kip Saté Speciaal";
    public const int MealPrice=3000;
    public bool Drained,MealPerk;
    bool pumpNoticed;
    public float BellTime,BellCooldown;
    // Church bell. Black Ops 2 traps cost 1000 points and only cover a narrow spot.
    // Damage lands every ShockEvery seconds. Bell kills pay no points.
    public const int BellPrice=1000,BellDamage=450;
    public const float BellSeconds=8,BellRest=60,BellRadius=5,ShockEvery=.55f;
    float shock;
    int repairRound,paid;
    public int RepairLimit=>Mathf.Min(6*Round,60);
    void ResetDefences()
    {
        Drained=MealPerk=Tombstone=RespawnPending=false;
        pumpNoticed=false;
        RecoveryTime=0;
        shock=BellTime=BellCooldown=0;
        repairRound=paid=0;
        System.Array.Fill(fitted,3);
    }
    void RestoreBoards()
    {
        System.Array.Fill(fitted,3);
        if(!StreetOpen) boards[0]=boards[1]=3;
    }
    bool RepairAward()
    {
        if(repairRound!=Round){repairRound=Round;paid=0;}
        if(paid>=RepairLimit) return Notify("Board fitted / round payout limit",true);
        paid++;
        Earn(10,"REPAIR");
        return Notify("Board fitted   +10",true);
    }
    public int RepairTarget(Vector3 p,Vector3 facing)
    {
        if(Versus) return -1;
        int best=-1;
        float range=2.35f;
        for(int i=0;i<Windows.Length;i++)
        {
            var w=Windows[i];
            var d=w.point-p;
            if(d.magnitude>=range || Vector3.Dot(d,w.normal)>0 || Vector3.Dot(d.normalized,facing)<.42f) continue;
            best=i;
            range=d.magnitude;
        }
        return best;
    }
    public bool Mend(int i)
    {
        if(i<0 || fitted[i]>=3 || elapsed<repairAt) return false;
        repairAt=elapsed+.55f;
        fitted[i]++;
        return RepairAward();
    }
    public bool ActivateDefence(int id)
    {
        if(id==5) return BuyTombstone();
        if(id==BusAction) return CallBus();
        if(id==WeirAction) return OpenWeir();
        if(id==WakeAction) return WakeGiant();
        if(id==0)
        {
            if(!Powered) return Notify("Pump needs mill power");
            if(Drained) return false;
            Drained=true;
        }
        else if(id==1 && ChurchOpen && BellCooldown<=0)
        {
            if(Points<BellPrice) return Notify($"Bell / short {BellPrice-Points} pts");
            Points-=BellPrice;
            BellTime=BellSeconds;
            BellCooldown=BellRest;
        }
        else if(id==3 && !MealPerk)
        {
            if(PerksFull) return Notify(FullPrompt(MealName));
            if(Points<MealPrice) return Notify($"{MealName} / short {MealPrice-Points} pts");
            Points-=MealPrice;
            MealPerk=true;
            Notify($"Kom Thai / {MealName} / quick reload",true);
        }
        else return false;
        return true;
    }
    public void RefreshRoutes()=>paths.Refresh();

    void RouteArrival(Walker w,Vector3 p,int ordinal)
    {
        if(p.z>26 && p.x>51 && w.position.x>54)
        {
            w.rise=1.6f;
            w.gateLift=-1.65f;
            return;
        }
        if(ordinal%3!=1 || (Round<2 && !MillOpen)) return;
        int first=p.z<-37?8:p.z>26?6:0;
        int count=first==0?6:2;
        for(int j=0;j<count;j++)
        {
            int i=first+(serial+j)%count;
            var b=Windows[i];
            float distance=(b.point-p).magnitude;
            if(distance<(first==8?2.5f:4f) || distance>23 || !HousePaths.WalkerClear(b.point+b.normal*.39f) || !paths.Connected(b.point+b.normal*.54f)) continue;
            bool busy=false;
            foreach(var other in active) if(other.entry==i){busy=true;break;}
            if(busy) continue;
            w.entry=i;
            w.gateLift=-1.24f;
            w.position=b.point+b.normal*.39f;
            w.heading=b.normal;
            return;
        }
    }
    bool EntryStep(Walker w,float dt,Vector3 player)
    {
        if(w.rise>0)
        {
            w.rise=Mathf.Max(0,w.rise-dt);
            w.gateLift=-1.65f*Mathf.SmoothStep(0,1,w.rise/1.6f);
            return true;
        }
        int i=w.entry;
        if(i<0) return false;
        var b=Windows[i];
        w.gateLift=Mathf.MoveTowards(w.gateLift,0,dt*4);
        if(fitted[i]>0 && w.entryTime==0)
        {
            if(w.swing<=0) w.swing=1.28f;
            float before=w.swing;
            w.swing=Mathf.Max(0,before-dt);
            if(before>.4f && w.swing<=.4f)
            {
                if(fitted[i]<3 && Hurt<=0 && Vector3.Distance(w.position,player)<1.45f &&
                    Vector3.Dot(player-b.point,b.normal)>0) StrikePlayer(Strength(ZombieSwipe));
                fitted[i]--;
            }
            return true;
        }
        w.swing=0;
        w.entryTime=Mathf.Min(1,w.entryTime+dt*1.35f);
        w.vault=Mathf.Sin(w.entryTime*Mathf.PI);
        w.gateLift=w.vault*.79f;
        var step=b.point+b.normal*(.39f+.85f*w.entryTime);
        if(paths.CanPass(w.position,step) && !CrowdTouchPlayer(step,player)) w.position=step;
        if(w.entryTime>=1){w.entry=-1;w.vault=w.gateLift=0;}
        return true;
    }
    public static bool Shallows(Vector3 p)=>p.y<.55f && p.x>=-31 && p.x<=-9 && p.z>=-63 && p.z<=-53 && VillageBoundary.Inside(VillageBoundary.Shallows,p.x,p.z);
    public static bool LivePool(Vector3 p)=>Shallows(p) && p.x<-20;

    void StrikePlayer(int damage)
    {
        if(Versus){HurtSelf(damage);return;}
        if(Down || Rules.Health) return;
        Damage(damage);
        if(Health>0) return;
        if(squad!=null){FallInSquad();return;}
        if(Tombstone){DropGear();return;}
        if(Revives==0){State=Phase.Lost;return;}
        LosePerks();
        Revives--;
        Health=MaxHealth;
        Hurt=3;
        Notify("Quick Revive / Rescue used");
    }
    internal bool CheckDefences(WatchView view,System.Action<Vector3,float,string> preview)
    {
        Reset();
        MillOpen=ChurchOpen=StreetOpen=true;
        paths.SetMill(true);
        paths.SetNorth(true,true);
        bool ok=!ActivateDefence(0) && CheckRecovery();
        Reset();
        MillOpen=ChurchOpen=StreetOpen=true;
        paths.SetMill(true);
        paths.SetNorth(true,true);
        Powered=true;
        var pool=new Vector3(-26,.08f,-58);
        var target=new Walker{position=pool,hp=500,heading=Vector3.right};
        active.Add(target);
        TickHazards(1,pool);
        ok &= Health==PlayerHealth-35 && target.hp==320;
        Hurt=0;
        preview(new(-25,34,-98),0,"KermisOverview");
        preview(new(-18,.08f,-64.5f),107,"KermisTent");
        preview(new(-11.38f,.08f,-66.55f),107,"KermisBar");
        preview(new(-9.85f,.08f,-67),17,"KermisExit");
        preview(new(-18,.08f,-44.2f),-163,"Evacuation");
        preview(new(-5,.08f,-45),-85,"Viskraam");
        preview(new(-46,.08f,-65),-139,"KermisCars");
        preview(new(-48,.08f,-60),-26,"KermisStalls");
        preview(new(-40.4f,.08f,-63.5f),210,"KermisClaws");
        preview(new(-47.7f,.08f,-57.3f),-100,"KermisGallery");
        preview(new(-46,.08f,-62),-102,"KermisCarousel");
        preview(new(-38,.08f,-54),61,"KermisWhirl");
        preview(new(71,.08f,51),64,"Tombstone");
        preview(new(-15,.08f,-56),-106,"LiveWater");
        preview(new(-12.4f,.08f,-65.6f),-88,"DeepWater");
        preview(new(-18,.08f,-60),-18,"Pump");
        preview(new(-.4f,.08f,-54.4f),180,"KomThai");
        ok &= !HousePaths.WalkerClear(new(-20,.08f,-66));
        ok &= ActivateDefence(0);
        view.SyncDistrict(this);
        view.SettleCrossing();
        preview(new(-19,.08f,-54),180,"PumpRunning");
        preview(new(-25,26,-60),0,"KermisPlan");
        ok &= HousePaths.WalkerClear(new(-20,.08f,-66));
        ok &= CheckStream(preview);
        Points=MealPrice-1;
        ok &= !ActivateDefence(3) && Points==MealPrice-1 && !MealPerk;
        Points=MealPrice;
        var mealApproach=Meal+new Vector3(0,-1.5f,.85f);
        paths.Track(new(-1,.08f,-57));
        ok &= HousePaths.WalkerClear(mealApproach) && paths.Connected(mealApproach);
        preview(new(-.6f,.08f,-59.1f),180,"MealOffer");
        ok &= ActivateDefence(3) && MealPerk && Points==0;
        Points=MealPrice;
        ok &= !ActivateDefence(3) && Points==MealPrice;
        Points=0;
        Debug.Log($"Kom Thai meal={ok}");
        // Nobody fits inside the truck or on top of it, and walkers can go all the way round.
        bool shut=true,round=true;
        for(float x=-3.8f;x<=2;x+=.4f)
        for(float z=-63;z<=-61.2f;z+=.4f)
        {
            shut &= !HousePaths.WalkerClear(new(x,.08f,z));
            for(float y=.08f;y<4;y+=.4f)
                shut &= Physics.CheckCapsule(new(x,y+.35f,z),new(x,y+1.45f,z),.3f,1|1<<4,QueryTriggerInteraction.Ignore);
        }
        foreach(var p in new[]{new Vector3(-5,.08f,-61.5f),new(-3,.08f,-64.6f),new(0,.08f,-66.5f),new(2,.08f,-64.6f),new(3.2f,.08f,-62)})
            round &= HousePaths.WalkerClear(p) && paths.Connected(p);
        Debug.Log($"Kom Thai shut={shut} round={round}");
        ok &= shut && round;
        target.position=Rope-Vector3.up;
        Points=BellPrice-1;
        ok &= !ActivateDefence(1) && BellTime==0 && Points==BellPrice-1;
        Points=2*BellPrice;
        ok &= ActivateDefence(1) && !ActivateDefence(1) && Points==BellPrice;
        Points=0;
        var outside=new Walker{position=ChurchPoint(4+BellRadius+.5f,.08f,1.8f),hp=100,heading=Vector3.right};
        active.Add(outside);
        TickHazards(1,pool);
        ok &= active.Count==1 && outside.hp==100 && Points==0;
        active.Clear();
        Debug.Log($"Church bell={ok}");
        preview(ChurchPoint(7,.08f,1.8f),-110,"Bell");
        preview(new(-2.6f,.08f,-57.2f),146,"KomThaiCounter");
        preview(new(4,.08f,-65.5f),-50,"KomThaiBack");
        preview(new(33,.08f,-24),146,"HedgeBreach");
        var opening=Windows[0];
        var attacker=new Walker{position=opening.point+opening.normal*.39f,entry=0,age=2,hp=150,heading=opening.normal};
        active.Add(attacker);
        fitted[0]=2;
        attacker.swing=.41f;
        Hurt=0;
        int previous=Health;
        EntryStep(attacker,.02f,opening.point+opening.normal*1.35f);
        ok &= Health==previous-ZombieSwipe && fitted[0]==1;
        Hurt=0;
        preview(new(11.45f,.08f,-24),180,"DefendedHouse");
        active.Clear();
        fitted[0]=3;
        var rising=new Walker{position=new(61,.08f,38)};
        RouteArrival(rising,new(60,.08f,50),0);
        ok &= rising.gateLift< -1;
        for(int i=0;i<110;i++) EntryStep(rising,1f/60,Vector3.zero);
        ok &= rising.gateLift==0;
        Debug.Log($"Defence mechanisms={ok}");
        paths.Track(new(1,.08f,-35));
        for(int i=0;i<Windows.Length;i++)
        {
            var b=Windows[i];
            var w=new Walker{position=b.point+b.normal*.39f,entry=i,heading=b.normal};
            bool clear=HousePaths.WalkerClear(w.position) && paths.Connected(b.point+b.normal*.54f);
            for(int j=0;j<320 && w.entry>=0;j++) EntryStep(w,1f/60,Vector3.zero);
            float travel=Vector3.Dot(w.position-b.point,b.normal);
            Debug.Log($"Breach {i} {b.area} clear={clear} travel={travel:F2} boards={fitted[i]}");
            ok &= clear && w.entry<0 && fitted[i]==0 && travel>.7f;
            elapsed+=1;
            ok &= Mend(i);
        }
        ok &= Points==RepairLimit*10 && Award==10 && KillLabel=="REPAIR" && Awards.Count==Mathf.Min(RepairLimit,AwardCap);
        pickups.Add(new Pickup{kind=Prize.Carpenter,point=pool});
        TickRewards(.01f,pool);
        ok &= System.Array.TrueForAll(fitted,n=>n==3);
        int repairIncome=Points;
        ok &= view.VerifyFairDamage(this);
        Debug.Log($"Defences passed={ok} paid={repairIncome}");
        Reset();
        view.StartDistrict(true);
        RefreshRoutes();
        return ok;
    }

    // The water around the island at the Watermolen is deeper than the ground, slows players and stops nobody.
    static bool CheckStream(System.Action<Vector3,float,string> preview)
    {
        Vector3 bank=new(17,.08f,-125.5f),middle=new(18.6f,.08f,-129.2f),island=new(20.5f,.08f,-133),bridge=new(17.6f,.08f,-140.4f);
        bool level=Wading.Depth(bank)==0 && Wading.Depth(island)==0 && Wading.Depth(bridge)<.05f && Mathf.Abs(Wading.Depth(middle)-Wading.Bed)<.02f;
        bool slow=Wading.Pace(middle)<.6f && Wading.Pace(bank)==1 && Wading.Wet(middle);
        var walker=new Walker{position=middle,hp=100};
        bool sunk=Mathf.Abs(walker.PoseOrigin.y-middle.y+Wading.Bed)<.02f;
        bool open=true;
        for(float t=0;t<=1;t+=.05f) open &= HousePaths.InBounds(Vector3.Lerp(bank,island,t)) && HousePaths.WalkerClear(Vector3.Lerp(bank,island,t));
        Debug.Log($"Stream level={level} slow={slow} sunk={sunk} open={open}");
        preview(new(12,.08f,-126.5f),150,"StreamBank");
        preview(middle,205,"StreamWading");
        preview(new(-4,.08f,-35),-112,"FloodDike");
        return level && slow && sunk && open;
    }
    void TickHazards(float dt,Vector3 player)
    {
        BellTime=Mathf.Max(0,BellTime-dt);
        BellCooldown=Mathf.Max(0,BellCooldown-dt);
        shock-=dt;
        if(shock>0) return;
        shock=ShockEvery;
        bool live=Powered && !Drained;
        if(live && LivePool(player) && Hurt<=0) StrikePlayer(35);
        if(live && squad!=null)
            foreach(var m in squad)
                if(m.survivor!=this && m.survivor.Hurt<=0 && LivePool(m.position)) m.survivor.StrikePlayer(35);
        if(!live && BellTime<=0) return;
        for(int i=active.Count-1;i>=0;i--)
        {
            var w=active[i];
            bool bell=BellTime>0 && (w.position-Rope).sqrMagnitude<BellRadius*BellRadius;
            if(!bell && !(live && w.PoseOrigin.y<1.2f && LivePool(w.position))) continue;
            w.hp-=bell?BellDamage:180;
            if(w.Special) w.Flinch(.18f); else w.stagger=.18f;
            if(w.hp>0) continue;
            w.MarkHit(w.PoseOrigin,false,true);
            if(w.sparrow) SparrowDown(w);
            active.RemoveAt(i);
            fallen.Add(w);
            Cleared++;
        }
    }
}
