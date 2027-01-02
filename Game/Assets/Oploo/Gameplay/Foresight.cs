using UnityEngine;

// Only the host resolves shots, so a guest used to see and hear its own gun a round trip late.
// A guest now works out by the same rules when its gun fires, and shows the flash, the recoil and
// the missing bullet at once. What the bullet hits still comes from the host.
public sealed partial class NightWatch
{
    // Shots the host counted, shots shown that it has yet to confirm, and shown ones it never fired.
    // The count on screen is their sum, so it never runs back.
    int counted,ahead,phantom,armedWith=-1;
    bool armedPacked;
    float unheard,doubt;
    // Fewer than this many waiting: a bad connection does not empty the magazine on screen.
    const int MostAhead=12;
    bool foretelling;
    // What the host counts, for anything that depends on the number of a shot.
    int TrueShots=>Shots-phantom;
    // On a guest, what the host has confirmed. The count on screen may hold shots it never fired.
    internal int ConfirmedShots=>counted;

    void ResetForesight()
    {
        counted=ahead=phantom=0;
        armedWith=-1;
        unheard=doubt=0;
    }
    // One tick on the guest. `patience` is how long a shot may wait for the host, in seconds.
    internal void Foresee(float dt,Vector3 position,int keys,float patience)
    {
        Timers(dt);
        doubt=Mathf.Max(0,doubt-dt);
        if(ahead>0 && (unheard+=dt)>patience){Disown();doubt=.4f;}
        var walked=position-lastPlayer;walked.y=0;
        motionGrace=walked.sqrMagnitude>.0001f?.12f:Mathf.Max(0,motionGrace-dt);
        moving=motionGrace>0;
        lastPlayer=position;
        aimHold=Mathf.MoveTowards(aimHold,(keys&32)!=0 && Reload<=0 && MeleeTime<=0 && !HandsEmpty?1:0,dt/AimTime);
        if(Out || Waiting || Finished || doubt>0){burst=0;buffer=0;return;}
        if(ahead>=MostAhead) return;
        int before=Shots;
        foretelling=true;
        Trigger(default,Vector3.forward,(keys&1)!=0,(keys&16)!=0);
        foretelling=false;
        if(Shots==before) return;
        if(ahead==0) unheard=0;
        ahead+=Shots-before;
    }
    // The host never fired these. They stay in the count on screen.
    void Disown()
    {
        phantom+=ahead;
        ahead=0;unheard=0;burst=0;
    }
    // After every snapshot: `shots` is the count of the host, and Ammo holds what the host has left.
    void Settle(int shots,Vector2 kick)
    {
        int fresh=shots-counted;
        counted=shots;
        if(fresh<0) ahead=phantom=0;
        int known=Mathf.Clamp(fresh,0,ahead);
        if(known>0){ahead-=known;unheard=0;}
        int gun=GunIndex;
        if(gun!=armedWith || Packed!=armedPacked || Out)
        {
            Disown();
            if(armedWith>=0 && !Out) ChangeWeapon();
            armedWith=gun;armedPacked=Packed;
        }
        // The host fired one that nobody saw coming, so its recoil is the right one.
        if(fresh>known)
        {
            Kick=kick;quiet=0;
            Cooldown=Mathf.Max(Cooldown,FireDelay*.5f);
        }
        Shots=counted+ahead+phantom;
        Ammo=Mathf.Max(0,Ammo-ahead);
    }

    // A host and a guest with the same gun and a slow connection between them.
    internal static bool VerifyForesight()
    {
        const float dt=1f/60;
        bool all=true;
        foreach(string key in new[]{"msmc","vespers","reiger","k12","valk","peel"})
        foreach(int delay in new[]{2,9})
        {
            var gun=Gun(key);
            NightWatch host=new(new HousePaths()),guest=new(new HousePaths());
            foreach(var s in new[]{host,guest})
            {
                s.Equip(gun);
                s.ReadyIn=0;s.State=Phase.Wave;
                s.motionGrace=s.aimHold=0;
            }
            guest.armedWith=guest.GunIndex;
            guest.armedPacked=guest.Packed;
            var inputs=new System.Collections.Generic.Queue<int>();
            var news=new System.Collections.Generic.Queue<(int tick,int shots,int ammo,int reserve,float reload,Vector2 kick)>();
            int first=-1,answered=-1,shown=0;
            bool steady=true;
            float apart=0;
            var kicks=new System.Collections.Generic.Queue<Vector2>();
            for(int i=0;i<300;i++)
            {
                // Held for two seconds, then three quick presses.
                bool edge=i==20 || i==170 || i==200 || i==230,held=i>=20 && i<140;
                int keys=(edge?1:0)|(held || edge?16:0)|32;
                guest.Foresee(dt,Vector3.zero,keys,delay*2*dt+.3f);
                kicks.Enqueue(guest.Kick);
                inputs.Enqueue(keys);
                if(guest.Shots<shown) steady=false;
                shown=guest.Shots;
                if(first<0 && shown>0) first=i;
                if(inputs.Count>delay)
                {
                    int got=inputs.Dequeue();
                    host.Timers(dt);
                    host.aimHold=Mathf.MoveTowards(host.aimHold,host.Reload<=0?1:0,dt/host.AimTime);
                    host.ReloadTick(dt,false,(got&1)!=0);
                    host.Trigger(Vector3.up*200,Vector3.forward,(got&1)!=0,(got&16)!=0);
                    // The aim the guest had on screen against the one the host shoots with.
                    apart=Mathf.Max(apart,(host.Kick-kicks.Dequeue()).magnitude);
                }
                if(i%3==0) news.Enqueue((i,host.Shots,host.Ammo,host.Reserve,host.Reload,host.Kick));
                if(news.Count==0 || news.Peek().tick+delay>i) continue;
                var n=news.Dequeue();
                guest.Ammo=n.ammo;guest.Reserve=n.reserve;guest.Reload=n.reload;
                guest.Settle(n.shots,n.kick);
                if(answered<0 && n.shots>0) answered=i;
            }
            bool ok=steady && first==20 && answered>=first+2*delay && guest.ahead==0 && guest.TrueShots==host.Shots && guest.phantom<=2 && apart<1;
            Debug.Log($"Foresight gun={key} delay={delay} shown={first} host={answered} shots={host.Shots} phantom={guest.phantom} kickApart={apart:F2} passed={ok}");
            all&=ok;
        }
        // A host that never answers: the shots are given up and the count stays where it was.
        var lost=new NightWatch(new HousePaths()){State=Phase.Wave};
        lost.Equip(Gun("msmc"));
        lost.ReadyIn=0;
        lost.armedWith=lost.GunIndex;
        int ammo=lost.Ammo;
        for(int i=0;i<30;i++) lost.Foresee(dt,Vector3.zero,i==0?17:16,.3f);
        int seen=lost.Shots;
        lost.Ammo=ammo;
        lost.Settle(0,Vector2.zero);
        bool quit=seen>0 && lost.ahead==0 && lost.Shots==seen && lost.Ammo==ammo;
        Debug.Log($"Foresight unanswered={quit}");
        return all && quit;
    }
}
