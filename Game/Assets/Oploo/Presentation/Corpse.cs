using UnityEngine;

// A villager from the moment it dies. The captured fall leads for half a second, and then the
// body is left to gravity: it folds over walls, slides down stairs and is thrown by what killed it.
// Only the view knows about it. The simulation forgets the same villager after two seconds.
internal sealed class Corpse
{
    const int HipL=0,HipR=1,Belly=2,ShoulderL=3,ShoulderR=4,Neck=5,Head=6,ElbowL=7,ElbowR=8,WristL=9,WristR=10,
        KneeL=11,KneeR=12,AnkleL=13,AnkleR=14,ToeL=15,ToeR=16,Points=17;
    const float Tension=.5f;

    internal Hollow actor {get;private set;}
    internal NightWatch.Walker walker {get;private set;}
    readonly Ragdoll rag=new(Points);
    readonly Vector3[] target=new Vector3[Points];
    Quaternion pelvisOff,chestOff;
    float ease;
    float lastFall,limp,scale,sinking=-1;
    Vector3 flung;
    // Set once what killed it is known. A guest may hear that a little later than of the death itself.
    internal bool Judged;
    // Carried by the bus: it keeps the old fall, on a floor that moves.
    internal bool Aboard {get;private set;}
    internal bool Bled;
    // Runs on after the body has gone to rest.
    internal float Age {get;private set;}
    internal bool Sinking=>sinking>=0;
    internal bool Done=>sinking>=.8f || Aboard && !walkerKnown;
    bool walkerKnown;
    internal bool Asleep=>rag.Asleep;
    internal Vector3 Middle=>Aboard?walker.position+Vector3.up*.3f:(rag.p[HipL]+rag.p[HipR]+rag.p[ShoulderL]+rag.p[ShoulderR])*.25f;
    internal bool Headless=>actor.Lacks(HollowMesh.Head);

    Transform root;
    Transform[] joints;
    HollowMesh Look;
    Transform J(int joint)=>joints[joint];

    // What each point hangs from, seen from the trunk.
    static readonly int[] Chain={-1,-1,-1,-1,-1,-1,Neck,ShoulderL,ShoulderR,ElbowL,ElbowR,HipL,HipR,KneeL,KneeR,AnkleL,AnkleR};
    internal Corpse(){rag.Limits=Limits;rag.Chain=Chain;rag.Flesh=Flesh;}

    // The flesh gives a little where the weight lies on it.
    float Flesh(int i,Vector3 way)
    {
        var bone=J(HollowMesh.FleshJoint[i]);
        float skin=Look.Thickness(i,Quaternion.Inverse(bone.rotation)*way)*scale-.008f;
        return Mathf.Max(.01f,skin-Mathf.Clamp(Vector3.Dot(astray[i],way),-.09f,.09f));
    }
    // The skeleton does not pass through every point exactly: the spine bends in a few places only.
    // This is how far each point lies from where the skin really is.
    readonly Vector3[] astray=new Vector3[Points];

    internal void Begin(NightWatch.Walker e,Hollow body,int round,float distance)
    {
        walker=e;actor=body;
        walkerKnown=true;Judged=Bled=false;
        // The captured fall begins on two feet, which a crawler does not have.
        Remains=false;
        lastFall=Age=0;limp=e.crawler?1:0;sinking=-1;
        flung=Vector3.zero;
        Aboard=e.aboard;
        // The pose of the last frame it was alive, or a fresh one.
        actor.Pose(e,round,distance);
        root=actor.body;joints=actor.joints;Look=actor.Worn;
        actor.Darken(true);
        if(Aboard) return;
        rag.Clear();
        System.Array.Clear(astray,0,Points);
        scale=actor.body.localScale.y;
        Read(rag.p);
        for(int i=0;i<2;i++)
            if(actor.Lacks(HollowMesh.Calf+i*HollowMesh.Side))
            {
                rag.gone[AnkleL+i]=rag.gone[ToeL+i]=true;
                rag.p[AnkleL+i]=rag.p[KneeL+i]+Vector3.up*(-.44f*scale);
                rag.p[ToeL+i]=rag.p[AnkleL+i]+J(HollowMesh.Pelvis).forward*(.14f*scale);
            }
        BindPose();
        rag.Sunk=Mathf.Max(0,e.position.y+e.gateLift-e.PoseOrigin.y);
        float pace=e.gait>.3f && !e.crawler?Mathf.Min(3.5f,e.Speed(round))*.6f:0;
        rag.Begin(e.Flat*pace,e.position.y-rag.Sunk);
    }

