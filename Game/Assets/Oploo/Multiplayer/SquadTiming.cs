using System.Collections.Generic;
using UnityEngine;

// Guests draw walkers slightly in the past, between two host snapshots, and tell the host
// which moment they were looking at. The host tests their shots against that moment.
// All times are seconds on the host's simulation clock.
public sealed partial class NightWatch
{
    // Two 20 Hz snapshots, so one late or lost frame does not stop the horde. A connection that
    // loses more or delivers unevenly gets up to the longer delay.
    internal const float ViewDelay=.1f,LongDelay=.2f;
    // Covers the view delay plus roughly 250 ms of ping. Anything older is clamped here.
    internal const float MaxRewind=.4f;
    double clock;
    readonly Rewind rewind=new();
    readonly SquadClock guestClock=new();
    // The host's rewind history while a guest's shot resolves, otherwise null.
    Rewind sight;
    double sightTime;
    internal double ViewTime=>guestClock.View;
    // Seconds since the start of the match, the same for everyone who plays along.
    internal double MatchTime=>clock>0?clock:guestClock.View;

    void ResetTiming()
    {
        clock=0;
        sight=null;
        rewind.Clear();
        guestClock.Clear();
    }
    // Host, after each simulation tick.
    internal void RecordTick(float dt)
    {
        clock+=dt;
        rewind.Record(clock,Versus?bodies:active);
        bus.Record(clock);
        giant.Record(clock);
    }
    // A negative view time means the guest has not synchronised yet.
    void GuestTrigger(NightWatch guest,double view,Vector3 eye,Vector3 aim,bool shot,bool held)
    {
        if(view>=0)
        {
            guest.sight=rewind;
            guest.sightTime=System.Math.Max(view,clock-MaxRewind);
        }
        guest.Trigger(eye,aim,shot,held);
        guest.sight=null;
    }
    // Guest, once per rendered frame.
    internal void ShowEnemies(double local,float dt)
    {
        guestClock.Advance(local,dt);
        foreach(var e in active) e.track?.Show(e,guestClock.View,dt);
        foreach(var e in bodies) e.track?.Show(e,guestClock.View,dt);
        bus.ShowAt(guestClock.View);
        giant.Show(guestClock.View,dt);
        foreach(var e in fallen) e.position=bus.Along(e.position);
    }
    // Guest: the host reports a wound where the walker is now, but it is drawn a moment behind.
    // Move the blood back with the walker it landed on.
    internal Vector3 OnScreen(Vector3 point)
    {
        float best=1.5f*1.5f;
        var shift=Vector3.zero;
        foreach(var e in Versus?bodies:active)
        {
            if(e.track==null) continue;
            var newest=e.track.Newest;
            float x=newest.x-point.x,z=newest.z-point.z,d=x*x+z*z;
            if(d>=best) continue;
            best=d;
            shift=e.position-newest;
        }
        return point+shift;
    }

    // Everything a bullet needs to know about a walker at one moment.
    internal struct Body
    {
        public Vector3 origin,flat,way;
        public bool crawler,sparrow,pig,tucked;
        public float stoop;
        public Segment[] pose;
    }
    static Body Present(Walker e)=>new Body{origin=e.PoseOrigin,flat=e.Flat,crawler=e.crawler,sparrow=e.sparrow,pig=e.pig,way=e.Way,tucked=e.Tucked,stoop=e.stoop,
        pose=e.pose!=null && e.poseCrawl==e.crawler?e.pose:null};
    Body Seen(Walker e)=>sight==null?Present(e):sight.At(e,sightTime);

    internal sealed class Rewind
    {
        struct Entry {public int slot;public Body body;public Segment[] limbs;}
        // One spare tick on each side of the window so its oldest moment can be blended.
        const int Size=(int)(MaxRewind*60)+3;
        readonly Entry[][] frames=new Entry[Size][];
        readonly int[] counts=new int[Size];
        readonly double[] times=new double[Size];
        int written;
        public void Clear()=>written=0;
        public void Record(double time,List<Walker> walkers)
        {
            int at=written++%Size;
            var frame=frames[at]??=new Entry[MostWalkers];
            times[at]=time;
            int n=counts[at]=Mathf.Min(MostWalkers,walkers.Count);
            for(int i=0;i<n;i++)
            {
                ref var entry=ref frame[i];
                entry.slot=walkers[i].slot;
                entry.body=Present(walkers[i]);
                if(entry.body.pose==null) continue;
                // The live pose array is overwritten every rendered frame.
                entry.limbs??=new Segment[entry.body.pose.Length];
                System.Array.Copy(entry.body.pose,entry.limbs,entry.limbs.Length);
                entry.body.pose=entry.limbs;
            }
        }
        bool Find(int frame,int slot,out Body body)
        {
            for(int i=0;i<counts[frame];i++)
                if(frames[frame][i].slot==slot){body=frames[frame][i].body;return true;}
            body=default;
            return false;
        }
        public Body At(Walker e,double time)
        {
            var newer=Present(e);
            double newerTime=double.MaxValue;
            for(int back=1;back<=Mathf.Min(written,Size);back++)
            {
                int frame=(written-back)%Size;
                // Before this walker existed: its first recorded moment is the closest.
                if(!Find(frame,e.slot,out var body)) break;
                if(times[frame]>time){newer=body;newerTime=times[frame];continue;}
                if(newerTime==double.MaxValue) return newer;
                float blend=(float)((time-times[frame])/(newerTime-times[frame]));
                var result=blend<.5f?body:newer;
                result.origin=Vector3.Lerp(body.origin,newer.origin,blend);
                return result;
            }
            return newer;
        }
    }

