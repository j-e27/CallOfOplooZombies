using UnityEngine;

// WS-7: fills the WS-4 combat-FX hooks. Owns the pooled Fx instance and turns
// NightWatch state (shots, hits, kills, footsteps, pickups, perks, power, box) into
// pooled particle/quad/light/decal effects. Nothing here allocates per frame.
public sealed partial class WatchView
{
    // Muzzle star / smoke / light scale, indexed like NightWatch.Catalogue.
    static readonly float[] FxMuzzleScale={.85f,.78f,1.25f,.90f,1.00f,.82f,.95f,.78f,.88f,.90f,1.15f,1.45f};

    Fx fx;
    NightWatch fxState;
    int fxLastShots;
    bool fxPendingWall,fxWallHit,fxPoweredOn,fxBoxReady;
    Vector3 fxWallPoint,fxWallNormal;
    int fxWallSurface;
    float fxWallScale;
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
            fxPoweredOn=false;fxBoxReady=false;fxPendingWall=false;fxWallHit=false;
            LastHitHead=false;LastHitKill=false;
        }
        fx.Tick(Time.deltaTime,actor.position);
        FxFootsteps(state);
        FxRewards(state);
        fxLastShots=state.Shots;
    }

    // Called at the end of DrawHooks: a shot that hit nothing spawns its wall impact here.
    void FxEnd()
    {
        if(!fxPendingWall) return;
        fxPendingWall=false;
        if(fxWallHit && fx!=null) fx.Impact(fxWallPoint,fxWallNormal,fxWallSurface,fxWallScale);
    }

    // ------------------------------------------------------------------ hook bodies

    void FxShotEvent(Vector3 muzzleWorld,bool lastShot)
    {
        if(fxState==null || fx==null) return;
        int selected=System.Array.IndexOf(NightWatch.Catalogue,fxState.Current);
        if(selected<0) selected=0;
        Camera cam=lens!=null?lens:Camera.main;
        Vector3 origin,dir;
        if(cam!=null){origin=cam.transform.position;dir=cam.transform.forward;}
        else {origin=actor.position+Vector3.up*1.52f;dir=actor.forward;}
        NightWatch.Shot shot=fxState.FireShot();
        bool explosive=shot.Explosive;
        float scale=FxMuzzleScale[Mathf.Clamp(selected,0,FxMuzzleScale.Length-1)];
        fx.Muzzle(muzzleWorld,dir,scale,lastShot);

        float wallDist=55f;
        fxWallHit=false;
        if(Physics.Raycast(origin,dir,out var hit,55f,1,QueryTriggerInteraction.Ignore))
        {
            wallDist=hit.distance;
            fxWallHit=true;
            fxWallPoint=hit.point;
            fxWallNormal=hit.normal;
            fxWallSurface=FxSurface(hit.collider,hit.normal);
            fxWallScale=shot.Pellets>1?1.2f:1f;
        }
        float along;
        var target=FxWalkerOnRay(origin,dir,wallDist,out along);
        float reach=Mathf.Min(wallDist,25f);
        if(target!=null && along<reach) reach=along;

        if(explosive)
        {
            // Mustang & Sally: fireball at the point of impact instead of tracer + chip.
            fx.Explosion(origin+dir*(reach+.2f));
            fxPendingWall=false;
            fxWallHit=false;
            return;
        }
        float width=shot.Pellets>1?.03f:selected==11?.04f:.02f;
        fx.Tracer(muzzleWorld,origin+dir*Mathf.Min(reach,25f),width);
        fxPendingWall=fxWallHit;
    }

    void FxHitEvent(bool head,bool killed)
    {
        LastHitHead=fxState!=null && fxState.KillLabel=="HEADSHOT";
        LastHitKill=killed;
        if(fxState==null || fx==null) return;
        fxPendingWall=false;
        Camera cam=lens!=null?lens:Camera.main;
        Vector3 origin,dir;
        if(cam!=null){origin=cam.transform.position;dir=cam.transform.forward;}
        else {origin=actor.position+Vector3.up*1.52f;dir=actor.forward;}
        bool melee=fxState.MeleeTime>.30f || fxState.KillLabel=="MELEE";

        if(killed)
        {
            var fallen=fxState.Fallen;
            int fresh=0;
            for(int i=0;i<fallen.Count;i++) if(fallen[i].fall<=.09f) fresh++;
            if(fresh>0 && fresh<=4)
            {
                for(int i=0;i<fallen.Count;i++)
                {
                    var w=fallen[i];
                    if(w.fall>.09f) continue;
                    bool wh=w.critical;
                    Vector3 p=w.position+Vector3.up*(wh?1.5f:1.15f)+w.heading*.1f;
                    fx.BloodHit(p,dir,wh,true,false);
                    fx.CorpseBlood(w.position,1f);
                    fx.DeathDust(w.position,.42f);
                }
                return;
            }
            if(fresh>4) return; // nuke / mass blast: the pickup tracker flashes once
        }

        var target=FxNearWalker(origin,dir,killed);
        bool isHead=head || (target!=null && target.critical) || fxState.KillLabel=="HEADSHOT";
        LastHitHead=isHead;
        if(target!=null)
        {
            Vector3 p=target.position+Vector3.up*(isHead?1.5f:1.15f)+target.heading*.1f;
            fx.BloodHit(p,dir,isHead,killed,melee);
            if(killed)
            {
                fx.CorpseBlood(target.position,1f);
                fx.DeathDust(target.position,.42f);
            }
        }
        else
        {
            fx.BloodHit(origin+dir*9f,dir,isHead,killed,melee);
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

    // Mirrors NightWatch's own shot cylinder test so the tracer ends on the walker it hit.
    NightWatch.Walker FxWalkerOnRay(Vector3 origin,Vector3 dir,float maxDist,out float along)
    {
        along=maxDist;
        NightWatch.Walker best=null;
        if(fxState==null) return null;
        var list=fxState.Enemies;
        float denom=Mathf.Max(.001f,1f-dir.y*dir.y);
        for(int i=0;i<list.Count;i++)
        {
            var e=list[i];
            if(e.age<.5f) continue;
            var offset=e.PoseOrigin-origin;
            float a=Vector3.Dot(new Vector3(offset.x,0f,offset.z),new Vector3(dir.x,0f,dir.z))/denom;
            if(a<=0f || a>=along) continue;
            Vector3 p=dir*a-offset;
            if(p.y<.03f || p.y>1.86f || p.x*p.x+p.z*p.z>.115f) continue;
            along=a;best=e;
        }
        return best;
    }

    static float FxRayScore(Vector3 origin,Vector3 dir,Vector3 p)
    {
        float along=Vector3.Dot(p-origin,dir);
        if(along<.1f) along=.1f;
        Vector3 perp=p-(origin+dir*along);
        return along+perp.sqrMagnitude*.5f;
    }

    NightWatch.Walker FxNearWalker(Vector3 origin,Vector3 dir,bool killed)
    {
        NightWatch.Walker best=null;
        float bestScore=float.MaxValue;
        var enemies=fxState.Enemies;
        for(int i=0;i<enemies.Count;i++)
        {
            var e=enemies[i];
            if(e.age<.5f) continue;
            if(!killed && e.stagger<=0f && fxState.Hit<=0f) continue;
            float s=FxRayScore(origin,dir,e.PoseOrigin);
            if(s<bestScore){bestScore=s;best=e;}
        }
        if(best==null)
        {
            var fallen=fxState.Fallen;
            for(int i=fallen.Count-1;i>=0;i--)
            {
                var w=fallen[i];
                if(w.fall>.4f) continue;
                float s=FxRayScore(origin,dir,w.PoseOrigin);
                if(s<bestScore){bestScore=s;best=w;}
            }
        }
        return best;
    }
}
