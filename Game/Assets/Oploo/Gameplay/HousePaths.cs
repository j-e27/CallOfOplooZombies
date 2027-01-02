using UnityEngine;

// A breadth-first field shared by every walker. Only rebuild when the target changes cells.
public sealed partial class HousePaths
{
    // A continuous grid lets a pursuit cross Grotestraat in either direction.
    const int Width=870,Height=926,Count=Width*Height;
    static readonly Vector3 Origin=new(-265,.08f,-301);
    internal static bool AtSchool(Vector3 p)=>p.x< -45 && p.z< -76;
    static System.Collections.Generic.List<int> schoolOpen;
    internal static void ResetSchool()=>schoolOpen=null;
    const float Step=.4f;
    readonly bool[] open;
    readonly int[] next=new int[Count], queue=new int[Count], distance=new int[Count];
    readonly int[] offsets={1,-1,Width,-Width};
    int target=-1;
    bool mill,north,shortcut,south;
    readonly byte[] region;
    public void SetNorth(bool enabled,bool gate)
    {
        north=enabled;
        shortcut=gate;
        Change();
    }
    public void SetMill(bool enabled)
    {
        if(enabled==mill) return;
        mill=enabled;
        Change();
    }
    public void SetSouth(bool enabled)
    {
        if(enabled==south) return;
        south=enabled;
        Change();
    }
    // Keeps every route inside an outline, for the areas where players fight each other. The fences of
    // such an area let bullets through, so they are not walls, but nobody walks through them.
    bool[] within;
    internal void Limit(Vector2[] outline,(Vector2 from,Vector2 to)[] fences=null)
    {
        if(outline==null && within==null) return;
        Change();
        within=outline==null?null:new bool[Count];
        for(int i=0;i<Count && within!=null;i++)
        {
            var p=Centre(i);
            within[i]=VillageBoundary.Inside(outline,p.x,p.z);
            if(!within[i] || fences==null) continue;
            var spot=new Vector2(p.x,p.z);
            foreach(var (from,to) in fences)
            {
                var along=to-from;
                float t=Mathf.Clamp01(Vector2.Dot(spot-from,along)/along.sqrMagnitude);
                // Half a fence and a player, and wider than a step of the grid.
                within[i]&=(from+along*t-spot).sqrMagnitude>.6f*.6f;
            }
        }
    }
    // Places far apart on the ground that the last flood reached, each with room on all sides.
    internal System.Collections.Generic.List<Vector3> Spread(Vector3 first,float gap,int most)
    {
        var places=new System.Collections.Generic.List<Vector3>();
        var free=new System.Collections.Generic.List<Vector3>();
        for(int i=Width+1;i<Count-Width-1 && target>=0;i++) if(Roomy(i)) free.Add(Centre(i));
        var away=new float[free.Count];
        for(int i=0;i<away.Length;i++) away[i]=float.MaxValue;
        var last=first;
        while(places.Count<most)
        {
            int pick=-1;
            for(int i=0;i<away.Length;i++)
            {
                float d=(free[i]-last).sqrMagnitude;
                if(places.Count==0) d=-d;
                else d=away[i]=Mathf.Min(away[i],d);
                if(pick<0 || d>(places.Count==0?-(free[pick]-last).sqrMagnitude:away[pick])) pick=i;
            }
            if(pick<0 || places.Count>0 && away[pick]<gap*gap) break;
            places.Add(last=free[pick]);
        }
        return places;
    }
    // The nearest places around the target of the last flood, for a team that starts there.
    internal System.Collections.Generic.List<Vector3> Gather(float gap,int most)
    {
        var places=new System.Collections.Generic.List<Vector3>();
        // The flood left its cells in the queue in the order of their distance.
        for(int i=0,n=Reached;i<n && places.Count<most;i++)
        {
            if(!Roomy(queue[i])) continue;
            var p=Centre(queue[i]);
            if(places.TrueForAll(q=>(q-p).sqrMagnitude>=gap*gap)) places.Add(p);
        }
        return places;
    }
    bool Roomy(int cell)
    {
        for(int z=-1;z<=1;z++)
        for(int x=-1;x<=1;x++) if(next[cell+z*Width+x]<0) return false;
        return true;
    }
    // How many spots of the grid the last flood reached, and the square metres of one.
    int visited;
    internal int Reached=>target<0?0:visited;
    internal const float CellArea=Step*Step;
    static bool Beyond(Vector3 p)=>p.z< -37.4f;
    const float Weir=VillageBoundary.Weir,WeirX=VillageBoundary.WeirX;
    // The meadow at the Watermolen. Bank dips a little below the line of the gate west of it.
    internal static bool South(Vector3 p)=>p.x> -18 && !VillageBoundary.OnRoad(p) && p.z<Weir && (p.x>-14.3f || p.z< -75.6f);
    // The bus stands on ground that is open again once it drives off.
    readonly System.Collections.Generic.List<int> parked=new();
    readonly bool[] covered;
    internal static GameObject Vehicle;
    internal void Park(Shuttle.Pose? pose)
    {
        if(pose==null && parked.Count==0) return;
        foreach(int i in parked) covered[i]=false;
        parked.Clear();
        Change();
        if(pose==null) return;
        var centre=pose.Value.Position-Origin;
        const int reach=9;
        int cx=Mathf.RoundToInt(centre.x/Step),cz=Mathf.RoundToInt(centre.z/Step);
        for(int z=cz-reach;z<=cz+reach;z++)
        for(int x=cx-reach;x<=cx+reach;x++)
        {
            int i=z*Width+x;
            if(!Shuttle.Overlaps(pose.Value.Local(Centre(i)),.31f)) continue;
            covered[i]=true;
            parked.Add(i);
        }
    }
    bool Available(int i)=>open[i] && !covered[i] && (barred==null || !barred[i]) && (within==null || within[i]) && (region[i] switch {1=>mill,2=>north,3=>shortcut,4=>south,_=>true});
    public static bool InBounds(Vector3 p)
    {
        if(VillageBoundary.OnRoad(p)) return true;
        if(AtSchool(p))
        {
            var local=p-WatchView.SchoolRoute.Offset;
            return local.x>(local.z> -276.7f && local.z< -265.3f?-260.1f:-258) && local.x< -122 && local.z> -291 && local.z< -183;
        }
        if(Mathf.Abs(p.z+12.6f)<.5f && p.x<=7.5f || Mathf.Abs(p.z+37.4f)<.5f && p.x<=4.5f)
            return p.x>-.5f && p.x<2.5f;
        if(Mathf.Abs(p.z-Weir)<.6f && Mathf.Abs(p.x-WeirX)<2.6f) return Mathf.Abs(p.x-WeirX)<1.5f;
        if(South(p)) return p.x>-18 && p.x<32 && VillageBoundary.Inside(VillageBoundary.Meadow,p.x,p.z,.52f);
        return VillageBoundary.Inside(Beyond(p)?VillageBoundary.Bank:VillageBoundary.Street,p.x,p.z,.52f);
    }

