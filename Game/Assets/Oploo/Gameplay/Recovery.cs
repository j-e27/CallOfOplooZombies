using UnityEngine;

public sealed partial class NightWatch
{
    (Gear gun,bool packed,Mod mod,int ammo,int stock) HeldGun
    {
        get=>(Current,Packed,Fitted,Ammo,Reserve);
        set=>(Current,Packed,Fitted,Ammo,Reserve)=value;
    }
    (Gear gun,bool packed,Mod mod,int ammo,int stock) SecondGun
    {
        get=>(Spare,SparePacked,spareMod,stored,stock);
        set=>(Spare,SparePacked,spareMod,stored,stock)=value;
    }
    (Gear gun,bool packed,Mod mod,int ammo,int stock) third,savedMain,savedSecond,savedThird;
    int ThirdCapacity=>MagSize(third.gun,third.packed,third.mod);
    bool FreeSlot=>Spare==null || Has(1) && third.gun==null;
    int extraSlot,savedExtra,savedMax;
    bool[] savedPerks;
    bool savedMeal;
    int savedRevive;
    public const int TombPrice=2000;
    public static readonly Vector3 TombMachine=new(75,1,53);
    public bool Tombstone {get;private set;}
    public bool RespawnPending;
    public Vector3 Grave {get;private set;}
    public float RecoveryTime {get;private set;}

    bool BuyTombstone()
    {
        if(!ChurchOpen || Tombstone || RecoveryTime>0) return false;
        if(PerksFull) return Notify(FullPrompt("Tombstone Soda"));
        if(Points<TombPrice) return Notify($"Need {TombPrice-Points} more points");
        Points-=TombPrice;
        Tombstone=true;
        return Notify("Tombstone Soda / Recover gear after death",true);
    }
    void LosePerks()
    {
        if(third.gun!=null)
        {
            if(extraSlot==0){HeldGun=third;Reload=0;}
            if(extraSlot==1) SecondGun=third;
            third=default;
        }
        System.Array.Clear(perks,0,perks.Length);
        MealPerk=Tombstone=false;
        MaxHealth=PlayerHealth;
        if(InPress!=null && !Own(InPress)) ClearPress();
        else if(InPress!=null && Current==InPress) Swap();
    }
    void DropGear()
    {
        Grave=lastPlayer;
        RecoveryTime=90;
        // A gun in the Pack-a-Punch goes into the grave upgraded.
        if(InPress!=null) TakeGun();
        savedMain=HeldGun;
        savedSecond=SecondGun;
        savedThird=third;
        savedExtra=extraSlot;
        savedPerks=(bool[])perks.Clone();
        savedMeal=MealPerk;
        savedRevive=Revives;
        savedMax=MaxHealth;
        LosePerks();
        Revives=0;
        ResetGear();
        Ammo=Capacity;
        Reserve=Gear.ReserveCount(Current,Packed,Capacity);
        Reload=0;
        Health=MaxHealth;
        Hurt=3;
        RespawnPending=true;
        Notify("Tombstone / Return within 90 seconds");
    }
    void TickRecovery(float dt,Vector3 player)
    {
        if(RecoveryTime<=0 || RespawnPending) return;
        RecoveryTime=Mathf.Max(0,RecoveryTime-dt);
        if(RecoveryTime==0){Notify("Tombstone expired");return;}
        if((player-Grave).sqrMagnitude>2.25f) return;
        RecoveryTime=0;
        HeldGun=savedMain;
        SecondGun=savedSecond;
        third=savedThird;
        extraSlot=savedExtra;
        savedPerks.CopyTo(perks,0);
        MealPerk=savedMeal;
        Revives=savedRevive;
        Health=MaxHealth=savedMax;
        Reload=0;
        if(Ammo==0 && Reserve>0) BeginReload();
        NameTime=2.5f;
        Notify("Tombstone / Loadout recovered");
    }
    bool CheckRecovery()
    {
        Points=6000;
        bool ok=BuyPerk(Site.Mout) && ActivateDefence(5) && !ActivateDefence(5) && Points==0;
        Equip(Catalogue[1]);
        Packed=true; Fitted=Mod.Drum; Ammo=7;
        Equip(Catalogue[2]);
        ok &= Swap() && Swap() && Current==Catalogue[1] && Packed && Ammo==7 && Fitted==Mod.Drum;
        MealPerk=true;
        lastPlayer=TombMachine;
        StrikePlayer(500);
        ok &= RespawnPending && !Tombstone && Spare==null && !MealPerk;
        RespawnPending=false;
        TickRecovery(89,Vector3.zero);
        TickRecovery(.1f,TombMachine);
        ok &= MealPerk && Has(1) && Ammo==7 && Fitted==Mod.Drum && RecoveryTime==0 && !Tombstone;
        Revives=1;
        StrikePlayer(500);
        ok &= !Has(1) && !Own(Catalogue[2]) && Own(Catalogue[1]) && Own(Catalogue[0]);
        Points=TombPrice;
        ok &= BuyTombstone();
        StrikePlayer(500);
        RespawnPending=false;
        TickRecovery(91,TombMachine);
        ok &= RecoveryTime==0 && Spare==null;
        Debug.Log($"Mule Kick and Tombstone recovery={ok}");
        return ok;
    }
}
