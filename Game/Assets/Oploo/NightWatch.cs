using System.Collections.Generic;
using UnityEngine;

// The local authority owns timing, spawns, movement and damage. Inputs and
// rendering live outside this class so the same tick can later run on a host.
public sealed class NightWatch
{
    public enum Phase { Ready, Wave, Break, Lost, Won }
    public sealed class Walker
    {
        public int slot;
        public Vector3 position,heading;
        public float age,stagger;
    }
    public const float Radius=4.8f, Recharge=2.8f;
    public const int LastRound=5;
    public Phase State { get; private set; }
    public int Health { get; private set; }
    public int Round { get; private set; }
    public int Cleared { get; private set; }
    public float Timer { get; private set; }
    public float Cooldown { get; private set; }
    public float Hurt { get; private set; }
    public Vector3 PulseCentre { get; private set; }
    public int Remaining => pending+active.Count;
    public bool Finished => State==Phase.Lost || State==Phase.Won;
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
    public void Reset()
    {
        active.Clear();
        State=Phase.Ready;
        Timer=4;
        Round=1;
        serial=Cleared=pending=0;
        Cooldown=Hurt=0;
        Health=100;
    }

    public void Tick(float dt,Vector3 player,bool ring)
    {
        if(Finished) return;
        player.y=.08f;
        Hurt=Mathf.Max(0,Hurt-dt);
        Cooldown=Mathf.Max(0,Cooldown-dt);
        if(State!=Phase.Wave)
        {
            Timer-=dt;
            if(Timer>0) return;
            if(State==Phase.Break) Round++;
            State=Phase.Wave;
            pending=2+2*Round;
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
                active.Add(new Walker{position=spawn,slot=serial++,heading=(player-spawn).normalized});
                pending--;
                spawnTime=2.15f-.24f*Round;
                break;
            }
        }
        if(ring && Cooldown<=0)
        {
            PulseCentre=player;
            Cooldown=Recharge;
            for(int i=active.Count-1;i>=0;i--)
            {
                var enemy=active[i];
                float distance=Vector3.Distance(player,enemy.position);
                if(distance<=Radius){active.RemoveAt(i);Cleared++;}
                else if(distance<Radius+2) enemy.stagger=.75f;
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
                var step=Vector3.MoveTowards(enemy.position,enemy.position+delta,(1.18f+.36f*Round)*dt);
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
        if(Round==LastRound){State=Phase.Won;return;}
        Health=Mathf.Min(100,Health+30);
        State=Phase.Break;
        Timer=5;
    }
}
