using System.Collections.Generic;
using UnityEngine;

// The bus as fast travel. It is never a place to hide: walkers near it climb in through the
// doors and windows, also while it drives, and fight on inside.
public sealed partial class NightWatch
{
    public sealed partial class Walker
    {
        // Aboard, `seat` is the true position. `position` follows from it every tick.
        internal bool aboard,leaving;
        internal float leap,hurdle,boardDelay;
        internal Vector3 seat,leapFrom,leapTo;
    }
    public const int BusAction=6;
    // One instance for the whole squad.
    internal Shuttle bus=new();
    // Moves the solid parts while an older moment is tested.
    internal System.Action<Shuttle.Pose> PlaceHull;
    // Both gates have to be open, or there is no road to drive on.
    public bool BusRuns=>ChurchOpen && MillOpen;
    const float LeapTime=.72f,LeapReach=.85f,LeapGap=3.5f;
    float leapWait,ambushWait,regroup;
    bool extended;
    bool blockedRoad;

    void ResetBus()
    {
        bus.Reset();
        transferWait=leapWait=ambushWait=regroup=0;
        extended=false;
        blockedRoad=false;
    }
    bool CallBus()
    {
        int stop=Shuttle.StopAt(lastPlayer);
        if(!BusRuns || stop<0 || !bus.Ready) return false;
        var fare=Shuttle.Price(stop);
        if(Points<fare) return Notify($"Bus / short {fare-Points} pts");
        if(!bus.Call(stop)) return false;
        Points-=fare;
        return Notify($"Bus to {Shuttle.Names[Shuttle.Next(stop)]} / free for the whole team",true);
    }
    // Feet on the bus floor count as standing on the ground, never as a perch.
    Vector3 Stand(Vector3 p,out float perch)
    {
        if(!bus.Now.Holds(p)) return Footing(p,out perch);
        perch=0;
        p.y=Shuttle.Floor;
        return p;
    }
    // Where walkers on the street go for someone in the bus: the doors, or the bus itself while it drives.
    Vector3 BusTarget
    {
        get
        {
            var p=bus.Now.World(new Vector3(bus.Still?Shuttle.HalfWidth+.72f:0,0,0));
            p.y=.08f;
            return p;
        }
    }

    // Use the shared route from a distance, then fan out along reachable windows.
    Vector3 ApproachBus(Walker walker)
    {
        var local=bus.Now.Local(walker.position);
        if(local.sqrMagnitude>100) return BusTarget;
        float side=local.x<0?-1:1;
        for(int i=0;i<3;i++)
        {
            float z=((walker.slot+i)%3-1)*1.17f;
            var spot=bus.Now.World(new Vector3(side*(Shuttle.HalfWidth+.52f),.08f,z));
            if(paths.Connected(spot) && HousePaths.WalkerClear(spot) && paths.CanPass(walker.position,spot)) return spot;
        }
        return BusTarget;
    }

