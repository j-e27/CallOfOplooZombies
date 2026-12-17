using UnityEngine;
using UnityEngine.Rendering;

// WS-7 T7.1: pooled combat VFX. One instance owns every particle system, point light,
// tracer, flash quad and decal used by gunfire, impacts, blood, dust, explosions and
// pickups. All textures and materials are generated once in the constructor; Tick and the
// Emit/Impact/Blood methods allocate nothing per frame.
//
// Budget: 4 ParticleSystems (<= 8), 3 point lights, 8 flash quads, 8 tracers, 32 chip/scorch
// decals, 24 blood-pool decals. Live particles are capped at MaxLiveParticles; non-critical
// effects (dust, footsteps, pickup sparks) are skipped when the cap is approached.
public sealed class Fx
{
    public const int MaxLiveParticles=400;
    // Surface ids shared with WatchView.Fx.cs.
    public const int Masonry=0,Wood=1,Foliage=2,Ground=3;

    const int FlashMuzzle=0,FlashRing=1,FlashNuke=2,MaxDelayed=8;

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

    readonly Transform holder;
    Camera cam;
    float camRetry;

    readonly Shader sparkShader,puffShader;
    readonly Texture2D texPuff,texSpark,texStar,texTracer,texRing,texGlow,texChip,texPool,texScorch;
    readonly Material sparkMat,puffMat,dropMat,fireMat;

    readonly ParticleSystem sparks,puffs,drops,fire;
    readonly FlashQuad[] flashes=new FlashQuad[8];
    readonly TracerQuad[] tracers=new TracerQuad[8];
    readonly Decal[] decalChip=new Decal[32];
    readonly Decal[] decalPool=new Decal[24];
    int nextTracer,nextChip,nextPool;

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
        texGlow=MakeGlow(64);
        texChip=MakeChip(64);
        texPool=MakePool(128);
        texScorch=MakeScorch(128);

        sparkMat=SparkMaterial(texSpark,1f,2.2f);
        fireMat=SparkMaterial(texPuff,1f,2.6f);
        puffMat=PuffMaterial(texPuff,.28f);
        dropMat=PuffMaterial(texPuff,.07f);

        // Flash quads: 4 muzzle stars (2-frame flipbook), 2 ring pulses, 2 nuke glow layers.
        for(int i=0;i<flashes.Length;i++)
        {
            int kind=i<4?FlashMuzzle:i<6?FlashRing:FlashNuke;
            Texture tex=kind==FlashMuzzle?texStar:kind==FlashRing?texRing:texGlow;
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
        for(int i=0;i<decalChip.Length;i++) decalChip[i]=MakeDecal("chip "+i);
        for(int i=0;i<decalPool.Length;i++) decalPool[i]=MakeDecal("pool "+i);

        for(int i=0;i<lights.Length;i++)
        {
            var go=new GameObject("Fx light "+i);
            go.transform.SetParent(holder,false);
            var l=go.AddComponent<Light>();
            l.type=LightType.Point;
            l.shadows=LightShadows.None;
            l.intensity=0f;
            l.enabled=false;
            lights[i]=l;
        }

        sparks=MakeSystem("Fx sparks",sparkMat,160,.9f,ParticleSystemRenderMode.Stretch,1f,.35f,.55f);
        puffs=MakeSystem("Fx puffs",puffMat,200,-.02f,ParticleSystemRenderMode.Billboard,.8f,2.0f,.25f);
        drops=MakeSystem("Fx drops",dropMat,128,1.6f,ParticleSystemRenderMode.Billboard,1f,.5f,.7f);
        fire=MakeSystem("Fx fire",fireMat,64,-.12f,ParticleSystemRenderMode.Billboard,.75f,1.65f,.3f);
    }

    // ------------------------------------------------------------------ materials / meshes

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