    public HousePaths()
    {
        open=new bool[Count];
        region=new byte[Count];
        covered=new bool[Count];
        upOpen=new bool[UpCount];
        toStair=new();
        toCorner=new();
        Refresh();
    }

    // ---- routes for the players that the computer plays

    // They walk on the same ground, but the gates, fences and machines that only stop players stop
    // them too. The horde climbs over those.
    // Deep water blocks walkers and players, but weapon rays only hit the world layer.
    internal const int DeepWaterLayer=8;
    const int WalkerWalls=1|1<<DeepWaterLayer;
    const int PlayerWalls=WalkerWalls|1<<3|1<<4;
    int solid=WalkerWalls,edition,copied=-1;
    bool[] barred;
    HousePaths(HousePaths lead)
    {
        open=lead.open;
        region=lead.region;
        covered=lead.covered;
        barred=lead.barred??new bool[Count];
        solid=PlayerWalls;
        upOpen=lead.upOpen;
        toStair=lead.toStair;
        toCorner=lead.toCorner;
        Follow(lead);
    }
    // Shares the ground with this one, and keeps a route of its own.
    internal HousePaths Scout()=>new(this);
    // Takes over which gates are open. Cheap when nothing changed.
    internal bool Follow(HousePaths lead)
    {
        if(copied==lead.edition) return false;
        copied=lead.edition;
        (mill,north,shortcut,south,ruin,within)=(lead.mill,lead.north,lead.shortcut,lead.south,lead.ruin,lead.within);
        Change();
        return true;
    }
    // Marks the ground under everything that only stops players. Needed again after a gate opens.
    internal void Bar()
    {
        System.Array.Clear(barred,0,Count);
        var middle=Origin+new Vector3(Width*Step*.5f,1,Height*Step*.5f);
        foreach(var wall in Physics.OverlapBox(middle,new Vector3(Width*Step*.5f,1.2f,Height*Step*.5f),Quaternion.identity,PlayerWalls&~1,QueryTriggerInteraction.Ignore))
        {
            // The bus drives off again.
            if(Vehicle && wall.transform.IsChildOf(Vehicle.transform)) continue;
            Vector3 low=wall.bounds.min-Origin,high=wall.bounds.max-Origin;
            int left=Mathf.Max(1,Mathf.FloorToInt((low.x-.35f)/Step)),right=Mathf.Min(Width-2,Mathf.CeilToInt((high.x+.35f)/Step));
            for(int z=Mathf.Max(1,Mathf.FloorToInt((low.z-.35f)/Step));z<=Mathf.Min(Height-2,Mathf.CeilToInt((high.z+.35f)/Step));z++)
            for(int x=left;x<=right;x++)
            {
                int i=z*Width+x;
                if(open[i] && !barred[i]) barred[i]=!Fits(Centre(i),.31f,PlayerWalls&~1);
            }
        }
        Change();
    }
    // Whether the last route could have started here. Some corners are cut off from the rest.
    internal bool Joined(Vector3 p)
    {
        int x=Mathf.FloorToInt((p.x-Origin.x)/Step),z=Mathf.FloorToInt((p.z-Origin.z)/Step);
        if(x<0 || z<0 || x>Width-2 || z>Height-2) return false;
        int i=z*Width+x;
        return next[i]>=0 || next[i+1]>=0 || next[i+Width]>=0 || next[i+Width+1]>=0;
    }
    // The place that somebody at `from` can walk to and that is the closest to `to`. Replaces the last route.
    internal bool Toward(Vector3 from,Vector3 to,out Vector3 at)
    {
        at=from;
        Track(from);
        if(target<0) return false;
        float best=float.MaxValue;
        // The flood left its cells in the queue.
        for(int i=0,n=Reached;i<n;i++)
        {
            if(next[queue[i]]<0) continue;
            var p=Centre(queue[i]);
            float d=(p-to).sqrMagnitude;
            if(d<best){best=d;at=p;}
        }
        return best<float.MaxValue;
    }
    void Change(){target=-1;edition++;}

