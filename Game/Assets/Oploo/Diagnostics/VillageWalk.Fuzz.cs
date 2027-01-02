using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// `-oplooFuzz`: fixed-seed stress test of routing, the economy and walker pathing.
// Additive only: nothing in this file runs unless the flag is on the command line.
public partial class VillageWalk
{
    const int FuzzSeed=0x0F022;
    const int FuzzRouteTrials=200, FuzzEconomyTrials=160, FuzzWalkerTrials=48;
    int fuzzFailLogs;

    void FuzzFail(string text)
    {
        if(fuzzFailLogs++<40) Debug.Log("Fuzz FAIL "+text);
    }

    IEnumerator VerifyFuzz()
    {
        yield return null;
        Switch(Mode.Survive);
        watch.Grant(6000);
        bool opened=FuzzOpen(1|2|4|8);
        watchView.Draw(watch);
        Physics.SyncTransforms();
        int failures=0, trials=0;
        if(!opened)
        {
            failures++;
            FuzzFail($"doors did not all open street={watch.StreetOpen} mill={watch.MillOpen} church={watch.ChurchOpen} shortcut={watch.ShortcutOpen}");
        }
        var regions=FuzzRegions();
        var report=new System.Text.StringBuilder("Fuzz grid");
        foreach(var region in regions)
        {
            report.Append($" {region.name}={region.grid.HomeCount}/{region.grid.OpenCount}@({region.anchorPoint.x:F1},{region.anchorPoint.y:F2},{region.anchorPoint.z:F1})");
            if(region.grid.HomeCount<8)
            {
                failures++;
                FuzzFail($"grid {region.name} has only {region.grid.HomeCount} returnable cells (open={region.grid.OpenCount}) anchor={region.anchorPoint}");
            }
        }
        Debug.Log(report.ToString());
        failures+=FuzzRouting(regions,ref trials);
        failures+=FuzzEconomy(ref trials);
        failures+=FuzzWalkers(ref trials);
        Debug.Log($"Fuzz passed={failures==0} failures={failures} trials={trials}");
        Application.Quit(failures==0?0:1);
    }

    // ---- shared helpers -------------------------------------------------------

    void FuzzPlace(Vector3 position,Quaternion rotation)
    {
        body.enabled=false;
        fallSpeed=0;
        transform.SetPositionAndRotation(position,rotation);
        body.enabled=true;
    }

    // 8-heading mobility probe: a wedged controller cannot move .5 m in any direction.
    bool FuzzFree(Vector3 origin)
    {
        float best=0;
        for(int i=0;i<8;i++)
        {
            FuzzPlace(origin,Quaternion.identity);
            var dir=Quaternion.Euler(0,i*45,0)*Vector3.forward;
            for(int f=0;f<24;f++) Walk(dir,true,TickTime);
            best=Mathf.Max(best,(transform.position-origin).magnitude);
        }
        FuzzPlace(origin,Quaternion.identity);
        return best>.5f;
    }

    // Walk straight at the points (sprinting, sliding along walls like the tests do).
    bool FuzzRoute(params Vector3[] points)
    {
        foreach(var p in points)
        {
            for(int i=0;i<480;i++)
            {
                var d=p-transform.position;
                d.y=0;
                if(d.magnitude<.11f) break;
                Walk(d,true,TickTime);
            }
            if(Vector3.Distance(transform.position,p)>=.5f) return false;
        }
        return true;
    }

    bool FuzzBuyAt(NightWatch.Site site,Vector3 spot)
    {
        var dir=(NightWatch.Sites[(int)site]-spot-Vector3.up*1.52f).normalized;
        return watch.Use(site,spot,dir,false);
    }

