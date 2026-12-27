using UnityEngine;

// How the hell mussen fly. They circle above a player, fold their wings and dive at the chest,
// strike once and climb away again. Under a roof they cannot dive, so they land outside and come
// in low along the walkers' paths. In the air `position` is the body itself; on the way in it is
// the ground below and `gateLift` the height above it, as with any other walker.
public sealed partial class NightWatch
{
    internal enum Wing { Circle, Stoop, Dive, Climb, Land, Feed, Low }
    // Height of the body when it flies through a house, and when it stands on its legs.
    internal const float SparrowHover=.95f,SparrowStand=.42f;
    // The screech and the folding of the wings before a dive: the moment to look up.
    const float StoopTime=.5f;
    // A strike lands within this distance of the chest.
    const float TalonReach=1.2f;
    // How long a low bird stays this near its prey without striking.
    const float LowPatience=6,LowRange=5;
    // Two of them never dive at the same instant.
    float diveGap;

    public sealed partial class Walker
    {
        internal Wing wing;
        internal NightWatch nestOwner;
        internal float departing;
        internal NightWatch prey;
        // Metres a second. The view and the bullets read it; a guest works it out from the snapshots.
        internal Vector3 velocity;
        internal float wingTime,waited,roofed,look,snag,held;
        internal Vector3 perch,trail;
        public bool Airborne=>sparrow && wing!=Wing.Low;
        // Beak first.
        public Vector3 Way=>velocity.sqrMagnitude>4?velocity.normalized:Flat;
        // How far the wings are folded, sent along with each snapshot.
        public bool Tucked=>sparrow && vault>.5f;
        internal bool turned;
        internal int Side=>(slot&1)==0==turned?-1:1;
    }

    static float DiveSpeed(int round)=>Mathf.Min(17,12+.35f*round);
    // Seconds between two dives of the same bird.
    static float DiveRest(int slot)=>1.7f+.45f*(slot%4);

    // They come out of the clouds, all around the player.
    void LaunchSparrow(Vector3 player,int health)
    {
        float turn=serial*137.5f;
        var from=Quaternion.Euler(0,turn,0)*Vector3.forward;
        active.Add(new Walker{position=player+from*24+Vector3.up*(21+serial%3*2),sparrow=true,runner=true,level=Level,
            hp=Toughness(health),slot=serial++,heading=-from,velocity=-from*8+Vector3.down*3,gait=1,wingTime=.8f});
    }

    // The nearest player on their feet. Once a bird has chosen, it stays with that one until the dive is over.
    NightWatch Prey(Walker w,out Vector3 feet)
    {
        feet=lastPlayer;
        if(squad==null) return this;
        NightWatch chosen=null;
        float best=float.MaxValue;
        bool busy=w.wing==Wing.Stoop || w.wing==Wing.Dive;
        foreach(var m in squad)
        {
            if(m.survivor.Down || w.nestOwner!=null && m.survivor!=w.nestOwner) continue;
            float d=(m.position-w.position).sqrMagnitude-(m.survivor==w.prey?busy?1e6f:30:0);
            if(d>=best) continue;
            best=d;chosen=m.survivor;feet=m.position;
        }
        w.prey=chosen;
        return chosen??this;
    }

    // Under a roof there is no way down from the sky, not even at an angle.
    static bool Roofed(Vector3 feet)
    {
        var from=feet+Vector3.up;
        for(int i=0;i<5;i++)
        {
            var way=i==0?Vector3.up:Quaternion.Euler(-55,i*90+45,0)*Vector3.forward;
            if(!Physics.Raycast(from,way,30,1,QueryTriggerInteraction.Ignore)) return false;
        }
        return true;
    }
    static bool Clear(Vector3 from,Vector3 to,float radius)
    {
        var d=to-from;
        float length=d.magnitude;
        return length<.01f || !Physics.SphereCast(from,radius,d/length,out _,length,1,QueryTriggerInteraction.Ignore);
    }

    // Over a wall or a roof in the way, or round it when it is too high.
    static Vector3 Avoid(Walker w,Vector3 want)
    {
        float speed=want.magnitude;
        if(speed<.5f || !Physics.SphereCast(w.position,.45f,want/speed,out var hit,4.5f,1,QueryTriggerInteraction.Ignore)) return want;
        float near=1-hit.distance/4.5f;
        want=Vector3.Lerp(want,Vector3.ProjectOnPlane(want,hit.normal),near)+hit.normal*(3*near);
        want.y=Mathf.Max(want.y,2+6*near);
        return want;
    }