    public void Refresh()
    {
        Change();
        // The bus is not part of the village.
        bool bus=Vehicle && Vehicle.activeSelf;
        if(bus) Vehicle.SetActive(false);
        Physics.SyncTransforms();
        // Only resurvey the original village when a gate changes.
        for(int z=Mathf.RoundToInt((-157-Origin.z)/Step)+1;z<Height-1;z++)
        for(int x=Mathf.RoundToInt((-65-Origin.x)/Step)+1;x<Width-1;x++)
        {
            int i=z*Width+x;
            var p=Centre(i);
            if(AtSchool(p) || VillageBoundary.OnRoad(p) || !InBounds(p)) continue;
            // The view is hidden when this grid is baked, so reserve the station footprints.
            bool chest=false;
            for(int j=(int)NightWatch.Site.GardenBox;j<(int)NightWatch.Site.Pack;j++)
            {
                var delta=p-NightWatch.Sites[j];
                if(NightWatch.FloorAt((NightWatch.Site)j)>.3f) continue;
                bool side=j==(int)NightWatch.Site.GraveBox;
                if(Mathf.Abs(delta.x)<(side?.65f:1.08f) && Mathf.Abs(delta.z)<(side?1.08f:.68f)) chest=true;
            }
            // Juggernog and the two side panels close the alley.
            var jug=p-NightWatch.Sites[(int)NightWatch.Site.Cabinet];
            chest|=Mathf.Abs(jug.x-.34f)<.65f && Mathf.Abs(jug.z)<1.41f;
            chest|=NightWatch.AtPress(p,.31f);
            foreach(var post in Shuttle.Posts) chest|=Mathf.Abs(p.x-post.x)<.42f && Mathf.Abs(p.z-post.z)<.42f;
            if(chest) continue;
            region[i]=(byte)(South(p)?4:Beyond(p)?1:p.z< -12.6f?0:Mathf.Abs(p.x-54)<.46f && Mathf.Abs(p.z-48.5f)<1.65f?3:2);
            open[i]=!Physics.CheckCapsule(p+Vector3.up*.39f,p+Vector3.up*1.39f,.31f,WalkerWalls);
        }
        // This district has no moving gates. Share the static ground survey across
        // players and simulations, with the shuttle occupancy handled by Park.
        if(schoolOpen==null && WatchView.SchoolRoute.Ready)
        {
            schoolOpen=new();
            int lastX=Mathf.CeilToInt((-14-Origin.x)/Step);
            int lastZ=Mathf.CeilToInt((-68-Origin.z)/Step);
            for(int z=1;z<=lastZ;z++)
            for(int x=1;x<=lastX;x++)
            {
                int i=z*Width+x;
                var point=Centre(i);
                if(!(AtSchool(point) || VillageBoundary.OnRoad(point)) || !InBounds(point) || (point-Shuttle.Posts[2]).sqrMagnitude<.25f) continue;
                var yard=point-NightWatch.Sites[(int)NightWatch.Site.SchoolBox];
                if(Mathf.Abs(yard.x)<1.08f && Mathf.Abs(yard.z)<.68f) continue;
                yard=Quaternion.Euler(0,-NightWatch.BoxYaw(NightWatch.Site.GarageBox),0)*(point-NightWatch.Sites[(int)NightWatch.Site.GarageBox]);
                if(Mathf.Abs(yard.x)<1.08f && Mathf.Abs(yard.z)<.68f) continue;
                if(WalkerClear(point,.31f)) schoolOpen.Add(i);
            }
        }
        if(schoolOpen!=null) foreach(int i in schoolOpen)
        {
            region[i]=1;
            open[i]=true;
        }
        RefreshUpstairs();
        if(bus) Vehicle.SetActive(true);
    }

