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
    // The windows of the house and the windmill are open holes, so there they come from outside. Elsewhere the wall is closed.
    static bool Outside(int i)=>Windows[i].area is "Kitchen" or "House" or "Mill";
    // How far outside the anchor the middle of the wall lies, and the height of the sill.
    static float WallBack(Breach b)=>b.area=="Mill"?.24f:.18f;
    static float SillOf(Breach b)=>b.area=="Mill"?.525f:.735f;
    // Beside the living room there is only a strip between the wall and the hedge.
    static float GardenSide(Breach b)=>b.area switch {"House"=>-.795f,"Mill"=>-.88f,_=>-.82f};
    const float ClimbEnd=1.24f;
    static Vector3 EntryAt(int i)=>Windows[i].point+Windows[i].normal*(Outside(i)?GardenSide(Windows[i]):.39f);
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
    public static readonly Vector3 Pump=new(-19,1,-57);
    public static Vector3 Meal=>WatchView.TruckFoot+WatchView.TruckTurn*WatchView.TrayOffset;

    public readonly int[] fitted=new int[Windows.Length];
    public const string MealName="Kip Saté Speciaal";
    public const int MealPrice=3000;
    public bool Drained,MealPerk;
    bool pumpNoticed;
    public const float ShockEvery=.55f;
    float shock;
    int repairRound,paid;
    public int RepairLimit=>Mathf.Min(6*Round,60);
    void ResetDefences()
    {
        Drained=MealPerk=Tombstone=RespawnPending=false;
        pumpNoticed=false;
        RecoveryTime=0;
        shock=0;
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
        if(id>=PartAction && id<=SirenAction) return UseQuest(id);
        if(id==0)
        {
            if(!Powered) return Notify("Pump needs mill power");
            if(Drained) return false;
            Drained=true;
        }
        else if(id==3 && !MealPerk)
        {
            if(!PayPerk(MealName,MealPrice,"Quicker reloads")) return false;
            MealPerk=true;
        }
        else return false;
        return true;
    }
    public void RefreshRoutes()=>paths.Refresh();

    bool CheckLateJoin()
    {
        var host=new NightWatch(new HousePaths());
        host.Reset(24);
        host.ChurchOpen=host.MillOpen=host.StreetOpen=true;
        host.paths.SetNorth(true,true);
        host.paths.SetMill(true);
        host.paths.SetSouth(true);
        var square=new Vector3(9,.08f,42);
        var seats=new System.Collections.Generic.List<OplooParty.Member>();
        for(int i=0;i<3;i++) seats.Add(new OplooParty.Member{slot=i,position=square+Vector3.forward*i,survivor=i==0?host:host.Partner()});
        host.Team(seats);
        host.paths.Track(square);
        var from=SquareGraves[0];
        var walker=new Walker{position=from,hp=100,age=2,heading=Vector3.forward};
        host.active.Add(walker);
        bool ready=host.paths.Connected(from);
        var guest=host.Partner();
        seats.Add(new OplooParty.Member{slot=3,position=square+Vector3.right,survivor=guest});
        host.Team(seats);
        guest.Team(seats);
        guest.JoinWave(host,seats[3].position);
        bool connected=host.paths.Connected(from) && host.paths.Connected(MillEntries[0]) &&
            System.Array.Exists(MeadowEntries,host.paths.Connected);
        host.spawnTime=0;
        for(int i=0;i<45;i++) host.Tick(1f/60,square,Vector3.forward,false);
        bool moving=(walker.position-from).sqrMagnitude>.01f;
        bool spawnedMore=host.active.Count>1;
        guest.EquipmentInput(false,false,true,seats[3].position,Vector3.down);
        for(int i=0;i<60;i++) guest.TickEquipment(1f/60);
        bool feed=guest.LureActive;
        bool car=HousePaths.WalkerClear(new Vector3(33.8f,.08f,-28.45f),.36f);
        Debug.Log($"Round 24 fourth seat ready={ready} routes={connected} moving={moving} spawned={spawnedMore} feed={feed} garden={car}");
        guest.lure.active=false;
        host.TestCalm();
        for(int i=0;i<4;i++) seats[i].position=host.bus.Now.World(new Vector3((i%2-.5f)*.8f,Shuttle.Floor,i/2-.5f));
        host.Tick(1f/60,seats[0].position,Vector3.forward,false);
        var right=host.bus.Now.World(new Vector3(3.2f,.08f,0));
        var one=host.ApproachBus(new Walker{position=right,slot=0});
        var two=host.ApproachBus(new Walker{position=right,slot=2});
        bool spread=host.Riders(out _)==4 && (one-two).sqrMagnitude>1;
        seats[3].position=square;
        host.Tick(1f/60,seats[0].position,Vector3.forward,false);
        bool exit=host.Riders(out _)==3 && host.paths.Left(square)==0;
        Debug.Log($"Four passengers spread={spread} retarget={exit}");
        return ready && connected && moving && spawnedMore && feed && car && spread && exit;
    }

    static readonly Vector3[] SquareGraves={new(9,.08f,35),new(12,.08f,42),new(8,.08f,46),new(16,.08f,49)};
    void RouteArrival(Walker w,Vector3 p,int ordinal)
    {
        // A walker climbs over the far end of the windmill railing.
        var gallery=MillPoint(-4.1f,5.94f,0);
        // Count rotations through the squad so every seat can draw a climber.
        int rotation=ordinal/Mathf.Max(1,squad?.Count??1);
        if(MillOpen && p.y>5.6f && (p-gallery).sqrMagnitude<9 && rotation%3==0)
        {
            var edge=gallery+MillRotation*Vector3.forward*(Vector3.Dot(p-gallery,MillRotation*Vector3.forward)>0?-2:2);
            if(!active.Exists(other=>(other.position-edge).sqrMagnitude<1) &&
                (squad==null || !squad.Exists(m=>!m.survivor.Down && (m.position-edge).sqrMagnitude<3.24f)))
            {
                w.position=edge;
                w.heading=(p-edge).normalized;
                w.rise=RiseTime;
                w.gateLift=-Buried;
                return;
            }
        }
        if(ChurchOpen && p.z>26 && p.z<57 && p.x<21 && rotation%3==1)
        {
            for(int i=0;i<SquareGraves.Length;i++)
            {
                var point=SquareGraves[(w.slot+i)%SquareGraves.Length];
                if((point-p).sqrMagnitude<25 || !paths.Connected(point) || !HousePaths.WalkerClear(point) ||
                    active.Exists(other=>(other.position-point).sqrMagnitude<2.25f)) continue;
                w.position=point;
                w.heading=(p-point).normalized;
                w.rise=RiseTime;
                w.gateLift=-Buried;
                return;
            }
        }
        if(p.z>26 && p.x>51 && w.position.x>54)
        {
            w.rise=RiseTime;
            w.gateLift=-Buried;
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
            if(distance<(first==8?2.5f:4f) || distance>23 || !HousePaths.WalkerClear(EntryAt(i)) || !paths.Connected(b.point+b.normal*.54f)) continue;
            bool busy=false;
            foreach(var other in active) if(other.entry==i){busy=true;break;}
            if(busy) continue;
            w.entry=i;
            w.gateLift=-1.24f;
            w.position=EntryAt(i);
            w.heading=b.normal;
            return;
        }
    }
    // The places in the streets, the meadow and the lawn where the ground has burst open.
    // WatchView draws a hole at each of them.
    internal static System.Collections.Generic.List<Vector3> Cracks=>cracks??=FindCracks();
    static System.Collections.Generic.List<Vector3> cracks;
    static System.Collections.Generic.List<Vector3> FindCracks()
    {
        var list=new System.Collections.Generic.List<Vector3>();
        foreach(var entries in new[]{StreetEntries,MillEntries,LawnEntries,LinkEntries,SchoolEntries,RoadEntries,MeadowEntries})
            foreach(var p in entries) if(!Wading.Wet(p) && !Shallows(p)) list.Add(p);
        return list;
    }
    void FromBelow(Walker w)
    {
        // Out of a hole, a grave or a lawn. In the house and in the water they are up at once.
        var p=w.position;
        if(w.rise>0 || w.entry>=0 || p.y>.1f || Wading.Wet(p) || Shallows(p) || p.x>9.4f && p.x<27.4f && p.z> -27.3f && p.z< -13.6f) return;
        w.rise=RiseTime*.8f;
        w.gateLift=-Buried*w.rise/RiseTime;
    }
    bool EntryStep(Walker w,float dt,Vector3 player)
    {
        if(w.rise>0)
        {
            w.rise=Mathf.Max(0,w.rise-dt*(w.runner?1.5f:1));
            w.gateLift=-Buried*w.rise/RiseTime;
            // Once the arms are above ground a walker can swipe, but cannot lunge out of the hole.
            if(w.gateLift>-.74f && !LureActive)
            {
                var victim=Victim(w,player,ref player);
                if(w.swing>0) ResolveAttack(w,player,dt,victim);
                else if(!victim.Down && !bus.Now.Holds(player) && (player-w.position).sqrMagnitude<1.17f*1.17f)
                    BeginAttack(w,player,Vector3.Distance(w.position,player),victim.Perch);
            }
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
                if(fitted[i]<3 && Hurt<=0 && Vector3.Distance(w.position,player)<(Outside(i)?1.8f:1.45f) &&
                    Vector3.Dot(player-b.point,b.normal)>0) StrikePlayer(Strength(ZombieSwipe));
                fitted[i]--;
            }
            return true;
        }
        if(Outside(i)) return ClimbStep(w,b,dt,player);
        w.swing=0;
        w.entryTime=Mathf.Min(1,w.entryTime+dt*1.35f);
        // The boards are gone and nothing is left to climb over.
        w.gait=1;
        w.travel+=dt*1.15f;
        var step=b.point+b.normal*(.39f+.85f*w.entryTime);
        if(paths.CanPass(w.position,step) && !CrowdTouchPlayer(step,player)) w.position=step;
        if(w.entryTime>=1){w.entry=-1;w.gateLift=0;}
        return true;
    }
    // Over the sill, on a fixed line like CrossGarden. Whoever stands in the way gets hit instead.
    bool ClimbStep(Walker w,Breach b,float dt,Vector3 player)
    {
        if(w.stagger>0) return true;
        if(w.entryTime>0 && !LureActive)
        {
            var victim=Victim(w,player,ref player);
            if(w.swing>0){ResolveAttack(w,player,dt,victim);return true;}
            if(!victim.Down && !bus.Now.Holds(player) && (player-w.position).sqrMagnitude<1.1f*1.1f)
            {
                BeginAttack(w,player,Vector3.Distance(w.position,player),victim.Perch);
                return true;
            }
        }
        w.swing=0;
        w.entryTime=Mathf.Min(1,w.entryTime+dt*(w.runner?.9f:.55f));
        float along=Mathf.Lerp(GardenSide(b),ClimbEnd,w.entryTime);
        float lift=Mathf.Clamp01(1-Mathf.Abs(along+WallBack(b))/.85f);
        w.vault=lift*(2-lift);
        w.gateLift=w.vault*(SillOf(b)+.065f);
        w.gait=1;
        w.travel+=dt*1.6f;
        w.position=b.point+b.normal*along;
        if(w.entryTime>=1){w.entry=-1;w.entryTime=0;w.vault=w.gateLift=0;}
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
        var tent=WatchView.TentCentre+Vector3.up*.08f;
        var truck=WatchView.TruckFoot+Vector3.up*.08f;
        var face=WatchView.TentTurn;
        var turn=WatchView.TruckTurn;
        preview(tent+face*new Vector3(-1,0,-10),WatchView.TentYaw+6,"KermisTent");
        preview(tent+face*new Vector3(-1.2f,0,-1.8f),WatchView.TentYaw+20,"KermisBar");
        preview(tent,WatchView.TentYaw-90,"KermisExit");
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
        preview(new(-16.35f,.08f,-65.6f),-88,"DeepWater");
        preview(new(-18,.08f,-60),-18,"Pump");
        preview(truck+turn*new Vector3(-.4f,0,6.6f),180+WatchView.TruckYaw,"KomThai");
        var deep=new Vector3(-20,.08f,-66);
        ok &= !HousePaths.WalkerClear(deep);
        ok &= !Physics.Linecast(new(-16,1.4f,-66),deep+Vector3.up*1.32f,1,QueryTriggerInteraction.Ignore);
        ok &= ActivateDefence(0);
        view.Draw(this);
        view.SettleCrossing();
        preview(new(-19,.08f,-54),180,"PumpRunning");
        preview(new(-25,26,-60),0,"KermisPlan");
        ok &= HousePaths.WalkerClear(deep);
        ok &= CheckStream(preview);
        Points=MealPrice-1;
        ok &= !ActivateDefence(3) && Points==MealPrice-1 && !MealPerk;
        Points=MealPrice;
        var mealApproach=Meal+turn*new Vector3(0,-1.5f,.85f);
        paths.Track(new(-8,.08f,-57));
        ok &= HousePaths.WalkerClear(mealApproach) && paths.Connected(mealApproach);
        // The offer has to follow the truck, or the meal cannot be bought at its own counter.
        ok &= DefenceAt(mealApproach)==3;
        preview(truck+turn*new Vector3(-.6f,0,1.9f),180+WatchView.TruckYaw,"MealOffer");
        ok &= ActivateDefence(3) && MealPerk && Points==0;
        Points=MealPrice;
        ok &= !ActivateDefence(3) && Points==MealPrice && DefenceAt(mealApproach)==3;
        Points=0;
        Debug.Log($"Kom Thai meal={ok}");
        // Nobody fits inside the truck or on top of it, and walkers can go all the way round.
        bool shut=true,round=true;
        for(float x=-3.8f;x<=2;x+=.4f)
        for(float z=-2;z<=-.2f;z+=.4f)
        {
            var foot=truck+turn*new Vector3(x,0,z);
            shut &= !HousePaths.WalkerClear(foot);
            for(float y=.08f;y<4;y+=.4f)
                shut &= Physics.CheckCapsule(new(foot.x,y+.35f,foot.z),new(foot.x,y+1.45f,foot.z),.3f,1|1<<4,QueryTriggerInteraction.Ignore);
        }
        foreach(var offset in new Vector3[]{new(-5,0,-1),new(-3,0,-3.5f),new(0,0,-5),new(2,0,-3.5f),new(3.1f,0,-1)})
        {
            var p=truck+turn*offset;
            round &= HousePaths.WalkerClear(p) && paths.Connected(p);
        }
        Debug.Log($"Kom Thai shut={shut} round={round}");
        ok &= shut && round;
        Points=0;
        active.Clear();
        preview(truck+turn*new Vector3(1,0,3),195+WatchView.TruckYaw,"KomThaiCounter");
        preview(truck+turn*new Vector3(0,0,-4),WatchView.TruckYaw,"KomThaiBack");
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
        for(int i=2;i<4;i++)
        {
            var guest=new Walker{position=EntryAt(i),entry=i,age=2,hp=150,slot=i,heading=Windows[i].normal};
            if(i==3){fitted[i]=0;for(int j=0;j<30;j++) EntryStep(guest,1f/60,new(23,.08f,-18));}
            active.Add(guest);
        }
        preview(new(23.1f,.08f,-18.6f),180,"KitchenBreach");
        preview(new(24.4f,.08f,-26.4f),-12,"KitchenOutside");
        active.Clear();
        fitted[3]=3;
        fitted[0]=3;
        var rising=new Walker{position=new(61,.08f,38)};
        RouteArrival(rising,new(60,.08f,50),0);
        ok &= rising.gateLift< -1;
        TestHeal();
        rising.position=new Vector3(9,.08f,42);
        previous=Health;
        for(int i=0;i<120;i++) EntryStep(rising,1f/60,rising.position+Vector3.right*.8f);
        bool swipe=rising.gateLift<0 && Health==previous-ZombieSwipe;
        Debug.Log($"Rising swipe={swipe}");
        ok &= swipe;
        TestHeal();
        Hurt=0;
        for(int i=0;i<50;i++) EntryStep(rising,1f/60,Vector3.zero);
        ok &= rising.gateLift==0;
        bool wasOpen=MillOpen;
        MillOpen=true;
        var climber=new Walker();
        var perch=MillPoint(-4.1f,5.94f,1.8f);
        RouteArrival(climber,perch,0);
        ok &= climber.position.y>5.9f && climber.rise>0 && Vector3.Distance(climber.position,perch)>3;
        MillOpen=wasOpen;
        Debug.Log($"Defence mechanisms={ok}");
        ok &= CheckLateJoin();
        paths.Track(new(1,.08f,-35));
        for(int i=0;i<Windows.Length;i++)
        {
            var b=Windows[i];
            var w=new Walker{position=EntryAt(i),entry=i,heading=b.normal};
            bool clear=HousePaths.WalkerClear(w.position) && paths.Connected(b.point+b.normal*.54f);
            for(int j=0;j<420 && w.entry>=0;j++) EntryStep(w,1f/60,Vector3.zero);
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
        shock-=dt;
        if(shock>0) return;
        shock=ShockEvery;
        bool live=Powered && !Drained;
        if(live && LivePool(player) && Hurt<=0) StrikePlayer(35);
        if(live && squad!=null)
            foreach(var m in squad)
                if(m.survivor!=this && m.survivor.Hurt<=0 && LivePool(m.position)) m.survivor.StrikePlayer(35);
        if(!live) return;
        for(int i=active.Count-1;i>=0;i--)
        {
            var w=active[i];
            if(w.PoseOrigin.y>=1.2f || !LivePool(w.position)) continue;
            w.hp-=180;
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
