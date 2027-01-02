using System.Collections.Generic;
using UnityEngine;

// WS-7: fills the WS-4 combat-FX hooks. Owns the pooled Fx instance and turns
// NightWatch state (shots, hits, kills, footsteps, pickups, perks, power, box) into
// pooled particle/quad/light/decal effects. Nothing here allocates per frame.
public sealed partial class WatchView
{
    // Muzzle star / smoke / light scale, indexed like NightWatch.Catalogue.
    static readonly float[] FxMuzzleScale={.85f,.78f,1.25f,.90f,1.00f,.82f,.95f,.78f,.88f,.90f,1.15f,1.45f,.8f,1.15f,1f,.84f,.85f,.92f,1.05f,1.0f,1.15f,1.0f,1.5f,.8f,.74f,1.3f,.92f,1.0f,.88f,1.05f,1.3f,.84f,.76f,.8f,.7f,.9f,1.15f,1.6f,0f};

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
        MarkRound(state);
        fx.Tick(Time.deltaTime,actor.position);
        FxFootsteps(state);
        FxSparrows(state);
        FxRewards(state);
        fxLastShots=state.Shots;
    }

    // The Ray Gun's own colours: green, and the blue of a cornflower once it is Pack-a-Punched.
    internal static Color BoltTint(bool packed)=>packed?new(.22f,.42f,1f,1f):new(.24f,1f,.12f,1f);
    internal static bool IsBoltGun(int gun)=>gun>=0 && NightWatch.Catalogue[gun].Class==NightWatch.WeaponClass.Energy;

    // The wind of the Klap v/d molenwiek: pale as the sky, and the colour of a stormy sunset once it is Pack-a-Punched.
    internal static Color WindTint(bool packed)=>packed?new(1f,.55f,.22f,1f):new(.62f,.88f,1f,1f);
    internal static bool IsWindGun(int gun)=>gun>=0 && NightWatch.Catalogue[gun].Class==NightWatch.WeaponClass.Wind;

    internal void BlastAt(Vector3 p,NightWatch.Burn burn)
    {
        if(burn==NightWatch.Burn.White){FlashAt(p);return;}
        NoteBlast(p,burn==NightWatch.Burn.Fire);
        if(burn!=NightWatch.Burn.Fire)
        {
            fx?.BoltBurst(p,BoltTint(burn==NightWatch.Burn.Blue));
            if(bank!=null) Carry(bank.Pick("ray_blast"),p,.8f,(burn==NightWatch.Burn.Blue?1.12f:1)*Random.Range(.95f,1.05f),60);
            return;
        }
        fx?.Explosion(p);
        if(bank==null) return;
        Carry(bank.Pick("explosion"),p,1,Random.Range(.94f,1.06f),80);
        ShockBy(p);
    }

    internal void BloodAt(Vector3 p,bool head,bool killed,bool melee)
    {
        if(killed) NoteKill(p,head,melee);
        if(melee && bank!=null) Near("knife_hit",p,killed?.86f:.66f,killed?.84f:Random.Range(.96f,1.06f));
        // Your own blood would only cover the view.
        if(fx==null || Contest && (p-lens.transform.position).sqrMagnitude<1.2f) return;
        fx.BloodHit(p,(p-actor.position).normalized,head,killed,melee);
    }

    int markedRound=-1,markedGates;
    // Players who hunt each other must not read the walls, so there everything fades as before.
    void MarkRound(NightWatch state)
    {
        fx.Lasting=!Contest && GraphicsLevel.Current.Remains>2;
        int gates=(state.StreetOpen?1:0)+(state.MillOpen?2:0)+(state.ChurchOpen?4:0)+(state.ShortcutOpen?8:0);
        // A gate that opens would leave its marks hanging in the air.
        if(state.Round==markedRound && gates==markedGates) return;
        if(markedRound>=0) fx.FadeMarks();
        if(state.Round!=markedRound) foreach(var body in bodies) if(body.Remains) body.Sink();
        markedRound=state.Round;markedGates=gates;
    }

    void FxShotEvent(Vector3 muzzleWorld,bool lastShot)
    {
        if(fxState==null || fx==null) return;
        int selected=System.Array.IndexOf(NightWatch.Catalogue,fxState.Current);
        if(selected<0) selected=0;
        Camera cam=lens!=null?lens:Camera.main;
        var dir=cam!=null?cam.transform.forward:actor.forward;
        float scale=FxMuzzleScale[Mathf.Clamp(selected,0,FxMuzzleScale.Length-1)];
        if(IsBoltGun(selected)) fx.BoltFlash(muzzleWorld,dir,BoltTint(fxState.Packed),blaster);
        else if(!IsWindGun(selected) && scale>0) fx.Muzzle(muzzleWorld,blaster.forward,scale,lastShot,blaster,fxState.Packed?PackTint:null);
        if(!fxState.Current.LadderOnly) Eject(selected);

        bool audible=true;
        foreach(var trace in fxState.Traces)
        {
            int surface=TraceSurface(trace);
            DrawTrace(muzzleWorld,trace.end,trace.normal,selected,fxState.Packed,surface,audible);
            if(surface>=0) audible=false;
        }
    }

    // Surface id of the wall a bullet struck, or -1 for flesh, open air and explosive rounds.
    internal static int TraceSurface(in NightWatch.Trace trace)=>
        trace.wall==null || !trace.wall.enabled || !trace.wall.gameObject.activeInHierarchy || trace.explosive?-1:
        trace.normal.y>.5f && trace.end.y<.3f && Wading.Wet(trace.end)?Fx.Water:FxSurface(trace.wall,trace.normal);

    // One bullet's trail and wall impact, for the local gun and for shots reported by the host.
    internal void DrawTrace(Vector3 muzzle,Vector3 end,Vector3 normal,int gun,bool packed,int surface,bool audible)
    {
        NoteTrace(muzzle,end,gun);
        if(fx==null) return;
        var weapon=NightWatch.Catalogue[gun];
        if(weapon.Class==NightWatch.WeaponClass.Launcher)
        {
            fx.FlyBolt(muzzle,end,NightWatch.ProjectileSpeed(weapon),new Color(1,.38f,.06f));
            return;
        }
        if(weapon.Class==NightWatch.WeaponClass.Crossbow)
        {
            fx.Tracer(muzzle,end,.016f,new Color(.72f,.55f,.27f));
            return;
        }
        if(IsBoltGun(gun)){fx.FlyBolt(muzzle,end,NightWatch.BoltSpeed,BoltTint(packed));return;}
        if(IsWindGun(gun)){fx.Gust(muzzle,end,WindTint(packed));return;}
        bool pellet=NightWatch.Catalogue[gun].Class==NightWatch.WeaponClass.Shotgun;
        fx.Tracer(muzzle,end,pellet?.03f:NightWatch.Catalogue[gun].Class==NightWatch.WeaponClass.Sniper?.04f:.02f,packed?PackTint:null);
        if(surface<0) return;
        fx.Impact(end,normal,surface,pellet?1.2f:1);
        if(audible) AudioImpact(end,surface is Fx.Masonry or Fx.Metal or Fx.Hull);
    }

    void FxHitEvent(bool head,bool killed)
    {
        LastHitHead=head || fxState!=null && fxState.KillLabel=="HEADSHOT";
        LastHitKill=killed;
        if(!killed || fx==null || fxState==null) return;
        foreach(var w in fxState.Fallen)
        {
            // A bird is still in the air. It bleeds where it comes down (FallenAudio), and a villager
            // where it comes to rest (WatchView.Bodies).
            if(w.fall>.09f || w.sparrow || !w.pig) continue;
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
    // Who is climbing out of the ground now. Each makes the sound of breaking stone once.
    readonly HashSet<NightWatch.Walker> digging=new();
    void FxFootsteps(NightWatch state)
    {
        // Those who were shot on their way up stay in the list, so it starts anew now and then.
        if(digging.Count>40) digging.Clear();
        else if(digging.Count>0) digging.RemoveWhere(e=>e.gateLift>-.1f);
        foreach(var e in state.Enemies)
        {
            if(e.gateLift>-.1f || e.position.y>.6f || e.sparrow || (e.position-actor.position).sqrMagnitude>784) continue;
            // Those who climb through a window stand low as well.
            bool window=false;
            foreach(var opening in NightWatch.Windows) window|=(opening.point-e.position).sqrMagnitude<1.4f;
            if(window) continue;
            if(Random.value<Time.deltaTime*11) fx.Dig(e.position);
            if(bank==null || !digging.Add(e)) continue;
            Near("impact_stone",e.position,.8f,Random.Range(.5f,.62f));
        }
        // The bodies are handed out in the order of the list, birds and pigs from pools of their own.
        int used=0;
        for(int i=0;i<state.Enemies.Count && used<cast.Count;i++)
        {
            var e=state.Enemies[i];
            if(e.sparrow || e.pig || !cast[used++].Stepped) continue;
            if((e.position-actor.position).sqrMagnitude>784f) continue;
            if(Wading.Wet(e.position)) fx.Splash(e.position,e.runner);else fx.FootDust(e.position+Vector3.up*.05f,e.runner);
        }
        foreach(var pig in pigs)
        {
            var e=pig.Owner;
            if(e==null || !pig.Beats && !pig.Rakes || (e.position-actor.position).sqrMagnitude>784f) continue;
            // Clods fly back from the hoof that rakes, and from all of them in a gallop.
            fx.FootDust(e.position+e.Flat*(pig.Rakes?.15f:-.3f)+Vector3.up*.05f,true);
            if(pig.Rakes || e.Runs) fx.FootDust(e.position-e.Flat*.1f+Vector3.up*.08f,true);
        }
    }

    // Hell mussen: the flock sheds embers off its smouldering feathers, and embers drift
    // through the air around the player all round. Both draw from the pool's fire system
    // (through Fx.Ember) so the particle budget and pool reset stay in one owner.
    readonly NightWatch.Walker[] sparrowEmberPick=new NightWatch.Walker[8];
    float sparrowCoalCarry,sparrowAirCarry;

    void FxSparrows(NightWatch state)
    {
        if(fx==null) return;
        float dt=Mathf.Clamp(Time.deltaTime,0f,.1f);
        int picks=0;
        float rate=0f;
        for(int i=0;i<state.Enemies.Count && picks<sparrowEmberPick.Length;i++)
        {
            var e=state.Enemies[i];
            if(!e.sparrow || e.hp<=0) continue;
            float sq=(e.PoseOrigin-actor.position).sqrMagnitude;
            if(sq>1600f) continue;
            sparrowEmberPick[picks++]=e;
            rate+=sq<196f?(e.Tucked?30f:14f):6f;
        }
        sparrowCoalCarry+=dt*rate;
        while(sparrowCoalCarry>=1f && picks>0)
        {
            sparrowCoalCarry-=1f;
            var e=sparrowEmberPick[(int)(Random.value*picks)%picks];
            Vector3 flat=e.Flat,right=new Vector3(flat.z,0,-flat.x);
            float reach=e.Tucked || e.attack==NightWatch.Attack.Eat?.6f:2.2f;
            Vector3 p=e.PoseOrigin+Vector3.up*(Random.value*.4f-.25f)-flat*(.6f*Random.value)+right*((Random.value-.5f)*reach);
            Vector3 v=-flat*(.35f+Random.value*.7f)+right*((Random.value-.5f)*.4f)+Vector3.up*(.6f+Random.value*.9f);
            fx.Ember(p,v,.028f+Random.value*.026f,.55f+Random.value*.6f);
        }
        if(sparrowCoalCarry>3f) sparrowCoalCarry=3f;
        bool round=state.SparrowRound && state.State==NightWatch.Phase.Wave;
        if(!round)
        {
            sparrowAirCarry=0f;
            return;
        }
        sparrowAirCarry+=dt*22f;
        int air=(int)sparrowAirCarry;
        sparrowAirCarry-=air;
        Camera cam=lens!=null?lens:Camera.main;
        if(cam==null) return;
        Vector3 fwd=cam.transform.forward;fwd.y=0;
        if(fwd.sqrMagnitude<.001f) fwd=Vector3.forward;
        fwd.Normalize();
        Vector3 side=new Vector3(fwd.z,0,-fwd.x);
        for(int i=0;i<air;i++)
        {
            Vector3 p=cam.transform.position+fwd*(2.5f+Random.value*11f)+side*((Random.value-.5f)*13f)+Vector3.up*(Random.value*3.4f-1.2f);
            Vector3 v=new Vector3((Random.value-.5f)*.7f,.5f+Random.value*.8f,(Random.value-.5f)*.7f);
            fx.Ember(p,v,.035f+Random.value*.04f,1.2f+Random.value*1.2f);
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

    // What the colliders of the village are made of, by a part of their name.
    static readonly string[] MetalNames={"Hatchback","Van","Abandoned vehicle","Iron fence","Lamp post","Pack-a-Punch","Juggernog","Side passage post",
        "Hall bells","Truck","Bin","Container","OPLOO ORANJE","MULE KICK","DOUBLE TAP","DEADSHOT","Bus pole","Pump"};
    static readonly string[] WoodNames={"Trunk","Door","Pew","Oak","Timber","Picket","Picnic","Mill bench","Stair rail","Handrail","Coffee table","Table","Menu board","Notice","Roadblock"};
    static bool Named(string name,string[] parts)
    {
        foreach(string part in parts) if(name.IndexOf(part,System.StringComparison.Ordinal)>=0) return true;
        return false;
    }
    static int FxSurface(Collider c,Vector3 normal)
    {
        string n=c!=null?c.name:"";
        // A mark would stay behind in the air when the bus drives off.
        if(n=="Bus") return Fx.Hull;
        if(Named(n,MetalNames)) return Fx.Metal;
        if(n.StartsWith("BAG ") || n=="House" || n.IndexOf("Sint Matthias",System.StringComparison.Ordinal)>=0
            || n.IndexOf("Korenbloem",System.StringComparison.Ordinal)>=0) return Fx.Masonry;
        if(Named(n,WoodNames)) return Fx.Wood;
        if(n.IndexOf("Foliage",System.StringComparison.Ordinal)>=0 || n.IndexOf("Hedge",System.StringComparison.Ordinal)>=0
            || n=="Grass") return Fx.Foliage;
        if(n.StartsWith("PDOK") || normal.y>.6f) return Fx.Ground;
        return Fx.Masonry;
    }

}