    static Vector3 Centre(int cell)=>Origin+new Vector3(cell%Width*Step,0,cell/Width*Step);
    int Closest(Vector3 p)
    {
        int x=Mathf.Clamp(Mathf.RoundToInt((p.x-Origin.x)/Step),1,Width-2);
        int z=Mathf.Clamp(Mathf.RoundToInt((p.z-Origin.z)/Step),1,Height-2);
        int index=x+Width*z;
        if(Available(index)) return index;
        float best=float.MaxValue;
        int choice=-1;
        for(int j=Mathf.Max(1,z-3);j<=Mathf.Min(Height-2,z+3);j++)
        for(int i=Mathf.Max(1,x-3);i<=Mathf.Min(Width-2,x+3);i++)
        {
            int k=j*Width+i;
            float d=(Centre(k)-p).sqrMagnitude;
            if(Available(k) && d<best){best=d;choice=k;}
        }
        return choice;
    }

    // The upper gallery shares its XZ footprint with the ground. Route ground
    // traffic to the stair foot before following the actual incline in 3D.
    static readonly Vector3 Foot=NightWatch.MillPoint(-10.83f,.08f,0);
    static readonly Vector3 Top=NightWatch.MillPoint(-4.9f,5.91f,0);
    static readonly Vector3 Landing=NightWatch.MillPoint(-4.15f,5.91f,0);
    int secondGoal=-1;
    public void Track(Vector3 p,Vector3? otherDistrict=null)
    {
        if(p.y>.3f) p=FootOf(PlaceOf(p));
        int goal=Closest(p);
        // A rider, a player on a wreck, or a tight corner can be over a blocked cell.
        // Look beyond the normal three-cell search instead of chasing a stale destination.
        if(goal<0) goal=Outside(p,true);
        int second=otherDistrict.HasValue?Closest(otherDistrict.Value):-1;
        if(goal<0 || target>=0 && goal==asked && second==secondGoal) return;
        secondGoal=second;
        asked=goal;
        // The connected grid includes large empty rectangles. Only clear cells
        // visited by the previous flood, including any isolated pockets.
        if(visited==0) System.Array.Fill(next,-1);
        else for(int i=0;i<visited;i++) next[queue[i]]=-1;
        visited=0;
        // Some corners behind a fence or a stall are cut off from the rest of the grid.
        // Someone standing there still draws the horde to the nearest ground outside.
        for(int tries=0;tries<4 && Flood(goal)<PocketCells;tries++)
        {
            int outside=Outside(p);
            if(outside<0) break;
            goal=outside;
        }
        target=goal;
    }

