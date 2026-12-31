using UnityEngine;

// Scripted check of the bus: the road is wide enough, the fare, the ride, walkers climbing
// aboard, braking for people, and that nobody ends up inside or on top of it.
public partial class VillageWalk
{
    bool VerifyBus()
    {
        bool graphics=SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null;
        Switch(Mode.Survive);
        var bus=watch.bus;
        void Place(Vector3 p,float heading=0)
        {
            body.enabled=false;
            yaw=heading;pitch=4;fallSpeed=0;
            transform.SetPositionAndRotation(p,Quaternion.Euler(0,heading,0));
            body.enabled=true;
            Physics.SyncTransforms();
        }
        // One frame of singleplayer. `way` is in world space.
        void Frame(Vector3 way=default,bool sprint=false)
        {
            transform.rotation=Quaternion.Euler(0,yaw,0);
            Walk(transform.InverseTransformDirection(way),sprint,TickTime);
            TakeSeat();
            watch.SettleRiders();
            watch.Tick(TickTime,TickPosition,Quaternion.Euler(pitch,yaw,0)*Vector3.forward,false);
            watch.ShowRiders(0);
            MoveWithBus();
            watchView.Draw(watch);
            Physics.SyncTransforms();
        }
        void Shot(string name)
        {
            if(!graphics) return;
            menuPreview=true;
            watchView.Draw(watch);
            LateUpdate();
            Capture(name+".png",1600,900);
        }
        void Outside(string name,Vector3 from,Vector3 to)
        {
            if(!graphics) return;
            menuPreview=false;
            overlay.Begin(false);
            watchView.Draw(watch);
            LateUpdate();
            watchView.HideHands();
            view.transform.position=from;
            view.transform.LookAt(to);
            Capture(name+".png",1600,900);
            menuPreview=true;
        }
        var stop=new Vector3[2];
        for(int i=0;i<2;i++) stop[i]=Shuttle.Posts[i]+Shuttle.AtStop(i).Turn(new Vector3(.75f,0,-1.1f))+Vector3.up*.15f;

        // No service while a gate is shut.
        watch.TestCalm();
        watch.Grant(10000);
        Place(stop[1],-90);
        Frame();
        bool closed=LocalAction()==NightWatch.BusAction && !watch.ActivateDefence(NightWatch.BusAction) && bus.Ready;
        watch.TestOpenRoads();
        watchView.Draw(watch);
        Physics.SyncTransforms();

        // The whole lane, with a hand's width to spare.
        int tight=0;
        float low=9,high=-9;
        HousePaths.Vehicle.SetActive(false);
        Physics.SyncTransforms();
        string last="";
        for(float z=Shuttle.AtStop(2).Route;z<=41;z+=.25f)
        {
            var pose=new Shuttle.Pose(z);
            var turn=Quaternion.Euler(0,pose.Degrees,0);
            foreach(var hit in Physics.OverlapBox(pose.Position+Vector3.up*1.6f,new(Shuttle.HalfWidth+.1f,1.2f,Shuttle.HalfLength+.1f),turn,1|1<<3|1<<4,QueryTriggerInteraction.Ignore))
            {
                if(hit==body) continue;
                tight++;
                if(hit.name!=last) Debug.Log($"Bus lane z={z:F2} touches {hit.name} layer={hit.gameObject.layer} bounds={hit.bounds}");
                last=hit.name;
            }
            foreach(int side in new[]{-1,1})
                if(Physics.Raycast(pose.World(new Vector3(side*.95f,1.5f,0)),Vector3.down,out var road,3,1,QueryTriggerInteraction.Ignore))
                {
                    low=Mathf.Min(low,road.point.y);high=Mathf.Max(high,road.point.y);
                }
        }
        HousePaths.Vehicle.SetActive(true);
        Physics.SyncTransforms();
        bool lane=tight==0 && low>-.12f && high<.2f;
        Debug.Log($"Bus lane clear={tight==0} touches={tight} road={low:F3}..{high:F3}");

        // Fare: refused when short, charged once, and the bus is already at this stop.
        Place(stop[1],-90);
        Frame();
        Shot("BusStop");
        int purse=watch.Points;
        watch.Grant(Shuttle.Fare-1-purse);
        bool fare=!watch.ActivateDefence(NightWatch.BusAction) && watch.Points==Shuttle.Fare-1 && bus.Ready;
        watch.Grant(purse-Shuttle.Fare+1);
        fare &= watch.ActivateDefence(NightWatch.BusAction) && watch.Points==purse-Shuttle.Fare &&
            !watch.ActivateDefence(NightWatch.BusAction) && watch.Points==purse-Shuttle.Fare;
        // Walk in over the ramp.
        bool Board()
        {
            for(int i=0;i<420 && bus.State==Shuttle.Stage.Boarding;i++)
            {
                var l=bus.Shown.Local(transform.position);
                bool lined=Mathf.Abs(l.z)<.2f || l.x<1.2f;
                var aim=bus.Shown.World(lined?new Vector3(0,0,0):new Vector3(1.95f,0,0));
                var way=aim-transform.position;
                way.y=0;
                if(lined && way.magnitude<.12f) return true;
                Frame(way.normalized);
            }
            return false;
        }
        bool boarded=Board() && transform.position.y>.22f && transform.position.y<.5f;
        Debug.Log($"Bus closed={closed} fare={fare} boarded={boarded} at={bus.Shown.Local(transform.position)}");
        Shot("BusInside");

        // The ride: a walker beside the road jumps aboard and strikes, the rider keeps their place.
        bool leapt=false,struck=false,steady=true,shoot=false,midair=false;
        float drift=0,seconds=0;
        int health=watch.Health;
        NightWatch.Walker guest=null,inLane=null;
        void Watch(NightWatch.Walker w)
        {
            var to=w.position-transform.position;
            yaw=Mathf.Atan2(to.x,to.z)*Mathf.Rad2Deg;
            transform.rotation=Quaternion.Euler(0,yaw,0);
        }
        for(int i=0;i<60*40 && !(bus.State==Shuttle.Stage.Rest && bus.Target==0);i++)
        {
            if(guest==null && bus.State==Shuttle.Stage.Riding && bus.Now.Z<22 && bus.Now.Z>10)
            {
                inLane=watch.TestWalker(new Shuttle.Pose(bus.Now.Z-5).Position+Vector3.up*.08f);
                var beside=new Shuttle.Pose(bus.Now.Z-3).World(new Vector3(-1.75f,.08f,0));
                guest=watch.TestWalker(beside);
            }
            if(inLane!=null) inLane.stagger=1;
            var seatBefore=bus.Shown.Local(transform.position);
            Frame();
            var seatNow=bus.Shown.Local(transform.position);
            if(bus.State==Shuttle.Stage.Riding)
            {
                seconds+=TickTime;
                drift=Mathf.Max(drift,new Vector2(seatNow.x-seatBefore.x,seatNow.z-seatBefore.z).magnitude);
                steady &= bus.Shown.Holds(transform.position);
            }
            if(guest!=null && guest.aboard) leapt=true;
            // Halfway in, seen by the rider and from the street.
            if(leapt && guest.leap<=.5f && !midair)
            {
                midair=true;
                Watch(guest);
                Shot("BusLeap");
                Outside("BusBoarding",bus.Shown.World(new Vector3(-4.2f,1.9f,-4.4f)),bus.Shown.World(new Vector3(-.6f,1.4f,0)));
            }
            if(leapt && guest.leap<=0 && !shoot){shoot=true;Watch(guest);Shot("BusRide");
                Outside("BusDriving",bus.Shown.World(new Vector3(-2.3f,4.4f,-5.7f)),bus.Shown.World(new Vector3(0,1.2f,0)));}
            if(watch.Health<health && guest!=null && guest.aboard) struck=true;
            watch.TestHeal();
        }
        bool arrived=bus.State==Shuttle.Stage.Rest && bus.Target==0 && bus.Shown.Holds(transform.position) && bus.Wait>Shuttle.RestTime-1;
        bool impact=inLane!=null && inLane.hp<=0 && !inLane.aboard;
        Debug.Log($"Bus ride impact={impact} seconds={seconds:F1} arrived={arrived} steady={steady} drift={drift:F3} leapt={leapt} struck={struck}");
        // Get out, and the walker follows.
        for(int i=0;i<150;i++) Frame(bus.Shown.Turn(Vector3.right));
        bool left=!bus.Shown.Holds(transform.position) && transform.position.y<.25f;
        for(int i=0;i<240 && guest!=null && guest.aboard;i++){watch.TestHeal();Frame();}
        bool followed=guest!=null && !guest.aboard;
        Place(stop[0],-90);
        Shot("BusResting");
        bool resting=LocalAction()==NightWatch.BusAction && !watch.ActivateDefence(NightWatch.BusAction);
        Debug.Log($"Bus left={left} followed={followed} resting={resting}");

        // Someone on the road: it stops in front of them and drives on once they step aside.
        watch.TestCalm();
        bus.Reset();
        Place(stop[0],-90);
        Frame();
        bool called=watch.ActivateDefence(NightWatch.BusAction) && bus.State==Shuttle.Stage.Coming;
        var middle=new Shuttle.Pose(-22).Position+Vector3.up*.15f;
        Place(middle,0);
        for(int i=0;i<60*16;i++) Frame();
        float gap=bus.Now.Local(transform.position).z*-1-Shuttle.HalfLength;
        bool braked=bus.Still && bus.Held && gap>.3f && gap<1.8f && (transform.position-middle).magnitude<.3f;
        Outside("BusWaiting",new Shuttle.Pose(-28).World(new Vector3(.5f,1.7f,0)),bus.Shown.World(new Vector3(0,1.3f,0)));
        // A walker in its way has no such luck.
        Place(new Vector3(6.5f,.15f,-27),0);
        var unlucky=watch.TestWalker(new Shuttle.Pose(-34).Position+Vector3.up*.08f);
        int points=watch.Points;
        for(int i=0;i<60*30 && bus.State==Shuttle.Stage.Coming;i++)
        {
            unlucky.stagger=1;
            watch.TestHeal();
            Frame();
        }
        bool drove=bus.State==Shuttle.Stage.Boarding && bus.Target==0;
        bool crushed=unlucky.hp<=0 && watch.Points==points;
        Debug.Log($"Bus called={called} braked={braked} gap={gap:F2} drove={drove} crushed={crushed}");

        // Pushed out of the side, never into it, and nobody stands on the roof.
        Place(bus.Now.World(new Vector3(0,3.4f,0)));
        for(int i=0;i<120;i++) Move(Vector3.zero,0,TickTime);
        bool roof=transform.position.y<1 || transform.position.y>6;
        Debug.Log($"Bus roof height={transform.position.y:F2}");
        watch.RefreshRoutes();
        bool restored=HousePaths.Vehicle.activeSelf;
        watch.TestCalm();
        Place(bus.Now.World(new Vector3(0,Shuttle.Floor+.01f,0)));
        for(int i=0;i<1800 && bus.State!=Shuttle.Stage.Rest;i++) Frame();
        bool passenger=bus.Shown.Holds(transform.position);
        Outside("Faults",WatchView.SchoolRoute.Along(39,-1)+Vector3.up*1.7f,WatchView.SchoolRoute.Along(49,2)+Vector3.up*1.2f);
        Outside("Evacuation",WatchView.SchoolRoute.Along(83,-2)+Vector3.up*2,WatchView.SchoolRoute.Along(90,9)+Vector3.up*1.35f);
        Outside("SurvivalWielertroon",WatchView.SchoolRoute.Along(29,3)+Vector3.up*1.7f,WatchView.SchoolRoute.Monument+Vector3.up*3.4f);
        Outside("SchoolBus",bus.Now.World(new Vector3(-7,2.1f,8)),bus.Now.World(new Vector3(2,1.3f,0)));
        for(int i=0;i<120 && bus.Now.Local(transform.position).x<2;i++) Frame(bus.Now.Turn(Vector3.right));
        bool disembarked=!bus.Shown.Holds(transform.position) && LocalAction()==NightWatch.BusAction;
        bool district=watch.VerifySchoolRide() && passenger && disembarked;
        Debug.Log($"School passenger={passenger} disembarked={disembarked} at={transform.position}");
        bool nextWave=watch.VerifyBusWave() && district;
        menuPreview=graphics;
        bool ok=nextWave && closed && lane && fare && boarded && arrived && steady && drift<.03f && impact && leapt && struck && left && followed &&
            resting && called && braked && drove && crushed && roof && restored && NightWatch.VerifyBusSync();
        Debug.Log($"Bus passed={ok}");
        Switch(Mode.Survive);
        return ok;
    }
}

