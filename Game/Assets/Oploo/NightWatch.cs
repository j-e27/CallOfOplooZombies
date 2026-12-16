using System.Collections.Generic;
using UnityEngine;

// The local authority owns timing, spawns, movement and damage. Inputs and
// rendering live outside this class so the same tick can later run on a host.
public sealed partial class NightWatch
{
    public enum Phase { Wave, Break, Lost }
    public sealed class Walker
    {
        public int slot,hp;
        public Vector3 position,heading;
        public float age,stagger,travel,gait,swing,fall;
        public bool critical,runner,breaching;
        public float vault;
        public float Stride=>travel*(runner?2.89f:4.65f+.17f*(slot%3))+slot*2.7f;
        public float Stumble=>Mathf.Pow(Mathf.Max(0,Mathf.Sin(Stride*.34f+slot)),10)*(runner?.44f:1);
        public float Speed(int round)=>(runner?Mathf.Min(4.35f,2.88f+.14f*round):Mathf.Min(2.16f,1.43f+.089f*round))
            *(.95f+.025f*(slot%5))*(1-.38f*Stumble);

        // A single, authored one-way link. Stay on the floor between the two jumps.
        public void CrossGarden(float dt,int round)
        {
            heading=Vector3.left;
            float x=position.x;
            float centre=x>29.45f?31.5f:27.36f;
            float span=centre>30?1.12f:1.04f;
            float speed=Mathf.Abs(x-centre)<span?(runner?2.5f:1.76f):Speed(round);
            float next=Mathf.Max(26.19f,x-speed*dt);
            travel+=x-next;
            gait=1;
            float u=Mathf.Clamp01(1-Mathf.Abs(next-centre)/span);
            vault=u*(2-u);
            position=new Vector3(next,.08f+vault*(centre>30?.8f:1.01f),-21);
            breaching=next>26.19f;
        }
    }
    public int Ammo {get;private set;}
    public int Reserve {get;private set;}
    public const float ReloadTime=1.35f;
    public float Resupply {get;private set;}
    public int Award {get;private set;}
    public float AwardTime {get;private set;}
    public IReadOnlyList<Walker> Fallen=>fallen;
    readonly List<Walker> fallen=new();
    public int Points {get;private set;}
    public int Capacity => Current.Size;
    public float Reload {get;private set;}
    public float MeleeTime {get;private set;}
    public string KillLabel {get;private set;}
    public float Hit {get;private set;}
    public int Shots {get;private set;}
    public const float Delay=.16f;
    public Phase State { get; private set; }
    public int Health { get; private set; }
    public int Round { get; private set; }
    public int Cleared { get; private set; }
    public float Timer { get; private set; }
    public float Cooldown { get; private set; }
    public float Hurt { get; private set; }
    public int Remaining => pending+active.Count;
    public bool Finished => State==Phase.Lost;
    public IReadOnlyList<Walker> Enemies=>active;
    readonly List<Walker> active=new();
    readonly HousePaths paths;
    int pending,serial;
    float spawnTime;
    public static readonly Vector3[] Entries={
        new(5,.08f,-18.8f), new(39.6f,.08f,-31),
        new(43.6f,.08f,-17), new(12,.08f,-16.2f)
    };

    static readonly Vector3[] StreetEntries={new(3,.08f,-33),new(32,.08f,-35),new(-2,.08f,-16),new(5,.08f,-26)};
    static readonly Vector3[] MillEntries={new(1,.08f,-43),new(-28,.08f,-56),new(-42,.08f,-66),
        new(-52,.08f,-59),new(-41,.08f,-50),new(-17,.08f,-64)};

    static readonly Vector3[] ChurchEntries={new(14,.08f,29),new(10,.08f,43),new(31,.08f,29),
        new(49,.08f,29),new(61,.08f,38),new(66,.08f,44),new(59,.08f,51),new(70,.08f,50)};
    static readonly Vector3[] RoadEntries={new(1,.08f,-9),new(3,.08f,7),new(4,.08f,20),new(5,.08f,28)};
    public NightWatch(HousePaths paths)
    {
        this.paths=paths;
        Reset();
    }
    public void Reset(int firstRound=1)
    {
        ResetGear();
        ResetRewards();
        ResetSites();
        active.Clear();
        fallen.Clear();
        Reserve=4*Capacity;
        Resupply=AwardTime=Award=0;
        Round=firstRound;
        serial=Cleared=0;
        StartWave();
        Ammo=Capacity;
        Points=Shots=0;
        MeleeTime=Hit=Reload=Cooldown=Hurt=0;
        Health=100;
    }

    static bool Runner(int round,int ordinal)
    {
        int count=Mathf.Min(60,2+round*2);
        int fast=Mathf.RoundToInt(count*Mathf.Clamp((round-2)*.09f,0,.8f));
        return (ordinal+1)*fast/count!=ordinal*fast/count;
    }

    internal static bool VerifyRunners()
    {
        int prior=0;
        for(int round=1;round<=15;round++)
        {
            int fast=0;
            for(int i=0;i<2+round*2;i++) if(Runner(round,i)) fast++;
            if(round<=2?fast!=0:fast<=prior) return false;
            prior=fast;
        }
        return true;
    }

