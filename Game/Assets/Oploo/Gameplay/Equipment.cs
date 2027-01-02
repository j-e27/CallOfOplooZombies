using UnityEngine;

public sealed partial class NightWatch
{
    internal sealed class Canister
    {
        public Vector3 position,velocity;
        public float fuse;
        public bool active,landed,eaten;
        // What is left of the seeds: 1 is a full pile.
        public float food;
    }
    internal Canister frag=new(),previousFrag=new();
    internal readonly Canister lure=new();
    // Seconds that a pile of mussenvoer keeps the horde busy, and how close they stand to eat it.
    internal const float FeedTime=7,FeedReach=1.17f;
    const int MaxFrags=2,MaxLures=1;
    public int Frags{get;private set;}
    public int Lures{get;private set;}
    public bool Cooking{get;private set;}
    Canister Signal
    {
        get
        {
            if(remoteSignal.active) return remoteSignal;
            Canister chosen=lure.active && lure.landed?lure:null;
            if(squad!=null) foreach(var mate in squad)
            {
                var other=mate.survivor?.lure;
                if(other!=null && other.active && other.landed && (chosen==null || other.fuse>chosen.fuse)) chosen=other;
            }
            return chosen;
        }
    }
    public bool LureActive=>Signal!=null;
    internal Vector3 DecoyPosition=>Signal.position;
    internal enum Burn : byte { Fire,Green,Blue,White }
    internal System.Action<Vector3,Burn> Explosion;
    internal System.Action<Vector3,bool,bool,bool> FleshHit;
    void ResetEquipment()
    {
        remoteSignal.active=false;Frags=MaxFrags;Lures=MaxLures;
        previousFrag.active=frag.active=lure.active=Cooking=false;
        bolts.Clear();
    }
    public void EquipmentInput(bool press,bool hold,bool tactical,Vector3 feet,Vector3 aim)
    {
        if(Finished || RespawnPending) return;
        var origin=feet+Vector3.up*(EyeHeight-.14f);
        if(!Cooking && handsBusy<=0 && Reload<=0 && MeleeTime<=0)
        {
            if(press && Frags>0 && (!frag.active || !previousFrag.active) && FirstThrow==Throw.Grenade)
            {
                if(frag.active) (frag,previousFrag)=(previousFrag,frag);
                Frags--;Cooking=frag.active=true;
                frag.landed=false;frag.fuse=3;
            }
            else if(Versus){if(press || tactical) Toss(!press,origin,aim);}
            else if(tactical && Lures>0 && !lure.active)
            {
                Lures--;lure.active=true;lure.landed=lure.eaten=false;lure.food=1;
                lure.position=origin;lure.velocity=aim*11+Vector3.up*2;
                lure.fuse=3;
                LowerWeapon(.38f);
            }
        }
        if(!Cooking) return;
        frag.position=origin;
        LowerWeapon(.32f);
        if(hold) return;
        Cooking=false;
        frag.velocity=aim*16+Vector3.up*2;
    }
    void Fly(Canister item,float dt)
    {
        if(item.landed || dt<=0) return;
        item.velocity+=Vector3.down*(15*dt);
        Vector3 step=item.velocity*dt;
        if(!Physics.SphereCast(item.position,.075f,step.normalized,out var wall,step.magnitude,9,QueryTriggerInteraction.Ignore))
        {
            item.position+=step;
            return;
        }
        item.position+=step.normalized*wall.distance+wall.normal*.004f;
        item.velocity=Vector3.Reflect(item.velocity,wall.normal)*.42f;
        if(wall.normal.y<.55f || item!=lure && item.velocity.magnitude>1.5f) return;
        item.landed=true;
        if(item==lure)
        {
            item.position=Spread(item.position);
            if(!paths.Connected(item.position) || !HousePaths.WalkerClear(item.position))
            {
                item.active=false;
                Notify("Nobody can reach the mussenvoer");
            }
            else item.fuse=FeedTime*2;
        }
    }
    // The heap is half a metre wide. Beside a tree or a wall it ends up on the nearest open ground,
    // so that it never lies hidden between the roots. Without open ground it stays where it fell.
    Vector3 Spread(Vector3 at)
    {
        for(int i=0;i<=36;i++)
        {
            var to=at+(i==0?Vector3.zero:Quaternion.Euler(0,i*30,0)*Vector3.forward*(.3f*((i+11)/12)));
            if(Physics.CheckCapsule(to+Vector3.up*.65f,to+Vector3.up*1.15f,.55f,1,QueryTriggerInteraction.Ignore)) continue;
            if(i>0)
            {
                if(Physics.Linecast(at+Vector3.up*.3f,to+Vector3.up*.3f,1,QueryTriggerInteraction.Ignore)) continue;
                if(!Physics.Raycast(to+Vector3.up*.25f,Vector3.down,out var under,.5f,1,QueryTriggerInteraction.Ignore) || under.normal.y<.55f) continue;
                to.y=under.point.y+.079f;
            }
            if(paths.Connected(to) && HousePaths.WalkerClear(to)) return to;
        }
        return at;
    }
    // Lands one bag against a pole at `at`, on open ground.
    internal bool VerifySpread(Vector3 at)
    {
        Reset();
        paths.Track(at);
        var open=Spread(at);
        var pole=new GameObject("Spread test").AddComponent<CapsuleCollider>();
        pole.radius=.16f;pole.height=4;
        pole.transform.position=open+new Vector3(.3f,1.8f,0);
        Physics.SyncTransforms();
        var beside=Spread(open);
        float gap=new Vector2(beside.x-open.x-.3f,beside.z-open.z).magnitude;
        Object.DestroyImmediate(pole.gameObject);
        Physics.SyncTransforms();
        bool ok=gap>.7f && Mathf.Abs(beside.y-open.y)<.2f && (Spread(open)-open).sqrMagnitude<1e-4f;
        Debug.Log($"Mussenvoer spread gap={gap:0.00} passed={ok}");
        Reset();
        return ok;
    }
    void TickEquipment(float dt)
    {
        TickBolts(dt);
        if(lure.active)
        {
            Fly(lure,dt);
            // The pile only gets smaller while something eats from it. Untouched, it lies there twice as long.
            if(lure.eaten) lure.food-=dt/FeedTime;
            lure.eaten=false;
            if((lure.fuse-=dt)<=0 || lure.food<=0) lure.active=false;
        }
        if(previousFrag.active)
        {
            Fly(previousFrag,dt);
            if((previousFrag.fuse-=dt)<=0)
            {
                previousFrag.active=false;
                Detonate(previousFrag.position,4.8f,850,false);
            }
        }
        if(!frag.active) return;
        if(!Cooking) Fly(frag,dt);
        if((frag.fuse-=dt)>0) return;
        Cooking=frag.active=false;
        Detonate(frag.position,4.8f,850,false);
    }
    // From 1 near the middle of a blast to 0 at its edge or behind cover.
    static float Exposure(Vector3 point,Vector3 to,float radius)
    {
        float distance=Vector3.Distance(point,to);
        if(distance>=radius || SightBlocked(point,to)) return 0;
        return Mathf.Clamp01((radius-distance)/(.77f*radius));
    }
    static Vector3 BlastCentre(Walker e)=>e.PoseOrigin+Vector3.up*(e.sparrow?0:e.pig?.5f:e.crawler?.34f:.88f-e.stoop);
    Vector3 SeenAt(Walker e,Vector3 centre)=>sight==null?centre:centre+Seen(e).origin-e.PoseOrigin;
    void Detonate(Vector3 point,float radius,int damage,bool gun)
    {
        Explosion?.Invoke(point,Burn.Fire);
        Glazing.Blast(point,radius);
        for(int i=active.Count-1;i>=0;i--)
        {
            var e=active[i];
            if(e.age<.5f || gun && damageByWalker.ContainsKey(e)) continue;
            var centre=BlastCentre(e);
            float strength=Exposure(point,SeenAt(e,centre),radius);
            if(strength>0) BlastWound(e,centre,Mathf.CeilToInt(strength*damage),strength,gun?Current:null);
        }
        BlastGiant(point,radius,damage);
        BlastGnomes(point,radius);
        BlastSelf(point,radius,gun?110:160);
    }
    // One walker's share of a blast. `weapon` gets the kill, if a gun caused it.
    void BlastWound(Walker e,Vector3 centre,int damage,float strength,Gear weapon)
    {
        if(e.rival!=null)
        {
            // A bolt that struck them has no blast strength of its own when they stand in cover.
            Wound(e.rival,Mathf.CeilToInt(strength*(weapon==null?FragDamage:weapon.Class==WeaponClass.Launcher?weapon.Base.BlastCentre:BoltDamage)*(e.rival.survivor.Tough?ToughBlast:1)),false,
                weapon==null?GrenadeKill:System.Array.IndexOf(Catalogue,weapon));
            FleshHit?.Invoke(centre,false,e.hp<=0,false);
            return;
        }
        NoteDamage(damage,e.hp);
        e.hp-=Instant>0?e.hp:damage;
        e.Flinch(.32f);e.critical=false;
        e.MarkHit(centre,false,e.hp<=0);
        FleshHit?.Invoke(centre,false,e.hp<=0,false);
        Hit=.12f;
        if(e.hp>0){if(!e.sparrow && !e.Special && strength>.55f)e.crawler=true;return;}
        active.Remove(e);fallen.Add(e);Cleared++;
        if(weapon!=null) RecordKill(weapon,false);
        stats.Kill();stats.blasts++;
        if(e.sparrow) SparrowDown(e); else if(!e.Special) Drop(e.position);
        if(e.nestOwner==null) Earn(Double>0?100:50,"EXPLOSIVE");
    }
    void BlastSelf(Vector3 point,float radius,int damage)
    {
        float self=Exposure(point,lastPlayer+Vector3.up*(EyeHeight*.72f),radius);
        if(self>0 && (Hurt<=0 || Versus)) StrikePlayer(Mathf.CeilToInt(damage*self));
    }
}
