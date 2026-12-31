using System.Collections.Generic;
using UnityEngine;

// What happens to a villager that dies: how hard it is thrown, what comes off, and how long it stays.
// All of it is worked out from what every screen already gets: who fell, where blood flew, the bullet
// trails and the explosions. So a guest sees the same kind of death without extra network traffic.
public sealed partial class WatchView
{
    readonly List<Corpse> bodies=new();
    readonly Stack<Corpse> spareBodies=new();
    readonly List<Gore.Bit> bits=new();
    const int MostBits=36;

    // The last few things that could have killed someone.
    struct Clue{public Vector3 from,at;public int gun;public bool head,melee,fire;public float time;}
    readonly List<Clue> kills=new(32),traces=new(48),blasts=new(8);
    // A guest hears of the shot and of the death in different packets.
    const float Memory=.45f,Patience=.12f;
    static void Note(List<Clue> list,int most,Clue clue)
    {
        if(list.Count>=most) list.RemoveAt(0);
        clue.time=Time.time;
        list.Add(clue);
    }
    void NoteKill(Vector3 at,bool head,bool melee){if(!Contest) Note(kills,32,new Clue{at=at,head=head,melee=melee});}
    void NoteTrace(Vector3 from,Vector3 end,int gun){if(!Contest) Note(traces,48,new Clue{from=from,at=end,gun=gun});}
    void NoteBlast(Vector3 at,bool fire){if(!Contest) Note(blasts,8,new Clue{at=at,fire=fire});}
    static void Forget(List<Clue> list){while(list.Count>0 && Time.time-list[0].time>Memory) list.RemoveAt(0);}

    // The same number on every screen, from 0 to 1.
    static float Chance(int slot,int salt)
    {
        uint h=(uint)(slot*374761393+salt*668265263);
        h=(h^h>>13)*1274126177u;
        return ((h^h>>16)&0xffff)/65536f;
    }

    NightWatch bodiesOf;
    int bodiesCleared;
    void ClearBodies()
    {
        while(bodies.Count>0) DropBody(bodies.Count-1);
        foreach(var bit in bits) bit.Hide();
        kills.Clear();traces.Clear();blasts.Clear();
    }
    void DropBody(int i)
    {
        cast.Add(bodies[i].Release());
        spareBodies.Push(bodies[i]);
        bodies.RemoveAt(i);
    }

    // An actor stays with its villager while others come and go, because it remembers how it moved.
    void ActorOf(NightWatch.Walker e,int place)
    {
        int pick=-1;
        for(int i=place;i<cast.Count;i++)
        {
            if(cast[i].Slot==e.slot){pick=i;break;}
            if(pick<0 && cast[i].Slot<0) pick=i;
        }
        if(pick<0)
        {
            pick=cast.Count;
            cast.Add(new Hollow(root,wardrobe));
        }
        (cast[place],cast[pick])=(cast[pick],cast[place]);
    }

    // Before the living are drawn: whoever fell since the last frame keeps its actor.
    void TakeBodies(NightWatch state)
    {
        // Another match, or the same one from the start.
        if(state!=bodiesOf || state.Cleared<bodiesCleared) ClearBodies();
        bodiesOf=state;bodiesCleared=state.Cleared;
        foreach(var e in state.Fallen)
        {
            if(e.sparrow || e.pig || BodyFor(e)!=null) continue;
            Hollow actorOf=null;
            for(int i=0;i<cast.Count;i++)
                if(cast[i].Slot==e.slot){actorOf=cast[i];cast.RemoveAt(i);break;}
            for(int i=cast.Count-1;actorOf==null && i>=0;i--)
                if(cast[i].Slot<0){actorOf=cast[i];cast.RemoveAt(i);}
            actorOf??=new Hollow(root,wardrobe);
            var body=spareBodies.Count>0?spareBodies.Pop():new Corpse();
            body.Begin(e,actorOf,state.Round,Vector3.Distance(actor.position,e.position));
            bodies.Add(body);
        }
    }
    Corpse BodyFor(NightWatch.Walker e)
    {
        foreach(var body in bodies) if(body.walker==e) return body;
        return null;
    }