    // A survivor already has a posed skeleton. Keep it separate from the infected actor pool.
    internal void BeginPlayer(Transform body,Transform[] bones,HollowMesh look,Vector3 velocity,float depth)
    {
        root=body;joints=bones;Look=look;
        scale=root.localScale.y;
        rag.Clear();
        System.Array.Clear(astray,0,Points);
        Read(rag.p);
        BindPose();
        rag.Sunk=depth;
        rag.Begin(Vector3.ClampMagnitude(velocity,6),root.position.y);
        // Release the two-handed grip and let the knees buckle.
        for(int i=0;i<2;i++)
        {
            rag.Push(WristL+i,root.right*(i==0?-1.35f:1.35f)+Vector3.down);
            rag.Push(KneeL+i,root.forward*(i==0?.7f:1.1f));
        }
    }

    internal void HitPlayer(Vector3 direction,bool head,float speed)
    {
        Strike(head?rag.p[Head]:(rag.p[ShoulderL]+rag.p[ShoulderR])*.5f,direction,speed);
    }

    void BindPose()
    {
        Tie();
        pelvisOff=Quaternion.Inverse(Frame(rag.p[HipL],rag.p[HipR],rag.p[Belly]))*J(HollowMesh.Pelvis).rotation;
        chestOff=Quaternion.Inverse(Frame(rag.p[ShoulderL],rag.p[ShoulderR],rag.p[Neck],rag.p[Belly]))*J(HollowMesh.Chest).rotation;
    }

    void Read(Vector3[] at)
    {
        for(int i=0;i<2;i++)
        {
            int o=i*HollowMesh.Side;
            at[HipL+i]=J(HollowMesh.Thigh+o).position;
            at[ShoulderL+i]=J(HollowMesh.Upper+o).position;
            at[ElbowL+i]=J(HollowMesh.Fore+o).position;
            at[WristL+i]=J(HollowMesh.Hand+o).position;
            at[KneeL+i]=J(HollowMesh.Calf+o).position;
            at[AnkleL+i]=J(HollowMesh.Foot+o).position;
            at[ToeL+i]=J(HollowMesh.Ball+o).position;
        }
        at[Belly]=J(HollowMesh.Belly).position;
        at[Neck]=J(HollowMesh.Neck).position;
        at[Head]=J(HollowMesh.Head).TransformPoint(0,.075f,.02f);
    }

