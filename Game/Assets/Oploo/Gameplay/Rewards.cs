using UnityEngine;
using System.Collections.Generic;

public sealed partial class NightWatch
{
    public enum Prize { InstaKill, DoublePoints, Nuke, MaxAmmo, Carpenter }
    [System.Serializable]
    public sealed class Pickup
    {
        public Prize kind;
        public Vector3 point;
        public const float Lifetime=26.5f;
        public float life=Lifetime;
    }
    readonly List<Pickup> pickups=new();
    public IReadOnlyList<Pickup> Pickups=>pickups;
    public static readonly string[] PrizeNames={"INSTA-KILL","DOUBLE POINTS","NUKE","MAX AMMO","CARPENTER"};
    public static readonly string[] Brands={"OPLOO ORANJE","MULE KICK","DOUBLE TAP II","DEADSHOT"};
    static readonly string[] Benefits={"Longer, faster sprint","Third weapon","Double bullets, faster fire","Tighter hip fire, less recoil"};
    // Perk-a-cola prices in BO2: Stamin-Up 2000, Mule Kick 4000, Double Tap II 2000,
    // Deadshot Daiquiri 1500.
    public static readonly int[] Prices={2000,4000,2000,1500};
    readonly bool[] perks=new bool[Brands.Length];
    public bool Has(int index)=>perks[index];
    public int PerkCount
    {
        get
        {
            int count=(MaxHealth>PlayerHealth?1:0)+(Ward?1:0)+(Tombstone?1:0)+(MealPerk?1:0);
            foreach(bool owned in perks) if(owned) count++;
            return count;
        }
    }
    int PerkMultiplier=>Mathf.Max(1,PerkCount-2);
    public int PerkCost(int price)=>price*PerkMultiplier;
    public string PerkTitle(string name)=>PerkMultiplier==1?name:
        $"{name} - Perk {PerkCount+1} ({PerkMultiplier}x price)";
    static string PerkReceipt(int number,int cost)=>$"Perk {number} ({number-3}x price)   /   {cost:N0} pts";
    bool PayPerk(string name,int price,string benefit)
    {
        if(Cooking || MeleeTime>0) return false;
        int cost=PerkCost(price);
        if(Points<cost) return Notify($"Need {cost-Points} more points");
        Points-=cost;
        drinkLeft=DrinkSeconds;
        LowerWeapon(DrinkSeconds);
        Reload=buffer=aimHold=0;
        burst=0;
        if(PerkMultiplier==1) return Notify(name+"   /   "+benefit,true);
        return Notify(name+"   /   "+PerkReceipt(PerkCount+1,cost),true,cost);
    }

    public float Instant {get;private set;}
    public float Double {get;private set;}
    float recovery,healing,fullTime;
    public float HealthAlpha=>Health<MaxHealth?1:Mathf.Clamp01((1.75f-fullTime)/.75f);

    void Damage(int amount)
    {
        NoteHarm(amount);
        if(amount>0 && giant.Fighting) giantHurt=true;
        Health=Mathf.Max(0,Health-amount);
        recovery=healing=fullTime=0;
        Hurt=1.1f;
    }