    // doors: 1 street (porch), 2 mill, 4 church (north road), 8 churchyard shortcut.
    bool FuzzOpen(int doors)
    {
        if((doors&1)!=0 && !watch.StreetOpen && !FuzzBuyAt(NightWatch.Site.Porch,new Vector3(10.85f,.1f,-18.77f))) return false;
        if((doors&2)!=0 && !watch.MillOpen && !FuzzBuyAt(NightWatch.Site.Mill,new Vector3(1,.12f,-35.6f))) return false;
        if((doors&4)!=0 && !watch.ChurchOpen && !FuzzBuyAt(NightWatch.Site.Church,new Vector3(1,.12f,-14.5f))) return false;
        if((doors&8)!=0 && !watch.ShortcutOpen && !FuzzBuyAt(NightWatch.Site.Shortcut,new Vector3(52.45f,.12f,48.5f))) return false;
        return true;
    }

    // The same ring sample the test helpers use to stand in front of a station.
    bool FuzzApproach(NightWatch.Site site,out Vector3 spot,out Vector3 aim)
    {
        var centre=NightWatch.Sites[(int)site];
        for(int i=0;i<16;i++)
        {
            float angle=i*Mathf.PI/8;
            var p=centre+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*1.35f;
            p.y=NightWatch.FloorAt(site);
            var dir=(centre-Vector3.up*1.52f-p).normalized;
            if(watch.Nearby(p,dir)!=site) continue;
            spot=p;
            aim=dir;
            return true;
        }
        spot=aim=Vector3.zero;
        return false;
    }

    // ---- routing --------------------------------------------------------------

    sealed class FuzzRegion
    {
        public string name;
        public Vector3 min,max,anchorPoint;
        public float floorMin,floorMax;
        public FuzzNavGrid grid;
    }

    FuzzRegion[] FuzzRegions()
    {
        var list=new List<FuzzRegion>();
        void Add(string name,Vector3 anchor,Vector3 min,Vector3 max,float step,float probeY,float probeDist,float floorMin,float floorMax)
        {
            var grid=new FuzzNavGrid(new Vector3(anchor.x,0,anchor.z),min,max,step,probeY,probeDist,floorMin,floorMax);
            list.Add(new FuzzRegion{name=name,min=min,max=max,anchorPoint=grid.AnchorPoint,floorMin=floorMin,floorMax=floorMax,grid=grid});
        }
        Add("house",new Vector3(14,0,-18.5f),new Vector3(9.3f,0,-27.6f),new Vector3(27.5f,0,-13.5f),.25f,1.7f,1.7f,-.2f,1.3f);
        Add("garden",new Vector3(35.6f,0,-18.4f),new Vector3(27.7f,0,-27.4f),new Vector3(45.4f,0,-13.4f),.25f,1.6f,1.6f,-.2f,1.3f);
        Add("street",new Vector3(2,0,-18.77f),new Vector3(0f,0,-37.1f),new Vector3(41.4f,0,-13.3f),.3f,1.6f,1.6f,-.2f,1.3f);
        Add("road",new Vector3(2.2f,0,12f),new Vector3(-2.5f,0,-12.4f),new Vector3(9.5f,0,30.5f),.3f,1.6f,1.6f,-.2f,1.3f);
        Add("nave",NightWatch.ChurchPoint(10,0,0),new Vector3(17.4f,0,28.3f),new Vector3(53.2f,0,50.1f),.25f,1.6f,1.6f,-.2f,1.4f);
        Add("gallery",NightWatch.ChurchPoint(-.5f,0,-1.79f),new Vector3(15.2f,0,29.3f),new Vector3(21.1f,0,36.1f),.2f,6.35f,1.4f,5.15f,6.2f);
        Add("graveyard",new Vector3(56,0,48.5f),new Vector3(52.2f,0,31.5f),new Vector3(76.4f,0,62.5f),.3f,1.6f,1.6f,-.2f,1.3f);
        Add("mill",NightWatch.MillPoint(0,0,-6),new Vector3(-52.4f,0,-73.1f),new Vector3(-33.2f,0,-51.7f),.25f,1.6f,1.6f,-.2f,1.3f);
        return list.ToArray();
    }

