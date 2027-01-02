using UnityEngine;

public sealed partial class NightWatch
{
    public enum Site { Porch, Gate, Cabinet, Mill, Power, Church, Shortcut, Shrine, HouseWall, MillWall, ChoirWall, UpperWall, BikeShopWall, HallWall, GardenBox, GraveBox, StreetBox, MillBox, SchoolBox, MeadowBox, GarageBox, Oranje, Mout, DoubleTap, Deadshot, Pack, Stairs, Bell, None }
    public static readonly Vector3 SurveyChurch=new(29.9f,0,143.02f);
    public static readonly Vector3 ChurchOrigin=SurveyChurch+CompactVillage.Shift;
    public static readonly Vector3 Nave=new Vector3(.936f,0,.352f).normalized;
    public static readonly Vector3 Aisle=Vector3.Cross(Nave,Vector3.up);
    public static Vector3 ChurchPoint(float x,float y,float z)=>ChurchOrigin+x*Nave+y*Vector3.up+z*Aisle;
    // BO2 prices: doors and debris 750 to 3000, Quick Revive 500 solo.
    public const int ChurchCost=1500,ShortcutCost=750,ShrineCost=500,ReviveCharges=3;
    public int RevivePurchases {get;private set;}
    // Solo sells three rescues a run. In a squad it is a normal perk: lost on a down, bought again.
    public bool ReviveSoldOut=>!InSquad && RevivePurchases>=ReviveCharges;
    public int Revives {get;private set;}
    public bool Ward=>Revives>0;
    public const int UnlimitedPoints=999999;
    public bool ShortcutOpen {get;private set;}
    public bool ChurchOpen {get;private set;}
    public static readonly Vector3 HallFront=new Vector3(.982f,0,-.19f).normalized;
    public static readonly Vector3 SurveyHall=new(.94f,0,162.88f);
    public static Vector3 HallPoint(float x,float y,float depth)=>SurveyHall+CompactVillage.Shift+
        Vector3.Cross(Vector3.up,HallFront)*x+Vector3.up*y+HallFront*depth;
    internal static bool InsideHall(Vector3 point)
    {
        if(point.y>=3.8f) return false;
        var delta=point-SurveyHall;
        if(point.z<107) delta-=CompactVillage.Shift;
        float depth=Vector3.Dot(delta,HallFront);
        return depth> -5.6f && depth<.1f && Mathf.Abs(Vector3.Dot(delta,Vector3.Cross(Vector3.up,HallFront)))<6.85f;
    }
    public static readonly Vector3[] Sites={
        new(9.43f,1.35f,-18.77f),new(39.4f,1.35f,-27.48f),
        new(9.08f,1.26f,-13.75f),new(1,1.25f,-37.15f),MillPoint(0,1.35f,3.2f),
        new(1,1.3f,-12.85f),new(54,1.25f,48.5f),WatchView.SchoolRoute.Along(131.65f,14.03f)+Vector3.up*1.25f,
        new(18.86f,1.55f,-22.9f),MillPoint(3.43f,1.56f,0),ChurchPoint(9.2f,1.38f,4.78f),new(10.7f,4.68f,-22.85f),
        WatchView.SchoolRoute.Along(36.85f,-7.35f)+Vector3.up*1.55f,HallPoint(4.3f,1.70f,-5.34f),
        new(35.6f,1.18f,-16),new(74.3f,1.18f,43),new(6.6f,1.18f,-13.6f),new(-24,1.18f,-49),
        new(-141.4f,1.18f,-109.9f),new(12.2f,1.18f,-144.3f),
        // In the back corner of the garage on the Vloetweg, beside the work bench.
        WatchView.SchoolRoute.Along(101,17)+Quaternion.Euler(0,GarageYaw,0)*new Vector3(-3.5f,1.15f,8.27f),
        new(18.32f,4.39f,-19.6f),MillPoint(2.12f,1.26f,2.12f),
        new(-3.05f,1.26f,-30),new(5.5f,1.26f,8),HallPoint(0,1.35f,-4.75f),
        new(Upstairs.StairFoot,1.22f,Upstairs.StairZ),
        // The rope of the bell in the choir loft.
        ChurchPoint(-.8f,6.75f,-.35f)
    };
    public const Site LastBox=Site.GarageBox;
    public static bool IsBox(Site site)=>site>=Site.GardenBox && site<=LastBox;
    // The side of a weapon box that opens: south, unless there is a wall or a slope behind you then.
    public static float BoxYaw(Site site)=>site switch {Site.GraveBox=>90,Site.SchoolBox or Site.MeadowBox=>180,Site.GarageBox=>GarageYaw,_=>0};
    const float GarageYaw=143.13f;
    public static readonly Quaternion MillRotation=Quaternion.Euler(0,-71,0);
    public static readonly Quaternion PackRotation=Quaternion.LookRotation(-HallFront);
    // The back door of the mill, seen from the middle of its floor.
    public static readonly Quaternion MillBackDoor=MillRotation*Quaternion.Euler(0,315,0);
    public static Vector3 MillPoint(float x,float y,float z)
        =>new Vector3(-42.35f,0,-58.1f)+Quaternion.Euler(0,-71,0)*new Vector3(x,y,z);
    // Direction from the service panel towards its supporting wall.
    public static Vector3 MachineBack(Site site)=>site switch {
        Site.Shrine=>Quaternion.Euler(0,143.13f,0)*Vector3.forward,
        Site.Cabinet or Site.Oranje=>Vector3.right,
        Site.Pack=>-HallFront,
        Site.DoubleTap=>Vector3.left,
        Site.Deadshot=>Vector3.right,
        Site.Mout=>MillRotation*new Vector3(1,0,1).normalized,
        _=>Vector3.forward
    };
    public static Vector3 MachineApproach(Site site)=>Sites[(int)site]-MachineBack(site)*1.5f-Vector3.up*1.18f;
    // Where a buyer stands: on the ground, or on the second floor of the house.
    internal static float FloorAt(Site site)=>site==Site.Bell?5.46f:Sites[(int)site].y>3?Upstairs.Level:.08f;
    public const int MillCost=1000;
    public bool MillOpen {get;private set;}
    public bool Powered {get;private set;}
    public const int StreetCost=750, CabinetCost=2500, FieldKitHealth=250;
    public const int StairCost=750;
    // One pull at the rope calls everything that walks to the nave for ten seconds. Then the bell hangs still for three rounds.
    public const int BellCost=500,BellRest=3;
    const float BellTime=10;
    static readonly Vector3 BellCall=ChurchPoint(10.4f,.15f,0);
    internal static bool AtBell(Vector3 point)=>(point-BellCall).sqrMagnitude<.3f;
    int bellRound;
    internal int BellRound=>dropHost==null?bellRound:dropHost.bellRound;
    bool RingBell()
    {
        var home=dropHost??this;
        if(Round<home.bellRound) return Notify($"The bell rests until round {home.bellRound}");
        if(lure.active) return Notify("The mussenvoer still lies there");
        if(Points<BellCost) return Notify($"Need {BellCost-Points} more points");
        Points-=BellCost;
        home.bellRound=Round+BellRest;
        // It works like mussenvoer: the whole squad and every guest already know how to follow that.
        lure.active=lure.landed=true;
        lure.eaten=false;
        lure.food=1;
        lure.fuse=BellTime;
        lure.position=BellCall;
        lure.velocity=Vector3.zero;
        return Notify("The bell calls them to the church",true);
    }
    public bool StairsOpen {get;private set;}
    public bool StreetOpen {get;private set;}
    public int MaxHealth {get;private set;}
    public string Message {get;private set;}
    public float MessageLeft {get;private set;}
    public float ReloadDuration {get;private set;}
    readonly int[] boards=new int[2];
    readonly float[] brokenAt=new float[2];
    readonly System.Random loot=new();
    float elapsed,repairAt;
    public int Boards(int i)=>boards[i];

