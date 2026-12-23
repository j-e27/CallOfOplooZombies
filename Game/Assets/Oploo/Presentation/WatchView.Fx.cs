using UnityEngine;

// WS-7: fills the WS-4 combat-FX hooks. Owns the pooled Fx instance and turns
// NightWatch state (shots, hits, kills, footsteps, pickups, perks, power, box) into
// pooled particle/quad/light/decal effects. Nothing here allocates per frame.
public sealed partial class WatchView
{
    // Muzzle star / smoke / light scale, indexed like NightWatch.Catalogue.
    static readonly float[] FxMuzzleScale={.85f,.78f,1.25f,.90f,1.00f,.82f,.95f,.78f,.88f,.90f,1.15f,1.45f,.8f};

    Fx fx;
    NightWatch fxState;
    int fxLastShots;
    bool fxPoweredOn,fxBoxReady;
    NightWatch.Site fxBoxSite;
    readonly NightWatch.Pickup[] fxPickups=new NightWatch.Pickup[8];
    int fxPickupCount;
    readonly bool[] fxPerks=new bool[NightWatch.Brands.Length];
    // Last hit's classification for the HUD hit marker (set in FxHitEvent from the same
    // struck walker / KillLabel the blood burst uses).
    public bool LastHitHead {get;private set;}
    public bool LastHitKill {get;private set;}

    // Called once at the top of DrawHooks, before the event hooks.
    void FxBegin(NightWatch state)
    {
        fxState=state;
        if(fx==null) fx=new Fx(root,lens);
        if(state.Shots<fxLastShots || !root.gameObject.activeInHierarchy)
        {
            // Scene/round reset (Hide, Switch, Reset) or first frame after Hide: drop every pooled effect once.
            fx.Reset();
            fxPickupCount=0;
            for(int i=0;i<fxPickups.Length;i++) fxPickups[i]=null;
            System.Array.Clear(fxPerks,0,fxPerks.Length);
            fxPoweredOn=false;fxBoxReady=false;
            LastHitHead=false;LastHitKill=false;
        }
        fx.Tick(Time.deltaTime,actor.position);
        FxFootsteps(state);
        FxRewards(state);
        fxLastShots=state.Shots;
    }

    internal void BlastAt(Vector3 p)
    {
        fx?.Explosion(p);
        if(bank!=null) Carry(bank.Pick("explosion"),p,1,Random.Range(.94f,1.06f),80);
    }

    internal void BloodAt(Vector3 p,bool head,bool killed,bool melee)
    {
        if(melee && bank!=null) Near("knife_hit",p,.7f,Random.Range(.95f,1.06f));
        if(fx==null) return;
        fx.BloodHit(p,(p-actor.position).normalized,head,killed,melee);
    }

    void FxShotEvent(Vector3 muzzleWorld,bool lastShot)
    {
        if(fxState==null || fx==null) return;
        int selected=System.Array.IndexOf(NightWatch.Catalogue,fxState.Current);
        if(selected<0) selected=0;
        Camera cam=lens!=null?lens:Camera.main;
        var dir=cam!=null?cam.transform.forward:actor.forward;
        float scale=FxMuzzleScale[Mathf.Clamp(selected,0,FxMuzzleScale.Length-1)];
        fx.Muzzle(muzzleWorld,dir,scale,lastShot,blaster);
        Eject(selected);

        bool audible=true;
        foreach(var trace in fxState.Traces)
        {
            int surface=TraceSurface(trace);
            DrawTrace(muzzleWorld,trace.end,trace.normal,selected,surface,audible);
            if(surface>=0) audible=false;
        }
    }

    // Surface id of the wall a bullet struck, or -1 for flesh, open air and explosive rounds.
    internal static int TraceSurface(in NightWatch.Trace trace)=>
        trace.wall==null || trace.explosive?-1:FxSurface(trace.wall,trace.normal);

    // One bullet's trail and wall impact, for the local gun and for shots reported by the host.
    internal void DrawTrace(Vector3 muzzle,Vector3 end,Vector3 normal,int gun,int surface,bool audible)
    {
        if(fx==null) return;
        bool pellet=NightWatch.Catalogue[gun].Class==NightWatch.WeaponClass.Shotgun;
        fx.Tracer(muzzle,end,pellet?.03f:gun==11?.04f:.02f);
        if(surface<0) return;
        fx.Impact(end,normal,surface,pellet?1.2f:1);
        if(audible) AudioImpact(end,surface==Fx.Masonry);
    }

    void FxHitEvent(bool head,bool killed)
    {
        LastHitHead=head || fxState!=null && fxState.KillLabel=="HEADSHOT";
        LastHitKill=killed;
        if(!killed || fx==null || fxState==null) return;
        foreach(var w in fxState.Fallen)
        {
            if(w.fall>.09f) continue;
            fx.CorpseBlood(w.position,1f);
            fx.DeathDust(w.position,.42f);
        }
    }