    // BO2: 100 health (250 with Juggernog); regeneration starts 2.4 seconds after the last hit,
    // 5 seconds while at 50 health or less, and refills in half a second. Quick Revive cuts
    // the wait by a quarter.
    public const float RegenDelay=2.4f,LowRegenDelay=5f;
    void Recover(float dt)
    {
        if(Health==MaxHealth){fullTime=Mathf.Min(2,fullTime+dt);return;}
        if(Health<=0) return;
        recovery+=dt;
        float delay=Health<=50?LowRegenDelay:RegenDelay;
        if(Ward) delay*=.75f;
        if(Swift) delay*=.6f;
        if(recovery<=delay) return;
        healing+=Mathf.Min(dt,recovery-delay)*MaxHealth*2f;
        int gain=Mathf.FloorToInt(healing);
        healing-=gain;
        Health=Mathf.Min(MaxHealth,Health+gain);
    }
    NightWatch dropHost;
    int rolls,boxUse,roundDrops,dropIncrement;
    bool firstBox=true;
    float dropThreshold,dropScore;
    bool dropReady;
    readonly List<Prize> bag=new();
    // BO2 (_zm_powerups): a drop is armed once the earned score passes a threshold
    // that starts at 2500 per player and grows 14% with every drop.
    public int Total {get;private set;}
    public Site ActiveBox {get;private set;}
    public string BoxName=>ActiveBox switch {Site.GardenBox=>"Garden",Site.GraveBox=>"Graveyard",Site.StreetBox=>"Grotestraat",Site.SchoolBox=>"School yard",Site.MeadowBox=>"Meadow",Site.GarageBox=>"Garage Joosten",_=>"De Korenbloem"};
    void ResetRewards()
    {
        pickups.Clear();
        bag.Clear();
        System.Array.Clear(perks,0,perks.Length);
        Instant=Double=recovery=healing=0;
        fullTime=2;
        dropHost=null;
        roundDrops=0;
        Total=0;
        dropIncrement=2000;
        dropScore=0;
        dropThreshold=2500;
        dropReady=false;
        ActiveBox=Site.GardenBox;
        galleryRound=0;
        rolls=boxUse=0;
        firstBox=true;
    }
    void CloseRoll()
    {
        OfferTime=0;
    }
    // BO2 teddy bear: the starting box moves after eight rolls, every other
    // location never before the fourth and then 15 / 30 / 50 percent.
    bool TeddyRoll()
    {
        if(firstBox) return boxUse>=8;
        if(boxUse<4) return false;
        double chance=boxUse<=7?.15:boxUse<=12?.3:.5;
        return loot.NextDouble()<chance;
    }
    void RelocateBox()
    {
        var options=new List<Site>{Site.GardenBox};
        if(StreetOpen) options.Add(Site.StreetBox);
        if(ChurchOpen) options.Add(Site.GraveBox);
        if(MillOpen)
        {
            options.Add(Site.MillBox);
            // Far out, by bus or on foot, so only once the village itself is known.
            if(Round>=5 && WatchView.SchoolRoute.Ready){options.Add(Site.SchoolBox);options.Add(Site.GarageBox);}
        }
        if(giant.Open) options.Add(Site.MeadowBox);
        options.Remove(ActiveBox);
        if(options.Count==0) return;
        ActiveBox=options[loot.Next(options.Count)];
        rolls=boxUse=0;
        Notify("Teddy bear   /   Weapon box moved to "+BoxName);
    }
    public string PerkPrompt(Site site,string key)
    {
        int i=site-Site.Oranje;
        if(Has(i)) return Brands[i]+"   /   "+Benefits[i]+"   \u2713";
        return $"{PerkTitle(Brands[i])}   /   {Benefits[i]}   /   [{key}] {PerkCost(Prices[i])} pts";
    }
    bool BuyPerk(Site site)
    {
        int i=site-Site.Oranje;
        if(perks[i]) return false;
        if(!PayPerk(Brands[i],Prices[i],Benefits[i])) return false;
        perks[i]=true;
        return true;
    }
    static readonly Vector2[] Ring={
        new(1,0),new(.71f,.71f),new(0,1),new(-.71f,.71f),
        new(-1,0),new(-.71f,-.71f),new(0,-1),new(.71f,-.71f)
    };
    // Layer 3 carries the view's own blockers (gates, machines, the sealed church pockets),
    // so a drop must clear both layers to be walkable.
    static bool Ground(Vector3 p)=>
        !Physics.CheckCapsule(p+Vector3.up*.39f,p+Vector3.up*1.39f,.31f,1|1<<3);
    bool Reachable(Vector3 p)=>Ground(p) && paths.Connected(p);
    // A pickup only lands on ground the player can walk to right now, so it cannot
    // appear behind a locked gate or barrier, inside a building or a station.
    bool Landing(Vector3 from,out Vector3 point)
    {
        if(Reachable(from)){point=from;return true;}
        foreach(float radius in new[]{.45f,.9f,1.5f,2.2f})
            foreach(var dir in Ring)
            {
                var flat=new Vector3(from.x+dir.x*radius,.08f,from.z+dir.y*radius);
                foreach(var candidate in from.y>.3f
                    ? new[]{flat,new Vector3(flat.x,from.y,flat.z)}
                    : new[]{flat})
                    if(Reachable(candidate)){point=candidate;return true;}
            }
        point=from;
        return false;
    }
    // Fuzz harness probes (`-oplooFuzz`): the placement predicate read-only, plus the same
    // arm-then-drop call VerifyRewards makes.
    internal bool FuzzReachable(Vector3 p)=>Reachable(p);
    internal bool FuzzLanding(Vector3 from,out Vector3 point)=>Landing(from,out point);
    internal bool FuzzDrop(Vector3 position,bool armed)
    {
        int before=pickups.Count;
        if(armed) dropReady=true;
        Drop(position);
        return pickups.Count>before;
    }
    // BO2 hands out at most four drops a round and cycles all kinds before a repeat.
    Prize NextPrize()
    {
        if(bag.Count==0)
        {
            for(int i=0;i<PrizeNames.Length;i++) bag.Add((Prize)i);
            for(int i=bag.Count-1;i>0;i--)
            {
                int j=loot.Next(i+1);
                (bag[i],bag[j])=(bag[j],bag[i]);
            }
        }
        var pick=bag[0];
        bag.RemoveAt(0);
        return pick;
    }
    void Drop(Vector3 position)
    {
        // T6: a sparrow round rolls no random drops; the last sparrow down leaves the Max Ammo.
        if(SparrowRound) return;
        // Guest kills use the same budget and prize cycle as the host.
        if(dropHost!=null && dropHost!=this)
        {
            dropHost.Drop(position);
            return;
        }
        if(roundDrops>=(Players>1?3:4)) return;
        // Offset the extra kills in a larger wave. Earned drops ignore this roll.
        bool lucky=loot.Next(100*Mathf.Max(1,Players))<3;
        if(!lucky && !dropReady) return;
        // Failing to find walkable ground keeps the flag armed for the next kill.
        if(!Landing(position,out var point)) return;
        dropReady=false;
        roundDrops++;
        pickups.Add(new Pickup{point=point,kind=NextPrize()});
    }
    // All five targets of the gallery down at once: the stall still pays out, once a round and on mill power.
    int galleryRound;
    internal void GalleryPrize(Vector3 counter)
    {
        var host=dropHost??this;
        if(host!=this){host.GalleryPrize(counter);return;}
        if(!Powered || Versus || SparrowRound || galleryRound==Round || !Landing(counter,out var point)) return;
        galleryRound=Round;
        pickups.Add(new Pickup{point=point,kind=NextPrize()});
        Notify("Shooting gallery   /   All five down");
    }
    // Every point earned feeds the drop threshold as well as the wallet.
    void Earn(int amount,string label)
    {
        NoteAward(amount,label);
        Points+=amount;
        Total+=amount;
        stats.earned=Total;
        var host=dropHost??this;
        host.dropScore+=amount/(float)Mathf.Max(1,host.Players);
        if(host.dropScore<=host.dropThreshold) return;
        host.ArmDrop();
    }
    void ArmDrop()
    {
        dropIncrement=Mathf.RoundToInt(dropIncrement*1.14f);
        dropThreshold=dropScore+dropIncrement;
        dropReady=true;
    }
    void RefillAll()
    {
        Frags=MaxFrags;Lures=MaxLures;
        Ammo=Capacity;Reserve=Gear.ReserveCount(Current,Packed,Capacity);
        Reload=0;
        if(third.gun!=null){third.ammo=ThirdCapacity;third.stock=Gear.ReserveCount(third.gun,third.packed,third.ammo);}
        if(Spare!=null){stored=SpareCapacity;stock=Gear.ReserveCount(Spare,SparePacked,stored);}
    }
    void TickRewards(float dt,Vector3 player)
    {
        Instant=Mathf.Max(0,Instant-dt);
        Double=Mathf.Max(0,Double-dt);
        Recover(dt);
        for(int i=pickups.Count-1;i>=0;i--)
        {
            var p=pickups[i];
            p.life-=dt;
            if(p.life<=0){pickups.RemoveAt(i);continue;}
            bool reached=!Down && (player-p.point).sqrMagnitude<=1.55f && !Physics.Linecast(player+Vector3.up,p.point+Vector3.up,1);
            if(!reached && squad!=null)
                foreach(var m in squad)
                    if(!m.survivor.Down && (m.position-p.point).sqrMagnitude<=1.55f && !Physics.Linecast(m.position+Vector3.up,p.point+Vector3.up,1))
                    {reached=true;break;}
            if(!reached) continue;
            pickups.RemoveAt(i);
            switch(p.kind)
            {
                case Prize.InstaKill:Instant=30;break;
                case Prize.DoublePoints:Double=30;break;
                case Prize.Nuke:
                    foreach(var enemy in active){if(enemy.sparrow) SparrowDown(enemy);enemy.swing=0;fallen.Add(enemy);}
                    Cleared+=active.Count;
                    active.Clear();
                    if(squad!=null) foreach(var m in squad) if(m.survivor!=this) m.survivor.Earn(400,"NUKE");
                    NoteAward(400,"NUKE");
                    Points+=400;
                    Total+=400;
                    stats.earned=Total;
                    break;
                case Prize.Carpenter: RestoreBoards();break;
                case Prize.MaxAmmo:
                    if(squad==null) RefillAll();
                    else foreach(var m in squad) m.survivor.RefillAll();
                    break;
            }
            Notify(PrizeNames[(int)p.kind]);
            if(squad!=null) foreach(var mate in squad)
                if(mate.survivor!=this) mate.survivor.Notify(PrizeNames[(int)p.kind]);
        }
    }