public sealed partial class NightWatch
{
    internal void TestOpenRoads()
    {
        StreetOpen=ChurchOpen=MillOpen=true;
        paths.SetMill(true);
        paths.SetNorth(true,ShortcutOpen);
    }
    // A break that lasts, without walkers.
    internal void TestCalm()
    {
        active.Clear();
        fallen.Clear();
        pending=0;
        State=Phase.Break;
        Timer=9999;
        Health=MaxHealth;
    }
    internal bool VerifySchoolRide()
    {
        TestCalm();
        TestOpenRoads();
        var school=new Vector3(-222,.08f,-203)+WatchView.SchoolRoute.Offset;
        var exit=bus.Now.World(new Vector3(1.95f,.08f,0));
        paths.Track(school);
        bool ride=bus.Target==2 && bus.State==Shuttle.Stage.Rest;
        bool routes=paths.Connected(exit) && paths.Connected(WatchView.SchoolRoute.Along(132)+Vector3.up*.08f);
        // Follow the school path around the new gardens and out onto Vloetweg.
        foreach(var corner in new Vector3[]{new(-204,.08f,-211),new(-204,.08f,-232.3f),
            new(-222,.08f,-232.3f),new(-222,.08f,-249.6f)})
            routes &= paths.Connected(corner+WatchView.SchoolRoute.Offset);
        routes &= paths.Connected(WatchView.SchoolRoute.Along(118,-6)+Vector3.up*.08f);
        bool link=paths.Connected(new(-12,.08f,-72)) && paths.Connected(new(-34,.08f,-78));
        Debug.Log($"Grotestraat pursuit={link}");
        routes &= link;
        bool interiors=true;
        foreach(var (along,start,end) in new[]{(69,9,25),(101,15,28)})
            for(int i=start;i<=end;i++)
            {
                var point=WatchView.SchoolRoute.Along(along,i)+Vector3.up*.08f;
                interiors &= HousePaths.WalkerClear(point) && paths.Connected(point);
            }
        Debug.Log($"Cafe and garage pursuit routes={interiors}");
        // Exercise both arrival pools in the live collision and navigation layout,
        // including the practice while the bus is parked.
        int pairs=0;
        foreach(float d in new[]{31f,55f,69f,101f,125f})
        {
            var player=WatchView.SchoolRoute.Along(d)+Vector3.up*.08f;
            var aim=(WatchView.SchoolRoute.Along(d+1)-player).normalized;
            int road=DistrictEntry(SchoolEntries,player,aim,0);
            int side=DistrictEntry(SchoolFlanks,player,aim,1);
            if(road<0 || side<0) continue;
            float a=Vector3.Distance(player,SchoolEntries[road]);
            float b=Vector3.Distance(player,SchoolFlanks[side]);
            if(a>=9 && a<=35 && b>=9 && b<=35) pairs++;
            Debug.Log($"Vloetweg {d} road={a:F1}m flank={b:F1}m");
        }
        Debug.Log($"Vloetweg mixed arrivals={pairs}/5");
        routes &= pairs==5;
        foreach(var (distance,side) in WatchView.SchoolRoute.FaultSites)
        {
            var lane=WatchView.SchoolRoute.Along(distance)+Vector3.up*.08f;
            var edge=WatchView.SchoolRoute.Along(distance,side*3)+Vector3.up*.08f;
            routes &= paths.Connected(lane) && HousePaths.WalkerClear(lane) && !HousePaths.WalkerClear(edge);
        }
        routes &= interiors;
        bool post=Shuttle.StopAt(exit)==2;
        var enemy=TestWalker(new(1,.08f,-25));
        TransferStragglers(school,1);
        bool pursuit=HousePaths.AtSchool(enemy.position) && paths.Connected(enemy.position);
        paths.Track(school,new(1,.08f,-24));
        routes &= paths.Connected(exit) && paths.Connected(new(1,.08f,-24));
        bus.Step(Shuttle.RestTime,float.MaxValue);
        int before=Points;
        bool back=CallBus() && Points==before;
        for(int i=0;i<3000 && bus.State!=Shuttle.Stage.Rest;i++) bus.Step(1f/60,float.MaxValue);
        back &= bus.State==Shuttle.Stage.Rest && bus.Target==1;
        Debug.Log($"School service ride={ride} door={exit} routes={routes} post={post} pursuit={pursuit} return={back}");
        return ride && routes && post && pursuit && back;
    }
    internal bool VerifyBusWave()
    {
        TestCalm();
        TestOpenRoads();
        bus.Reset();
        bus.Receive(0,Shuttle.Stage.Boarding,2,Shuttle.BoardTime,0,Shuttle.AtStop(2).Route);
        State=Phase.Wave;
        const float dt=1f/60;
        int round=Round,kills=roadKills;
        // A guest beside the ramp gets a single extension, even if they stay there.
        var seat=bus.Now.World(new Vector3(0,Shuttle.Floor,0));
        squad=new()
        {
            new(){survivor=this,position=seat},
            new(){survivor=Partner(),position=bus.Now.World(new Vector3(1.7f,.08f,0))}
        };
        int frames=0;
        while(bus.State==Shuttle.Stage.Boarding && frames<60*16)
        {
            StepBus(dt,ref seat);
            frames++;
        }
        squad=null;
        float seconds=frames*dt;
        bool grace=bus.State==Shuttle.Stage.Riding && Mathf.Abs(seconds-Shuttle.BoardTime-2)<.1f;
        Debug.Log($"Bus boarding seconds={seconds:F2} grace={grace}");
        // Leave only three walkers in the road.
        for(int i=-1;i<=1;i++)
        {
            // Keep the three staggered targets 11 m ahead of departure, inside the ambush exclusion.
            var w=TestWalker(new Shuttle.Pose(Shuttle.AtStop(2).Route+11).World(new Vector3(i*.65f,.08f,0)));
            w.stagger=60;
        }
        for(int i=0;i<60*28 && (Round==round || active.Count==0);i++)
        {
            PlaceHull?.Invoke(bus.Now);
            Tick(dt,bus.Now.World(new Vector3(0,Shuttle.Floor,0)),Vector3.forward,false);
        }
        bool ok=grace && roadKills>=kills+3 && Round==round+1 && active.Count>0;
        Debug.Log($"Bus wave impacts={roadKills-kills} round={Round} active={active.Count} passed={ok}");
        return ok;
    }
    internal void TestHeal(){Health=MaxHealth;}
    internal Walker TestWalker(Vector3 at)
    {
        var w=new Walker{slot=serial++,position=at,heading=Vector3.forward,hp=9999,age=1};
        active.Add(w);
        return w;
    }

