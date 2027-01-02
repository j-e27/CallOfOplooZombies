using System.Collections.Generic;
using UnityEngine;

// The Ray Gun fires bolts that travel, unlike the bullets in Gunplay.cs. Each survivor's bolts
// live in that survivor's own simulation, so the host resolves its own and every guest's.
public sealed partial class NightWatch
{
    internal const float BoltSpeed=48;
    internal static float ProjectileSpeed(Gear gun)=>gun.Class switch {
        WeaponClass.Launcher=>26,WeaponClass.Crossbow=>42,_=>BoltSpeed};
    // The most one blast can take from the survivor who fired it.
    const int BoltSelfDamage=75;
    sealed class Bolt
    {
        public Vector3 at,direction;
        public float travelled,range;
        public Gear gun;
        public bool packed;
        // A guest's bolt keeps meeting the horde at the moment that guest is looking at.
        public Rewind sight;
        public double sightTime;
    }
    readonly List<Bolt> bolts=new(8);
    internal int BoltsFlying=>bolts.Count;

    void Launch(Vector3 eye,Vector3 aim)
    {
        uint seed=ShotSeed^((uint)Shots*0x9E3779B9u);
        var direction=SpreadAim(aim,CurrentSpread,ref seed);
        float range=Current.MaxRange;
        bolts.Add(new Bolt{at=eye,direction=direction,range=range,gun=Current,packed=Packed,sight=sight,sightTime=sightTime});
        // The view draws the bolt as far as the first wall. The blast ends it earlier.
        bool blocked=ShotCast(eye,direction,out var wall,range);
        damageByWalker.Clear();
        Traces.Clear();
        Traces.Add(new Trace(eye+direction*(blocked?wall.distance:range),blocked?wall:default,true));
        Fired?.Invoke(this);
    }

    void TickBolts(float dt)
    {
        var present=(sight,sightTime);
        for(int i=0;i<bolts.Count && !Finished;)
        {
            var bolt=bolts[i];
            bolt.sightTime+=dt;
            (sight,sightTime)=(bolt.sight,bolt.sightTime);
            if(Advance(bolt,dt)) i++;
            else bolts.RemoveAt(i);
        }
        (sight,sightTime)=present;
    }

    // Returns false once the bolt has burst or flown out of range.
    bool Advance(Bolt bolt,float dt)
    {
        // Start a little behind the bolt: a walker that ran over it since the last tick is still hit.
        var giantZone=ZoneHit.Torso;
        float back=Mathf.Min(.35f,bolt.travelled);
        float step=Mathf.Min(ProjectileSpeed(bolt.gun)*dt,bolt.range-bolt.travelled);
        var from=bolt.at-bolt.direction*back;
        bool blocked=ShotCast(bolt.at,bolt.direction,out var wall,step);
        float reach=back+(blocked?wall.distance:step);
        Walker struck=null;
        bool bronze=FaceGiant() && OnGiant(from,bolt.direction,ref reach,out giantZone);
        foreach(var e in active)
            if(e.age>=.5f && Intersect(Seen(e),from,bolt.direction,ref reach,out _)) struck=e;
        if(struck!=null) bronze=false;
        Glazing.Shot(bolt.at,bolt.direction,Mathf.Max(0,reach-back),blocked && struck==null && !bronze,out _);
        if(struck!=null || blocked || bronze)
        {
            if(struck==null && !bronze) SceneryHit?.Invoke(this,wall);
            if(bolt.gun.Class==WeaponClass.Crossbow)
            {
                if(struck?.rival!=null)
                {
                    Wound(struck.rival,struck.rival.survivor.MaxHealth,false,System.Array.IndexOf(Catalogue,bolt.gun));
                    FleshHit?.Invoke(from+bolt.direction*reach,false,struck.hp<=0,false);
                }
                return false;
            }
            // Burst just clear of what it hit, so the wall itself does not shield the horde.
            var point=from+bolt.direction*reach+(struck==null && !bronze?wall.normal:-bolt.direction)*.04f;
            Burst(point,bolt.gun,bolt.packed,struck);
            // A bolt is worth its direct hit to him, without the blast on top.
            var shot=bolt.gun.Fire(bolt.packed);
            int bossDamage=bolt.gun.Key=="straal"?Mathf.RoundToInt(shot.Close*.85f):shot.Close;
            if(bronze) WoundGiant(bossDamage,giantZone==ZoneHit.Head,point);
            else BlastGiant(point,shot.Splash,bossDamage/2);
            return false;
        }
        bolt.at+=bolt.direction*step;
        bolt.travelled+=step;
        return bolt.travelled<bolt.range-.001f;
    }

