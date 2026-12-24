using UnityEngine;

// The body of Tôntje d'n Giant. One place decides where his joints are, so that the host hits
// him exactly where every screen draws him. Lengths are those of tools/make_giant.py: a man of
// 1.6 metres, enlarged by Scale. X points to his right, Y up and Z ahead.
internal sealed class GiantPose
{
    internal enum Joint {Pelvis,Chest,Head,ArmR,ForeR,HandR,ArmL,ForeL,HandL,ThighR,ShinR,FootR,ThighL,ShinL,FootL}
    internal const int Joints=15;
    internal const float Scale=3.2f;
    // A stride, from the moment a foot lands until it lands again, in metres on the ground.
    internal const float Stride=2.45f,RunStride=4.1f;
    internal static readonly Vector3[] Rest={
        new(0,.70f,-.02f),new(0,.901f,-.02f),new(0,1.257f,.046f),
        new(.275f,1.149f,.015f),new(.475f,.90f,-.045f),new(.595f,.69f,.03f),
        new(-.275f,1.149f,.015f),new(-.475f,.90f,-.045f),new(-.595f,.69f,.03f),
        new(.125f,.70f,-.02f),new(.165f,.395f,.015f),new(.18f,.078f,-.02f),
        new(-.125f,.70f,-.02f),new(-.165f,.395f,.015f),new(-.18f,.078f,-.02f)
    };
    // Joints and their turns in his own space, in metres. Growth is applied by whoever places him.
    internal readonly Vector3[] at=new Vector3[Joints];
    internal readonly Quaternion[] turn=new Quaternion[Joints];
    // The middle of the right fist and the direction in which the bench sticks out of it.
    internal Vector3 Grip,Club;

