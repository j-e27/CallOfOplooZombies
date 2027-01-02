using System;
using UnityEngine;
using Unity.Netcode;

// What one player did in one match. The host counts it for everybody and sends each guest their own.
public sealed partial class NightWatch
{
    [Serializable]
    internal sealed class RunStats
    {
        // Accuracy is about bullets: a blast or a gust of wind is no aimed shot.
        public int fired,landed;
        public int dealt,taken;
        public int blasts,knives;
        // Kills since the last injury, and the best such streak.
        public int unhurt,streak;
        // The farthest kill with a bullet, in metres.
        public float farthest;
        public int earned;
        // Metres on foot. Every player measures their own.
        public float metres;

        internal RunStats Copy()=>(RunStats)MemberwiseClone();
        internal float Accuracy=>fired>0?Mathf.Clamp01(landed/(float)fired):0;
        internal static int Add(int sum,int amount)=>(int)Math.Min(int.MaxValue,(long)sum+Math.Max(0,amount));
        internal void Kill()=>streak=Math.Max(streak,++unhurt);
        internal void Write(FastBufferWriter w)
        {
            w.WriteValueSafe(fired);w.WriteValueSafe(landed);w.WriteValueSafe(dealt);w.WriteValueSafe(taken);
            w.WriteValueSafe((ushort)Math.Min(ushort.MaxValue,blasts));w.WriteValueSafe((ushort)Math.Min(ushort.MaxValue,knives));
            w.WriteValueSafe((ushort)Math.Min(ushort.MaxValue,streak));w.WriteValueSafe((ushort)Mathf.Clamp(Mathf.RoundToInt(farthest*10),0,ushort.MaxValue));
            w.WriteValueSafe(earned);
        }
        internal void Read(FastBufferReader r)
        {
            r.ReadValueSafe(out fired);r.ReadValueSafe(out landed);r.ReadValueSafe(out dealt);r.ReadValueSafe(out taken);
            r.ReadValueSafe(out ushort a);blasts=a;r.ReadValueSafe(out ushort b);knives=b;
            r.ReadValueSafe(out ushort c);streak=c;r.ReadValueSafe(out ushort d);farthest=d*.1f;
            r.ReadValueSafe(out earned);
        }
    }
    internal RunStats stats=new();

    // The hit points a blow really took, so a last shot into a dying zombie does not count for more.
    void NoteDamage(int damage,int left)=>stats.dealt=RunStats.Add(stats.dealt,Instant>0?left:Mathf.Min(damage,left));
    void NoteHarm(int amount)
    {
        if(amount<=0) return;
        stats.taken=RunStats.Add(stats.taken,Mathf.Min(amount,Health));
        stats.unhurt=0;
    }

    internal bool VerifyStats(Vector3 player)
    {
        player.y=.08f;
        Reset();
        spawnTime=2;
        pending=0;
        Walker Stand(float distance,int hp)
        {
            var e=new Walker{position=player+Vector3.forward*distance,hp=hp,age=1};
            active.Add(e);
            return e;
        }
        Equip(Catalogue[0]);
        ReadyIn=0;
        lastPlayer=player;
        Stand(1.2f,20);
        Cooldown=0;ReadyIn=0;
        var eye=player+Vector3.up*EyeHeight;
        Trigger(eye,Vector3.forward,true);
        bool hit=stats.fired==1 && stats.landed==1 && stats.dealt==20 && stats.streak==1 && stats.farthest>.5f && stats.farthest<1.5f;
        Timers(1);
        Trigger(eye,Vector3.up,true);
        hit &= stats.fired==2 && stats.landed==1 && Mathf.Abs(stats.Accuracy-.5f)<.001f;
        Damage(30);
        Stand(1.2f,100);
        handsBusy=0;
        Knife(Vector3.forward);
        bool harm=stats.taken==30 && stats.knives==1 && stats.unhurt==1 && stats.streak==1 && stats.dealt==120;
        Stand(1.2f,90);
        Detonate(player+new Vector3(0,.9f,1.1f),4.8f,850,false);
        harm &= stats.blasts==1 && stats.dealt==210 && stats.taken>=30 && stats.earned==Total;
        using var w=new FastBufferWriter(128,Unity.Collections.Allocator.Temp);
        stats.Write(w);
        using var r=new FastBufferReader(w,Unity.Collections.Allocator.Temp);
        var copy=new RunStats();
        copy.Read(r);
        bool sent=copy.fired==2 && copy.landed==1 && copy.dealt==210 && copy.blasts==1 && copy.knives==1 && copy.earned==stats.earned &&
            Mathf.Abs(copy.farthest-stats.farthest)<.06f && r.Position==r.Length;
        Reset();
        bool clean=stats.fired==0 && stats.dealt==0 && stats.streak==0;
        Debug.Log($"Run statistics hits={hit} harm={harm} sent={sent} clean={clean} passed={hit && harm && sent && clean}");
        return hit && harm && sent && clean;
    }
}
