using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

// Only the host resolves shots. It collects bullet trails, wall impacts and blood here and
// sends them alongside the next snapshot, so everyone sees their own and each other's fire.
public partial class VillageWalk
{
    struct ShotMark
    {
        public byte slot,flags;
        public Vector3 point,normal;
    }
    // The Fx surface id of a wall impact sits in the low two bits and in the two that only blood uses.
    const int WallMark=4,FleshMark=8,HeadMark=16,KillMark=32,MeleeMark=64,BronzeMark=128;
    // Keeps a packet under 900 bytes, inside one datagram. Effects past that are dropped.
    const int MarkCap=64;
    readonly List<ShotMark> shotMarks=new(MarkCap);

    void Mark(ShotMark mark){if(shotMarks.Count<MarkCap) shotMarks.Add(mark);}
    static int PackSurface(int surface)=>surface&3|(surface>>2)*HeadMark;
    static int SurfaceOf(int flags)=>flags&3|(flags/HeadMark&3)<<2;
    // Whoever fired hears and sees that it was their shot. A body that is hit flinches.
    void TellHit(OplooParty.Member shooter,Vector3 point,bool head,bool killed)
    {
        if(shooter==null) return;
        if(shooter==party.Local) NoteHit(head,killed);
        if(!watch.Versus) return;
        OplooParty.Member struck=null;
        float best=1.4f;
        foreach(var p in party.people)
        {
            if(p==party.Local || p==shooter || p.outOfPlay || p.model==null) continue;
            var d=point-p.model.position;
            if(d.y<-.5f || d.y>2.3f) continue;
            d.y=0;
            if(d.sqrMagnitude>=best) continue;
            best=d.sqrMagnitude;struck=p;
        }
        if(struck!=null) struck.rig?.Flinch(shooter.position,head);
    }
    void MarkBlood(OplooParty.Member shooter,Vector3 point,bool head,bool killed,bool melee)
    {
        watchView.BloodAt(point,head,killed,melee);
        // Someone who has just come back is not hurt, so nobody is told they hit them.
        bool counts=killed || shooter.survivor.Hit>0;
        if(counts) TellHit(shooter,point,head,killed);
        if(party.playing) Mark(new ShotMark{slot=(byte)(counts?shooter.slot:NightWatch.Nobody),point=point,
            flags=(byte)(FleshMark|(head?HeadMark:0)|(killed?KillMark:0)|(melee?MeleeMark:0))});
    }
    void MarkBronze(Vector3 point,bool weak)
    {
        watchView.StrikeBronze(point,weak);
        if(party.playing) Mark(new ShotMark{point=point,flags=(byte)(BronzeMark|(weak?HeadMark:0))});
    }
    void MarkShot(NightWatch shooter)
    {
        if(!party.playing) return;
        var p=party.people.Find(m=>m.survivor==shooter);
        if(p==null) return;
        NoteShot(p);
        bool audible=true;
        foreach(var trace in shooter.Traces)
        {
            int surface=WatchView.TraceSurface(trace);
            Mark(new ShotMark{slot=(byte)p.slot,point=trace.end,normal=trace.normal,
                flags=(byte)(surface<0?0:WallMark|PackSurface(surface))});
            // The host's own gun draws its trails from the view model.
            if(p==party.Local || p.rig==null) continue;
            watchView.DrawTrace(p.rig.Muzzle,trace.end,trace.normal,shooter.GunSlot,shooter.Packed,surface,audible);
            if(surface>=0) audible=false;
        }
    }
    void SendMarks()
    {
        if(shotMarks.Count==0) return;
        using var packet=OplooParty.Packet(10);
        packet.WriteValueSafe((byte)shotMarks.Count);
        foreach(var mark in shotMarks)
        {
            packet.WriteValueSafe(mark.slot);packet.WriteValueSafe(mark.flags);
            NightWatch.Put(packet,mark.point);
            if((mark.flags&WallMark)!=0) NightWatch.Put(packet,mark.normal);
        }
        foreach(var m in party.people) if(m!=party.Local) party.Send(m.id,packet,true);
        shotMarks.Clear();
    }
    void ReadMarks(FastBufferReader r)
    {
        r.ReadValueSafe(out byte count);
        int heard=0;
        for(int i=0;i<count;i++)
        {
            r.ReadValueSafe(out byte slot);r.ReadValueSafe(out byte flags);
            var point=NightWatch.Get(r);
            bool wall=(flags&WallMark)!=0;
            var normal=wall?NightWatch.Get(r):Vector3.zero;
            if((flags&BronzeMark)!=0){watchView.StrikeBronze(point,(flags&HeadMark)!=0);continue;}
            if((flags&FleshMark)!=0)
            {
                var seen=watch.OnScreen(point);
                watchView.BloodAt(seen,(flags&HeadMark)!=0,(flags&KillMark)!=0,(flags&MeleeMark)!=0);
                TellHit(party.people.Find(m=>m.slot==slot),seen,(flags&HeadMark)!=0,(flags&KillMark)!=0);
                continue;
            }
            var p=party.people.Find(m=>m.slot==slot);
            if(p==null) continue;
            NoteShot(p);
            bool own=p==party.Local;
            if(!own && p.rig==null) continue;
            // One impact sound per shooter and packet, like the pellets of a local shot.
            bool audible=wall && (heard&1<<slot)==0;
            if(audible) heard|=1<<slot;
            if(NightWatch.Catalogue[own?watch.GunSlot:p.gun].Class==NightWatch.WeaponClass.Wind)
                watch.NoteGale(p.position+Vector3.up*1.5f,point,own?watch.Packed:p.packed);
            watchView.DrawTrace(own?watchView.MuzzleWorld:p.rig.Muzzle,point,normal,
                own?watch.GunSlot:p.gun,own?watch.Packed:p.packed,wall?SurfaceOf(flags):-1,audible);
        }
    }
}
