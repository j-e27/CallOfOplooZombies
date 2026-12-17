using UnityEngine;
using System.Collections.Generic;

public sealed partial class NightWatch
{
    public enum Prize { InstaKill, DoublePoints, Nuke, MaxAmmo }
    public sealed class Pickup
    {
        public Prize kind;
        public Vector3 point;
        public float life=18;
    }
    readonly List<Pickup> pickups=new();
    public IReadOnlyList<Pickup> Pickups=>pickups;
    public static readonly string[] PrizeNames={"INSTA-KILL","DOUBLE POINTS","NUKE","MAX AMMO"};
    public static readonly string[] Brands={"OPLOO ORANJE","MOLEN MOUT","MATTHIAS MINT"};
    static readonly string[] Benefits={"Sprint +20%","Fast reload","Recover 2s sooner"};
    static readonly int[] Prices={500,750,1100};
    readonly bool[] perks=new bool[3];
    public bool Has(int index)=>perks[index];
    public float Instant {get;private set;}
    public float Double {get;private set;}
    float recovery,healing,fullTime;
    public float HealthAlpha=>Health<MaxHealth?1:Mathf.Clamp01((1.75f-fullTime)/.75f);

    void Damage(int amount)
    {
        Health=Mathf.Max(0,Health-amount);
        recovery=healing=fullTime=0;
        Hurt=1.1f;
    }

