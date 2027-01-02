using System.Collections.Generic;
using UnityEngine;

// The second floor of the starting house. A stair along the back wall of the living room leads up,
// and through the collapsed corner in the bend of the road everyone can drop onto the street. WatchView.BuildUpstairs
// builds what stands here.
internal static class Upstairs
{
    // Top of the floorboards, and the height at which walkers stand on them.
    internal const float Floor=3.2f,Level=3.21f;
    // Between the plastered walls.
    internal const float West=9.41f,East=19.05f,South=-27.3f,North=-15.08f,Ceiling=5.9f;
    // The opening above the stair.
    internal const float WellWest=12.3f,WellEast=15.9f,WellSouth=-16.25f;
    internal const float StairFoot=11.3f,StairWidth=1.1f,StairZ=-15.65f;
    // The outer wall is gone between the corner and here, down to the floorboards.
    internal const float BreakNorth=-24.15f,OuterWest=9.03f,OuterEast=19.3f;
    internal static readonly Vector3 Foot=new(10.95f,.08f,StairZ),Top=new(WellEast+.05f,Level,StairZ);
    // Where walkers leave the floor through the corner, and where they land.
    internal static readonly Vector3 Edge=new(9.5f,Level,-25.9f),Drop=new(7.8f,.08f,-25.9f);

    // The wall on the south side is still as high as this, too high to jump over.
    internal const float Stub=4.32f;
    internal const int Steps=17;
    // A child's cot on its side.
    internal static readonly Vector3 Cot=new(16.9f,Floor+.006f,-25.4f);
    internal const float CotYaw=24;

    // Everything solid up here. Layer 3 only stops players: nobody can jump from the corner onto the
    // hedge, the bay or Juggernog, where no walker could follow.
    internal static IEnumerable<(string name,Vector3 centre,Vector3 size,Quaternion turn,int layer)> Solids()
    {
        (string,Vector3,Vector3,Quaternion,int) Block(string name,float x0,float x1,float y0,float y1,float z0,float z1,int layer=0)
            =>(name,new((x0+x1)/2,(y0+y1)/2,(z0+z1)/2),new(x1-x0,y1-y0,z1-z0),Quaternion.identity,layer);
        const float under=3.02f,head=6.13f;
        // Floor, in four parts around the opening above the stair.
        yield return Block("Oak",9.05f,19.27f,under,Floor,-27.5f,WellSouth);
        yield return Block("Oak",9.25f,WellWest,under,Floor,WellSouth,-14.94f);
        yield return Block("Oak",WellEast,19.27f,under,Floor,WellSouth,-14.94f);
        // Outer walls.
        yield return Block("House",East,OuterEast,Floor-.1f,head,-27.6f,-14.82f);
        yield return Block("House",9.02f,OuterEast,Floor-.1f,head,North,-14.82f);
        yield return Block("House",9.02f,West,Floor-.1f,Stub+.1f,BreakNorth,-14.82f);
        yield return Block("House",9.02f,West,Stub+.1f,head,-23.3f,-14.82f);
        yield return Block("House",9.02f,OuterEast,Floor-.1f,Stub,-27.66f,South);
        yield return Block("House",12.86f,OuterEast,Stub,head,-27.66f,South);
        // Ceiling, open above the corner.
        yield return Block("Render",9.25f,19.2f,Ceiling,6.2f,-23.4f,-14.9f);
        yield return Block("Render",11.36f,19.2f,Ceiling,6.2f,-25.4f,-23.4f);
        yield return Block("Render",13.16f,19.2f,Ceiling,6.2f,-27.5f,-25.4f);
        // The stair: a slope along the noses of the steps, closed underneath.
        float run=(WellEast-StairFoot)/Steps,rise=(Floor-.07f)/Steps;
        var slope=new Vector3(WellEast-StairFoot,Floor-.07f,0);
        var tilt=Quaternion.Euler(0,0,Mathf.Atan2(slope.y,slope.x)*Mathf.Rad2Deg);
        var middle=new Vector3((StairFoot+WellEast)/2,(Floor+.07f)/2,StairZ);
        yield return ("Oak",middle-tilt*Vector3.up*.05f,new(slope.magnitude,.1f,StairWidth),tilt,0);
        for(int i=1;i<Steps;i++)
            yield return Block("Oak",StairFoot+i*run,StairFoot+(i+1)*run,.07f,.07f+i*rise,StairZ-StairWidth/2,StairZ+StairWidth/2);
        // Banister beside it, and the railing around the opening.
        yield return ("Timber",new Vector3(middle.x,middle.y+.45f,WellSouth+.02f),new(slope.magnitude-.3f,.8f,.06f),tilt,0);
        yield return Block("Timber",WellWest-.08f,WellEast,Floor,Floor+1,WellSouth-.08f,WellSouth);
        yield return Block("Timber",WellWest-.08f,WellWest,Floor,Floor+1,WellSouth,North);
        // What is left of a partition, a cot, a bed and a wardrobe.
        yield return Block("Render",West,12.7f,Floor,Ceiling,-22.72f,-22.58f);
        yield return Block("Render",16,East,Floor,Ceiling,-22.72f,-22.58f);
        yield return ("Timber",Cot+new Vector3(.04f,.31f,.1f),new(1.24f,.62f,.7f),Quaternion.Euler(0,CotYaw,0),0);
        yield return Block("Couch",9.5f,11.6f,Floor,Floor+.5f,-21.3f,-19.8f);
        yield return Block("Timber",17.3f,18.8f,Floor,Floor+2.05f,-15.72f,-15.1f);
        yield return Block("Player stop",6.8f,9.02f,2.1f,8,-24.3f,-24.1f,3);
        yield return Block("Player stop",7.2f,9.4f,2.1f,8,-28.2f,-28,3);
    }