    // Hands are measured from the middle of the chest and turn with it, feet from where they rest.
    struct Key
    {
        public Vector3 hip,pelvis,chest,head,right,left,club,footR,footL;
        public static Key Mix(in Key a,in Key b,float t)
        {
            t=Mathf.SmoothStep(0,1,t);
            return new Key{hip=Vector3.Lerp(a.hip,b.hip,t),pelvis=Vector3.Lerp(a.pelvis,b.pelvis,t),chest=Vector3.Lerp(a.chest,b.chest,t),
                head=Vector3.Lerp(a.head,b.head,t),right=Vector3.Lerp(a.right,b.right,t),left=Vector3.Lerp(a.left,b.left,t),
                club=Vector3.Lerp(a.club,b.club,t),footR=Vector3.Lerp(a.footR,b.footR,t),footL=Vector3.Lerp(a.footL,b.footL,t)};
        }
    }
    static readonly Vector3 Shouldered=new(-.18f,.72f,-.66f);
    static readonly Key Idle=new(){hip=new(0,-.035f,0),pelvis=new(5,0,0),chest=new(9,0,0),head=new(-8,0,0),
        right=new(.41f,.08f,.25f),left=new(-.50f,-.17f,.17f),club=Shouldered};
    static readonly Key Fists=new(){hip=new(0,-.06f,0),pelvis=new(9,0,0),chest=new(15,0,0),head=new(-16,0,0),
        right=new(.47f,-.12f,.27f),left=new(-.47f,-.12f,.27f),club=Vector3.up};
    static readonly Key Raise=new(){hip=new(0,.0f,-.05f),pelvis=new(-7,0,0),chest=new(-15,0,0),head=new(12,0,0),
        right=new(.13f,.69f,.12f),left=new(-.07f,.70f,.10f),club=new(0,.62f,-.78f),footL=new(0,0,.12f),footR=new(0,0,-.1f)};
    static readonly Key Smash=new(){hip=new(0,-.17f,.05f),pelvis=new(22,0,0),chest=new(36,0,0),head=new(-30,0,0),
        right=new(.11f,.07f,.50f),left=new(-.05f,.09f,.47f),club=new(0,.60f,.80f),footL=new(0,0,.20f),footR=new(0,0,-.16f)};
    static readonly Key Pound=new(){hip=new(0,-.26f,.02f),pelvis=new(36,0,0),chest=new(46,0,0),head=new(-44,0,0),
        right=new(.16f,.20f,.55f),left=new(-.16f,.20f,.55f),club=Vector3.up,footL=new(-.03f,0,.20f),footR=new(.03f,0,-.10f)};
    static readonly Key Scoop=new(){hip=new(0,-.27f,0),pelvis=new(34,0,0),chest=new(40,-16,0),head=new(-34,0,0),
        right=new(.45f,.15f,.10f),left=new(-.27f,-.12f,.42f),club=Shouldered,footL=new(-.03f,0,.12f),footR=new(.03f,0,-.10f)};
    static readonly Key Cock=new(){hip=new(0,-.05f,-.05f),pelvis=new(-3,-14,0),chest=new(-10,-34,0),head=new(4,42,0),
        right=new(.44f,.12f,.22f),left=new(-.50f,.50f,-.12f),club=Shouldered,footL=new(0,0,-.13f),footR=new(0,0,.16f)};
    static readonly Key Fling=new(){hip=new(0,-.10f,.09f),pelvis=new(14,12,0),chest=new(24,30,0),head=new(-20,-34,0),
        right=new(.42f,.02f,.12f),left=new(-.12f,.34f,.55f),club=Shouldered,footL=new(0,0,-.16f),footR=new(0,0,.18f)};
    static readonly Key Bull=new(){hip=new(0,-.13f,.02f),pelvis=new(26,0,0),chest=new(34,0,0),head=new(-22,0,0),
        right=new(.52f,-.02f,-.18f),left=new(-.50f,-.08f,.22f),club=new(.16f,.22f,-.96f)};
    static readonly Key Slump=new(){hip=new(0,-.36f,-.06f),pelvis=new(20,0,0),chest=new(26,0,0),head=new(26,0,0),
        right=new(.40f,-.29f,.18f),left=new(-.40f,-.29f,.18f),club=new(.55f,-.12f,.8f),footL=new(-.05f,0,.10f),footR=new(.05f,.0f,-.12f)};
    static readonly Key Lift=new(){hip=new(-.05f,.03f,-.02f),pelvis=new(-5,0,6),chest=new(4,0,3),head=new(14,0,0),
        right=new(.56f,.12f,.10f),left=new(-.56f,.10f,.10f),club=new(.4f,.8f,-.4f),footR=new(.03f,.34f,.24f)};
    static readonly Key Stomp=new(){hip=new(.03f,-.14f,.04f),pelvis=new(16,0,-3),chest=new(24,0,0),head=new(-12,0,0),
        right=new(.52f,-.08f,.20f),left=new(-.52f,-.08f,.20f),club=new(.4f,.6f,-.6f),footR=new(.05f,0,.24f),footL=new(0,0,-.10f)};
    static readonly Key Roar=new(){hip=new(0,-.02f,.03f),pelvis=new(-8,0,0),chest=new(-20,0,0),head=new(-20,0,0),
        right=new(.60f,.26f,.13f),left=new(-.60f,.26f,.13f),club=new(.35f,.9f,-.2f),footL=new(-.05f,0,.05f),footR=new(.05f,0,-.05f)};
    static readonly Key Overhead=new(){hip=new(0,.0f,.0f),pelvis=new(-6,0,0),chest=new(-12,0,0),head=new(0,0,0),
        right=new(.34f,.70f,.12f),left=new(-.34f,.70f,.12f),club=new(-1,.04f,.05f),footR=new(0,.0f,.0f)};
    static readonly Key OverKnee=new(){hip=new(-.05f,-.06f,.02f),pelvis=new(14,0,0),chest=new(38,0,0),head=new(-8,0,0),
        right=new(.36f,-.20f,.40f),left=new(-.36f,-.20f,.40f),club=new(-1,.0f,.05f),footR=new(-.04f,.36f,.22f)};
    // Sitting on the bench, chin on a fist, as he has done for years.
    static readonly Key Sit=new(){hip=new(0,-.56f,-.05f),pelvis=new(8,0,0),chest=new(24,8,0),head=new(12,10,0),
        right=new(.12f,.10f,.36f),left=new(-.42f,-.30f,.02f),club=Vector3.up,footR=new(0,.02f,.28f),footL=new(-.02f,.0f,.38f)};
    static readonly Key Reach=new(){hip=new(.02f,-.30f,-.02f),pelvis=new(30,20,0),chest=new(40,18,0),head=new(-10,0,0),
        right=new(.42f,-.24f,.32f),left=new(-.44f,-.05f,.12f),club=new(-.3f,-.2f,.9f),footL=new(-.06f,0,-.06f),footR=new(.06f,0,.08f)};

    // The moments of each action in seconds. The simulation and the pictures share them.
    internal const float SlamAt=1.45f,SlamEnd=2.7f,PoundAt=1.05f,PoundEnd=2.0f,StoneUp=.55f,StoneAt=1.3f,StoneEnd=2.2f,
        BullAt=1.35f,DazedEnd=3.2f,SkidEnd=1.1f,StampAt=.95f,StampEnd=1.8f,SnapAt=1.35f,SnapEnd=3.0f,
        GrowAt=1.4f,GrownAt=3.4f,TearAt=4.2f,WakeEnd=6.6f,ColdAt=2.1f,ShrinkAt=2.9f,GoneAt=4.6f,FreezeEnd=5.4f;