    // Bones keep their length. The other links keep joints from folding further than a body can.
    void Tie()
    {
        var p=rag.p;
        float D(int a,int b)=>(p[a]-p[b]).magnitude;
        void Bone(int a,int b){float d=D(a,b);rag.Tie(a,b,d,d);}
        void Range(int a,int b,float rest,float min,float max)=>rag.Tie(a,b,rest*min,rest*max,rest*.96f);
        void Apart(int a,int b,float min,float slack=0)=>rag.Tie(a,b,min*scale,99,slack);
        // No two end up alike, and the two sides of one body differ as well.
        float Vary(int salt,float from,float to)
        {
            float h=Mathf.Sin((walker?.slot??0)*12.9898f+salt*78.233f)*437.585f;
            return Mathf.Lerp(from,to,h-Mathf.Floor(h));
        }
        // Distances of the standing body, whatever pose it died in.
        var l=Look.local;
        float upper=l[HollowMesh.Fore].magnitude*scale,fore=l[HollowMesh.Hand].magnitude*scale;
        float thigh=l[HollowMesh.Calf].magnitude*scale,calf=l[HollowMesh.Foot].magnitude*scale;
        float foot=l[HollowMesh.Ball].magnitude*scale;
        // Long and short backs differ by eight centimetres. One that is taken too short stays bent for good.
        var back=l[HollowMesh.Waist]+l[HollowMesh.Belly]+l[HollowMesh.Chest]+l[HollowMesh.Collar]+l[HollowMesh.Upper]-l[HollowMesh.Thigh];
        float trunk=back.magnitude*scale;
        float cross=(back+l[HollowMesh.Thigh]-l[HollowMesh.Thigh+HollowMesh.Side]).magnitude*scale;
        Bone(HipL,HipR);Bone(HipL,Belly);Bone(HipR,Belly);
        Bone(ShoulderL,ShoulderR);Bone(ShoulderL,Belly);Bone(ShoulderR,Belly);
        Bone(Neck,ShoulderL);Bone(Neck,ShoulderR);Bone(Neck,Belly);Bone(Neck,Head);
        Range(HipL,ShoulderL,trunk,.84f,1.03f);Range(HipR,ShoulderR,trunk,.84f,1.03f);
        Range(HipL,ShoulderR,cross,.84f,1.03f);Range(HipR,ShoulderL,cross,.84f,1.03f);
        for(int s=0;s<2;s++)
        {
            int t=1-s;
            Apart(Head,ShoulderL+s,.175f);
            rag.Tie(ShoulderL+s,ElbowL+s,upper,upper);
            rag.Tie(ElbowL+s,WristL+s,fore,fore);
            rag.Tie(HipL+s,KneeL+s,thigh,thigh);
            rag.Tie(KneeL+s,AnkleL+s,calf,calf);
            rag.Tie(AnkleL+s,ToeL+s,foot,foot);
            Apart(ShoulderL+s,WristL+s,.19f,(upper+fore)*Vary(1+s,.68f,.97f));
            Apart(HipL+s,AnkleL+s,.6f,(thigh+calf)*Vary(3+s,.86f,.985f));
            // The foot bends between pointed toes and a right angle.
            rag.Tie(KneeL+s,ToeL+s,calf*.98f,(calf+foot)*.975f,(calf+foot)*.93f);
            Apart(ElbowL+s,ShoulderL+t,.27f);Apart(ElbowL+s,Belly,.17f);
            Apart(WristL+s,Belly,.17f);Apart(WristL+s,HipL+s,.12f);Apart(WristL+s,HipL+t,.12f);Apart(WristL+s,Neck,.13f);
            Apart(KneeL+s,HipL+t,.26f);Apart(KneeL+s,Belly,.2f);
            // No deeper than this, or it folds onto its own knees and stays kneeling there.
            Apart(ShoulderL+s,KneeL+s,.8f*(trunk+thigh)/scale,(trunk+thigh)*Vary(5+s,.86f,.97f));
            Apart(KneeL+s,AnkleL+t,.12f);
        }
        Apart(Head,Belly,.42f);
        // Legs fall open, but not into the splits.
        rag.Tie(KneeL,KneeR,.14f*scale,.76f*scale);rag.Tie(AnkleL,AnkleR,.11f*scale,1.2f*scale);Apart(WristL,WristR,.08f);
        void Size(int i,float r)=>rag.radius[i]=r*scale;
        Size(HipL,.095f);Size(HipR,.095f);Size(Belly,.10f);Size(ShoulderL,.075f);Size(ShoulderR,.075f);
        Size(Neck,.075f);Size(Head,.095f);
        for(int s=0;s<2;s++)
        {
            Size(ElbowL+s,.045f);Size(WristL+s,.035f);Size(KneeL+s,.06f);Size(AnkleL+s,.055f);Size(ToeL+s,.02f);
        }
    }

    // Knees and elbows are hinges, and a thigh does not swing far behind the body.
    void Limits()
    {
        var p=rag.p;
        var right=(p[HipR]-p[HipL]).normalized;
        var ahead=Vector3.Cross(right,p[Belly]-(p[HipL]+p[HipR])*.5f).normalized;
        for(int s=0;s<2;s++)
        {
            var thigh=p[KneeL+s]-p[HipL+s];
            float back=-Vector3.Dot(thigh,ahead)-.42f*thigh.magnitude;
            if(back>0){rag.Shift(KneeL+s,ahead*(back*.6f),1);rag.Shift(HipL+s,ahead*(back*-.4f),1);}
            var outward=s==0?-right:right;
            float wide=Vector3.Dot(thigh,outward)-.72f*thigh.magnitude;
            if(wide>0){rag.Shift(KneeL+s,outward*(wide*-.6f),1);rag.Shift(HipL+s,outward*(wide*.4f),1);}
            Hinge(HipL+s,KneeL+s,AnkleL+s,J(HollowMesh.Thigh+s*HollowMesh.Side).rotation*Vector3.right);
            Hinge(ShoulderL+s,ElbowL+s,WristL+s,J(HollowMesh.Upper+s*HollowMesh.Side).rotation*Vector3.left);
        }
    }
    void Hinge(int a,int b,int c,Vector3 axis)
    {
        var p=rag.p;
        var span=p[c]-p[a];
        var way=Vector3.Cross(span,axis);
        // A limb that points along its own axis has no wrong side.
        float sure=way.magnitude/Mathf.Max(span.magnitude,.01f);
        if(sure<.35f) return;
        way.Normalize();
        float wrong=-Vector3.Dot(p[b]-(p[a]+p[c])*.5f,way);
        if(wrong<=0) return;
        // Eased back over a few steps, without speed: a twisted knee must not kick the body up.
        wrong=Mathf.Min(wrong*.4f,.006f)*sure;
        rag.Shift(b,way*(wrong*.5f),1);
        rag.Shift(a,way*(wrong*-.25f),1);rag.Shift(c,way*(wrong*-.25f),1);
    }