    // Already in the bus, and too dazed to move from its place.
    internal Walker TestRider(Vector3 place)
    {
        var w=TestWalker(bus.Now.World(place));
        w.aboard=true;
        w.seat=place;
        w.stagger=99;
        return w;
    }

    // A guest draws the bus and a walker in it from the same snapshots, so they stay together.
    internal static bool VerifyBusSync()
    {
        const float dt=1f/60;
        var host=new Shuttle();
        var guest=new Shuttle();
        host.Call(1);
        double time=0;
        float apart=0,back=0,rewound=0,last=host.Now.Z;
        var spot=new Vector3(.4f,Shuttle.Floor,-1.1f);
        var track=new Track();
        var rider=new Walker{track=track};
        for(int i=0;i<60*32;i++)
        {
            host.Step(dt,float.MaxValue);
            time+=dt;
            host.Record(time);
            if(i%3==0 && i%31!=0)
            {
                guest.Receive(time,host.State,host.Target,host.Wait,host.Speed,host.Now.Z);
                track.Add(new Sample{time=time,position=host.Now.World(spot)});
            }
            if(i<12) continue;
            double seen=time-ViewDelay;
            guest.ShowAt(seen);
            track.Show(rider,seen,dt);
            apart=Mathf.Max(apart,(guest.Shown.World(spot)-rider.position).magnitude);
            if(host.State==Shuttle.Stage.Riding) back=Mathf.Max(back,guest.Shown.Z-last);
            last=guest.Shown.Z;
            // The host finds the same moment again for a guest's shot.
            rewound=Mathf.Max(rewound,Mathf.Abs(host.At(seen).Z-guest.Shown.Z));
        }
        bool ok=apart<.02f && back<.001f && rewound<.05f && host.State==Shuttle.Stage.Rest && host.Target==0 && guest.Shown.Z==host.Now.Z;
        Debug.Log($"Bus sync apart={apart:F4} back={back:F4} rewound={rewound:F4} passed={ok}");
        return ok;
    }
}
