using System.IO;
using UnityEngine;

// The sparrow's body from tools/characters/build_sparrow.py: a skinned mesh with a detailed
// and a far level. Every joint rests unrotated, so a pose is just one angle per joint.
internal sealed class SparrowMesh
{
    static SparrowMesh loaded;
    internal static SparrowMesh Get=>loaded!=null && loaded.detail[0]?loaded:loaded=new SparrowMesh();

    internal readonly int[] parent;
    internal readonly Vector3[] at;
    internal readonly Mesh[] detail;
    internal readonly Material skin;

    SparrowMesh()
    {
        using var file=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Sparrow/sparrow").bytes));
        if(new string(file.ReadChars(4))!="OPD1") throw new InvalidDataException("Sparrow/sparrow");
        Vector3 V()=>new(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());
        int count=file.ReadInt32();
        parent=new int[count];
        at=new Vector3[count];
        var bind=new Matrix4x4[count];
        for(int i=0;i<count;i++)
        {
            parent[i]=file.ReadInt32();
            at[i]=V();
            bind[i]=Matrix4x4.Translate(-at[i]);
        }
        detail=new Mesh[file.ReadInt32()];
        for(int d=0;d<detail.Length;d++)
        {
            int points=file.ReadInt32(),corners=file.ReadInt32();
            var position=new Vector3[points];
            var normal=new Vector3[points];
            var uv=new Vector2[points];
            var weight=new BoneWeight[points];
            for(int i=0;i<points;i++)
            {
                position[i]=V();
                normal[i]=V();
                uv[i]=new(file.ReadSingle(),file.ReadSingle());
            }
            for(int i=0;i<points;i++)
            {
                var b=file.ReadBytes(8);
                weight[i]=new BoneWeight{boneIndex0=b[0],boneIndex1=b[1],boneIndex2=b[2],boneIndex3=b[3],
                    weight0=b[4]/255f,weight1=b[5]/255f,weight2=b[6]/255f,weight3=b[7]/255f};
            }
            var index=new int[corners];
            for(int i=0;i<corners;i++) index[i]=file.ReadUInt16();
            var mesh=new Mesh{name="Sparrow "+d,vertices=position,normals=normal,uv=uv,boneWeights=weight,bindposes=bind,triangles=index};
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            detail[d]=mesh;
        }
        skin=new Material(Resources.Load<Material>("Sparrow/Sparrow"));
        skin.SetTexture("_BaseMap",Resources.Load<Texture2D>("Sparrow/sparrow_albedo"));
        skin.SetTexture("_BumpMap",Resources.Load<Texture2D>("Sparrow/sparrow_normal"));
        var mask=Resources.Load<Texture2D>("Sparrow/sparrow_mask");
        skin.SetTexture("_MetallicGlossMap",mask);
        skin.SetTexture("_OcclusionMap",mask);
        skin.SetTexture("_EmissionMap",Resources.Load<Texture2D>("Sparrow/sparrow_glow"));
    }
}

// One sparrow, posed every frame from the simulation's Walker: a rotary gallop with planted
// paws, the crouch, leap and snap of an attack, a flinch and a tumble onto its side. All poses
// are made in the side view of the body (degrees around x); turning adds a bend in the spine.
// Each sparrow carries a small ember point light (no shadows); WatchView switches on only the
// nearest few.
internal sealed class Sparrow
{
    // Joints in the order of the file. A front leg has five joints, a hind leg four.
    const int Loin=0,Pelvis=1,Chest=2,Neck=3,Head=4,Jaw=5,Ear=6,Tail=8,Fore=11,Hind=21;
    // How far a paw travels either way of its rest place, and the share of a stride it stands.
    const float Reach=.26f,Stand=.27f,Stride=2*Reach/Stand;
    // When each paw lands, as a share of the stride: fore left, fore right, hind left, hind right.
    static readonly float[] landing={.40f,.52f,.0f,.10f};

    internal NightWatch.Walker Owner {get;private set;}
    readonly SparrowMesh mesh;
    readonly Transform root;
    readonly Transform[] bone;
    readonly SkinnedMeshRenderer[] level;
    readonly Material skin;
    readonly Light glow;
    readonly float glowSeed;
    // Angle and place of every joint in the side view (x stays put).
    readonly float[] angle;
    readonly Vector2[] place;
    float size=1,turn,heading;