    static Quaternion Frame(Vector3 left,Vector3 right,Vector3 top)=>Frame(left,right,top,(left+right)*.5f);
    static Quaternion Frame(Vector3 left,Vector3 right,Vector3 top,Vector3 under)
    {
        var side=right-left;
        var up=top-under;
        var front=Vector3.Cross(side,up);
        return front.sqrMagnitude<1e-9f?Quaternion.identity:Quaternion.LookRotation(front,up);
    }

    // ---- What killed it ----

    // A bullet or a knife: most of it goes where it struck, the rest into the whole body.
    internal void Strike(Vector3 point,Vector3 way,float speed)
    {
        if(Aboard) return;
        limp=Mathf.Max(limp,Mathf.Clamp01(speed/5));
        for(int i=0;i<Points;i++)
        {
            float near=Mathf.Exp(-(rag.p[i]-point).sqrMagnitude/(.3f*.3f));
            // Feet stay behind, so it goes over instead of gliding off.
            float share=i>=AnkleL?.12f:i>=KneeL?.35f:.6f;
            rag.Push(i,(way+Vector3.up*.12f)*(speed*(share+.9f*near)));
        }
    }
    internal void Blast(Vector3 centre,float strength)
    {
        if(Aboard) return;
        limp=1;
        var middle=Middle;
        var over=Vector3.Cross(Vector3.up,middle-centre).normalized*Random.Range(1.5f,4)+Random.insideUnitSphere*2.5f;
        for(int i=0;i<Points;i++)
        {
            // It tumbles, and arms and legs trail behind.
            rag.Push(i,Vector3.Cross(over,rag.p[i]-middle)+Random.insideUnitSphere*(i>=ElbowL?1.6f:.4f));
            var away=rag.p[i]-centre;
            float near=1/(1+away.sqrMagnitude*.35f);
            rag.Push(i,(away.normalized+Vector3.up*.4f)*(strength*(2.4f+3.6f*near)));
        }
    }
    internal float Reach(Vector3 point)
    {
        if(Aboard) return float.PositiveInfinity;
        float best=float.PositiveInfinity;
        for(int i=0;i<Points;i++) if(!rag.gone[i]) best=Mathf.Min(best,(rag.p[i]-point).sqrMagnitude);
        return Mathf.Sqrt(best);
    }
    // The joint above which a shot took this one: 0 for the trunk and the head.
    internal int LimbAt(Vector3 point)
    {
        float best=.17f*.17f;
        int limb=0;
        for(int s=0;s<2;s++)
        {
            int o=s*HollowMesh.Side;
            Try(ShoulderL+s,ElbowL+s,HollowMesh.Upper+o,.45f);
            Try(ElbowL+s,WristL+s,HollowMesh.Fore+o,0);
            Try(KneeL+s,AnkleL+s,HollowMesh.Calf+o,0);
        }
        return limb;
        void Try(int a,int b,int joint,float start)
        {
            var line=rag.p[b]-rag.p[a];
            float t=Mathf.Clamp(Vector3.Dot(point-rag.p[a],line)/line.sqrMagnitude,start,1.3f);
            float d=(rag.p[a]+line*t-point).sqrMagnitude;
            if(d<best){best=d;limb=joint;}
        }
    }
    internal Vector3 Speed(int joint)=>Aboard?Vector3.zero:rag.Speed(PointOf(joint));
    static int PointOf(int joint)
    {
        int side=joint>=HollowMesh.Collar+HollowMesh.Side?1:0;
        return (joint-(side==1?HollowMesh.Side:0)) switch {
            HollowMesh.Upper=>ShoulderL+side,HollowMesh.Fore=>ElbowL+side,HollowMesh.Calf=>KneeL+side,_=>Neck};
    }
    internal void Lose(int joint)
    {
        actor.Sever(joint,true);
        int side=joint>=HollowMesh.Collar+HollowMesh.Side?1:0;
        switch(joint-(side==1?HollowMesh.Side:0))
        {
            case HollowMesh.Head:rag.gone[Head]=true;break;
            case HollowMesh.Upper:rag.gone[ElbowL+side]=rag.gone[WristL+side]=true;break;
            case HollowMesh.Fore:rag.gone[WristL+side]=true;break;
            case HollowMesh.Calf:rag.gone[AnkleL+side]=rag.gone[ToeL+side]=true;break;
        }
    }
    internal Vector3 NeckEnd=>J(HollowMesh.Head).position;

