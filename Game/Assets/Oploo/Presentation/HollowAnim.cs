using UnityEngine;

// Moves one infected. Motion capture carries the walk, run and fall. On top of that sit the things
// the game decides: planted feet at the simulated speed, turning, reaching, attacks, hits, climbing
// and crawling. The hit zones are read back from the finished pose, so what you see is what you hit.
internal sealed partial class HollowAnim
{
    readonly Transform frame;
    readonly Transform[] bones;
    // The pose is made in these. Save hands it to the bones.
    readonly Joint body=new(null);
    internal readonly Joint[] j=new Joint[HollowMesh.Count];
    HollowMesh built;
    internal readonly HollowPose pose=new();
    readonly HollowPose other=new();
    internal HollowMesh look;
    int lastSlot=-1,lastStep;
    float lastYaw,turnRate,lastAge,pace,eating;
    HollowMotion clip,previous;
    float blend,collapse;
    readonly Quaternion[] upright=new Quaternion[HollowMesh.Count];
    Vector3 standingHips;
    public bool Stepped {get;private set;}

    const int Pelvis=HollowMesh.Pelvis,Waist=HollowMesh.Waist,Belly=HollowMesh.Belly,Chest=HollowMesh.Chest,
        Neck=HollowMesh.Neck,Head=HollowMesh.Head,Jaw=HollowMesh.Jaw,Collar=HollowMesh.Collar,Upper=HollowMesh.Upper,
        Fore=HollowMesh.Fore,Hand=HollowMesh.Hand,Thigh=HollowMesh.Thigh,Calf=HollowMesh.Calf,Foot=HollowMesh.Foot,
        Ball=HollowMesh.Ball,Side=HollowMesh.Side;

    public HollowAnim(Transform body,Transform[] joints,int[] parent)
    {
        frame=body;bones=joints;
        for(int i=0;i<j.Length;i++) j[i]=new Joint(parent[i]<0?this.body:j[parent[i]]);
    }

    void Build()
    {
        if(built==look) return;
        built=look;
        for(int i=0;i<j.Length;i++) j[i].localPosition=look.local[i];
    }
    // Takes over a pose that was made elsewhere.
    internal void Load()
    {
        Build();
        frame.GetPositionAndRotation(out var at,out var turn);
        body.Stand(at,turn,frame.lossyScale.y);
        for(int i=0;i<j.Length;i++) j[i].localRotation=bones[i].localRotation;
    }
    // For the tests: how far the engine's own joints are from the ones worked out here.
    internal float Drift()
    {
        float most=0;
        for(int i=0;i<j.Length;i++) most=Mathf.Max(most,(bones[i].position-j[i].position).magnitude+Quaternion.Angle(bones[i].rotation,j[i].rotation)*.01f);
        return most;
    }
    internal void Save()
    {
        bones[Pelvis].SetLocalPositionAndRotation(j[Pelvis].localPosition,j[Pelvis].localRotation);
        for(int i=1;i<j.Length;i++) bones[i].localRotation=j[i].localRotation;
    }

    static float Ease(float a,float b,float x)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
    static HollowMotion Gait(NightWatch.Walker e,int round)
    {
        var tempo=e.PaceAt(round);
        var set=HollowMotion.Of(tempo==NightWatch.Pace.Sprint?HollowMotion.Kind.Sprint:
            tempo==NightWatch.Pace.Jog?HollowMotion.Kind.Jog:HollowMotion.Kind.Walk);
        return set[(e.slot+e.slot/6)%set.Count];
    }
    // Metres travelled in one full stride. Short shuffles are stretched towards the simulated stride.
    static float Cycle(HollowMotion clip,HollowMesh look,NightWatch.Walker e,int round)=>
        Mathf.Clamp(6.2831853f/e.StepRate(round),clip.length*look.leg*.85f,clip.length*look.leg*1.5f);
    internal static float CycleOf(NightWatch.Walker e,HollowMesh look,int round)=>Cycle(Gait(e,round),look,e,round);

    void Rotate(int joint,Quaternion turn)=>j[joint].rotation=turn*j[joint].rotation;
    void Aim(int joint,Quaternion facing,float x,float y,float z,float weight)
    {
        if(weight>0) j[joint].rotation=Quaternion.Slerp(j[joint].rotation,facing*Quaternion.Euler(x,y,z),weight);
    }
    void Bend(int joint,float x,float y,float z,float weight)
    {
        if(weight>0) j[joint].localRotation=Quaternion.Slerp(j[joint].localRotation,Quaternion.Euler(x,y,z),weight);
    }

