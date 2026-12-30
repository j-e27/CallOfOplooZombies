using UnityEngine;

// The local player on the bus. The bus moves between two pictures, so whoever stands in it is
// moved along by the same amount and keeps walking and looking around freely.
public partial class VillageWalk
{
    bool riding,settled;
    Vector3 seat,seatedAt;

    // Before the simulation runs: the player stands where the bus was last drawn.
    void TakeSeat()
    {
        seatedAt=transform.position;
        riding=watch.bus.Shown.Holds(seatedAt);
        seat=watch.bus.Shown.Local(seatedAt);
    }
    // The same spot in the bus of the current tick.
    Vector3 TickPosition=>riding && transform.position==seatedAt?watch.bus.Now.World(seat):transform.position;

    // After the simulation: draw the bus at its new place and take the player along.
    void MoveWithBus()
    {
        var bus=watch.bus;
        var pose=bus.Shown;
        watchView.PlaceBus(pose);
        // A respawn took the player elsewhere.
        if(riding && transform.position==seatedAt)
        {
            if(!bus.DoorsOpen)
            {
                seat.x=Mathf.Clamp(seat.x,-Shuttle.RoomX,Shuttle.RoomX);
                seat.z=Mathf.Clamp(seat.z,-Shuttle.RoomZ,Shuttle.RoomZ);
            }
            var by=pose.World(seat)-seatedAt;
            if(by.sqrMagnitude>1e-10f)
            {
                transform.position=seatedAt+by;
                fovAnchor+=by;
                watchView.RideAlong(by);
            }
            float turn=Mathf.DeltaAngle(bus.Before.Degrees,pose.Degrees);
            yaw+=turn;
            transform.rotation=Quaternion.Euler(0,yaw,0);
        }
        else if(!watch.Out && !bus.Still) StepAside(pose);
        // Without this the character controller would step back to where it was.
        Physics.SyncTransforms();
    }
    // The bus brakes for people in front of it. Along its flanks it nudges them out of the way.
    void StepAside(Shuttle.Pose pose)
    {
        const float Margin=.42f;
        var l=pose.Local(transform.position);
        if(!Shuttle.Overlaps(l,Margin) || pose.Holds(transform.position)) return;
        float side=l.x<0?-1:1;
        for(int i=0;i<4;i++)
        {
            // Beside it, on either side, or behind it.
            var spot=i<2?new Vector3((i==0?side:-side)*(Shuttle.HalfWidth+Margin),l.y,l.z)
                :new Vector3(0,l.y,(i==2?-1:1)*Mathf.Sign(watch.bus.Speed)*(Shuttle.HalfLength+Margin));
            var p=pose.World(spot);
            if(Physics.CheckCapsule(p+Vector3.up*.45f,p+Vector3.up*(body.height-.34f),.31f,1|1<<3,QueryTriggerInteraction.Ignore)) continue;
            transform.position=p;
            return;
        }
    }
    // Where the host says this player is, on the screen of a guest.
    void FollowHost(Vector3 host,bool fresh)
    {
        var place=watch.bus.OnScreen(host);
        bool aboard=watch.bus.Now.Holds(host);
        if(settled || !aboard)
        {
            settled=true;
            if((place-transform.position).sqrMagnitude<=9 || !fresh) return;
        }
        settled=true;
        body.enabled=false;
        transform.position=place;
        body.enabled=true;
        fallSpeed=0;
    }
    // A team mate's body: smooth on foot, and fixed to the floor of the bus while riding.
    void MovePartner(OplooParty.Member p,Transform t)
    {
        var along=watch.bus.Along(t.position);
        p.rig.RideAlong(along-t.position);
        t.position=Vector3.Lerp(along,watch.bus.OnScreen(p.position),1-Mathf.Exp(-18*Time.deltaTime));
    }
    // Let teammates approaching the open door see the same host countdown.
    bool BusNotice(out Prompt notice)
    {
        notice=default;
        var bus=watch.bus;
        if(bus.State!=Shuttle.Stage.Boarding || !bus.Shown.Holds(transform.position) &&
            (!party.playing || (transform.position-bus.Shown.Position).sqrMagnitude>100)) return false;
        notice=new Prompt{title="Bus to "+Shuttle.Names[Shuttle.Next(bus.Target)],detail=$"Doors close in {Mathf.CeilToInt(bus.Wait)}s"};
        return true;
    }
    Prompt StopPrompt(string key)
    {
        var bus=watch.bus;
        int stop=Mathf.Max(0,Shuttle.StopAt(transform.position));
        string other=Shuttle.Names[Shuttle.Next(stop)];
        if(!watch.BusRuns) return new Prompt{title="Bus stop",detail="Runs once both street gates are open"};
        switch(bus.State)
        {
            case Shuttle.Stage.Rest:
                if(bus.Wait>0) return new Prompt{title="Bus to "+other,detail="Next ride in "+WatchView.Clock(bus.Wait)};
                return new Prompt{key=key,title="Bus to "+other,
                    detail=stop==2?"Free return to the church":bus.Target==stop?"One fare for the whole team":"One fare for the team, comes from "+Shuttle.Names[bus.Target],cost=Shuttle.Price(stop)};
            case Shuttle.Stage.Boarding:
                return bus.Target==stop?new Prompt{title="Get in",detail=$"Doors close in {Mathf.CeilToInt(bus.Wait)}s"}:
                    new Prompt{title="Bus",detail="Leaving "+Shuttle.Names[bus.Target]+" soon"};
            default:
                return new Prompt{title="Bus",detail=bus.Target==stop?"On its way to this stop":"On its way to "+Shuttle.Names[bus.Target]};
        }
    }
}