    public Sparrow(Transform parent,int seed)
    {
        glowSeed=seed*.731f+1.37f;
        mesh=SparrowMesh.Get;
        int count=mesh.at.Length;
        root=new GameObject("Sparrow").transform;
        root.SetParent(parent,false);
        bone=new Transform[count];
        angle=new float[count];
        place=new Vector2[count];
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
            body.localBounds=new Bounds(new Vector3(0,.5f,0),new Vector3(2.2f,1.8f,2.4f));
        }
        var lamp=new GameObject("Sparrow light");
        lamp.transform.SetParent(root,false);
        lamp.transform.localPosition=new Vector3(0,.40f,.34f);
        glow=lamp.AddComponent<Light>();
        glow.type=LightType.Point;
        glow.range=4.4f;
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
        float yaw=Mathf.Atan2(flat.x,flat.z)*Mathf.Rad2Deg;
        if(Owner!=e)
        {
            Owner=e;
            size=.95f+.035f*(e.slot%4);
            root.localScale=Vector3.one*size;
            turn=0;
            heading=yaw;
        }
        bool dead=e.hp<=0;
        // Degrees per second, eased: the body leans into a bend and looks where it is going.
        float dt=Time.deltaTime;
        if(dt>0)
        {
            float rate=dead?0:Mathf.Clamp(Mathf.DeltaAngle(heading,yaw)/dt,-260,260);
            turn=Mathf.Lerp(turn,rate,1-Mathf.Exp(-9*dt));
            heading=yaw;
        }

        float stride=e.travel/(Stride*size)+e.slot*.271f;
        float gait=Mathf.Clamp01(e.gait),swing=dead?0:e.swing;
        float crouch=0,leap=0,bite=0,snap=0;
        if(swing>0)
        {
            // The bite lands at .45: sink, spring with the jaws open, snap shut, land.
            crouch=Fall(swing,.84f,.70f)*(1-Fall(swing,.66f,.56f));
            leap=Fall(swing,.66f,.54f)*(1-Fall(swing,.44f,.28f));
            bite=Fall(swing,.84f,.56f)*(1-Fall(swing,.47f,.41f));
            snap=Fall(swing,.45f,.40f)*(1-Fall(swing,.22f,.05f));
            gait*=1-Mathf.Max(crouch,leap);
        }
        // Death: the front legs give way first, then the body rolls onto its side.
        float buckle=dead?Rise(e.fall,0,.16f):0,roll=dead?Rise(e.fall,.08f,.42f):0;
        gait*=1-buckle;
        Body(stride,gait,crouch,leap,bite,snap,buckle,roll,e.slot);
        for(int i=0;i<4;i++) Leg(i,stride,gait,crouch,leap,roll,e.fall);

        float flinch=dead?0:Mathf.Clamp01(e.stagger/.19f)*Mathf.Sin(e.stagger*46f+e.slot);
        float bend=Mathf.Clamp(turn*.07f,-14,14)*(1-buckle);
        float shake=snap*Mathf.Sin(swing*75f)*16f;
        for(int i=0;i<bone.Length;i++)
        {
            int p=mesh.parent[i];
            bone[i].localRotation=Quaternion.Euler(p<0?angle[i]:angle[i]-angle[p],0,0);
        }
        bone[Loin].localPosition=new Vector3(0,place[Loin].x,place[Loin].y);
        Twist(Pelvis,-bend*.5f,0);
        Twist(Chest,bend*.4f+flinch*5,flinch*4);
        Twist(Neck,bend*.8f+flinch*14+shake*.4f,0);
        Twist(Head,bend*.7f+flinch*10+shake,shake*.5f-bend*.4f+roll*Side(e)*8);
        for(int i=0;i<3;i++) Twist(Tail+i,-bend*.9f+Mathf.Sin(stride*6.283f+i*-.9f)*(3+3*gait),0);

        float side=Side(e),sink=dead?Mathf.Max(0,e.fall-1.2f)*.5f:0;
        float hop=.15f*Fall(swing,.65f,.52f)*(1-Fall(swing,.46f,.30f));
        if(swing<=0) hop=0;
        // Leaning into a turn, as far as the speed asks for.
        float lean=Mathf.Clamp(-turn*.075f,-15,15)*gait+flinch*4;
        var look=Quaternion.LookRotation(flat,Vector3.up);
        root.localPosition=e.PoseOrigin+Vector3.up*(hop+(.105f*roll)*size-sink)+look*new Vector3(.36f*roll*side*size,0,0);
        root.localRotation=look*Quaternion.Euler(0,-24*roll*side,86*roll*side+lean);

