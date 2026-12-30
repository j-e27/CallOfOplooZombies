using UnityEngine;

// The self-driving bus: its lane along the Grotestraat, its timetable and where it is.
// It drives both ways without turning, so its doors are always on the east side.
// Players and walkers aboard are kept in the coordinates of the bus.
public sealed class Shuttle
{
    public enum Stage : byte { Rest, Coming, Boarding, Riding }
    // Metres. The body hangs over the wheels by the same length at both ends.
    public const float HalfWidth=1.05f,HalfLength=2.75f,Floor=.3f,Roof=2.7f,Axle=1.5f;
    // The part of the cabin where people stand, between the two benches.
    public const float RoomX=.68f,RoomZ=1.76f,DoorHalf=.792f;
    public const int Fare=500;
    // The school district has no pedestrian exit in Survival. The fare at
    // De Korenbloem covers the onward trip back to the church as well.
    public static int Price(int stop)=>stop==2?0:Fare;
    public const float TopSpeed=8.5f,Pull=2.5f,Slow=2.2f,Brake=7;
    // Seconds: with the doors open, the last call once everyone is in, and between two rides.
    public const float BoardTime=12,LastCall=3,RestTime=150;

    // Centre of the lane: z, x and dx/dz. Fitted so the body keeps clear of the wrecks and barriers.
    static readonly Vector3[] Lane={
        new(-50,-1.08f,.1661f),new(-44,-.09f,.1597f),new(-37.4f,.86f,.1231f),new(-31,1.45f,.0557f),
        new(-24,1.51f,-.0395f),new(-18,1.11f,-.0788f),new(-12.6f,.74f,-.0505f),new(-6,.56f,-.0122f),
        new(0,.58f,.0282f),new(5,.85f,.0771f),new(10,1.52f,.2276f),new(15,3.13f,.3807f),
        new(20,4.78f,.2057f),new(25,5.16f,.0143f),new(32,5.31f,.0266f),new(41,5.56f,.0258f)
    };
    // Route distance skips the residential stretch after the windmill.
    // The local street and the Vloetweg have different bearings.
    static readonly float[] Ends={-50,41,-96};
    public static int Next(int stop)=>stop==0?2:stop==2?1:0;
    public static Pose AtStop(int stop)=>new(Ends[stop]);
    public static readonly string[] Names={"De Korenbloem","Sint Matthias","Vloetweg"};

    static float LaneX(float z)
    {
        int last=Lane.Length-1;
        if(z<=Lane[0].x) return Lane[0].y+Lane[0].z*(z-Lane[0].x);
        if(z>=Lane[last].x) return Lane[last].y+Lane[last].z*(z-Lane[last].x);
        int i=1;
        while(Lane[i].x<z) i++;
        var a=Lane[i-1];
        var b=Lane[i];
        float h=b.x-a.x,t=(z-a.x)/h,u=1-t;
        return u*u*(1+2*t)*a.y+t*t*(3-2*t)*b.y+h*t*u*(u*a.z-t*b.z);
    }

    // Position and heading on the lane. Local x points to the doors, local z to the church.
    public readonly struct Pose
    {
        public readonly float X,Z,Yaw,Route;
        readonly float sin,cos;
        public Pose(float z)
        {
            Route=z;
            if(z< -52)
            {
                var point=WatchView.SchoolRoute.Along(-z-40);
                X=point.x;
                Z=point.z;
                sin=.8f;
                cos=.6f;
                Yaw=Mathf.Atan2(sin,cos);
                return;
            }
            float back=LaneX(z-Axle),front=LaneX(z+Axle);
            X=(back+front)*.5f;
            Z=z;
            Yaw=Mathf.Atan2(front-back,2*Axle);
            sin=Mathf.Sin(Yaw);
            cos=Mathf.Cos(Yaw);
        }
        public float Slant=>Route< -52?1:cos;
        public float Degrees=>Yaw*Mathf.Rad2Deg;
        public Vector3 Position=>new(X,0,Z);
        public Vector3 Turn(Vector3 v)=>new(cos*v.x+sin*v.z,v.y,cos*v.z-sin*v.x);
        public Vector3 World(Vector3 local)=>Turn(local)+Position;
        public Vector3 Local(Vector3 world)
        {
            float x=world.x-X,z=world.z-Z;
            return new Vector3(cos*x-sin*z,world.y,sin*x+cos*z);
        }
        public bool Holds(Vector3 world)=>Inside(Local(world));
    }
    public static bool Inside(Vector3 local)=>Mathf.Abs(local.x)<HalfWidth && Mathf.Abs(local.z)<HalfLength-.3f &&
        local.y>.1f && local.y<Roof-.2f;
    // Within `margin` of the outside of the body.
    public static bool Overlaps(Vector3 local,float margin)=>
        Mathf.Abs(local.x)<HalfWidth+margin && Mathf.Abs(local.z)<HalfLength+margin && local.y<Roof;

