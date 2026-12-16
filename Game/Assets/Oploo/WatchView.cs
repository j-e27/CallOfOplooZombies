using UnityEngine;
using System.Collections.Generic;

// Shared materials and a reusable cast. No navigation or health rules here.
public sealed partial class WatchView
{
    readonly Transform root;
    readonly Material boots,trim;
    readonly Hollow.Wardrobe wardrobe;
    readonly Transform actor;
    readonly List<Hollow> cast=new();
    readonly Transform blaster,slash;
    readonly GameObject flash;
    int shots;
    readonly AudioSource sound;
    readonly AudioClip zap,impact,hit,finish,click,groan,scuff;
    readonly AudioSource[] nearby=new AudioSource[12];
    int channel;

    void PlayNearby(AudioClip clip,Vector3 position,float volume,float pitch)
    {
        for(int i=0;i<nearby.Length;i++)
        {
            channel=(channel+1)%nearby.Length;
            var emitter=nearby[channel];
            if(emitter.isPlaying) continue;
            emitter.transform.position=position;
            emitter.pitch=pitch;
            emitter.PlayOneShot(clip,volume);
            return;
        }
    }
    int cleared;
    float lastReload,voiceTimer;
    Vector3 lastPosition;
    float movement,phase;
    float previousHurt;
    public Vector3 DoorVisitor { get; private set; }

    static Transform Shape(Transform parent,string name,Vector3 position,Vector3 size,Material mat,PrimitiveType type=PrimitiveType.Cube)
    {
        var item=GameObject.CreatePrimitive(type);
        item.name=name;
        var collider=item.GetComponent<Collider>();
        collider.enabled=false;
        Object.Destroy(collider);
        item.transform.SetParent(parent,false);
        item.transform.localPosition=position;
        item.transform.localScale=size;
        item.GetComponent<Renderer>().sharedMaterial=mat;
        return item.transform;
    }

    static AudioClip Tone(string name,float frequency,float length,float grit=0)
    {
        int n=(int)(44100*length);
        var data=new float[n];
        var rng=new System.Random(n);
        float rumble=0;
        for(int i=0;i<n;i++)
        {
            float t=i/44100f, phase=t*frequency*2*Mathf.PI;
            float noise=(float)rng.NextDouble()*2-1;
            rumble=Mathf.Lerp(rumble,noise,.08f);
            phase*=1-.24f*t/length;
            float body=.4f*Mathf.Sin(phase)+.2f*Mathf.Sin(phase*2.02f)+.12f*Mathf.Sin(phase*2.73f);
            float attack=Mathf.Min(1,t*(length>.5f?10:500));
            data[i]=attack*Mathf.Exp(-5*t/length)*Mathf.Clamp(body+grit*(rumble*2+noise*Mathf.Exp(-90*t)),-1,1);
        }
        var clip=AudioClip.Create(name,n,1,44100,false);
        clip.SetData(data,0);
        return clip;
    }