    // ---- Every frame ----
    internal void Move(bool known,int round,float distance,float dt)
    {
        // Follow the clock of the match while it still counts this villager.
        if(known)
        {
            dt=Mathf.Clamp(walker.fall-lastFall,0,.3f);
            lastFall=walker.fall;
        }
        walkerKnown=known;
        Age+=dt;
        if(sinking>=0) sinking+=dt;
        if(Aboard)
        {
            if(known) actor.Pose(walker,round,distance);
            return;
        }
        // Lifted by the wind. A guest works that out from the shot, which may arrive later.
        if(known && walker.fling!=flung)
        {
            if(flung==Vector3.zero)
            {
                limp=1;
                for(int i=0;i<Points;i++) rag.Push(i,walker.fling-rag.Speed(i)*.5f+Random.insideUnitSphere*(i>=ElbowL?2.6f:.8f));
            }
            flung=walker.fling;
        }
        actor.Redress(distance);
        if(rag.Asleep && sinking<0) return;
        float grip=known?Mathf.Clamp01(1-lastFall/Tension)*(1-limp):0;
        if(grip>0)
        {
            actor.Pose(walker,round,distance);
            Read(target);
        }
        Fall(dt,grip);
    }

    internal void Fall(float dt,float grip=0)
    {
        // Only a trunk that is down may stick to the ground. One that stands on its head falls over first.
        float low=Mathf.Min(Mathf.Min(rag.p[HipL].y,rag.p[HipR].y),Mathf.Min(rag.p[ShoulderL].y,rag.p[ShoulderR].y));
        float high=Mathf.Max(Mathf.Max(rag.p[HipL].y,rag.p[HipR].y),Mathf.Max(rag.p[ShoulderL].y,rag.p[ShoulderR].y));
        rag.Down=high-low<.34f*scale;
        // Once it is down the last tension goes: knees and elbows open and the body sags flat.
        // Whoever slid down a wall stays sitting there.
        bool leans=false;
        for(int i=0;i<=Head;i++) leans|=rag.Leans(i);
        rag.Easing=rag.Down || !leans;
        if(rag.Easing && rag.Age>(rag.Down?.55f:1)) rag.Slack=Mathf.Min(1,rag.Slack+dt*.6f);
        rag.Bridged=rag.Easing && rag.Slack>.15f && rag.Age<5 && rag.Hangs(HipL) && rag.Hangs(HipR);
        rag.Middle=(rag.p[HipL]+rag.p[HipR])*.5f;
        ease=1-Mathf.Exp(-4*dt);
        rag.Advance(dt,target,.3f*grip*grip);
        Write();
    }
    internal bool Landed
    {
        get{if(rag.Thud<1.6f || Age<.15f) return false;rag.Thud=0;return true;}
    }
    internal bool Under(out Vector3 point,out Vector3 normal)
    {
        bool lies=rag.Lies(Belly,out point,out normal) || rag.Lies(HipL,out point,out normal) || rag.Lies(ShoulderL,out point,out normal) || rag.Lies(ShoulderR,out point,out normal);
        return lies;
    }
    // Stays at the side of the street until the next round.
    internal bool Remains;
    internal void Sink(){if(sinking<0) sinking=0;}