    int FuzzRouting(FuzzRegion[] regions,ref int trials)
    {
        var clock=System.Diagnostics.Stopwatch.StartNew();
        int failures=0,gridChecked=0,routeHome=0;
        var up=Vector3.up;
        for(int trial=0;trial<FuzzRouteTrials;trial++)
        {
            var region=regions[trial%regions.Length];
            int seed=FuzzSeed*31+trial*7919;
            var rng=new System.Random(seed);
            trials++;
            try
            {
                FuzzPlace(region.anchorPoint+up*.06f,Quaternion.identity);
                Walk(Vector3.zero,false,TickTime);
                float heading=rng.Next(4)*90f;
                int legs=rng.Next(4,8);
                for(int leg=0;leg<legs;leg++)
                {
                    var dir=Quaternion.Euler(0,heading,0)*Vector3.forward;
                    bool sprint=rng.Next(2)==0;
                    int frames=rng.Next(10,90);
                    for(int f=0;f<frames;f++) Walk(dir,sprint,TickTime);
                    heading+=rng.Next(-2,3)*45f;
                }
                // Let a mid-air fall finish before judging the end state.
                for(int f=0;f<80 && !body.isGrounded;f++) Walk(Vector3.zero,false,TickTime);
                var end=transform.position;
                bool groundedNow=body.isGrounded;
                bool inside=Physics.CheckCapsule(end+up*.36f,end+up*1.48f,.22f,1|1<<3,QueryTriggerInteraction.Ignore);
                // Supported: the controller reports ground contact, or geometry touches the capsule's
                // foot sphere (it can perch on a table or pew edge without a raycast straight down).
                bool supported=groundedNow || Physics.CheckSphere(end+up*.32f,.34f,1|1<<3,QueryTriggerInteraction.Ignore);
                bool free=FuzzFree(end);
                bool inRegion=end.x>=region.min.x && end.x<=region.max.x && end.z>=region.min.z && end.z<=region.max.z;
                bool onLevel=end.y>=region.floorMin-.05f && end.y<=region.floorMax+.05f;
                bool gridUsed=inRegion && onLevel;
                bool gridOk=gridUsed && region.grid.Home(end);
                bool home=FuzzRoute(region.anchorPoint);
                if(gridUsed) gridChecked++;
                if(home) routeHome++;
                bool reachable=home || gridOk;
                bool ok=!inside && supported && free && (reachable || !gridUsed);
                if(!ok)
                {
                    failures++;
                    FuzzFail($"route trial={trial} seed={seed} region={region.name} at=({end.x:F2},{end.y:F2},{end.z:F2}) inside={inside} supported={supported} grounded={groundedNow} free={free} home={home} gridUsed={gridUsed} gridOk={gridOk}");
                }
            }
            catch(System.Exception e)
            {
                failures++;
                FuzzFail($"route trial={trial} seed={seed} region={region.name} exception={e.GetType().Name}: {e.Message}");
            }
        }
        Debug.Log($"Fuzz route trials={FuzzRouteTrials} failures={failures} gridChecked={gridChecked} home={routeHome} ms={clock.ElapsedMilliseconds}");
        return failures;
    }

    // ---- economy --------------------------------------------------------------

