using UnityEngine;
using UnityEngine.Rendering;

// WS-7 T7.1: pooled combat VFX. One instance owns every particle system, point light,
// tracer, flash quad and decal used by gunfire, impacts, blood, dust, explosions and
// pickups. All textures and materials are generated once in the constructor; Tick and the
// Emit/Impact/Blood methods allocate nothing per frame.
//
// Budget: 4 ParticleSystems (<= 8), 4 point lights, 6 flash quads, 8 tracers, 8 bolts, 56 chip/scorch
// decals, 80 blood-pool decals (24 and 28 below High). Live particles are capped at MaxLiveParticles; non-critical
// effects (dust, footsteps, pickup sparks) are skipped when the cap is approached.
public sealed class Fx
{
    public const int MaxLiveParticles=320;
    // Surface ids shared with WatchView.Fx.cs.
    public const int Masonry=0,Wood=1,Foliage=2,Ground=3,Metal=4,Water=5,Hull=6;

    const int FlashMuzzle=0,FlashRing=1,MaxDelayed=8;

    sealed class FlashQuad
    {
        public Transform tr; public MeshRenderer mr; public Material mat;
        public bool on; public int kind; public float age,life,size0,size1,roll,boost;
    }
    sealed class TracerQuad
    {
        public Transform tr; public MeshRenderer mr; public Material mat;
        public bool on; public float age,life,width,boost;
        public Vector3 from,to;
    }
    sealed class Decal
    {
        public Transform tr; public MeshRenderer mr; public Material mat;
        public bool on; public float age,life,grow,startScale,endScale,fade,lastAlpha;
    }

    // A travelling Ray Gun bolt: a hot core, a ring round it and a fading trail.
    sealed class Bolt
    {
        public Transform core,ring,tail;
        public MeshRenderer[] parts;
        public Material coreMat,ringMat,tailMat;
        public bool on;
        public float age,travelled,length,speed;
        public Vector3 from,direction;
        public Color tint;
    }

    readonly Transform holder;
    Camera cam;
    float camRetry;

    readonly Shader sparkShader,puffShader;
    readonly Texture2D texPuff,texSpark,texStar,texTracer,texRing,texChip,texCrater,texSplinter,texDent,texPool,texScorch;
    readonly Material sparkMat,puffMat,dropMat,fireMat;

    readonly ParticleSystem sparks,puffs,drops,fire;
    // The most of each kind in the air at once. Lower quality levels allow a share of it.
    const int Sparks=112,Puffs=144,Drops=96,Fire=112;
    float particles=1;
    readonly FlashQuad[] flashes=new FlashQuad[6];
    readonly TracerQuad[] tracers=new TracerQuad[8];
    readonly Decal[] decalChip=new Decal[56];
    readonly Decal[] decalPool=new Decal[80];
    // Marks of a fight stay until FadeMarks, as far as the pools reach. Lower levels use a part of the pools.
    public bool Lasting;
    const float Stay=1200;
    readonly Bolt[] bolts=new Bolt[8];
    int nextTracer,nextChip,nextPool,nextBolt;
    // One lamp travels with the newest bolt.
    readonly Light boltLamp;
    Bolt lampBolt;

    readonly Light[] lights=new Light[3];
    readonly float[] lampTimer=new float[3],lampLife=new float[3],lampPeak=new float[3];

    readonly float[] dustTimer=new float[MaxDelayed],dustSize=new float[MaxDelayed];
    readonly Vector3[] dustPos=new Vector3[MaxDelayed];
    int dustNext;

    int live;
    public int LiveParticles=>live;

    static Mesh quadMesh;

    public Fx(Transform parent,Camera camera)
    {
        cam=camera;
        holder=new GameObject("Combat FX").transform;
        holder.SetParent(parent,false);

        sparkShader=Resources.Load<Shader>("OplooSpark");
        if(sparkShader==null) sparkShader=Shader.Find("Oploo/Spark");
        if(sparkShader==null) sparkShader=Shader.Find("Sprites/Default");
        puffShader=Resources.Load<Shader>("OplooPuff");
        if(puffShader==null) puffShader=Shader.Find("Oploo/Puff");
        if(puffShader==null) puffShader=Shader.Find("Sprites/Default");

        texPuff=MakePuff(128);
        texSpark=MakeSpark(64);
        texStar=MakeStar(64);
        texTracer=MakeTracer(64,16);
        texRing=MakeRing(128);
        texChip=MakeChip(64);
        texCrater=MakeMark(64,Masonry);
        texSplinter=MakeMark(64,Wood);
        texDent=MakeMark(64,Metal);
        texPool=MakePool(128);
        texScorch=MakeScorch(128);

        sparkMat=SparkMaterial(texSpark,1f,2.2f);
        fireMat=SparkMaterial(texPuff,1f,2.6f);
        puffMat=PuffMaterial(texPuff,.28f);
        dropMat=PuffMaterial(texPuff,.07f);

        // Flash quads: 4 muzzle stars (2-frame flipbook), 2 ring pulses.
        for(int i=0;i<flashes.Length;i++)
        {
            int kind=i<4?FlashMuzzle:FlashRing;
            Texture tex=kind==FlashMuzzle?texStar:texRing;
            float frames=kind==FlashMuzzle?2f:1f;
            var q=new FlashQuad{kind=kind,mat=SparkMaterial(tex,frames,1f)};
            q.tr=MakeQuad("Fx flash "+i,q.mat,out q.mr);
            flashes[i]=q;
        }
        for(int i=0;i<tracers.Length;i++)
        {
            var t=new TracerQuad{mat=SparkMaterial(texTracer,1f,1f)};
            t.tr=MakeQuad("Fx tracer "+i,t.mat,out t.mr);
            tracers[i]=t;
        }
        for(int i=0;i<bolts.Length;i++)
        {
            var b=new Bolt{coreMat=SparkMaterial(texSpark,1f,1f),ringMat=SparkMaterial(texRing,1f,1f),tailMat=SparkMaterial(texTracer,1f,1f),
                parts=new MeshRenderer[3]};
            b.core=MakeQuad("Fx bolt core "+i,b.coreMat,out b.parts[0]);
            b.ring=MakeQuad("Fx bolt ring "+i,b.ringMat,out b.parts[1]);
            b.tail=MakeQuad("Fx bolt tail "+i,b.tailMat,out b.parts[2]);
            bolts[i]=b;
        }
        for(int i=0;i<decalChip.Length;i++) decalChip[i]=MakeDecal("chip "+i);
        for(int i=0;i<decalPool.Length;i++) decalPool[i]=MakeDecal("pool "+i);

        for(int i=0;i<lights.Length;i++) lights[i]=MakeLamp("Fx light "+i);
        boltLamp=MakeLamp("Fx bolt light");

        sparks=MakeSystem("Fx sparks",sparkMat,Sparks,.9f,ParticleSystemRenderMode.Stretch,1f,.35f,.55f);
        puffs=MakeSystem("Fx puffs",puffMat,Puffs,-.02f,ParticleSystemRenderMode.Billboard,.8f,2.0f,.25f);
        drops=MakeSystem("Fx drops",dropMat,Drops,1.6f,ParticleSystemRenderMode.Billboard,1f,.5f,.7f);
        fire=MakeSystem("Fx fire",fireMat,Fire,-.12f,ParticleSystemRenderMode.Billboard,.75f,1.65f,.3f);
    }

    // ------------------------------------------------------------------ materials / meshes

    Light MakeLamp(string name)
    {
        var go=new GameObject(name);
        go.transform.SetParent(holder,false);
        var l=go.AddComponent<Light>();
        l.type=LightType.Point;
        l.shadows=LightShadows.None;
        l.intensity=0f;
        l.enabled=false;
        return l;
    }

    Material SparkMaterial(Texture tex,float frames,float boost)
    {
        var m=new Material(sparkShader){name="Fx spark"};
        m.SetTexture("_MainTex",tex);
        m.SetColor("_Tint",Color.white);
        m.SetFloat("_Boost",boost);
        m.SetFloat("_Frames",frames);
        m.SetFloat("_Frame",0f);
        return m;
    }

    Material PuffMaterial(Texture tex,float soft)
    {
        var m=new Material(puffShader){name="Fx puff"};
        m.SetTexture("_MainTex",tex);
        m.SetColor("_Tint",Color.white);
        m.SetFloat("_Alpha",1f);
        m.SetFloat("_Soft",soft);
        return m;
    }

    Decal MakeDecal(string name)
    {
        var mat=PuffMaterial(texChip,0f);
        mat.name="Fx decal";
        var d=new Decal{mat=mat};
        d.tr=MakeQuad("Fx decal "+name,mat,out d.mr);
        return d;
    }

