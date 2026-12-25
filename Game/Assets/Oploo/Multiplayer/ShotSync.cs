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
    // Low two bits hold the Fx surface id of a wall impact.
    const int WallMark=4,FleshMark=8,HeadMark=16,KillMark=32,MeleeMark=64,BronzeMark=128;
    // Keeps a packet under 900 bytes, inside one datagram. Effects past that are dropped.
    const int MarkCap=64;
    readonly List<ShotMark> shotMarks=new(MarkCap);

    void Mark(ShotMark mark){if(shotMarks.Count<MarkCap) shotMarks.Add(mark);}
    void MarkBlood(Vector3 point,bool head,bool killed,bool melee)
    {
        watchView.BloodAt(point,head,killed,melee);
        if(party.playing) Mark(new ShotMark{point=point,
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
                flags=(byte)(surface<0?0:WallMark|surface)});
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
                watchView.BloodAt(watch.OnScreen(point),(flags&HeadMark)!=0,(flags&KillMark)!=0,(flags&MeleeMark)!=0);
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
                own?watch.GunSlot:p.gun,own?watch.Packed:p.packed,wall?flags&3:-1,audible);
        }
    }
}
