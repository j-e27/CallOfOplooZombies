using UnityEngine;
using System.Collections.Generic;

public sealed partial class NightWatch
{
    // Keep the simple walking obstacles in the navigation grid. Only weapon and
    // sight rays include the detailed meshes. Most rays need just one query.
    internal const int CoverLayer=9;
    const int ShotMask=1|(1<<CoverLayer);
    internal static readonly HashSet<Collider> WalkingCover=new();
    static readonly RaycastHit[] coverHits=new RaycastHit[64];

    internal static bool ShotCast(Vector3 from,Vector3 direction,out RaycastHit hit,float range)
    {
        if(!Physics.Raycast(from,direction,out hit,range,ShotMask,QueryTriggerInteraction.Ignore)) return false;
        if(!WalkingCover.Contains(hit.collider)) return true;

        // Advancing to the back of the box would skip targets inside its corners.
        var hits=coverHits;
        int count=Physics.RaycastNonAlloc(from,direction,hits,range,ShotMask,QueryTriggerInteraction.Ignore);
        if(count==hits.Length)
        {
            hits=Physics.RaycastAll(from,direction,range,ShotMask,QueryTriggerInteraction.Ignore);
            count=hits.Length;
        }
        hit=default;
        float nearest=float.PositiveInfinity;
        for(int i=0;i<count;i++)
        {
            if(hits[i].distance>=nearest || WalkingCover.Contains(hits[i].collider)) continue;
            hit=hits[i];
            nearest=hit.distance;
        }
        return nearest<float.PositiveInfinity;
    }

    static bool SightBlocked(Vector3 from,Vector3 to)=>ShotCast(from,to-from,out _,Vector3.Distance(from,to));

    // Same order as Catalogue. Timings are seconds, recoil is degrees.

    static readonly float[] Empty={1.65f,2.35f,.55f,2.7f,5.5f,1.75f,3.2f,2.5f,2.6f,2.4f,3.4f,3.6f,2.24f,3f,3.4f,1.9f,3.1f,2.9f,2.7f,2.7f,3.1f,4.9f,3.9f,2.6f,3.1f,2.9f,2.8f,2.7f,3.0f,5.1f,3.2f,2.0f,1.7f,3.2f,2.2f,2.7f,3.7f,2.65f,1.85f};
    static readonly float[] Ads={.15f,.18f,.22f,.25f,.35f,.15f,.2f,.18f,.25f,.23f,.28f,.4f,.17f,.2f,.28f,.15f,.22f,.25f,.25f,.25f,.26f,.35f,.4f,.18f,.19f,.22f,.25f,.26f,.24f,.35f,.36f,.15f,.14f,.21f,.16f,.23f,.27f,.35f,.26f};
    static readonly float[] Rise={1.6f,.68f,3.5f,1.12f,1.05f,1.4f,4.1f,.84f,1.02f,.86f,2.6f,4.9f,.76f,2.4f,4.4f,1.5f,.74f,.95f,2.0f,2.1f,3.0f,1.0f,4.6f,.80f,.60f,4.4f,1.15f,1.5f,.90f,.95f,3.4f,1.5f,1.3f,.95f,.85f,1.5f,3.0f,5f,1.3f};
    // BO2 Mustang & Sally: up to 1,200 at the centre of the blast on a 1,000 direct hit.
    const float SplashShare=1.2f;
    int GunIndex=>System.Array.IndexOf(Catalogue,Current);
    internal int GunSlot=>GunIndex;
    bool Tube=>Current==Catalogue[2];
    public bool Automatic=>Current.Repeat || Current==Catalogue[9] && Packed;
    public string FireMode=>Current==Catalogue[9] && !Packed?"3 BURST":Current==Catalogue[8]?"2 + AUTO":Automatic?"AUTO":"SEMI";
    public Vector2 Kick {get;private set;}
    public float EyeHeight=1.52f,StanceSpread=1;
    public float ReadyIn {get;private set;}
    float bloom,quiet,buffer,overrun;
    int burst,series;
    // Hands occupied by a swap, dive or throw. Sprinting only delays the gun.
    internal const float DrinkSeconds=1.86f;
    float handsBusy,drinkLeft;
    internal bool Drinking=>drinkLeft>0;
    public void LowerWeapon(float time)
    {
        CarryWeapon(time);
        handsBusy=Mathf.Max(handsBusy,time);
    }
    // Sprint carry: the gun needs time to come up, but the knife and equipment stay usable.
    public void CarryWeapon(float time)
    {
        ReadyIn=Mathf.Max(ReadyIn,time);
        burst=0;
    }
    internal System.Action<NightWatch> Fired;
    void ChangeWeapon()
    {
        LowerWeapon(.12f+Ads[GunIndex]*.55f);
        buffer=bloom=0;
        series=0;
        aimHold=0;
    }
    void ResetGunplay()
    {
        EyeHeight=1.52f;
        StanceSpread=1;
        ReadyIn=handsBusy=drinkLeft=bloom=quiet=buffer=overrun=0;
        burst=series=0;
        Kick=Vector2.zero;
        Traces.Clear();
        ResetForesight();
        ResetEquipment();
    }
    public Vector3 Recoiled(Vector3 direction)
    {
        if(direction.sqrMagnitude<.00001f) return Vector3.forward;
        var right=Vector3.Cross(Vector3.up,direction);
        if(right.sqrMagnitude<.00001f) right=Vector3.right;
        return Quaternion.AngleAxis(Kick.x,Vector3.up)*Quaternion.AngleAxis(-Kick.y,right.normalized)*direction.normalized;
    }
    public Vector3 Compensate(Vector3 direction)
    {
        if(direction.sqrMagnitude<.00001f) return direction;
        var raw=Quaternion.AngleAxis(-Kick.x,Vector3.up)*direction;
        return Quaternion.AngleAxis(Kick.y,Vector3.Cross(Vector3.up,raw).normalized)*raw;
    }
    internal static int FrameTicks(ref double accumulated,double frame)
    {
        accumulated+=System.Math.Min(.15,frame);
        int ticks=(int)(accumulated*60+1e-8);
        accumulated-=ticks/60d;
        return ticks;
    }