    public WatchView(VillageWalk player)
    {
        var source=player.GetComponentInChildren<Renderer>().sharedMaterial;
        Material Paint(string code,bool lit=false)
        {
            ColorUtility.TryParseHtmlString("#"+code,out var colour);
            var m=new Material(source){color=colour};
            if(lit){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",colour*2);m.color=colour*3;}
            return m;
        }
        actor=player.transform;
        boots=Paint("252633");

        trim=Paint("E5A94A");
        wardrobe=new Hollow.Wardrobe(source,Paint("80D9FF",true));
        var amber=Paint("FFA43C",true);
        root=new GameObject("Night watch").transform;
        sound=root.gameObject.AddComponent<AudioSource>();
        sound.spatialBlend=0;
        zap=Tone("Starter",134,.26f,.94f);
        hit=Tone("Contact",203,.11f,.62f);
        finish=Tone("Hollow fades",91,.48f,.78f);
        click=Tone("Latch",1230,.067f,.66f);
        groan=Tone("Near breath",113,1.15f,1.1f);
        scuff=Tone("Gravel step",78,.19f,1.35f);
        for(int i=0;i<nearby.Length;i++)
        {
            var emitter=new GameObject("Village sound").AddComponent<AudioSource>();
            emitter.transform.SetParent(root,false);
            emitter.playOnAwake=false;
            emitter.spatialBlend=1;
            emitter.dopplerLevel=0;
            emitter.rolloffMode=AudioRolloffMode.Linear;
            emitter.minDistance=1.6f;
            emitter.maxDistance=13;
            nearby[i]=emitter;
        }
        impact=Tone("Heartbeat",76,.37f);
        var rig=player.transform;
        Shape(rig,"Satchel",new(0,1.16f,-.226f),new(.39f,.46f,.15f),boots);
        Shape(rig,"Pocket",new(0,1.08f,-.319f),new(.31f,.2f,.078f),trim);
        Shape(rig,"Reflector",new(0,1.30f,-.306f),new(.31f,.045f,.021f),amber);
        for(int i=0;i<2;i++)
        {
            Shape(player.limbs[i],"Shoe",new(0,-.755f,.05f),new(.215f,.16f,.34f),boots);
            Shape(player.limbs[i+2],"Glove",new(0,-.54f,0),new(.168f,.187f,.18f),boots);
        }
        // Thin boundary lines leave the village visible beyond the two entrances.
        GameObject Edge(Vector3 pos,Vector3 size)
        {
            var edge=Shape(root,"Ward",pos,size,amber);
            edge.gameObject.layer=3;
            var wall=edge.gameObject.AddComponent<BoxCollider>();
            wall.size=new(1,120,1);
            return edge.gameObject;
        }
        exits[0]=Edge(new(8.64f,.17f,-18.77f),new(.08f,.04f,1.54f));
        exits[1]=Edge(new(39.47f,.15f,-28.1f),new(2.35f,.04f,.09f));
        BuildMill(Paint("403C36"),Paint("D0B06C"),Paint("62FFE3",true),amber);
        Cordons(Paint("827D72"),Paint("333942"),Paint("FF6620",true),Paint("928465"),Paint("345566"));
        BuildChurch(Paint("342C29"),Paint("AD8550"),amber,Paint("74FFE4",true));
        BuildSites(Paint("6C4126"),Paint("203933"),Paint("A52F21"),Paint("EFD8A4",true),amber);
        BuildRewards(Paint("19242A"),Paint("CBFFE1",true),new[]{Paint("EF5621"),Paint("D19D41"),Paint("20806B")});
        blaster=new GameObject("Starter").transform;
        blaster.SetParent(player.view.transform,false);
        blaster.localScale=Vector3.one*.36f;
        DressStarter(blaster,source);
        slash=new GameObject("Melee").transform;
        slash.SetParent(player.view.transform,false);
        slash.gameObject.SetActive(false);
        var steel=Paint("B7C7CA");
        Shape(slash,"Sleeve",new(0,-.055f,-.062f),new(.067f,.082f,.19f),boots,PrimitiveType.Sphere);
        Shape(slash,"Glove",Vector3.zero,new(.069f,.079f,.081f),boots,PrimitiveType.Sphere);
        Shape(slash,"Trim",new(0,.039f,0),new(.016f,.008f,.061f),trim);
        Shape(slash,"Blade",new(0,.095f,.004f),new(.006f,.111f,.032f),steel);
        Shape(slash,"Tip",new(0,.151f,.011f),new(.006f,.052f,.018f),steel).localRotation=Quaternion.Euler(18,0,0);
        BuildGear(Paint("22242B"),Paint("855133"),Paint("CDA866"),new[]{amber,Paint("44D9FF",true),Paint("FF5620",true),Paint("FFE070",true),Paint("C181FF",true)});
        flash=Shape(blaster,"Spark",new(0,.026f,.24f),Vector3.one*.059f,amber,PrimitiveType.Sphere).gameObject;
        Hide();
    }

    // One decorative first-person mesh. The camera animation is shared across poses.
    static void DressStarter(Transform root,Material source)
    {
        var finish=WeatheredMesh.Finish(source,new[]{"34363B","25262A","101216","858384",
            "4F5053","28282B","15181D","695042","AD7658","925D45","BE8869","935E49",
            "724833","5E3C30","B69C7A","373430"},.35f,.29f);
        var m=new WeatheredMesh{roundness=.43f};
        void Form(int tile,Vector3 c,float x,float y,float z)
        {
            m.Loft(tile,c,16,new(-y,0,0,0),new(-y,x*.9f,z*.95f,0),new(-y*.8f,x,z,0),
                new(y*.7f,x,z,0),new(y*.95f,x*.94f,z*.98f,0),new(y,x*.77f,z*.95f,0),new(y,0,0,0));
        }
        m.rotation=Quaternion.Euler(90,0,0);
        Form(1,new(0,.044f,.017f),.034f,.156f,.026f);
        Form(0,new(0,.03f,-.025f),.035f,.184f,.036f);
        Form(4,new(0,-.153f,-.024f),.033f,.003f,.032f);
        Form(2,new(0,-.158f,-.022f),.016f,.002f,.029f);
        Form(1,new(0,-.169f,-.003f),.012f,.014f,.018f);
        for(int s=-1;s<=1;s+=2)
        {
            Form(1,new(s*.017f,-.119f,-.064f),.011f,.019f,.007f);
            Form(3,new(s*.033f,.031f,-.048f),.0014f,.164f,.0013f);
            for(int i=0;i<8;i++)
                Form(2,new(s*.035f,-.113f+i*.006f,-.021f),.001f,.0016f,.016f);
        }
        Form(1,new(0,.195f,-.064f),.004f,.012f,.007f);
        m.rotation=Quaternion.Euler(-14,0,0);
        Form(6,new(0,-.11f,-.086f),.033f,.085f,.052f);
        m.roundness=1;
        m.rotation=Quaternion.identity;
        m.Oval(2,new(0,.027f,-.162f),.006f,.006f,.003f);
        for(int s=-1;s<=1;s+=2)
        {
            m.pivot=s>0?new(.026f,-.108f,-.147f):new(-.049f,-.124f,-.093f);
            m.rotation=Quaternion.Euler(53,0,s>0?24:-37);
            m.Loft(s==1?8:9,Vector3.zero,20,new(-.39f,0,0,0),new(-.38f,.087f,.076f,0),
                new(-.22f,.073f,.067f,0),new(-.09f,.056f,.048f,0),new(-.04f,.052f,.047f,0),new(0,.05f,.046f,0),new(.035f,0,0,0));
            m.rotation=Quaternion.Euler(15,0,-s*12);
            m.Oval(s==1?8:9,new(-s*.012f,.016f,.018f),.056f,.074f,.064f,0,24);
            m.rotation=Quaternion.identity;
            if(s>0)
            {
                m.Oval(8,new(-.028f,.039f,-.007f),.048f,.041f,.058f,12,24);
                m.Oval(8,new(-.066f,.047f,.045f),.019f,.022f,.064f,0,16);
            }
            else m.Oval(9,new(-.01f,.051f,.029f),.018f,.024f,.068f,0,16);
            for(int i=0;i<4;i++)
                m.Oval(i%2==0?8:11,new(-s*.007f,.03f-.023f*i,.064f),.037f,.014f,.044f,0,12);
        }
        root.gameObject.AddComponent<MeshFilter>().sharedMesh=m.FinishMesh("Oploo starter");
        var renderer=root.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterials=new[]{finish,finish};
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    Hollow portrait;
    readonly NightWatch.Walker visitor=new(){slot=1};
    public void Title(Transform camera)
    {
        if(portrait==null)
        {
            portrait=new Hollow(actor.parent,wardrobe);
            var glow=new GameObject("Ember light").AddComponent<Light>();
            glow.transform.SetParent(portrait.body,false);
            glow.transform.localPosition=new(.43f,1.76f,.63f);
            glow.color=new Color(1,.51f,.28f);
            glow.range=1.6f;
            glow.intensity=.31f;
        }
        visitor.heading=(-camera.forward-camera.right*.43f);
        visitor.heading.y=0;
        visitor.age=1+Time.unscaledTime*.09f;
        visitor.position=camera.position+camera.forward*.89f+camera.right*.5f;
        visitor.position.y=.03f;
        portrait.Pose(visitor,1,5);
    }

    public void Hide()
    {
        if(portrait!=null) portrait.body.gameObject.SetActive(false);
        root.gameObject.SetActive(false);
        blaster.gameObject.SetActive(false);
        slash.gameObject.SetActive(false);
        shots=cleared=0;
        previousHurt=lastReload=voiceTimer=movement=phase=0;
        lastPosition=actor.position;
        foreach(var f in cast) f.body.gameObject.SetActive(false);
    }

    public void Draw(NightWatch state,float aim=0)
    {
        root.gameObject.SetActive(true);
        for(int i=0;i<signals.Count;i++)
        {
            var lamp=signals[i];
            lamp.enabled=(lamp.transform.position-actor.position).sqrMagnitude<225;
            if(lamp.enabled) lamp.intensity=Mathf.Sin(Time.time*5+i)>.54f?6:.35f;
        }
        DrawSites(state);
        DrawRewards(state);
        var door=new Vector3(9.16f,0,-19.51f);
        DoorVisitor=Vector3.zero;
        NightWatch.Walker closest=null;
        float closestSq=121;
        for(int i=0;i<state.Enemies.Count;i++)
        {
            if(cast.Count==i) cast.Add(new Hollow(root,wardrobe));
            var e=state.Enemies[i];
            float sq=(actor.position-e.position).sqrMagnitude;
            cast[i].Pose(e,state.Round,Mathf.Sqrt(sq));
            if(sq<closestSq && e.age>.65f){closestSq=sq;closest=e;}
            if(cast[i].Stepped && sq<100)
                PlayNearby(scuff,e.position,.23f,.84f+.055f*(e.slot%6));
            if((e.position-door).sqrMagnitude<8) DoorVisitor=e.position;
        }
        int used=state.Enemies.Count;
        for(int i=0;i<state.Fallen.Count;i++)
        {
            var fallen=state.Fallen[i];
            if(used==cast.Count) cast.Add(new Hollow(root,wardrobe));
            cast[used++].Pose(fallen,state.Round,Vector3.Distance(actor.position,fallen.position));
        }
        for(int i=used;i<cast.Count;i++) cast[i].body.gameObject.SetActive(false);
        blaster.gameObject.SetActive(true);
        if(state.Shots>shots)
        {
            sound.PlayOneShot(voices[gearIndex],.56f);
            if(state.Cleared>cleared) sound.PlayOneShot(finish,.52f);
            else if(state.Hit>0) sound.PlayOneShot(hit,.48f);
        }
        if(state.Reload>lastReload || (lastReload>.34f && state.Reload<=.34f))
            sound.PlayOneShot(click,.38f);
        lastReload=state.Reload;
        cleared=state.Cleared;
        voiceTimer-=Time.deltaTime;
        if(voiceTimer<=0 && closest!=null)
        {
            PlayNearby(groan,closest.position+Vector3.up*1.48f,.64f,.72f+.087f*(closest.slot%6));
            voiceTimer=1.65f+.22f*(closest.slot%5);
        }
        shots=state.Shots;
        float kick=Mathf.Clamp01(state.Cooldown/state.Current.Interval);
        float dip=Mathf.Sin(Mathf.PI*state.Reload/state.ReloadDuration);
        float distance=Vector3.Distance(lastPosition,actor.position);
        lastPosition=actor.position;
        phase+=distance*3.4f;
        movement=Mathf.MoveTowards(movement,distance>.001f?1:0,Time.deltaTime*8);
        float bob=movement*(1-aim);
        var sway=new Vector3(.012f*Mathf.Sin(phase),.009f*Mathf.Sin(2*phase),0)*bob;
        var resting=Vector3.Lerp(new(.177f,-.151f,.516f),new(0,-.081f,.568f),aim);
        slash.gameObject.SetActive(state.MeleeTime>0);
        if(state.MeleeTime>0)
        {
            float t=1-state.MeleeTime/.52f;
            float sweep=Mathf.SmoothStep(0,1,Mathf.Min(1,t*1.65f));
            float rise=Mathf.Sin(Mathf.PI*Mathf.Pow(t,.65f));
            slash.localPosition=new(.21f-.35f*sweep,-.32f+.224f*rise,.18f+.13f*rise);
            slash.localRotation=Quaternion.Euler(48,58,18+72*sweep);
            resting.y-=.53f*rise;
        }
        blaster.localPosition=(resting+sway+new Vector3(-.06f*dip,-.16f*dip,-.055f*kick*kick))*.36f;
        blaster.localRotation=Quaternion.Euler(-8*kick*kick+26*dip,-10*(1-aim),32*dip);
        flash.SetActive(kick>.7f);
        if(state.Hurt>previousHurt) sound.PlayOneShot(impact,.85f);
        previousHurt=state.Hurt;
    }
}