    static bool NearMill(Vector3 p)
    {
        var offset=p-MillPoint(0,0,0);
        return offset.x*offset.x+offset.z*offset.z<36;
    }

    // Keep sweeping near the mill even when the ordinary stuck timer would let a bird slip through.
    static void Glide(Walker w,Vector3 want,float grip,float dt)
    {
        w.velocity=Vector3.MoveTowards(w.velocity,want,grip*dt);
        float speed=w.velocity.magnitude;
        if(speed<1e-3f) return;
        if((w.snag<1.5f || NearMill(w.position)) && Physics.SphereCast(w.position,.35f,w.velocity/speed,out var hit,speed*dt+.03f,1,QueryTriggerInteraction.Ignore))
        {
            w.velocity=Vector3.ProjectOnPlane(w.velocity,hit.normal)+hit.normal*.6f;
            w.snag+=dt;
        }
        else w.snag=w.snag>=1.5f && w.snag<2.3f?w.snag+dt:Mathf.Max(0,w.snag>=2.3f?0:w.snag-dt*.5f);
        w.position+=w.velocity*dt;
        w.position.y=Mathf.Max(w.position.y,.08f+.35f);
        w.travel+=speed*dt;
        var flat=new Vector3(w.velocity.x,0,w.velocity.z);
        if(flat.sqrMagnitude>1) w.heading=Vector3.RotateTowards(w.heading,flat.normalized,dt*7,1);
    }

    // One tick for a bird in the air.
    void Soar(Walker w,float dt)
    {
        var victim=Prey(w,out var feet);
        bool feed=LureActive;
        if(feed) feet=DecoyPosition;
        else if(w.attack==Attack.Eat) w.attack=Attack.Lunge;
        w.look-=dt;
        if(w.look<=0)
        {
            w.look=.25f;
            w.roofed=Roofed(feet)?w.roofed+.25f:0;
        }
        if(w.stagger>0)
        {
            // Hit in the air: it loses speed and height.
            Glide(w,w.velocity*.2f+Vector3.down*2,30,dt);
            w.gait=1;
            w.vault=Mathf.MoveTowards(w.vault,0,dt*5);
            return;
        }
        if(w.wing!=Wing.Dive) w.swing=Mathf.Max(0,Mathf.Min(w.swing,.45f)-dt*.88f);
        w.vault=Mathf.MoveTowards(w.vault,w.wing==Wing.Dive && (feet-w.position).sqrMagnitude>16?1:w.wing==Wing.Stoop?.3f:0,dt*6);
        if(feed && w.roofed<=0 && w.wing!=Wing.Feed) w.wing=Wing.Feed;
        if(!feed && w.wing==Wing.Feed) Away(w);
        var chest=feet+Vector3.up*.95f;
        switch(w.wing)
        {
            case Wing.Circle: Circle(w,victim,feet,chest,feed,dt); break;
            case Wing.Stoop:
            {
                Glide(w,w.velocity*.4f+Vector3.up*1.5f,18,dt);
                w.gait=1;
                var to=chest-w.position;to.y=0;
                if(to.sqrMagnitude>.01f) w.heading=Vector3.RotateTowards(w.heading,to.normalized,dt*9,1);
                if((w.wingTime-=dt)>0) break;
                w.wing=Wing.Dive;
                w.wingTime=2.6f;
                w.velocity=(chest-w.position).normalized*6;
                break;
            }
            case Wing.Dive: Dive(w,victim,chest,dt); break;
            case Wing.Climb:
            {
                Glide(w,Avoid(w,w.Flat*6.5f+Vector3.up*6.5f),26,dt);
                w.gait=1;
                if((w.wingTime-=dt)>0 && w.position.y<feet.y+6) break;
                w.wing=Wing.Circle;
                w.waited=0;
                w.wingTime=DiveRest(w.slot);
                break;
            }
            case Wing.Land:
            {
                var to=w.perch+Vector3.up*SparrowHover-w.position;
                w.gait=1;
                Glide(w,Vector3.ClampMagnitude(to*3,8),24,dt);
                if(to.sqrMagnitude<.16f){Settle(w);break;}
                if((w.wingTime-=dt)<=0) Away(w);
                break;
            }
            case Wing.Feed: Feed(w,dt); break;
        }
    }

