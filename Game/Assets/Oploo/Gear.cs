using UnityEngine;

public sealed partial class NightWatch
{
    public sealed class Gear
    {
        public readonly string Name;
        public readonly int Size,Power,Price;
        public readonly float Interval,AimScale;
        public float LookScale(float blend)=>Mathf.Lerp(1,AimScale,blend);
        public readonly bool Repeat;
        public Gear(string name,int size,int power,float interval,bool repeat,int price,float aimScale)
        { Name=name;Size=size;Power=power;Interval=interval;Repeat=repeat;Price=price;AimScale=aimScale; }
    }
    public static readonly Gear[] Catalogue={
        new("OP-12",12,1,Delay,false,0,.78f),
        new("SPARK S24",24,1,.10f,true,500,.72f),
        new("CINDER C8",8,5,.55f,false,900,.65f),
        new("VESPERS V15",15,3,.24f,false,1200,.55f),
        new("ECLIPSE X30",30,3,.13f,true,0,.62f)
    };
    public Gear Current {get;private set;}
    public Gear Spare {get;private set;}
    public Gear Offer {get;private set;}
    public Site Box {get;private set;}
    public float OfferTime {get;private set;}
    public const int RollCost=950;
    public float NameTime {get;private set;}
    int stored,stock;
    void ResetGear()
    {
        NameTime=0;
        Current=Catalogue[0];
        Spare=Offer=null;
        Box=Site.None;
        OfferTime=stored=stock=0;
    }
    void Equip(Gear item)
    {
        if(Spare==null){Spare=Current;stored=Ammo;stock=Reserve;}
        NameTime=2.5f;
        Current=item;
        Ammo=item.Size;
        Reserve=4*Ammo;
        Reload=Resupply=0;
    }
    public bool Swap()
    {
        if(Spare==null || Finished) return false;
        NameTime=2.5f;
        (Current,Spare)=(Spare,Current);
        (Ammo,stored)=(stored,Ammo);
        (Reserve,stock)=(stock,Reserve);
        Reload=Resupply=0;
        if(Ammo==0){if(Reserve>0) BeginReload();else Resupply=5;}
        return true;
    }
    static Gear Wall(Site site)=>Catalogue[1+(int)site-(int)Site.HouseWall];
    bool Own(Gear item)=>Current==item || Spare==item;
    public string GearPrompt(Site site,string key)
    {
        if(site>=Site.GardenBox)
        {
            if(OfferTime<=0) return $"[{key}]   Weapon box   /   {RollCost} pts";
            if(site!=Box) return "Collect your other roll first";
            if(OfferTime>10) return "Rolling...";
            string action=Spare==null?"Take":"Replace "+Current.Name+" with";
            return $"[{key}]   {action} {Offer.Name}   /   {Mathf.CeilToInt(OfferTime)}s";
        }
        var item=Wall(site);
        if(Own(item)) return $"[{key}]   {item.Name} ammo   /   {item.Price/2} pts";
        return $"[{key}]   {item.Name}   /   {item.Price} pts"+(Spare==null?"":"   /   Replace "+Current.Name);
    }
    bool BuyGear(Site site)
    {
        if(site>=Site.GardenBox)
        {
            if(OfferTime>0)
            {
                if(Box!=site || OfferTime>10) return false;
                Equip(Offer);
                MessageLeft=0;
                CloseRoll();
                return true;
            }
            if(Points<RollCost) return Notify($"Need {RollCost-Points} more points");
            int available=0;
            for(int i=1;i<Catalogue.Length;i++) if(!Own(Catalogue[i])) available++;
            int choice=loot.Next(available);
            for(int i=1;i<Catalogue.Length;i++)
                if(!Own(Catalogue[i]) && choice--==0){Offer=Catalogue[i];break;}
            rolls++;
            Box=site;
            OfferTime=11.2f;
            Points-=RollCost;
            return true;
        }
        var item=Wall(site);
        int cost=Own(item)?item.Price/2:item.Price;
        if(Own(item) && (item==Current?Reserve:stock)>=4*item.Size) return Notify("Reserve full");
        if(Points<cost) return Notify($"Need {cost-Points} more points");
        Points-=cost;
        if(!Own(item)){Equip(item);MessageLeft=0;return true;}
        if(item==Spare) stock=4*item.Size;
        else
        {
            Reserve=4*Capacity;
            Resupply=0;
            if(Ammo==0 && Reload<=0) BeginReload();
        }
        return Notify(item.Name+" reserve filled",true);
    }

    internal bool VerifyGear(System.Action<Vector3,float,string> shot)
    {
        Reset();
        Vector3 home=new(17,.08f,-22.9f),garden=new(35.6f,.08f,-18.4f),yard=new(72.25f,.08f,43);
        bool UseAt(Site site,Vector3 p)=>Use(site,p,(Sites[(int)site]-p-Vector3.up*1.52f).normalized,false);
        bool ok=!UseAt(Site.HouseWall,home) && !UseAt(Site.GardenBox,garden) && Points==0;
        Points=10000;
        MessageLeft=0;
        shot(home,90,"WallBuy");
        ok &= UseAt(Site.HouseWall,home) && Points==9500 && Capacity==24 && !UseAt(Site.HouseWall,home);
        Reserve-=3;
        ok &= Swap() && Capacity==12 && UseAt(Site.HouseWall,home) && Points==9250 && Swap() && Reserve==96;
        Debug.Log($"Wall buy and swap={ok}");
        ok &= UseAt(Site.GardenBox,garden) && Points==8300 && !UseAt(Site.GardenBox,garden);
        MessageLeft=0;
        TickSites(1.3f);
        shot(garden,0,"RandomBox");
        ok &= Offer!=Current && Offer!=Spare && UseAt(Site.GardenBox,garden) && Current==Offer && Points==8300;
        Debug.Log($"Garden box={ok}");
        var mill=MillPoint(1.5f,.08f,0);
        var nave=ChurchPoint(6,.08f,2.77f);
        ok &= !UseAt(Site.MillWall,mill) && !UseAt(Site.ChoirWall,nave) && !UseAt(Site.GraveBox,yard);
        StreetOpen=ChurchOpen=MillOpen=true;
        Equip(Catalogue[4]);
        bool west=UseAt(Site.MillWall,mill);
        MessageLeft=0;
        shot(mill,19,"MillBuy");
        bool east=UseAt(Site.ChoirWall,nave);
        MessageLeft=0;
        shot(nave,-20.6f,"ChoirBuy");
        ActiveBox=Site.GraveBox;
        var before=Current;
        bool box=UseAt(Site.GraveBox,yard);
        TickSites(12);
        bool expired=OfferTime==0 && Current==before;
        Debug.Log($"Mill wall={west} choir wall={east} grave box={box} expired={expired}");
        Reset();
        return ok && west && east && box && expired && Current==Catalogue[0] && Spare==null && OfferTime==0;
    }
}
