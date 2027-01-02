using UnityEngine;

// Weight for the player: speed that builds up and runs out, a jump that forgives a late or early
// press, and a head that follows the feet, the gun and the blows. The head only tilts, lifts and
// widens the view. The middle of the screen stays where the bullets go.
public partial class VillageWalk
{
    // Metres per second, per second. Walking is at speed within a tenth of a second.
    const float WalkPush=52,RunPush=37,Brake=65,TurnBack=85,AirPush=15;
    // A jump counts this long after the last step on the ground, and this long before landing.
    const float LateJump=.09f,EarlyJump=.13f;
    Vector3 stride;
    float jumpAt=-9,groundAt=-9;

    internal static Vector3 Ease(Vector3 speed,Vector3 goal,bool grounded,float dt)
    {
        // Letting go or turning back bites harder than setting off.
        float push=!grounded?AirPush:goal==Vector3.zero?Brake:goal.sqrMagnitude>25?RunPush:WalkPush;
        float against=-Vector3.Dot(speed,goal);
        if(grounded && against>0)
        {
            // Only until the old way is gone, however long the frame.
            var change=goal-speed;
            float turned=against*change.magnitude/(TurnBack*Vector3.Dot(change,goal));
            if(turned>=dt) return Vector3.MoveTowards(speed,goal,TurnBack*dt);
            speed=Vector3.MoveTowards(speed,goal,TurnBack*turned);
            dt-=turned;
        }
        return Vector3.MoveTowards(speed,goal,push*dt);
    }
    // The distance of this frame on the way to that speed, the same at every frame rate.
    Vector3 Glide(Vector3 goal,float dt)
    {
        var before=stride;
        stride=Ease(stride,goal,Time.time-groundAt<.1f,dt);
        return (before+stride)*(.5f*dt);
    }
    void StandStill()
    {
        stride=Vector3.zero;
        jumpAt=groundAt=-9;
        HoldStill();
    }
    void HoldStill()
    {
        lastEye=transform.position;
        lift=dip=dipSpeed=roll=rollSpeed=wide=wideSpeed=lean=treading=0;
        feltShots=-1;
    }
    void Jumping(bool pressed)
    {
        float now=Time.time;
        if(pressed) jumpAt=now;
        if(body.isGrounded && fallSpeed>=0) groundAt=now;
        if(watch.Down || watch.Waiting || low || now-jumpAt>EarlyJump || now-groundAt>LateJump) return;
        fallSpeed=-4.5f;
        jumpAt=groundAt=-9;
    }

    // ---- the head

    Vector3 lastEye;
    float lift,dip,dipSpeed,stepPhase,treading,lean;
    Vector2 shownKick;
    // Tilt in degrees and how much wider the lens is, each on a spring.
    float roll,rollSpeed,wide,wideSpeed;
    int feltShots=-1;
    float feltKnife;
    bool Steady=>!On(Pref.Motion);

    static void Swing(ref float x,ref float v,float w,float damping,float dt)
    {
        int n=Mathf.CeilToInt(dt/.008f);
        float step=dt/Mathf.Max(1,n);
        for(;n>0;n--)
        {
            v+=(-w*w*x-2*damping*w*v)*step;
            x+=v*step;
        }
    }
    // How hard the view tilts and widens for one shot, by what the gun does in the hands.
    void FeelShot()
    {
        float weight=Mathf.InverseLerp(1.5f,8,WatchView.Heft(watch.GunSlot));
        float calm=1-.35f*AimBlend;
        float side=(watch.Shots&1)==0?1:-1;
        rollSpeed+=side*Mathf.Lerp(7,44,weight)*calm*Random.Range(.7f,1.2f);
        wideSpeed+=Mathf.Lerp(14,90,weight)*calm;
    }
    // A blow from `from` tips the head away from it.
    void FeelBlow(Vector3 from,float strength)
    {
        float side=Mathf.Clamp(transform.InverseTransformPoint(from).x,-1,1);
        if(Mathf.Abs(side)<.25f) side=Random.value<.5f?-.5f:.5f;
        rollSpeed+=side*55*strength;
        dipSpeed-=.5f*strength;
    }
    // `offset` is in metres in the world, `tilt` in degrees round the line of sight.
    void Head(float dt,out Vector3 offset,out float tilt)
    {
        var at=transform.position;
        var moved=at-lastEye;
        lastEye=at;
        bool grounded=fallSpeed==0;
        if(moved.sqrMagnitude>1.5f) moved=Vector3.zero;
        // A kerb or a step is taken by the knees instead of in one frame.
        float slope=2.2f*dt,pop=Mathf.Abs(moved.y)-slope;
        if(grounded && !riding && pop>0) lift=Mathf.Clamp(lift-Mathf.Sign(moved.y)*pop,-.13f,.13f);
        lift*=Mathf.Exp(-15*dt);
        Swing(ref dip,ref dipSpeed,15,.8f,dt);
        dip=Mathf.Clamp(dip,-.16f,.05f);

        moved.y=0;
        float pace=riding || dt<=0?0:moved.magnitude/dt;
        bool sprint=pace>4.8f;
        treading=Mathf.MoveTowards(treading,grounded?Mathf.InverseLerp(.4f,3.4f,pace):0,dt*6);
        // Twice as long a step at a run, so the head does not rattle.
        stepPhase=Mathf.Repeat(stepPhase+(riding?0:moved.magnitude)/(sprint?1.95f:1.05f),2);
        float bob=treading*(1-.85f*AimBlend)*(low?.6f:1);
        float up=Mathf.Cos(stepPhase*2*Mathf.PI)*(sprint?.021f:.010f)*bob;
        float across=Mathf.Sin(stepPhase*Mathf.PI)*(sprint?.014f:.006f)*bob;

        float aside=dt>0 && !riding?Vector3.Dot(moved,transform.right)/dt:0;
        lean=Mathf.Lerp(lean,-Mathf.Clamp(aside/7,-1,1)*1.5f*(1-.7f*AimBlend),1-Mathf.Exp(-9*dt));
        Swing(ref roll,ref rollSpeed,20,.55f,dt);
        Swing(ref wide,ref wideSpeed,24,.75f,dt);
        roll=Mathf.Clamp(roll,-3.5f,3.5f);

        if(feltShots>=0 && watch.Shots>feltShots) FeelShot();
        feltShots=watch.Shots;
        // The knife lands with a jolt.
        if(watch.MeleeTime>0 && watch.Hit>feltKnife) rollSpeed-=34;
        feltKnife=watch.Hit;

        // Recoil arrives in steps of a tick, or of a snapshot online. The eye follows within a frame or two.
        shownKick=Vector2.Lerp(shownKick,watch.Kick,1-Mathf.Exp(-60*dt));
        bool steady=Steady;
        offset=Vector3.up*(steady?lift:lift+dip+up)+transform.right*(steady?0:across);
        tilt=steady?0:lean+roll;
    }