    internal static bool Inside(Vector3 p)=>p.x>West-.1f && p.x<OuterEast+.1f && p.z>South-.1f && p.z<North+.1f;
    // Two can start on the stair side by side.
    internal static bool AtFoot(Vector3 p)=>Mathf.Abs(p.x-Foot.x)<.3f && Mathf.Abs(p.z-Foot.z)<.27f && p.y<.3f;
    internal static bool OnStair(Vector3 p)=>p.y>.09f && p.y<Level-.02f && Inside(p);
    // The height of the way between foot and top.
    internal static float Tread(float x)=>Mathf.Lerp(Foot.y,Top.y,Mathf.InverseLerp(Foot.x,Top.x,x));
    // Someone who starts down and is pushed back over the floor would hang inside it, where every step
    // counts as blocked. Nobody on the stair is ever lower than the treads.
    internal static void Lift(ref Vector3 p)
    {
        if(!OnStair(p) || p.y<(p.x>Top.x?2.5f:.3f) || p.x<Top.x && Mathf.Abs(p.z-StairZ)>StairWidth/2) return;
        p.y=Mathf.Max(p.y,Tread(p.x));
    }
    internal static bool OffStair(Vector3 a,Vector3 b)=>OnStair(a) &&
        Mathf.Abs(b.z-StairZ)>.27f && Mathf.Abs(b.z-StairZ)>Mathf.Abs(a.z-StairZ);
    // Ceiling, roof and walls are gone beyond a slanted line across the corner: -x-z*Slant>Break.
    internal const float Slant=.96f,Break=13.04f;
    // Under the hole in the roof.
    internal static bool Exposed(Vector3 p)=>p.z< -23.2f && -p.x-p.z*Slant>Break;
    internal static bool Well(Vector3 p)=>p.z>WellSouth && p.x>WellWest && p.x<WellEast;
    internal static bool On(Vector3 p)=>p.y>Level-.02f && p.y<Ceiling && Inside(p);
    // Room for a body with floorboards under it.
    internal static bool Stands(Vector3 p)=>On(p) && p.x<East-.25f && p.x>(p.z<BreakNorth?West:West+.25f) && p.z>South+.25f && p.z<North-.25f && !Well(p);
}