    void DrawBodies(NightWatch state,float dt)
    {
        Forget(kills);Forget(traces);Forget(blasts);
        var level=GraphicsLevel.Current;
        int extra=-level.Bodies;
        int remains=0;
        foreach(var body in bodies)
            if(!body.Sinking){if(body.Remains) remains++;else extra++;}
        for(int i=0;i<bodies.Count;i++)
        {
            var body=bodies[i];
            bool known=false;
            foreach(var e in state.Fallen) if(e==body.walker){known=true;break;}
            // Taken away before its time: the simulation has started over.
            if(!known && body.Age<1.6f && !body.Aboard){DropBody(i--);continue;}
            if(!body.Judged) Judge(body);
            // The oldest make room, but nobody vanishes while falling.
            if(!body.Sinking && !body.Aboard && !known && !body.Remains && (extra-->0 || body.Age>level.Rest))
            {
                if(remains<level.Remains && !Contest && body.Age>4 && AtEdge(body.Middle)){body.Remains=true;remains++;}
                else body.Sink();
            }
            body.Move(known,state.Round,Vector3.Distance(actor.position,body.Middle),dt);
            if(body.Done){DropBody(i--);continue;}
            if(body.Aboard) continue;
            if(body.Landed && fx!=null) fx.DeathDust(body.Middle,0);
            if(!body.Bled && body.Age>.9f && body.Under(out var ground,out var normal))
            {
                body.Bled=true;
                if(!Wading.Wet(ground)) fx?.BloodPool(ground,normal,body.Headless?1.3f:1);
            }
        }
        foreach(var bit in bits)
        {
            if(bit.Free) continue;
            if(bit.Move(dt)) fx?.Drip(bit.Position,bit.Speed*.3f);
            if(!bit.Free && bit.Limb && bit.Landed && (bit.Position-actor.position).sqrMagnitude<120)
                Near("impact_soft",bit.Position,.4f,Random.Range(.8f,.95f));
        }
    }

    // Against a wall, a hedge or a wreck, where nobody has to walk over it.
    static bool AtEdge(Vector3 p)
    {
        for(int i=0;i<8;i++)
            if(Physics.Raycast(p+Vector3.up*.35f,Quaternion.Euler(0,i*45,0)*Vector3.forward,1.6f,1,QueryTriggerInteraction.Ignore)) return true;
        return false;
    }

    // ---- Finding out what killed it ----

    void Judge(Corpse body)
    {
        if(body.Aboard){body.Judged=true;return;}
        if(body.walker.impact.sqrMagnitude>0)
        {
            body.Strike(body.walker.position+Vector3.up*.68f,body.walker.impact.normalized,body.walker.impact.magnitude);
            body.Judged=true;
            return;
        }
        // An explosion throws everything within reach, except who was shot at the same moment.
        for(int i=blasts.Count-1;i>=0;i--)
        {
            var blast=blasts[i];
            float reach=blast.fire?4.8f:2.8f,far=Vector3.Distance(body.Middle,blast.at);
            if(far>reach) continue;
            int struck=KillOn(body);
            if(struck<0 || Shot(kills[struck])) continue;
            kills.RemoveAt(struck);
            body.Judged=true;
            float near=1-far/reach;
            body.Blast(blast.at+Vector3.down*.25f,(blast.fire?.55f:.4f)+near*.6f);
            TearApart(body,blast.at,near+(blast.fire?.1f:-.1f));
            return;
        }
        int wound=KillOn(body);
        if(wound<0)
        {
            if(body.Age>Memory) body.Judged=true;
            return;
        }
        var kill=kills[wound];
        // Which trail passed through it?
        int gun=-1;
        var way=Vector3.zero;
        float best=.5f,range=0;
        if(!kill.melee)
            foreach(var trace in traces)
            {
                var line=trace.at-trace.from;
                float length=line.magnitude;
                if(length<.05f) continue;
                line/=length;
                float along=Mathf.Clamp(Vector3.Dot(kill.at-trace.from,line),0,length+.4f);
                float off=(trace.from+line*along-kill.at).magnitude;
                if(off>=best) continue;
                best=off;gun=trace.gun;way=line;range=along;
            }
        // The trail of your own gun is drawn at the end of this frame.
        if(gun<0 && !kill.melee && body.Age<Patience) return;
        kills.RemoveAt(wound);
        body.Judged=true;
        if(gun<0)
        {
            way=kill.at-(actor.position+Vector3.up*1.4f);
            way=way.sqrMagnitude<16 || !kill.melee?way.normalized:-body.walker.Flat;
        }
        var type=gun<0?NightWatch.WeaponClass.Pistol:NightWatch.Catalogue[gun].Class;
        if(type==NightWatch.WeaponClass.Wind) return;
        float speed=type switch {
            NightWatch.WeaponClass.Shotgun=>Mathf.Lerp(5.2f,2.2f,range/11),NightWatch.WeaponClass.Sniper=>4.6f,
            NightWatch.WeaponClass.Energy=>3.6f,NightWatch.WeaponClass.Lmg=>2.6f,NightWatch.WeaponClass.Rifle=>2.4f,
            NightWatch.WeaponClass.Smg=>1.7f,_=>1.6f};
        if(kill.melee) speed=2.1f;
        body.Strike(kill.at,way,kill.head?speed*.7f:speed);
        if(!kill.melee) fx?.Splatter(kill.at,(way+Vector3.down*.12f).normalized,kill.head?1.3f:1);

        int slot=body.walker.slot;
        bool heavy=type is NightWatch.WeaponClass.Shotgun or NightWatch.WeaponClass.Sniper;
        if(type==NightWatch.WeaponClass.Shotgun && range>9) heavy=false;
        if(kill.melee) return;
        if(kill.head)
        {
            if(heavy || Chance(slot,1)<(type is NightWatch.WeaponClass.Pistol or NightWatch.WeaponClass.Smg?.5f:.8f)) BurstHead(body,way);
            return;
        }
        int limb=body.LimbAt(kill.at);
        if(limb!=0 && (heavy || Chance(slot,2)<(type is NightWatch.WeaponClass.Pistol or NightWatch.WeaponClass.Smg?.12f:.4f)))
            TakeOff(body,limb,way*(speed*.6f)+Vector3.up*1.6f);
    }
    bool Shot(Clue kill)
    {
        foreach(var trace in traces)
        {
            if(Mathf.Abs(trace.time-kill.time)>.1f) continue;
            var line=trace.at-trace.from;
            float along=Mathf.Clamp01(Vector3.Dot(kill.at-trace.from,line)/Mathf.Max(line.sqrMagnitude,1e-4f));
            if((trace.from+line*along-kill.at).sqrMagnitude<.12f*.12f) return true;
        }
        return false;
    }
    int KillOn(Corpse body)
    {
        int pick=-1;
        float best=.75f;
        for(int i=0;i<kills.Count;i++)
        {
            float reach=body.Reach(kills[i].at);
            if(reach<best){best=reach;pick=i;}
        }
        return pick;
    }