    public static readonly Vector3[] Posts={Post(0),Post(1),Post(2)};
    static Vector3 Post(int stop)=>new Pose(Ends[stop]).World(new Vector3(2.35f,0,1.7f));
    public static int StopAt(Vector3 p)
    {
        for(int i=0;i<Posts.Length;i++)
        {
            var d=p-Posts[i];
            if(d.x*d.x+d.z*d.z<5.3f && Mathf.Abs(d.y)<1.5f) return i;
        }
        return -1;
    }

    public Stage State {get;private set;}
    // The end it is at, or is driving to.
    public int Target {get;private set;}
    // Until the next ride can be paid for, or until the doors close.
    public float Wait {get;private set;}
    // Metres per second, positive towards the church.
    public float Speed {get;private set;}
    public Pose Now {get;private set;}
    // What is on screen: slightly ahead of the last tick on the host, slightly behind on a guest.
    public Pose Shown {get;private set;}
    // On screen one frame earlier, for moving whatever stands in it along.
    public Pose Before {get;private set;}
    public bool DoorsOpen=>State==Stage.Rest || State==Stage.Boarding;
    public float Goal=>Ends[Target];
    public bool Still=>Speed==0;
    public bool Ready=>State==Stage.Rest && Wait<=0;
    // Something in the way made it stop on the road.
    public bool Held {get;private set;}

    public Shuttle()=>Reset();
    public void Reset()
    {
        State=Stage.Rest;
        Target=1;
        Wait=Speed=0;
        Held=false;
        kept=0;
        Now=Shown=Before=new Pose(Ends[Target]);
    }
    public bool Call(int stop)
    {
        if(!Ready || stop<0 || stop>=Ends.Length) return false;
        if(stop==Target){State=Stage.Boarding;Wait=BoardTime;}
        else {Target=stop;State=Stage.Coming;}
        return true;
    }
    public void Hurry()
    {
        if(State==Stage.Boarding) Wait=Mathf.Min(Wait,LastCall);
    }
    internal void WaitForTeammate()
    {
        if(State==Stage.Boarding) Wait=LastCall;
    }
    // `gap` is the free road in front of the bumper.
    public void Step(float dt,float gap)
    {
        Held=false;
        if(DoorsOpen)
        {
            Speed=0;
            Wait=Mathf.Max(0,Wait-dt);
            if(State==Stage.Rest || Wait>0) return;
            State=Stage.Riding;
            Target=Next(Target);
        }
        float left=Mathf.Abs(Ends[Target]-Now.Route),side=Mathf.Sign(Goal-Now.Route);
        float now=Mathf.Abs(Speed);
        float wanted=Mathf.Min(TopSpeed,Mathf.Sqrt(2*Slow*left));
        float safe=Mathf.Sqrt(2*Brake*Mathf.Max(0,gap-.4f));
        Held=safe<.5f;
        if(Held) safe=0;
        now=safe<now?Mathf.Max(safe,now-Brake*1.3f*dt):Mathf.Min(Mathf.Min(wanted,safe),now+Pull*dt);
        // The last centimetres of the braking curve would take forever.
        if(!Held && left<.5f) now=Mathf.Max(now,Mathf.Min(.35f,safe));
        float step=now*dt*Now.Slant;
        if(step>=left && left>=0 && !Held)
        {
            Speed=0;
            Now=new Pose(Ends[Target]);
            bool ride=State==Stage.Riding;
            State=ride?Stage.Rest:Stage.Boarding;
            Wait=ride?(Target==2?35:RestTime):BoardTime;
            return;
        }
        Speed=side*now;
        Now=new Pose(Now.Route+side*step);
    }
    // Free road ahead for one person on the street, looking along the lane.
    internal const float LookAhead=9;
    public float GapTo(Vector3 person)
    {
        if(DoorsOpen && Wait>0) return LookAhead;
        // Whoever stands beside the bus is moved aside by it instead.
        int side=Ends[DoorsOpen?Next(Target):Target]>Now.Route?1:-1;
        if(Now.Local(person).z*side<HalfLength) return LookAhead;
        for(float d=0;d<LookAhead;d+=.5f)
        {
            var l=new Pose(Now.Route+side*d).Local(person);
            if(l.y<Roof && Mathf.Abs(l.x)<HalfWidth+.6f && Mathf.Abs(l.z)<HalfLength+.95f) return d;
        }
        return LookAhead;
    }