    static Key Row(float t,params (float at,Key key)[] keys)
    {
        if(t<=keys[0].at) return keys[0].key;
        for(int i=1;i<keys.Length;i++)
            if(t<keys[i].at) return Key.Mix(keys[i-1].key,keys[i].key,(t-keys[i-1].at)/(keys[i].at-keys[i-1].at));
        return keys[keys.Length-1].key;
    }
    // Strikes speed up towards the blow, so the last step runs on a square.
    static Key Blow(float t,float from,float to,in Key a,in Key b)
    {
        float u=Mathf.Clamp01((t-from)/(to-from));
        return Key.Mix(a,b,u*u*u);
    }

    // `travel` is the distance walked, `gait` how much of a walk there is in the pose, 0 to 1.
    internal void Solve(Giant.Act act,float t,float travel,float gait,bool broken,float clock)
    {
        var stand=broken?Fists:Idle;
        var k=stand;
        float shake=0;
        switch(act)
        {
            case Giant.Act.Bronze: k=Sit;break;
            case Giant.Act.Waking:
                k=t<GrownAt?Row(t,(0,Sit),(GrowAt,Sit),(GrownAt,Idle)):
                    t<TearAt+.35f?Row(t,(GrownAt,Idle),(TearAt-.25f,Reach),(TearAt,Reach),(TearAt+.35f,Idle)):
                    Row(t,(TearAt+.35f,Idle),(TearAt+.9f,Roar),(WakeEnd-.7f,Roar),(WakeEnd,Idle));
                shake=t<GrowAt?.35f*t/GrowAt:t>TearAt+.7f && t<WakeEnd-.5f?1:0;
                break;
            case Giant.Act.Slam:
                float hit=broken?PoundAt:SlamAt,end=broken?PoundEnd:SlamEnd;
                var down=broken?Pound:Smash;
                k=t<hit-.2f?Row(t,(0,stand),(hit*.58f,Raise)):t<hit?Blow(t,hit-.2f,hit,Raise,down):Row(t,(hit+.45f,down),(end,stand));
                shake=t<hit-.2f?.3f:0;
                break;
            case Giant.Act.Stone:
                k=t<StoneAt-.18f?Row(t,(0,stand),(StoneUp-.08f,Scoop),(StoneUp+.05f,Scoop),(StoneAt-.25f,Cock)):
                    t<StoneAt?Blow(t,StoneAt-.18f,StoneAt,Cock,Fling):Row(t,(StoneAt+.2f,Fling),(StoneEnd,stand));
                break;
            case Giant.Act.Charge:
                k=Row(t,(0,stand),(.45f,Bull));
                if(t<BullAt)
                {
                    // Two stamps with the same foot, like a bull.
                    float paw=Mathf.Repeat((t-.3f)/.5f,1);
                    if(t>.3f && t<1.3f){k.footR+=new Vector3(0,.13f*Mathf.Sin(paw*Mathf.PI),.12f-.30f*paw);}
                }
                break;
            case Giant.Act.Dazed:
                k=Row(t,(0,Roar),(.35f,Slump),(DazedEnd-.8f,Slump),(DazedEnd,stand));
                float loll=Mathf.Clamp01(t*3)*Mathf.Clamp01((DazedEnd-t)*1.4f);
                k.head+=new Vector3(8*Mathf.Sin(t*3.1f),0,20*Mathf.Cos(t*3.1f))*loll;
                k.pelvis+=new Vector3(0,0,5*Mathf.Sin(t*2.2f))*loll;
                break;
            case Giant.Act.Skid:
                k=Row(t,(0,Bull),(.35f,stand),(SkidEnd,stand));
                break;
            case Giant.Act.Stamp:
                k=t<StampAt-.16f?Row(t,(0,stand),(StampAt*.65f,Lift)):t<StampAt?Blow(t,StampAt-.16f,StampAt,Lift,Stomp):
                    Row(t,(StampAt+.3f,Stomp),(StampEnd,stand));
                break;
            case Giant.Act.Snap:
                k=t<SnapAt-.2f?Row(t,(0,Idle),(.75f,Overhead)):t<SnapAt?Blow(t,SnapAt-.2f,SnapAt,Overhead,OverKnee):
                    Row(t,(SnapAt+.15f,OverKnee),(SnapAt+.6f,Roar),(SnapEnd-.35f,Roar),(SnapEnd,Fists));
                shake=t>SnapAt+.5f && t<SnapEnd-.3f?1:0;
                break;
            case Giant.Act.Freeze:
                k=Row(t,(0,Fists),(.5f,Roar),(ColdAt-.5f,Slump),(ShrinkAt,Slump),(GoneAt,Sit));
                shake=t<ColdAt-.4f?.7f:0;
                break;
        }
        float breath=Mathf.Sin(clock*2.1f);
        k.chest.x+=breath*1.3f;
        k.hip.y+=breath*.004f;
        if(shake>0)
        {
            k.head+=new Vector3(Mathf.Sin(clock*41)*2.2f,Mathf.Sin(clock*33)*2.6f,0)*shake;
            k.chest+=new Vector3(0,Mathf.Sin(clock*37)*1.4f,0)*shake;
        }
        if(gait>0) Walk(ref k,travel,gait,act==Giant.Act.Charge,broken);
        Place(k);
    }