    int FuzzEconomy(ref int trials)
    {
        var clock=System.Diagnostics.Stopwatch.StartNew();
        int failures=0,purchases=0,drops=0,landings=0;
        var far=new Vector3(200,.08f,200);
        var track=new Vector3(14,.08f,-18.5f);
        var sites=(NightWatch.Site[])System.Enum.GetValues(typeof(NightWatch.Site));
        var masks=new[]{0,1,3,5,7,15};
        for(int trial=0;trial<FuzzEconomyTrials;trial++)
        {
            int seed=FuzzSeed*17+trial*104729;
            var rng=new System.Random(seed);
            trials++;
            try
            {
                watch.Reset();
                watch.Grant(6000+new[]{0,200,800,2000,6000,20000}[rng.Next(6)]);
                bool opened=FuzzOpen(masks[rng.Next(masks.Length)]);
                bool hadSpare=watch.Spare!=null;
                int ops=rng.Next(8,18);
                string why=null;
                int op=0;
                for(;op<ops && why==null;op++)
                {
                    int kind=rng.Next(10);
                    bool pressed=watch.InPress!=null;
                    if(kind<7)
                    {
                        var site=sites[rng.Next((int)NightWatch.Site.Pack+1)];
                        if(FuzzApproach(site,out var spot,out var aim) && watch.Use(site,spot,aim,rng.Next(6)==0))
                            purchases++;
                    }
                    else if(kind<9)
                    {
                        if(watch.Spare!=null) watch.Swap();
                    }
                    else watch.Tick(1.3f,far,Vector3.forward,false);
                    // The Pack-a-Punch keeps a gun that nobody collects.
                    if(pressed && watch.InPress==null) hadSpare=watch.Spare!=null;
                    if(watch.Points<0) why=$"points={watch.Points}";
                    else if(watch.Current==null) why="current weapon null";
                    else if(watch.Spare!=null && watch.Spare==watch.Current) why="current weapon is also the spare";
                    else if(hadSpare && watch.Spare==null) why="spare weapon slot lost";
                    else if(watch.Ammo<0 || watch.Ammo>watch.Capacity) why=$"ammo={watch.Ammo} capacity={watch.Capacity}";
                    else if(watch.Reserve<0) why=$"reserve={watch.Reserve}";
                    hadSpare|=watch.Spare!=null;
                }
                if(why!=null)
                {
                    failures++;
                    FuzzFail($"economy trial={trial} seed={seed} op={op} invariant: {why} points={watch.Points} current={watch.Current?.Name} spare={watch.Spare?.Name} packed={watch.Packed}");
                }
                // Drops: the placement rule must answer with walkable ground or refuse.
                watchView.Draw(watch);
                Physics.SyncTransforms();
                watch.Tick(TickTime,track,Vector3.forward,false);
                int landed=0;
                for(int attempt=0;attempt<12 && landed<4;attempt++)
                {
                    var from=FuzzDropPoint(rng,sites);
                    landings++;
                    bool would=watch.FuzzLanding(from,out var point);
                    bool added=watch.FuzzDrop(from,true);
                    drops++;
                    if(added) landed++;
                    if(would)
                    {
                        if(!watch.FuzzReachable(point))
                        {
                            failures++;
                            FuzzFail($"economy trial={trial} seed={seed} landing from=({from.x:F2},{from.y:F2},{from.z:F2}) at=({point.x:F2},{point.y:F2},{point.z:F2}) not reachable");
                        }
                        if(added)
                        {
                            var pickup=watch.Pickups[watch.Pickups.Count-1];
                            if(!watch.FuzzReachable(pickup.point) || (pickup.point-point).sqrMagnitude>.0001f)
                            {
                                failures++;
                                FuzzFail($"economy trial={trial} seed={seed} pickup at=({pickup.point.x:F2},{pickup.point.y:F2},{pickup.point.z:F2}) landing=({point.x:F2},{point.y:F2},{point.z:F2}) reachable={watch.FuzzReachable(pickup.point)}");
                            }
                        }
                    }
                    else if(added)
                    {
                        failures++;
                        FuzzFail($"economy trial={trial} seed={seed} dropped at=({from.x:F2},{from.y:F2},{from.z:F2}) without a landing point");
                    }
                }
                if(!opened)
                {
                    failures++;
                    FuzzFail($"economy trial={trial} seed={seed} doors did not all open");
                }
            }
            catch(System.Exception e)
            {
                failures++;
                FuzzFail($"economy trial={trial} seed={seed} exception={e.GetType().Name}: {e.Message}");
            }
        }
        Debug.Log($"Fuzz economy trials={FuzzEconomyTrials} failures={failures} purchases={purchases} drops={drops} landings={landings} ms={clock.ElapsedMilliseconds}");
        return failures;
    }

