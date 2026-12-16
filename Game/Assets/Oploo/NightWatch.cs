using System.Collections.Generic;
using UnityEngine;

// The local authority owns timing, spawns, movement and damage. Inputs and
// rendering live outside this class so the same tick can later run on a host.
public sealed class NightWatch
{
    public enum Phase { Ready, Wave, Break, Lost }
    public sealed class Walker
    {
        public int slot,hp;
        public Vector3 position,heading;
        public float age,stagger;
    }
    public int Ammo {get;private set;}
    public int Points {get;private set;}
    public int Capacity {get;private set;}
    public float Reload {get;private set;}
    public float Hit {get;private set;}
    public int Shots {get;private set;}
    public const float Delay=.16f;
    public void Upgrade()
    {
        if(Points<750 || Capacity>=24 || Finished) return;
        Points-=750;
        Capacity+=4;
        Ammo=Capacity;
        Reload=0;
    }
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

    public NightWatch(HousePaths paths)
    {
        this.paths=paths;
        Reset();
    }
    public void Reset(int firstRound=1)
    {
        active.Clear();
        State=Phase.Ready;
        Timer=4;
        Round=firstRound;
        serial=Cleared=pending=0;
        Ammo=Capacity=12;
        Points=Shots=0;
        Hit=Reload=Cooldown=Hurt=0;
        Health=100;
    }

    public void Tick(float dt,Vector3 player,Vector3 aim,bool fire,bool reload=false)
    {
        if(Finished) return;
        player.y=.08f;
        Hurt=Mathf.Max(0,Hurt-dt);
        Cooldown=Mathf.Max(0,Cooldown-dt);
        Hit=Mathf.Max(0,Hit-dt);
        if(reload && Ammo<Capacity && Reload<=0) Reload=1.35f;
        if(Reload>0)
        {
            Reload=Mathf.Max(0,Reload-dt);
            if(Reload==0) Ammo=Capacity;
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
            int index=serial%entrances;
            for(int i=0;i<entrances;i++)
            {
                var spawn=Entries[(index+i)%entrances];
                if((spawn-player).sqrMagnitude<25 || !paths.Connected(spawn)) continue;
                active.Add(new Walker{position=spawn,hp=2+Mathf.Min(5,(Round-1)/3),slot=serial++,heading=(player-spawn).normalized});
                pending--;
                spawnTime=Mathf.Max(.72f,2.15f-.24f*Round);
                break;
            }
        }
        if(fire && Ammo>0 && Cooldown<=0 && Reload<=0)
        {
            Shots++;
            Cooldown=Delay;
            if(--Ammo==0) Reload=1.35f;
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
                target.hp-=critical?2:1;
                target.stagger=.12f;
                Points+=10;
                if(target.hp<=0)
                {
                    active.Remove(target);
                    Cleared++;
                    Points+=critical?100:70;
                }
            }
        }
        foreach(var enemy in active)
        {
            enemy.age+=dt;
            enemy.stagger-=dt;
            if(enemy.stagger>0 || enemy.age<.65f) continue;
            var delta=paths.Aim(enemy.position,player)-enemy.position;
            if(delta.sqrMagnitude>.0001f) enemy.heading=delta.normalized;
            float distance=Vector3.Distance(enemy.position,player);
            if(distance>.72f)
            {
                var step=Vector3.MoveTowards(enemy.position,enemy.position+delta,Mathf.Min(4,1.18f+.36f*Round)*dt);
                bool crowded=false;
                foreach(var other in active)
                    if(other!=enemy && (step-other.position).sqrMagnitude<.39f &&
                       (step-other.position).sqrMagnitude<(enemy.position-other.position).sqrMagnitude &&
                       (other.position-player).sqrMagnitude<(enemy.position-player).sqrMagnitude) crowded=true;
                if(!crowded) enemy.position=step;
            }
            if(distance<1.17f && Hurt<=0 && !Physics.Linecast(enemy.position+Vector3.up,player+Vector3.up,1))
            {
                Health=Mathf.Max(0,Health-20);
                Hurt=1.1f;
                if(Health==0){State=Phase.Lost;return;}
            }
        }
        if(Remaining>0) return;
        Ammo=Capacity;
        Reload=0;
        Health=Mathf.Min(100,Health+30);
        State=Phase.Break;
        Timer=5;
    }
}
