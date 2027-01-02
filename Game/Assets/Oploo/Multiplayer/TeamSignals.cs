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
        else if(action==1 || action>3 || mode!=NightWatch.Contest.Teams && mode!=NightWatch.Contest.Zombies ||
            !(point.sqrMagnitude<1000000) || Time.unscaledTime<p.taggedUntil-6) return;
        ShowSignal(p,action,point);
        using var w=Packet(17);
        w.WriteValueSafe(action);w.WriteValueSafe(point);w.WriteValueSafe(p.id);
        foreach(var m in people)
            if(m.id!=0 && !m.Bot && (action>=4 || mode!=NightWatch.Contest.Teams || m.team==p.team)) Send(m.id,w);
    }

    internal System.Action pingSound;
    void ShowSignal(Member p,byte action,Vector3 point)
    {
        if(action>=4){p.vote=action==4;return;}
        p.tagPoint=point;p.tagType=action;p.taggedUntil=Time.unscaledTime+7;
        if(mode!=NightWatch.Contest.Teams || p.team==Local?.team) pingSound?.Invoke();
    }
}

public partial class VillageWalk
{
    float activeAt,lossUntil,lastEnemyTime;
    int frameSequence,lastSequence,lostPackets,receivedPackets;
    NightWatch.Walker loneWalker;
    static readonly string[] SignalNames={"Here","Here","Weapon","Objective"};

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
        Choice(Item.Rematch,x-110,y,220,height,$"{action}  {votes}/{humans}",party.Local?.vote!=true);
    }

    // False for a frame that is older than what is on screen.
    bool ReadSequence(FastBufferReader r)
    {
        r.ReadValueSafe(out int n);
        if(n<=lastSequence) return false;
        if(lastSequence>0) lostPackets+=n-lastSequence-1;
        lastSequence=n;
        if(++receivedPackets+lostPackets>=40)
        {
            if(lostPackets*10>=receivedPackets+lostPackets) lossUntil=Time.realtimeSinceStartup+3;
            lostPackets=receivedPackets=0;
        }
        return true;
    }

    static string SignalTarget(byte type,Vector3 point)
    {
        if(type<2) return SignalNames[type];
        if(point==BusMarker) return "Bus";
        if(point==NightWatch.Pump) return "Pump";
        foreach(var post in Shuttle.Posts) if(point==post) return "Bus stop";
        if(point==NightWatch.TombMachine) return "Tombstone";
        if(point==NightWatch.Meal) return NightWatch.MealName;
        for(int i=0;i<NightWatch.Sites.Length;i++)
        {
            if(point!=NightWatch.Sites[i]) continue;
            var site=(NightWatch.Site)i;
            if(site>=NightWatch.Site.HouseWall && site<=NightWatch.Site.HallWall)
                return NightWatch.Catalogue[NightWatch.WallGuns[i-(int)NightWatch.Site.HouseWall]].Name;
            if(site>=NightWatch.Site.Oranje && site<=NightWatch.Site.Deadshot)
                return NightWatch.Brands[i-(int)NightWatch.Site.Oranje];
            if(site==NightWatch.Site.Cabinet) return "Juggernog";
            if(site==NightWatch.Site.Shrine) return "Quick Revive";
            if(site>=NightWatch.Site.GardenBox && site<=NightWatch.LastBox) return "Mystery Box";
            if(site==NightWatch.Site.Power) return "Power";
            if(site==NightWatch.Site.Pack) return "Pack-a-Punch";
            if(site==NightWatch.Site.Bell) return "Church bell";
        }
        return SignalNames[type];
    }

    // A reserved coordinate keeps the reliable ping packet compatible while the bus moves.
    static readonly Vector3 BusMarker=new(0,-500,0);
    Vector3 BusCentre=>watch.bus.Shown.Position+Vector3.up*1.35f;

    void MarkPlace(Vector3 dir)
    {
        var origin=view.transform.position;
        float range=NightWatch.ShotCast(origin,dir,out var hit,100)?hit.distance:100;
        var point=origin+dir*range;
        byte type=0;
        var site=watch.Versus?NightWatch.Site.None:watch.Nearby(transform.position,dir);
        if(!watch.Versus && site!=NightWatch.Site.None)
        {
            type=(byte)(site>=NightWatch.Site.HouseWall && site<=NightWatch.LastBox?2:3);
            point=NightWatch.Sites[(int)site];
        }
        // The use prompt has arm's reach. A ping can target the visible face from across the street.
        if(!watch.Versus)
        {
            float best=float.MaxValue;
            void Target(Vector3 centre,float radius,byte kind,Vector3? anchor=null)
            {
                var delta=centre-origin;
                float depth=Vector3.Dot(dir,delta);
                if(depth<=0 || depth>range+radius) return;
                float miss=(delta-dir*depth).magnitude;
                if(miss>radius || miss/depth>=best) return;
                best=miss/depth;
                point=anchor??centre;
                type=kind;
            }
            for(int i=0;i<NightWatch.Sites.Length;i++)
            {
                var target=(NightWatch.Site)i;
                if(target>=NightWatch.Site.HouseWall && target<=NightWatch.Site.HallWall)
                    Target(NightWatch.Sites[i],.67f,2);
                else if(target==NightWatch.Site.Cabinet || target==NightWatch.Site.Shrine ||
                    target==NightWatch.Site.Power || target==watch.ActiveBox || target>=NightWatch.Site.Oranje && target<=NightWatch.Site.Pack)
                    Target(NightWatch.Sites[i],1.05f,3);
            }
            for(int i=-1;i<=1;i++) Target(BusCentre+watch.bus.Shown.Turn(Vector3.forward*i*1.65f),1.45f,3,BusMarker);
            foreach(var post in Shuttle.Posts) Target(post+Vector3.up*1.6f,.85f,3,post);
            Target(NightWatch.Pump,.9f,3);
            Target(NightWatch.TombMachine,1.05f,3);
            Target(NightWatch.Meal,.55f,3);
        }
        if(type==0 && !hit.collider) return;
        party.Signal(type,point);
    }

    string ConnectionWarning()
    {
        if(party.host || party.Local==null) return null;
        float now=Time.realtimeSinceStartup;
        return now-frameAt>.65f?"Waiting for host":lossUntil>now?"Missing updates":party.Local.ping>180?$"High latency  {party.Local.ping} ms":null;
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
        if(!watch.Versus && ConnectionWarning() is string issue)
            Caption(w*.5f-160,watch.giant.Fighting?128:66,320,30,issue,19,Gold,true);
        foreach(var p in party.people)
            if(p.taggedUntil>Time.unscaledTime && (!watch.Versus || p.team==party.Local.team))
                SignalLabel(p.tagPoint==BusMarker?BusCentre:p.tagPoint,SignalTarget(p.tagType,p.tagPoint)+" · "+p.name,Tint(p),w,h);
    }

    void SignalLabel(Vector3 at,string label,Color ink,float w,float h)
    {
        var screen=view.WorldToViewportPoint(at);
        float x=screen.x*w,y=(1-screen.y)*h-52;
        if(screen.z<=0){x=view.transform.InverseTransformPoint(at).x<0?0:w;y=h*.5f;}
        bool edge=x<128 || x>w-128;
        x=Mathf.Clamp(x,128,w-128);y=Mathf.Clamp(y,h*.18f,h*.77f);
        float half=Mathf.Min(w*.4f,Mathf.Max(118,overlay.Measure(label,18)*.5f+63));
        x=Mathf.Clamp(x,half+8,w-half-8);
        overlay.Board(x-half,y,half*2,34,Theme.Fade(Theme.Night,.9f));
        if(!edge && screen.z>0 && screen.y>0 && screen.y<1)
        {
            float px=screen.x*w,py=(1-screen.y)*h;
            overlay.Round(px-10,py-10,20,20,10,Theme.Night);
            overlay.Round(px-8,py-8,16,16,8,ink);
            overlay.Round(px-4,py-4,8,8,4,Theme.Chalk);
        }
        if(edge) overlay.Arrow(x+(x<w*.5f?12-half:half-12),y+17,14,ink,x<w*.5f);
        Caption(x-half+19,y,half*2-38,34,$"{label}  {Vector3.Distance(at,transform.position):F0} m",18,ink,true);
    }
}