    void Recover(float dt)
    {
        if(Health==MaxHealth){fullTime=Mathf.Min(2,fullTime+dt);return;}
        if(Health<=0) return;
        recovery+=dt;
        float delay=Has(2)?2:4;
        if(recovery<=delay) return;
        healing+=Mathf.Min(dt,recovery-delay)*MaxHealth/1.5f;
        int gain=Mathf.FloorToInt(healing);
        healing-=gain;
        Health=Mathf.Min(MaxHealth,Health+gain);
    }
    int nextDrop,rolls,moveAfter;
    public Site ActiveBox {get;private set;}
    public string BoxName=>ActiveBox switch {Site.GardenBox=>"Garden",Site.GraveBox=>"Graveyard",Site.StreetBox=>"Grotestraat",_=>"De Korenbloem"};
    public int MovesIn=>moveAfter-rolls;
    void ResetRewards()
    {
        pickups.Clear();
        System.Array.Clear(perks,0,3);
        Instant=Double=recovery=healing=0;
        fullTime=2;
        nextDrop=loot.Next(4,9);
        ActiveBox=Site.GardenBox;
        rolls=0;
        moveAfter=loot.Next(3,6);
    }
    void CloseRoll()
    {
        OfferTime=0;
        if(rolls<moveAfter) return;
        var options=new List<Site>{Site.GardenBox};
        if(StreetOpen) options.Add(Site.StreetBox);
        if(ChurchOpen) options.Add(Site.GraveBox);
        if(MillOpen) options.Add(Site.MillBox);
        options.Remove(ActiveBox);
        if(options.Count==0) return;
        ActiveBox=options[loot.Next(options.Count)];
        rolls=0;
        moveAfter=loot.Next(3,6);
        Notify("Weapon box moved   /   "+BoxName);
    }
    public string PerkPrompt(Site site,string key)
    {
        int i=site-Site.Oranje;
        return Brands[i]+"   /   "+Benefits[i]+(Has(i)?"   ✓":$"   /   [{key}] {Prices[i]} pts");
    }
    bool BuyPerk(Site site)
    {
        int i=site-Site.Oranje;
        if(perks[i]) return false;
        if(Points<Prices[i]) return Notify($"Need {Prices[i]-Points} more points");
        Points-=Prices[i];
        perks[i]=true;
        return Notify(Brands[i]+"   /   "+Benefits[i],true);
    }
    void Drop(Vector3 position)
    {
        if(--nextDrop>0) return;
        nextDrop=loot.Next(5,11);
        if(pickups.Count<5) pickups.Add(new Pickup{point=position,kind=(Prize)loot.Next(4)});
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
            if((player-p.point).sqrMagnitude>1.55f || Physics.Linecast(player+Vector3.up,p.point+Vector3.up,1)) continue;
            pickups.RemoveAt(i);
            switch(p.kind)
            {
                case Prize.InstaKill:Instant=25;break;
                case Prize.DoublePoints:Double=30;break;
                case Prize.Nuke:
                    foreach(var enemy in active){enemy.swing=0;fallen.Add(enemy);}
                    Cleared+=active.Count;
                    active.Clear();
                    Points+=400;
                    break;
                case Prize.MaxAmmo:
                    Ammo=Capacity;Reserve=4*Capacity;
                    Reload=Resupply=0;
                    if(Spare!=null){stored=Spare.Size;stock=4*stored;}
                    break;
            }
            Notify(PrizeNames[(int)p.kind]);
        }
    }

    internal bool VerifyRewards(System.Action<Vector3,float,string> shot)
    {
        Reset();
        bool UseAt(Site site,Vector3 p)=>Use(site,p,(Sites[(int)site]-p-Vector3.up*1.52f).normalized,false);
        var p=new Vector3(34,.1f,-16.46f);
        bool ok=!UseAt(Site.Oranje,p);
        Points=20000;
        pending=0;
        State=Phase.Break;
        Timer=5;
        Tick(.02f,p,Vector3.up,true);
        bool transition=Shots==1 && Ammo==11 && State==Phase.Break;
        Tick(.02f,p,Vector3.up,false,true);
        transition &= Reload>0 && Timer<5;
        for(int i=0;i<100;i++) Tick(.016f,p,Vector3.up,false);
        transition &= Ammo==12 && Reserve==47 && State==Phase.Break;
        shot(p,0,"Oranje");
        ok &= UseAt(Site.Oranje,p) && !UseAt(Site.Oranje,p) && Has(0);
        StreetOpen=true;
        var garden=new Vector3(35.6f,.08f,-18.4f);
        int count=moveAfter;
        for(int i=0;i<count;i++)
        {
            ok &= UseAt(Site.GardenBox,garden);
            TickSites(1.3f);
            ok &= UseAt(Site.GardenBox,garden);
        }
        bool relocated=ActiveBox==Site.StreetBox && !UseAt(Site.GardenBox,garden);
        shot(new(5,.08f,-21),12,"MovingBox");
        MillOpen=ChurchOpen=true;
        bool west=UseAt(Site.Mout,new(-32,.08f,-51.5f));
        bool north=UseAt(Site.Mint,new(11,.08f,59.75f));
        bool perksPassed=west && north && Has(1) && Has(2);
        Debug.Log($"Perks oranje={Has(0)} mill={west} church={north} transition={transition} box moved={relocated} rolls={count}");
        var here=new Vector3(14,.08f,-18.5f);
        nextDrop=1;
        Drop(here+Vector3.right*3);
        ok &= pickups.Count==1;
        shot(here,90,"Pickup");
        pickups.Clear();
        foreach(Prize prize in System.Enum.GetValues(typeof(Prize)))
            pickups.Add(new Pickup{kind=prize,point=here});
        Ammo=1;
        active.Add(new Walker{position=here+Vector3.forward*3});
        int score=Points;
        TickRewards(.01f,here);
        bool collected=Double>0 && Instant>0 && Ammo==Capacity && active.Count==0 && Points==score+400 && pickups.Count==0;
        TickSites(3);
        ok &= NameTime==0;
        Debug.Log($"Drops collected={collected} gear fade={NameTime} purchases={ok}");
        Reset();
        bool regen=HealthAlpha==0;
        Damage(80);
        Recover(3.95f);
        regen &= Health==20 && HealthAlpha==1;
        Recover(.8f);
        regen &= Health==70;
        Damage(10);
        Recover(3.95f);
        regen &= Health==60;
        Recover(1.6f);
        regen &= Health==100 && HealthAlpha==1;
        Recover(1.4f);
        regen &= HealthAlpha>0 && HealthAlpha<1;
        Recover(.5f);
        regen &= HealthAlpha==0;
        perks[2]=true;
        Damage(20);
        Recover(2.4f);
        regen &= Health==MaxHealth;
        Debug.Log($"Regeneration, interruption, Mint and HUD fade={regen}");
        Reset();
        return regen && ok && transition && relocated && perksPassed && collected && !Has(0) && !Has(1) && !Has(2) &&
            ActiveBox==Site.GardenBox && Instant==0 && Double==0;
    }
}