    void ResetSites()
    {
        StairsOpen=StreetOpen=MillOpen=Powered=false;
        ChurchOpen=ShortcutOpen=false;
        RevivePurchases=Revives=bellRound=0;
        MaxHealth=PlayerHealth;
        ReloadDuration=Current.ReloadTime(Packed);
        elapsed=repairAt=MessageLeft=0;
        perkPaid=0;
        Message="";
        for(int i=0;i<2;i++){boards[i]=0;brokenAt[i]=0;}
    }

    void TickSites(float dt)
    {
        elapsed+=dt;
        NameTime=Mathf.Max(0,NameTime-dt);
        if(OfferTime>0 && (OfferTime-=dt)<=0) CloseRoll();
        MessageLeft=Mathf.Max(0,MessageLeft-dt);
        TickPress(dt);
    }

    bool WallOpen(Site site)=>site switch {
        Site.UpperWall=>StairsOpen,
        Site.BikeShopWall=>MillOpen,
        Site.MillWall=>MillOpen,
        Site.ChoirWall or Site.HallWall=>ChurchOpen,
        _=>true
    };

    public Site Nearby(Vector3 player,Vector3 direction)
    {
        // The shops are closed when players fight each other.
        if(Versus) return Site.None;
        var eye=player+Vector3.up*1.52f;
        // Prompts are read from the flat view direction: looking down at a low machine or
        // glancing to the side of a door you are standing at must not drop the prompt. The
        // cone opens up as you get closer (~100 degrees within 1.2 m, ~70 at the 2.6 m limit).
        var look=new Vector3(direction.x,0,direction.z);
        if(look.sqrMagnitude>.0001f) look.Normalize();
        // The mill switch, wall gun and drink machine share an interaction radius.
        Site selected=Site.None;
        float best=float.NegativeInfinity;
        for(int i=StreetOpen?2:0;i<Sites.Length;i++)
        {
            if(i==(int)Site.Stairs && StairsOpen) continue;
            if(!StairsOpen && i==(int)Site.Oranje) continue;
            if(i==(int)Site.Mill && (!StreetOpen || MillOpen)) continue;
            if(i==(int)Site.Power && !MillOpen) continue;
            if(i==(int)Site.Church && (!StreetOpen || ChurchOpen)) continue;
            if(i==(int)Site.Shortcut && (!ChurchOpen || ShortcutOpen)) continue;
            if(i==(int)Site.Shrine && !StreetOpen) continue;
            if(i>=(int)Site.HouseWall && i<=(int)Site.HallWall && !WallOpen((Site)i)) continue;
            if((i==(int)Site.GraveBox || i==(int)Site.Bell) && !ChurchOpen) continue;
            if(i>=(int)Site.GardenBox && i<=(int)LastBox && i!=(int)ActiveBox) continue;
            if(i==(int)Site.Mout && !MillOpen) continue;
            if(i==(int)Site.Deadshot && !ChurchOpen) continue;
            if((i==(int)Site.DoubleTap || i==(int)Site.Cabinet) && !StreetOpen) continue;
            if((i==(int)Site.Cabinet || i==(int)Site.Shrine || i>=(int)Site.Oranje && i<=(int)Site.Deadshot)
                && Vector3.Dot(Sites[i]-eye,MachineBack((Site)i))<.1f) continue;
            if(i==(int)Site.Pack && (!Powered || !ChurchOpen)) continue;
            var d=Sites[i]-eye;
            if(d.sqrMagnitude>6.76f) continue;
            var flat=new Vector3(d.x,0,d.z);
            float facing=flat.sqrMagnitude>.0025f?Vector3.Dot(look,flat/flat.magnitude):1f;
            if(facing<Mathf.Lerp(-.2f,.36f,Mathf.InverseLerp(1.2f,2.6f,Mathf.Sqrt(d.sqrMagnitude)))) continue;
            float score=facing-.025f*d.sqrMagnitude;
            if(score<=best || Physics.Linecast(eye,Sites[i],1)) continue;
            best=score;
            selected=(Site)i;
        }
        return selected;
    }