    internal bool VerifyGunplay(Vector3 start)
    {
        const float dt=1f/60;
        var origin=new Vector3(0,200,0);
        int Count(int gun,bool pack,int rate,bool hold)
        {
            Reset();
            Equip(Catalogue[gun]);
            Packed=pack;
            ReadyIn=0;
            int ticks=0;
            double elapsed=0;
            for(int frame=0;frame<10*rate;frame++)
            {
                int steps=FrameTicks(ref elapsed,1d/rate);
                while(steps-->0)
                {
                    Timers(dt);
                    Ammo=Capacity;
                    Trigger(origin,Vector3.forward,ticks==0,hold);
                    ticks++;
                }
            }
            return Shots;
        }
        bool cadence=true;
        foreach(int fps in new[]{30,45,60,144})
        {
            int basic=Count(1,false,fps,true), upgraded=Count(1,true,fps,true);
            Debug.Log($"Ten seconds at {fps} fps MP5={basic} packed={upgraded}");
            cadence &= basic==100 && upgraded==134;
        }
        bool modes=Count(9,false,60,true)==3 && Count(9,true,60,true)>40 &&
            Count(8,false,60,false)==2 && Count(10,false,60,true)>40 && Count(3,false,60,true)>80 &&
            Count(12,false,60,true)==121 && Count(12,true,60,true)==150;
        Reset();
        Equip(Catalogue[3]);
        Trigger(origin,Vector3.forward,true);
        bool handling=Shots==0 && ReadyIn>0;
        Timers(.5f);
        var a=new Walker{position=origin+Vector3.forward*2,hp=1000,age=1};
        var b=new Walker{position=origin+Vector3.forward*3,hp=1000,age=1};
        active.Add(a);active.Add(b);
        float cone=CurrentSpread;
        Trigger(origin+Vector3.up,Vector3.forward,true);
        bool penetration=a.hp<b.hp && b.hp<1000 && Traces.Count==1;
        handling &= Kick.y>0 && CurrentSpread>cone && Recoiled(Vector3.forward).y>0;
        Timers(1);
        handling &= Kick==Vector2.zero && CurrentSpread==cone;
        int beforeLeg=a.hp;
        Trigger(origin+Vector3.up*.39f,Vector3.forward,true);
        bool legs=a.crawler && a.legDamage>0 && a.hp==beforeLeg-a.legDamage;
        Reset();
        var cover=GameObject.CreatePrimitive(PrimitiveType.Cube);
        cover.transform.position=origin+Vector3.forward;
        Physics.SyncTransforms();
        lastPlayer=origin-Vector3.up;
        a.position=origin+Vector3.forward*2-Vector3.up*.88f;
        a.crawler=false;a.hp=1000;
        active.Add(a);
        Packed=true;
        Trigger(origin,Vector3.forward,true);
        bool blast=Traces.Count==1 && Traces[0].wall!=null && Mathf.Abs(Traces[0].end.z-.5f)<.01f &&
            a.hp==1000 && Health<MaxHealth;
        cover.SetActive(false);
        Object.Destroy(cover);
        Detonate(origin+Vector3.forward,2.2f,200,false);
        blast &= a.hp<1000;
        Reset();
        Equip(Catalogue[2]);Timers(.5f);
        Ammo=0;
        ReloadTick(.56f,true,false);
        bool shells=Ammo==1 && Reload>0;
        ReloadTick(dt,false,true);
        shells &= Ammo==1 && Reload==0;
        Timers(.2f);
        ReloadTick(.56f,true,false);
        Sprinting=true;
        ReloadTick(dt,false,false);
        shells &= Ammo==2 && Reload==0;
        Sprinting=false;
        ReloadTick(.15f,true,false);
        Knife(Vector3.forward);
        TickKnife(.6f);
        ReloadTick(.6f,false,false);
        shells &= Ammo==2 && Reload==0;
        Reset();
        lastPlayer=origin;
        EquipmentInput(true,true,false,origin,Vector3.forward);
        bool kit=Cooking && Frags==1;
        TickEquipment(3.1f);
        kit &= !Cooking && !frag.active && Health<MaxHealth;
        Reset();
        EquipmentInput(true,false,false,start,Vector3.forward);
        TickEquipment(.4f);
        Timers(.4f);
        EquipmentInput(true,false,false,start,Vector3.right);
        kit &= Frags==0 && frag.active && previousFrag.active && previousFrag.fuse<frag.fuse;
        TickEquipment(2.7f);
        kit &= frag.active && !previousFrag.active;
        TickEquipment(.4f);
        kit &= !frag.active;
        Debug.Log($"Consecutive grenade throws={kit}");
        Reset();
        paths.Track(start);
        EquipmentInput(false,false,true,start,Vector3.down);
        for(int i=0;i<60;i++) TickEquipment(dt);
        kit &= LureActive && Lures==0;
        Reset();
        Debug.Log($"Gunplay cadence={cadence} modes={modes} handling={handling} penetration={penetration} crawler={legs} cover={blast} shells={shells} equipment={kit}");
        return VerifyBolts() && VerifyGust() && cadence && modes && handling && penetration && legs && blast && shells && kit;
    }

