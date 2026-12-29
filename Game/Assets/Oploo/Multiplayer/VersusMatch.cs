using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;

// Player against player over the room: what a snapshot adds, the choice of weapons and the kill list.
public sealed partial class NightWatch
{
    internal int finalBy=Nobody,finalOf=Nobody,finalGun;
    internal bool finalHead,lethalHead;
    internal int lethalWeapon;
    internal bool Shielded=>shield>0;
    void WriteContest(FastBufferWriter w,NightWatch self)
    {
        w.WriteValueSafe((ushort)TeamScore[0]);w.WriteValueSafe((ushort)TeamScore[1]);w.WriteValueSafe((ushort)Limit);
        w.WriteValueSafe((byte)self.HitFrom);w.WriteValueSafe(self.Shielded);
        w.WriteValueSafe((byte)squad.Count);
        foreach(var p in squad)
        {
            p.assists=p.survivor.Assists;
            w.WriteValueSafe((byte)p.slot);w.WriteValueSafe((byte)p.tier);w.WriteValueSafe(p.done);w.WriteValueSafe((byte)Mathf.Min(p.assists,255));
            w.WriteValueSafe((byte)0); // Reserved former dive flag.
        }
        WriteThrowables(w,self);
        w.WriteValueSafe((byte)finalBy);w.WriteValueSafe((byte)finalOf);
        w.WriteValueSafe((byte)finalGun);w.WriteValueSafe(finalHead);
        w.WriteValueSafe((byte)self.lethalWeapon);w.WriteValueSafe(self.lethalHead);
        WriteDrops(w);
    }
    void ReadContest(FastBufferReader r,OplooParty party,double sent)
    {
        r.ReadValueSafe(out ushort a);r.ReadValueSafe(out ushort b);r.ReadValueSafe(out ushort limit);
        TeamScore[0]=a;TeamScore[1]=b;Limit=limit;
        r.ReadValueSafe(out byte from);HitFrom=from;
        r.ReadValueSafe(out bool guarded);shield=guarded?1:0;
        r.ReadValueSafe(out byte count);
        bodies.Clear();
        for(int i=0;i<count;i++)
        {
            r.ReadValueSafe(out byte slot);r.ReadValueSafe(out byte tier);r.ReadValueSafe(out bool done);r.ReadValueSafe(out byte helped);r.ReadValueSafe(out byte pose);
            var p=party.people.Find(m=>m.slot==slot);
            if(p==null) continue;
            p.tier=tier;p.done=done;p.assists=helped;
            if(p==party.Local || p.outOfPlay) continue;
            // A new life starts somewhere else, so it gets a new trail.
            bool fresh=p.body==null || p.bodyLife!=p.respawns;
            if(fresh){p.body=new Walker{slot=slot,rival=p,hp=1,age=1,track=new Track()};p.bodyLife=p.respawns;}
            p.body.track.Add(new Sample{time=sent,position=p.position,heading=p.yaw*Mathf.Deg2Rad,age=1,crawler=(pose&1)!=0});
            if(fresh) p.body.track.Show(p.body,sent,0);
            bodies.Add(p.body);
        }
        ReadThrowables(r);
        if(r.Position>=r.Length) return;
        r.ReadValueSafe(out byte by);r.ReadValueSafe(out byte victim);
        r.ReadValueSafe(out byte gun);r.ReadValueSafe(out finalHead);
        finalBy=by;finalOf=victim;finalGun=gun;
        r.ReadValueSafe(out byte fatal);lethalWeapon=fatal;r.ReadValueSafe(out lethalHead);
        ReadDrops(r);
    }
}

public partial class VillageWalk
{
    struct Fell
    {
        public string killer,victim,what;
        public Color by,of;
        public int weapon;
        public bool head,own;
        public float at;
    }
    const int KillLines=5;
    const float KillTime=6;
    readonly List<Fell> killList=new();
    string victimName="",killerName="",killerGun="";
    float victimAt=-99;
    // Kept between matches, so a rematch starts with the same weapons.
    int kit;

    static readonly Color[] SideTint={new(.35f,.78f,1),new(1,.6f,.2f)};
    // Your team in a team match, otherwise your own colour.
    Color Tint(OplooParty.Member p)=>party.mode==NightWatch.Contest.Teams?SideTint[p.team&1]:Colours[p.slot];
    bool Mate(OplooParty.Member p)=>p==party.Local || !watch.Versus || watch.Mode==NightWatch.Contest.Teams && p.team==party.Local.team;