    const int PocketCells=250,PocketReach=8;
    int asked=-1;
    // Nearest open cell that no flood has reached yet.
    int Outside(Vector3 p,bool any=false)
    {
        int x=Mathf.RoundToInt((p.x-Origin.x)/Step),z=Mathf.RoundToInt((p.z-Origin.z)/Step);
        float best=float.MaxValue;
        int choice=-1;
        for(int j=Mathf.Max(1,z-PocketReach);j<=Mathf.Min(Height-2,z+PocketReach);j++)
        for(int i=Mathf.Max(1,x-PocketReach);i<=Mathf.Min(Width-2,x+PocketReach);i++)
        {
            int k=j*Width+i;
            float d=(Centre(k)-p).sqrMagnitude;
            if(Available(k) && (any || next[k]<0) && d<best){best=d;choice=k;}
        }
        return choice;
    }
    int Flood(int goal)
    {
        next[goal]=goal;
        distance[goal]=0;
        int start=visited;
        queue[visited++]=goal;
        if(secondGoal>=0 && secondGoal!=goal && next[secondGoal]<0)
        {
            next[secondGoal]=secondGoal;
            distance[secondGoal]=0;
            queue[visited++]=secondGoal;
        }
        for(int head=start;head<visited;head++)
        foreach(int delta in offsets)
        {
            int cell=queue[head]+delta;
            if(!Available(cell) || next[cell]>=0) continue;
            next[cell]=queue[head];
            distance[cell]=distance[queue[head]]+1;
            queue[visited++]=cell;
        }
        return visited-start;
    }

    // Horde members leave a stair at one exact point. Two of them on either side of it used
    // to block each other, and everyone above, so the last tread already counts as ground.
    internal static bool StepOff(Vector3 from,Vector3 player)
    {
        if(from.y<=.09f || from.y>.26f) return false;
        var place=PlaceOf(from);
        if(player.y>.3f && place==PlaceOf(player)) return false;
        var foot=FootOf(place);
        float dx=from.x-foot.x,dz=from.z-foot.z;
        return dx*dx+dz*dz<.36f && (from.y<=.14f || WalkerClear(new Vector3(from.x,.08f,from.z)));
    }

