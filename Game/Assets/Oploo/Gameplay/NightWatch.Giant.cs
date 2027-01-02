using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

// How the match meets Tôntje d'n Reus: his gate, waking him, wounding him and the prize.
public sealed partial class NightWatch
{
    internal const int WeirAction=7,WakeAction=8;
    // One giant for the whole squad.
    internal Giant giant=new();
    // Paid for by the giant: the next first Pack-a-Punch costs nothing.
    public int FreePacks {get;internal set;}
    // Where a hit landed on the bronze, and whether it was the face or the heart.
    internal System.Action<Vector3,bool> BronzeHit;
    static readonly Vector3 BenchSide=(Watermill.BenchEnd+Watermill.BenchFoot)*.5f;
    int summoned;
    bool prized,calledIn;

    void ResetGiant()
    {
        // Partners share the giant of the host, so only his owner puts him back.
        if(sharedGiant) return;
        giant.Reset();
        FreePacks=0;
        summoned=0;prized=calledIn=false;
    }
    bool sharedGiant;
    internal void ShareGiant(NightWatch host){giant=host.giant;sharedGiant=true;FreePacks=0;}

    int GiantAction(Vector3 p)
    {
        if(MillOpen && !giant.Open && Mathf.Abs(p.x-Giant.Gate.x)<2.2f && Mathf.Abs(p.z-Giant.Gate.z)<2.3f) return WeirAction;
        if(giant.Open && !giant.Awake && (p-BenchSide).sqrMagnitude<9) return WakeAction;
        return -1;
    }
    // Why he will not wake now, or null.
    internal string GiantRefusal()
    {
        if(!Powered) return "Needs power from the mill";
        if(Round<Giant.FirstRound) return $"Sleeps until round {Giant.FirstRound}";
        if(Round<giant.nextRound) return $"Sleeps until round {giant.nextRound}";
        // A partner's copy of the match does not know the phase, so the host leaves word.
        if(sharedGiant?giant.Kennel:SparrowRound && State==Phase.Wave || IncomingSparrow) return "Not while the hell mussen are out";
        return null;
    }
    bool OpenWeir()
    {
        if(giant.Open || !MillOpen) return false;
        if(Points<Giant.GateCost) return Notify($"Need {Giant.GateCost-Points} more points");
        Points-=Giant.GateCost;
        giant.Open=true;
        paths.SetSouth(true);
        return Notify("Watermolen   /   The path past the pond is open",true);
    }
    bool WakeGiant()
    {
        if(!giant.Open || giant.Awake) return false;
        var no=GiantRefusal();
        if(no!=null) return Notify("Tôntje   /   "+no);
        if(Points<Giant.Fee) return Notify($"Need {Giant.Fee-Points} more points");
        Points-=Giant.Fee;
        giant.Wake(Round,squad?.Count ?? 1);
        return Notify("Tôntje d'n Reus wakes",true);
    }

    readonly List<(NightWatch who,Vector3 at)> standing=new(8);
    // Host, once per tick, after the survivors moved.
    void TickGiant(float dt)
    {
        giant.Kennel=SparrowRound && State==Phase.Wave || IncomingSparrow;
        if(!giant.Awake){summoned=0;prized=calledIn=false;return;}
        if(!calledIn)
        {
            calledIn=true;
            // Woken in the break: the night starts at once and he is part of it.
            if(State==Phase.Break) Timer=0;
        }
        standing.Clear();
        if(squad==null){if(!Down) standing.Add((this,lastPlayer));}
        else foreach(var m in squad)
            if(!m.survivor.Down && !m.survivor.Out && !bus.Now.Holds(m.position)) standing.Add((m.survivor,m.position));
        giant.Tick(dt,standing,(who,hurt)=>{if(who.Hurt<=0) who.StrikePlayer(hurt);},Crush);
        if(giant.Beaten && !prized && giant.now.age>GiantPose.ColdAt){prized=true;GiantPrize();}
        if(Finished || !giant.Fighting) return;
        // The horde keeps its distance from his feet.
        foreach(var w in active)
        {
            if(w.position.y>.09f || w.entry>=0 || w.aboard) continue;
            var away=w.position-giant.now.position;
            away.y=0;
            float d=away.magnitude;
            if(d>1.5f || d<.01f || giant.now.act==Giant.Act.Waking) continue;
            var to=w.position+away/d*(3*dt);
            if(paths.CanPass(w.position,to)) w.position=to;
        }
        // While he still has his bench, a few of the horde keep coming.
        if(State==Phase.Wave && pending==0 && active.Count<3 && !giant.now.broken && !giant.Alone && summoned<24){pending++;summoned++;}
    }
    // Fewer at a time while he is up.
    int HordeCap=>giant.Fighting?(giant.now.broken?2+Players:Mathf.Min(16,6+2*Players)):ActiveCap;

