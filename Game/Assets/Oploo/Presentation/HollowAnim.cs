using UnityEngine;

// Procedural zombie animation for Hollow: foot-planted gait driven by ground speed with
// two-bone leg IK, upper-body life, telegraphed swipe, hit flinch and a two-stage collapse.
// Pure struct math per frame, no managed allocations and no physics.
internal sealed class HollowAnim
{
    const float L1=.394f,L2=.483f,LegReach=.873f;
    const float Deg=Mathf.Rad2Deg;
    readonly Transform body,spine,head,jaw;
    readonly Transform[] thigh,shin,arm,fore,ankles,wrists;
    int lastSlot=-1;
    float lastYaw,turnRate,lastAge,pace;

    public HollowAnim(Transform body,Transform spine,Transform head,Transform jaw,
        Transform[] thigh,Transform[] shin,Transform[] arm,Transform[] fore,Transform[] ankles,Transform[] wrists)
    {
        this.body=body; this.spine=spine; this.head=head; this.jaw=jaw;
        this.thigh=thigh; this.shin=shin; this.arm=arm; this.fore=fore;
        this.ankles=ankles; this.wrists=wrists;
    }

    public void Pose(NightWatch.Walker e,int round,float distance)
    {
        int slot=e.slot;
        float age=e.age,t=e.Stride(round),swing=e.swing,fall=e.fall,vault=e.vault;
        bool isRunner=e.runner;
        var tempo=e.PaceAt(round);
        float effort=tempo==NightWatch.Pace.Sprint?1f:tempo==NightWatch.Pace.Jog?.5f:0f;
        float run;
        float gait=Mathf.Clamp01(e.gait);
        float stumble=e.Stumble(round)*gait;
        float speed=e.Speed(round)*gait;
        bool alive=fall<=0f;

        // Heading yaw rate drives the chest lean into turns.
        float headingYaw=Mathf.Atan2(e.heading.x,e.heading.z)*Deg;
        if(slot!=lastSlot || age<lastAge){lastSlot=slot;lastYaw=headingYaw;turnRate=0f;pace=gait;}
        lastAge=age;
        float dt=Mathf.Clamp(Time.deltaTime,0f,.066f);
        // Keep a little weight moving after a stop, but settle before the swipe.
        pace=Mathf.Lerp(pace,gait,1f-Mathf.Exp(-(swing>0?24f:13f)*dt));
        gait=pace;
        run=effort*gait;
        speed=e.Speed(round)*gait;
        float yawDelta=Mathf.DeltaAngle(lastYaw,headingYaw);
        turnRate=Mathf.Lerp(turnRate,Mathf.Clamp(yawDelta/Mathf.Max(.001f,dt),-170f,170f),1-Mathf.Exp(-16f*dt));
        lastYaw=headingYaw;
        float lean=alive?Mathf.Clamp(-turnRate/130f,-1f,1f)*8f:0f;

        // ---- Locomotion phase: one cycle per stride length encoded by e.Stride ----
        float stridePerMeter=e.StepRate(round);
        float cycle=6.2831853f/stridePerMeter;
        float duty=Mathf.Lerp(.60f,.32f,Mathf.Clamp01((speed-.5f)/3.85f));
        float S=cycle*duty;
        float p=t/(2f*Mathf.PI);
        p-=Mathf.Floor(p);
        int bad=(slot/2)%2;
        float side=slot%2==0?1f:-1f;

        // Foot targets (z forward in body space, lift above floor) for both legs.
        Vector2 fz=default,fl=default;
        bool hasStance=false;
        float stanceH=LegReach;
        for(int i=0;i<2;i++)
        {
            int s=i*2-1;
            float phi=p+(i==1?0f:.5f);
            phi-=Mathf.Floor(phi);
            bool stance=phi<duty;
            float zRaw,lift;
            if(stance)
            {
                zRaw=S*(.5f-phi/duty);
                lift=0f;
                if(gait>.01f)
                {
                    float h=Mathf.Sqrt(Mathf.Max(.08f,LegReach*LegReach-zRaw*zRaw));
                    if(!hasStance || h<stanceH){stanceH=h;hasStance=true;}
                }
            }
            else
            {
                float u=(phi-duty)/(1f-duty);
                // Late pickup and short dragging recovery on the weaker leg.
                if(i==bad) u*=1f-.42f*stumble*(1f-u);
                float sz=u*u*(3f-2f*u);
                zRaw=S*(-.5f+sz);
                float liftH=(.075f+.085f*run)*(i==bad?.55f:1f);
                lift=liftH*Mathf.Pow(Mathf.Sin(Mathf.PI*Mathf.Min(.99999f,u)),2)*(1f+.3f*(1f-2f*u));
            }
            float idleZ=(s==(slot%2==0?1:-1))?.045f:-.025f;
            float z=Mathf.Lerp(idleZ,zRaw,gait);
            lift*=gait;
            if(i==0){fz.x=z;fl.x=lift;} else {fz.y=z;fl.y=lift;}
        }
        float hipH=hasStance?Mathf.Lerp(LegReach*.997f,stanceH,gait):Mathf.Lerp(.862f,.845f+.035f*run,gait);

        // Below half duty both feet leave the ground. Carry the hips through that gap on one
        // smooth curve, or the head snaps up and down by several centimetres every step.
        // Fully blended in by half duty, so a stumble cannot bring the snap back.
        float airborne=Mathf.Clamp01((.56f-duty)/.06f);
        if(airborne>0f)
        {
            float q=p%.5f,contact=Mathf.Min(duty,.499f),gap=.5f-contact;
            float bounce=ZombieTuning.RunBounce*(q<contact?-Mathf.Sin(Mathf.PI*q/contact):gap/contact*Mathf.Sin(Mathf.PI*(q-contact)/gap));
            float strike=Mathf.Sqrt(Mathf.Max(.08f,LegReach*LegReach-S*S*.25f));
            hipH=Mathf.Lerp(hipH,Mathf.Lerp(LegReach*.997f,strike+bounce,gait),airborne);
        }

        // ---- Death collapse: buckle 0-0.35 s, then fall to back/side by slot%3 ----
        float b1=Mathf.SmoothStep(0f,1f,fall/.35f);
        float b2=Mathf.SmoothStep(0f,1f,(fall-.28f)/.72f);
        float sink=Mathf.SmoothStep(0f,1f,(fall-1.25f)/.75f);
        float live=1f-.7f*b2;
        hipH=Mathf.Lerp(hipH,.50f,b1);

        // Strike at .45 remaining, then follow through and recover.
        bool grab=e.attack==NightWatch.Attack.Grab;
        bool rush=e.attack==NightWatch.Attack.Lunge;
        float hand=e.attack==NightWatch.Attack.Left?-1:e.attack==NightWatch.Attack.Right?1:side;
        float Arec=Mathf.Clamp01(swing/.13f);
        float w=Mathf.Clamp01((.84f-swing)/.39f);
        float sProg=Mathf.Clamp01((.64f-swing)/.19f);
        float Aat=Arec*w;
        float S1=Mathf.SmoothStep(0f,1f,sProg);
        float S2=Mathf.SmoothStep(0,1,(.45f-swing)/.27f);
        float cock=Aat*(1f-S1);
        float lungeK=Aat*S1*(1f-.55f*S2);
        float lunge=(rush?.18f:grab?.13f:.105f)*lungeK;
        hipH*=1f-.05f*lungeK;

        // ---- Per-slot infirmity ----
        float droopSide=slot%2==0?-1f:1f;
        float droopAmt=(.42f+.24f*((slot/2)%3))*live;
        float hunch=1.5f+2.6f*((slot/5)%4);
        float neckTilt=(slot%3==0?1f:slot%3==1?-1f:.5f)*(5f+2.5f*((slot/4)%4))*live;
        float sb=bad==0?-1f:1f;
        float lame=(.38f+.16f*((slot/3)%3))*live;
        float limpSign=slot%3==0?-1f:slot%3==1?1f:(slot%2==0?-1f:1f);
        float sway=Mathf.Sin(t)*gait;
        float loll=Mathf.Sin(t*.92f+slot*1.7f)*gait;
        float lollRoll=Mathf.Cos(t*.73f+slot*1.1f)*gait;
        float twitch=Mathf.Sin(age*(.8f+.37f*(slot%4))+slot)*live;
        float badLoad=Mathf.Max(0f,-sb*Mathf.Cos(t))*gait*lame;

        float reachW=(1f-Mathf.SmoothStep(0f,1f,(distance-1.15f)/2.35f))*live*(1f-Aat);

        // ---- Body transforms ----
        Quaternion face=Quaternion.LookRotation(e.heading);
        Vector3 right=face*Vector3.right;
        Vector3 fwd=face*Vector3.forward;
        float legBob=hipH-.88f;
        float stumbleOff=-.054f*stumble;
        float rise=1f-Mathf.SmoothStep(0f,1f,age/.65f);
        float deathLift=(.14f+.02f*b1)*b2;
        // Clear the paving with the workman's shoulder and cap when he rolls
        // onto his side. Fade the offset with the existing corpse removal.
        if(slot%3==2) deathLift+=.085f*b2*(1-sink);
        float bodyDy=legBob+stumbleOff-.225f*vault-rise*1.8f+deathLift-.57f*sink;
        float swayAmp=(.02f+.016f*run)*live;
        float idleSway=Mathf.Sin(age*1.1f+slot*1.3f)*.012f*(1f-gait)*live;
        body.position=e.PoseOrigin+Vector3.up*bodyDy
            +right*(sb*.02f*badLoad+swayAmp*sway+idleSway)
            +fwd*(lunge-.028f*cock);
        float pelvisYaw=-(fz.y-fz.x)/Mathf.Max(S,.2f)*4.5f*gait;
        float deathPitch=-88f*b2;
        float deathRoll=0f;
        if(slot%3==1){deathPitch=-68f*b2;deathRoll=-76f*b2;}
        else if(slot%3==2){deathPitch=-68f*b2;deathRoll=76f*b2;}
        body.rotation=face*Quaternion.Euler(deathPitch+6f*b1*(1f-b2),pelvisYaw,lean*.35f+deathRoll);

        // ---- Hit flinch direction from the last hit point ----
        float flinch=0f,hitX=0f,hitZ=0f;
        bool headHit=false;
        if(e.LastHitTime>0f && !e.LastHitKilled && b2<.2f)
        {
            float hAge=Time.time-e.LastHitTime;
            if(hAge>=0f && hAge<.30f)
            {
                headHit=e.LastHitHead;
                flinch=Mathf.Sin(Mathf.PI*Mathf.Clamp01(hAge/.30f))*(headHit?1.6f:1f)*live;
                Vector3 lp=Quaternion.Inverse(face)*(e.LastHitPoint-e.PoseOrigin);
                lp.y=0f;
                float lm=lp.magnitude;
                if(lm>.02f){hitX=lp.x/lm;hitZ=lp.z/lm;}
            }
        }

        // ---- Legs: two-bone sagittal IK, blended with vault and death poses ----
        float groundY=-(legBob+stumbleOff);
        for(int i=0;i<2;i++)
        {
            int s=i*2-1;
            float z=(i==0?fz.x:fz.y)-lunge;
            float lift=i==0?fl.x:fl.y;
            bool front=s==(int)(-side);
            if(front && lungeK>.001f)
            {
                float eK=Mathf.Clamp01(lungeK);
                z+=.155f*eK;
                lift+=.055f*Mathf.Sin(Mathf.PI*eK);
            }
            float dy=groundY+lift-.88f;
            float dist=Mathf.Clamp(Mathf.Sqrt(z*z+dy*dy),.16f,LegReach*.998f);
            float cosIn=Mathf.Clamp((L1*L1+L2*L2-dist*dist)/(2f*L1*L2),-1f,1f);
            float flex=Mathf.PI-Mathf.Acos(cosIn);
            float alpha=Mathf.Atan2(z,-dy);
            float beta=Mathf.Acos(Mathf.Clamp((L1*L1+dist*dist-L2*L2)/(2f*L1*dist),-1f,1f));
            float thighX=-(alpha+beta)*Deg;
            float shinX=flex*Deg;
            float thighZ=s*(3f+2f*(i==bad?1f:0f));

            // Vault: keep the authored climb pose while crossing the wall.
            thighX=Mathf.Lerp(thighX,s==side?-103f:-59f,vault);
            shinX=Mathf.Lerp(shinX,s==side?94f:77f,vault);
            thighZ=Mathf.Lerp(thighZ,s*(3f+11f*vault),vault);

            // Collapse: one knee folds up, the other leg relaxes out.
            bool bentLeg=s==side;
            thighX=Mathf.Lerp(thighX,bentLeg?-44f:-8f,b2);
            shinX=Mathf.Lerp(shinX,bentLeg?74f:14f,b2);
            thighZ=Mathf.Lerp(thighZ,s*(9f+(bentLeg?9f:0f)),b2);

            thigh[i].localRotation=Quaternion.Euler(thighX,0f,thighZ);
            shin[i].localRotation=Quaternion.Euler(shinX,0f,0f);

            // Only the workman's boots pivot independently. The simulation still
            // samples the original knee and shin, even when the sole is planted.
            if(slot%3==2)
            {
                var ankle=ankles[i];
                ankle.localPosition=new(0,-.379f,0);
                float contact=e.crawler?0:(1-vault)*(1-b1)*(1-rise);
                float roll=Mathf.Clamp01(lift/.09f)*17;
                ankle.rotation=Quaternion.Slerp(shin[i].rotation,
                    face*Quaternion.Euler(roll,5*s,0),contact);
                var point=ankle.position;
                float sole=e.PoseOrigin.y+lift+.104f*body.localScale.y;
                point.y=Mathf.Lerp(point.y,sole,contact);
                ankle.position=point;
            }
        }

        // ---- Spine: hunch, stumble, turn lean, attack twist, flinch ----
        float counter=(fz.y-fz.x)/Mathf.Max(S,.2f);
        float atkTwist=(grab?0:rush?.35f:1)*hand*Aat*Mathf.Lerp(Mathf.Lerp(28f,-46f,S1),-22f,S2);
        float atkPitch=Aat*Mathf.Lerp(Mathf.Lerp(-5f,17f,S1),9f,S2);
        float plant=Mathf.Sin(t*2f-.6f)*gait*(1-vault)*(1-Aat);
        float spX=plant*(1.6f+run*1.8f)+14f+1.3f*hunch+15f*run+19f*stumble+37f*vault
            +4f*Mathf.Sin(age*3f+slot)*live
            +reachW*5f+twitch*1.2f
            -flinch*(7f+5f*Mathf.Max(0f,hitZ))
            +atkPitch+18f*b1*(1f-b2);
        float spY=counter*5.5f*gait-sway*8f*ZombieTuning.UpperSway+Mathf.Sin(t*.5f+slot*2.1f)*3f*gait
            +atkTwist+hitX*9f*flinch;
        float spZ=9f*ZombieTuning.UpperSway*sway+3f*Mathf.Sin(age*3f+slot)*live
            +side*(10f*stumble+14f*vault)+hitX*14f*flinch
            +droopSide*droopAmt*5f-sb*badLoad*(6f+4f*run)*ZombieTuning.UpperSway
            +lean-hand*Aat*S1*(1f-S2)*8f;
        spX=Mathf.Lerp(spX,5f+6f*(slot%2),b2);
        spY=Mathf.Lerp(spY,side*11f,b2);
        spZ=Mathf.Lerp(spZ,live*side*7f,b2);
        spine.localRotation=Quaternion.Euler(spX,spY,spZ);

        // ---- Head: horizon stabilisation, look at the player, twitch ----
        float lookPitch=Mathf.Clamp(Mathf.Atan2(1.50f-1.18f,Mathf.Max(distance,.55f))*Deg,-20f,20f);
        float headSlow=Mathf.Sin(age*(.7f+.39f*(slot%4))+slot*1.3f);
        float headSpike=Mathf.Pow(Mathf.Max(0f,Mathf.Sin(age*(.53f+.29f*(slot%5))+slot*2.3f)),18f)*(slot%2==0?1f:-1f);
        float hX=lookPitch-spX*.72f-9f*run-29f*vault-12f*stumble-reachW*4f
            -flinch*(headHit?30f:13f)*(.6f+.4f*Mathf.Max(0f,hitZ))
            +headSlow*2.5f+headSpike*5f
            +Aat*Mathf.Lerp(-8f,9f,S1)
            +18f*b1*(1f-b2)-8f*b2;
        float hY=-lean*1.3f+9f*sway+loll*10f+headSlow*4f+headSpike*11f
            -atkTwist*.75f+hitX*13f*flinch+side*10f*b2;
        hY=Mathf.Clamp(hY,-50f,50f);
        float hZ=neckTilt+lollRoll*6f+7f*Mathf.Sin(age*3f+slot)*live
            +headSlow*2.5f+headSpike*7f
            +hitX*(headHit?20f:10f)*flinch+side*6f*b2;
        head.localRotation=Quaternion.Euler(hX,hY,hZ);

        // ---- Jaw: idle chatter for walkers, gape on wind-up, slack on collapse ----
        float chatter=0f;
        if(!isRunner)
        {
            float alert=Mathf.Clamp01(gait+(distance<3.5f?.5f:0f));
            chatter=3.5f*Mathf.Pow(Mathf.Max(0f,Mathf.Sin(age*(5.5f+1.3f*(slot%3))+slot*1.7f)),2f)*alert;
        }
        float jawX=6f+2.4f*Mathf.Sin(age*(5f+1.2f*(slot%3))+slot)+reachW*7f
            +(isRunner?2f:0f)+chatter
            +Aat*Mathf.Lerp(Mathf.Lerp(24f,4f,S1),7f,S2)
            +10f*b1*(1f-b2);
        jaw.localRotation=Quaternion.Euler(Mathf.Clamp(jawX,0f,32f),0f,0f);

        // ---- Arms ----
        float norm=Mathf.Max(S*.5f,.08f);
        for(int i=0;i<2;i++)
        {
            int s=i*2-1;
            float zThis=i==0?fz.x:fz.y;
            float armFwd=Mathf.Clamp(-zThis/norm,-1f,1f);
            bool limp=s==(int)limpSign;
            float swingAmp=limp?3f:Mathf.Lerp(18f,46f,run)*(1f+.13f*s*side);

            float x=-26f-12f*run-armFwd*swingAmp;
            float y=0f;
            float z=s*(12f+6f*Mathf.Sin(age*3f+slot)*live+8f*stumble+run*4f);
            float f=-22f-35f*run+8f*s*Mathf.Sin(age*3f+slot)*live;
            if(limp)
            {
                x=-3f-armFwd*3f;
                z=s*(8f+.12f*droopAmt*30f);
                f=-6f-6f*((slot%3)==2?1f:0f);
            }

            // Reach toward the player's chest within ~3.5 m.
            float reachSide=(slot%3)==i?1f:0f;
            float rx=-68f-6f*reachSide+4f*Mathf.Sin(age*2.4f+slot*1.1f+i*1.7f);
            float rz=s*(9f+4f*Mathf.Sin(age*3.1f+i));
            float rf=-20f+s*7f*Mathf.Sin(age*2.7f+slot);
            x=Mathf.Lerp(x,rx,reachW);
            z=Mathf.Lerp(z,rz,reachW);
            f=Mathf.Lerp(f,rf,reachW);

            // Swipe: strike arm cocks high/back (side parity), sweeps through the chest line.
            float ax,ay,az,af;
            if(grab)
            {
                ax=Mathf.Lerp(-44,-95,S1)+S2*38;
                az=s*Mathf.Lerp(62,9,S1);
                ay=-s*12*S1;
                af=Mathf.Lerp(-57,-6,S1)-S2*60;
            }
            else if(rush)
            {
                ax=Mathf.Lerp(33,s==hand?-98:-63,S1)+S2*28;
                az=s*Mathf.Lerp(38,11,S1);
                ay=s*8;
                af=Mathf.Lerp(-82,-9,S1)-S2*26;
            }
            else if(s==(int)hand)
            {
                ax=Mathf.Lerp(Mathf.Lerp(40f,-76f,S1),-48f,S2);
                az=s*Mathf.Lerp(Mathf.Lerp(116f,6f,S1),-24f,S2);
                ay=-s*Mathf.Lerp(12f,4f,S1);
                af=Mathf.Lerp(Mathf.Lerp(-114f,-12f,S1),-50f,S2);
            }
            else
            {
                ax=Mathf.Lerp(-40f,-52f,S2);
                az=s*Mathf.Lerp(24f,34f,S2);
                ay=0f;
                af=Mathf.Lerp(-52f,-44f,S2);
            }
            x=Mathf.Lerp(x,ax,Aat);
            y=Mathf.Lerp(y,ay,Aat);
            z=Mathf.Lerp(z,az,Aat);
            f=Mathf.Lerp(f,af,Aat);

            // Vault keeps the authored climb pose.
            x=Mathf.Lerp(x,-69f+22f*s*side,vault);
            z=Mathf.Lerp(z,s*(12f+13f*vault),vault);

            // Hit flinch: shoulder on the hit side snaps back.
            float hitDot=hitX*s;
            x+=flinch*(6f+7f*Mathf.Max(0f,hitDot));
            z+=flinch*hitDot*8f;

            // Collapse: arms go limp, then flop out on the ground.
            x=Mathf.Lerp(x,-6f,b1*(1f-b2)*.5f);
            f=Mathf.Lerp(f,-8f,b1*(1f-b2)*.6f);
            float dZ=s*(52f+14f*((slot+i)%2==0?1f:0f));
            float dX=-4f+10f*((slot+i)%2);
            float dF=-16f-24f*((slot+i)%3==0?1f:0f);
            x=Mathf.Lerp(x,dX,b2);
            y=Mathf.Lerp(y,0f,b2);
            z=Mathf.Lerp(z,dZ,b2);
            f=Mathf.Lerp(f,dF,b2);

            arm[i].localRotation=Quaternion.Euler(x,y,z);
            fore[i].localRotation=Quaternion.Euler(f,-s*13f,0f);
            // The hand follows through after the swipe and relaxes on collapse.
            wrists[i].localRotation=slot%3==2
                ?Quaternion.Euler(Mathf.Lerp(13+7*armFwd-17*reachW+Aat*(32*S2-14*S1),24,b2),
                    s*(8+9*reachW),s*(5+flinch*9))
                :Quaternion.identity;
        }
        if(e.crawler)
        {
            body.position=e.PoseOrigin-Vector3.up*(.64f+.16f*b2+.55f*sink);
            spine.localRotation=Quaternion.Euler(68+21*b2,0,4*Mathf.Sin(age*5));
            head.localRotation=Quaternion.Euler(-54+47*b2,0,0);
            for(int j=0;j<2;j++)
            {
                float reach=(j==0?1:-1)*Mathf.Sin(age*5)*(1-b2);
                thigh[j].localRotation=Quaternion.Euler(70+reach*6,0,0);
                shin[j].localRotation=Quaternion.Euler(18,0,0);
                arm[j].localRotation=Quaternion.Euler(-105+reach*25-lungeK*42,0,j==0?-20:20);
                fore[j].localRotation=Quaternion.Euler(-22,0,0);
            }
        }
        if(!alive) return;
        e.pose??=new NightWatch.Segment[11];
        e.poseCrawl=e.crawler;
        int part=0;
        void Bone(Vector3 a,Vector3 b,float radius,NightWatch.ZoneHit zone)
        {
            e.pose[part++]=new NightWatch.Segment{a=a-e.PoseOrigin,b=b-e.PoseOrigin,radius=radius,zone=zone};
        }
        Bone(head.position-Vector3.up*.03f,head.position+Vector3.up*.08f,.13f,NightWatch.ZoneHit.Head);
        Bone(spine.position,spine.TransformPoint(0,.39f,0),.198f,NightWatch.ZoneHit.Torso);
        Bone(thigh[0].position,thigh[1].position,.144f,NightWatch.ZoneHit.Torso);
        for(int j=0;j<2;j++)
        {
            Bone(arm[j].position,fore[j].position,.083f,NightWatch.ZoneHit.Arm);
            Bone(fore[j].position,fore[j].TransformPoint(0,-.32f,0),.072f,NightWatch.ZoneHit.Arm);
            Bone(thigh[j].position,shin[j].position,.11f,NightWatch.ZoneHit.Leg);
            Bone(shin[j].position,shin[j].TransformPoint(0,-.41f,0),.091f,NightWatch.ZoneHit.Leg);
        }
    }
}