    // ---- other players, whose places arrive in steps

    // A spring keeps their speed even between two messages, where a plain blend slows down and catches up.
    static void Follow(OplooParty.Member p,Transform t,Vector3 from,Vector3 to,float dt)
    {
        if(dt<=0) return;
        if((to-from).sqrMagnitude>20){p.drift=Vector3.zero;t.position=to;return;}
        t.position=Vector3.SmoothDamp(from,to,ref p.drift,.06f,Mathf.Infinity,dt);
    }
    static void Turn(OplooParty.Member p,Transform t,float dt)
    {
        if(dt<=0) return;
        t.rotation=Quaternion.Euler(0,Mathf.SmoothDampAngle(t.eulerAngles.y,p.yaw,ref p.spin,.045f,Mathf.Infinity,dt),0);
    }
    static Quaternion Gaze(OplooParty.Member p)=>Quaternion.Euler(p.rig.Tilt,p.model.eulerAngles.y,0);

    // ---- the check

    static bool VerifyFootwork()
    {
        bool all=true;
        float still=0,away=0;
        foreach(int hz in new[]{30,60,144})
        {
            float dt=1f/hz;
            var speed=Vector3.zero;
            var place=Vector3.zero;
            float quick=-1,halt=-1;
            void Run(Vector3 goal,float seconds,System.Func<float,bool> note)
            {
                for(int i=1;i<=Mathf.RoundToInt(seconds*hz);i++)
                {
                    var before=speed;
                    speed=Ease(speed,goal,true,dt);
                    place+=(before+speed)*(.5f*dt);
                    if(note(i*dt)) note=_=>false;
                }
            }
            Run(Vector3.forward*3.6f,1,t=>{if(speed.z<3.59f) return false;quick=t;return true;});
            float walked=place.z;
            Run(Vector3.zero,1,t=>{if(speed.z>.01f) return false;halt=t;return true;});
            float slid=place.z-walked;
            // A turn on the spot at a run.
            speed=Vector3.forward*7;place=Vector3.zero;
            Run(Vector3.back*7,1,_=>false);
            if(hz==30){still=walked;away=place.z;}
            bool ok=quick>0 && quick<=.14f && halt>0 && halt<=.11f && slid<.2f && walked>3.35f &&
                Mathf.Abs(walked-still)<.05f && Mathf.Abs(place.z-away)<.12f;
            Debug.Log($"Footwork {hz}Hz toWalk={quick:F3}s stop={halt:F3}s slide={slid:F3}m second={walked:F3}m turn={place.z:F3}m passed={ok}");
            all&=ok;
        }
        float x=0,v=20,most=0;
        for(int i=0;i<144;i++){Swing(ref x,ref v,20,.55f,1f/144);most=Mathf.Max(most,Mathf.Abs(x));}
        bool settles=most>.2f && most<1 && Mathf.Abs(x)<.01f;
        Debug.Log($"Footwork view swing={most:F2} rest={x:F4} passed={settles}");
        return all && settles;
    }
}
