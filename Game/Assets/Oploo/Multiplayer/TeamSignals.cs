using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;

internal sealed partial class OplooParty
{
    // One reliable message for occasional player actions. Only the server assigns the sender.
    internal void Signal(byte action,Vector3 point)
    {
        if(!live || Local==null) return;
        if(host) Relay(Local,action,point);
        else
        {
            using var w=Packet(17);
            w.WriteValueSafe(action);w.WriteValueSafe(point);
            Send(0,w);
        }
    }

    void ReadSignal(ulong sender,FastBufferReader r)
    {
        r.ReadValueSafe(out byte action);
        r.ReadValueSafe(out Vector3 point);
        if(host)
        {
            var p=Find(sender);
            if(p!=null) Relay(p,action,point);
        }
        else
        {
            r.ReadValueSafe(out ulong who);
            var p=Find(who);
            if(p!=null && playing) ShowSignal(p,action,point);
        }
    }

    void Relay(Member p,byte action,Vector3 point)
    {
        if(!playing)
        {
            if((action==5 || action==6) && p.afk!=(action==5)){p.afk=action==5;Roster();}
            return;
        }
        if(action==4)
        {
            if(!people[0].survivor.Finished) return;
            action=(byte)(p.vote?7:4);
        }
        else if(action>3 || mode!=NightWatch.Contest.Teams && mode!=NightWatch.Contest.Zombies ||
            !(point.sqrMagnitude<1000000) || Time.unscaledTime<p.taggedUntil-6) return;
        ShowSignal(p,action,point);
        using var w=Packet(17);
        w.WriteValueSafe(action);w.WriteValueSafe(point);w.WriteValueSafe(p.id);
        foreach(var m in people)
            if(m.id!=0 && !m.Bot && (action>=4 || mode!=NightWatch.Contest.Teams || m.team==p.team)) Send(m.id,w);
    }

    static void ShowSignal(Member p,byte action,Vector3 point)
    {
        if(action>=4){p.vote=action==4;return;}
        p.tagPoint=point;p.tagType=action;p.taggedUntil=Time.unscaledTime+7;
    }
}

public partial class VillageWalk
{
    float activeAt,lossUntil,lastEnemyTime;
    int frameSequence,lastSequence,lostPackets,receivedPackets;
    NightWatch.Walker loneWalker;
    static readonly string[] SignalNames={"Here","Danger","Weapon","Objective"};

    void CheckIdle()
    {
        var local=party.Local;
        float now=Time.unscaledTime;
        if(!party.live || party.playing || local==null || Keyboard.current?.anyKey.isPressed==true ||
            Mouse.current!=null && (Mouse.current.delta.ReadValue()!=Vector2.zero || Mouse.current.leftButton.isPressed) ||
            Gamepad.current?.buttonSouth.isPressed==true) activeAt=now;
        if(!party.live || party.playing || local==null) return;
        bool idle=now-activeAt>60;
        if(idle==local.afk) return;
        party.Signal((byte)(idle?5:6),Vector3.zero);
        local.afk=idle;
    }

    void RematchButton(float x,float y,float height)
    {
        int humans=0,votes=0;
        foreach(var m in party.people) if(!m.Bot){humans++;if(m.vote) votes++;}
        string action=party.Local?.vote==true?"Cancel vote":"Rematch";
        Choice(Item.Rematch,x-110,y,220,height,$"{action}  {votes}/{humans}");
    }

    void ReadSequence(FastBufferReader r)
    {
        r.ReadValueSafe(out int n);
        if(n<=lastSequence) return;
        if(lastSequence>0) lostPackets+=n-lastSequence-1;
        lastSequence=n;
        if(++receivedPackets+lostPackets>=40)
        {
            if(lostPackets*10>=receivedPackets+lostPackets) lossUntil=Time.realtimeSinceStartup+3;
            lostPackets=receivedPackets=0;
        }
    }

    void MarkPlace(Vector3 dir)
    {
        var origin=view.transform.position;
        float range=Physics.Raycast(origin,dir,out var hit,100,1)?hit.distance:75;
        var point=origin+dir*range;
        byte type=0;
        var site=watch.Versus?NightWatch.Site.None:watch.Nearby(transform.position,dir);
        if(!watch.Versus && site!=NightWatch.Site.None)
        {
            type=(byte)(site>=NightWatch.Site.HouseWall && site<=NightWatch.Site.MillBox?2:3);
            point=NightWatch.Sites[(int)site];
        }
        void Danger(Vector3 at)
        {
            var v=at-origin;
            float d=Vector3.Dot(dir,v);
            if(d<=0 || d>range || (v-dir*d).sqrMagnitude>1.5f) return;
            type=1;point=at;range=d;
        }
        if(watch.Versus)
        {
            foreach(var m in party.people) if(m.team!=party.Local.team && !m.outOfPlay) Danger(m.position+Vector3.up);
        }
        else foreach(var e in watch.Enemies) Danger(e.Skull);
        party.Signal(type,point);
    }

    void DrawSignals(float w,float h)
    {
        if(!watch.Versus && watch.State==NightWatch.Phase.Wave && watch.Remaining==1 && watch.Enemies.Count==1)
        {
            var e=watch.Enemies[0];
            if(loneWalker!=e){loneWalker=e;lastEnemyTime=0;}
            lastEnemyTime+=Time.deltaTime;
            if(lastEnemyTime>=60) SignalLabel(e.Skull,"Last enemy",Gold,w,h);
        }
        else loneWalker=null;
        if(!party.playing) return;
        if(!party.host && party.Local!=null)
        {
            float now=Time.realtimeSinceStartup;
            string issue=now-frameAt>.65f?"Waiting for host":lossUntil>now?"Missing updates":party.Local.ping>180?$"High latency  {party.Local.ping} ms":null;
            if(issue!=null) Caption(w*.5f-160,54,320,30,issue,19,Gold,true);
        }
        foreach(var p in party.people)
            if(p.taggedUntil>Time.unscaledTime && (!watch.Versus || p.team==party.Local.team))
                SignalLabel(p.tagPoint,SignalNames[p.tagType]+" · "+p.name,p.tagType==1?Theme.Danger:Tint(p),w,h);
    }

    void SignalLabel(Vector3 at,string label,Color ink,float w,float h)
    {
        var screen=view.WorldToViewportPoint(at);
        float x=screen.x*w,y=(1-screen.y)*h-52;
        if(screen.z<=0){x=view.transform.InverseTransformPoint(at).x<0?0:w;y=h*.5f;}
        bool edge=x<128 || x>w-128;
        x=Mathf.Clamp(x,128,w-128);y=Mathf.Clamp(y,h*.18f,h*.77f);
        overlay.Board(x-118,y,236,34,Theme.Fade(Theme.Night,.86f));
        if(edge) overlay.Arrow(x+(x<w*.5f?-106:106),y+17,14,ink,x<w*.5f);
        Caption(x-99,y,198,34,$"{label}  {Vector3.Distance(at,transform.position):F0} m",16,ink,true);
    }
}