        bool near=distance<13f;
        level[0].enabled=near;
        level[1].enabled=!near;
        // The fire inside flickers like a coal and goes out with the sparrow.
        float coal=Mathf.PerlinNoise(glowSeed,Time.time*5.5f);
        float fire=dead?1-.94f*Rise(e.fall,.1f,1.3f):1;
        skin.SetColor("_EmissionColor",Color.white*((1.7f+.9f*coal+.8f*bite)*fire));
        bool on=lit && !dead && distance<34f;
        if(glow.enabled!=on) glow.enabled=on;
        if(on)
            // Kept low: sparrows run side by side, and this light sits very close to the next one.
            glow.intensity=(.75f+.3f*coal)*(1f-.35f*Mathf.Clamp01(distance/34f));
    }

    // Falls away from the shot that killed it: 1 onto its left side, -1 onto its right.
    static float Side(NightWatch.Walker e)
    {
        var f=e.Flat;
        float right=Vector3.Dot(e.LastHitPoint-e.position,new Vector3(f.z,0,-f.x));
        return e.LastHitTime>0 && Mathf.Abs(right)>.03f && Mathf.Abs(right)<1?Mathf.Sign(right):e.slot%2==0?1:-1;
    }

    void Twist(int joint,float yaw,float roll)=>
        bone[joint].localRotation=Quaternion.Euler(0,yaw,roll)*bone[joint].localRotation;

    static float Rise(float x,float from,float to)=>Mathf.SmoothStep(0,1,(x-from)/(to-from));
    // The same for a value that counts down.
    static float Fall(float x,float from,float to)=>Mathf.SmoothStep(0,1,(from-x)/(from-to));
    static float Wave(float t,float peak)=>Mathf.Cos(2*Mathf.PI*(t-peak));

    // Turns a side view offset (up, ahead) by an angle.
    static Vector2 Turn(Vector2 v,float degrees)
    {
        float c=Mathf.Cos(degrees*Mathf.Deg2Rad),s=Mathf.Sin(degrees*Mathf.Deg2Rad);
        return new(c*v.x-s*v.y,s*v.x+c*v.y);
    }

    Vector2 Flat(int joint)=>new(mesh.at[joint].y,mesh.at[joint].z);

    // Hangs a joint on its parent, which must have its angle already.
    void Seat(int joint)
    {
        int p=mesh.parent[joint];
        place[joint]=place[p]+Turn(Flat(joint)-Flat(p),angle[p]);
    }

    void Set(int joint,float degrees)
    {
        Seat(joint);
        angle[joint]=degrees;
    }

    void Body(float t,float gait,float crouch,float leap,float bite,float snap,float buckle,float roll,int slot)
    {
        float breath=Mathf.Sin(Time.time*5+slot),knees=buckle*(1-roll);
        // The spine folds while the hind legs swing forward and stretches as they push off.
        float flex=15*gait*Wave(t,.97f)+14*crouch-12*leap+8*roll+(1-gait)*(1-buckle)*breath*.6f;
        float pitch=6*gait*Wave(t,.62f)+5*crouch-10*leap+16*knees;
        place[Loin]=Flat(Loin)+new Vector2(.028f*gait*Wave(t,.92f)-.015f*gait-.075f*crouch-.10f*knees,0);
        angle[Loin]=pitch;
        Set(Pelvis,pitch-flex);
        Set(Chest,pitch+.6f*flex);
        // The head stays level while the body rocks under it, low as in a hunt.
        Set(Neck,.35f*angle[Chest]+14*gait+12*crouch-10*leap-26*roll);
        Set(Head,.25f*angle[Neck]+4*gait-8*leap+6*crouch-20*roll);
        Set(Jaw,angle[Head]+Mathf.Lerp(-9+4*gait*Wave(t,.3f)+2*breath*(1-buckle),24,bite)-6*snap+8*roll);
        float back=angle[Head]-(24*gait+30*Mathf.Max(crouch,leap)+10);
        Set(Ear,back);
        Set(Ear+1,back);
        Set(Tail,.4f*angle[Pelvis]+20*gait+10*gait*Wave(t,.1f)+18*leap-12*roll);
        Set(Tail+1,angle[Tail]+7*gait+11*gait*Wave(t,.25f));
        Set(Tail+2,angle[Tail+1]+6*gait+13*gait*Wave(t,.4f));
    }

    // One leg: where the paw is in the stride, then the two long bones reach for it.
    void Leg(int leg,float t,float gait,float crouch,float leap,float roll,float fall)
    {
        bool front=leg<2;
        int joints=front?5:4,first=(front?Fore:Hind)+leg%2*joints,paw=first+joints-1,mid=paw-1;
        float phase=Mathf.Repeat(t-landing[leg],1),ahead,up,tilt,toes;
        if(phase<Stand)
        {
            // On the ground: straight back at the speed of the sparrow, heel lifting at the end.
            float s=phase/Stand;
            ahead=Reach*(1-2*s);
            up=0;
            tilt=Mathf.Lerp(front?-12:-4,front?38:40,s*s);
            toes=14*Rise(s,.7f,1);
        }
        else
        {
            // Through the air: starts and ends moving back, so the paw never skids.
            float w=(phase-Stand)/(1-Stand),h=w*w*(3-2*w);
            ahead=-Reach+2*Reach*h-.55f*Reach*(w*(1-w)*(1-w)-w*w*(1-w));
            up=(front?.17f:.13f)*Mathf.Sin(Mathf.PI*Mathf.Pow(w,.8f));
            tilt=front?Mathf.Lerp(38,112,Rise(w,0,.38f))-124*Rise(w,.42f,.96f):
                Mathf.Lerp(40,74,Rise(w,0,.3f))-78*Rise(w,.42f,.98f);
            toes=tilt*.8f+14*(1-Rise(w,0,.2f));
        }
        ahead=(ahead+(front?.055f:.115f))*gait;
        up*=gait;tilt*=gait;toes*=gait;
        if(front)
        {
            ahead+=.02f*crouch+.30f*leap;
            up+=.33f*leap;
            tilt-=28*leap;
            toes+=20*leap;
        }
        else
        {
            ahead+=.10f*crouch-.20f*leap;
            up+=.10f*leap;
            tilt+=58*leap+10*crouch;
            toes+=62*leap;
        }
        if(roll>0)
        {
            // Limp, with a last few kicks.
            float kick=.02f*Mathf.Sin(fall*34+leg*2)*(1-Rise(fall,.5f,1.2f));
            ahead+=((front?.13f:-.05f)+(leg%2==1?.07f:-.03f)+kick)*roll;
            up+=(front?.09f:.07f)*roll;
            tilt+=(front?46:40)*roll;
            toes+=60*roll;
        }
        var target=Flat(paw)+new Vector2(up,ahead)+Turn(Flat(mid)-Flat(paw),tilt);
        int upper=first;
        if(front)
        {
            // The shoulder blade slides along with the leg.
            Set(first,.6f*angle[Chest]-16*Mathf.Clamp(ahead/.28f,-1.2f,1.2f));
            upper++;
        }
        Seat(upper);
        int lower=upper+1;
        Vector2 a=Flat(lower)-Flat(upper),b=Flat(mid)-Flat(lower),way=target-place[upper];
        float la=a.magnitude,lb=b.magnitude,length=Mathf.Clamp(way.magnitude,Mathf.Abs(la-lb)+.01f,la+lb-.003f);
        // Angles from straight down towards the front. An elbow points back and a knee ahead.
        float line=Mathf.Atan2(way.y,-way.x);
        float open=Mathf.Acos(Mathf.Clamp((la*la+length*length-lb*lb)/(2*la*length),-1,1))*(front?-1:1);
        float thigh=line+open;
        var knee=new Vector2(-la*Mathf.Cos(thigh),la*Mathf.Sin(thigh));
        var end=new Vector2(-length*Mathf.Cos(line),length*Mathf.Sin(line))-knee;
        angle[upper]=(Mathf.Atan2(a.y,-a.x)-thigh)*Mathf.Rad2Deg;
        Set(lower,(Mathf.Atan2(b.y,-b.x)-Mathf.Atan2(end.y,-end.x))*Mathf.Rad2Deg);
        Set(mid,tilt);
        Set(paw,toes);
    }
}