    static Mesh Quad()
    {
        if(quadMesh!=null) return quadMesh;
        var m=new Mesh{name="Fx quad"};
        m.SetVertices(new[]{new Vector3(-.5f,-.5f,0f),new Vector3(.5f,-.5f,0f),new Vector3(-.5f,.5f,0f),new Vector3(.5f,.5f,0f)});
        m.SetUVs(0,new[]{new Vector2(0f,0f),new Vector2(1f,0f),new Vector2(0f,1f),new Vector2(1f,1f)});
        m.SetColors(new[]{Color.white,Color.white,Color.white,Color.white});
        m.SetTriangles(new[]{0,2,1,1,2,3},0);
        m.bounds=new Bounds(Vector3.zero,new Vector3(1f,1f,.01f));
        quadMesh=m;
        return m;
    }

    Transform MakeQuad(string name,Material mat,out MeshRenderer mr)
    {
        var g=new GameObject(name);
        g.transform.SetParent(holder,false);
        g.AddComponent<MeshFilter>().sharedMesh=Quad();
        mr=g.AddComponent<MeshRenderer>();
        mr.sharedMaterial=mat;
        mr.shadowCastingMode=ShadowCastingMode.Off;
        mr.receiveShadows=false;
        mr.enabled=false;
        return g.transform;
    }