    Vector3 FuzzDropPoint(System.Random rng,NightWatch.Site[] sites)
    {
        float T(float a,float b)=>(float)(a+(b-a)*rng.NextDouble());
        switch(rng.Next(6))
        {
            case 0: return new Vector3(T(-60,80),.08f,T(-80,70));
            case 1:
            {
                var site=sites[rng.Next(sites.Length-1)];
                return NightWatch.Sites[(int)site]+new Vector3(T(-.15f,.15f),0,T(-.15f,.15f));
            }
            case 2: return new Vector3(T(8,46),.08f,T(-38,-13));
            case 3: return new Vector3(T(-3,77),.08f,T(-13,63));
            case 4: return new Vector3(T(-55,-32),.08f,T(-74,-50));
            default: return new Vector3(T(10,46),T(.4f,6),T(-38,-13));
        }
    }

    // ---- walkers --------------------------------------------------------------

    // Which station footprint (reserved in HousePaths) a point falls in, if any.
    static string FuzzStation(Vector3 p)
    {
        for(int j=(int)NightWatch.Site.GardenBox;j<(int)NightWatch.Site.None;j++)
        {
            if(NightWatch.FloorAt((NightWatch.Site)j)>.3f) continue;
            var delta=p-NightWatch.Sites[j];
            if(j==(int)NightWatch.Site.GarageBox) delta=Quaternion.Euler(0,-NightWatch.BoxYaw(NightWatch.Site.GarageBox),0)*delta;
            bool side=j==(int)NightWatch.Site.GraveBox;
            if(Mathf.Abs(delta.x)<(side?.65f:1.08f) && Mathf.Abs(delta.z)<(side?1.08f:.68f))
                return ((NightWatch.Site)j).ToString();
        }
        return "-";
    }