    void Write()
    {
        var body=root;
        float down=sinking>0?Mathf.SmoothStep(0,1,sinking/.8f)*.55f:0;
        Vector3 At(int i)=>rag.At(i)+Vector3.down*down;
        var middle=(At(HipL)+At(HipR))*.5f;
        // The root only carries the bounds.
        body.position=middle+Vector3.down*(.9f*scale);
        var pelvis=Frame(At(HipL),At(HipR),At(Belly))*pelvisOff;
        var chest=Frame(At(ShoulderL),At(ShoulderR),At(Neck),At(Belly))*chestOff;
        J(HollowMesh.Pelvis).rotation=pelvis;
        J(HollowMesh.Pelvis).position=middle-pelvis*(Look.hips*scale);
        J(HollowMesh.Waist).rotation=Quaternion.Slerp(pelvis,chest,.33f);
        J(HollowMesh.Belly).rotation=Quaternion.Slerp(pelvis,chest,.66f);
        J(HollowMesh.Chest).rotation=chest;
        // The neck takes half of the turn of the head.
        var skull=At(Head)-At(Neck);
        Point(HollowMesh.Neck,Vector3.up,Vector3.Slerp(chest*Vector3.up,skull.normalized,.5f));
        if(!rag.gone[Head]) Point(HollowMesh.Head,Vector3.up,skull);
        for(int s=0;s<2;s++)
        {
            int o=s*HollowMesh.Side;
            Point(HollowMesh.Upper+o,Vector3.down,At(ElbowL+s)-At(ShoulderL+s));
            Point(HollowMesh.Fore+o,Vector3.down,At(WristL+s)-At(ElbowL+s));
            Point(HollowMesh.Thigh+o,Vector3.down,At(KneeL+s)-At(HipL+s));
            Point(HollowMesh.Calf+o,Vector3.down,At(AnkleL+s)-At(KneeL+s));
            Point(HollowMesh.Foot+o,Look.local[HollowMesh.Ball+o],At(ToeL+s)-At(AnkleL+s));
            Untwist(HollowMesh.Upper+o,Vector3.down,chest);
            Untwist(HollowMesh.Fore+o,Vector3.down,J(HollowMesh.Upper+o).rotation);
            Untwist(HollowMesh.Thigh+o,Vector3.down,pelvis);
            Untwist(HollowMesh.Calf+o,Vector3.down,J(HollowMesh.Thigh+o).rotation);
            Untwist(HollowMesh.Foot+o,Look.local[HollowMesh.Ball+o].normalized,J(HollowMesh.Calf+o).rotation);
            // Toes and hands go slack too.
            J(HollowMesh.Ball+o).localRotation=Quaternion.Slerp(J(HollowMesh.Ball+o).localRotation,Quaternion.identity,ease);
            // Fingers lie on the ground instead of in it.
            if(rag.gone[WristL+s] || !rag.Lies(WristL+s,out var floor,out var normal)) continue;
            var hand=J(HollowMesh.Hand+o);
            var tips=hand.rotation*Vector3.down*(.15f*scale);
            float deep=.012f-Vector3.Dot(hand.position+Vector3.up*down+tips-floor,normal);
            if(deep>0) Point(HollowMesh.Hand+o,Vector3.down,tips+normal*deep);
        }
        if(rag.Asleep) return;
        for(int i=0;i<Points;i++)
        {
            var joint=J(HollowMesh.FleshAt[i]);
            astray[i]=At(i)-(i==Head?joint.TransformPoint(0,.075f,.02f):joint.position);
        }
    }
    // Turns a joint the shortest way, so that it keeps the twist it had.
    void Point(int joint,Vector3 axis,Vector3 way)
    {
        if(way.sqrMagnitude<1e-8f) return;
        var bone=J(joint);
        // Kept at length one: the rounding of hundreds of turns would add up.
        bone.rotation=(Quaternion.FromToRotation(bone.rotation*axis,way)*bone.rotation).normalized;
    }

    // A limb that rolls over the ground winds up around its own bone, until the skin wrings like a towel.
    // What it is turned past a shoulder or a hip goes back, a little every frame. All limbs hang along
    // their parent at rest.
    void Untwist(int joint,Vector3 axis,Quaternion parent)
    {
        var bone=J(joint);
        var now=bone.rotation;
        var way=now*axis;
        var easy=Quaternion.FromToRotation(parent*axis,way)*parent;
        var side=Mathf.Abs(axis.x)<.7f?Vector3.right:Vector3.up;
        float turn=Vector3.SignedAngle(Vector3.ProjectOnPlane(easy*side,way),Vector3.ProjectOnPlane(now*side,way),way);
        float over=Mathf.Abs(turn)-30;
        if(over>0) bone.rotation=(Quaternion.AngleAxis(-Mathf.Sign(turn)*Mathf.Min(over,7),way)*now).normalized;
    }

    // Gives the actor back to the pool.
    internal Hollow Release()
    {
        var body=actor;
        body.Restore();
        actor=null;walker=null;root=null;joints=null;Look=null;
        return body;
    }
}
