using UnityEngine;

// A gun spends a while inside the Pack-a-Punch. It keeps its slot, but nobody can hold or fire it
// until it is taken back out. Left behind too long, it is gone.
public sealed partial class NightWatch
{
    // Seconds the machine works on a gun, and how long the result then waits.
    public const float PackWork=4.5f,PackWait=15;
    // The gun in the machine: your own, or on a guest's screen anybody's (then otherPress is set).
    public Gear InPress {get;private set;}
    public float PressTime {get;private set;}
    // How the gun went in, and the attachment it comes out with.
    public bool PressWas {get;private set;}
    public Mod PressBefore {get;private set;}
    public Mod PressAfter {get;private set;}
    bool otherPress;
    public bool PressReady=>InPress!=null && PressTime<=PackWait;
    // The only gun you own is in the machine.
    public bool HandsEmpty=>!otherPress && !Down && InPress!=null && Current==InPress;
    internal NightWatch PressOwner
    {
        get
        {
            if(squad!=null) foreach(var mate in squad)
                if(mate.survivor.InPress!=null) return mate.survivor;
            return this;
        }
    }
    bool PressBusy=>otherPress || PressOwner!=this;
    // The machine as it stands on its site: solid around the opening that the gun goes through,
    // which stays free so that the prompt can see its site from the front.
    internal static readonly (Vector3 centre,Vector3 size)[] PressHull={
        (new(0,-.86f,.02f),new(2.76f,.98f,.98f)),
        (new(-1.02f,.375f,.065f),new(.71f,1.49f,.89f)),
        (new(1.02f,.375f,.065f),new(.71f,1.49f,.89f)),
        (new(0,.66f,-.055f),new(1.34f,.92f,.65f)),
        (new(0,-.085f,.245f),new(1.34f,.57f,.27f))
    };
    // Whether a walker of this width would touch the machine.
    internal static bool AtPress(Vector3 p,float body)
    {
        var d=Quaternion.Inverse(PackRotation)*(p-Sites[(int)Site.Pack]);
        return Mathf.Abs(d.x)<1.38f+body && Mathf.Abs(d.z-.02f)<.49f+body;
    }

    void InsertGun()
    {
        PressWas=Packed;
        PressBefore=Fitted;
        PressAfter=Packed?NextMod:Fitted;
        InPress=Current;
        PressTime=PackWork+PackWait;
        Reload=0;
        burst=0;
        if(!Swap()) ChangeWeapon();
    }
    // The first pass replaces the weapon's numbers, tops the magazine and refills the
    // reserve. Later passes only cycle an attachment; damage never changes.
    bool TakeGun()
    {
        for(int i=0;i<2 && Current!=InPress;i++) Rotate();
        ClearPress();
        Reload=0;
        NameTime=2.5f;
        ChangeWeapon();
        if(Packed)
        {
            Repacks++;
            Fitted=PressAfter;
            // Keep excess cartridges when the drum comes off.
            if(Ammo>Capacity){Reserve+=Ammo-Capacity;Ammo=Capacity;}
            if(Ammo==0 && Reserve>0) BeginReload();
            return Notify($"{Current.Packed}   /   {ModName} fitted",true);
        }
        Packed=true;
        Ammo=Capacity;
        Reserve=Gear.ReserveCount(Current,true,Capacity);
        return Notify($"{Current.Name}   /   {Current.Packed}",true);
    }
    void ClearPress(){InPress=null;PressTime=0;}
    void TickPress(float dt)
    {
        if(InPress==null || otherPress) return;
        // The machine finishes its work for somebody who is down, and then holds on to the gun.
        float hold=Down?Mathf.Min(PressTime,PackWait):0;
        PressTime=Mathf.Max(hold,PressTime-dt);
        if(PressTime<=0) LoseGun();
    }
    void LoseGun()
    {
        string name=InPress.Name;
        if(Current==InPress) Swap();
        if(Current==InPress)
        {
            HeldGun=(Catalogue[0],false,Mod.None,Catalogue[0].Size,Gear.ReserveCount(Catalogue[0],false,Catalogue[0].Size));
            Reload=0;
            ChangeWeapon();
        }
        else
        {
            if(Spare==InPress) SecondGun=third;
            third=default;
            extraSlot=0;
        }
        ClearPress();
        Notify($"The Pack-a-Punch kept your {name}");
    }

    // Every way a gun can leave the machine, or stay in it.
    bool VerifyPress()
    {
        Reset();
        Powered=true;
        Points=100000;
        // With one gun the hands are empty until it is done.
        bool alone=BuyPack() && Points==95000 && HandsEmpty && !Packed && !BuyPack() && !Swap();
        int shots=Shots;
        Timers(1);
        Trigger(Vector3.up*200,Vector3.forward,true);
        alone &= Shots==shots;
        TickSites(PackWork-.1f);
        alone &= !PressReady && !BuyPack();
        TickSites(.2f);
        alone &= PressReady && BuyPack() && Packed && !HandsEmpty && Ammo==Capacity && Points==95000 && InPress==null;
        // With two the other one comes up, and the one in the machine cannot be chosen.
        Equip(Catalogue[3]);
        bool pair=BuyPack() && Current==Catalogue[0] && Packed && !Swap() && !HandsEmpty;
        // A gun bought in the meantime takes the place of the one in the hand.
        Equip(Catalogue[1]);
        pair &= Current==Catalogue[1] && Spare==Catalogue[3] && third.gun==null;
        TickSites(PackWork);
        pair &= BuyPack() && Current==Catalogue[3] && Packed && Spare==Catalogue[1] && !SparePacked;
        // With three guns the other two still change places.
        perks[1]=true;
        Equip(Catalogue[4]);
        bool three=BuyPack() && Current!=Catalogue[4];
        var first=Current;
        three &= Swap() && Current!=first && Current!=Catalogue[4] && Swap() && Current==first;
        TickSites(PackWork);
        three &= BuyPack() && Current==Catalogue[4] && Packed && third.gun!=null && Own(Catalogue[1]) && Own(Catalogue[3]);
        // Forgotten guns are gone, and nobody ends up without one.
        three &= BuyPack();
        TickSites(PackWork+PackWait);
        bool lost=!Own(Catalogue[4]) && third.gun==null && Spare!=null && InPress==null;
        lost &= BuyPack();
        TickSites(PackWork+PackWait);
        lost &= Spare==null && InPress==null && !HandsEmpty && BuyPack();
        TickSites(PackWork+PackWait);
        lost &= Current==Catalogue[0] && !Packed && Ammo==Capacity && !HandsEmpty;
        // A down does not cost the gun. Mule Kick takes its own gun along, also out of the machine.
        Equip(Catalogue[3]);
        bool down=BuyPack();
        Down=true;
        TickSites(60);
        down &= PressReady && InPress==Catalogue[3];
        Down=false;
        LosePerks();
        down &= BuyPack() && Current==Catalogue[3] && Packed;
        perks[1]=true;
        Equip(Catalogue[4]);
        down &= BuyPack();
        LosePerks();
        down &= (InPress==null) == !Own(Catalogue[4]) && !HandsEmpty && Spare!=null;
        Reset();
        Debug.Log($"Pack-a-Punch waiting={alone && pair && three && lost && down} alone={alone} pair={pair} three={three} lost={lost} down={down}");
        return alone && pair && three && lost && down;
    }
}