    void StartWave()
    {
        State=Phase.Wave;
        Timer=spawnTime=0;
        pending=Mathf.Min(60,2+2*Round);
    }

    bool Blocked(Walker mover,Vector3 destination)
    {
        foreach(var other in active)
        {
            if(other==mover) continue;
            float sq=(destination-other.position).sqrMagnitude;
            if(sq<.36f && sq<(mover.position-other.position).sqrMagnitude) return true;
        }
        return false;
    }

    void ResolveHit(Walker target,bool critical,bool melee)
    {
        Hit=.12f;
        int damage=melee?2:Current.Power*(critical?2:1);
        target.hp-=Instant>0?target.hp:damage;
        target.stagger=.19f;
        target.critical=critical;
        target.swing=0;
        Award=10;
        AwardTime=.6f;
        KillLabel="";
        if(target.hp<=0)
        {
            active.Remove(target);
            Cleared++;
            Drop(target.position);
            Award=melee?130:critical?110:80;
            KillLabel=melee?"MELEE":critical?"HEADSHOT":"";
            fallen.Add(target);
        }
        if(Double>0 || Effect==Bonus.DoublePoints) Award*=2;
        Points+=Award;
    }

    internal bool VerifyBonuses(Vector3 player)
    {
        player.y=.08f;
        bool Check(bool melee,bool head,bool doubled,int expected,float distance=1)
        {
            Reset();
            spawnTime=2;
            if(doubled) Double=2;
            active.Add(new Walker{position=player+Vector3.forward*distance,hp=head||melee?2:1,age=1});
            Tick(.02f,player,head||melee?Vector3.forward:new Vector3(0,-.45f,1).normalized,true,false,melee);
            if(melee) Tick(.02f,player,Vector3.forward,true,false,true);
            return Points==expected && Cleared==(expected>0?1:0) && Ammo==Capacity-(melee?0:1);
        }
        bool ok=Check(false,false,false,80) && Check(false,true,false,110) && Check(true,false,false,130)
            && Check(true,false,true,260) && Check(false,true,true,220) && Check(true,false,false,0,3);
        Reset();
        Debug.Log($"Melee, headshot and bonus payouts={ok}");
        return ok;
    }

