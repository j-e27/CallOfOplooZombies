using System.Collections.Generic;
using UnityEngine;

// The Klap v/d molenwiek, the Oploo wonder weapon: a miller's staff whose sails throw one gust of wind. It kills
// everything close in front of the shooter in any round, and knocks over what stands further off.
public sealed partial class NightWatch
{
    // The gust starts as wide as the shooter's arms and opens like a funnel.
    const float GustMouth=1.3f,GustSpread=.38f,GustPackedSpread=.50f;
    // Beyond the killing range it still knocks zombies back, up to this many times as far.
    const float GustReach=2;
    // Black Ops stops paying at 300 points a shot, or one trigger pull would buy a perk.
    const int GustPay=300;
    static float GustRange(Gear gun,bool packed)=>gun.MaxRange*(packed?1.4f:1);

    public sealed partial class Walker
    {
        // How the wind carries this one: a body in the air, or a survivor pushed back on its feet.
        internal Vector3 fling,shove;
        internal float floor;
    }

    // Is this point in the funnel, and how far along it?
    static bool InGust(Vector3 eye,Vector3 aim,Vector3 to,bool packed,out float along)
    {
        var d=to-eye;
        along=Vector3.Dot(d,aim);
        if(along<=0) return d.sqrMagnitude<GustMouth*GustMouth*.5f;
        return (d-aim*along).magnitude<GustMouth+along*(packed?GustPackedSpread:GustSpread);
    }

    void Gust(Vector3 eye,Vector3 aim)
    {
        var gun=Current;
        float kill=GustRange(gun,Packed),reach=kill*GustReach;
        damageByWalker.Clear();
        Traces.Clear();
        bool blocked=ShotCast(eye,aim,out var wall,kill);
        if(blocked) SceneryHit?.Invoke(this,wall);
        Glazing.Shot(eye,aim,blocked?wall.distance:kill,blocked,out _);
        int paid=0,cap=Double>0?GustPay*2:GustPay;
        for(int i=active.Count-1;i>=0;i--)
        {
            var e=active[i];
            if(e.age<.5f) continue;
            var centre=BlastCentre(e);
            var seen=SeenAt(e,centre);
            if(!InGust(eye,aim,seen,Packed,out float along) || along>reach) continue;
            if(SightBlocked(eye,seen)) continue;
            if(e.rival!=null)
            {
                if(along<=kill) Wound(e.rival,e.rival.survivor.MaxHealth,false,GunIndex);
                continue;
            }
            // With Insta-Kill the whole reach of the gust is deadly.
            if(along>kill && Instant<=0)
            {
                var away=Vector3.ProjectOnPlane(seen-eye,Vector3.up).normalized;
                e.shove=away*Mathf.Lerp(9,5,(along-kill)/(reach-kill));
                e.stagger=e.sparrow?.8f:1.7f;
                e.swing=0;e.critical=false;
                continue;
            }
            stats.dealt=RunStats.Add(stats.dealt,e.hp);
            stats.Kill();
            e.hp=0;e.swing=0;e.critical=false;
            e.MarkHit(centre,false,true);
            FleshHit?.Invoke(centre,false,true,false);
            Hit=.12f;
            active.Remove(e);fallen.Add(e);Cleared++;
            Launch(e,GustPush(e.slot,eye,seen,aim));
            RecordKill(gun,false);
            if(e.sparrow) SparrowDown(e); else if(!e.Special) Drop(e.position);
            if(e.nestOwner!=null) continue;
            int award=Mathf.Min(Double>0?100:50,cap-paid);
            paid+=award;
            if(award>0) Earn(award,"KILL");
        }
        // The view draws the gust from the staff to here.
        BlowGiant(eye,aim,kill,Packed);
        Traces.Add(new Trace(eye+aim*(blocked?wall.distance:kill),blocked?wall:default,true));
        Fired?.Invoke(this);
    }

