using UnityEngine;
using System.Collections;

// Two players on one bus over a real connection: the guest pays, rides, shoots and rejoins.
public partial class VillageWalk
{
    static readonly Vector3 HostPlace=new(-.4f,Shuttle.Floor+.02f,1.2f),TargetPlace=new(-.5f,Shuttle.Floor,-1.35f);
    const int RideShots=6;

    IEnumerator RideTest(bool capture)
    {
        yield return null;
        bool ok=false;
        if(party.host) yield return RideHost(capture,r=>ok=r);
        else yield return RideGuest(r=>ok=r);
        Debug.Log($"Ride test seat={(party.host?0:1)} passed={ok}");
        if(party.live) party.Leave();
        while(party.busy) yield return null;
        yield return null;
        Application.Quit(ok?0:1);
    }

    IEnumerator RideHost(bool capture,System.Action<bool> done)
    {
        var bus=watch.bus;
        var guest=party.people.Find(m=>m.slot==1);
        watch.TestOpenRoads();
        watch.TestCalm();
        body.enabled=false;
        transform.position=bus.Now.World(HostPlace);
        body.enabled=true;
        guest.survivor.Grant(5000);
        int purse=guest.survivor.Points;
        guest.position=Shuttle.Posts[1]+bus.Now.Turn(new Vector3(.75f,0,-1.1f))+Vector3.up*.15f;
        guest.respawns++;

        bool paid=false,rode=false,dropped=false,back=false,kept=false,photo=false,left=false;
        float drift=0,rodeAt=0,limit=Time.realtimeSinceStartup+75;
        Vector3 place=default;
        NightWatch.Walker target=null;
        int hits=0,hp=0;
        while(party.playing && Time.realtimeSinceStartup<limit)
        {
            SquadFrame(false,false,false,0);
            float now=Time.realtimeSinceStartup;
            watch.TestGuard();
            paid|=bus.State==Shuttle.Stage.Boarding && guest.survivor.Points==purse-Shuttle.Fare;
            bool here=party.people.Contains(guest);
            bool aboard=here && bus.Now.Holds(guest.position);
            if(capture && !photo && aboard && bus.State==Shuttle.Stage.Boarding && bus.Wait<1.5f)
            {
                photo=true;
                menuPreview=true;
                LateUpdate();
                watchView.HideHands();
                view.transform.position=bus.Shown.World(HostPlace+Vector3.up*1.5f);
                view.transform.LookAt(guest.model.position+Vector3.up);
                Capture("BusPartner.png",1280,720);
                menuPreview=false;
            }
            if(bus.State==Shuttle.Stage.Riding)
            {
                if(!rode && aboard){rode=true;rodeAt=now;place=bus.Now.Local(guest.position);}
                if(rode && target==null && now-rodeAt>1)
                {
                    target=watch.TestRider(TargetPlace);
                    hp=target.hp;
                }
            }
            if(target!=null && target.hp<hp){hits++;hp=target.hp;}
            // A hit shortens the daze.
            if(target!=null) target.stagger=99;
            if(rode && !here) dropped=true;
            if(dropped && here && !back)
            {
                back=true;
                kept=aboard;
            }
            // Everyone keeps their place while the bus moves under them.
            if(rode && aboard && !bus.DoorsOpen)
            {
                var l=bus.Now.Local(guest.position);
                drift=Mathf.Max(drift,new Vector2(l.x-place.x,l.z-place.z).magnitude);
            }
            if(back && bus.State==Shuttle.Stage.Rest && here && !aboard) left=true;
            // The guest is the first to go.
            if(left && !here) break;
            yield return null;
        }
        bool arrived=bus.State==Shuttle.Stage.Rest && bus.Target==0 && bus.Now.Holds(transform.position);
        Debug.Log($"Ride host paid={paid} rode={rode} hits={hits}/{RideShots} drift={drift:F3} dropped={dropped} back={back} kept={kept} arrived={arrived} left={left}");
        done(paid && rode && hits>=RideShots-1 && drift<.1f && dropped && kept && arrived && left);
    }