    public void Tick(float dt,Vector3 player,Vector3 aim,bool fire,bool reload=false,bool melee=false)
    {
        if(Finished) return;
        MeleeTime=Mathf.Max(0,MeleeTime-dt);
        TickSites(dt);
        TickRewards(dt,player);
        if(player.y<.3f || !(MillOpen && player.z< -40 || ChurchOpen && player.z>20)) player.y=.08f;
        Hurt=Mathf.Max(0,Hurt-dt);
        Cooldown=Mathf.Max(0,Cooldown-dt);
        Hit=Mathf.Max(0,Hit-dt);
        AwardTime=Mathf.Max(0,AwardTime-dt);
        for(int i=fallen.Count-1;i>=0;i--)
        {
            fallen[i].fall+=dt;
            if(fallen[i].fall>=2) fallen.RemoveAt(i);
        }
        if(Resupply>0)
        {
            Resupply=Mathf.Max(0,Resupply-dt);
            if(Resupply==0){Reserve=Capacity;BeginReload();}
        }
        if(reload && Ammo<Capacity && Reserve>0 && Reload<=0) BeginReload();
        if(Reload>0)
        {
            Reload=Mathf.Max(0,Reload-dt);
            if(Reload==0)
            {
                int transfer=Mathf.Min(Capacity-Ammo,Reserve);
                Ammo+=transfer;
                Reserve-=transfer;
            }
        }
        if(State==Phase.Break && (Timer-=dt)<=0)
        {
            Round++;
            StartWave();
        }
        paths.Track(player);
        spawnTime-=dt;
        if(State==Phase.Wave && pending>0 && spawnTime<=0)
        {
            int entrances=Round<3?2:Round<4?3:4;
            var entries=Entries;
            if(ChurchOpen && player.z> -12.6f) entries=player.z>26?ChurchEntries:RoadEntries;
            else if(MillOpen && player.z< -37.4f) entries=MillEntries;
            else if(StreetOpen && (player.x<8.6f || player.z< -28)) entries=StreetEntries;
            if(entries!=Entries) entrances=entries.Length;
            int index=serial%entrances;
            for(int i=0;i<entrances;i++)
            {
                var spawn=entries[(index+i)%entrances];
                if(entries==RoadEntries && Mathf.Abs(spawn.z-player.z)>44) continue;
                if((spawn-player).sqrMagnitude<(entries==Entries?25:81) || Physics.CheckCapsule(spawn+Vector3.up*.39f,spawn+Vector3.up*1.39f,.31f,1) || !paths.Connected(spawn)) continue;
                int ordinal=Mathf.Min(60,2+Round*2)-pending;
                bool breach=entries==Entries && Round>=2 && ordinal%4==2 && player.x<26 &&
                    !active.Exists(w=>w.breaching);
                if(breach) spawn=new Vector3(35.6f,.08f,-21);
                active.Add(new Walker{position=spawn,runner=Runner(Round,ordinal),breaching=breach,hp=2+Mathf.Min(5,(Round-1)/3),slot=serial++,heading=Vector3.ProjectOnPlane(player-spawn,Vector3.up).normalized});
                pending--;
                spawnTime=Mathf.Max(.72f,2.15f-.24f*Round);
                break;
            }
        }
        if(melee && MeleeTime<=0)
        {
            MeleeTime=.52f;
            Walker nearest=null;
            float best=1.85f;
            var from=player+Vector3.up*1.25f;
            foreach(var e in active)
            {
                var delta=e.position+Vector3.up*1.25f-from;
                float distance=delta.magnitude;
                if(e.age<.5f || distance>=best || Vector3.Dot(delta,aim)<.65f*distance ||
                    Physics.Linecast(from,from+delta,1,QueryTriggerInteraction.Ignore)) continue;
                nearest=e;
                best=distance;
            }
            if(nearest!=null) ResolveHit(nearest,false,true);
        }
        if(MeleeTime<=0 && fire && Ammo>0 && Cooldown<=0 && Reload<=0)
        {
            Shots++;
            Cooldown=Current.Interval;
            if(--Ammo==0)
            {
                if(Reserve>0) BeginReload();
                else Resupply=5;
            }
            Vector3 eye=player+Vector3.up*1.52f;
            float best=Physics.Raycast(eye,aim,out var wall,55,1)?wall.distance:55;
            Walker target=null;
            bool critical=false;
            foreach(var e in active)
            {
                if(e.age<.5f) continue;
                var offset=e.position-eye;
                float along=Vector3.Dot(new Vector3(offset.x,0,offset.z),new Vector3(aim.x,0,aim.z))/
                    Mathf.Max(.001f,1-aim.y*aim.y);
                if(along<=0 || along>=best) continue;
                Vector3 p=aim*along-offset;
                if(p.y<.03f || p.y>1.86f || p.x*p.x+p.z*p.z>.115f) continue;
                best=along;
                target=e;
                critical=p.y>1.4f;
            }
            if(target!=null) ResolveHit(target,critical,false);
        }
        foreach(var enemy in active)
        {
            enemy.age+=dt;
            enemy.stagger-=dt;
            enemy.gait=Mathf.MoveTowards(enemy.gait,0,dt*6);
            if(enemy.stagger>0 || enemy.age<.65f) continue;
            if(enemy.breaching){enemy.CrossGarden(dt,Round);continue;}
            var delta=paths.Aim(enemy.position,player)-enemy.position;
            var horizontal=new Vector3(delta.x,0,delta.z);
            if(horizontal.sqrMagnitude>.0001f && enemy.swing<=0)
                enemy.heading=Vector3.RotateTowards(enemy.heading,horizontal.normalized,dt*8,1);
            if(AtBoards(enemy,dt)) continue;
            float distance=Vector3.Distance(enemy.position,player);
            if(enemy.swing>0)
            {
                float before=enemy.swing;
                enemy.swing=Mathf.Max(0,before-dt);
                if(before>.45f && enemy.swing<=.45f && distance<1.32f && Hurt<=0 &&
                   !Physics.Linecast(enemy.position+Vector3.up,player+Vector3.up,1))
                {
                    Damage(Effect==Bonus.Armour?10:20);
                    if(Health==0 && Ward)
                    {
                        Ward=false;
                        Health=MaxHealth;
                        Hurt=3;
                        Notify("Sanctuary   /   Health restored");
                    }
                    if(Health==0){State=Phase.Lost;return;}
                }
                continue;
            }
            if(distance<1.17f && !Physics.Linecast(enemy.position+Vector3.up,player+Vector3.up,1))
            {
                enemy.swing=.84f;
                continue;
            }
            if(distance>.72f)
            {
                var step=Vector3.MoveTowards(enemy.position,enemy.position+delta,enemy.Speed(Round)*dt);
                // Try a shoulder pass only when another walker blocks the direct path.
                if(Blocked(enemy,step))
                {
                    if(step.y>.09f) continue;
                    float turn=enemy.slot%2==0?72:-72;
                    var motion=step-enemy.position;
                    for(int side=1;side>=-1;side-=2)
                    {
                        var alt=enemy.position+Quaternion.Euler(0,side*turn,0)*motion;
                        if(Blocked(enemy,alt) || !paths.CanPass(enemy.position,alt)) continue;
                        step=alt;
                        break;
                    }
                    if(Blocked(enemy,step)) continue;
                }
                if(step!=enemy.position)
                {
                    float moved=Vector3.Distance(step,enemy.position);
                    enemy.travel+=moved;
                    enemy.gait=Mathf.Min(1,enemy.gait+Mathf.Min(dt*14,moved*12));
                    enemy.position=step;
                }
            }
        }
        if(State!=Phase.Wave || Remaining>0) return;
        if(Spare!=null){stored=Spare.Size;stock=4*stored;}
        Ammo=Capacity;
        Reserve=4*Capacity;
        Resupply=Reload=0;
        State=Phase.Break;
        Timer=5;
    }
}