    void Circle(Walker w,NightWatch victim,Vector3 feet,Vector3 chest,bool feed,float dt)
    {
        var radial=new Vector3(w.position.x-feet.x,0,w.position.z-feet.z);
        float far=radial.magnitude;
        radial=far>.1f?radial/far:Vector3.forward;
        w.waited=far<20?w.waited+dt:0;
        // Between high houses only the sky right overhead gives a clear dive, so the circle narrows.
        // Over a roof it stays wide, because the way in is somewhere around the house.
        bool enter=w.roofed>1 || w.waited>10;
        float ring=Mathf.Lerp(9.5f+w.slot%3*1.2f,3.8f,enter?0:(w.waited-4)/3),height=feet.y+7+w.slot%3*.9f;
        // Sparrows bound: a burst of wingbeats up, then a short glide down.
        float bound=Mathf.Sin(w.age*3.1f+w.slot*1.9f);
        var want=Vector3.Cross(Vector3.up,radial)*(w.Side*7.5f)+radial*Mathf.Clamp((ring-far)*1.3f,-9,5)+
            Vector3.up*(Mathf.Clamp((height-w.position.y)*1.4f,-6,6)+bound*1.6f);
        w.gait=Mathf.MoveTowards(w.gait,bound>-.45f?1:0,dt*7);
        Glide(w,Avoid(w,want),20,dt);
        // A tower in the way: turn round and circle the other way.
        w.held=new Vector2(w.velocity.x,w.velocity.z).magnitude<3?w.held+dt:0;
        if(w.held>.7f){w.turned=!w.turned;w.held=0;}
        w.wingTime-=dt;
        if(enter)
        {
            // Nobody to dive at: look for a way in at ground level.
            var below=new Vector3(w.position.x,.08f,w.position.z);
            if(!paths.Nearest(below,out var way) || !Clear(w.position,way+Vector3.up*SparrowHover,.4f)) return;
            w.perch=way;
            w.wing=Wing.Land;
            w.wingTime=4;
            return;
        }
        if(feed || w.wingTime>0 || diveGap>0 || far>16 || w.position.y<chest.y+3 || victim.Down || w.roofed>0 || !Clear(w.position,chest,.3f)) return;
        w.wing=Wing.Stoop;
        w.wingTime=StoopTime;
        diveGap=.9f/Mathf.Max(1,Players);
    }

    void Dive(Walker w,NightWatch victim,Vector3 chest,float dt)
    {
        var to=chest-w.position;
        float distance=to.magnitude;
        w.gait=distance<4?1:0;
        // It steers while it falls, but not sharply: a step aside at the right moment is enough.
        float speed=DiveSpeed(Round);
        Glide(w,to/Mathf.Max(.01f,distance)*speed,distance<5?9:34,dt);
        if(w.swing<=0 && distance<speed*.42f)
        {
            w.attack=Attack.Lunge;
            w.strikes++;
            w.swing=.84f;
        }
        if(w.swing>0) w.swing=Mathf.Max(.46f,w.swing-dt*.88f);
        to=chest-w.position;
        bool past=Vector3.Dot(to,w.velocity)<0 && distance<4;
        if(to.magnitude<TalonReach && w.swing>0 && w.swing<.64f)
        {
            if(victim.Hurt<=0 && !victim.Down && !victim.Rules.Health && !Physics.Linecast(w.position,chest,1,QueryTriggerInteraction.Ignore))
                victim.StrikePlayer(Strength(SparrowSwipe));
            past=true;
            // Off the player with a kick, past the head and up.
            to.y=0;
            var aside=Vector3.Cross(Vector3.up,to.sqrMagnitude>.01f?to.normalized:w.Flat)*w.Side;
            w.velocity=w.velocity*.15f+aside*5+Vector3.up*4;
            w.heading=(w.Flat*.6f+aside).normalized;
        }
        if(past || (w.wingTime-=dt)<=0 || victim.Down || w.snag>.25f) Away(w);
    }