    public void Tick(float dt,Vector3 focus)
    {
        if(dt<0f) dt=0f;
        if(dt>.12f) dt=.12f;
        if(cam==null || !cam.isActiveAndEnabled)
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
            else if(q.kind==FlashRing)
            {
                float e=1f-fade*fade;
                PlaceBillboard(q.tr,q.tr.position,Mathf.Lerp(q.size0,q.size1,e),q.roll);
                q.mat.SetFloat("_Boost",q.boost*fade*fade);
            }
            else
            {
                // Nuke wash: a huge camera-locked additive glow that flares in and decays.
                float up=Mathf.Clamp01(q.age/.04f);
                float down=Mathf.Clamp01((q.life-q.age)/.55f);
                if(cam!=null)
                {
                    q.tr.SetPositionAndRotation(cam.transform.position+cam.transform.forward*3.5f,cam.transform.rotation);
                    q.tr.localScale=new Vector3(q.size0,q.size0,1f);
                }
                q.mat.SetFloat("_Boost",q.boost*up*down*up);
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
        Vector3 d=t.to-t.from;
        float len=d.magnitude;
        if(len<.01f){t.mr.enabled=false;t.on=false;return;}
        Vector3 dir=d/len,mid=(t.from+t.to)*.5f;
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
        t.tr.SetPositionAndRotation(mid,rot);
        t.tr.localScale=new Vector3(len,t.width,1f);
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

    void SpawnDecal(Decal[] pool,ref int cursor,Vector3 point,Vector3 normal,Texture tex,Color tint,
        float s0,float s1,float grow,float life,float fade)
    {
        var d=pool[cursor];
        cursor=(cursor+1)%pool.Length;
        Vector3 n=normal.sqrMagnitude>.001f?normal.normalized:Vector3.up;
        float roll=Random.value*360f;
        d.on=true;d.age=0f;d.life=life;d.grow=grow;d.startScale=s0;d.endScale=s1;d.fade=fade;d.lastAlpha=1f;
        d.tr.position=point+n*.014f;
        d.tr.rotation=Quaternion.FromToRotation(Vector3.back,n)*Quaternion.AngleAxis(roll,n);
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
    public void Muzzle(Vector3 pos,Vector3 forward,float scale,bool lastShot)
    {
        var q=FreeFlash(FlashMuzzle);
        if(q!=null)
        {
            q.on=true;q.age=0f;q.life=.052f;q.size0=.15f*scale;q.size1=q.size0*1.15f;
            q.roll=Random.value*360f;q.boost=6.5f;
            q.mr.enabled=true;
            q.mat.SetColor("_Tint",new Color(1f,.80f,.50f,1f));
            q.mat.SetFloat("_Boost",q.boost);
            q.mat.SetFloat("_Frame",0f);
            PlaceBillboard(q.tr,pos,q.size0,q.roll);
        }
        float heat=Mathf.Clamp01((scale-.72f)/.72f);
        LightFlash(pos+forward*.12f,new Color(1f,.66f,.34f),6f+2f*heat,2.6f+2.6f*heat,.045f);
        if(live>=MaxLiveParticles) return;
        int wisps=lastShot?3:2;
        for(int i=0;i<wisps;i++)
        {
            Vector3 d=forward*(1.3f+.55f*i)+Vector3.up*(.22f+.15f*i)+Random.insideUnitSphere*.30f;
            EmitPuff(pos+forward*(.06f+.05f*i)+Random.insideUnitSphere*.02f,d,.065f+.035f*i,.48f+.22f*i,
                new Color(.62f,.60f,.57f,.30f-.06f*i));
        }
    }

    public void Tracer(Vector3 from,Vector3 to,float width)
    {
        Vector3 d=to-from;
        float len=d.magnitude;
        if(len<1.2f) return;
        var t=tracers[nextTracer];
        nextTracer=(nextTracer+1)%tracers.Length;
        t.on=true;t.age=0f;t.life=.048f;t.from=from+d*(.18f/len);t.to=to;t.width=width;t.boost=3.4f;
        t.mr.enabled=true;
        t.mat.SetColor("_Tint",new Color(1f,.82f,.52f,1f));
        t.mat.SetFloat("_Boost",t.boost);
        UpdateTracer(t);
    }

    // T7.3: sparks + surface-tinted dust + a small chip decal aligned to the hit normal.
    public void Impact(Vector3 point,Vector3 normal,int surface,float scale)
    {
        Vector3 n=normal.sqrMagnitude>.001f?normal.normalized:Vector3.up;
        if(surface!=Ground && surface!=Foliage && live<MaxLiveParticles)
        {
            int count=surface==Masonry?9:5;
            count=Mathf.RoundToInt(count*Mathf.Clamp(scale,.6f,1.6f));
            for(int i=0;i<count && live<MaxLiveParticles;i++)
            {
                Vector3 d=(n*.75f+Random.insideUnitSphere).normalized;
                if(d.y<0f) d.y*=.4f;
                EmitSpark(point+n*.03f,d*(2.4f+Random.value*6.0f),.014f+Random.value*.022f,
                    .10f+Random.value*.22f,new Color(1f,.72f,.34f,1f));
            }
        }
        if(live<MaxLiveParticles)
        {
            Color dust=surface==Masonry?new Color(.54f,.52f,.48f,.42f):
                surface==Wood?new Color(.40f,.30f,.19f,.44f):
                surface==Foliage?new Color(.27f,.33f,.19f,.40f):
                new Color(.44f,.38f,.30f,.36f);
            int puffsN=surface==Masonry?3:2;
            for(int i=0;i<puffsN && live<MaxLiveParticles;i++)
            {
                Vector3 d=n*.6f+Random.insideUnitSphere*.7f+Vector3.up*.22f;
                EmitPuff(point+n*.05f,d*(.7f+Random.value*1.2f),.08f+Random.value*.10f,
                    .45f+Random.value*.45f,dust);
            }
        }
        if(surface!=Foliage)
        {
            float s=.045f*scale;
            SpawnDecal(decalChip,ref nextChip,point,n,texChip,new Color(.06f,.055f,.05f,.85f),s,s,0f,20f,3f);
        }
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

    // T7.6: nuke white wash on top of the Grade request (see report to lead).
    public void NukeFlash(Vector3 at)
    {
        for(int i=0;i<2;i++)
        {
            var q=FreeFlash(FlashNuke);
            if(q==null) break;
            q.on=true;q.age=0f;q.life=i==0?.95f:.55f;q.size0=i==0?26f:10f;q.boost=i==0?5.5f:7f;
            q.mr.enabled=true;
            q.mat.SetColor("_Tint",i==0?new Color(1f,.97f,.92f,1f):new Color(1f,1f,.97f,1f));
            q.mat.SetFloat("_Boost",0f);
            if(cam!=null)
            {
                q.tr.SetPositionAndRotation(cam.transform.position+cam.transform.forward*3.5f,cam.transform.rotation);
                q.tr.localScale=new Vector3(q.size0,q.size0,1f);
            }
        }
        LightFlash(at+Vector3.up*1.5f,new Color(1f,.96f,.90f),30f,12f,.8f);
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

    static Texture2D MakeGlow(int n)
    {
        var px=new Color32[n*n];
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            float u=(x+.5f)/n*2f-1f,v=(y+.5f)/n*2f-1f;
            float r=Mathf.Sqrt(u*u+v*v);
            float a=Mathf.Clamp01(Mathf.Exp(-r*r*4.2f)*Mathf.Clamp01((1f-r)*3f));
            byte b=(byte)(a*255f);
            px[y*n+x]=new Color32(255,255,255,b);
        }
        return Finish(px,n,n,"Fx glow");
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