    // ---- Coming apart ----

    static readonly int[] Loose={HollowMesh.Fore,HollowMesh.Upper,HollowMesh.Calf,
        HollowMesh.Fore+HollowMesh.Side,HollowMesh.Upper+HollowMesh.Side,HollowMesh.Calf+HollowMesh.Side};
    void TearApart(Corpse body,Vector3 centre,float force)
    {
        int slot=body.walker.slot;
        foreach(int joint in Loose)
        {
            // Whatever pointed at the blast goes first.
            var at=body.actor.joints[joint].position;
            float close=1-Mathf.Clamp01(Vector3.Distance(at,centre)/2.6f);
            if(Chance(slot,joint)>force*.42f+close*.25f) continue;
            var away=(at-centre).normalized;
            TakeOff(body,joint,away*(1.2f+1.6f*force)+Vector3.up*(.6f+1.4f*Chance(slot,joint+40)));
        }
        if(Chance(slot,3)<force*.35f) BurstHead(body,(body.NeckEnd-centre).normalized);
    }
    void TakeOff(Corpse body,int joint,Vector3 push)
    {
        var from=body.actor;
        // The farmer never lets go of his pitchfork.
        if(body.walker.farmer && joint>=HollowMesh.Collar+HollowMesh.Side && joint<HollowMesh.Thigh+HollowMesh.Side) return;
        int side=joint>=HollowMesh.Collar+HollowMesh.Side?HollowMesh.Side:0;
        if(from.Lacks(joint) || joint-side==HollowMesh.Fore && from.Lacks(HollowMesh.Upper+side)) return;
        bool shorter=joint-side==HollowMesh.Upper && from.Lacks(HollowMesh.Fore+side);
        var at=from.joints[joint];
        if(!shorter)
            FreeBit(true)?.Tear(from.Worn,joint,at,from.body.localScale.y,body.Speed(joint)*.7f+push,
                Random.onUnitSphere*(4+Random.value*7),body.walker.position.y);
        fx?.Burst(at.position,push.normalized,.55f);
        body.Lose(joint);
        Near("headshot",at.position,.35f,Random.Range(.72f,.85f));
    }
    void BurstHead(Corpse body,Vector3 way)
    {
        if(body.Headless) return;
        var at=body.actor.joints[HollowMesh.Head].TransformPoint(0,.08f,.02f);
        fx?.Burst(at,way,1);
        for(int i=0;i<5;i++) Chip(at+Random.insideUnitSphere*.07f,.016f+Random.value*.02f,way*(1+2*Random.value),body.walker.position.y);
        body.Lose(HollowMesh.Head);
    }
    void Chip(Vector3 at,float size,Vector3 push,float ground)=>
        FreeBit(false)?.Chip(at,size,push+Random.insideUnitSphere*2.2f+Vector3.up*(1.2f+1.4f*Random.value),Random.onUnitSphere*700,ground);

    // The legs of someone who crawls on.
    void LoseLegs(Hollow who,NightWatch.Walker e)
    {
        for(int s=0;s<2;s++)
        {
            if(!e.MissingCalf(s)) continue;
            int joint=HollowMesh.Calf+s*HollowMesh.Side;
            var at=who.joints[joint];
            fx?.Burst(at.position+Vector3.up*.15f,Vector3.up,.5f);
            FreeBit(true)?.Tear(who.Worn,joint,at,who.body.localScale.y,
                -e.Flat*(1+Random.value)+Vector3.up*(1.8f+Random.value)+Random.insideUnitSphere,Random.onUnitSphere*6,e.position.y);
        }
    }

    Gore.Bit FreeBit(bool important)
    {
        int most=Mathf.CeilToInt(MostBits*GraphicsLevel.Current.Particles);
        int inUse=0;
        Gore.Bit free=null,oldest=null;
        foreach(var bit in bits)
        {
            if(bit.Free){free=bit;continue;}
            inUse++;
            if(oldest==null || bit.Left<oldest.Left) oldest=bit;
        }
        if(inUse>=most) return important?oldest:null;
        if(free==null) bits.Add(free=new Gore.Bit(root));
        return free;
    }
}