    static void Away(Walker w)
    {
        w.wing=Wing.Climb;
        w.wingTime=2.4f;
        w.waited=w.roofed=0;
        if(w.attack==Attack.Eat) w.attack=Attack.Lunge;
    }
    // From the air onto the walkers' paths, and back.
    static void Settle(Walker w)
    {
        w.wing=Wing.Low;
        w.wingTime=3;
        w.gateLift=w.position.y-w.perch.y;
        w.position=w.trail=w.perch;
        w.waited=w.roofed=w.swing=w.vault=0;
        w.stalled=w.stuck=w.trapped=w.bypassTime=0;
    }
    static void TakeOff(Walker w)
    {
        w.position.y+=w.gateLift;
        w.gateLift=0;
        Away(w);
    }

    // Before the walkers' own step: keeps a low bird at its height, and lets it climb once its prey is outside.
    bool FlyLow(Walker w,float dt)
    {
        bool eating=w.attack==Attack.Eat && LureActive;
        w.gateLift=Mathf.MoveTowards(w.gateLift,eating?SparrowStand:SparrowHover,dt*2.4f);
        w.velocity=Vector3.Lerp(w.velocity,(w.position-w.trail)/Mathf.Max(dt,1e-4f),1-Mathf.Exp(-12*dt));
        w.trail=w.position;
        // Close to its prey without getting a strike in, for whatever reason: up, and in again by another way.
        if(w.swing>0 || eating || w.stagger>0) w.waited=0;
        else if((w.waited+=dt)>LowPatience)
        {
            w.turned=!w.turned;
            if(NearMill(w.position) && !Clear(w.PoseOrigin,w.PoseOrigin+Vector3.up*3,.35f))
            {
                w.waited=0;
                return false;
            }
            TakeOff(w);
            return true;
        }
        if(w.stagger>0 || w.swing>0 || (w.wingTime-=dt)>0) return false;
        w.wingTime=.5f;
        Prey(w,out var feet);
        if(LureActive) feet=DecoyPosition;
        // On its way in from afar it may take its time.
        if((feet-w.position).sqrMagnitude>LowRange*LowRange) w.waited=0;
        if(eating || Roofed(feet) || Physics.Raycast(w.PoseOrigin,Vector3.up,9,1,QueryTriggerInteraction.Ignore)) return false;
        TakeOff(w);
        return true;
    }

    // ---- mussenvoer ----
    // Down to a place at the edge of the seeds, on its feet, pecking until they are gone.
    void Feed(Walker w,float dt)
    {
        var seeds=DecoyPosition;
        float turn=w.slot*2.399963f;
        var spot=new Vector3(seeds.x+Mathf.Cos(turn)*.85f,seeds.y-.07f+SparrowStand,seeds.z+Mathf.Sin(turn)*.85f);
        var to=spot-w.position;
        float across=new Vector2(to.x,to.z).magnitude;
        if(w.attack==Attack.Eat || to.sqrMagnitude<.03f)
        {
            w.attack=Attack.Eat;
            w.velocity=Vector3.zero;
            w.gait=0;
            w.position=Vector3.MoveTowards(w.position,spot,dt);
            Nibble(w,seeds,dt);
            return;
        }
        to.y+=Mathf.Min(6,Mathf.Max(0,across-.6f)*.8f);
        var want=Vector3.ClampMagnitude(to*3.2f,9);
        Glide(w,across>2.5f?Avoid(w,want):want,24,dt);
        w.gait=1;
    }
    // Everyone who eats turns to the seeds and makes the pile smaller.
    void Nibble(Walker w,Vector3 seeds,float dt)
    {
        w.attack=Attack.Eat;
        w.swing=0;
        Signal.eaten=true;
        var to=seeds-w.position;to.y=0;
        if(to.sqrMagnitude>.01f) w.heading=Vector3.RotateTowards(w.heading,to.normalized,dt*7,1);
    }

    // A dead bird falls out of the sky with the speed it had.
    static void Tumble(Walker e)
    {
        if(!e.sparrow || e.fling!=Vector3.zero || e.floor!=0) return;
        Unhook(e);
        e.fling=Vector3.ClampMagnitude(e.velocity,11)*.6f+Vector3.up*.8f;
    }
    // Gives a body one plain position, and the ground it comes down on when nothing else is in the way.
    static void Unhook(Walker e)
    {
        e.floor=e.gateLift>.01f?e.position.y:.08f;
        e.position.y+=e.gateLift;
        e.gateLift=0;
    }
    static float BodyLife(Walker e)=>e.sparrow?3:2;
}
