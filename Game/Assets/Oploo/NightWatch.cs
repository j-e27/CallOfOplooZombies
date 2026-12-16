using System.Collections.Generic;
using UnityEngine;

// The local authority owns timing, spawns, movement and damage. Inputs and
// rendering live outside this class so the same tick can later run on a host.
public sealed partial class NightWatch
{
    public enum Phase { Ready, Wave, Break, Lost }
    public sealed class Walker
    {
        public int slot,hp;
        public Vector3 position,heading;
        public float age,stagger,travel,gait,swing,fall;
        public bool critical;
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
    static readonly Vector3[] MillEntries={new(1,.08f,-43),new(-28,.08f,-56),new(-42,.08f,-72),
        new(-54,.08f,-59),new(-41,.08f,-44),new(-17,.08f,-64)};

    static readonly Vector3[] ChurchEntries={new(25,.08f,135),new(21,.08f,153),new(42,.08f,126),
        new(60,.08f,137),new(72,.08f,148),new(77,.08f,154),new(70,.08f,161),new(81,.08f,160)};
    static readonly Vector3[] RoadEntries={new(1,.08f,1),new(4,.08f,25),new(6,.08f,48),
        new(9,.08f,72),new(12,.08f,95),new(14,.08f,115),new(16,.08f,134)};
    public NightWatch(HousePaths paths)
    {
        this.paths=paths;
        Reset();
    }
    public void Reset(int firstRound=1)
    {
        ResetGear();
        ResetSites();
        active.Clear();
        fallen.Clear();
        Reserve=4*Capacity;
        Resupply=AwardTime=Award=0;
        State=Phase.Ready;
        Timer=4;
        Round=firstRound;
        serial=Cleared=pending=0;
        Ammo=Capacity;
        Points=Shots=0;
        Hit=Reload=Cooldown=Hurt=0;
        Health=100;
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

    public void Tick(float dt,Vector3 player,Vector3 aim,bool fire,bool reload=false)
    {
        if(Finished) return;
        TickSites(dt);
        if(player.y<.3f || !(MillOpen && player.z< -40 || ChurchOpen && player.z>125)) player.y=.08f;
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
        if(State!=Phase.Wave)
        {
            Timer-=dt;
            if(Timer>0) return;
            if(State==Phase.Break) Round++;
            State=Phase.Wave;
            pending=Mathf.Min(60,2+2*Round);
            spawnTime=0;
        }
        paths.Track(player);
        spawnTime-=dt;
        if(pending>0 && spawnTime<=0)
        {
            int entrances=Round<3?2:Round<4?3:4;
            var entries=Entries;
            if(ChurchOpen && player.z> -12.6f) entries=player.z>116?ChurchEntries:RoadEntries;
            else if(MillOpen && player.z< -37.4f) entries=MillEntries;
            else if(StreetOpen && (player.x<8.6f || player.z< -28)) entries=StreetEntries;
            if(entries!=Entries) entrances=entries.Length;
            int index=serial%entrances;
            for(int i=0;i<entrances;i++)
            {
                var spawn=entries[(index+i)%entrances];
                if(entries==RoadEntries && Mathf.Abs(spawn.z-player.z)>44) continue;
                if((spawn-player).sqrMagnitude<(entries==Entries?25:81) || Physics.CheckCapsule(spawn+Vector3.up*.39f,spawn+Vector3.up*1.39f,.31f,1) || !paths.Connected(spawn)) continue;
                active.Add(new Walker{position=spawn,hp=2+Mathf.Min(5,(Round-1)/3),slot=serial++,heading=Vector3.ProjectOnPlane(player-spawn,Vector3.up).normalized});
                pending--;
                spawnTime=Mathf.Max(.72f,2.15f-.24f*Round);
                break;
            }
        }
        if(fire && Ammo>0 && Cooldown<=0 && Reload<=0)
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
            if(target!=null)
            {
                Hit=.12f;
                target.hp-=Current.Power*(critical?2:1);
                target.stagger=.19f;
                target.critical=critical;
                target.swing=0;
                Award=10;
                AwardTime=.6f;
                if(target.hp<=0)
                {
                    active.Remove(target);
                    Cleared++;
                    Award+=critical?100:70;
                    fallen.Add(target);
                }
                if(Effect==Bonus.DoublePoints) Award*=2;
                Points+=Award;
            }
        }
        foreach(var enemy in active)
        {
            enemy.age+=dt;
            enemy.stagger-=dt;
            enemy.gait=Mathf.MoveTowards(enemy.gait,0,dt*6);
            if(enemy.stagger>0 || enemy.age<.65f) continue;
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
                    Health=Mathf.Max(0,Health-(Effect==Bonus.Armour?10:20));
                    Hurt=1.1f;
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
                var step=Vector3.MoveTowards(enemy.position,enemy.position+delta,Mathf.Min(4,1.18f+.36f*Round)*dt);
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
        if(Remaining>0) return;
        if(Spare!=null){stored=Spare.Size;stock=4*stored;}
        Ammo=Capacity;
        Reserve=4*Capacity;
        Resupply=Reload=0;
        Health=Mathf.Min(MaxHealth,Health+30);
        State=Phase.Break;
        Timer=5;
    }
}
