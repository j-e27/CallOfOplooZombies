using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

// Flashbangs and smoke, only in matches between players. The host owns everything that flies or
// smokes; guests receive the lists with every snapshot.
public sealed partial class NightWatch
{
    internal sealed class Can
    {
        public byte id;
        public Throw kind;
        public readonly Canister body=new();
        public float age;
        internal OplooParty.Member by;
    }
    internal sealed class Cloud
    {
        public byte id;
        public Vector3 point;
        public float age;
    }
    internal readonly List<Can> Cans=new();
    internal readonly List<Cloud> Clouds=new();
    byte canCount;
    // Seconds until this player can see normally again.
    internal float Dazed {get;private set;}
    internal const float SmokeLife=13,SmokeRadius=3.6f,FlashReach=16,FlashTime=3.6f;
    const float FlashFuse=1.5f,SmokeFuse=1.1f;

    void ResetThrowables()
    {
        Cans.Clear();Clouds.Clear();
        canCount=0;Dazed=0;boons=0;
        FirstThrow=Throw.Grenade;SecondThrow=Throw.Flash;
    }
    // Both slots, except a grenade in the first: that one can be cooked and has its own way.
    void Toss(bool second,Vector3 origin,Vector3 aim)
    {
        var kind=second?SecondThrow:FirstThrow;
        if(kind==Throw.Grenade || (second?Lures:Frags)<=0) return;
        if(second) Lures--;else Frags--;
        shield=0;
        LowerWeapon(.38f);
        var can=new Can{id=++match.canCount,kind=kind,by=me};
        can.body.active=true;
        can.body.position=origin;
        can.body.velocity=aim*16+Vector3.up*2;
        match.Cans.Add(can);
    }
    void TickThrowables(float dt)
    {
        for(int i=Clouds.Count-1;i>=0;i--) if((Clouds[i].age+=dt)>=SmokeLife) Clouds.RemoveAt(i);
        for(int i=Cans.Count-1;i>=0;i--)
        {
            var can=Cans[i];
            Fly(can.body,dt);
            can.age+=dt;
            // Smoke waits until it lies still, a flash goes off wherever it is.
            bool ready=can.kind==Throw.Flash?can.age>=FlashFuse:can.age>=SmokeFuse && can.body.landed || can.age>=4;
            if(!ready) continue;
            Cans.RemoveAt(i);
            if(can.kind==Throw.Flash) Flash(can);
            else Clouds.Add(new Cloud{id=can.id,point=can.body.position});
        }
    }
    void Flash(Can can)
    {
        var point=can.body.position+Vector3.up*.12f;
        Explosion?.Invoke(point,Burn.White);
        foreach(var m in squad)
        {
            // Your own flash blinds you too, that of a teammate does not.
            if(m.survivor.Out || m!=can.by && !Foes(can.by,m)) continue;
            float time=m.survivor.Blinded(point,m.position,Quaternion.Euler(m.pitch,m.yaw,0)*Vector3.forward);
            if(time<=0) continue;
            m.survivor.Dazed=Mathf.Max(m.survivor.Dazed,time);
            if(m!=can.by) can.by.survivor.Hit=.12f;
        }
    }
    // How long a flash blinds somebody: less from afar, much less when looking away, nothing behind a wall.
    float Blinded(Vector3 point,Vector3 feet,Vector3 look)
    {
        if(shield>0) return 0;
        var eye=feet+Vector3.up*EyeHeight;
        var to=point-eye;
        float distance=to.magnitude;
        if(distance>=FlashReach || Physics.Linecast(point,eye,1,QueryTriggerInteraction.Ignore)) return 0;
        float near=1-Mathf.InverseLerp(5,FlashReach,distance);
        float facing=distance<.4f?1:Mathf.Lerp(.25f,1,Mathf.InverseLerp(-.1f,.6f,Vector3.Dot(to/distance,look)));
        return FlashTime*near*facing*(Tough?ToughFlash:1);
    }

    // ---- the end of every snapshot of a match between players

    void WriteThrowables(FastBufferWriter w,NightWatch self)
    {
        w.WriteValueSafe((byte)self.FirstThrow);w.WriteValueSafe((byte)self.SecondThrow);w.WriteValueSafe((byte)self.boons);
        w.WriteValueSafe((byte)Mathf.Min(255,Mathf.CeilToInt(self.Dazed*50)));
        w.WriteValueSafe((byte)Cans.Count);
        foreach(var can in Cans){w.WriteValueSafe(can.id);w.WriteValueSafe((byte)can.kind);Put(w,can.body.position);}
        w.WriteValueSafe((byte)Clouds.Count);
        foreach(var cloud in Clouds){w.WriteValueSafe(cloud.id);w.WriteValueSafe((byte)(cloud.age*10));Put(w,cloud.point);}
    }
    void ReadThrowables(FastBufferReader r)
    {
        r.ReadValueSafe(out byte first);FirstThrow=(Throw)first;
        r.ReadValueSafe(out byte second);SecondThrow=(Throw)second;
        r.ReadValueSafe(out byte owned);boons=owned;
        r.ReadValueSafe(out byte dazed);Dazed=dazed*.02f;
        Cans.Clear();Clouds.Clear();
        r.ReadValueSafe(out byte flying);
        for(int i=0;i<flying;i++)
        {
            r.ReadValueSafe(out byte id);r.ReadValueSafe(out byte kind);
            var can=new Can{id=id,kind=(Throw)kind};
            can.body.position=Get(r);
            Cans.Add(can);
        }
        r.ReadValueSafe(out byte smoking);
        for(int i=0;i<smoking;i++)
        {
            r.ReadValueSafe(out byte id);r.ReadValueSafe(out byte age);
            Clouds.Add(new Cloud{id=id,age=age*.1f,point=Get(r)});
        }
    }
}