    // A way out for a walker that stopped where its route cannot start: a corner clips the
    // way to the next cell, its nearest cell is cut off, or it was pushed into something
    // solid. `free` is false in that last case, when only a nudge helps.
    internal bool Escape(Vector3 from,out Vector3 waypoint,out bool free)
    {
        waypoint=from;
        free=WalkerClear(from);
        int k=Closest(from);
        if(free && k>=0 && next[k]>=0 && (k==target || CanPass(from,Centre(next[k])))) return false;
        int x=Mathf.RoundToInt((from.x-Origin.x)/Step),z=Mathf.RoundToInt((from.z-Origin.z)/Step);
        float best=float.MaxValue;
        for(int j=Mathf.Max(1,z-4);j<=Mathf.Min(Height-2,z+4);j++)
        for(int i=Mathf.Max(1,x-4);i<=Mathf.Min(Width-2,x+4);i++)
        {
            int cell=j*Width+i;
            if(!Available(cell) || next[cell]<0) continue;
            var p=Centre(cell);
            float d=(p-from).sqrMagnitude;
            if(d>=best || free && (d<.003f || !CanPass(from,p) || !CanPass(p,Centre(next[cell])))) continue;
            best=d;
            waypoint=p;
        }
        return best<float.MaxValue;
    }
    // Last resort: the nearest ground on the route, whatever stands in between.
    internal bool Nearest(Vector3 from,out Vector3 waypoint,int reach=4)
    {
        waypoint=from;
        int x=Mathf.RoundToInt((from.x-Origin.x)/Step),z=Mathf.RoundToInt((from.z-Origin.z)/Step);
        float best=float.MaxValue;
        for(int j=Mathf.Max(1,z-reach);j<=Mathf.Min(Height-2,z+reach);j++)
        for(int i=Mathf.Max(1,x-reach);i<=Mathf.Min(Width-2,x+reach);i++)
        {
            int cell=j*Width+i;
            if(!Available(cell) || next[cell]<0) continue;
            float d=(Centre(cell)-from).sqrMagnitude;
            if(d<.003f || d>=best) continue;
            best=d;
            waypoint=Centre(cell);
        }
        return best<float.MaxValue;
    }

    // A bypass may step sideways but must stay on the reachable side of gates
    // and within two grid steps of the current route cost.
    internal bool TryBypass(Vector3 from,Vector3 probe,out Vector3 waypoint)
    {
        waypoint=from;
        int cell=Closest(from),alt=Closest(probe);
        if(cell<0 || alt<0 || next[cell]<0 || next[alt]<0 || distance[alt]>distance[cell]+2) return false;
        Vector3 p=Centre(alt);
        if((p-probe).sqrMagnitude>.16f || !CanPass(from,p)) return false;
        waypoint=p;
        return true;
    }

    // Steps left on the route, to see who stands in front.
    internal int Left(Vector3 p)
    {
        int k=Closest(p);
        return k<0 || next[k]<0?int.MaxValue:distance[k];
    }
    public bool Connected(Vector3 p)
    {
        if(Upstairs.On(p)) return target>=0 && Left(Upstairs.Foot)<int.MaxValue && Upstairs.Stands(p);
        int k=Closest(p);
        return target>=0 && k>=0 && next[k]>=0 && (Centre(k)-p).sqrMagnitude<.24f;
    }

    static readonly Vector3 ChurchFoot=NightWatch.ChurchPoint(9.26f,.08f,-1.79f);
    static readonly Vector3 ChurchTop=NightWatch.ChurchPoint(1,5.46f,-1.79f);
    static readonly Vector3 ChurchLanding=NightWatch.ChurchPoint(.36f,5.46f,-1.79f);
    // A player on a bench or a car stands inside its footprint, so test the way up to its edge.
    const float PerchEdge=1.35f;
    internal bool CanReach(Vector3 from,Vector3 to)
    {
        var d=to-from;
        float length=d.magnitude;
        return length<PerchEdge || CanPass(from,to-d*(PerchEdge/length));
    }
    public Vector3 Aim(Vector3 from,Vector3 player,bool perched=false)
    {
        Rank=-1;
        var place=PlaceOf(from.y>.09f?from:player);
        bool church=place==Place.Church;
        var foot=FootOf(place);
        var top=church?ChurchTop:Top;
        var landing=church?ChurchLanding:Landing;
        float high=top.y-.06f;
        if(from.y>.09f || (player.y>.3f && (place==Place.House?Upstairs.AtFoot(from):(from-foot).sqrMagnitude<.045f)))
        {
            if(place==Place.House) return AimUpstairs(from,player);
            if(player.y<=.3f || place!=PlaceOf(player))
            {
                if(from.y>high && (from-top).sqrMagnitude>.02f) return top;
                return foot;
            }
            if(player.y<high)
            {
                if(from.y>high && (from-top).sqrMagnitude>.02f) return top;
                return Vector3.Lerp(foot,top,Mathf.InverseLerp(foot.y,top.y,player.y));
            }
            if(from.y<high) return top;
            if((from-landing).sqrMagnitude>.04f && (from-top).sqrMagnitude<.52f) return landing;
            return player;
        }
        Vector3 flat=player.y>.3f?foot:new Vector3(player.x,.08f,player.z);
        int k=Closest(from);
        if(k<0 || next[k]<0) return from;
        if(k==target || k==secondGoal || (perched?CanReach(from,flat):CanPass(from,flat))) return flat;
        int goal=next[k];
        for(int i=0;i<5 && goal!=target;i++)
        {
            int ahead=next[goal];
            if(!CanPass(from,Centre(ahead))) break;
            goal=ahead;
        }
        return Centre(goal);
    }