    internal void UpdateWeaponReady(float dt)=>ReadyIn=Mathf.Max(0,ReadyIn-dt);
    void Timers(float dt)
    {
        UpdateWeaponReady(dt);
        handsBusy=Mathf.Max(0,handsBusy-dt);
        drinkLeft=Mathf.Max(0,drinkLeft-dt);
        overrun=Cooldown>0?Mathf.Clamp(dt-Cooldown,0,1f/60):0;
        Cooldown=Mathf.Max(0,Cooldown-dt);
        if(Cooldown<.00001f) Cooldown=0;
        buffer=Mathf.Max(0,buffer-dt);
        quiet+=dt;
        if(quiet>.18f && burst==0) series=0;
        if(quiet>.085f) bloom=Mathf.MoveTowards(bloom,0,dt*2.7f);
        if(quiet>.055f) Kick=Vector2.MoveTowards(Kick,Vector2.zero,dt*(quiet>.2f?14:4));
    }
    void Recoil(int index)
    {
        float control=(1-.39f*aimHold)*(Fitted==Mod.Grip?.68f:Fitted==Mod.Scope?1-.2f*aimHold:1)*(Deadshot?.75f:1)*
            (Packed?.9f:1)*Mathf.Min(1,StanceSpread);
        float impulse=Rise[index]*(Current.Class==WeaponClass.Sniper?1.32f:1)*control*(series==1?1.12f:1+.025f*Mathf.Min(series,10));
        float drift=.38f*Mathf.Sin(TrueShots*2.37f+index)+.16f*Mathf.Sin(series*.71f);
        Kick=Vector2.ClampMagnitude(Kick+new Vector2(impulse*drift,impulse),11);
        bloom=Mathf.Min(.85f,bloom+.17f*control);
        quiet=0;
    }
    internal bool Sprinting;
    void ReloadTick(float dt,bool reload,bool fire)
    {
        if(HandsEmpty){Reload=0;return;}
        // A fresh sprint interrupts the current magazine or unfinished shell.
        // A reload request can lower the sprinting gun even during sprint recovery.
        if(Sprinting && !reload){Reload=0;return;}
        if(Tube && fire && Ammo>0 && Reload>0){Reload=0;LowerWeapon(.12f);return;}
        if(reload && Ammo<Capacity && Reserve>0 && Reload<=0 && burst==0 && handsBusy<=0 && !Cooking)
        {
            Sprinting=false;
            BeginReload();
        }
        if(Reload<=0) return;
        Reload=Mathf.Max(0,Reload-dt);
        if(Reload>0) return;
        int transfer=Mathf.Min(Tube?1:Capacity-Ammo,Reserve);
        Ammo+=transfer;
        TakeReserve(transfer);
        if(Tube && Ammo<Capacity && Reserve>0) Reload=ReloadDuration;
    }
    void Trigger(Vector3 eye,Vector3 direction,bool fire,bool held=false)
    {
        if(Drinking || Cooking || MeleeTime>0 || HandsEmpty){burst=0;buffer=0;return;}
        if(fire && burst==0) buffer=.21f;
        if((buffer<=0 && burst==0 && !(held && Automatic)) || Ammo<=0 || Cooldown>0 || ReadyIn>0 || Reload>0) return;
        buffer=0;
        int gun=GunIndex;
        if(burst==0)
            burst=gun==9 && !Packed?3:gun==8 && series==0?2:1;
        burst--;
        series++;
        float interval=burst>0?(gun==9?.08f:.055f)*TapRate:FireDelay;
        Cooldown=Mathf.Max(0,interval-overrun);
        Shots++;
        Ammo--;
        if(foretelling)
        {
            Recoil(gun);
            if(Ammo==0) burst=0;
            return;
        }
        FeedMagazine();
        if(Current.Class==WeaponClass.Energy || Current.LadderOnly) Launch(eye,Recoiled(direction));
        else if(Current.Class==WeaponClass.Wind) Gust(eye,Recoiled(direction));
        else Shoot(eye,Recoiled(direction));
        Recoil(gun);
        if(Ammo==0)
        {
            burst=0;
            if(Reserve>0 && !Finished && !RespawnPending) BeginReload();
        }
    }