    static void Walk(ref Key k,float travel,float gait,bool run,bool broken)
    {
        float phase=travel/(run?RunStride:Stride),reach=(run?RunStride:Stride)/(4*Scale);
        Vector3 Foot(float turn)
        {
            turn=Mathf.Repeat(turn,1);
            if(turn<.5f) return new Vector3(0,0,reach*(1-4*turn));
            float s=turn*2-1;
            return new Vector3(0,(run?.16f:.085f)*Mathf.Sin(s*Mathf.PI),reach*(2*Mathf.SmoothStep(0,1,s)-1));
        }
        k.footR=Vector3.Lerp(k.footR,Foot(phase),gait);
        k.footL=Vector3.Lerp(k.footL,Foot(phase+.5f),gait);
        float swing=Mathf.Cos(phase*Mathf.PI*2)*gait,lift=Mathf.Cos(phase*Mathf.PI*4)*gait;
        k.hip+=new Vector3(-.022f*Mathf.Sin(phase*Mathf.PI*2)*gait,(run?-.03f:-.016f)*(1+lift),0);
        k.pelvis.y-=7*swing;
        k.chest.y+=13*swing;
        k.head.y-=6*swing;
        k.left+=new Vector3(0,.02f,.15f)*(swing*(run?1.3f:1));
        if(run || broken) k.right-=new Vector3(0,.02f,.15f)*swing;
    }

    static readonly Quaternion[] Straight=RestTurns();
    static readonly Vector3 GripR=new Vector3(-.143f,.259f,.955f).normalized;
    static Quaternion Basis(Vector3 along,Vector3 hinge)=>Quaternion.LookRotation(along,Vector3.Cross(hinge,along));
    static Vector3 Between(Joint a,Joint b)=>Rest[(int)b]-Rest[(int)a];
    static Vector3 Hinge(Vector3 upper,Vector3 lower)=>Vector3.Cross(upper,lower).normalized;
    static Quaternion[] RestTurns()
    {
        var turns=new Quaternion[Joints];
        foreach(var a in new[]{Joint.ArmR,Joint.ArmL,Joint.ThighR,Joint.ThighL})
        {
            var b=a+1;var c=a+2;
            var hinge=Hinge(Between(a,b),Between(b,c));
            turns[(int)a]=Quaternion.Inverse(Basis(Between(a,b),hinge));
            turns[(int)b]=Quaternion.Inverse(Basis(Between(b,c),hinge));
        }
        turns[(int)Joint.HandR]=Quaternion.Inverse(Quaternion.LookRotation(GripR,Between(Joint.ForeR,Joint.HandR)));
        return turns;
    }

    // Two bones towards a point. The middle joint bends to the side of `pole`.
    void Reaching(Joint root,Vector3 goal,Vector3 pole)
    {
        int a=(int)root,b=a+1,c=a+2;
        float upper=Between(root,root+1).magnitude*Scale,lower=Between(root+1,root+2).magnitude*Scale;
        var to=goal-at[a];
        float length=Mathf.Clamp(to.magnitude,Mathf.Abs(upper-lower)+.02f,upper+lower-.004f);
        var way=to.normalized;
        float along=(upper*upper-lower*lower+length*length)/(2*length);
        var bend=Vector3.ProjectOnPlane(pole,way).normalized;
        at[b]=at[a]+way*along+bend*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
        at[c]=at[a]+way*length;
        var hinge=Hinge(at[b]-at[a],at[c]-at[b]);
        turn[a]=Basis(at[b]-at[a],hinge)*Straight[a];
        turn[b]=Basis(at[c]-at[b],hinge)*Straight[b];
        turn[c]=turn[b];
    }