public sealed partial class HousePaths
{
    const int UpWide=25,UpDeep=32,UpCount=UpWide*UpDeep;
    static readonly Vector3 UpOrigin=new(9.5f,Upstairs.Level,-27.1f);
    // One route map per destination. The stair and the broken corner never move.
    sealed class Route{internal readonly int[] next=new int[UpCount],left=new int[UpCount];internal int goal=-1;}
    readonly bool[] upOpen;
    readonly int[] upQueue=new int[UpCount];
    readonly Route toStair,toCorner,toPlayer=new();
    // Boards close the corner until the street is open.
    bool ruin;
    internal void SetRuin(bool open)
    {
        if(ruin==open) return;
        ruin=open;
        Change();
    }

    static Vector3 UpCentre(int cell)=>UpOrigin+new Vector3(cell%UpWide*Step,0,cell/UpWide*Step);
    void RefreshUpstairs()
    {
        for(int i=0;i<UpCount;i++)
        {
            var p=UpCentre(i);
            // The view is hidden when this is measured, so keep the ground under the drink machine free.
            var machine=p-NightWatch.Sites[(int)NightWatch.Site.Oranje];
            upOpen[i]=Upstairs.Stands(p) && WalkerClear(p,.31f) && !(machine.x>-.27f && Mathf.Abs(machine.z)<.86f);
        }
        Lead(toStair,Upstairs.Top);
        Lead(toCorner,Upstairs.Edge);
        toPlayer.goal=-1;
    }
    int UpClosest(Vector3 p)
    {
        int cx=Mathf.RoundToInt((p.x-UpOrigin.x)/Step),cz=Mathf.RoundToInt((p.z-UpOrigin.z)/Step),choice=-1;
        float best=float.MaxValue;
        for(int z=Mathf.Max(0,cz-3);z<=Mathf.Min(UpDeep-1,cz+3);z++)
        for(int x=Mathf.Max(0,cx-3);x<=Mathf.Min(UpWide-1,cx+3);x++)
        {
            int k=z*UpWide+x;
            float d=(UpCentre(k)-p).sqrMagnitude;
            if(upOpen[k] && d<best){best=d;choice=k;}
        }
        return choice;
    }
    void Lead(Route route,Vector3 to)
    {
        int goal=UpClosest(to);
        if(goal==route.goal && goal>=0) return;
        route.goal=goal;
        System.Array.Fill(route.next,-1);
        if(goal<0) return;
        route.next[goal]=goal;
        route.left[goal]=0;
        upQueue[0]=goal;
        for(int head=0,end=1;head<end;head++)
        {
            int cell=upQueue[head],x=cell%UpWide,z=cell/UpWide;
            void Visit(int k)
            {
                if(!upOpen[k] || route.next[k]>=0) return;
                route.next[k]=cell;
                route.left[k]=route.left[cell]+1;
                upQueue[end++]=k;
            }
            if(x+1<UpWide) Visit(cell+1);
            if(x>0) Visit(cell-1);
            if(z+1<UpDeep) Visit(cell+UpWide);
            if(z>0) Visit(cell-UpWide);
        }
    }
    // Steps left upstairs for the walker that Aim answered last, or -1 when it has no place in a queue.
    // Whoever is nearest goes first, or the whole room would hold each other in front of it.
    internal int Rank { get; private set; }=-1;
    Vector3 Leave(Route route,Vector3 from,Vector3 to)
    {
        int k=UpClosest(from);
        Rank=k<0 || route.next[k]<0?-1:route.left[k];
        return Across(route,from,to);
    }
    // The next point on the way across the floor.
    Vector3 Across(Route route,Vector3 from,Vector3 to)
    {
        if(CanPass(from,to)) return to;
        int k=UpClosest(from);
        if(k<0 || route.next[k]<0) return from;
        int goal=route.next[k];
        for(int i=0;i<6 && goal!=route.goal;i++)
        {
            int ahead=route.next[goal];
            if(!CanPass(from,UpCentre(ahead))) break;
            goal=ahead;
        }
        return UpCentre(goal);
    }
    // The way of a walker that is on the stair or the second floor, or at the foot of the stair.
    Vector3 AimUpstairs(Vector3 from,Vector3 target)
    {
        bool above=Upstairs.On(target),climbing=!above && target.y>.3f && PlaceOf(target)==Place.House;
        if(!Upstairs.On(from))
        {
            // One that already stepped off may stand against the first treads. It turns round at the foot.
            if(from.y<Upstairs.Tread(from.x)-.2f) return Upstairs.Foot;
            var top=Upstairs.Top;
            top.z=Mathf.Clamp(from.z,top.z-.2f,top.z+.2f);
            if(above) Rank=999-(int)(from.y*10);
            return above?top:climbing?OnStair(target):Upstairs.Foot;
        }
        if(above)
        {
            var feet=new Vector3(target.x,Upstairs.Level,target.z);
            Lead(toPlayer,feet);
            var way=Leave(toPlayer,from,feet);
            // Around the player everyone waits for room.
            if(Rank<7) Rank=-1;
            return way;
        }
        if(!climbing && Jumps())
        {
            // Anywhere along the broken wall will do.
            var edge=Upstairs.Edge;
            edge.z=Mathf.Clamp(from.z,-26.7f,-24.85f);
            return (from-edge).sqrMagnitude<.02f || from.x<edge.x && from.z==edge.z?Upstairs.Drop:Leave(toCorner,from,edge);
        }
        // Side by side down the stair, but never over the corner of the floor.
        var head=Upstairs.Top;
        head.z=Mathf.Clamp(from.z,head.z-.2f,head.z+.2f);
        bool leaving=from.y<Upstairs.Level-.002f || Mathf.Abs(from.x-head.x)<.06f;
        if(!leaving || Mathf.Abs(from.z-head.z)>.03f) return Leave(toStair,from,head);
        Rank=0;
        return climbing?OnStair(target):Upstairs.Foot;
    }
    static Vector3 OnStair(Vector3 p)=>Vector3.Lerp(Upstairs.Foot,Upstairs.Top,Mathf.InverseLerp(Upstairs.Foot.y,Upstairs.Top.y,p.y));
    // Out through the corner when that is the shorter way. The stair itself counts for some fifteen steps.
    bool Jumps()
    {
        if(!ruin) return false;
        int street=Left(Upstairs.Drop),stair=Left(Upstairs.Foot);
        return street<int.MaxValue && (stair==int.MaxValue || street<stair+15);
    }