    int FuzzWalkers(ref int trials)
    {
        var clock=System.Diagnostics.Stopwatch.StartNew();
        int failures=0,crossings=0,unreachable=0,capOver=0,peak=0,footprintWalkers=0;
        var spots=new (Vector3 point,int doors)[]{
            (new Vector3(14,.08f,-18.5f),0),
            (new Vector3(35.6f,.08f,-18.4f),0),
            (new Vector3(30,.08f,-29.83f),1),
            (new Vector3(2,.08f,-18.77f),1),
            (new Vector3(2,.08f,-35),1),
            (new Vector3(39.4f,.08f,-35),1),
            (new Vector3(2.2f,.08f,12),5),
            (new Vector3(5,.08f,28),5),
            (NightWatch.ChurchPoint(10,.08f,0),5),
            (NightWatch.ChurchPoint(24,.08f,0),5),
            (new Vector3(72.4f,.08f,51),5),
            (NightWatch.MillPoint(0,.08f,-8),3),
            (NightWatch.MillPoint(1.45f,.08f,0),3)
        };
        for(int trial=0;trial<FuzzWalkerTrials;trial++)
        {
            int seed=FuzzSeed*53+trial*2654435;
            var rng=new System.Random(seed);
            trials++;
            try
            {
                int round=1+rng.Next(30);
                int pick=rng.Next(spots.Length);
                var spot=spots[pick];
                watch.Reset(round);
                watch.Grant(6000);
                bool opened=FuzzOpen(spot.doors);
                watchView.Draw(watch);
                Physics.SyncTransforms();
                var previous=new Dictionary<int,Vector3>();
                var crossingSlots=new Dictionary<int,int>();
                int localCross=0,localUnreachable=0,localFootprint=0,maxAlive=0,ticks=0;
                for(;ticks<900 && !watch.Finished;ticks++)
                {
                    // One swipe costs 50 and Hurt blocks the next for 1.1 s, so topping up
                    // at 200 keeps the fuzz player alive while the horde soaks the route.
                    if(watch.Health<=200) watch.SimulateLoadout(NightWatch.Catalogue[3],true,true,true);
                    watch.Tick(TickTime,spot.point,Vector3.forward,false);
                    int alive=watch.Enemies.Count;
                    if(alive>maxAlive) maxAlive=alive;
                    if(alive>NightWatch.MostWalkers)
                    {
                        capOver++;
                        if(capOver<=3) FuzzFail($"walker trial={trial} seed={seed} round={round} alive={alive} over cap={NightWatch.MostWalkers}");
                    }
                    foreach(var e in watch.Enemies)
                    {
                        if(previous.TryGetValue(e.slot,out var prev) && prev!=Vector3.zero &&
                           Physics.Linecast(prev+Vector3.up,e.position+Vector3.up,out var cross,1))
                        {
                            localCross++;
                            crossingSlots[e.slot]=crossingSlots.TryGetValue(e.slot,out var n)?n+1:1;
                            if(localCross<=4) FuzzFail($"walker trial={trial} seed={seed} round={round} spot={pick} slot={e.slot} tick={ticks} crossed wall from=({prev.x:F2},{prev.y:F2},{prev.z:F2}) to=({e.position.x:F2},{e.position.y:F2},{e.position.z:F2}) hit={cross.collider.name}@({cross.point.x:F2},{cross.point.y:F2},{cross.point.z:F2})");
                        }
                        previous[e.slot]=e.position;
                    }
                    if(ticks%150==149)
                        foreach(var e in watch.Enemies)
                            if(e.position.y<=.3f && e.vault<=0 && !watch.FuzzPathConnected(e.position))
                            {
                                // HousePaths deliberately reserves station footprints; a walker
                                // standing on one is beside the player, not off the flow field.
                                string station=FuzzStation(e.position);
                                if(station!="-"){ localFootprint++; continue; }
                                localUnreachable++;
                                if(localUnreachable<=4) FuzzFail($"walker trial={trial} seed={seed} round={round} spot={pick} slot={e.slot} unreachable at=({e.position.x:F2},{e.position.y:F2},{e.position.z:F2}) towards=({(spot.point-e.position).x:F2},{(spot.point-e.position).z:F2}) ticks={ticks}");
                            }
                }
                foreach(var e in watch.Enemies)
                    if(e.position.y<=.3f && e.vault<=0 && !watch.FuzzPathConnected(e.position))
                    {
                        if(FuzzStation(e.position)!="-") continue;
                        localUnreachable++;
                        if(localUnreachable<=4) FuzzFail($"walker trial={trial} seed={seed} round={round} spot={pick} slot={e.slot} unreachable at end=({e.position.x:F2},{e.position.y:F2},{e.position.z:F2}) ticks={ticks}");
                    }
                foreach(var e in watch.Enemies)
                    if(crossingSlots.ContainsKey(e.slot))
                        Debug.Log($"Fuzz note walker trial={trial} seed={seed} slot={e.slot} crossings={crossingSlots[e.slot]} end=({e.position.x:F2},{e.position.y:F2},{e.position.z:F2}) yawHeading=({e.heading.x:F2},{e.heading.z:F2})");
                crossings+=localCross;
                unreachable+=localUnreachable;
                footprintWalkers+=localFootprint;
                peak=Mathf.Max(peak,maxAlive);
                if(localCross>0 || localUnreachable>0) failures++;
                if(!opened)
                {
                    failures++;
                    FuzzFail($"walker trial={trial} seed={seed} doors did not all open");
                }
            }
            catch(System.Exception e)
            {
                failures++;
                FuzzFail($"walker trial={trial} seed={seed} exception={e.GetType().Name}: {e.Message}");
            }
        }
        Debug.Log($"Fuzz walkers trials={FuzzWalkerTrials} failures={failures} crossings={crossings} unreachable={unreachable} footprint={footprintWalkers} capOver={capOver} peak={peak} ms={clock.ElapsedMilliseconds}");
        return failures;
    }
}

// Floor grid for the fuzz: walkable cells, and the cells from which the region anchor can
// be climbed back to (up-steps of at most .31 m, drops allowed) - the reverse of the
// church audit's pocket test.
sealed class FuzzNavGrid
{
    readonly Vector3 origin;
    readonly float step;
    readonly int nx,nz;
    readonly float[] floor;
    readonly bool[] open,home;
    public readonly int OpenCount,HomeCount;
    public readonly Vector3 AnchorPoint;

