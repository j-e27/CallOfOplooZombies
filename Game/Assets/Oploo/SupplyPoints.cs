using UnityEngine;

public sealed partial class NightWatch
{
    public enum Site { Porch, Gate, Cabinet, Crate, Mill, Power, Church, Shortcut, Shrine, HouseWall, MillWall, ChoirWall, GardenBox, GraveBox, StreetBox, MillBox, Oranje, Mout, Mint, None }
    public enum Bonus { None, DoublePoints, Armour, FastReload }
    public static readonly Vector3 SurveyChurch=new(29.9f,0,143.02f);
    public static readonly Vector3 ChurchOrigin=SurveyChurch+CompactVillage.Shift;
    public static readonly Vector3 Nave=new Vector3(.936f,0,.352f).normalized;
    public static readonly Vector3 Aisle=Vector3.Cross(Nave,Vector3.up);
    public static Vector3 ChurchPoint(float x,float y,float z)=>ChurchOrigin+x*Nave+y*Vector3.up+z*Aisle;
    public const int ChurchCost=1500,ShortcutCost=350,ShrineCost=300;
    public bool ChurchOpen {get;private set;}
    public bool ShortcutOpen {get;private set;}
    public bool Ward {get;private set;}
    public static readonly Vector3[] Sites={
        new(9.43f,1.35f,-18.77f),new(39.4f,1.35f,-27.48f),
        new(16.85f,1.52f,-15.24f),new(30,1.28f,-16),new(1,1.25f,-37.15f),MillPoint(0,1.35f,3.2f),
        new(1,1.3f,-12.85f),new(54,1.25f,48.5f),new(73.9f,1.25f,56.4f),
        new(18.86f,1.55f,-22.9f),MillPoint(3.43f,1.56f,0),ChurchPoint(6,1.38f,4.78f),
        new(27.99f,1.18f,-20.47f),new(74.3f,1.18f,43),new(6.6f,1.18f,-13.6f),new(-24,1.18f,-49),
        new(34,1.26f,-14.5f),new(-32,1.26f,-49.5f),new(11,1.26f,61.75f)
    };
    public static readonly Quaternion MillRotation=Quaternion.Euler(0,-71,0);
    public static Vector3 MillPoint(float x,float y,float z)
        =>new Vector3(-42.35f,0,-58.1f)+Quaternion.Euler(0,-71,0)*new Vector3(x,y,z);
    public const int MillCost=1000;
    public bool MillOpen {get;private set;}
    public bool Powered {get;private set;}
    public const int StreetCost=750, CabinetCost=400, CrateCost=250;
    public const float HoldTime=.8f;
    public bool StreetOpen {get;private set;}
    public int MaxHealth {get;private set;}
    public Bonus Effect {get;private set;}
    public float BonusLeft {get;private set;}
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
        StreetOpen=MillOpen=Powered=false;
        paths.SetMill(false);
        ChurchOpen=ShortcutOpen=Ward=false;
        paths.SetNorth(false,false);
        MaxHealth=100;
        Effect=Bonus.None;
        ReloadDuration=ReloadTime;
        elapsed=repairAt=BonusLeft=MessageLeft=0;
        Message="";
        for(int i=0;i<2;i++){boards[i]=0;brokenAt[i]=0;}
    }

    void TickSites(float dt)
    {
        elapsed+=dt;
        NameTime=Mathf.Max(0,NameTime-dt);
        if(OfferTime>0 && (OfferTime-=dt)<=0) CloseRoll();
        MessageLeft=Mathf.Max(0,MessageLeft-dt);
        BonusLeft=Mathf.Max(0,BonusLeft-dt);
        if(BonusLeft==0) Effect=Bonus.None;
    }

    public Site Nearby(Vector3 player,Vector3 direction)
    {
        var eye=player+Vector3.up*1.52f;
        for(int i=StreetOpen?2:0;i<Sites.Length;i++)
        {
            if(i==(int)Site.Mill && (!StreetOpen || MillOpen)) continue;
            if(i==(int)Site.Power && !MillOpen) continue;
            if(i==(int)Site.Church && (!StreetOpen || ChurchOpen)) continue;
            if(i==(int)Site.Shortcut && (!ChurchOpen || ShortcutOpen)) continue;
            if(i==(int)Site.Shrine && !ChurchOpen) continue;
            if(i==(int)Site.MillWall && !MillOpen || (i==(int)Site.ChoirWall || i==(int)Site.GraveBox) && !ChurchOpen) continue;
            if(i>=(int)Site.GardenBox && i<=(int)Site.MillBox && i!=(int)ActiveBox) continue;
            if(i==(int)Site.Mout && !MillOpen || i==(int)Site.Mint && !ChurchOpen) continue;
            var d=Sites[i]-eye;
            if(d.sqrMagnitude>6.76f || Vector3.Dot(direction,d.normalized)<.48f) continue;
            if(!Physics.Linecast(eye,Sites[i],1)) return (Site)i;
        }
        return Site.None;
    }

    bool Notify(string text,bool success=false)
    {
        Message=text;
        MessageLeft=1.6f;
        return success;
    }

    public bool Use(Site site,Vector3 player,Vector3 direction,bool held)
    {
        if(Finished || site==Site.None || Nearby(player,direction)!=site) return false;
        if(site>=Site.Oranje) return BuyPerk(site);
        if(site>=Site.HouseWall) return BuyGear(site);
        int cost;
        switch(site)
        {
            case Site.Porch: case Site.Gate:
                if(!held)
                {
                    int i=(int)site;
                    if(boards[i]>=3 || elapsed<repairAt) return false;
                    if(boards[i]++==0) brokenAt[i]=0;
                    repairAt=elapsed+.55f;
                    Points+=10;
                    return Notify("Board fitted   +10",true);
                }
                cost=StreetCost;
                break;
            case Site.Church:
                if(!held) return false;
                cost=ChurchCost;
                break;
            case Site.Shortcut:
                if(!held) return false;
                cost=ShortcutCost;
                break;
            case Site.Shrine:
                if(!Powered) return Notify("Restore power at De Korenbloem");
                if(Ward) return false;
                cost=ShrineCost;
                break;
            case Site.Mill:
                if(!held) return false;
                cost=MillCost;
                break;
            case Site.Power:
                if(Powered) return false;
                Powered=true;
                if(MaxHealth>100){MaxHealth=200;Health+=50;}
                return Notify("Power restored   /   Upgrades online",true);
            case Site.Cabinet:
                if(MaxHealth>100) return false;
                cost=CabinetCost;
                break;
            case Site.Crate:
                if(BonusLeft>0) return false;
                cost=CrateCost;
                break;
            default:return false;
        }
        if(Points<cost) return Notify($"Need {cost-Points} more points");
        Points-=cost;
        if(site==Site.Church || site==Site.Shortcut)
        {
            ChurchOpen=true;
            ShortcutOpen=site==Site.Shortcut;
            paths.SetNorth(true,ShortcutOpen);
            return Notify(ShortcutOpen?"Churchyard shortcut open":"Sint Matthias   /   North road open",true);
        }
        if(site==Site.Shrine)
        {
            Ward=true;
            return Notify("Sanctuary   /   One rescue ready",true);
        }
        if(site==Site.Mill)
        {
            MillOpen=true;
            paths.SetMill(true);
            return Notify("De Korenbloem   /   Restore power inside",true);
        }
        if(site==Site.Cabinet)
        {
            Health=MaxHealth=Powered?200:150;
            return Notify($"Field kit   /   {MaxHealth} health",true);
        }
        if(site==Site.Crate)
        {
            Effect=(Bonus)loot.Next(1,4);
            BonusLeft=Powered?60:30;
            return Notify(BonusName+$"   /   {BonusLeft} seconds",true);
        }
        boards[0]=boards[1]=0;
        StreetOpen=true;
        if(rolls>=moveAfter && OfferTime<=0) CloseRoll();
        return Notify("Grotestraat   /   Both exits open",true);
    }

    public string BonusName=>Effect switch {
        Bonus.DoublePoints=>"Double points",Bonus.Armour=>"Half damage",
        Bonus.FastReload=>"Fast reload",_=>""
    };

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
        Reload=ReloadDuration=Effect==Bonus.FastReload || Has(1)?ReloadTime*.5f:ReloadTime;
    }
}