    // The same sum on the host and on every guest, so all of them see a body fly the same way.
    static Vector3 GustPush(int slot,Vector3 eye,Vector3 at,Vector3 aim)
    {
        var away=Vector3.ProjectOnPlane((at-eye).normalized+aim,Vector3.up);
        away=away.sqrMagnitude<.01f?Vector3.forward:away.normalized;
        float near=1-Mathf.Clamp01(Vector3.Distance(eye,at)/16);
        float turn=((slot*37&31)/31f-.5f)*24;
        return Quaternion.AngleAxis(turn,Vector3.up)*away*(7+6*near+(slot*13&7)*.25f)+Vector3.up*(3.2f+1.8f*near+(slot*7&3)*.4f);
    }
    static void Launch(Walker e,Vector3 push)
    {
        // Someone who rode along in the bus stays on its floor.
        if(e.aboard) return;
        if(e.sparrow) Unhook(e);
        else e.floor=e.position.y;
        e.fling=push;
        // They look at what hit them, and land on their backs.
        e.heading=-Vector3.ProjectOnPlane(push,Vector3.up).normalized;
    }
    // A body in the air. It stops at a wall and comes down on whatever is below it.
    static void Sail(Walker e,float dt)
    {
        if(e.fling==Vector3.zero || dt<=0) return;
        e.fling+=Vector3.down*(11*dt);
        var step=e.fling*dt;
        var flat=new Vector3(step.x,0,step.z);
        float length=flat.magnitude;
        if(length>1e-5f && Physics.SphereCast(e.position+Vector3.up*(e.sparrow?0:.7f),.25f,flat/length,out var wall,length+.05f,1,QueryTriggerInteraction.Ignore))
        {
            // Slap against it and slide down.
            var back=Vector3.ProjectOnPlane(wall.normal,Vector3.up).normalized*.8f;
            e.fling=new Vector3(back.x,Mathf.Min(e.fling.y,0),back.z);
            step=new Vector3(0,step.y,0);
        }
        var to=e.position+step;
        if(step.y<0)
        {
            bool ground=Physics.Raycast(e.position+Vector3.up*.6f,Vector3.down,out var under,.6f-step.y,1,QueryTriggerInteraction.Ignore);
            if(ground || to.y<=e.floor)
            {
                to.y=ground?under.point.y:e.floor;
                e.fling=Vector3.zero;
            }
        }
        e.position=to;
    }
    // Pushed back on its feet, never through a wall or off the paths it can walk.
    void Reel(Walker e,float dt)
    {
        if(e.Airborne)
        {
            // Blown off course, up and away from the shooter.
            e.velocity=e.shove+Vector3.up*4;
            e.shove=Vector3.zero;
            Away(e);
            return;
        }
        var to=e.position+e.shove*dt;
        if(e.breaching || e.entry>=0 || e.aboard || !paths.CanPass(e.position,to)){e.shove=Vector3.zero;return;}
        e.position=to;
        e.shove=Vector3.MoveTowards(e.shove,Vector3.zero,14*dt);
    }

    // Guests only hear that a walker is gone. They keep the last gusts, to see which bodies the wind took.
    sealed class Gale{public Vector3 eye,aim;public float reach,age;public bool packed;}
    const float GaleLife=.5f;
    readonly List<Gale> gales=new(4);
    internal void NoteGale(Vector3 eye,Vector3 end,bool packed)
    {
        if((end-eye).sqrMagnitude<.01f) return;
        var gun=System.Array.Find(Catalogue,g=>g.Class==WeaponClass.Wind);
        gales.Add(new Gale{eye=eye,aim=(end-eye).normalized,reach=GustRange(gun,packed)*(Instant>0?GustReach:1)+1,packed=packed});
    }
    void Catch(Walker e)
    {
        if(gales.Count==0 || e.fling!=Vector3.zero || e.fall>GaleLife || e.floor!=0) return;
        var centre=BlastCentre(e);
        foreach(var g in gales)
        {
            if(!InGust(g.eye,g.aim,centre,g.packed,out float along) || along>g.reach) continue;
            Launch(e,GustPush(e.slot,g.eye,centre,g.aim));
            // Marks a body that has flown, also when it took off from height zero.
            if(e.floor==0) e.floor=.001f;
            return;
        }
    }