    // First thing in a tick. Everyone aboard moves along.
    void StepBus(float dt,ref Vector3 player)
    {
        var from=bus.Now;
        bool aboard=from.Holds(player);
        var seat=from.Local(player);
        float gap=float.MaxValue;
        int living=0,riding=0;
        bool entering=false;
        void Count(NightWatch s,Vector3 p,bool on)
        {
            if(s.Out) return;
            if(!on) gap=Mathf.Min(gap,bus.GapTo(p));
            if(s.Down) return;
            living++;
            if(on) riding++;
            else
            {
                var local=from.Local(p);
                entering|=local.x>0 && local.x<Shuttle.HalfWidth+2 && Mathf.Abs(local.z)<1.5f;
            }
        }
        if(squad==null) Count(this,player,aboard);
        else foreach(var m in squad)
        {
            if(m.survivor==this) m.position=player;
            // A respawn takes them off the bus.
            m.riding=from.Holds(m.position);
            m.seat=from.Local(m.position);
            Count(m.survivor,m.position,m.riding);
        }
        if(living>0 && riding==living) bus.Hurry();
        // One bounded extension for a teammate on the step, never a veto by a bystander.
        if(bus.State!=Shuttle.Stage.Boarding) extended=false;
        if(bus.State==Shuttle.Stage.Boarding && living>1 && entering && bus.Wait<=1 && !extended)
        {
            bus.WaitForTeammate();
            extended=true;
        }
        bool travelling=bus.State==Shuttle.Stage.Riding;
        bus.Step(dt,gap);
        if(travelling && bus.State==Shuttle.Stage.Rest && riding>0) regroup=30;
        leapWait=Mathf.Max(0,leapWait-dt);
        if(blockedRoad!=bus.Still)
        {
            blockedRoad=bus.Still;
            paths.Park(blockedRoad?bus.Now:null);
        }
        var to=bus.Now;
        // Riding along is not walking: it neither widens the aim nor leads the horde.
        if(aboard)
        {
            player=to.World(seat);
            lastPlayer=to.World(from.Local(lastPlayer));
        }
        if(squad!=null) foreach(var m in squad)
        {
            if(!m.riding) continue;
            m.position=to.World(m.seat);
            if(m.survivor!=this) m.survivor.lastPlayer=to.World(from.Local(m.survivor.lastPlayer));
        }
        float turn=(to.Yaw-from.Yaw)*Mathf.Rad2Deg;
        for(int i=active.Count-1;i>=0;i--)
        {
            var w=active[i];
            if(w.aboard)
            {
                w.position=to.World(w.seat);
                if(turn!=0){w.heading=Turned(w.heading,turn);w.commit=Turned(w.commit,turn);}
            }
            else
            {
                w.boardDelay=Mathf.Max(0,w.boardDelay-dt);
                if(!bus.Still) Shove(w,i);
            }
        }
        foreach(var w in fallen) if(w.aboard) w.position=to.World(w.seat);
    }
    static Vector3 Turned(Vector3 v,float degrees)=>Quaternion.Euler(0,degrees,0)*v;
    // Walkers on the road: run over in front, pushed aside along the flanks.
    void Shove(Walker w,int index)
    {
        if(w.position.y>.5f || w.gateLift<-.9f) return;
        var l=bus.Now.Local(w.position);
        if(!Shuttle.Overlaps(l,.3f)) return;
        // A walker displaced by the bumper cannot immediately grab the passing window.
        w.boardDelay=2;
        bool fast=Mathf.Abs(bus.Speed)>2.5f;
        if(!fast || l.z*Mathf.Sign(bus.Speed)<Shuttle.HalfLength-.9f)
        {
            float side=l.x<0?-1:1;
            for(int k=0;k<2;k++,side=-side)
            {
                var aside=bus.Now.World(new Vector3(side*(Shuttle.HalfWidth+.33f),l.y,l.z));
                if(!HousePaths.InBounds(aside) || !HousePaths.WalkerClear(aside,.27f)) continue;
                w.position=aside;
                return;
            }
            if(!fast) return;
        }
        // Push the hips forward and up, with a lateral component at the bumper corner.
        w.impact=bus.Now.Turn(new Vector3(Mathf.Clamp(l.x,-1,1)*2,1.9f,bus.Speed*.72f));
        // Bus impacts award no points.
        w.hp=0;
        w.critical=false;
        w.MarkHit(w.PoseOrigin+Vector3.up,false,true);
        FleshHit?.Invoke(w.LastHitPoint,false,true,false);
        if(w.sparrow) SparrowDown(w);
        active.RemoveAt(index);
        fallen.Add(w);
        roadKills++;
        Cleared++;
    }

