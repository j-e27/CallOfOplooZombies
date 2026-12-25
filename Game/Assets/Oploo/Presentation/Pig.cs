using UnityEngine;

// One hell pig, posed every frame from the simulation's Walker: it trots, scrapes the ground, gallops
// in a straight line, shakes its head after a wall, stands panting, bites, eats the mussenvoer and
// drops on its side. PigPose turns that into joints. No light of its own: the cracks glow enough.
internal sealed class Pig:IBeast
{
    public NightWatch.Walker Owner {get;private set;}
    readonly BeastMesh mesh;
    readonly PigPose pose;
    readonly Transform root;
    readonly Transform[] bone;
    readonly SkinnedMeshRenderer[] level;
    readonly Material skin;
    readonly float glowSeed;
    float size=1,heading,turn,stride,travel,gait,gallop,scrape,daze,pant,eat,carried;
    // True in the frame that a hoof comes down, or rakes the ground.
    internal bool Beats {get;private set;}
    internal bool Rakes {get;private set;}

    public Pig(Transform parent,int seed)
    {
        glowSeed=seed*.617f+4.1f;
        mesh=BeastMesh.Get("Pig");
        pose=new PigPose(mesh.at);
        int count=mesh.at.Length;
        root=new GameObject("Pig").transform;
        root.SetParent(parent,false);
        bone=new Transform[count];
        for(int i=0;i<count;i++)
        {
            int p=mesh.parent[i];
            bone[i]=new GameObject("Joint "+i).transform;
            bone[i].SetParent(p<0?root:bone[p],false);
            bone[i].localPosition=p<0?mesh.at[i]:mesh.at[i]-mesh.at[p];
        }
        skin=new Material(mesh.skin);
        level=new SkinnedMeshRenderer[mesh.detail.Length];
        for(int d=0;d<level.Length;d++)
        {
            var item=new GameObject("Body "+d);
            item.transform.SetParent(root,false);
            var body=level[d]=item.AddComponent<SkinnedMeshRenderer>();
            body.sharedMesh=mesh.detail[d];
            body.sharedMaterial=skin;
            body.bones=bone;
            body.rootBone=root;
            body.localBounds=new Bounds(new Vector3(0,.5f,.1f),new Vector3(1.6f,2,2.6f));
        }
    }

    public void Deactivate()
    {
        Owner=null;
        root.gameObject.SetActive(false);
    }