    void Burst(Vector3 point,Gear gun,bool packed,Walker struck)
    {
        var shot=gun.Fire(packed);
        Explosion?.Invoke(point,gun.Class==WeaponClass.Launcher?Burn.Fire:packed?Burn.Blue:Burn.Green);
        Glazing.Blast(point,shot.Splash);
        for(int i=active.Count-1;i>=0;i--)
        {
            var e=active[i];
            if(e.age<.5f) continue;
            var centre=BlastCentre(e);
            float strength=Exposure(point,SeenAt(e,centre),shot.Splash);
            if(strength<=0 && e!=struck) continue;
            float damage=strength>0?Mathf.Lerp(shot.BlastEdge,shot.BlastCentre,strength):0;
            if(e==struck) damage+=shot.Close;
            // A direct hit on a player always kills.
            if(e==struck && e.rival!=null){Wound(e.rival,e.rival.survivor.MaxHealth,false,System.Array.IndexOf(Catalogue,gun));continue;}
            BlastWound(e,centre,Mathf.CeilToInt(damage),strength,gun);
            // Black Ops pays 10 points for every zombie a blast wounds.
            if(e.hp>0 && e.rival==null && e.nestOwner==null) Earn(Double>0?20:10,"HIT");
        }
        BlastGnomes(point,shot.Splash);
        BlastSelf(point,shot.Splash,BoltSelfDamage);
    }

