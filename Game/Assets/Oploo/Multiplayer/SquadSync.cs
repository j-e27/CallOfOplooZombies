using UnityEngine;
using Unity.Netcode;

public sealed partial class NightWatch
{
    // A spectator needs weapon fields only. Resetting a partner would close routes on the shared map.
    private NightWatch() {}
    internal static NightWatch SpectatorWeapon()=>new NightWatch();

    // Presentation only. Never change the dead player's loadout or drive the killer's simulation.
    internal void FollowWeapon(OplooParty.Member p,float dt)
    {
        HeldGun=(Catalogue[p.gun],p.packed,(Mod)p.mod,(p.weaponFlags&1)!=0?0:1,0);
        zoomStep=Mathf.Clamp(p.weaponFlags>>2,0,ZoomSteps.Length-1);
        Cooking=(p.weaponFlags&2)!=0;
        frag.active=Cooking || p.thrown;
        ReloadDuration=1;
        Reload=p.reload;
        KnifeDuration=QuickTime;MeleeTime=p.melee*QuickTime;
        Cooldown=p.shots>Shots?FireDelay:Mathf.Max(0,Cooldown-dt);
        Shots=p.shots;
    }

    // One shared update for poses and equipment, separate from the per-player enemy snapshot.
    internal void WriteDetails(FastBufferWriter w)
    {
        w.WriteValueSafe((byte)squad.Count);
        foreach(var p in squad)
        {
            var s=p.survivor;
            p.gun=s.GunIndex;p.mod=(int)s.Fitted;p.packed=s.Packed;p.unarmed=s.HandsEmpty;p.pose=p.buttons;
            p.heads=s.Headshots;p.downs=s.Downs;
            p.reload=s.Reload/Mathf.Max(.01f,s.ReloadDuration);p.melee=s.MeleeTime/s.KnifeDuration;
            p.thrown=s.frag.active && !s.Cooking;p.fragPos=s.frag.position;
            p.previousThrown=s.previousFrag.active;p.previousPos=s.previousFrag.position;
            p.decoy=s.lure.active;p.lurePos=s.lure.position;
            w.WriteValueSafe((byte)p.slot);w.WriteValueSafe((byte)p.gun);w.WriteValueSafe((byte)(p.mod|(p.unarmed?128:0)));
            w.WriteValueSafe(p.packed);w.WriteValueSafe((ushort)p.pose);w.WriteValueSafe(p.pitch);
            w.WriteValueSafe(p.heads);w.WriteValueSafe(p.downs);w.WriteValueSafe(p.revives);w.WriteValueSafe(p.ping);
            w.WriteValueSafe(p.reload);w.WriteValueSafe(p.melee);
            p.weaponFlags=(byte)((s.Ammo==0?1:0)|(s.Cooking?2:0)|(s.zoomStep<<2));
            w.WriteValueSafe(p.weaponFlags);
            w.WriteValueSafe(p.thrown);if(p.thrown) Put(w,p.fragPos);
            w.WriteValueSafe(p.previousThrown);if(p.previousThrown) Put(w,p.previousPos);
            p.food=s.lure.landed?Mathf.Max(.01f,s.lure.food):0;
            w.WriteValueSafe(p.decoy);if(p.decoy){Put(w,p.lurePos);w.WriteValueSafe((byte)Mathf.CeilToInt(Mathf.Clamp01(p.food)*255));}
        }
        w.WriteValueSafe(LureActive);
        if(LureActive) Put(w,DecoyPosition);
    }
    internal void ReadDetails(FastBufferReader r,OplooParty party)
    {
        r.ReadValueSafe(out byte count);
        for(int i=0;i<count;i++)
        {
            r.ReadValueSafe(out byte slot);
            OplooParty.Member p=null;
            foreach(var m in party.people) if(m.slot==slot) p=m;
            if(p==null) p=new OplooParty.Member();
            r.ReadValueSafe(out byte gun);p.gun=gun;r.ReadValueSafe(out byte mod);p.mod=mod&127;p.unarmed=(mod&128)!=0;
            r.ReadValueSafe(out p.packed);r.ReadValueSafe(out ushort pose);p.pose=pose;r.ReadValueSafe(out p.pitch);
            r.ReadValueSafe(out p.heads);r.ReadValueSafe(out p.downs);r.ReadValueSafe(out p.revives);r.ReadValueSafe(out p.ping);
            r.ReadValueSafe(out p.reload);r.ReadValueSafe(out p.melee);r.ReadValueSafe(out p.weaponFlags);
            r.ReadValueSafe(out p.thrown);if(p.thrown) p.fragPos=Get(r);
            r.ReadValueSafe(out p.previousThrown);if(p.previousThrown) p.previousPos=Get(r);
            r.ReadValueSafe(out p.decoy);if(p.decoy){p.lurePos=Get(r);r.ReadValueSafe(out byte food);p.food=food/255f;}
            if(p==party.Local)
            {
                Headshots=p.heads;Downs=p.downs;
                frag.active=p.thrown;frag.position=p.fragPos;
                previousFrag.active=p.previousThrown;previousFrag.position=p.previousPos;
                lure.active=p.decoy;lure.position=p.lurePos;lure.landed=p.food>0;lure.food=p.food;
            }
        }
        r.ReadValueSafe(out remoteSignal.active);
        if(remoteSignal.active) remoteSignal.position=Get(r);
    }
    readonly Canister remoteSignal=new();
}

public sealed partial class WatchView
{
    internal void WriteFair(FastBufferWriter w)
    {
        foreach(var item in fairOrder) w.WriteValueSafe(item.gameObject.activeSelf);
        foreach(var t in targets) w.WriteValueSafe(t.localRotation!=Quaternion.identity);
        foreach(Transform plank in tentExit) w.WriteValueSafe(plank.gameObject.activeSelf);
        Glazing.Write(w);
    }
    internal void ReadFair(FastBufferReader r)
    {
        foreach(var item in fairOrder){r.ReadValueSafe(out bool on);item.gameObject.SetActive(on);}
        foreach(var t in targets){r.ReadValueSafe(out bool hit);t.localRotation=hit?Quaternion.Euler(84,0,0):Quaternion.identity;}
        boardsLeft=0;
        foreach(Transform plank in tentExit)
        {
            r.ReadValueSafe(out bool on);
            plank.gameObject.SetActive(on);
            if(on) boardsLeft++;
        }
        exitBlock.enabled=boardsLeft>0;
        Glazing.Read(r);
    }
    internal void HideHands()
    {
        blaster.gameObject.SetActive(false);
        slash.gameObject.SetActive(false);
    }
}