    public void Pose(NightWatch.Walker e,float distance)
    {
        if(!root.gameObject.activeSelf) root.gameObject.SetActive(true);
        var flat=e.Flat;
        float yaw=Mathf.Atan2(flat.x,flat.z)*Mathf.Rad2Deg,dt=Time.deltaTime;
        bool dead=e.hp<=0,charges=!dead && e.attack==NightWatch.Attack.Charge && e.swing>0;
        bool scrapes=charges && e.swing>2,runs=charges && e.swing>1 && !scrapes,dazed=charges && e.swing>.5f && e.swing<=1;
        bool puffs=charges && e.swing<=.5f,eats=!dead && e.attack==NightWatch.Attack.Eat;
        if(Owner!=e)
        {
            Owner=e;
            size=.96f+.04f*(e.slot%4);
            root.localScale=Vector3.one*size;
            heading=yaw;
            turn=carried=0;
            stride=e.slot*.37f;
            travel=e.travel;
            gait=dead?0:e.gait;
            gallop=runs?1:0;scrape=scrapes?1:0;daze=dazed?1:0;pant=puffs?1:0;eat=eats?1:0;
        }
        float Ease(float value,float target,float rate)=>Mathf.Lerp(value,target,1-Mathf.Exp(-rate*dt));
        if(dt>0)
        {
            turn=Ease(turn,dead?0:Mathf.Clamp(Mathf.DeltaAngle(heading,yaw)/dt,-240,240),8);
            heading=yaw;
        }
        float moved=Mathf.Clamp(e.travel-travel,0,2);
        travel=e.travel;
        gait=Ease(gait,dead || scrapes || dazed || puffs || eats?0:runs?1:e.gait,14);
        // It breaks into a gallop when it charges, and catches up with one from far away.
        gallop=Ease(gallop,runs?1:0,9);
        scrape=Mathf.MoveTowards(scrape,scrapes?1:0,dt*7);
        daze=Mathf.MoveTowards(daze,dazed?1:0,dt*(dazed?12:3));
        pant=Mathf.MoveTowards(pant,puffs || dazed && e.swing<.7f?1:0,dt*3);
        eat=Mathf.MoveTowards(eat,eats?1:0,dt*(eats?3:6));

        float before=stride,time=e.age+e.slot*1.7f,rate=time*PigPose.PawRate;
        stride+=moved/(size*Mathf.Lerp(PigPose.TrotStride,PigPose.GallopStride,gallop));
        Beats=!dead && gait>.3f && Mathf.Floor(before*2)!=Mathf.Floor(stride*2);
        Rakes=scrape>.6f && Mathf.Floor(rate)!=Mathf.Floor(rate-dt*PigPose.PawRate);

        // The teeth close at .45 on the clock.
        float swing=dead || charges?0:e.swing;
        float wind=Fall(swing,.84f,.66f)*(1-Fall(swing,.58f,.46f)),snap=Fall(swing,.58f,.46f)*(1-Fall(swing,.40f,.12f));
        if(swing<=0) wind=snap=0;
        float since=Time.time-e.LastHitTime;
        float jerk=!dead && e.LastHitTime>0 && since<.3f?-(1-since/.3f)*Side(e):0;

        // Shot: the legs give way and it falls on its side, sliding on when it was running.
        float limp=dead?Mathf.SmoothStep(0,1,e.fall/.3f):0,down=dead?Fallen(e.fall):0,side=Side(e);
        if(dead && carried<1){carried=Mathf.Min(1,carried+dt*2);}
        float roll=88*down*side,sink=Mathf.Max(0,e.fall-2.1f)*.6f;
        pose.Solve(new PigPose.State
        {
            stride=stride,gait=gait*(1-limp),gallop=gallop,scrape=scrape*(1-limp),wind=wind,snap=snap,eat=Mathf.SmoothStep(0,1,eat)*(1-limp),
            daze=daze*(1-limp),pant=pant*(1-limp),limp=limp,bend=Mathf.Clamp(turn*.16f,-26,26),flinch=jerk,time=time
        });
        bone[0].localPosition=pose.hips;
        for(int i=0;i<bone.Length;i++) bone[i].localRotation=pose.turn[i];

        // Out of the ground like everybody else, and a lean into the turn.
        float rise=1-Mathf.SmoothStep(0,1,e.age/.65f);
        float bank=Mathf.Clamp(-turn*.07f,-12,12)*gait*(1-limp);
        var right=new Vector3(flat.z,0,-flat.x);
        // On its side it rests on its flank, a bit away from where it stood.
        root.localPosition=e.PoseOrigin+Vector3.up*(.19f*size*Mathf.Sin(Mathf.Abs(roll)*Mathf.Deg2Rad)-1.2f*rise-sink)
            +right*(side*.28f*size*down)+flat*(.45f*gallop*(dead?1-(1-carried)*(1-carried):0));
        root.localRotation=Quaternion.LookRotation(flat,Vector3.up)*Quaternion.Euler(0,0,bank+roll);

        bool near=distance<20f;
        level[0].enabled=near;
        level[1].enabled=!near;
        // The fire inside flares up when it is about to charge, and goes out with the pig.
        float coal=Mathf.PerlinNoise(glowSeed,Time.time*4.5f);
        float fire=dead?1-.95f*Mathf.SmoothStep(0,1,(e.fall-.1f)/1.6f):1;
        skin.SetColor("_EmissionColor",Color.white*((1.3f+.7f*coal+1.6f*Mathf.Max(scrape,gallop))*fire));
    }

    // Falls away from the shot that killed it.
    static float Side(NightWatch.Walker e)
    {
        var f=e.Flat;
        float right=Vector3.Dot(e.LastHitPoint-e.PoseOrigin,new Vector3(f.z,0,-f.x));
        return e.LastHitTime>0 && Mathf.Abs(right)>.03f && Mathf.Abs(right)<1?Mathf.Sign(right):e.slot%2==0?1:-1;
    }
    // Over it goes, with a small bounce.
    static float Fallen(float t)
    {
        t=Mathf.Clamp01((t-.08f)/.42f);
        return t<.75f?t*t/(.75f*.75f):1-.06f*Mathf.Sin((t-.75f)/.25f*Mathf.PI);
    }
    // Eases from 0 to 1 while a value counts down.
    static float Fall(float x,float from,float to)=>Mathf.SmoothStep(0,1,(from-x)/(from-to));
}