    int Riders(out int walkers)
    {
        walkers=0;
        foreach(var w in active) if(w.aboard) walkers++;
        if(squad==null) return !Down && bus.Now.Holds(lastPlayer)?1:0;
        int n=0;
        foreach(var m in squad) if(!m.survivor.Down && bus.Now.Holds(m.position)) n++;
        return n;
    }
    // Room for a body at a spot on the bus floor.
    bool SeatFree(Vector3 spot,Walker mover)
    {
        bool Near(Vector3 other,float gap)
        {
            float x=other.x-spot.x,z=other.z-spot.z;
            return x*x+z*z<gap*gap;
        }
        foreach(var w in active)
            if(w!=mover && w.aboard && !w.leaving && Near(w.leap>0?w.leapTo:w.seat,CrowdBlock)) return false;
        if(squad==null) return !Near(bus.Now.Local(lastPlayer),PlayerClearance);
        foreach(var m in squad)
            if(!m.survivor.Out && bus.Now.Holds(m.position) && Near(bus.Now.Local(m.position),PlayerClearance)) return false;
        return true;
    }
    static readonly float[] LeapSpread={0,.62f,-.62f,1.24f,-1.24f};
    // A walker beside the bus grabs on. The interval and the limit leave a rider a chance.
    bool TryBoard(Walker w)
    {
        if(w.boardDelay>0 || leapWait>0 || LureActive || w.position.y>.09f || w.breaching) return false;
        var l=bus.Now.Local(w.position);
        // Only grab a side window. Leave the entire bumper lane to Shove.
        float x=Mathf.Abs(l.x)-Shuttle.HalfWidth;
        if(x<0 || x>LeapReach || Mathf.Abs(l.z)>1.5f) return false;
        int riders=Riders(out int walkers);
        if(riders==0 || walkers>=Mathf.Min(2,riders)) return false;
        float side=l.x<0?-1:1;
        foreach(float shift in LeapSpread)
        {
            var spot=new Vector3(side*.55f,Shuttle.Floor,Mathf.Clamp(l.z,-1.4f,1.4f)+shift);
            if(Mathf.Abs(spot.x)>Shuttle.RoomX || Mathf.Abs(spot.z)>Shuttle.RoomZ || !SeatFree(spot,w)) continue;
            var over=Vector3.up*(w.sparrow?1.15f:1.25f);
            if(Physics.Linecast(w.position+over,bus.Now.World(new Vector3(spot.x,.08f,spot.z))+over,1,QueryTriggerInteraction.Ignore)) continue;
            bool doorway=bus.DoorsOpen && side>0 && Mathf.Abs(l.z)<Shuttle.DoorHalf && Mathf.Abs(spot.z)<Shuttle.DoorHalf;
            Leap(w,l,spot,doorway?.25f:ThroughWindow(w),false);
            leapWait=LeapGap;
            return true;
        }
        return false;
    }
    // The ride is short and the horde is left behind, so part of the round waits further along
    // the road: walkers still to come, or stragglers far away from everyone.
    const float AmbushGap=3.5f,AmbushAhead=17,StragglerRange=30;
    // Slow walkers left at the other end can occupy every active slot for over a minute.
    // Reuse those same walkers, keeping wounds and wave counts, after the passengers arrive.
    float transferWait;
    // Keep the wave intact when the last living player leaves a district. Walkers
    // left behind enter on the new street in small intervals, retaining wounds.
    void TransferStragglers(Vector3 lead,float dt)
    {
        transferWait-=dt;
        if(transferWait>0 || bus.State==Shuttle.Stage.Riding || VillageBoundary.OnRoad(lead)) return;
        foreach(var w in active)
        {
            if(w.aboard || w.Airborne || w.departing>0 || VillageBoundary.OnRoad(w.position) || !Lonely(w.position,60) || HousePaths.AtSchool(w.position)==HousePaths.AtSchool(lead)) continue;
            var entries=EntriesFor(lead);
            for(int i=0;i<entries.Length;i++)
            {
                var point=entries[(i+w.slot)%entries.Length];
                if(!Lonely(point,14) || !paths.Connected(point) || !HousePaths.WalkerClear(point) || CrowdStepBlocked(w,point)) continue;
                w.position=point;
                w.heading=Vector3.ProjectOnPlane(lead-point,Vector3.up).normalized;
                w.entry=-1;
                w.breaching=false;
                w.swing=w.gateLift=w.plunge=w.rise=w.vault=w.bypassTime=w.stalled=w.steer=w.stuck=w.trapped=0;
                transferWait=.4f;
                return;
            }
        }
    }
    void Regroup(float dt,Vector3 lead)
    {
        if(regroup<=0) return;
        regroup-=dt;
        if(State!=Phase.Wave || bus.State!=Shuttle.Stage.Rest){regroup=0;return;}
        if(ambushWait>0) return;
        ambushWait=1;
        foreach(var w in active)
        {
            if(!CrowdMobile(w) || w.sparrow || w.Special || !Lonely(w.position,45)) continue;
            var entries=EntriesFor(lead);
            for(int i=0;i<entries.Length;i++)
            {
                var spot=entries[(w.slot+i)%entries.Length];
                if((spot-lead).sqrMagnitude>35*35 || !Lonely(spot,15) || !paths.Connected(spot) ||
                    !HousePaths.WalkerClear(spot) || CrowdStepBlocked(w,spot)) continue;
                w.position=spot;
                w.heading=Vector3.ProjectOnPlane(lead-spot,Vector3.up).normalized;
                w.swing=w.bypassTime=w.stalled=w.steer=w.stuck=w.trapped=w.vault=w.gateLift=0;
                return;
            }
        }
    }
    void Ambush(float dt)
    {
        ambushWait=Mathf.Max(0,ambushWait-dt);
        if(ambushWait>0 || State!=Phase.Wave || SparrowRound || bus.State!=Shuttle.Stage.Riding || Mathf.Abs(bus.Speed)<4 ||
            Riders(out _)==0) return;
        float way=Mathf.Sign(bus.Speed),z=bus.Now.Route+way*AmbushAhead;
        // Nobody appears at the stop itself.
        if(Mathf.Abs(bus.Goal-z)<6 || (bus.Goal-z)*way<0) return;
        ambushWait=AmbushGap;
        var road=new Shuttle.Pose(z);
        float side=(serial&1)==0?1:-1;
        for(int i=0;i<4;i++)
        {
            var spot=road.World(new Vector3((i%2==0?side:-side)*(i<2?1.75f:2.35f),.08f,0));
            if(!HousePaths.InBounds(spot) || !HousePaths.WalkerClear(spot) || !Lonely(spot,12)) continue;
            Walker w=null;
            if(pending>0 && active.Count<ActiveCap-partyLeft)
            {
                w=new Walker{runner=PaceOf(Round,serial,Level)==Pace.Sprint,level=Level,hp=Toughness(ZombieHealth(Round)),slot=serial++};
                active.Add(w);
                pending--;
                spawned++;
            }
            else foreach(var e in active)
            {
                if(e.aboard || e.breaching || e.sparrow || e.Special || e.entry>=0 || e.rise>0 || e.position.y>.09f || !Lonely(e.position,StragglerRange)) continue;
                w=e;
                break;
            }
            if(w==null) return;
            w.position=spot;
            w.heading=road.Turn(Vector3.back*way);
            w.swing=w.bypassTime=w.stalled=w.steer=w.vault=w.gateLift=0;
            return;
        }
    }
    bool Lonely(Vector3 p,float range)
    {
        if(squad==null) return (lastPlayer-p).sqrMagnitude>range*range;
        foreach(var m in squad)
            if(!m.survivor.Out && (m.position-p).sqrMagnitude<range*range) return false;
        return true;
    }
    // Over the sill with the legs pulled up, and the head below the roof. A bird folds its wings.
    static float ThroughWindow(Walker w)=>w.sparrow?.95f:.5f;
    void Leap(Walker w,Vector3 from,Vector3 to,float height,bool leaving)
    {
        w.aboard=true;
        w.leaving=leaving;
        w.leap=1;
        w.hurdle=height;
        w.seat=w.leapFrom=from;
        w.leapTo=to;
        w.swing=w.bypassTime=w.stalled=w.steer=0;
        var way=bus.Now.Turn(to-from);
        way.y=0;
        if(way.sqrMagnitude>.01f) w.heading=way.normalized;
    }
    // Back to the street once nobody is left to fight, but only from a bus that stands still.
    void TryLeave(Walker w)
    {
        if(!bus.Still || leapWait>0) return;
        for(int i=0;i<4;i++)
        {
            var spot=new Vector3((i<2?1:-1)*(Shuttle.HalfWidth+.75f),.08f,i%2==0?w.seat.z:-w.seat.z);
            var ground=bus.Now.World(spot);
            if(!HousePaths.InBounds(ground) || !HousePaths.WalkerClear(ground) || CrowdStepBlocked(w,ground)) continue;
            Leap(w,w.seat,spot,bus.DoorsOpen && i<2 && Mathf.Abs(spot.z)<Shuttle.DoorHalf?.2f:ThroughWindow(w),true);
            leapWait=.3f;
            return;
        }
    }
    // One tick for a walker aboard or on its way in or out.
    void TickAboard(Walker w,float dt)
    {
        if(w.leap>0)
        {
            w.leap=Mathf.Max(0,w.leap-dt/LeapTime);
            float t=1-w.leap;
            w.seat=Vector3.Lerp(w.leapFrom,w.leapTo,t);
            w.vault=Mathf.Sin(t*Mathf.PI);
            w.gateLift=Mathf.Max(w.vault*w.hurdle,w.sparrow?SparrowHover:0);
            w.position=bus.Now.World(w.seat);
            if(w.leap>0) return;
            w.vault=0;
            w.gateLift=w.sparrow?SparrowHover:0;
            if(w.leaving) w.aboard=w.leaving=false;
            return;
        }
        if(w.stagger>0 || w.age<.65f) return;
        NightWatch victim=null;
        Vector3 player=default;
        float best=float.MaxValue;
        void Consider(NightWatch s,Vector3 p)
        {
            if(s.Down || !bus.Now.Holds(p)) return;
            p.y=Shuttle.Floor;
            float d=(p-w.position).sqrMagnitude;
            if(d>=best) return;
            best=d;victim=s;player=p;
        }
        if(squad==null) Consider(this,lastPlayer);
        else foreach(var m in squad) Consider(m.survivor,m.position);
        if(victim==null || LureActive){w.swing=0;TryLeave(w);return;}
        if(w.swing>0)
        {
            ResolveAttack(w,player,dt,victim);
            // A lunging bird stays where the bus puts it.
            w.position=bus.Now.World(w.seat);
            return;
        }
        float distance=Mathf.Sqrt(best);
        if(BeginAttack(w,player,distance,0)) return;
        var way=bus.Now.Local(player)-w.seat;
        way.y=0;
        float left=way.magnitude;
        if(left<.05f) return;
        way/=left;
        w.heading=Vector3.RotateTowards(w.heading,bus.Now.Turn(way),dt*8,1);
        if(left<PlayerClearance+.02f) return;
        float pace=Mathf.Min(Mathf.Min(1.9f,w.Speed(Round))*dt,left-PlayerClearance);
        var across=new Vector3(way.z,0,-way.x)*((w.slot&1)==0?1:-1);
        for(int i=0;i<3;i++)
        {
            var next=w.seat+(i==0?way:(way*.35f+across*(i==1?.94f:-.94f)))*pace;
            next.x=Mathf.Clamp(next.x,-Shuttle.RoomX,Shuttle.RoomX);
            next.z=Mathf.Clamp(next.z,-Shuttle.RoomZ,Shuttle.RoomZ);
            var world=bus.Now.World(next);
            float moved=(next-w.seat).magnitude;
            if(moved<pace*.3f || CrowdStepBlocked(w,world)) continue;
            w.seat=next;
            w.position=world;
            w.travel+=moved;
            w.gait=Mathf.Min(1,w.gait+Mathf.Min(dt*14,moved*12));
            return;
        }
    }

    // Host and singleplayer: draw everything on the bus where the bus is drawn, and put it
    // back before the next tick or snapshot.
    internal void ShowRiders(float ahead)
    {
        bus.ShowAhead(ahead);
        Seat(bus.Shown);
    }
    internal void SettleRiders()=>Seat(bus.Now);
    void Seat(Shuttle.Pose pose)
    {
        foreach(var w in active) if(w.aboard) w.position=pose.World(w.seat);
        foreach(var w in fallen) if(w.aboard) w.position=pose.World(w.seat);
    }
    // A guest aims from inside a bus that is drawn a moment behind, at walkers drawn just as late.
    // Put its eye and the solid parts of the bus back to that moment.
    bool RewindBus(OplooParty.Member guest,ref Vector3 eye)
    {
        if(bus.Still || guest.view<0) return false;
        var then=bus.At(System.Math.Max(guest.view,clock-MaxRewind));
        if(guest.riding) eye=then.World(bus.Now.Local(eye));
        PlaceHull?.Invoke(then);
        return true;
    }
}