    internal bool VerifyGust()
    {
        const float dt=1f/60;
        var gun=System.Array.Find(Catalogue,g=>g.Class==WeaponClass.Wind);
        var origin=new Vector3(0,200,0);
        var eye=origin+Vector3.up*1.52f;
        bool data=gun.Size==2 && Gear.ReserveCount(gun,false,2)==12 && gun.PackedSize==4 && Gear.ReserveCount(gun,true,4)==24;
        void Arm(bool packed)
        {
            Reset();
            Equip(gun);
            Packed=packed;
            Ammo=Capacity;
            Reserve=Gear.ReserveCount(gun,packed,Ammo);
            ReadyIn=0;aimHold=1;
            lastPlayer=origin;
            active.Clear();
        }
        Walker Stand(float x,float z,int slot=0)
        {
            var w=new Walker{slot=slot,position=origin+new Vector3(x,0,z),heading=Vector3.back,hp=1000000,age=1};
            active.Add(w);
            return w;
        }
        // One gust clears the crowd in front, whatever its health, and leaves the rest alone.
        Arm(false);
        for(int i=0;i<10;i++) Stand((i%5-2)*.8f,3+i/5*4,i);
        var behind=Stand(0,-3);
        var side=Stand(9,4);
        var far=Stand(0,16);
        var beyond=Stand(0,30);
        int points=Points;
        Trigger(eye,Vector3.forward,true);
        bool clears=Cleared==10 && active.Count==4 && Ammo==1 && Traces.Count==1 && Health==MaxHealth &&
            runWeaponKills.TryGetValue(gun,out int kills) && kills==10;
        bool pay=Points==points+GustPay;
        bool edge=behind.hp==1000000 && behind.stagger<=0 && side.stagger<=0 && beyond.stagger<=0 &&
            far.hp==1000000 && far.stagger>1 && far.shove.z>3;
        // The bodies fly away from the shooter, come down and stay down.
        var body=fallen[0];
        var from=body.position;
        float top=0;
        for(int i=0;i<110;i++){Sail(body,dt);top=Mathf.Max(top,body.position.y-from.y);}
        bool flies=top>.5f && top<3 && body.position.z-from.z>4 && body.position.z-from.z<16 &&
            body.fling==Vector3.zero && Mathf.Abs(body.position.y-from.y)<.01f;
        // A guest sees the same flight, worked out from the shot alone.
        var guest=new NightWatch(new HousePaths());
        guest.fallen.Clear();
        var copy=new Walker{slot=body.slot,position=from,heading=Vector3.back};
        guest.fallen.Add(copy);
        guest.NoteGale(eye,Traces[0].end,false);
        for(int i=0;i<110;i++) guest.AgeBodies(dt);
        bool shared=Vector3.Distance(copy.position,body.position)<.6f && guest.gales.Count==0;
        var untouched=new Walker{slot=3,position=origin+Vector3.forward*4,heading=Vector3.back};
        guest.fallen.Add(untouched);
        guest.AgeBodies(dt);
        shared &= untouched.position==origin+Vector3.forward*4;
        // Pack-a-Punch reaches further. Insta-Kill makes the outer half deadly too.
        Arm(true);
        Stand(0,14);
        Trigger(eye,Vector3.forward,true);
        bool packs=Cleared==1 && Ammo==3;
        Points=20000;Powered=true;
        packs &= !BuyPack() && Points==20000 && Fitted==Mod.None;
        Arm(false);
        Instant=5;
        Stand(0,18);
        Trigger(eye,Vector3.forward,true);
        packs &= Cleared==1;
        // Walls give shelter, and stop the bodies.
        Arm(false);
        var cover=GameObject.CreatePrimitive(PrimitiveType.Cube);
        cover.transform.position=origin+new Vector3(0,1.5f,6);
        cover.transform.localScale=new Vector3(8,3,.4f);
        Physics.SyncTransforms();
        var safe=Stand(0,8);
        var caught=Stand(0,3);
        Trigger(eye,Vector3.forward,true);
        for(int i=0;i<110;i++) Sail(caught,dt);
        bool wall=safe.hp==1000000 && safe.stagger<=0 && caught.hp<=0 && caught.position.z<5.8f && caught.position.z>4;
        cover.SetActive(false);
        Object.Destroy(cover);
        Reset();
        int drawn=0;
        const int Rolls=4000;
        for(int i=0;i<Rolls;i++) if(DrawFromBox()==gun) drawn++;
        float odds=drawn/(float)Rolls;
        bool box=odds>.012f && odds<.055f;
        Reset();
        bool ok=data && clears && pay && edge && flies && shared && packs && wall && box;
        Debug.Log($"Wiekslag data={data} clears={clears} pay={pay} edge={edge} flies={flies} ({top:F1} m up) guest={shared} "+
            $"packed={packs} wall={wall} box={box} ({odds:P1}) passed={ok}");
        return ok;
    }
}