    void Place(in Key k)
    {
        int pelvis=(int)Joint.Pelvis,chest=(int)Joint.Chest,head=(int)Joint.Head;
        at[pelvis]=(Rest[pelvis]+k.hip)*Scale;
        turn[pelvis]=Quaternion.Euler(k.pelvis);
        void Child(int parent,int child,Vector3 angles)
        {
            at[child]=at[parent]+turn[parent]*(Rest[child]-Rest[parent])*Scale;
            turn[child]=turn[parent]*Quaternion.Euler(angles);
        }
        Child(pelvis,chest,k.chest);
        Child(chest,head,k.head);
        foreach(bool right in new[]{true,false})
        {
            var arm=right?Joint.ArmR:Joint.ArmL;
            Child(chest,(int)arm,Vector3.zero);
            float s=right?1:-1;
            Reaching(arm,at[chest]+turn[chest]*(right?k.right:k.left)*Scale,turn[chest]*new Vector3(.75f*s,-.55f,-.55f));
            var leg=right?Joint.ThighR:Joint.ThighL;
            Child(pelvis,(int)leg,Vector3.zero);
            var ankle=(Rest[(int)leg+2]+(right?k.footR:k.footL))*Scale;
            Reaching(leg,ankle,new Vector3(.22f*s,.12f,1));
            // Feet stay flat, and drop their toes a little when they are off the ground.
            turn[(int)leg+2]=Quaternion.Euler(Mathf.Min(38,(right?k.footR:k.footL).y*150),0,0);
        }
        int hand=(int)Joint.HandR,fore=(int)Joint.ForeR;
        var ahead=(at[hand]-at[fore]).normalized;
        Club=(turn[chest]*k.club).normalized;
        turn[hand]=Quaternion.LookRotation(Club,ahead-Vector3.Project(ahead,Club)*.999f)*Straight[hand];
        Grip=at[hand]+turn[hand]*Between(Joint.ForeR,Joint.HandR).normalized*(.10f*Scale);
    }

    // Places to hit, in his own metres: the head and the glowing heart count double.
    internal readonly NightWatch.Segment[] body=new NightWatch.Segment[13];
    internal Vector3 Heart=>at[(int)Joint.Chest]+turn[(int)Joint.Chest]*new Vector3(0,.10f,.15f)*Scale;
    internal Vector3 Face=>at[(int)Joint.Head]+turn[(int)Joint.Head]*new Vector3(0,.17f,.06f)*Scale;
    internal void Outline()
    {
        int n=0;
        void Bone(Joint a,Joint b,float radius,NightWatch.ZoneHit zone)=>
            body[n++]=new NightWatch.Segment{a=at[(int)a],b=at[(int)b],radius=radius*Scale,zone=zone};
        var skull=turn[(int)Joint.Head]*new Vector3(0,.09f,0)*Scale;
        body[n++]=new NightWatch.Segment{a=Face-skull*.5f,b=Face+skull,radius=.165f*Scale,zone=NightWatch.ZoneHit.Head};
        body[n++]=new NightWatch.Segment{a=Heart-Vector3.up*.05f,b=Heart+Vector3.up*.05f,radius=.125f*Scale,zone=NightWatch.ZoneHit.Head};
        Bone(Joint.Pelvis,Joint.Chest,.215f,NightWatch.ZoneHit.Torso);
        var chest=(int)Joint.Chest;
        body[n++]=new NightWatch.Segment{a=at[chest],b=at[chest]+turn[chest]*new Vector3(0,.20f,-.02f)*Scale,radius=.215f*Scale,zone=NightWatch.ZoneHit.Torso};
        Bone(Joint.ArmR,Joint.ForeR,.095f,NightWatch.ZoneHit.Arm);Bone(Joint.ForeR,Joint.HandR,.075f,NightWatch.ZoneHit.Arm);
        Bone(Joint.ArmL,Joint.ForeL,.095f,NightWatch.ZoneHit.Arm);Bone(Joint.ForeL,Joint.HandL,.075f,NightWatch.ZoneHit.Arm);
        Bone(Joint.ThighR,Joint.ShinR,.135f,NightWatch.ZoneHit.Leg);Bone(Joint.ShinR,Joint.FootR,.10f,NightWatch.ZoneHit.Leg);
        Bone(Joint.ThighL,Joint.ShinL,.135f,NightWatch.ZoneHit.Leg);Bone(Joint.ShinL,Joint.FootL,.10f,NightWatch.ZoneHit.Leg);
        body[n]=new NightWatch.Segment{a=Grip,b=Grip,radius=.09f*Scale,zone=NightWatch.ZoneHit.Arm};
    }
}
