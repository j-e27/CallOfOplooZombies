using UnityEngine;

public sealed partial class NightWatch
{
    internal sealed class Canister
    {
        public Vector3 position,velocity;
        public float fuse;
        public bool active,landed;
    }
    internal readonly Canister frag=new(),lure=new();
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
    internal System.Action<Vector3> Explosion;
    internal System.Action<Vector3,bool,bool,bool> FleshHit;
    void ResetEquipment()
    {
        remoteSignal.active=false;Frags=2;Lures=1;
        frag.active=lure.active=Cooking=false;
    }
    public void EquipmentInput(bool press,bool hold,bool tactical,Vector3 feet,Vector3 aim)
    {
        if(Finished || RespawnPending) return;
        var origin=feet+Vector3.up*(EyeHeight-.14f);
        if(!Cooking && handsBusy<=0 && Reload<=0 && MeleeTime<=0)
        {
            if(press && Frags>0 && !frag.active)
            {
                Frags--;Cooking=frag.active=true;
                frag.landed=false;frag.fuse=3;
            }
            else if(tactical && Lures>0 && !lure.active)
            {
                Lures--;lure.active=true;lure.landed=false;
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
        if(wall.normal.y<.55f || item==frag && item.velocity.magnitude>1.5f) return;
        item.landed=true;
        if(item==lure)
        {
            if(!paths.Connected(item.position) || !HousePaths.WalkerClear(item.position))
            {
                item.active=false;
                Notify("Lure out of reach");
            }
            else item.fuse=7;
        }
    }
    void TickEquipment(float dt)
    {
        if(lure.active)
        {
            Fly(lure,dt);
            if((lure.fuse-=dt)<=0) lure.active=false;
        }
        if(!frag.active) return;
        if(!Cooking) Fly(frag,dt);
        if((frag.fuse-=dt)>0) return;
        Cooking=frag.active=false;
        Detonate(frag.position,4.8f,850,false);
    }
    void Detonate(Vector3 point,float radius,int damage,bool gun)
    {
        Explosion?.Invoke(point);
        float Exposure(Vector3 to)
        {
            float distance=Vector3.Distance(point,to);
            if(distance>=radius || Physics.Linecast(point,to,1,QueryTriggerInteraction.Ignore)) return 0;
            return Mathf.Clamp01((radius-distance)/(.77f*radius));
        }
        for(int i=active.Count-1;i>=0;i--)
        {
            var e=active[i];
            if(e.age<.5f || gun && damageByWalker.ContainsKey(e)) continue;
            var centre=e.PoseOrigin+Vector3.up*(e.hound?.45f:e.crawler?.34f:.88f);
            float strength=Exposure(sight==null?centre:centre+Seen(e).origin-e.PoseOrigin);
            if(strength<=0) continue;
            e.hp-=Instant>0?e.hp:Mathf.CeilToInt(strength*damage);
            e.stagger=.32f;e.swing=0;e.critical=false;
            e.MarkHit(centre,false,e.hp<=0);
            FleshHit?.Invoke(centre,false,e.hp<=0,false);
            Hit=.12f;
            if(e.hp>0){if(!e.hound && strength>.55f)e.crawler=true;continue;}
            active.RemoveAt(i);fallen.Add(e);Cleared++;
            if(gun) RecordKill(Current,false);
            if(e.hound) HoundDown(e); else Drop(e.position);
            int award=Double>0?100:50;
            Earn(award,"EXPLOSIVE");
        }
        float self=Exposure(lastPlayer+Vector3.up*(EyeHeight*.72f));
        if(self>0 && Hurt<=0) StrikePlayer(Mathf.CeilToInt((gun?110:160)*self));
    }
}