    int perkPaid;
    bool Notify(string text,bool success=false,int paidForPerk=0)
    {
        perkPaid=paidForPerk;
        Message=text;
        MessageLeft=1.6f;
        return success;
    }

    public bool Use(Site site,Vector3 player,Vector3 direction,bool repair=false)
    {
        if(Finished || site==Site.None || Nearby(player,direction)!=site) return false;
        if(repair && site!=Site.Porch && site!=Site.Gate) return false;
        if(site==Site.Pack) return BuyPack();
        if(site==Site.Bell) return RingBell();
        if(site>=Site.Oranje && site<=Site.Deadshot) return BuyPerk(site);
        if(site>=Site.HouseWall && site<=LastBox) return BuyGear(site);
        int cost;
        switch(site)
        {
            case Site.Porch: case Site.Gate:
                if(repair)
                {
                    int i=(int)site;
                    if(boards[i]>=3 || elapsed<repairAt) return false;
                    if(boards[i]++==0) brokenAt[i]=0;
                    repairAt=elapsed+.55f;
                    return RepairAward();
                }
                cost=StreetCost;
                break;
            case Site.Stairs: cost=StairCost; break;
            case Site.Church:
                cost=ChurchCost;
                break;
            case Site.Shortcut:
                cost=ShortcutCost;
                break;
            case Site.Shrine:
                if(Ward || ReviveSoldOut) return false;
                if(!PayPerk("Quick Revive",ShrineCost,"One rescue ready")) return false;
                RevivePurchases++;
                Revives=1;
                return true;
            case Site.Mill:
                cost=MillCost;
                break;
            case Site.Power:
                if(Powered) return false;
                Powered=true;
                return Notify("Power restored   /   Pack-a-Punch at De Oude Heerlijkheid",true);
            case Site.Cabinet:
                if(MaxHealth>PlayerHealth) return false;
                if(!PayPerk("Juggernog",CabinetCost,"250 health")) return false;
                Health=MaxHealth=FieldKitHealth;
                return true;
            default:return false;
        }
        if(Points<cost) return Notify($"Need {cost-Points} more points");
        Points-=cost;
        if(site==Site.Stairs)
        {
            StairsOpen=true;
            return Notify("House   /   Upstairs open",true);
        }
        if(site==Site.Church || site==Site.Shortcut)
        {
            ChurchOpen=true;
            ShortcutOpen=site==Site.Shortcut;
            paths.SetNorth(true,ShortcutOpen);
            return Notify(ShortcutOpen?"Churchyard shortcut open":"Sint Matthias   /   North road open",true);
        }
        if(site==Site.Mill)
        {
            MillOpen=true;
            paths.SetMill(true);
            return Notify("De Korenbloem   /   Restore power inside",true);
        }
        OpenStreet();
        return true;
    }