    IEnumerator RideGuest(System.Action<bool> done)
    {
        var bus=watch.bus;
        bool boarded=false,back=false,steady=true,left=false;
        int shots=0;
        float drift=0,partnerDrift=0,limit=Time.realtimeSinceStartup+70;
        float pressAt=0,shotAt=0,steadyFrom=0,outAt=0;
        while(party.playing && Time.realtimeSinceStartup<limit)
        {
            float now=Time.realtimeSinceStartup;
            int keys=0;
            var way=Vector3.zero;
            bool aboard=bus.Shown.Holds(transform.position);
            bool moving=bus.State==Shuttle.Stage.Riding && !bus.Still;
            if(!boarded)
            {
                if(bus.Ready && watch.BusRuns && Shuttle.StopAt(transform.position)==1 && now>pressAt)
                {
                    pressAt=now+1;
                    keys=4;
                }
                if(bus.State==Shuttle.Stage.Boarding)
                {
                    // Along the kerb to the doors, then straight in.
                    var l=bus.Shown.Local(transform.position);
                    bool lined=Mathf.Abs(l.z)<.2f || l.x<1.2f;
                    way=bus.Shown.World(lined?Vector3.zero:new Vector3(1.95f,0,0))-transform.position;
                    way.y=0;
                    if(lined && way.magnitude<.15f){boarded=true;way=Vector3.zero;}
                }
            }
            else if(!back && moving && watch.Enemies.Count>0)
            {
                var target=watch.Enemies[0];
                var aim=target.position+Vector3.up*1.1f-(transform.position+Vector3.up*1.52f);
                yaw=Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg;
                pitch=-Mathf.Atan2(aim.y,new Vector2(aim.x,aim.z).magnitude)*Mathf.Rad2Deg;
                if(shotAt==0) shotAt=now+.6f;
                if(now>shotAt && shots<RideShots)
                {
                    shotAt=now+.4f;
                    shots++;
                    keys=1;
                }
            }
            if(back && bus.State==Shuttle.Stage.Rest)
            {
                if(outAt==0) outAt=now;
                if(now-outAt<1.6f) way=bus.Shown.Turn(Vector3.right);
                else
                {
                    left=!aboard;
                    // Time for the host to see it.
                    if(now-outAt>3) break;
                }
            }
            transform.rotation=Quaternion.Euler(0,yaw,0);
            Walk(transform.InverseTransformDirection(way.sqrMagnitude>.01f?way.normalized:Vector3.zero),false,Time.deltaTime);
            var before=bus.Shown.Local(transform.position);
            SquadFrame(false,false,false,keys);
            if(boarded && moving && framesReceived>0)
            {
                if(steadyFrom==0) steadyFrom=now+1;
                if(now>steadyFrom)
                {
                    var after=bus.Shown.Local(transform.position);
                    drift=Mathf.Max(drift,new Vector2(after.x-before.x,after.z-before.z).magnitude);
                    steady&=bus.Shown.Holds(transform.position);
                    var mate=party.people.Find(m=>m.slot==0);
                    if(mate?.model!=null)
                    {
                        var l=bus.Shown.Local(mate.model.position);
                        partnerDrift=Mathf.Max(partnerDrift,new Vector2(l.x-HostPlace.x,l.z-HostPlace.z).magnitude);
                    }
                }
            }
            if(shots==RideShots && !back && now>shotAt+.3f)
            {
                party.Leave("Test reconnect");
                while(party.busy) yield return null;
                yield return new WaitForSecondsRealtime(1);
                party.Retry();
                float timeout=Time.realtimeSinceStartup+13;
                while((party.busy || party.live && (!party.playing || framesReceived==0)) && Time.realtimeSinceStartup<timeout)
                {
                    party.Pump();
                    yield return null;
                }
                bus=watch.bus;
                back=party.playing && framesReceived>0;
                steadyFrom=0;
                Debug.Log($"Ride rejoined={back} stage={bus.State} aboard={bus.Now.Holds(party.Local?.position??default)}");
                if(!back) break;
            }
            yield return null;
        }
        Debug.Log($"Ride guest boarded={boarded} shots={shots} drift={drift:F3} partner={partnerDrift:F3} steady={steady} back={back} left={left}");
        done(boarded && shots==RideShots && steady && drift<.03f && partnerDrift<.15f && back && left);
    }
}