    public void Pose(NightWatch.Walker e,HollowMesh body_,int round,float distance)
    {
        look=body_;
        Build();
        float dt=Mathf.Clamp(Time.deltaTime,0,.066f),age=e.age,fall=e.fall;
        int slot=e.slot;
        bool alive=fall<=0;
        var flat=new Vector3(e.heading.x,0,e.heading.z);
        var face=Quaternion.LookRotation(flat.sqrMagnitude<1e-6f?Vector3.forward:flat);
        float yaw=Mathf.Atan2(flat.x,flat.z)*Mathf.Rad2Deg;
        var wanted=Gait(e,round);
        if(slot!=lastSlot || age<lastAge)
        {
            collapse=e.crawler?1:0;
            lastSlot=slot;lastYaw=yaw;turnRate=eating=climbing=0;pace=e.gait;
            clip=previous=wanted;blend=1;
        }
        lastAge=age;
        if(clip!=wanted){previous=clip;clip=wanted;blend=0;}
        blend=Mathf.MoveTowards(blend,1,dt*3);
        // Keep a little weight moving after a stop, but settle before the swipe.
        pace=Mathf.Lerp(pace,Mathf.Clamp01(e.gait),1-Mathf.Exp(-(e.swing>0?24:13)*dt));
        // The last bit never ends, and takes a second pose to blend with.
        if(Mathf.Abs(pace-Mathf.Clamp01(e.gait))<.002f) pace=Mathf.Clamp01(e.gait);
        float gait=pace;
        // Down on its haunches over the mussenvoer, one hand in the seeds and one at the mouth.
        eating=Mathf.MoveTowards(eating,alive && e.attack==NightWatch.Attack.Eat?1:0,dt*(alive?2.4f:6));
        float feast=Mathf.SmoothStep(0,1,eating);
        if(dt>0) turnRate=Mathf.Lerp(turnRate,Mathf.Clamp(Mathf.DeltaAngle(lastYaw,yaw)/dt,-170,170),1-Mathf.Exp(-9*dt));
        lastYaw=yaw;
        var tempo=e.PaceAt(round);
        float effort=tempo==NightWatch.Pace.Sprint?1:tempo==NightWatch.Pace.Jog?.5f:0;
        float side=slot%2==0?1:-1;

        // ---- Gait ----
        bool mirrored=slot/2%2==1;
        float cycle=Cycle(clip,look,e,round);
        float phase=e.travel/cycle+slot*.43f+(mirrored?.5f:0);
        int step=Mathf.FloorToInt(phase*2); // a heel lands every half stride
        Stepped=step>lastStep;
        lastStep=step;
        clip.Sample(phase,mirrored,pose);
        if(blend<1)
        {
            previous.Sample(phase,mirrored,other);
            pose.Toward(other,1-Mathf.SmoothStep(0,1,blend));
        }
        float stretch=cycle/(clip.length*look.leg);
        for(int i=0;i<2;i++) pose.foot[i].z*=stretch;
        // Long steps lower the hips, as they do for anyone in a hurry.
        pose.hips.y-=.055f*Mathf.Max(0,stretch-1);
        if(gait<1)
        {
            // Standing still: hold one moment of the walk, swaying, with both feet down.
            clip.Sample(slot*.37f+.035f*Mathf.Sin(age*.9f+slot),mirrored,other);
            other.hips=new(.018f*Mathf.Sin(age*1.1f+slot*1.3f),.965f+.006f*Mathf.Sin(age*2.1f+slot),0);
            for(int i=0;i<2;i++)
            {
                float s=i*2-1;
                other.foot[i]=new(s*.15f,0,s*side*.09f);
                other.turn[Foot+i*Side]=Quaternion.identity;
            }
            pose.Toward(other,1-gait);
        }
        pose.hips.y-=.40f*feast;
        pose.hips.z-=.16f*feast;

        // ---- Place the body ----
        float sink=Ease(1.25f,2,fall);
        float scale=frame.localScale.y;
        var origin=e.PoseOrigin;
        if(!e.crawler) Prepare(e,dt,alive,ref origin,ref face);
        else Drape(e,dt,alive,ref origin,ref face);
        float climb=climbs?Mathf.SmoothStep(0,1,climbing)*(1-Ease(.25f,.8f,fall)):0;
        bool grab=e.attack==NightWatch.Attack.Grab,rush=e.attack==NightWatch.Attack.Lunge,thrust=e.attack==NightWatch.Attack.Thrust;
        float hand=e.attack==NightWatch.Attack.Left?-1:e.attack==NightWatch.Attack.Right?1:side;
        // Strike lands with .45 left on the clock. Wind up before it, follow through after it.
        float hold=Mathf.Clamp01(e.swing/.13f)*Mathf.Clamp01((.84f-e.swing)/.30f)*(alive?1:0);
        float strike=Ease(0,1,(.62f-e.swing)/.17f),through=Ease(0,1,(.45f-e.swing)/.27f);
        float lunge=(thrust?.9f:rush?.30f:grab?.20f:.15f)*hold*strike*(1-.6f*through);
        float windup=hold*(1-strike);
        var at=origin+Vector3.down*(.6f*sink)
            +face*new Vector3(0,0,lunge*.35f-.05f*windup+(alive?0:effort*.45f*(1-Mathf.Exp(-4*fall))));
        frame.SetPositionAndRotation(at,face);
        body.Stand(at,face,scale);
        if(e.crawler && alive)
        {
            // Capture the last planted pose once. Brace with the hands before the hips land.
            if(collapse==0)
            {
                standingHips=j[Pelvis].localPosition;
                for(int i=0;i<j.Length;i++) upright[i]=j[i].localRotation;
            }
            collapse=Mathf.Min(1,collapse+dt/.54f);
            Crawl(e,face,age,hold,strike,through);
            if(collapse<1)
            {
                for(int i=0;i<j.Length;i++)
                {
                    float t=Ease(0,i==Upper || i==Upper+Side?.66f:1,collapse);
                    j[i].localRotation=Quaternion.Slerp(upright[i],j[i].localRotation,t);
                }
                j[Pelvis].localPosition=Vector3.Lerp(standingHips,j[Pelvis].localPosition,Ease(.08f,.94f,collapse));
            }
            Zones(e);
            Save();
            return;
        }
        collapse=0;
        if(!alive) Fall(e,fall);

        bool standing=alive || fall<.2f || climb>0;
        ClimbHips(climb,scale);
        for(int i=0;i<HollowMesh.Count;i++) j[i].localRotation=pose.turn[i];
        PlaceHips(Vector3.zero);

        if(alive)
        {
            // ---- Upper body, layered on the capture ----
            var right=face*Vector3.right;
            float lean=Mathf.Clamp(-turnRate/130,-1,1)*(5+6*effort)*gait;
            float hunch=2+2.5f*(slot/5%4)+5*effort*gait;
            // The left shoulder goes first when he carries the pitchfork.
            float twist=e.farmer?(24+8*windup-30*hold*strike*(1-.6f*through))*(1-feast):hand*(-24*windup+34*hold*strike*(1-.5f*through))*(grab || rush?0:1);
            float push=-9*windup+(grab?18:rush?26:15)*hold*strike;
            float bow=(hunch+push+(44+5*Mathf.Sin(age*4.4f+slot))*feast)/3;
            for(int k=Waist;k<=Chest;k++)
                Rotate(k,face*Quaternion.Euler(bow,twist/3,lean/3)*Quaternion.Inverse(face));

            // The skull steadies itself and looks where the body is going.
            float droop=slot%2==0?-1:1;
            float tilt=(slot%3==0?1:slot%3==1?-1:.5f)*(5+2.5f*(slot/4%4));
            float loll=Mathf.Sin(phase*3.1f+slot*1.7f)*3*gait;
            float near=1-Ease(1.2f,3.5f,distance);
            Aim(Neck,face,14+hunch,0,tilt*.4f+lean*.4f,.45f);
            Aim(Head,face,6+4*Mathf.Sin(age*.7f+slot)*(1-near)-8*hold*strike,droop*5*(1-near)+loll,
                tilt*(1-.5f*near)+lean*.5f,.8f);
            Aim(Head,face,30+9*Mathf.Sin(age*4.4f+slot),0,0,feast*.8f);
            ClimbTrunk(face,climb,side,age,slot);
            float snarl=.5f+.5f*Mathf.Sin(age*2.3f+slot*2);
            j[Jaw].localRotation=Quaternion.Euler(5+7*snarl+7*effort+22*hold*(1-through)+9*feast*(.5f+.5f*Mathf.Sin(age*13+slot)),0,2*Mathf.Sin(age*1.7f+slot));

            // ---- Arms ----
            float reach=near*(1-hold)*(1-feast);
            int style=(slot+slot/3)%3;
            for(int i=0;i<2;i++)
            {
                float s=i*2-1;
                int o=i*Side;
                if(e.runner && !e.farmer)
                    RunnerArm(i,face,phase,near,gait,hand,grab,rush,hold,strike,through);
                else
                {
                    bool raised=style==2 || style==1 && s==side;
                    float grope=(raised?.94f*Ease(0,.5f,effort):.12f*effort)*gait*(1-hold);
                    float beat=Mathf.Sin((phase+(i==0?.5f:0))*6.2831853f);
                    Aim(Upper+o,face,-58-15*beat+6*Mathf.Sin(age*2.1f+i*2+slot),0,s*14,grope);
                    Bend(Fore+o,-34+14*beat,0,0,grope);
                    // Reaching for someone close by.
                    Aim(Upper+o,face,-74+5*Mathf.Sin(age*2.4f+slot*1.1f+i*1.7f)-7*(style==i?1:0),-s*6,
                        s*(11+4*Mathf.Sin(age*3.1f+i)),reach*.9f);
                    Bend(Fore+o,-20+9*Mathf.Sin(age*2.7f+slot+i),0,0,reach*.9f);
                    Bend(Hand+o,-24+10*Mathf.Sin(age*3.7f+i*2+slot),0,0,Mathf.Max(reach,grope)*.8f);

                    float x,y,z,f,w;
                    if(grab)
                    {
                        x=Mathf.Lerp(-50,-92,strike)+through*26;z=s*Mathf.Lerp(58,7,strike);
                        y=-s*14*strike;f=Mathf.Lerp(-70,-14,strike)-through*62;w=Mathf.Lerp(-35,20,strike);
                    }
                    else if(rush)
                    {
                        x=Mathf.Lerp(28,s==hand?-104:-76,strike)+through*34;z=s*Mathf.Lerp(34,9,strike);
                        y=0;f=Mathf.Lerp(-88,-12,strike)-through*32;w=Mathf.Lerp(-30,24,strike);
                    }
                    else if(s==hand)
                    {
                        // Up and back over the shoulder, then raked down across the target.
                        x=Mathf.Lerp(Mathf.Lerp(-138,-82,strike),-26,through);
                        z=s*Mathf.Lerp(Mathf.Lerp(44,2,strike),-26,through);
                        y=-s*Mathf.Lerp(10,26,strike);
                        f=Mathf.Lerp(Mathf.Lerp(-96,-16,strike),-44,through);
                        w=Mathf.Lerp(-42,30,strike);
                    }
                    else
                    {
                        x=Mathf.Lerp(-58,-24,strike);z=s*Mathf.Lerp(18,34,strike);
                        y=0;f=Mathf.Lerp(-62,-78,strike);w=-15;
                    }
                    Aim(Upper+o,face,x,y,z,hold);
                    Bend(Fore+o,f,0,0,hold);
                    Bend(Hand+o,w,0,0,hold);
                }

                // From the ground to the mouth, left and right in turn.
                float bite=.5f+.5f*Mathf.Sin(age*4.4f+slot+i*Mathf.PI);
                bite=bite*bite*(3-2*bite);
                Aim(Upper+o,face,Mathf.Lerp(-38,-58,bite),-s*Mathf.Lerp(4,22,bite),s*Mathf.Lerp(6,16,bite),feast);
                Bend(Fore+o,Mathf.Lerp(-14,-128,bite),0,0,feast);
                Bend(Hand+o,Mathf.Lerp(24,-34,bite),0,0,feast);

                // Both fists of the farmer are on his fork.
                if(!e.farmer) ClimbArm(i,face,climb*(1-hold),side,age,slot,scale);
            }
            Flinch(e,face,right);
            if(e.farmer) Fork(face,age,phase,gait,hold,strike,through,feast,1);
        }
        else if(climb>0)
        {
            // Shot halfway: it lets go from the hold it had.
            ClimbTrunk(face,climb,side,age,slot);
            for(int i=0;i<2 && !e.farmer;i++) ClimbArm(i,face,climb,side,age,slot,scale);
        }
        if(!alive && e.farmer)
        {
            Fork(face,age,phase,gait,0,0,0,0,1-Ease(.05f,.35f,fall));
            // It ends up flat on the ground.
            var held=j[Hand+Side];
            var along=held.forward;
            held.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(along,new Vector3(along.x,0,along.z)),Ease(.2f,.8f,fall))*held.rotation;
        }