    void BeginVersus()
    {
        // The match can start while somebody is still typing the name of a class.
        if(typing==Item.ClassName) EndClassName();
        killList.Clear();
        victimAt=-99;
        killerName=killerGun="";
        wounds.Clear();
        ResetMinimap();
        medals.Clear();
        if(!party.host)
        {
            watch.JoinVersus(party.mode,party.people.Count,party.ground);
            party.SendKit(classes[kit]);
            FaceOpen();
            return;
        }
        // A copy, so editing a class does not change the life you are in.
        party.Local.kit=classes[kit].Copy();
        // The boards of this area count as walls.
        watchView.ShowClosures(party.ground);
        watch.RefreshRoutes();
        watch.StartVersus(party.mode,party.ground,party.pvpHealth);
        watch.Killed=(killer,victim,weapon,head)=>{
            NoteKill(killer,victim,weapon,head);
            party.SendKill(killer,victim,weapon,head);
        };
        watch.Honoured=(slot,medal)=>{
            var p=party.people.Find(m=>m.slot==slot);
            if(p==party.Local) NoteMedal(medal);
            else if(p!=null) party.SendMedal(p.id,medal);
        };
        PlaceAfterRespawn(party.Local);
    }
    static string Cause(int weapon)=>weapon==NightWatch.KnifeKill?"Knife":weapon==NightWatch.GrenadeKill?"Grenade":
        weapon<NightWatch.Catalogue.Length?ShortName(NightWatch.Catalogue[weapon]):"";
    // "AN-94 RIFLE" reads as shouting in a list.
    static string ShortName(NightWatch.Gear gun)
    {
        var words=gun.Name.Split(' ');
        for(int i=0;i<words.Length;i++)
            if((words[i].Length>3 || words[i]=="GUN") && words[i] is not ("MSMC" or "HAMR" or "FAMAS" or "SCAR-H") && !System.Array.Exists(words[i].ToCharArray(),char.IsDigit)) words[i]=string.Join("-",System.Array.ConvertAll(words[i].Split('-'),part=>part.Length==0?part:part[0]+part.Substring(1).ToLowerInvariant()));
        return string.Join(" ",words);
    }
    void NoteKill(int killer,int victim,int weapon,bool head)
    {
        var by=party.people.Find(m=>m.slot==killer);
        var of=party.people.Find(m=>m.slot==victim);
        if(of==null) return;
        float now=Time.unscaledTime;
        if(by!=null && by!=of) of.rig?.Killed(by.position,weapon,head);
        killList.Add(new Fell{killer=by?.name??"",victim=of.name,what=by==null?"died":Cause(weapon),weapon=by==null?NightWatch.NoWeapon:weapon,by=by==null?Theme.Haze:Tint(by),of=Tint(of),
            head=head,own=by==party.Local || of==party.Local,at=now});
        if(killList.Count>KillLines) killList.RemoveAt(0);
        if(by!=null && by==party.Local){victimName=of.name;victimAt=now;killAt=now;killHead=head;}
        if(of==party.Local){killerName=by?.name??"";killerGun=by==null?"":Cause(weapon);}
    }
    // The number keys pick the weapons for the next life.
    void PickKit()
    {
        if(!watch.Versus || watch.Mode==NightWatch.Contest.GunGame || watch.Finished || chatting || page!=Page.Home) return;
        var key=Keyboard.current;
        if(key==null) return;
        for(int i=0;i<classes.Length;i++)
            if(key[(Key)((int)Key.Digit1+i)].wasPressedThisFrame) ChooseKit(i);
    }
    void ChooseKit(int index)
    {
        kit=index;
        kitAt=Time.unscaledTime;
        if(party.host) watch.ChooseKit(party.Local,classes[index]);
        else party.SendKit(classes[index]);
    }
    // Look into the open after a respawn instead of at a wall.
    void FaceOpen()
    {
        float best=-1;
        var middle=watch.Area.Middle-transform.position;
        for(int i=0;i<12;i++)
        {
            float angle=i*30;
            var way=Quaternion.Euler(0,angle,0)*Vector3.forward;
            float free=Physics.SphereCast(transform.position+Vector3.up*1.3f,.25f,way,out var wall,24,1,QueryTriggerInteraction.Ignore)?wall.distance:24;
            middle.y=0;
            free+=5*Vector3.Dot(way,middle.normalized);
            if(free<=best) continue;
            best=free;yaw=angle;
        }
        pitch=0;
        transform.rotation=Quaternion.Euler(0,yaw,0);
    }
    // Back to the lobby with everyone still in it.
    void BackToRoom()
    {
        watch.Killed=null;
        watch.Honoured=null;
        Switch(Mode.Menu);
        page=Page.Party;
        ResetFocus();
    }
    // Guests stand where their shooter sees them: a moment ago, between two snapshots.
    void MoveRival(OplooParty.Member p,Transform t)
    {
        if(p.outOfPlay) return;
        if(!party.host && p.body!=null)
        {
            t.position=p.body.position;
            t.rotation=Quaternion.LookRotation(p.body.heading);
            return;
        }
        if((t.position-p.position).sqrMagnitude>16) t.position=p.position;
        t.position=Vector3.Lerp(t.position,p.position,1-Mathf.Exp(-18*Time.deltaTime));
        t.rotation=Quaternion.Euler(0,p.yaw,0);
    }
}