    // The horde under his bench or feet is lost, without points for anyone.
    void Crush(Vector3 at,float radius)
    {
        for(int i=active.Count-1;i>=0;i--)
        {
            var e=active[i];
            if(e.aboard || e.entry>=0 || (e.position-at).sqrMagnitude>radius*radius) continue;
            e.hp=0;e.swing=0;
            e.MarkHit(e.PoseOrigin+Vector3.up,false,true);
            FleshHit?.Invoke(e.PoseOrigin+Vector3.up,false,true,false);
            active.RemoveAt(i);fallen.Add(e);
        }
    }
    void GiantPrize()
    {
        // What was still to come this round stays away.
        pending=partyLeft=0;
        void Give(NightWatch s)
        {
            if(!s.Out) s.RefillAll();
            if(!s.giantHurt && !s.Down) s.cleanGiant=true;
            s.FreePacks++;
            s.Earn(Giant.Prize,"GIANT");
            s.Notify("Tôntje d'n Reus is down   /   Next Pack-a-Punch is free");
        }
        if(squad==null) Give(this);
        else foreach(var m in squad) Give(m.survivor);
    }

    // The giant as this shooter saw him.
    readonly GiantPose sightPose=new();
    Giant.Moment sightMoment;
    bool FaceGiant()
    {
        if(!giant.Vulnerable) return false;
        sightMoment=sight==null?giant.now:giant.At(sightTime);
        sightPose.Solve(sightMoment.act,sightMoment.age,sightMoment.travel,sightMoment.gait,sightMoment.broken,(float)(sightMoment.time%600));
        sightPose.Outline();
        return true;
    }
    // After FaceGiant. The first of his limbs on this line, nearer than `reach`.
    bool OnGiant(Vector3 eye,Vector3 aim,ref float reach,out ZoneHit zone)
    {
        zone=ZoneHit.Torso;
        var from=Giant.Own(sightMoment,eye);
        var way=Quaternion.Euler(0,-sightMoment.yaw,0)*aim;
        float limit=reach;
        foreach(var s in sightPose.body)
        {
            float t=Entry(from,way,s.a,s.b,s.radius);
            if(t<reach){reach=t;zone=s.zone;}
        }
        return reach<limit;
    }
    // After FaceGiant. The point of his skin closest to a place in the world.
    Vector3 GiantSkin(Vector3 to,out float gap)
    {
        var p=Giant.Own(sightMoment,to);
        var skin=p;
        gap=float.MaxValue;
        foreach(var s in sightPose.body)
        {
            var ab=s.b-s.a;
            var on=s.a+ab*Mathf.Clamp01(Vector3.Dot(p-s.a,ab)/Mathf.Max(1e-6f,ab.sqrMagnitude));
            float d=(p-on).magnitude;
            if(d-s.radius>=gap) continue;
            gap=Mathf.Max(0,d-s.radius);
            skin=d<1e-4f?on:on+(p-on)/d*Mathf.Min(d,s.radius);
        }
        return Giant.Place(sightMoment,skin);
    }
    // Every wound passes here. The face and the heart, and all of him while he is dazed, count double.
    void WoundGiant(int damage,bool weak,Vector3 point,bool pay=true,bool counted=false)
    {
        if(!giant.Vulnerable) return;
        // Bullets have already counted each hit on a weak place.
        if(giant.now.act==Giant.Act.Dazed ? !(weak && counted) : weak && !counted) damage*=2;
        // Insta-Kill does not fell him, but it hurts twice as much.
        if(Instant>0) damage*=2;
        stats.dealt=RunStats.Add(stats.dealt,Mathf.Min(damage,giant.hp));
        giant.Wound(damage);
        Hit=.12f;
        if(sight!=null) point+=giant.now.position-sightMoment.position;
        BronzeHit?.Invoke(point,weak);
        if(pay) Earn(Double>0?20:10,"HIT");
    }
    void BlastGiant(Vector3 point,float radius,int damage)
    {
        if(!FaceGiant()) return;
        var skin=GiantSkin(point,out float gap);
        if(gap>=radius) return;
        // Stop short of the skin, which may touch a wall behind him.
        if(gap>.1f && Physics.Linecast(point,Vector3.MoveTowards(skin,point,.05f),1,QueryTriggerInteraction.Ignore)) return;
        WoundGiant(Mathf.CeilToInt(damage*Mathf.Clamp01((radius-gap)/(.77f*radius))),false,skin);
    }
    bool KnifeGiant(Vector3 from,Vector3 aim,float reach)
    {
        if(!FaceGiant()) return false;
        var skin=GiantSkin(from+aim*.6f,out _);
        var d=skin-from;
        if(d.magnitude>=reach || Vector3.Dot(d,aim)<.5f*d.magnitude) return false;
        WoundGiant(MeleeDamage,false,skin);
        return true;
    }
    const int GustGiant=1800;
    void BlowGiant(Vector3 eye,Vector3 aim,float reach,bool packed)
    {
        if(!FaceGiant()) return;
        var skin=GiantSkin(eye+aim*4,out _);
        if(!InGust(eye,aim,skin,packed,out float along) || along>reach) return;
        if(Physics.Linecast(eye,Vector3.MoveTowards(skin,eye,.05f),1,QueryTriggerInteraction.Ignore)) return;
        WoundGiant(packed?GustGiant*3/2:GustGiant,false,skin);
        giant.Stagger();
    }