    // Host and singleplayer: carry the picture over the part of a tick that has not run yet.
    public void ShowAhead(float time)
    {
        float z=Now.Route+Speed*Now.Slant*time;
        Show(new Pose(Mathf.Clamp(z,Ends[2],Ends[1])));
    }
    void Show(Pose pose){Before=Shown;Shown=pose;}

    // Guest: the last snapshots, drawn at the same moment as the walkers.
    const int Size=12;
    readonly double[] times=new double[Size];
    readonly float[] places=new float[Size];
    int kept;
    public void Receive(double time,Stage stage,int target,float wait,float speed,float z)
    {
        State=stage;Target=target;Wait=wait;Speed=speed;
        if(z!=Now.Route) Now=new Pose(z);
        if(kept>0 && time<=times[kept-1])
        {
            // A late packet. A big step back is a new match on the same connection.
            if(time>times[kept-1]-1) return;
            kept=0;
        }
        // The first word from the host: start there instead of sliding over from the depot.
        if(kept==0) Shown=Before=Now;
        if(kept==Size)
        {
            kept--;
            System.Array.Copy(times,1,times,0,kept);
            System.Array.Copy(places,1,places,0,kept);
        }
        times[kept]=time;
        places[kept++]=z;
    }
    public void ShowAt(double time)=>Show(kept==0?Now:new Pose(Place(time)));
    float Place(double time)
    {
        int i=kept-1;
        while(i>0 && times[i]>time) i--;
        if(i+1>=kept || time<=times[i]) return places[i];
        return Mathf.Lerp(places[i],places[i+1],(float)((time-times[i])/(times[i+1]-times[i])));
    }
    // Host: where it was when a guest pulled the trigger.
    const int Trail=32;
    readonly double[] pastTimes=new double[Trail];
    readonly float[] past=new float[Trail];
    int written;
    public void Record(double time)
    {
        pastTimes[written%Trail]=time;
        past[written++%Trail]=Now.Route;
    }
    public Pose At(double time)
    {
        float newer=Now.Route;
        double newerTime=double.MaxValue;
        for(int back=1;back<=Mathf.Min(written,Trail);back++)
        {
            int i=(written-back)%Trail;
            if(pastTimes[i]>=newerTime) break;
            if(pastTimes[i]>time){newer=past[i];newerTime=pastTimes[i];continue;}
            if(newerTime==double.MaxValue) break;
            return new Pose(Mathf.Lerp(past[i],newer,(float)((time-pastTimes[i])/(newerTime-pastTimes[i]))));
        }
        return new Pose(newer);
    }

    // A position from the simulation, moved to where it belongs on screen.
    public Vector3 OnScreen(Vector3 p)=>Now.Holds(p)?Shown.World(Now.Local(p)):p;
    // Something on screen that rides along since the previous frame.
    public Vector3 Along(Vector3 p)=>Before.Holds(p)?Shown.World(Before.Local(p)):p;
}