        // ---- Legs ----
        if(standing)
        {
            float planted=1-Ease(0,.2f,fall);
            for(int i=0;i<2;i++)
            {
                float s=i*2-1;
                var target=pose.foot[i]*look.leg;
                target.y+=look.ankle;
                // One foot steps into the blow.
                float into=hold*strike*(s==-hand?1:0);
                target.z+=into*.22f/scale-lunge*.35f/scale;
                target.y+=.06f*Mathf.Sin(Mathf.PI*into);
                Leg(i,target,planted*(1-climb));
                ClimbLeg(i,face,climb,side);
            }
        }
        if(alive) Zones(e);
        else RestOnFloor();
        Save();
    }

    // Bodies differ from the captured actor, so lift whatever part would sink into the ground.
    void RestOnFloor()
    {
        float low=0,floor=body.position.y,scale=body.size;
        void Keep(int joint,float thickness)=>low=Mathf.Min(low,j[joint].position.y-floor-thickness*scale);
        Keep(Pelvis,.085f);Keep(Chest,.09f);Keep(Head,.07f);
        for(int o=0;o<=Side;o+=Side)
        {
            Keep(Calf+o,.05f);Keep(Foot+o,.045f);Keep(Ball+o,.012f);Keep(Fore+o,.035f);Keep(Hand+o,.03f);
        }
        j[Pelvis].localPosition+=Vector3.down*(low/scale);
    }

    internal void PlaceHips(Vector3 extra)
    {
        var hips=pose.hips*look.leg;
        hips.y+=look.ankle;
        j[Pelvis].localPosition=hips+extra-j[Pelvis].localRotation*look.hips;
    }

    // Two-bone reach to an ankle position, keeping the captured knee direction and foot angle.
    internal void Leg(int i,Vector3 target,float weight)
    {
        if(weight<=0) return;
        Joint thigh=j[Thigh+i*Side],calf=j[Calf+i*Side],foot=j[Foot+i*Side],toes=j[Ball+i*Side];
        var sole=foot.rotation;
        // Raise the heel instead of pushing the toes through the ground.
        var toeDrop=Quaternion.Inverse(body.rotation)*(sole*toes.localPosition);
        target.y=Mathf.Max(target.y,look.ball*.75f-toeDrop.y);
        float up=body.size;
        Vector3 goal=body.TransformPoint(target),a=thigh.position,b=calf.position,c=foot.position;
        goal=Vector3.Lerp(c,goal,weight);
        float upper=(b-a).magnitude,lower=(c-b).magnitude;
        float reach=Mathf.Clamp((goal-a).magnitude,.25f*up,(upper+lower)*.999f);
        static float Corner(float adjacent,float next,float opposite)=>
            Mathf.Acos(Mathf.Clamp((adjacent*adjacent+next*next-opposite*opposite)/(2*adjacent*next),-1,1))*Mathf.Rad2Deg;
        var hinge=Vector3.Cross(c-a,b-a);
        // A straight leg has no knee direction. Bend it forward.
        var forward=-j[Pelvis].right;
        hinge=hinge.sqrMagnitude<4e-5f || Vector3.Dot(hinge,forward)<0?forward:hinge.normalized;
        float hip=Corner(upper,reach,lower)-Vector3.Angle(c-a,b-a);
        float knee=Corner(upper,lower,reach)-Vector3.Angle(a-b,c-b);
        thigh.rotation=Quaternion.AngleAxis(hip,hinge)*thigh.rotation;
        calf.rotation=Quaternion.AngleAxis(knee,hinge)*calf.rotation;
        thigh.rotation=Quaternion.FromToRotation(foot.position-a,goal-a)*thigh.rotation;
        foot.rotation=sole;
        // Toes stay on the ground while the heel lifts.
        float pitch=Mathf.Asin(Mathf.Clamp(-(sole*Vector3.forward).y,-1,1))*Mathf.Rad2Deg;
        toes.localRotation=Quaternion.Euler(-Mathf.Clamp(pitch,0,48)*Mathf.Clamp01(2-target.y/look.leg*7),0,0);
    }

    void Flinch(NightWatch.Walker e,Quaternion face,Vector3 right)
    {
        float since=Time.time-e.LastHitTime;
        if(e.LastHitTime<=0 || e.LastHitKilled || since<0 || since>=.36f) return;
        // Snaps away fast and recovers slowly.
        float amount=since<.07f?since/.07f:Mathf.Pow(1-(since-.07f)/.29f,1.6f);
        var from=Quaternion.Inverse(face)*(e.LastHitPoint-e.PoseOrigin);
        from.y=0;
        from=from.sqrMagnitude>4e-4f?from.normalized:Vector3.forward;
        // Pushed away from the shot, with a twist when it lands off centre.
        var axis=face*new Vector3(-from.z,0,from.x);
        var turn=Quaternion.AngleAxis((e.LastHitHead?14:20)*amount,axis)*Quaternion.AngleAxis(-24*from.x*amount,Vector3.up);
        Rotate(Belly,turn);
        if(e.LastHitHead) Rotate(Neck,Quaternion.AngleAxis(30*amount,axis));
        for(int i=0;i<2;i++) Rotate(Upper+i*Side,Quaternion.AngleAxis(12*amount,-axis));
    }

    // A single wrist path keeps the elbow outside when a sprint stops mid-swipe.
    void RunnerArm(int i,Quaternion face,float phase,float near,float gait,float hand,
        bool grab,bool rush,float hold,float strike,float through)
    {
        float s=i*2-1;
        int offset=i*Side;
        float length=look.local[Fore+offset].magnitude+look.local[Hand+offset].magnitude;
        float beat=s*Mathf.Sin(phase*2*Mathf.PI)*gait;
        float lead=s==hand?1:0;
        var stride=new Vector3(s*.23f,-.79f+.19f*gait+.19f*beat,.22f+.24f*gait+.31f*beat);
        var ready=new Vector3(s*.14f,-.34f+.12f*lead+.08f*beat,.73f+.10f*lead+.05f*beat);
        var wrist=Vector3.Lerp(stride,ready,near);
        Vector3 back,contact,finish;
        if(grab || rush)
        {
            back=new(s*.46f,-.31f,.42f);
            contact=new(-s*.09f,-.04f-.13f*(1-lead),.97f);
            finish=new(-s*.19f,-.44f,.67f);
        }
        else if(s==hand)
        {
            back=new(s*.46f,.34f,.44f);
            contact=new(-s*.24f,-.05f,.95f);
            finish=new(-s*.52f,-.52f,.47f);
        }
        else
        {
            back=new(-s*.10f,-.29f,.71f);
            contact=new(s*.35f,-.55f,.37f);
            finish=ready;
        }
        var swipe=Vector3.Lerp(Vector3.Lerp(back,contact,strike),finish,through);
        wrist=Vector3.Lerp(wrist,swipe,hold);
        var shoulder=j[Upper+offset].position;
        var goal=shoulder+face*(wrist*(length*body.size));
        var grip=face*Quaternion.Euler(-53-22*near-10*beat-16*hold*strike,-s*12,s*9);
        Hold(i,goal,grip,face,1);
    }

    // Both hands on the pitchfork, which is part of his right one: held along his side while he walks,
    // drawn back and thrust straight ahead with the left hand as a guide, and a staff to lean on when he eats.
    void Fork(Quaternion face,float age,float phase,float gait,float hold,float strike,float through,float feast,float weight)
    {
        if(weight<=0) return;
        float bob=Mathf.Sin(phase*12.566371f)*gait,sway=Mathf.Sin(phase*6.2831853f)*gait,breath=Mathf.Sin(age*1.7f);
        // Where the right fist is, which way the tines point, and how far ahead of it the left hand is.
        Vector3 grip=new(.36f+.01f*sway,.99f+.014f*bob+.006f*breath,.03f*sway),way=new(-.24f,.27f+.03f*breath+.05f*bob,1);
        float ahead=.41f,jab=strike*(1-through);
        var back=Vector3.Lerp(new(.35f,1.10f,-.13f),new(.23f,1.20f,.36f),jab);
        var aim=Vector3.Lerp(new(-.20f,.05f,1),new(-.13f,0,1),jab);
        grip=Vector3.Lerp(grip,back,hold);
        way=Vector3.Lerp(way,aim,hold);
        ahead=Mathf.Lerp(ahead,Mathf.Lerp(.38f,.13f,jab),hold);
        grip=Vector3.Lerp(grip,new(.38f,.78f,.26f),feast);
        way=Vector3.Lerp(way.normalized,new(.03f,1,.06f),feast);
        var shaft=(face*way).normalized;
        float size=body.size;
        var fist=body.position+face*grip*size;
        // Fingers down around it, or forwards around the upright staff.
        var right=Quaternion.LookRotation(shaft,face*Vector3.Lerp(Vector3.up,Vector3.back,feast));
        Hold(1,fist-right*new Vector3(-.042f,-.092f,0)*size,right,face,weight);
        // The left one carries it from below.
        var left=Quaternion.LookRotation(shaft,face*new Vector3(-.8f,.6f,0));
        Hold(0,fist+shaft*(ahead*size)-left*new Vector3(.042f,-.092f,0)*size,left,face,weight*(1-feast));
    }

    // Two-bone reach of an arm to a place and a direction for the hand.
    void Hold(int i,Vector3 goal,Quaternion grip,Quaternion face,float weight,bool braced=false)
    {
        if(weight<=0) return;
        float s=i*2-1,size=body.size;
        Joint upper=j[Upper+i*Side],fore=j[Fore+i*Side],hand=j[Hand+i*Side];
        var a=upper.position;
        float first=look.local[Fore+i*Side].magnitude*size,second=look.local[Hand+i*Side].magnitude*size;
        var line=goal-a;
        float reach=Mathf.Clamp(line.magnitude,.12f,(first+second)*.998f);
        line.Normalize();
        // Elbows hang down, a little out and back.
        var pole=face*(braced?new Vector3(s,0,-.8f):new Vector3(s*.7f,-1,-.45f));
        pole=(pole-line*Vector3.Dot(pole,line)).normalized;
        float along=(first*first-second*second+reach*reach)/(2*reach);
        var elbow=a+line*along+pole*Mathf.Sqrt(Mathf.Max(0,first*first-along*along));
        Quaternion Limb(Vector3 bone,Vector3 front)=>Quaternion.LookRotation(front-bone*Vector3.Dot(front,bone),-bone);
        var lower=(a+line*reach-elbow).normalized;
        // Turned from the pose it had, joint by joint, so that a falling body lets go smoothly.
        upper.rotation=Quaternion.Slerp(upper.rotation,Limb((elbow-a).normalized,-pole),weight);
        fore.rotation=Quaternion.Slerp(fore.rotation,Limb(lower,grip*Vector3.forward*.7f-pole*.6f),weight);
        hand.rotation=Quaternion.Slerp(hand.rotation,grip,weight);
    }

    void Fall(NightWatch.Walker e,float fall)
    {
        var falls=HollowMotion.Of(HollowMotion.Kind.Fall);
        // Shots from the front throw some of them back. The others crumple or spin.
        var chosen=falls[(e.slot*5+e.strikes)%falls.Count];
        chosen.Sample(fall/chosen.length,e.slot%2==1,other);
        pose.Toward(other,Ease(0,e.crawler?.5f:.22f,fall));
        if(e.crawler) pose.hips.y=Mathf.Min(pose.hips.y,Mathf.Lerp(.25f,.12f,fall*2));
    }

    float slide,hoist,tilt,haul;
    Vector3 slideWay;
    // On its belly over an edge: head up on the near side, head down on the far side.
    void Drape(NightWatch.Walker e,float dt,bool alive,ref Vector3 origin,ref Quaternion face)
    {
        float emerged=e.Emerged;
        var c=e.climb;
        haul=Mathf.MoveTowards(haul,alive && c.on?1:0,dt*5);
        if(alive && c.on)
        {
            if(c.along<0)
            {
                tilt=Mathf.MoveTowards(tilt,52*Mathf.Sin(Mathf.PI*Mathf.Max(c.along,-.9f)/.9f)*(1+.25f*c.along),dt*200);
                slide=hoist=0;
            }
            else
            {
                // Slides down over the edge head first, and draws the legs after it before it lies flat.
                slide=.5f*Ease(0,.5f,c.along);
                // Over the far side of the edge, which can be a third of a metre thick.
                float past=c.along+slide,drop=c.high-c.step,beyond=Mathf.Max(0,past-.16f);
                tilt=Mathf.Min(50*Ease(0,.35f,past),Mathf.Atan2(drop,beyond)*Mathf.Rad2Deg);
                float y=c.root.y+c.step+Mathf.Max(0,drop+.05f-beyond*Mathf.Tan(tilt*Mathf.Deg2Rad));
                hoist=(y-origin.y)*Ease(0,.15f,c.along);
                tilt*=1-Ease(1.25f,1.6f,past);
            }
            slideWay=c.way;
        }
        else
        {
            slide=Mathf.MoveTowards(slide,0,dt*.5f);
            hoist=Mathf.MoveTowards(hoist,0,dt*2);
            tilt=Mathf.MoveTowards(tilt,0,dt*150);
        }
        if(alive && !c.on && emerged<1)
        {
            slide=hoist=tilt=0;
            origin.y=e.PoseOrigin.y-Mathf.Min(0,e.gateLift)-1.1f*(1-emerged);
            face*=Quaternion.Euler(-62*(1-Ease(.45f,1,emerged)),0,0);
            return;
        }
        origin+=slideWay*slide+Vector3.up*hoist;
        face*=Quaternion.Euler(tilt,0,0);
    }

    // On its belly, pulling itself along by the arms with the legs dragging behind.
    void Crawl(NightWatch.Walker e,Quaternion face,float age,float hold,float strike,float through)
    {
        for(int i=0;i<HollowMesh.Count;i++) j[i].localRotation=Quaternion.identity;
        Stepped=false;
        float beat=e.PullPhase,pull=Mathf.Sin(beat),drive=pace*(1-hold);
        float lean=e.MissingCalf(0)?1:e.MissingCalf(1)?-1:0;
        float breath=Mathf.Sin(age*2.7f+e.slot);
        float roll=lean*9+pull*6*drive;
        pose.hips=new(.033f*pull*drive,.085f+.009f*breath,-.42f+.025f*Mathf.Sin(2*beat)*drive);
        j[Pelvis].localRotation=Quaternion.Euler(82,5*pull*drive,roll);
        PlaceHips(Vector3.zero);
        for(int k=Waist;k<=Chest;k++)
            j[k].localRotation=Quaternion.Euler(-9-4*hold*strike-breath,3*pull*drive,-roll*.38f);
        j[Neck].localRotation=Quaternion.Euler(-20,0,0);
        Aim(Head,face,-4,5*Mathf.Sin(age*1.3f),roll*.6f+5*breath,1);
        j[Jaw].localRotation=Quaternion.Euler(10+8*Mathf.Sin(age*2.3f)+16*hold,0,0);
        for(int i=0;i<2;i++)
        {
            int o=i*Side;
            float s=i*2-1;
            // Each hand recovers above the ground, then stays planted during the pull.
            float phase=Mathf.Repeat(beat/(2*Mathf.PI)+i*.5f,1);
            float lift=Mathf.Sin(Mathf.PI*Mathf.Clamp01(phase/.4f))*drive;
            float reach=phase<.4f?Ease(0,.4f,phase):1-(phase-.4f)/.6f;
            var palm=new Vector3(s*(.29f+.045f*lift),.058f+.12f*lift,.25f+(reach-.5f)*.48f*drive);
            var goal=body.TransformPoint(palm);
            if(e.climb.on)
            {
                // Hauls itself up by the edge, and reaches for the floor once the chest is across.
                var c=e.climb;
                goal=Vector3.Lerp(goal,c.root+Vector3.up*(c.high+.06f)-c.way*c.along+face*new Vector3(s*.25f,0,0),
                    haul*Ease(-.95f,-.7f,c.along)*(1-Ease(-.05f,.25f,c.along)));
            }
            Hold(i,goal,face*Quaternion.Euler(-75,s*13,0),face,1,true);
            float blow=hold*(i==(e.attack==NightWatch.Attack.Left?0:1)?1:0);
            Aim(Upper+o,face,Mathf.Lerp(-150,-84,strike)+20*through,0,s*6,blow);
            Bend(Fore+o,Mathf.Lerp(-70,-8,strike),0,0,blow);

            // The hips lead, with a delayed sideways skid at the ankles. One knee
            // trails farther out and stays more flexed on the injured side.
            bool bent=i==(e.slot/3)%2;
            float drag=Mathf.Sin(beat-.95f)*drive;
            float spread=(bent?21:8)+s*drag*4;
            Aim(Thigh+o,face,80,s*(-spread),0,1);
            Aim(Calf+o,face,90+(bent?6:1),s*(bent?10:4)+drag*5,0,1);
            Aim(Foot+o,face,159,s*18,s*24,1);
        }
    }

    // ---- What a bullet can hit: the visible head, trunk and limbs ----
    void Zones(NightWatch.Walker e)
    {
        e.pose??=new NightWatch.Segment[11];
        e.poseCrawl=e.crawler;
        int part=0;
        void Bone(Vector3 a,Vector3 b,float radius,NightWatch.ZoneHit zone)
        {
            e.pose[part++]=new NightWatch.Segment{a=a-e.PoseOrigin,b=b-e.PoseOrigin,radius=radius,zone=zone};
        }
        Bone(j[Head].TransformPoint(0,.022f,.028f),j[Head].TransformPoint(0,.082f,.018f),.125f,NightWatch.ZoneHit.Head);
        Bone(j[Waist].position,j[Chest].TransformPoint(0,.09f,.01f),.185f,NightWatch.ZoneHit.Torso);
        Bone(j[Thigh].position,j[Thigh+Side].position,.144f,NightWatch.ZoneHit.Torso);
        for(int i=0;i<2;i++)
        {
            int o=i*Side;
            Bone(j[Upper+o].position,j[Fore+o].position,.083f,NightWatch.ZoneHit.Arm);
            Bone(j[Fore+o].position,j[Hand+o].TransformPoint(0,-.09f,0),.072f,NightWatch.ZoneHit.Arm);
            Bone(j[Thigh+o].position,j[Calf+o].position,.11f,NightWatch.ZoneHit.Leg);
            if(e.MissingCalf(i)) e.pose[part++]=default;
            else Bone(j[Calf+o].position,j[Foot+o].position,.091f,NightWatch.ZoneHit.Leg);
        }
    }
}
