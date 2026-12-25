using UnityEngine;

// One hell mus, posed every frame from the simulation's Walker: bounding wingbeats, wings folded
// for the dive, claws thrown forward in a strike, pecking at the mussenvoer and a dead drop out of
// the sky. The simulation gives the place, the speed, the flapping and the folding; leaning into a
// turn and the nose up or down follow from the speed. SparrowPose turns that into joints.
// Each bird carries a small ember point light (no shadows); WatchView switches on only the
// nearest few.
internal sealed class Sparrow:IBeast
{
    public NightWatch.Walker Owner {get;private set;}
    readonly BeastMesh mesh;
    readonly SparrowPose pose=new();
    readonly Transform root;
    readonly Transform[] bone;
    readonly SkinnedMeshRenderer[] level;
    readonly Material skin;
    readonly Light glow;
    readonly float glowSeed;
    float size=1,heading,turn,beat,flap,tuck,stand,pitch,roll,rest;
    // True in the frame that the wings start down.
    internal bool Beats {get;private set;}

    public Sparrow(Transform parent,int seed)
    {
        glowSeed=seed*.731f+1.37f;
        mesh=BeastMesh.Get("Sparrow");
        int count=mesh.at.Length;
        root=new GameObject("Sparrow").transform;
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
            body.localBounds=new Bounds(Vector3.zero,new Vector3(3.6f,3.4f,2.8f));
        }
        var lamp=new GameObject("Sparrow light");
        lamp.transform.SetParent(root,false);
        lamp.transform.localPosition=new Vector3(0,-.55f,.35f);
        glow=lamp.AddComponent<Light>();
        glow.type=LightType.Point;
        glow.range=5.5f;
        glow.shadows=LightShadows.None;
        glow.color=new Color(1f,.42f,.16f);
        glow.intensity=0f;
        glow.enabled=false;
    }

    public void Deactivate()
    {
        Owner=null;
        if(glow.enabled) glow.enabled=false;
        root.gameObject.SetActive(false);
    }

    public void Pose(NightWatch.Walker e,float distance,bool lit)
    {
        if(!root.gameObject.activeSelf) root.gameObject.SetActive(true);
        var flat=e.Flat;
        float yaw=Mathf.Atan2(flat.x,flat.z)*Mathf.Rad2Deg,dt=Time.deltaTime;
        bool dead=e.hp<=0,eats=!dead && e.attack==NightWatch.Attack.Eat;
        float speed=e.velocity.magnitude;
        // The nose follows the flight, and comes up when it hangs on its wings.
        float nose=Mathf.Lerp(-26,speed>.1f?-Mathf.Asin(Mathf.Clamp(e.velocity.y/speed,-1,1))*Mathf.Rad2Deg*.8f-6:0,Mathf.Clamp01(speed/6));
        bool fresh=Owner!=e;
        if(fresh)
        {
            Owner=e;
            size=.9f+.035f*(e.slot%4);
            root.localScale=Vector3.one*size;
            heading=yaw;
            turn=roll=rest=0;
            beat=e.slot*.37f;
            flap=e.gait;tuck=e.vault;stand=eats?1:0;pitch=nose;
        }
        float Ease(float value,float target,float rate)=>Mathf.Lerp(value,target,1-Mathf.Exp(-rate*dt));
        if(dt>0)
        {
            turn=Ease(turn,dead?0:Mathf.Clamp(Mathf.DeltaAngle(heading,yaw)/dt,-220,220),7);
            heading=yaw;
        }
        float swing=dead?0:e.swing;
        // The claws arrive at .46 on the clock and trail behind again soon after.
        float claws=Fall(swing,.84f,.60f)*(1-Fall(swing,.40f,.15f));
        stand=Mathf.MoveTowards(stand,eats?1:0,dt*(eats?3.5f:6));
        flap=Ease(flap,dead?0:Mathf.Max(e.gait,claws),12);
        tuck=Ease(tuck,dead?0:e.vault,14);
        float peck=eats && stand>=1?SparrowPose.Peck(e.age,e.slot):0;
        pitch=Ease(pitch,Mathf.Lerp(Mathf.Lerp(nose,-30,claws),-24+46*peck,stand),stand>.5f?20:9);
        // Hard strokes when it climbs or hangs still, easy ones on its round.
        float before=beat;
        beat+=dt*(3+1.3f*Mathf.Clamp01(e.velocity.y/5)+1.2f*(1-Mathf.Clamp01(speed/5))+claws);
        Beats=!dead && flap>.5f && tuck<.5f && stand<.5f && Mathf.Floor(before-.25f)!=Mathf.Floor(beat-.25f);

        // Shot: it rolls over while it drops and comes to rest on its back.
        float side=Side(e),lift=0;
        if(dead)
        {
            bool down=e.fling==Vector3.zero;
            roll=Mathf.MoveTowards(roll,164,dt*300);
            rest=Mathf.MoveTowards(rest,down?1:0,dt*7);
            pitch=Ease(pitch,down?-4:34,down?12:4);
            lift=.22f*rest*size-Mathf.Max(0,e.fall-2.1f)*.6f;
        }
        float limp=dead?Mathf.SmoothStep(0,1,e.fall/.22f):0;
        float bend=Mathf.Clamp(turn*.12f,-24,24)*(1-stand);
        float flinch=dead?0:Mathf.Clamp01(e.stagger/.19f)*Mathf.Sin(e.stagger*46f+e.slot);
        pose.Solve(new SparrowPose.State
        {
            beat=beat,flap=flap*(1-limp),tuck=tuck*(1-limp),stand=stand*(1-limp),claws=claws,
            scream=Mathf.Clamp01(Mathf.Max(claws,.7f*tuck)+(dead?.4f*(1-rest):0)+Mathf.Abs(flinch)*.5f),
            peck=peck,limp=limp,pitch=pitch,bend=bend,time=e.age+e.slot*1.7f
        });
        for(int i=0;i<bone.Length;i++) bone[i].localRotation=pose.turn[i];

        // It leans into a turn like an aeroplane, and rises on every stroke.
        float bank=Mathf.Clamp(-turn*.36f,-48,48)*(1-stand)+flinch*16+roll*side;
        float bob=-.06f*Mathf.Sin(2*Mathf.PI*beat)*flap*(1-stand)*(1-limp)-(1-size)*NightWatch.SparrowStand*stand;
        root.localPosition=e.PoseOrigin+Vector3.up*(lift+bob);
        root.localRotation=Quaternion.LookRotation(flat,Vector3.up)*Quaternion.Euler(pitch,0,bank);

        bool near=distance<20f;
        level[0].enabled=near;
        level[1].enabled=!near;
        // The fire inside flickers like a coal and goes out with the bird.
        float coal=Mathf.PerlinNoise(glowSeed,Time.time*5.5f);
        float fire=dead?1-.94f*Mathf.SmoothStep(0,1,(e.fall-.1f)/1.6f):1;
        skin.SetColor("_EmissionColor",Color.white*((1.7f+.9f*coal+.9f*Mathf.Max(claws,tuck))*fire));
        bool on=lit && !dead && distance<34f;
        if(glow.enabled!=on) glow.enabled=on;
        if(on) glow.intensity=(1f+.4f*coal+.6f*tuck)*(1f-.35f*Mathf.Clamp01(distance/34f));
    }

    // Rolls away from the shot that killed it.
    static float Side(NightWatch.Walker e)
    {
        var f=e.Flat;
        float right=Vector3.Dot(e.LastHitPoint-e.PoseOrigin,new Vector3(f.z,0,-f.x));
        return e.LastHitTime>0 && Mathf.Abs(right)>.03f && Mathf.Abs(right)<1.6f?Mathf.Sign(right):e.slot%2==0?1:-1;
    }

    // Eases from 0 to 1 while a value counts down.
    static float Fall(float x,float from,float to)=>Mathf.SmoothStep(0,1,(from-x)/(from-to));
}