    internal bool VerifyRewards(System.Action<Vector3,float,string> shot)
    {
        Reset();
        MaxHealth=FieldKitHealth;
        Revives=1;
        Tombstone=MealPerk=true;
        bool prices=PerkCount==4;
        for(int i=0;i<Prices.Length;i++)
        {
            int cost=Prices[i]*(i+2);
            Points=cost-1;
            prices &= !BuyPerk(Site.Oranje+i) && Points==cost-1;
            Points=cost;
            prices &= BuyPerk(Site.Oranje+i) && Points==0 && PerkCount==5+i && perkPaid==cost;
        }
        Debug.Log($"Perk pricing through eight drinks={prices}");
        Reset();
        bool UseAt(Site site,Vector3 p)=>Use(site,p,(Sites[(int)site]-p-Vector3.up*1.52f).normalized,false);
        var p=MachineApproach(Site.Oranje);
        bool ok=prices && !UseAt(Site.Oranje,p);
        StairsOpen=true;
        Points=20000;
        pending=0;
        State=Phase.Break;
        Timer=5;
        Tick(.02f,p,Vector3.up,true);
        bool transition=Shots==1 && Ammo==Capacity-1 && State==Phase.Break;
        Tick(.02f,p,Vector3.up,false,true);
        transition &= Reload>0 && Timer<5;
        Sprinting=true;
        ReloadTick(.1f,false,false);
        Sprinting=false;
        transition &= Reload==0 && Ammo==Capacity-1;
        ReloadTick(.01f,true,false);
        for(int i=0;i<100;i++) Tick(.016f,p,Vector3.up,false);
        transition &= Ammo==Capacity && Reserve==Gear.ReserveCount(Current,false,Capacity)-1 && State==Phase.Break;
        shot(p,90,"Oranje");
        ok &= UseAt(Site.Oranje,p) && !UseAt(Site.Oranje,p) && Has(0);
        shot(p,90,"PerkPurchase");
        int shotsBefore=Shots,fragsBefore=Frags;
        bool locked=Drinking;
        for(int i=0;i<18;i++)
        {
            EquipmentInput(true,true,true,p,Vector3.forward);
            Tick(.1f,p,Vector3.forward,true,true,true,true,true,true);
            locked &= Drinking && Shots==shotsBefore && Reload==0 && MeleeTime==0 &&
                aimHold==0 && !Cooking && Frags==fragsBefore && !Swap();
        }
        Tick(.1f,p,Vector3.forward,false);
        ok &= locked && !Drinking;
        Debug.Log($"Perk action lock={locked} released={!Drinking}");
        var front=new Vector3(11.45f,.1f,-18.77f);
        int before=Points;
        shot(front,-90,"LockedPorch");
        ok &= UseAt(Site.Porch,front) && StreetOpen && !UseAt(Site.Porch,front) && Points==before-StreetCost;
        shot(front,-90,"PurchasedPorch");
        var garden=new Vector3(35.6f,.08f,-18.4f);
        int count=8;
        for(int i=0;i<count;i++)
        {
            if(ActiveBox!=Site.GardenBox) break;
            ok &= UseAt(Site.GardenBox,garden);
            TickSites(4.6f);
            if(ActiveBox==Site.GardenBox) ok &= UseAt(Site.GardenBox,garden);
        }
        bool relocated=ActiveBox==Site.StreetBox && !UseAt(Site.GardenBox,garden);
        shot(new(5,.08f,-21),12,"MovingBox");
        MillOpen=ChurchOpen=true;
        bool west=UseAt(Site.Mout,MachineApproach(Site.Mout));
        bool north=UseAt(Site.Deadshot,MachineApproach(Site.Deadshot));
        bool perksPassed=west && north && Has(1) && Has(3) && !Has(2);
        Debug.Log($"Perks oranje={Has(0)} mill={west} street={north} transition={transition} box moved={relocated} rolls={count}");
        var here=new Vector3(14,.08f,-18.5f);
        dropReady=true;
        Drop(here+Vector3.right*3);
        bool landed=pickups.Count==1 && Reachable(pickups[0].point);
        // A kill on a station footprint must not leave the pickup inside it.
        dropReady=true;
        Drop(Sites[(int)Site.GardenBox]);
        landed &= pickups.Count==2 && Reachable(pickups[1].point) &&
            (pickups[1].point-Sites[(int)Site.GardenBox]).sqrMagnitude>.25f;
        Debug.Log($"Drops walkable={landed} count={pickups.Count}");
        ok &= landed;
        shot(here,90,"Pickup");
        pickups.Clear();
        foreach(Prize prize in System.Enum.GetValues(typeof(Prize)))
            pickups.Add(new Pickup{kind=prize,point=here});
        Ammo=1;
        active.Add(new Walker{position=here+Vector3.forward*3});
        int score=Points;
        TickRewards(.01f,here);
        bool collected=Frags==2 && Lures==1 && Double>0 && Instant>0 && Ammo==Capacity && active.Count==0 && Points==score+400 && Award==400 && KillLabel=="NUKE" && pickups.Count==0;
        TickSites(3);
        ok &= NameTime==0;
        Debug.Log($"Drops collected={collected} gear fade={NameTime} purchases={ok}");
        Reset();
        Players=2;
        var guest=Partner();
        guest.dropHost=this;
        paths.Track(here);
        ok &= Landing(here,out _);
        guest.Earn(2500,"HIT");
        ok &= !dropReady;
        Earn(2502,"HIT");
        ok &= dropReady;
        for(int i=0;i<5;i++)
        {
            dropReady=true;
            (i%2==0?guest:this).Drop(here);
        }
        ok &= pickups.Count==3 && guest.pickups.Count==0;
        Debug.Log($"Shared drops={pickups.Count} guest={guest.pickups.Count} passed={ok}");
        Players=1;
        Reset();
        // 100 health: 2.4 second wait, 5 seconds under 50, then a half-second refill.
        bool regen=HealthAlpha==0 && MaxHealth==PlayerHealth;
        Damage(40);
        Recover(RegenDelay-.05f);
        regen &= Health==60 && HealthAlpha==1;
        Recover(.5f);
        regen &= Health==100 && HealthAlpha==1;
        Damage(70);
        Recover(LowRegenDelay-.05f);
        regen &= Health==30;
        Recover(.6f);
        regen &= Health==100 && HealthAlpha==1;
        Recover(1.4f);
        regen &= HealthAlpha>0 && HealthAlpha<1;
        Recover(.5f);
        regen &= HealthAlpha==0;
        Debug.Log($"Regeneration and HUD fade={regen}");
        Reset();
        return regen && ok && transition && relocated && perksPassed && collected && !Has(0) && !Has(1) && !Has(2) &&
            !Has(3) && ActiveBox==Site.GardenBox && Instant==0 && Double==0;
    }
}