    void FxHurtEvent()
    {
        if(fx==null) return;
        Camera cam=lens!=null?lens:Camera.main;
        Vector3 dir; Vector3 at;
        if(cam!=null)
        {
            dir=cam.transform.forward;
            at=cam.transform.position+dir*.9f-cam.transform.up*.3f+cam.transform.right*.35f;
        }
        else
        {
            dir=actor.forward;
            at=actor.position+Vector3.up*1.25f+dir*1.1f;
        }
        fx.HurtPuff(at,dir);
    }

    void FxReloadStartEvent()
    {
        // Reload motion lives in WatchView.ViewModel; no extra particles needed.
    }

    void FxMeleeHitEvent()
    {
        if(fx==null) return;
        Camera cam=lens!=null?lens:Camera.main;
        Vector3 dir=cam!=null?cam.transform.forward:actor.forward;
        fx.MeleeWhoosh(actor.position+Vector3.up*1.2f+dir*.9f,dir);
    }

    // ------------------------------------------------------------------ ambient tracking

    // T7.5: walker/runner footstep dust. Hollow.Stepped was refreshed by last frame's Pose.
    void FxFootsteps(NightWatch state)
    {
        int n=state.Enemies.Count;
        if(n>cast.Count) n=cast.Count;
        for(int i=0;i<n;i++)
        {
            if(!cast[i].Stepped) continue;
            var e=state.Enemies[i];
            if((e.position-actor.position).sqrMagnitude>784f) continue;
            fx.FootDust(e.position+Vector3.up*.05f,e.runner);
        }
    }

    // T7.7: pickup drops/collects, perk purchases, power switch and weapon-box move.
    void FxRewards(NightWatch state)
    {
        var list=state.Pickups;
        int count=list.Count;
        for(int s=0;s<fxPickupCount;s++)
        {
            var seen=fxPickups[s];
            if(seen==null) continue;
            bool present=false;
            for(int i=0;i<count;i++) if(ReferenceEquals(list[i],seen)){present=true;break;}
            if(present) continue;
            fxPickups[s]=null;
            if((actor.position-seen.point).sqrMagnitude<9f)
                fx.PickupCollect(seen.point+Vector3.up*.45f,(int)seen.kind);
        }
        for(int s=fxPickupCount-1;s>=0;s--)
        {
            if(fxPickups[s]!=null) continue;
            fxPickups[s]=fxPickups[fxPickupCount-1];
            fxPickups[fxPickupCount-1]=null;
            fxPickupCount--;
        }
        for(int i=0;i<count;i++)
        {
            var p=list[i];
            bool seen=false;
            for(int s=0;s<fxPickupCount;s++) if(ReferenceEquals(fxPickups[s],p)){seen=true;break;}
            if(seen || fxPickupCount>=fxPickups.Length) continue;
            fxPickups[fxPickupCount++]=p;
            fx.PickupSpawn(p.point+Vector3.up*.25f,(int)p.kind);
        }
        for(int i=0;i<fxPerks.Length;i++)
        {
            bool has=state.Has(i);
            if(has && !fxPerks[i])
                fx.PerkRing(NightWatch.Sites[(int)NightWatch.Site.Oranje+i]+Vector3.up*.15f);
            fxPerks[i]=has;
        }
        if(state.Powered && !fxPoweredOn)
            fx.PowerSpark(NightWatch.Sites[(int)NightWatch.Site.Power]);
        fxPoweredOn=state.Powered;
        var box=state.ActiveBox;
        if(fxBoxReady && box!=fxBoxSite)
            fx.BoxPop(NightWatch.Sites[(int)box]+Vector3.up*.55f);
        fxBoxSite=box;
        fxBoxReady=true;
    }

    // ------------------------------------------------------------------ aim helpers

    static int FxSurface(Collider c,Vector3 normal)
    {
        string n=c!=null?c.name:"";
        if(n.StartsWith("BAG ") || n=="House" || n.IndexOf("Sint Matthias",System.StringComparison.Ordinal)>=0
            || n.IndexOf("Korenbloem",System.StringComparison.Ordinal)>=0) return Fx.Masonry;
        if(n=="Trunk" || n.IndexOf("Door",System.StringComparison.Ordinal)>=0) return Fx.Wood;
        if(n.IndexOf("Foliage",System.StringComparison.Ordinal)>=0 || n.IndexOf("Hedge",System.StringComparison.Ordinal)>=0
            || n=="Grass") return Fx.Foliage;
        if(n.StartsWith("PDOK") || normal.y>.6f) return Fx.Ground;
        return Fx.Masonry;
    }

}