    // Maps the guest's own time onto the host clock without letting jitter reach the screen.
    internal sealed class SquadClock
    {
        double offset,measured,newest,wait=ViewDelay,delay=ViewDelay;
        bool running;
        public double View {get;private set;}=-1;
        public void Clear(){running=false;View=-1;wait=delay=ViewDelay;}
        internal double Delay=>delay;
        public void Receive(double host,double local)
        {
            double sample=host-local;
            // A packet cannot arrive early, so a large lead means the estimate is stale.
            if(!running || sample>measured+.25 || host<newest-1)
            {
                if(!running || host<newest-1) View=-1;
                offset=measured=sample;
                newest=host;
                running=true;
                return;
            }
            // How old the previous snapshot had become by now is the delay that would have hidden the gap.
            if(host>newest) wait=System.Math.Min(LongDelay,System.Math.Max(local+measured-newest+.01,wait+(ViewDelay-wait)*.01));
            measured+=(sample-measured)*.1;
            newest=System.Math.Max(newest,host);
        }
        public void Advance(double local,float dt)
        {
            if(!running) return;
            offset+=(measured-offset)*(1-Mathf.Exp(-5*dt));
            // Change slowly: the horde walks a little slower for a moment instead of stopping.
            delay+=(wait-delay)*(1-Mathf.Exp(-2*dt));
            // Never backwards, and never past the last thing the host said.
            View=System.Math.Min(newest,System.Math.Max(View,local+offset-delay));
        }
    }

    internal struct Sample
    {
        public double time;
        public Vector3 position;
        public float heading,swing,age,gateLift,vault,travel,gait;
        public bool runner,crawler,sparrow,farmer,pig;
        public Attack attack;
    }
    // The last few snapshots of one walker on a guest.
    internal sealed class Track
    {
        const int Size=12;
        readonly Sample[] samples=new Sample[Size];
        int count;
        bool shown;
        public Vector3 Newest=>samples[count-1].position;
        public void Add(in Sample s)
        {
            if(count>0 && s.time<=samples[count-1].time) count=0;
            if(count==Size) System.Array.Copy(samples,1,samples,0,--count);
            samples[count++]=s;
        }
        public void Show(Walker e,double time,float dt)
        {
            int i=count-1;
            while(i>0 && samples[i].time>time) i--;
            var a=samples[i];
            var b=i+1<count?samples[i+1]:a;
            // Moved ahead to the road of the bus: do not slide across the village.
            if((b.position-a.position).sqrMagnitude>64) b=a;
            float t=b.time>a.time?Mathf.Clamp01((float)((time-a.time)/(b.time-a.time))):0;
            e.runner=a.runner;e.crawler=a.crawler;e.sparrow=a.sparrow;e.farmer=a.farmer;e.pig=a.pig;e.attack=a.attack;
            e.position=Vector3.Lerp(a.position,b.position,t);
            if(b.time>a.time) e.velocity=Vector3.Lerp(e.velocity,
                (b.position-a.position+Vector3.up*(b.gateLift-a.gateLift))/(float)(b.time-a.time),1-Mathf.Exp(-14*dt));
            float yaw=Mathf.LerpAngle(a.heading*Mathf.Rad2Deg,b.heading*Mathf.Rad2Deg,t)*Mathf.Deg2Rad;
            e.heading=new Vector3(Mathf.Sin(yaw),0,Mathf.Cos(yaw));
            e.gateLift=Mathf.Lerp(a.gateLift,b.gateLift,t);
            e.vault=Mathf.Lerp(a.vault,b.vault,t);
            e.travel=Mathf.Lerp(a.travel,b.travel,t);
            e.gait=Mathf.Lerp(a.gait,b.gait,t);
            // A swing counts down. A rise is a new attack, which starts with its own snapshot.
            e.swing=b.swing>a.swing?a.swing:Mathf.Lerp(a.swing,b.swing,t);
            // Snapshots stop counting at 2.55 s. Idle sway and crawling run on age, so carry on here.
            float age=Mathf.Lerp(a.age,b.age,t);
            e.age=shown && age>2.54f?Mathf.Max(age,e.age+dt):age;
            shown=true;
        }
    }