    ParticleSystem MakeSystem(string name,Material mat,int max,float gravity,
        ParticleSystemRenderMode mode,float sizeStart,float sizeEnd,float fadeHold)
    {
        var go=new GameObject(name);
        go.transform.SetParent(holder,false);
        var ps=go.AddComponent<ParticleSystem>();
        var main=ps.main;
        main.loop=true;
        main.playOnAwake=false;
        main.duration=5f;
        main.maxParticles=max;
        main.simulationSpace=ParticleSystemSimulationSpace.World;
        main.scalingMode=ParticleSystemScalingMode.Hierarchy;
        main.startSpeed=0f;
        main.startLifetime=1f;
        main.startSize=1f;
        main.startColor=Color.white;
        main.startRotation=new ParticleSystem.MinMaxCurve(0f,6.283f);
        main.gravityModifier=gravity;
        main.stopAction=ParticleSystemStopAction.None;
        var emission=ps.emission; emission.enabled=false;
        var shape=ps.shape; shape.enabled=false;
        var col=ps.colorOverLifetime; col.enabled=true;
        var gradient=new Gradient();
        gradient.SetKeys(new[]{new GradientColorKey(Color.white,0f),new GradientColorKey(Color.white,1f)},
            new[]{new GradientAlphaKey(1f,0f),new GradientAlphaKey(1f,fadeHold),new GradientAlphaKey(0f,1f)});
        col.color=new ParticleSystem.MinMaxGradient(gradient);
        var size=ps.sizeOverLifetime; size.enabled=true;
        size.size=new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(new Keyframe(0f,sizeStart),new Keyframe(1f,sizeEnd)));
        var spin=ps.rotationOverLifetime; spin.enabled=true;
        spin.z=new ParticleSystem.MinMaxCurve(-.25f,.25f);
        var r=go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial=mat;
        r.renderMode=mode;
        r.alignment=ParticleSystemRenderSpace.View;
        r.shadowCastingMode=ShadowCastingMode.Off;
        r.receiveShadows=false;
        if(mode==ParticleSystemRenderMode.Stretch)
        {
            r.lengthScale=1.6f;
            r.velocityScale=.045f;
            r.cameraVelocityScale=0f;
        }
        ps.Play();
        return ps;
    }

    // ------------------------------------------------------------------ frame update

    void Limit(ParticleSystem system,int most)
    {
        var main=system.main;
        main.maxParticles=Mathf.CeilToInt(most*particles);
    }

    public void Tick(float dt,Vector3 focus)
    {
        if(dt<0f) dt=0f;
        if(dt>.12f) dt=.12f;
        // Offscreen diagnostics explicitly render a disabled camera. Keep its
        // orientation for billboards even when there is no active Camera.main.
        if(cam==null || (!cam.isActiveAndEnabled && cam.targetTexture==null))
        {
            camRetry-=dt;
            if(camRetry<=0f){camRetry=.5f;cam=Camera.main;}
        }
        if(holder.gameObject.activeInHierarchy)
        {
            if(!sparks.isPlaying) sparks.Play();
            if(!puffs.isPlaying) puffs.Play();
            if(!drops.isPlaying) drops.Play();
            if(!fire.isPlaying) fire.Play();
        }
        if(particles!=GraphicsLevel.Current.Particles)
        {
            particles=GraphicsLevel.Current.Particles;
            Limit(sparks,Sparks);Limit(puffs,Puffs);Limit(drops,Drops);Limit(fire,Fire);
        }
        live=sparks.particleCount+puffs.particleCount+drops.particleCount+fire.particleCount;

        for(int i=0;i<lights.Length;i++)
        {
            if(lampTimer[i]<=0f) continue;
            lampTimer[i]-=dt;
            if(lampTimer[i]<=0f)
            {
                lights[i].intensity=0f;
                lights[i].enabled=false;
                continue;
            }
            float k=lampTimer[i]/lampLife[i];
            lights[i].intensity=lampPeak[i]*k*k;
        }

        for(int i=0;i<flashes.Length;i++)
        {
            var q=flashes[i];
            if(!q.on) continue;
            q.age+=dt;
            if(q.age>=q.life){q.on=false;q.mr.enabled=false;continue;}
            float t=q.age/q.life;
            float fade=1f-t;
            if(q.kind==FlashMuzzle)
            {
                PlaceBillboard(q.tr,q.tr.position,Mathf.Lerp(q.size0,q.size1,t),q.roll);
                q.mat.SetFloat("_Frame",q.age<q.life*.38f?0f:1f);
                q.mat.SetFloat("_Boost",q.boost*fade*fade);
            }
            else
            {
                float e=1f-fade*fade;
                PlaceBillboard(q.tr,q.tr.position,Mathf.Lerp(q.size0,q.size1,e),q.roll);
                q.mat.SetFloat("_Boost",q.boost*fade*fade);
            }
        }

        for(int i=0;i<tracers.Length;i++)
        {
            var tr=tracers[i];
            if(!tr.on) continue;
            tr.age+=dt;
            if(tr.age>=tr.life){tr.on=false;tr.mr.enabled=false;continue;}
            float fade=1f-tr.age/tr.life;
            UpdateTracer(tr);
            tr.mat.SetFloat("_Boost",tr.boost*fade);
        }

        foreach(var b in bolts) if(b.on) TickBolt(b,dt);

        for(int i=0;i<decalChip.Length;i++) TickDecal(decalChip[i],dt);
        for(int i=0;i<decalPool.Length;i++) TickDecal(decalPool[i],dt);

        for(int i=0;i<MaxDelayed;i++)
        {
            if(dustTimer[i]<=0f) continue;
            dustTimer[i]-=dt;
            if(dustTimer[i]>0f) continue;
            EmitDeathDust(dustPos[i],dustSize[i]);
        }
    }

    public void Reset()
    {
        for(int i=0;i<flashes.Length;i++){flashes[i].on=false;flashes[i].mr.enabled=false;}
        for(int i=0;i<tracers.Length;i++){tracers[i].on=false;tracers[i].mr.enabled=false;}
        foreach(var b in bolts) StopBolt(b);
        for(int i=0;i<decalChip.Length;i++){decalChip[i].on=false;decalChip[i].mr.enabled=false;}
        for(int i=0;i<decalPool.Length;i++){decalPool[i].on=false;decalPool[i].mr.enabled=false;}
        for(int i=0;i<lights.Length;i++){lampTimer[i]=0f;lights[i].intensity=0f;lights[i].enabled=false;}
        for(int i=0;i<MaxDelayed;i++) dustTimer[i]=0f;
        sparks.Clear(true);
        puffs.Clear(true);
        drops.Clear(true);
        fire.Clear(true);
        live=0;
    }

    void TickDecal(Decal d,float dt)
    {
        if(!d.on) return;
        d.age+=dt;
        if(d.age>=d.life){d.on=false;d.mr.enabled=false;return;}
        if(d.grow>0f && d.age<d.grow)
        {
            float e=Mathf.SmoothStep(0f,1f,d.age/d.grow);
            float s=Mathf.Lerp(d.startScale,d.endScale,e);
            d.tr.localScale=new Vector3(s,s,1f);
        }
        float fadeStart=d.life-d.fade;
        if(d.age>fadeStart)
        {
            float a=Mathf.Clamp01((d.life-d.age)/d.fade);
            if(!Mathf.Approximately(a,d.lastAlpha))
            {
                d.lastAlpha=a;
                d.mat.SetFloat("_Alpha",a);
            }
        }
    }

    // ------------------------------------------------------------------ helpers

    void PlaceBillboard(Transform tr,Vector3 pos,float scale,float roll)
    {
        if(cam!=null) tr.rotation=cam.transform.rotation*Quaternion.Euler(0f,0f,roll);
        tr.position=pos;
        tr.localScale=new Vector3(scale,scale,1f);
    }

    void UpdateTracer(TracerQuad t)
    {
        if(!Stretch(t.tr,t.from,t.to,t.width)){t.mr.enabled=false;t.on=false;}
    }

    // Lays a quad along a line and turns its flat side to the camera.
    bool Stretch(Transform tr,Vector3 from,Vector3 to,float width)
    {
        Vector3 d=to-from;
        float len=d.magnitude;
        if(len<.01f) return false;
        Vector3 dir=d/len,mid=(from+to)*.5f;
        Quaternion rot;
        if(cam!=null)
        {
            Vector3 toCam=(cam.transform.position-mid).normalized;
            Vector3 up=Vector3.Cross(toCam,dir);
            if(up.sqrMagnitude<1e-5f) up=cam.transform.up;
            up.Normalize();
            rot=Quaternion.LookRotation(Vector3.Cross(dir,up),up);
        }
        else rot=Quaternion.LookRotation(dir,Vector3.up);
        tr.SetPositionAndRotation(mid,rot);
        tr.localScale=new Vector3(len,width,1f);
        return true;
    }

    void LightFlash(Vector3 pos,Color color,float range,float intensity,float life)
    {
        int pick=0;
        float best=float.MaxValue;
        for(int i=0;i<lights.Length;i++)
        {
            if(lampTimer[i]<=0f){pick=i;best=-1f;break;}
            if(lampTimer[i]<best){best=lampTimer[i];pick=i;}
        }
        var l=lights[pick];
        l.transform.position=pos;
        l.color=color;
        l.range=range;
        l.intensity=intensity;
        l.shadows=LightShadows.None;
        l.enabled=true;
        lampTimer[pick]=lampLife[pick]=life;
        lampPeak[pick]=intensity;
    }

    FlashQuad FreeFlash(int kind)
    {
        FlashQuad pick=null;
        float best=-1f;
        for(int i=0;i<flashes.Length;i++)
        {
            var q=flashes[i];
            if(q.kind!=kind) continue;
            if(!q.on) return q;
            float a=q.age/q.life;
            if(a>best){best=a;pick=q;}
        }
        return pick;
    }

    void RingQuad(Vector3 pos,Color tint,float s0,float s1,float life,float boost)
    {
        var q=FreeFlash(FlashRing);
        if(q==null) return;
        q.on=true;q.age=0f;q.life=life;q.size0=s0;q.size1=s1;q.roll=Random.value*360f;q.boost=boost;
        q.tr.position=pos;
        q.mr.enabled=true;
        q.mat.SetColor("_Tint",tint);
        q.mat.SetFloat("_Boost",boost);
        PlaceBillboard(q.tr,pos,s0,q.roll);
    }

    // At the end of a round the rain washes everything away.
    public void FadeMarks()
    {
        foreach(var pool in new[]{decalChip,decalPool})
            foreach(var d in pool)
                if(d.on && d.life-d.age>5) {d.fade=4;d.life=d.age+4+Random.value;}
    }

    void SpawnDecal(Decal[] pool,ref int cursor,Vector3 point,Vector3 normal,Texture tex,Color tint,
        float s0,float s1,float grow,float life,float fade,bool passing=false)
    {
        // What lands on the bus leaves with it, so that must not stay in the air.
        if(Lasting && !passing && !(Physics.Raycast(point+normal.normalized*.06f,-normal.normalized,out var under,.16f,1,QueryTriggerInteraction.Ignore) && under.collider.name=="Bus")) life=Stay;
        cursor%=Lasting?pool.Length:pool==decalChip?24:28;
        var d=pool[cursor++];
        Vector3 n=normal.sqrMagnitude>.001f?normal.normalized:Vector3.up;
        float roll=Random.value*360f;
        d.on=true;d.age=0f;d.life=life;d.grow=grow;d.startScale=s0;d.endScale=s1;d.fade=fade;d.lastAlpha=1f;
        d.tr.position=point+n*.014f;
        d.tr.rotation=Quaternion.AngleAxis(roll,n)*Quaternion.FromToRotation(Vector3.back,n);
        d.tr.localScale=new Vector3(s0,s0,1f);
        d.mr.enabled=true;
        d.mat.SetTexture("_MainTex",tex);
        d.mat.SetColor("_Tint",tint);
        d.mat.SetFloat("_Alpha",1f);
    }

    void EmitPuff(Vector3 pos,Vector3 vel,float size,float life,Color col)
    {
        var ep=new ParticleSystem.EmitParams{position=pos,velocity=vel,startLifetime=life,startSize=size,startColor=col};
        puffs.Emit(ep,1);
        live++;
    }

    void EmitDrop(Vector3 pos,Vector3 vel,float size,float life,Color col)
    {
        var ep=new ParticleSystem.EmitParams{position=pos,velocity=vel,startLifetime=life,startSize=size,startColor=col};
        drops.Emit(ep,1);
        live++;
    }

    void EmitSpark(Vector3 pos,Vector3 vel,float size,float life,Color col)
    {
        var ep=new ParticleSystem.EmitParams{position=pos,velocity=vel,startLifetime=life,startSize=size,startColor=col};
        sparks.Emit(ep,1);
        live++;
    }

    void EmitFire(Vector3 pos,Vector3 vel,float size,float life,Color col)
    {
        var ep=new ParticleSystem.EmitParams{position=pos,velocity=vel,startLifetime=life,startSize=size,startColor=col};
        fire.Emit(ep,1);
        live++;
    }

    static Color PickupColor(int kind)
    {
        switch(kind)
        {
            case 0:return new Color(1f,.38f,.26f,1f);
            case 1:return new Color(1f,.78f,.30f,1f);
            case 2:return new Color(1f,.92f,.80f,1f);
            default:return new Color(1f,.66f,.26f,1f);
        }
    }

    // ------------------------------------------------------------------ effect entry points

    // T7.2: muzzle star quad (2-frame HDR), warm smoke wisps and a short point-light pulse.
    public void Muzzle(Vector3 pos,Vector3 forward,float scale,bool lastShot,Transform mount=null,Color? tint=null)
    {
        if(!mount) mount=holder;
        var q=FreeFlash(FlashMuzzle);
        if(q!=null)
        {
            // Follow recoil and camera turns for the entire pulse. Smoke,
            // tracers and the spill light stay at the original world position.
            q.tr.SetParent(mount,false);
            q.on=true;q.age=0f;q.life=.036f;
            q.size0=.074f*scale/mount.lossyScale.x;q.size1=q.size0*1.15f;
            q.roll=Random.value*360f;q.boost=3.1f;
            q.mr.enabled=true;
            q.mat.SetColor("_Tint",tint??new Color(1f,.80f,.50f,1f));
            q.mat.SetFloat("_Boost",q.boost);
            q.mat.SetFloat("_Frame",0f);
            PlaceBillboard(q.tr,pos,q.size0,q.roll);
        }
        float heat=Mathf.Clamp01((scale-.72f)/.72f);
        LightFlash(pos+forward*.12f,tint??new Color(1f,.66f,.34f),4f+heat,.8f+.9f*heat,.038f);
        if(live>=MaxLiveParticles) return;
        int wisps=lastShot?3:2;
        for(int i=0;i<wisps;i++)
        {
            Vector3 d=forward*(1.3f+.55f*i)+Vector3.up*(.22f+.15f*i)+Random.insideUnitSphere*.30f;
            EmitPuff(pos+forward*(.06f+.05f*i)+Random.insideUnitSphere*.02f,d,.065f+.035f*i,.48f+.22f*i,
                new Color(.62f,.60f,.57f,.30f-.06f*i));
        }
    }

    public void Tracer(Vector3 from,Vector3 to,float width,Color? tint=null)
    {
        Vector3 d=to-from;
        float len=d.magnitude;
        if(len<1.2f) return;
        var t=tracers[nextTracer];
        nextTracer=(nextTracer+1)%tracers.Length;
        t.on=true;t.age=0f;t.life=.031f;t.from=from+d*(.18f/len);t.to=to;t.width=width;t.boost=1.85f;
        t.mr.enabled=true;
        t.mat.SetColor("_Tint",tint??new Color(1f,.82f,.52f,1f));
        t.mat.SetFloat("_Boost",t.boost);
        UpdateTracer(t);
    }

    // The Ray Gun: a coloured star at the dish and a few sparks, no powder smoke.
    public void BoltFlash(Vector3 pos,Vector3 forward,Color tint,Transform mount=null)
    {
        if(!mount) mount=holder;
        var q=FreeFlash(FlashMuzzle);
        if(q!=null)
        {
            q.tr.SetParent(mount,false);
            q.on=true;q.age=0f;q.life=.07f;
            q.size0=.10f/mount.lossyScale.x;q.size1=q.size0*1.5f;
            q.roll=Random.value*360f;q.boost=3.4f;
            q.mr.enabled=true;
            q.mat.SetColor("_Tint",tint);
            q.mat.SetFloat("_Boost",q.boost);
            q.mat.SetFloat("_Frame",0f);
            PlaceBillboard(q.tr,pos,q.size0,q.roll);
        }
        LightFlash(pos+forward*.12f,tint,5f,1.8f,.07f);
        for(int i=0;i<4 && live<MaxLiveParticles;i++)
            EmitSpark(pos,forward*(2f+Random.value*3f)+Random.insideUnitSphere*1.2f,.008f+Random.value*.01f,.08f+Random.value*.12f,tint);
    }

    // Flies until it reaches `end`, unless BoltBurst stops it first.
    public void FlyBolt(Vector3 from,Vector3 end,float speed,Color tint)
    {
        Vector3 d=end-from;
        float length=d.magnitude;
        if(length<.05f) return;
        var b=bolts[nextBolt];
        nextBolt=(nextBolt+1)%bolts.Length;
        b.on=true;b.age=b.travelled=0f;b.length=length;b.speed=speed;b.from=from;b.direction=d/length;b.tint=tint;
        foreach(var part in b.parts) part.enabled=true;
        // The core burns almost white, the rest carries the colour.
        b.coreMat.SetColor("_Tint",Color.Lerp(tint,Color.white,.45f));
        b.ringMat.SetColor("_Tint",tint);
        b.tailMat.SetColor("_Tint",tint);
        b.coreMat.SetFloat("_Boost",4.5f);
        b.ringMat.SetFloat("_Boost",2.4f);
        b.tailMat.SetFloat("_Boost",2.2f);
        lampBolt=b;
        boltLamp.color=tint;boltLamp.range=5.5f;boltLamp.intensity=2.4f;boltLamp.enabled=true;
        PlaceBolt(b);
    }

    void TickBolt(Bolt b,float dt)
    {
        b.age+=dt;
        b.travelled+=b.speed*dt;
        if(b.travelled>=b.length){StopBolt(b);return;}
        PlaceBolt(b);
        if(live<MaxLiveParticles*3/4)
            EmitSpark(b.core.position,Random.insideUnitSphere*.7f-b.direction*.5f,.012f+Random.value*.012f,.12f+Random.value*.14f,b.tint);
    }

    void PlaceBolt(Bolt b)
    {
        var at=b.from+b.direction*b.travelled;
        float pulse=1f+.18f*Mathf.Sin(b.age*95f);
        PlaceBillboard(b.core,at,.24f*pulse,0f);
        PlaceBillboard(b.ring,at,.30f*(2f-pulse),b.age*900f);
        // The trail texture is brightest at its start, so it runs from the core backwards.
        b.parts[2].enabled=Stretch(b.tail,at,at-b.direction*Mathf.Min(1.5f,b.travelled),.13f);
        if(lampBolt==b) boltLamp.transform.position=at;
    }

    void StopBolt(Bolt b)
    {
        b.on=false;
        foreach(var part in b.parts) part.enabled=false;
        if(lampBolt!=b) return;
        lampBolt=null;
        boltLamp.intensity=0f;
        boltLamp.enabled=false;
    }

    // Where a bolt goes off: rings, coloured fire and sparks, and a short glow on the ground.
    public void BoltBurst(Vector3 point,Color tint)
    {
        // End the bolt that was on its way here.
        Bolt mine=null;
        float best=2.5f*2.5f;
        foreach(var b in bolts)
        {
            if(!b.on) continue;
            float along=Mathf.Clamp(Vector3.Dot(point-b.from,b.direction),0f,b.length);
            float miss=(b.from+b.direction*along-point).sqrMagnitude;
            if(miss<best){best=miss;mine=b;}
        }
        if(mine!=null) StopBolt(mine);
        var pale=Color.Lerp(tint,Color.white,.35f);
        RingQuad(point,tint,.3f,3.0f,.34f,3.2f);
        RingQuad(point,pale,.2f,1.6f,.22f,3.6f);
        for(int i=0;i<9 && live<MaxLiveParticles;i++)
        {
            Vector3 d=Random.insideUnitSphere;
            EmitFire(point+d*.15f,d*(1.4f+Random.value*2.6f),.34f+Random.value*.42f,.20f+Random.value*.20f,i%3==0?pale:tint);
        }
        for(int i=0;i<16 && live<MaxLiveParticles;i++)
            EmitSpark(point,Random.onUnitSphere*(3f+Random.value*6f),.016f+Random.value*.022f,.18f+Random.value*.35f,tint);
        for(int i=0;i<3 && live<MaxLiveParticles;i++)
            EmitPuff(point,Random.insideUnitSphere*.8f+Vector3.up*.5f,.30f+Random.value*.25f,.5f+Random.value*.35f,
                new Color(.16f+tint.r*.2f,.16f+tint.g*.2f,.16f+tint.b*.2f,.34f));
        LightFlash(point,tint,8.5f,7f,.26f);
        if(Physics.Raycast(point+Vector3.up*.2f,Vector3.down,out var hit,1.6f,1,QueryTriggerInteraction.Ignore))
        {
            float s=.8f+Random.value*.2f;
            SpawnDecal(decalChip,ref nextChip,hit.point,hit.normal,texScorch,new Color(.03f,.03f,.028f,.8f),s,s,.15f,14f,3f);
        }
    }

    // One blast of wind: rings that race out of the sails, and dust and leaves torn along with them.
    public void Gust(Vector3 from,Vector3 end,Color tint)
    {
        Vector3 d=end-from;
        float length=d.magnitude;
        if(length<.05f) return;
        d/=length;
        LightFlash(from+d*.5f,tint,7f,3.2f,.16f);
        for(int i=0;i<3;i++)
        {
            float along=.5f+i*Mathf.Min(1.8f,length*.3f);
            if(along>length) break;
            RingQuad(from+d*along,tint,.25f+.35f*i,1.8f+1.5f*i,.20f+.07f*i,1.5f-.35f*i);
        }
        var right=Vector3.Cross(Vector3.up,d);
        if(right.sqrMagnitude<.001f) right=Vector3.right;
        right.Normalize();
        var up=Vector3.Cross(d,right);
        for(int i=0;i<26 && live<MaxLiveParticles;i++)
        {
            float a=Random.value*6.2832f,r=Mathf.Sqrt(Random.value);
            var side=right*Mathf.Cos(a)+up*Mathf.Sin(a);
            float pale=.55f+Random.value*.2f;
            EmitPuff(from+d*(.4f+Random.value*1.2f)+side*(r*.4f),(d+side*(r*.42f))*(11f+Random.value*13f),.35f+Random.value*.5f,.28f+Random.value*.35f,
                new Color(Mathf.Lerp(pale,tint.r,.3f),Mathf.Lerp(pale,tint.g,.3f),Mathf.Lerp(pale,tint.b,.3f),.20f));
        }
        for(int i=0;i<10 && live<MaxLiveParticles;i++)
            EmitSpark(from+d*.3f,(d+Random.insideUnitSphere*.35f)*(12f+Random.value*14f),.012f+Random.value*.012f,.15f+Random.value*.2f,tint);
        // Dust off the ground along the way.
        for(float s=1.5f;s<length && live<MaxLiveParticles;s+=1.3f)
        {
            var over=from+d*s+right*((Random.value-.5f)*s*.7f);
            if(!Physics.Raycast(over,Vector3.down,out var hit,3f,1,QueryTriggerInteraction.Ignore)) continue;
            EmitPuff(hit.point+Vector3.up*.12f,d*(5f+Random.value*5f)+Vector3.up*(.8f+Random.value),.5f+Random.value*.6f,.5f+Random.value*.5f,new Color(.42f,.38f,.32f,.30f));
        }
    }

    // What a bullet throws up: every material breaks in its own way, and leaves its own mark.
    public void Impact(Vector3 point,Vector3 normal,int surface,float scale)
    {
        Vector3 n=normal.sqrMagnitude>.001f?normal.normalized:Vector3.up;
        // One pellet of a shell throws up less, because there are eight of them.
        bool pellet=scale>1.1f;
        float share=pellet?.5f:1;
        // From far away the cloud is a little larger, so that you still see where you hit.
        float far=cam!=null?Mathf.Clamp(1+((cam.transform.position-point).magnitude-12)/45,1,1.9f):1;
        // Nothing here is lit by the sun, so it takes the brightness of the hour.
        float light=Mathf.Lerp(1,.34f,Shader.GetGlobalFloat("_OplooDusk"));
        Color Shade(float r,float g,float b,float a)=>new(r*light,g*light,b*light,a);
        int Some(float count)=>Mathf.Max(1,Mathf.RoundToInt(count*share));
        void Dust(float count,Color colour,float size,float speed,float life,float rise)
        {
            for(int i=Some(count);i>0 && live<MaxLiveParticles;i--)
                EmitPuff(point+n*.05f,(n*.8f+Random.insideUnitSphere*.55f)*(speed*Random.Range(.5f,1.2f))+Vector3.up*(rise*Random.value),
                    size*far*Random.Range(.75f,1.3f),life*Random.Range(.7f,1.2f),colour);
        }
        void Bits(float count,Color colour,float size,float speed)
        {
            for(int i=Some(count);i>0 && live<MaxLiveParticles;i--)
                EmitDrop(point+n*.03f,(n+Random.insideUnitSphere*.8f)*(speed*Random.Range(.5f,1.2f))+Vector3.up*(.9f*Random.value),
                    size*far*Random.Range(.6f,1.4f),Random.Range(.35f,.65f),colour*Random.Range(.75f,1.15f));
        }
        void Glow(float count,float speed,float life)
        {
            for(int i=Some(count);i>0 && live<MaxLiveParticles;i--)
            {
                Vector3 d=(n*.75f+Random.insideUnitSphere).normalized;
                if(d.y<0f) d.y*=.4f;
                EmitSpark(point+n*.03f,d*(speed*Random.Range(.35f,1.1f)),.009f+Random.value*.013f,life*Random.Range(.5f,1.3f),new Color(1f,.74f,.36f,1f));
            }
        }
        void Mark(Texture tex,float size,bool passing=false)=>
            SpawnDecal(decalChip,ref nextChip,point,n,tex,Shade(1,1,1,.9f),size,size,0f,20f,3f,passing);
        switch(surface)
        {
            case Metal:
            case Hull:
                Glow(8,6.5f,.20f);
                Dust(1,Shade(.5f,.5f,.5f,.2f),.07f,.6f,.3f,.2f);
                if(!pellet) LightFlash(point+n*.12f,new Color(1f,.72f,.38f),1.8f,.7f,.05f);
                if(surface==Metal) Mark(texDent,.042f*scale);
                break;
            case Wood:
                Bits(6,Shade(.62f,.46f,.28f,.95f),.020f,2.6f);
                Dust(2,Shade(.52f,.41f,.28f,.42f),.10f,1.1f,.4f,.2f);
                // Boards break off, so those marks may not stay.
                Mark(texSplinter,.075f*scale,true);
                break;
            case Foliage:
                Bits(7,Shade(.25f,.34f,.14f,.95f),.026f,1.7f);
                Dust(1,Shade(.27f,.33f,.19f,.3f),.10f,.8f,.3f,.2f);
                break;
            case Water:
                for(int i=Some(9);i>0 && live<MaxLiveParticles;i--)
                {
                    var d=Random.insideUnitCircle;
                    EmitDrop(point+Vector3.up*.06f,new Vector3(d.x*.8f,Random.Range(1.6f,3.8f),d.y*.8f),Random.Range(.025f,.055f)*far,Random.Range(.4f,.65f),Shade(.5f,.55f,.54f,.55f));
                }
                Dust(1,Shade(.6f,.64f,.66f,.25f),.13f,.4f,.4f,1.2f);
                break;
            case Ground:
                // Soil goes up, not along the surface.
                Bits(5,Shade(.20f,.15f,.10f,.95f),.022f,2.1f);
                Dust(3,Shade(.44f,.37f,.28f,.42f),.12f,1.3f,.55f,1.1f);
                Mark(texChip,.05f*scale);
                break;
            default:
                Glow(2,4f,.10f);
                Bits(5,Shade(.50f,.40f,.33f,.95f),.018f,2.8f);
                Dust(3,Shade(.58f,.53f,.47f,.46f),.13f,1.4f,.6f,.15f);
                Mark(texCrater,.07f*scale);
                break;
        }
    }

    // Glass that jumps out of a window that is hit, and the dust of it.
    public void Shards(Vector3 point,Vector3 normal,float radius)
    {
        float light=Mathf.Lerp(1,.22f,Shader.GetGlobalFloat("_OplooDusk"));
        int count=Mathf.RoundToInt(Mathf.Lerp(7,20,radius));
        var along=Vector3.Cross(Vector3.up,normal);
        for(int i=0;i<count && live<MaxLiveParticles;i++)
        {
            Vector2 spot=Random.insideUnitCircle*Mathf.Min(radius,.8f);
            Vector3 d=normal*(.5f+Random.value*2.2f)+Random.insideUnitSphere*.9f+Vector3.up*(Random.value*1.1f);
            float shine=(.32f+.45f*Random.value)*light;
            EmitDrop(point+along*spot.x+Vector3.up*spot.y+normal*.04f,d,.008f+Random.value*.018f,.35f+Random.value*.35f,
                new Color(shine*.86f,shine*.97f,shine,.9f));
        }
        for(int i=0;i<2 && live<MaxLiveParticles;i++)
            EmitPuff(point+normal*.06f,normal*(.5f+Random.value*.6f)+Random.insideUnitSphere*.3f,.12f+Random.value*.12f,
                .3f+Random.value*.25f,new Color(.5f*light,.54f*light,.56f*light,.2f));
    }

    // T7.4: restrained near-black red mist + droplets; headshots and kills burst larger.
    public void BloodHit(Vector3 point,Vector3 dir,bool head,bool killed,bool melee)
    {
        Color mist=new Color(.15f,.014f,.012f,.50f);
        Color drop=new Color(.22f,.022f,.020f,.95f);
        if(live<MaxLiveParticles)
        {
            int puffsN=head||killed?4:2;
            for(int i=0;i<puffsN && live<MaxLiveParticles;i++)
            {
                Vector3 d=dir*(.8f+Random.value*.9f)+Random.insideUnitSphere*.55f+Vector3.up*(head?.6f:.25f);
                EmitPuff(point+Random.insideUnitSphere*.05f,d,.11f+Random.value*.12f+(head||killed?.06f:0f),
                    .32f+Random.value*.25f,mist);
            }
        }
        if(live<MaxLiveParticles)
        {
            int dropsN=melee?9:head?14:killed?12:7;
            for(int i=0;i<dropsN && live<MaxLiveParticles;i++)
            {
                Vector3 d;
                if(melee)
                    d=Quaternion.AngleAxis((Random.value-.5f)*140f,Vector3.up)*dir*(1.8f+Random.value*1.8f)+Vector3.up*(.4f+Random.value*.8f);
                else
                    d=dir*(1.6f+Random.value*2.2f)+Random.insideUnitSphere*1.6f+Vector3.up*(head?1.3f:.7f);
                EmitDrop(point+Random.insideUnitSphere*.04f,d,.018f+Random.value*.026f,
                    .45f+Random.value*.4f,drop);
            }
        }
        if(killed && live<MaxLiveParticles)
        {
            for(int i=0;i<10 && live<MaxLiveParticles;i++)
            {
                Vector3 d=dir*(2.5f+Random.value*2.5f)+Random.insideUnitSphere*1.1f+Vector3.up*.5f;
                EmitDrop(point,d,.02f+Random.value*.03f,.5f+Random.value*.35f,drop);
            }
        }
    }

    public void CorpseBlood(Vector3 position,float scale)
    {
        Vector3 point=position;point.y=position.y+.08f;
        Vector3 normal=Vector3.up;
        if(Physics.Raycast(position+Vector3.up*.45f,Vector3.down,out var hit,2.2f,1,QueryTriggerInteraction.Ignore))
        {
            if(hit.normal.y<.65f) return;
            point=hit.point;
            normal=hit.normal;
        }
        SpawnDecal(decalPool,ref nextPool,point,normal,texPool,new Color(.17f,.012f,.012f,.88f),
            .30f*scale,.82f*scale,1.5f,12f,3.5f);
    }

    public void CorpseBloodAt(Vector3 ground,float scale)
    {
        SpawnDecal(decalPool,ref nextPool,ground,Vector3.up,texPool,new Color(.17f,.012f,.012f,.88f),
            .30f*scale,.82f*scale,1.5f,12f,3.5f);
    }

    // Under a body that has come to rest, on whatever it lies on.
    public void BloodPool(Vector3 point,Vector3 normal,float scale)=>
        SpawnDecal(decalPool,ref nextPool,point,normal,texPool,new Color(.17f,.012f,.012f,.88f),
            .16f*scale,.86f*scale,4f,16f,3.5f);

    // Blood that flew on through a body, on the wall behind it.
    public void Splatter(Vector3 point,Vector3 dir,float scale)
    {
        if(!Physics.Raycast(point,dir,out var hit,2.6f,1,QueryTriggerInteraction.Ignore) || hit.collider.name=="Bus") return;
        float s=scale*(.7f+.5f*Random.value)*(1-.2f*hit.distance);
        SpawnDecal(decalPool,ref nextPool,hit.point,hit.normal,texPool,new Color(.16f,.010f,.010f,.86f),
            .30f*s,.44f*s,.25f,14f,3.5f);
    }

    // A head or a limb that comes apart.
    public void Burst(Vector3 point,Vector3 dir,float scale)
    {
        Color mist=new Color(.17f,.014f,.012f,.62f),drop=new Color(.24f,.020f,.018f,.96f);
        for(int i=0;i<7*scale && live<MaxLiveParticles;i++)
            EmitPuff(point+Random.insideUnitSphere*.07f,dir*(.6f+Random.value)+Random.insideUnitSphere*.9f+Vector3.up*.4f,
                (.16f+Random.value*.18f)*scale,.35f+Random.value*.3f,mist);
        for(int i=0;i<22*scale && live<MaxLiveParticles;i++)
            EmitDrop(point+Random.insideUnitSphere*.05f,dir*(1+Random.value*2.6f)+Random.insideUnitSphere*2.4f+Vector3.up*(1.2f+Random.value),
                .022f+Random.value*.034f,.5f+Random.value*.45f,drop);
    }
    public void Drip(Vector3 point,Vector3 velocity)
    {
        if(live<MaxLiveParticles) EmitDrop(point,velocity,.018f+Random.value*.02f,.45f+Random.value*.3f,new Color(.22f,.020f,.018f,.95f));
    }

    public void DeathDust(Vector3 position,float delay)
    {
        int slot=dustNext;
        dustNext=(dustNext+1)%MaxDelayed;
        dustPos[slot]=position;
        dustSize[slot]=1f;
        dustTimer[slot]=Mathf.Max(.01f,delay);
    }

    void EmitDeathDust(Vector3 pos,float scale)
    {
        if(live>=MaxLiveParticles) return;
        for(int i=0;i<3 && live<MaxLiveParticles;i++)
        {
            Vector3 d=Random.insideUnitSphere;d.y=Mathf.Abs(d.y)*.5f+.1f;
            EmitPuff(pos+Vector3.up*.08f+Random.insideUnitSphere*.25f,d*(.4f+Random.value*.8f),
                (.22f+Random.value*.22f)*scale,.9f+Random.value*.6f,new Color(.42f,.37f,.30f,.30f));
        }
    }

    // T7.5: one or two low puffs per footstep (callers only fire this on ground outdoors).
    public void FootDust(Vector3 pos,bool runner)
    {
        if(live>MaxLiveParticles*3/4) return;
        int n=runner?2:1;
        for(int i=0;i<n && live<MaxLiveParticles;i++)
        {
            Vector3 d=new Vector3(Random.value-.5f,.25f+Random.value*.3f,Random.value-.5f);
            EmitPuff(pos+Random.insideUnitSphere*.06f,d*(.35f+Random.value*.45f),.13f+Random.value*.10f,
                .55f+Random.value*.30f,new Color(.42f,.38f,.31f,.20f));
        }
    }

    // Somebody digs itself out: dust, and clods and pebbles that jump away.
    public void Dig(Vector3 at)
    {
        if(live>MaxLiveParticles*3/4) return;
        var side=Random.insideUnitCircle;
        var way=new Vector3(side.x,0,side.y);
        EmitPuff(at+way*.3f+Vector3.up*.1f,way*(.4f+Random.value*.5f)+Vector3.up*(.3f+Random.value*.4f),.22f+Random.value*.22f,
            .7f+Random.value*.5f,new Color(.40f,.35f,.28f,.34f));
        for(int i=0;i<3;i++)
        {
            side=Random.insideUnitCircle;
            float dark=.10f+Random.value*.14f;
            EmitDrop(at+new Vector3(side.x*.3f,.06f,side.y*.3f),new Vector3(side.x*1.5f,1.2f+Random.value*1.9f,side.y*1.5f),
                .03f+Random.value*.05f,.45f+Random.value*.35f,new Color(dark,dark*.86f,dark*.70f,1));
        }
    }

    // A foot in the water throws up drops.
    public void Splash(Vector3 at,bool hard)
    {
        if(live>MaxLiveParticles*3/4) return;
        at.y=NightWatch.Shallows(at)?.15f:.05f;
        for(int i=hard?6:3;i>0 && live<MaxLiveParticles;i--)
        {
            var d=Random.insideUnitCircle;
            EmitDrop(at+new Vector3(d.x*.12f,.02f,d.y*.12f),new Vector3(d.x*1.1f,Random.Range(.9f,hard?2.4f:1.6f),d.y*1.1f),
                Random.Range(.025f,.055f),Random.Range(.3f,.5f),new Color(.42f,.46f,.44f,.5f));
        }
    }

    // Something very heavy lands: a low wall of dust and thrown soil.
    public void GroundBlow(Vector3 point,float scale)
    {
        for(int i=0;i<16*scale && live<MaxLiveParticles;i++)
        {
            float a=Random.value*Mathf.PI*2;
            Vector3 d=new(Mathf.Cos(a),0,Mathf.Sin(a));
            EmitPuff(point+d*(.4f*scale)+Vector3.up*.1f,d*Random.Range(1.6f,4.2f)*scale+Vector3.up*Random.Range(.3f,1.5f),
                Random.Range(.45f,.95f)*scale,Random.Range(.8f,1.6f),new Color(.40f,.36f,.30f,.42f));
        }
        for(int i=0;i<8*scale && live<MaxLiveParticles;i++)
            EmitSpark(point+Vector3.up*.1f,Random.insideUnitSphere*3*scale+Vector3.up*Random.Range(1.5f,4.5f),.03f,Random.Range(.3f,.6f),new Color(1f,.62f,.28f,1f));
    }
    // Dust kicked up along a growing ring on the ground.
    public void RingDust(Vector3 centre,float radius)
    {
        for(int i=0;i<9 && live<MaxLiveParticles*3/4;i++)
        {
            float a=Random.value*Mathf.PI*2;
            Vector3 d=new(Mathf.Cos(a),0,Mathf.Sin(a));
            EmitPuff(centre+d*radius,d*2.4f+Vector3.up*.7f,Random.Range(.24f,.42f),Random.Range(.35f,.65f),new Color(.42f,.37f,.30f,.30f));
        }
    }
    // Shots on bronze. The glowing cracks give more light.
    public void BronzeSpark(Vector3 point,Vector3 back,bool weak)
    {
        int count=weak?7:3;
        for(int i=0;i<count && live<MaxLiveParticles;i++)
            EmitSpark(point,(back+Random.insideUnitSphere*.9f)*Random.Range(2.2f,5.5f),weak?.035f:.022f,Random.Range(.18f,.4f),
                weak?new Color(1f,.5f,.16f,1f):new Color(1f,.85f,.6f,1f));
        if(weak) LightFlash(point+back*.2f,new Color(1f,.5f,.2f),3f,3f,.12f);
    }

    // T7.6: Mustang & Sally blast - fireball, smoke, sparks, light pulse and scorch mark.
    public void Explosion(Vector3 point)
    {
        Vector3 raised=point+Vector3.up*.15f;
        if(live<MaxLiveParticles)
        {
            for(int i=0;i<7 && live<MaxLiveParticles;i++)
            {
                Vector3 d=Random.insideUnitSphere;d.y=Mathf.Abs(d.y)*.8f;
                EmitFire(raised+Random.insideUnitSphere*.18f,d*(1.2f+Random.value*2.2f)+Vector3.up*(.6f+Random.value),
                    .42f+Random.value*.55f,.28f+Random.value*.24f,
                    new Color(1f,.62f+.25f*Random.value,.25f+.16f*Random.value,1f));
            }
        }
        int smoke=live<MaxLiveParticles?7:3;
        for(int i=0;i<smoke && live<MaxLiveParticles;i++)
        {
            Vector3 d=Random.insideUnitSphere;d.y=Mathf.Abs(d.y)*.6f+.3f;
            float g=.14f+.10f*Random.value;
            EmitPuff(raised+d*.3f,d*(.8f+Random.value*1.8f)+Vector3.up*(.8f+Random.value*1.1f),
                .55f+Random.value*.60f,1.1f+Random.value*1.1f,new Color(g,g*.94f,g*.88f,.55f));
        }
        if(live<MaxLiveParticles)
        {
            for(int i=0;i<16 && live<MaxLiveParticles;i++)
            {
                Vector3 d=Random.onUnitSphere;d.y=Mathf.Abs(d.y)*.7f+.15f;
                EmitSpark(raised+d*.1f,d*(3.5f+Random.value*7f),.02f+Random.value*.03f,
                    .25f+Random.value*.5f,new Color(1f,.70f,.32f,1f));
            }
        }
        LightFlash(raised+Vector3.up*.35f,new Color(1f,.56f,.22f),11f,9f,.28f);
        if(Physics.Raycast(point+Vector3.up*.6f,Vector3.down,out var hit,3.2f,1,QueryTriggerInteraction.Ignore))
        {
            float s=1.25f+Random.value*.3f;
            SpawnDecal(decalChip,ref nextChip,hit.point,hit.normal,texScorch,new Color(.025f,.022f,.02f,.88f),
                s,s,.22f,20f,3f);
        }
    }

    // A flashbang: a white light and sparks, with hardly any smoke.
    public void FlashBurst(Vector3 point)
    {
        for(int i=0;i<18 && live<MaxLiveParticles;i++)
            EmitSpark(point,Random.onUnitSphere*Random.Range(3f,9f),.022f+Random.value*.02f,.18f+Random.value*.3f,new Color(1f,.97f,.88f,1f));
        for(int i=0;i<3 && live<MaxLiveParticles;i++)
            EmitFire(point,Random.insideUnitSphere*.6f,.9f+Random.value*.4f,.12f+Random.value*.08f,new Color(1f,1f,.96f,1f));
        for(int i=0;i<3 && live<MaxLiveParticles;i++)
            EmitPuff(point,Random.insideUnitSphere*.7f+Vector3.up*.5f,.5f,1.2f,new Color(.8f,.8f,.8f,.35f));
        LightFlash(point,new Color(1f,.98f,.92f),16f,14f,.22f);
    }
    // For the clouds of smoke grenades, which WatchView draws itself.
    internal Material SmokeMaterial(Texture puff)=>PuffMaterial(puff,.7f);

    internal void AdvanceBurstPreview(float seconds)
    {
        foreach(var system in new[]{puffs,sparks,fire})
        {
            system.Simulate(seconds,false,false);
            system.Play(false);
        }
    }

    // The ground front stays visible even under a low ceiling.
    public void NukeFlash(Vector3 at)
    {
        for(int i=0;i<32 && live<MaxLiveParticles;i++)
        {
            float angle=i*Mathf.PI/16;
            Vector3 radial=new(Mathf.Cos(angle),0,Mathf.Sin(angle));
            EmitFire(at+radial*.85f,radial*Random.Range(10f,18f)+Vector3.up*Random.Range(1.5f,4f),
                Random.Range(2.4f,4.2f),1.05f,new Color(1,.63f,.19f,.89f));
        }
        var core=at+Vector3.up*2;
        LightFlash(core,new Color(1,.68f,.32f),48,35,.68f);
        RingQuad(core,new Color(1,.81f,.46f,.95f),1,48,.85f,3);
        RingQuad(core,new Color(1,.51f,.18f,.7f),1,65,1.35f,2);
        // A rising column rolls out into a cap above the roofs. Dust races ahead at street level.
        for(int i=0;i<52 && live+4<=MaxLiveParticles;i++)
        {
            float angle=i*2.39996f;
            Vector3 radial=new(Mathf.Cos(angle),0,Mathf.Sin(angle));
            float speed=Random.Range(4f,9f);
            EmitFire(core+radial*.6f,radial*speed+Vector3.up*Random.Range(9f,13f),
                Random.Range(4f,8f),1.85f,new Color(1,.54f,.13f,.87f));
            EmitPuff(core+radial*1.1f,radial*speed*.68f+Vector3.up*10,
                Random.Range(5f,9f),3.2f,new Color(.28f,.22f,.19f,.75f));
            if(i%2==0)
                EmitFire(core,radial*1.55f+Vector3.up*(2+i*.18f),4,2,new Color(1,.74f,.25f,.9f));
            else
                EmitPuff(at,radial*15+Vector3.up,3.8f,1.65f,new Color(.53f,.41f,.29f,.5f));
            EmitSpark(core,radial*Random.Range(10f,22f)+Vector3.up*Random.Range(3f,16f),
                .09f,1.4f,new Color(1,.71f,.28f,1));
        }
    }

    // T7.7: subtle pickup / station effects.
    public void PickupSpawn(Vector3 point,int kind)
    {
        Color c=PickupColor(kind);
        if(live<MaxLiveParticles)
        {
            for(int i=0;i<8 && live<MaxLiveParticles;i++)
            {
                Vector3 d=new Vector3(Random.value-.5f,1.2f+Random.value,Random.value-.5f).normalized;
                EmitSpark(point+Vector3.up*.1f+Random.insideUnitSphere*.08f,d*(.5f+Random.value*.9f),
                    .014f+Random.value*.012f,.55f+Random.value*.5f,c);
            }
        }
        LightFlash(point+Vector3.up*.3f,c,3.6f,1.6f,.35f);
        RingQuad(point+Vector3.up*.05f,new Color(c.r,c.g,c.b,.9f),.5f,1.7f,.6f,1.2f);
    }

    public void PickupCollect(Vector3 point,int kind)
    {
        if(kind==2){NukeFlash(point);return;}
        Color c=PickupColor(kind);
        if(live<MaxLiveParticles)
        {
            for(int i=0;i<10 && live<MaxLiveParticles;i++)
            {
                Vector3 d=new Vector3(Random.value-.5f,1f+Random.value*1.2f,Random.value-.5f).normalized;
                EmitSpark(point,d*(1.0f+Random.value*1.4f),.016f+Random.value*.014f,.45f+Random.value*.35f,c);
            }
        }
        LightFlash(point+Vector3.up*.2f,c,4.5f,2.2f,.4f);
        RingQuad(point+Vector3.up*.2f,c,.35f,1.9f,.5f,2.0f);
    }

    public void PerkRing(Vector3 point)
    {
        RingQuad(point,new Color(1f,.72f,.36f,.95f),.4f,2.3f,.65f,1.6f);
        if(live<MaxLiveParticles)
        {
            for(int i=0;i<10 && live<MaxLiveParticles;i++)
            {
                Vector3 d=new Vector3(Random.value-.5f,1.1f+Random.value,Random.value-.5f).normalized;
                EmitSpark(point+Random.insideUnitSphere*.25f,d*(.8f+Random.value*1.4f),.015f+Random.value*.012f,
                    .5f+Random.value*.5f,new Color(1f,.74f,.36f,1f));
            }
        }
        LightFlash(point,new Color(1f,.75f,.42f),4f,2f,.4f);
    }

    public void BoxPop(Vector3 point)
    {
        if(live<MaxLiveParticles)
        {
            for(int i=0;i<8 && live<MaxLiveParticles;i++)
            {
                Vector3 d=new Vector3(Random.value-.5f,1f+Random.value,Random.value-.5f).normalized;
                EmitSpark(point,d*(.7f+Random.value*1.3f),.015f+Random.value*.012f,.45f+Random.value*.4f,
                    new Color(1f,.76f,.38f,1f));
            }
            for(int i=0;i<2 && live<MaxLiveParticles;i++)
                EmitPuff(point,new Vector3((Random.value-.5f)*.6f,.4f+Random.value*.4f,(Random.value-.5f)*.6f),
                    .14f+Random.value*.08f,.5f+Random.value*.3f,new Color(.5f,.47f,.42f,.26f));
        }
        LightFlash(point,new Color(1f,.78f,.42f),3.6f,1.8f,.3f);
    }

    // Sparrow round: one ember — a small additive glow that rises and cools.
    public void Ember(Vector3 pos,Vector3 vel,float size,float life)
    {
        if(live>=MaxLiveParticles) return;
        float k=Random.value;
        EmitFire(pos,vel,size,life,new Color(1f,.52f+.26f*k,.18f+.18f*k,1f));
    }

    public void PowerSpark(Vector3 point)
    {
        if(live<MaxLiveParticles)
        {
            for(int i=0;i<14 && live<MaxLiveParticles;i++)
            {
                Vector3 d=Random.onUnitSphere;d.y=Mathf.Abs(d.y)*.6f+.15f;
                EmitSpark(point,d*(2.2f+Random.value*4.5f),.014f+Random.value*.018f,.15f+Random.value*.35f,
                    new Color(.72f,.94f,1f,1f));
            }
            for(int i=0;i<2 && live<MaxLiveParticles;i++)
                EmitPuff(point,new Vector3((Random.value-.5f)*.5f,.3f+Random.value*.3f,(Random.value-.5f)*.5f),
                    .12f+Random.value*.08f,.6f,new Color(.55f,.55f,.55f,.24f));
        }
        LightFlash(point,new Color(.72f,.94f,1f),5f,3f,.12f);
    }

    // A thin additive line for a discharge.
    public Material Filament(float boost)=>SparkMaterial(texTracer,1f,boost);

    // Where bare copper touches water: hot specks, drops thrown up and a wisp of steam.
    public void WaterSpark(Vector3 point,float scale)
    {
        for(int i=(int)(9*scale);i>0 && live<MaxLiveParticles;i--)
        {
            var d=Random.onUnitSphere;d.y=Mathf.Abs(d.y)*.8f+.2f;
            EmitSpark(point,d*Random.Range(1.2f,4.2f),Random.Range(.008f,.02f),Random.Range(.12f,.4f),i%3==0?new Color(1f,.86f,.62f,1f):new Color(.72f,.86f,1f,1f));
        }
        for(int i=(int)(5*scale);i>0 && live<MaxLiveParticles;i--)
        {
            var d=Random.insideUnitCircle;
            EmitDrop(point,new Vector3(d.x*1.1f,Random.Range(.9f,2.1f),d.y*1.1f),Random.Range(.02f,.04f),.45f,new Color(.46f,.52f,.56f,.5f));
        }
        if(live<MaxLiveParticles)
            EmitPuff(point+Vector3.up*.06f,new Vector3(0,.35f,0),.22f*scale,1.1f,new Color(.62f,.66f,.70f,.16f));
        LightFlash(point+Vector3.up*.3f,new Color(.55f,.76f,1f),5.5f*scale+1,2.6f*scale,.13f);
    }

    public void HurtPuff(Vector3 point,Vector3 dir)
    {
        if(live>=MaxLiveParticles) return;
        for(int i=0;i<2 && live<MaxLiveParticles;i++)
            EmitPuff(point+Random.insideUnitSphere*.1f,dir*(.3f+i*.3f)+Random.insideUnitSphere*.3f,
                .18f+Random.value*.12f,.35f,new Color(.22f,.02f,.018f,.40f));
    }

    public void MeleeWhoosh(Vector3 point,Vector3 dir)
    {
        if(live>=MaxLiveParticles) return;
        for(int i=0;i<2 && live<MaxLiveParticles;i++)
            EmitPuff(point+Random.insideUnitSphere*.12f,dir*(1.1f+.5f*i)+Random.insideUnitSphere*.25f,
                .14f+Random.value*.08f,.30f,new Color(.5f,.48f,.44f,.16f));
    }

    // ------------------------------------------------------------------ runtime textures

    static float Hash(int x,int y)
    {
        uint h=(uint)(x*374761393+y*668265263);
        h=(h^(h>>13))*1274126177u;
        h^=h>>16;
        return (h&0xffffff)/16777216f;
    }

    static Texture2D Finish(Color32[] px,int w,int h,string name)
    {
        var t=new Texture2D(w,h,TextureFormat.RGBA32,false,false);
        t.name=name;
        t.wrapMode=TextureWrapMode.Clamp;
        t.filterMode=FilterMode.Bilinear;
        t.SetPixels32(px);
        t.Apply(false,false);
        return t;
    }

    static Texture2D MakePuff(int n)
    {
        var px=new Color32[n*n];
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            float u=(x+.5f)/n*2f-1f,v=(y+.5f)/n*2f-1f;
            float r=Mathf.Sqrt(u*u+v*v);
            float coarse=Hash(x*4/n,y*4/n)*.5f+Hash(x*8/n+7,y*8/n+3)*.5f;
            float shape=Mathf.Clamp01(1f-r);
            shape=shape*shape*(1.5f-.95f*coarse);
            float fine=.78f+.22f*Hash(x*2/n+11,y*2/n+5);
            byte a=(byte)(Mathf.Clamp01(shape*fine)*255f);
            byte c=(byte)((0.74f+.26f*coarse)*255f);
            px[y*n+x]=new Color32(c,c,c,a);
        }
        return Finish(px,n,n,"Fx puff");
    }

    static Texture2D MakeSpark(int n)
    {
        var px=new Color32[n*n];
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            float u=(x+.5f)/n*2f-1f,v=(y+.5f)/n*2f-1f;
            float r=Mathf.Sqrt(u*u+v*v);
            float a=Mathf.Clamp01(Mathf.Exp(-r*r*7f)*1.25f*(1f-r));
            byte b=(byte)(a*255f);
            px[y*n+x]=new Color32(255,255,255,b);
        }
        return Finish(px,n,n,"Fx spark");
    }

    static Texture2D MakeStar(int n)
    {
        var px=new Color32[n*2*n];
        for(int y=0;y<n;y++)
        for(int x=0;x<n*2;x++)
        {
            int f=x>=n?1:0;
            float fx=((x-f*n)+.5f)/n*2f-1f,fy=(y+.5f)/n*2f-1f;
            float r=Mathf.Sqrt(fx*fx+fy*fy);
            float ang=Mathf.Atan2(fy,fx);
            float ph=f*.9f;
            float lobes=Mathf.Pow(Mathf.Abs(Mathf.Cos(ang*3f+ph)),12f)*1.25f
                       +Mathf.Pow(Mathf.Abs(Mathf.Cos(ang*5f+1.1f+ph*.7f)),22f)*.65f
                       +Mathf.Pow(Mathf.Abs(Mathf.Cos(ang*2f+.4f)),30f)*.55f;
            float ray=lobes*Mathf.Pow(Mathf.Clamp01(1f-r),1.5f)*1.4f;
            float core=Mathf.Exp(-r*r*15f)*2.1f;
            float a=Mathf.Clamp01((core+ray)*Mathf.Clamp01((1f-r)*5f));
            byte b=(byte)(a*255f);
            px[y*n*2+x]=new Color32(255,255,255,b);
        }
        return Finish(px,n*2,n,"Fx star");
    }

    static Texture2D MakeTracer(int w,int h)
    {
        var px=new Color32[w*h];
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            float u=(x+.5f)/w,v=(y+.5f)/h*2f-1f;
            float width=Mathf.Pow(Mathf.Clamp01(1f-Mathf.Abs(v)),2.4f);
            float head=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(u/.12f));
            float tail=1f-Mathf.SmoothStep(0f,1f,Mathf.Clamp01((u-.72f)/.28f))*.9f;
            float a=Mathf.Clamp01(width*head*tail*1.4f);
            byte b=(byte)(a*255f);
            px[y*w+x]=new Color32(255,255,255,b);
        }
        return Finish(px,w,h,"Fx tracer");
    }

    static Texture2D MakeRing(int n)
    {
        var px=new Color32[n*n];
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            float u=(x+.5f)/n*2f-1f,v=(y+.5f)/n*2f-1f;
            float r=Mathf.Sqrt(u*u+v*v);
            float band=Mathf.Exp(-Mathf.Pow((r-.78f)*10.5f,2f));
            float halo=Mathf.Pow(Mathf.Clamp01(1f-r),3f)*.18f;
            float a=Mathf.Clamp01((band+halo)*Mathf.Clamp01((1f-r)*12f));
            byte b=(byte)(a*255f);
            px[y*n+x]=new Color32(255,255,255,b);
        }
        return Finish(px,n,n,"Fx ring");
    }

    static Texture2D MakeChip(int n)
    {
        var px=new Color32[n*n];
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            float u=(x+.5f)/n*2f-1f,v=(y+.5f)/n*2f-1f;
            float r=Mathf.Sqrt(u*u+v*v);
            float ang=Mathf.Atan2(v,u);
            float n1=Hash(x/5+3,y/5+9)*.5f+Hash(x/11+1,y/11+4)*.5f;
            float edge=.5f+.22f*n1+.1f*Mathf.Sin(ang*3f+n1*6f);
            float a=Mathf.SmoothStep(0f,1f,Mathf.Clamp01((edge-r)/.18f))*(.78f+.22f*n1);
            byte b=(byte)(Mathf.Clamp01(a)*255f);
            px[y*n+x]=new Color32(255,255,255,b);
        }
        return Finish(px,n,n,"Fx chip");
    }

    // A bullet hole in colour: a dark middle and the broken material round it.
    static Texture2D MakeMark(int n,int surface)
    {
        var px=new Color32[n*n];
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            float u=(x+.5f)/n*2f-1f,v=(y+.5f)/n*2f-1f;
            // Wood splits along the grain.
            if(surface==Wood) v*=2.3f;
            float r=Mathf.Sqrt(u*u+v*v),ang=Mathf.Atan2(v,u);
            float rough=Hash(x/4+3,y/4+9)*.5f+Hash(x/9+1,y/9+4)*.5f;
            float edge=surface==Metal?.62f+.05f*rough:.62f+.26f*rough+.07f*Mathf.Sin(ang*5f+rough*5f);
            float hole=surface==Metal?.34f:surface==Wood?.24f:.20f+.08f*rough;
            float body=Mathf.SmoothStep(0f,1f,Mathf.Clamp01((edge-r)/(surface==Metal?.10f:.16f)));
            float dark=Mathf.SmoothStep(0f,1f,Mathf.Clamp01((hole-r)/.14f+.5f));
            Color rim=surface==Metal?new Color(.60f,.60f,.58f):surface==Wood?new Color(.66f,.50f,.31f):new Color(.60f,.47f,.38f);
            var c=Color.Lerp(rim*(.72f+.4f*rough),new Color(.03f,.028f,.025f),dark);
            c.a=body*Mathf.Lerp(.62f,1f,dark);
            px[y*n+x]=c;
        }
        return Finish(px,n,n,"Fx mark "+surface);
    }

    static Texture2D MakePool(int n)
    {
        var px=new Color32[n*n];
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            float u=(x+.5f)/n*2f-1f,v=(y+.5f)/n*2f-1f;
            float r=Mathf.Sqrt(u*u+v*v);
            float ang=Mathf.Atan2(v,u);
            float n1=Hash(x/6+5,y/6+2)*.5f+Hash(x/13+9,y/13+7)*.5f;
            float lobes=.74f+.12f*Mathf.Sin(ang*3f+1.3f)+.08f*Mathf.Sin(ang*5f+2.6f)+.06f*Mathf.Sin(ang*7f+.7f);
            float edge=lobes+.16f*(n1-.5f);
            float body=Mathf.SmoothStep(0f,1f,Mathf.Clamp01((edge-r)/.07f));
            float a=body*(.74f+.26f*n1)*.9f;
            byte b=(byte)(Mathf.Clamp01(a)*255f);
            px[y*n+x]=new Color32(255,255,255,b);
        }
        return Finish(px,n,n,"Fx blood pool");
    }

    static Texture2D MakeScorch(int n)
    {
        var px=new Color32[n*n];
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            float u=(x+.5f)/n*2f-1f,v=(y+.5f)/n*2f-1f;
            float r=Mathf.Sqrt(u*u+v*v);
            float ang=Mathf.Atan2(v,u);
            float n1=Hash(x/5+1,y/5+7)*.5f+Hash(x/12+3,y/12+11)*.5f;
            float streak=.72f+.28f*Hash((int)(ang*10f+50f),x/7+1);
            float edge=.86f+.12f*(n1-.5f);
            float body=Mathf.SmoothStep(0f,1f,Mathf.Clamp01((edge-r)/.62f));
            float a=body*(.5f+.5f*n1)*streak;
            byte b=(byte)(Mathf.Clamp01(a)*255f);
            px[y*n+x]=new Color32(255,255,255,b);
        }
        return Finish(px,n,n,"Fx scorch");
    }
}