    // Overlap test for the walker capsule at a point. A capsule cast ignores every
    // collider it already overlaps, so a body that grazes a thin wall would keep
    // casting "clear" and walk straight through; destination points are therefore
    // overlap-tested as well.
    public static bool WalkerClear(Vector3 p,float radius=.29f)=>Fits(p,radius,WalkerWalls);
    static bool Fits(Vector3 p,float radius,int walls)=>
        !Physics.CheckCapsule(p+Vector3.up*.39f,p+Vector3.up*1.39f,radius,walls);

    public bool CanPass(Vector3 a,Vector3 b)
    {
        var d=b-a;
        if(!InBounds(b)) return false;
        if(!shortcut && (a.x<54)!=(b.x<54) && Mathf.Abs(a.z+d.z*(54-a.x)/d.x-48.5f)<1.65f) return false;
        if((a.z< -12.6f)!=(b.z< -12.6f))
        {
            float x=a.x+d.x*(-12.6f-a.z)/d.z;
            if(!north || x<-.65f || x>2.65f) return false;
        }
        if(Beyond(a)!=Beyond(b))
        {
            float x=a.x+d.x*(-37.4f-a.z)/d.z;
            if(x<-.65f || x>2.65f) return false;
        }
        if(South(a)!=South(b))
        {
            if(!south || Mathf.Abs(d.z)<.0001f) return false;
            float x=a.x+d.x*(Weir-a.z)/d.z;
            if(Mathf.Abs(x-WeirX)>1.65f) return false;
        }
        // Ground walkers are overlap-tested against thin colliders; stair walkers
        // (y > .09, outside the path grid) keep the plain sweep because a capsule
        // resting on a tread legitimately overlaps the next step.
        if(a.y<=.09f && b.y<=.09f && Mathf.Abs(d.y)<.005f && !Fits(b,.29f,solid)) return false;
        if(Upstairs.On(a) && Mathf.Abs(d.y)<1e-4f && !(Upstairs.Stands(b) && Fits(b,.29f,solid))) return false;
        // The stair of the house lies against a wall, and a body that already touches one would pass through it.
        if(Upstairs.OffStair(a,b)) return false;
        if(d.sqrMagnitude<.001f) return true;
        float length=d.magnitude;
        var direction=d/length;
        // Just under the size a walker may stand with: a cast that starts against a wall overlooks that wall.
        if(Physics.CapsuleCast(a+Vector3.up*.39f,a+Vector3.up*1.39f,a.y<=.09f?.289f:Upstairs.OnStair(a) || Upstairs.OnStair(b)?.25f:Upstairs.On(a)?.289f:.3f,direction,length,solid)) return false;
        // A straight line can also leave the village and come back into it.
        for(float t=.5f;t<length;t+=.5f) if(!InBounds(a+direction*t)) return false;
        return true;
    }
}