    void OpenStreet()
    {
        boards[0]=boards[1]=0;
        StreetOpen=true;
        Notify("Grotestraat   /   Both exits open",true);
    }

    // The broken corner is a second way out. Unlock the street for the whole squad
    // once someone clears the floor, including a guest who jumps between snapshots.
    void CheckHouseDrop(Vector3 player)
    {
        if(StreetOpen || !StairsOpen) return;
        static bool Outside(Vector3 p)=>p.x<Upstairs.OuterWest && p.z<Upstairs.BreakNorth+1 && p.z>Upstairs.South-2;
        if(Outside(player)){OpenStreet();return;}
        if(squad==null) return;
        foreach(var member in squad)
            if(!member.survivor.Out && Outside(member.position)){OpenStreet();return;}
    }



    bool AtBoards(Walker enemy,float dt)
    {
        if(StreetOpen) return false;
        for(int i=0;i<2;i++)
        {
            if(boards[i]==0) continue;
            var d=enemy.position-Sites[i];
            if(i==0 ? d.x>0 || d.x<-.97f || Mathf.Abs(d.z)>.78f :
                      d.z>0 || d.z<-.96f || Mathf.Abs(d.x)>1.05f) continue;
            if(enemy.swing<=0) enemy.swing=.84f;
            enemy.swing=Mathf.Max(0,enemy.swing-dt);
            if(brokenAt[i]==0) brokenAt[i]=elapsed+1.6f;
            if(elapsed>=brokenAt[i])
            {
                boards[i]--;
                brokenAt[i]=elapsed+1.6f;
            }
            return true;
        }
        return false;
    }

    void BeginReload()
    {
        if(HandsEmpty) return;
        if(Rules.NoReloads){FeedMagazine();return;}
        if(MeleeTime>0) return;
        // Each gun brings its own reload time; Kip Sate Speciaal halves it.
        Reload=ReloadDuration=(Ammo==0?Empty[GunIndex]:Current.ReloadTime(Packed))*(MealPerk?.5f:1f);
    }
}