    public FuzzNavGrid(Vector3 anchor,Vector3 min,Vector3 max,float step,float probeY,float probeDist,float floorMin,float floorMax)
    {
        origin=min;
        this.step=step;
        nx=Mathf.Max(1,Mathf.FloorToInt((max.x-min.x)/step)+1);
        nz=Mathf.Max(1,Mathf.FloorToInt((max.z-min.z)/step)+1);
        floor=new float[nx*nz];
        open=new bool[nx*nz];
        home=new bool[nx*nz];
        for(int j=0;j<nz;j++)
        for(int i=0;i<nx;i++)
        {
            int k=i+nx*j;
            var p=origin+new Vector3(i*step,0,j*step);
            floor[k]=-999f;
            if(!Physics.Raycast(p+Vector3.up*probeY,Vector3.down,out var hit,probeDist,1,QueryTriggerInteraction.Ignore)) continue;
            float y=hit.point.y;
            if(y<floorMin || y>floorMax) continue;
            floor[k]=y;
            open[k]=!Physics.CheckCapsule(p+Vector3.up*(y+.36f),p+Vector3.up*(y+1.8f),.31f,1|1<<3,QueryTriggerInteraction.Ignore);
        }
        int openCount=0;
        for(int k=0;k<open.Length;k++) if(open[k]) openCount++;
        OpenCount=openCount;
        int ai=Mathf.Clamp(Mathf.RoundToInt((anchor.x-origin.x)/step),0,nx-1);
        int aj=Mathf.Clamp(Mathf.RoundToInt((anchor.z-origin.z)/step),0,nz-1);
        int start=-1;
        float best=float.MaxValue;
        for(int j=Mathf.Max(0,aj-3);j<=Mathf.Min(nz-1,aj+3);j++)
        for(int i=Mathf.Max(0,ai-3);i<=Mathf.Min(nx-1,ai+3);i++)
        {
            int k=i+nx*j;
            if(!open[k]) continue;
            var c=origin+new Vector3(i*step,0,j*step);
            float d=(c-anchor).sqrMagnitude;
            if(d<best){best=d;start=k;}
        }
        if(start<0)
        {
            AnchorPoint=new Vector3(anchor.x,0,anchor.z);
            return;
        }
        AnchorPoint=new Vector3(origin.x+(start%nx)*step,floor[start],origin.z+(start/nx)*step);
        var queue=new Queue<int>();
        home[start]=true;
        queue.Enqueue(start);
        while(queue.Count>0)
        {
            int k=queue.Dequeue();
            int i=k%nx,j=k/nx;
            for(int d=0;d<4;d++)
            {
                int a=i+(d==0?1:d==1?-1:0), b=j+(d==2?1:d==3?-1:0);
                if(a<0 || b<0 || a>=nx || b>=nz) continue;
                int n=a+nx*b;
                if(home[n] || !open[n]) continue;
                // From n, stepping up to k must be a climb of at most .31 m.
                if(floor[k]-floor[n]>.31f) continue;
                home[n]=true;
                queue.Enqueue(n);
            }
        }
        int homeCount=0;
        for(int k=0;k<home.Length;k++) if(home[k]) homeCount++;
        HomeCount=homeCount;
    }

    public bool Home(Vector3 p,float radius=.55f)
    {
        int ci=Mathf.RoundToInt((p.x-origin.x)/step), cj=Mathf.RoundToInt((p.z-origin.z)/step);
        int reach=Mathf.CeilToInt(radius/step);
        for(int j=cj-reach;j<=cj+reach;j++)
        for(int i=ci-reach;i<=ci+reach;i++)
        {
            if(i<0 || j<0 || i>=nx || j>=nz) continue;
            int k=i+nx*j;
            if(!home[k]) continue;
            float dx=origin.x+i*step-p.x, dz=origin.z+j*step-p.z;
            if(dx*dx+dz*dz<=radius*radius) return true;
        }
        return false;
    }
}