    internal static bool VerifySquadTiming()
    {
        const float dt=1f/60;
        var origin=new Vector3(0,200,0);
        // Snapshots every 50 ms with up to 30 ms of jitter and one lost, drawn at 60 FPS.
        var link=new SquadClock();
        var seen=new Walker{track=new Track()};
        float speed=4.6f,longest=0,error=0,last=0;
        int next=0;
        bool forward=true;
        for(int frame=0;frame<300;frame++)
        {
            double local=50+frame/60d;
            while(next*.05+.04+.03*((next*7)%5)/4<=frame/60d)
            {
                double sent=next*.05;
                if(next!=40)
                {
                    link.Receive(sent,local);
                    seen.track.Add(new Sample{time=sent,position=Vector3.right*(float)(sent*speed),
                        heading=3.1f,travel=(float)sent*speed,age=Mathf.Min(2.55f,(float)sent)});
                }
                next++;
            }
            if(next==0) continue;
            link.Advance(local,dt);
            seen.track.Show(seen,link.View,dt);
            if(frame>30)
            {
                float step=seen.position.x-last;
                forward &= step>=0;
                longest=Mathf.Max(longest,step);
                error=Mathf.Max(error,Mathf.Abs(seen.position.x-(float)link.View*speed));
            }
            last=seen.position.x;
        }
        // A bad connection: one in eight snapshots lost and up to 80 ms of jitter. After a few
        // seconds the horde keeps walking, and a good connection gets the short delay back.
        var rough=new SquadClock();
        var dice=new System.Random(5);
        var due=new List<(double at,double sent)>();
        for(int i=0;i<600;i++) if(dice.NextDouble()>.125 || i>=400) due.Add((i*.05+.04+(i<400?.08*dice.NextDouble():0),i*.05));
        due.Sort();
        int halts=0,drawn=0;
        float stretched=0;
        for(int frame=0,at=0;frame<1800;frame++)
        {
            double local=70+frame/60d,before=rough.View;
            for(;at<due.Count && due[at].at<=frame/60d;at++) rough.Receive(due[at].sent,local);
            rough.Advance(local,dt);
            stretched=Mathf.Max(stretched,(float)rough.Delay);
            if(frame<240 || frame>=1200) continue;
            drawn++;
            if(rough.View-before<dt*.25f) halts++;
        }
        bool steady=halts*400<drawn && stretched<=LongDelay && rough.Delay<ViewDelay+.02f;
        Debug.Log($"Squad timing rough halts={halts}/{drawn} delay={stretched:F2}->{rough.Delay:F2} passed={steady}");
        // Blood lands on the drawn walker, not on the host's newer position.
        var viewer=new NightWatch(new HousePaths());
        viewer.active.Clear();viewer.active.Add(seen);
        bool wound=(viewer.OnScreen(seen.track.Newest)-seen.position).magnitude<.001f &&
            (seen.track.Newest-seen.position).magnitude>.1f;
        bool smooth=steady && wound && forward && longest<speed*dt*1.5f && error<.01f && seen.age>4;

        // A walker crosses the view at a runner's pace. The guest aims where it was.
        NightWatch Room(out Walker walker)
        {
            var watch=new NightWatch(new HousePaths());
            watch.active.Clear();
            walker=new Walker{slot=7,position=origin+Vector3.forward*8,heading=Vector3.right,hp=1000,age=1};
            watch.active.Add(walker);
            for(int i=0;i<60;i++)
            {
                walker.position+=Vector3.right*speed*dt;
                watch.RecordTick(dt);
            }
            return watch;
        }
        bool Strikes(float ago,float claimed,bool guest,out bool untouched)
        {
            var watch=Room(out var walker);
            var shooter=guest?new NightWatch(watch.paths):watch;
            if(guest){shooter.active.Clear();shooter.active.AddRange(watch.active);}
            shooter.ReadyIn=0;shooter.aimHold=1;
            var now=walker.position;
            var eye=origin+Vector3.up*1.52f;
            var aim=now-Vector3.right*speed*ago+Vector3.up*1.1f-eye;
            if(guest) watch.GuestTrigger(shooter,claimed<0?-1:watch.clock-claimed,eye,aim,true,false);
            else watch.Trigger(eye,aim,true);
            untouched=walker.position==now && shooter.sight==null &&
                (walker.hp==1000 || (walker.LastHitPoint-now).magnitude<2);
            return walker.hp<1000;
        }
        bool compensated=Strikes(.25f,.25f,true,out bool a) && a;
        bool bounded=!Strikes(.8f,.8f,true,out bool b) && b && Strikes(MaxRewind,.8f,true,out bool c) && c;
        bool unsynced=!Strikes(.25f,-1,true,out _) && Strikes(0,-1,true,out _);
        bool host=!Strikes(.25f,0,false,out _) && Strikes(0,0,false,out _);
        bool ok=smooth && compensated && bounded && unsynced && host;
        Debug.Log($"Squad timing smooth={smooth} step={longest:F3} error={error:F3} compensated={compensated} bounded={bounded} unsynced={unsynced} host={host} passed={ok}");
        return ok;
    }
}