    // The three places where walkers leave the ground.
    enum Place { Mill, Church, House }
    static Place PlaceOf(Vector3 p)=>p.z>15?Place.Church:p.z< -40?Place.Mill:Place.House;
    static Vector3 FootOf(Place place)=>place switch {Place.Church=>ChurchFoot,Place.House=>Upstairs.Foot,_=>Foot};
}

public sealed partial class NightWatch
{
    public sealed partial class Walker
    {
        // Downward speed while it falls out of the broken corner of the house.
        internal float plunge;
        // Its place in the queue upstairs, see HousePaths.Rank.
        internal int rank=-1;
    }
    // Over the edge and down. True on landing.
    static bool Plunge(ref Vector3 p,ref float speed,float dt)
    {
        speed+=14*dt;
        p+=new Vector3(Mathf.Clamp(Upstairs.Drop.x-p.x,-3*dt,3*dt),-speed*dt,0);
        if(p.y>.08f) return false;
        p.y=.08f;
        speed=0;
        return true;
    }
    static void Plunge(Walker w,float dt)
    {
        w.heading=Vector3.RotateTowards(w.heading,Vector3.left,dt*8,1);
        if(Plunge(ref w.position,ref w.plunge,dt)) w.stalled=w.stuck=w.trapped=0;
    }
}