    internal bool VerifyBolts()
    {
        const float dt=1f/60;
        var gun=Catalogue[13];
        var origin=new Vector3(0,200,0);
        var eye=origin+Vector3.up*1.52f;
        bool data=gun.Class==WeaponClass.Energy && gun.Size==20 && Gear.ReserveCount(gun,false,20)==160 &&
            gun.PackedSize==30 && Gear.ReserveCount(gun,true,30)==150 && gun.HipSpread==0 && gun.Base.Close==1000 && gun.ReloadSeconds==3;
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
        Walker Stand(float x,float z,int hp)
        {
            var w=new Walker{position=origin+new Vector3(x,0,z),heading=Vector3.back,hp=hp,age=1};
            active.Add(w);
            return w;
        }
        int Fly(){int n=0;while(bolts.Count>0 && n<200){TickEquipment(dt);n++;}return n;}
        var chest=new Vector3(0,-.3f/12,1).normalized;

        // The bolt takes time, then one hit spreads over the group and pays for each of them.
        Arm(false);
        var first=Stand(0,12,3000);
        var beside=Stand(1.1f,12,3000);
        var far=Stand(6,12,3000);
        int points=Points;
        Trigger(eye,chest,true);
        bool travels=first.hp==3000 && bolts.Count==1 && Traces.Count==1 && Ammo==19;
        int flight=Fly();
        travels &= flight>12 && flight<18;
        int direct=3000-first.hp,splash=3000-beside.hp;
        bool spread=direct>2000 && direct<=2500 && splash>=300 && splash<1500 && far.hp==3000 && Points==points+20;
        // Kills count for the gun that fired, also when another one is in hand by then.
        Arm(false);
        Stand(0,12,150);Stand(.8f,12,150);
        points=Points;
        Trigger(eye,chest,true);
        Swap();
        Fly();
        bool credit=active.Count==0 && Cleared==2 && Points==points+100 && runWeaponKills.TryGetValue(gun,out int kills) && kills==2;
        // A walker that runs into the bolt between two ticks is not skipped.
        bool solid=true;
        for(int k=0;k<24;k++)
        {
            Arm(false);
            var runner=Stand(0,9+k*.033f,5000);
            Trigger(eye,chest,true);
            for(int n=0;n<60 && bolts.Count>0;n++){runner.position+=Vector3.back*4.6f*dt;TickEquipment(dt);}
            solid &= runner.hp<4000;
        }
        // Up close it hurts, at a distance it does not, and it never takes more than 75.
        Arm(false);
        Stand(0,1.4f,5000);
        Trigger(eye,chest,true);Fly();
        int burn=MaxHealth-Health;
        Arm(false);
        Stand(0,7,5000);
        Trigger(eye,chest,true);Fly();
        bool self=burn>20 && burn<=BoltSelfDamage && Health==MaxHealth;
        // Pack-a-Punch hits harder and the gun takes no attachments.
        Arm(true);
        var tough=Stand(0,12,5000);
        var near=Stand(1.1f,12,5000);
        Trigger(eye,chest,true);Fly();
        Points=20000;Powered=true;
        bool packs=5000-tough.hp>direct && Mathf.Abs(5000-near.hp-splash*1.5f)<=2 && Ammo==29 && !BuyPack() && Points==20000 && Fitted==Mod.None;
        // Double Tap speeds it up but does not double an explosive round.
        Arm(false);
        perks[2]=true;
        var twice=Stand(0,12,5000);
        Trigger(eye,chest,true);Fly();
        bool tap=5000-twice.hp==direct && FireDelay<gun.Interval;
        bool wall=BoltAtWall(origin,eye);
        bool guest=GuestBolt(origin,eye);
        // The box hands it out, but a little less often than the ordinary guns.
        Reset();
        int rays=0;
        const int Rolls=4000;
        for(int i=0;i<Rolls;i++) if(DrawFromBox()==gun) rays++;
        float odds=rays/(float)Rolls;
        bool box=odds>.012f && odds<.055f;
        Reset();
        bool ok=data && travels && spread && credit && solid && self && packs && tap && wall && guest && box;
        Debug.Log($"Ray Gun data={data} travels={travels} ({flight} ticks) spread={spread} ({direct}/{splash}) credit={credit} solid={solid} "+
            $"self={self} ({burn}) packed={packs} tap={tap} wall={wall} guest={guest} box={box} ({odds:P1}) passed={ok}");
        return ok;
    }
    // Cover stops the bolt and its blast, and the blast still reaches round the front of it.
    bool BoltAtWall(Vector3 origin,Vector3 eye)
    {
        Reset();
        Equip(Catalogue[13]);
        ReadyIn=0;aimHold=1;
        lastPlayer=origin;
        active.Clear();
        var cover=GameObject.CreatePrimitive(PrimitiveType.Cube);
        cover.transform.position=origin+new Vector3(0,1.5f,8);
        cover.transform.localScale=new Vector3(6,3,.4f);
        Physics.SyncTransforms();
        var behind=new Walker{position=origin+Vector3.forward*9,heading=Vector3.back,hp=1000,age=1};
        var front=new Walker{position=origin+new Vector3(1.2f,0,7),heading=Vector3.back,hp=1000,age=1};
        active.Add(behind);active.Add(front);
        Trigger(eye,Vector3.forward,true);
        bool drawn=Traces[0].wall!=null && Mathf.Abs(Traces[0].end.z-origin.z-7.8f)<.05f;
        for(int i=0;i<60 && bolts.Count>0;i++) TickEquipment(1f/60);
        cover.SetActive(false);
        Object.Destroy(cover);
        return drawn && bolts.Count==0 && behind.hp==1000 && front.hp<1000;
    }
    // A guest aims at where a runner was on their screen. The bolt has to meet it there, on the host.
    bool GuestBolt(Vector3 origin,Vector3 eye)
    {
        const float dt=1f/60,speed=4.6f,ago=.25f;
        bool Meets(bool lag)
        {
            var host=new NightWatch(new HousePaths());
            host.active.Clear();
            var runner=new Walker{slot=7,position=origin+Vector3.forward*12,heading=Vector3.right,hp=9000,age=1};
            host.active.Add(runner);
            void Step(){runner.position+=Vector3.right*speed*dt;host.RecordTick(dt);}
            for(int i=0;i<60;i++) Step();
            var guest=new NightWatch(new HousePaths());
            guest.active.Clear();guest.active.Add(runner);
            guest.Equip(Catalogue[13]);
            guest.ReadyIn=0;guest.aimHold=1;guest.lastPlayer=origin;
            // Lead the runner by the flight time, from where the guest saw it.
            var seen=runner.position-Vector3.right*speed*(ago-12/BoltSpeed);
            host.GuestTrigger(guest,lag?host.clock-ago:-1,eye,seen+Vector3.up*1.1f-eye,true,false);
            if(guest.sight!=null) return false;
            for(int i=0;i<60 && guest.bolts.Count>0;i++){Step();guest.TickEquipment(dt);}
            // A direct hit is worth more than any blast on its own.
            return 9000-runner.hp>1500 && guest.sight==null;
        }
        return Meets(true) && !Meets(false);
    }
}