    internal enum ZoneHit { Torso, Head, Arm, Leg }
    internal struct Segment
    {
        public Vector3 a,b;
        public float radius;
        public ZoneHit zone;
    }
    internal readonly struct Trace
    {
        public readonly Vector3 end,normal;
        public readonly Collider wall;
        public readonly bool explosive;
        public Trace(Vector3 end,RaycastHit hit,bool explosive)
        { this.end=end;normal=hit.normal;wall=hit.collider;this.explosive=explosive; }
    }
    internal readonly List<Trace> Traces=new(4);
    // Capsule intersection including rounded ends. The closest positive entry
    // determines which limb intercepted a pellet before the body.
    static float Entry(Vector3 origin,Vector3 dir,Vector3 a,Vector3 b,float r)
    {
        Vector3 u=b-a,v=origin-a;
        float len=u.sqrMagnitude,k=Vector3.Dot(u,dir),h=Vector3.Dot(u,v);
        float m=len-k*k,n=len*Vector3.Dot(dir,v)-h*k;
        float disc=n*n-m*(len*(v.sqrMagnitude-r*r)-h*h);
        if(m>.000001f && disc>=0)
        {
            float t=(-n-Mathf.Sqrt(disc))/m;
            float y=h+t*k;
            if(t>=0 && y>=0 && y<=len) return t;
        }
        float Cap(Vector3 delta)
        {
            float dot=Vector3.Dot(delta,dir);
            float d=dot*dot-delta.sqrMagnitude+r*r;
            if(d<0 || dot+Mathf.Sqrt(d)<0) return float.PositiveInfinity;
            return Mathf.Max(0,dot-Mathf.Sqrt(d));
        }
        return Mathf.Min(Cap(a-origin),Cap(b-origin));
    }
    static bool Intersect(in Body e,Vector3 eye,Vector3 dir,ref float nearest,out ZoneHit zone)
    {
        zone=ZoneHit.Torso;
        var start=eye-e.origin;
        if(Vector3.Cross(start,dir).sqrMagnitude>6.25f) return false;
        float limit=nearest;
        if(e.pose!=null)
        {
            foreach(var s in e.pose)
            {
                if(s.radius<=0) continue;
                float t=Entry(start,dir,s.a,s.b,s.radius);
                if(t<nearest){nearest=t;zone=s.zone;}
            }
        }
        else if(e.pig)
        {
            // A barrel on four short legs, with the head ahead of it.
            var way=e.flat;
            var side=Vector3.Cross(Vector3.up,way);
            float torso=Entry(start,dir,way*-.34f+Vector3.up*.52f,way*.22f+Vector3.up*.54f,.25f);
            if(torso<nearest){nearest=torso;zone=ZoneHit.Torso;}
            float skull=Entry(start,dir,way*.5f+Vector3.up*.58f,way*.72f+Vector3.up*.48f,.15f);
            if(skull<nearest){nearest=skull;zone=ZoneHit.Head;}
            for(int i=0;i<4;i++)
            {
                var foot=way*(i<2?.27f:-.36f)+side*(i%2==0?.14f:-.14f)+Vector3.up*.05f;
                float t=Entry(start,dir,foot,foot+Vector3.up*.3f,.07f);
                if(t<nearest){nearest=t;zone=ZoneHit.Leg;}
            }
        }
        else if(e.sparrow)
        {
            // Leave a small margin around the moving plumage. Folded wings
            // still disappear from the target during a dive.
            var way=e.way;
            float torso=Entry(start,dir,way*-.34f,way*.26f,.36f);
            if(torso<nearest){nearest=torso;zone=ZoneHit.Torso;}
            float skull=Entry(start,dir,way*.52f+Vector3.up*.08f,way*.66f+Vector3.up*.1f,.25f);
            if(skull<nearest){nearest=skull;zone=ZoneHit.Head;}
            if(!e.tucked)
            for(int side=-1;side<=1;side+=2)
            {
                var wing=Vector3.Cross(Vector3.up,e.flat)*side;
                float t=Entry(start,dir,wing*.25f+Vector3.up*.08f,wing*1.22f+Vector3.up*.1f,.18f);
                if(t<nearest){nearest=t;zone=ZoneHit.Arm;}
            }
        }
        else
        {
            // Before the first rendered pose, and in headless simulations.
            float y=e.crawler?.48f:1.59f-e.stoop;
            float head=Entry(start,dir,Vector3.up*(y-.055f),Vector3.up*(y+.075f),.15f);
            float chest=Entry(start,dir,Vector3.up*(e.crawler?.23f:.86f-e.stoop),Vector3.up*(y-.37f),.215f);
            if(head<nearest){nearest=head;zone=ZoneHit.Head;}
            if(chest<nearest){nearest=chest;zone=ZoneHit.Torso;}
            if(!e.crawler)
            for(int side=-1;side<=1;side+=2)
            {
                var foot=new Vector3(.105f*side,.095f,0);
                float t=Entry(start,dir,foot,foot+Vector3.up*(.71f-e.stoop),.11f);
                if(t<nearest){nearest=t;zone=ZoneHit.Leg;}
            }
        }
        return nearest<limit;
    }
    struct Contact {public Walker walker;public ZoneHit zone;public float distance;}
    struct DamageSum {public int total,legs,arms;public bool head;public Vector3 point;}
    readonly List<Contact> contacts=new(24);
    readonly Dictionary<Walker,DamageSum> damageByWalker=new(24);
    void Shoot(Vector3 eye,Vector3 aim)
    {
        var gun=Current;
        var shot=FireShot();
        float cone=CurrentSpread,range=Reach;
        uint seed=ShotSeed^((uint)Shots*0x9E3779B9u);
        int depth=gun.Class switch {
            WeaponClass.Sniper=>6,WeaponClass.Lmg=>4,WeaponClass.Rifle=>3,WeaponClass.Smg=>2,
            _=>gun==Catalogue[6]?2:1};
        if(Packed) depth++;
        if(shot.Explosive) depth=1;
        damageByWalker.Clear();
        Traces.Clear();
        stats.fired++;
        int dealtBefore=stats.dealt;
        bool giantNear=FaceGiant(),giantWeak=false;
        int giantHurt=0;
        Vector3 giantPoint=default;
        for(int k=0;k<shot.Pellets;k++)
        {
            var dir=SpreadAim(aim,cone,ref seed);
            bool blocked=ShotCast(eye,dir,out var wall,range);
            float stop=blocked?wall.distance:range;
            var giantZone=ZoneHit.Torso;
            // Nothing passes through the giant.
            bool bronze=giantNear && OnGiant(eye,dir,ref stop,out giantZone);
            if(bronze) blocked=false;
            contacts.Clear();
            foreach(var e in active)
            {
                float t=stop;
                if(e.age<.5f || !Intersect(Seen(e),eye,dir,ref t,out var zone)) continue;
                contacts.Add(new Contact{walker=e,distance=t,zone=zone});
            }
            contacts.Sort((a,b)=>a.distance.CompareTo(b.distance));
            float energy=1;
            for(int i=0;i<contacts.Count && i<depth;i++)
            {
                var c=contacts[i];
                bool head=c.zone==ZoneHit.Head;
                float scale=c.zone==ZoneHit.Leg?.65f:c.zone==ZoneHit.Arm?.75f:1;
                int damage=c.walker.rival!=null?RivalDamage(gun,c.distance,c.zone,energy):
                    Mathf.Max(1,Mathf.RoundToInt(PelletDamage(gun,shot,c.distance,head)*scale*energy));
                damageByWalker.TryGetValue(c.walker,out var sum);
                sum.total+=damage;
                sum.head|=head;
                if(c.zone==ZoneHit.Leg) sum.legs+=damage;
                if(c.zone==ZoneHit.Arm) sum.arms+=damage;
                sum.point=eye+dir*c.distance;
                damageByWalker[c.walker]=sum;
                energy*=.65f;
                if(i+1==depth){stop=c.distance;blocked=false;}
            }
            if(bronze && contacts.Count<depth)
            {
                // The distance and what it passed through count, but his weak places have their own rule.
                giantHurt+=Mathf.Max(1,Mathf.RoundToInt(PelletDamage(gun,shot,stop,false)*energy))*(giantZone==ZoneHit.Head?2:1);
                giantWeak|=giantZone==ZoneHit.Head;
                giantPoint=eye+dir*stop;
            }
            ShootGnomes(eye,dir,stop);
            var end=eye+dir*stop;
            if(blocked) SceneryHit?.Invoke(this,wall);
            // A bullet that ends behind a window leaves no mark on the wall there.
            if(Glazing.Shot(eye,dir,stop,blocked,out float glass) && !shot.Explosive){blocked=false;end=eye+dir*glass;}
            Traces.Add(new Trace(end,blocked?wall:default,shot.Explosive && (blocked || bronze || contacts.Count>0)));
        }
        foreach(var pair in damageByWalker)
        {
            var sum=pair.Value;var e=pair.Key;
            e.legDamage+=sum.legs;
            if(sum.arms>0 && !e.Special) e.weakArm=true;
            ResolveHit(e,sum.head,false,(sum.point-eye).magnitude,sum.total);
            // A guest hit the walker where it was. Bleed where it is now.
            if(sight!=null) sum.point+=e.PoseOrigin-Seen(e).origin;
            e.MarkHit(sum.point,sum.head,e.hp<=0);
            FleshHit?.Invoke(sum.point,sum.head,e.hp<=0,false);
            if(e.rival==null) LegWound(e);
        }
        if(giantHurt>0) WoundGiant(giantHurt,giantWeak,giantPoint,true,true);
        if(shot.Explosive && Traces[0].explosive)
            Detonate(Traces[0].end+(Traces[0].wall!=null?Traces[0].normal:-aim)*.04f,shot.Splash,Mathf.RoundToInt(shot.Close*SplashShare),true);
        if(damageByWalker.Count>0 || giantHurt>0 || stats.dealt>dealtBefore) stats.landed++;
        Fired?.Invoke(this);
    }
}