    // --- snapshots ---
    void WriteGiant(FastBufferWriter w,NightWatch self)
    {
        var m=giant.now;
        w.WriteValueSafe((byte)self.FreePacks);
        w.WriteValueSafe((byte)giant.nextRound);
        w.WriteValueSafe((byte)giant.bursts);Put(w,giant.burstAt);
        w.WriteValueSafe((byte)((int)m.act|(m.broken?16:0)|(giant.Open?32:0)));
        if(m.act==Giant.Act.Bronze) return;
        w.WriteValueSafe(giant.hp);w.WriteValueSafe(giant.max);
        w.WriteValueSafe(m.age);w.WriteValueSafe(m.travel);w.WriteValueSafe((byte)(m.gait*100));
        Put(w,m.position);w.WriteValueSafe((short)(Mathf.DeltaAngle(0,m.yaw)*100));
        w.WriteValueSafe(giant.waveAge);
        if(giant.waveAge>=0) Put(w,giant.waveAt);
        w.WriteValueSafe(giant.stoneAge);
        if(giant.stoneAge>=0){Put(w,giant.stoneFrom);Put(w,giant.stoneTo);w.WriteValueSafe(giant.stoneSpan);}
    }
    void ReadGiant(FastBufferReader r,double sent)
    {
        r.ReadValueSafe(out byte packs);FreePacks=packs;
        r.ReadValueSafe(out byte next);giant.nextRound=next;
        r.ReadValueSafe(out byte bursts);giant.burstAt=Get(r);giant.bursts=bursts;
        r.ReadValueSafe(out byte flags);
        giant.Open=(flags&32)!=0;
        var m=new Giant.Moment{time=sent,act=(Giant.Act)(flags&15),broken=(flags&16)!=0};
        if(m.act!=Giant.Act.Bronze)
        {
            r.ReadValueSafe(out giant.hp);r.ReadValueSafe(out giant.max);
            r.ReadValueSafe(out m.age);r.ReadValueSafe(out m.travel);r.ReadValueSafe(out byte gait);m.gait=gait*.01f;
            m.position=Get(r);r.ReadValueSafe(out short yaw);m.yaw=yaw*.01f;
            r.ReadValueSafe(out giant.waveAge);
            if(giant.waveAge>=0) giant.waveAt=Get(r);
            r.ReadValueSafe(out giant.stoneAge);
            if(giant.stoneAge>=0){giant.stoneFrom=Get(r);giant.stoneTo=Get(r);r.ReadValueSafe(out giant.stoneSpan);}
        }
        else giant.waveAge=giant.stoneAge=-1;
        giant.Receive(m);
    }
}
