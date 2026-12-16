using UnityEngine;
using System.Collections.Generic;

// Shared materials and a reusable cast. No navigation or health rules here.
public sealed class WatchView
{
    readonly Transform root;
    readonly Material boots,trim;
    readonly Hollow.Wardrobe wardrobe;
    readonly Transform actor;
    readonly List<Hollow> cast=new();
    readonly Transform blaster;
    readonly GameObject flash;
    int shots;
    readonly AudioSource sound;
    readonly AudioClip zap,impact;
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

    static AudioClip Tone(string name,float frequency,float length)
    {
        int n=(int)(44100*length);
        var data=new float[n];
        for(int i=0;i<n;i++)
        {
            float t=i/44100f, phase=t*frequency*2*Mathf.PI;
            data[i]=Mathf.Min(1,t*120)*Mathf.Exp(-6*t/length)*(.42f*Mathf.Sin(phase)+.22f*Mathf.Sin(phase*2.02f)+.12f*Mathf.Sin(phase*2.73f));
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
        zap=Tone("Arc",144,.14f);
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
        void Edge(Vector3 pos,Vector3 size)
        {
            var edge=Shape(root,"Ward",pos,size,amber);
            edge.gameObject.layer=3;
            var wall=edge.gameObject.AddComponent<BoxCollider>();
            wall.size=new(1,120,1);
        }
        Edge(new(8.64f,.17f,-18.77f),new(.08f,.04f,1.54f));
        Edge(new(39.47f,.15f,-28.1f),new(2.35f,.04f,.09f));
        blaster=new GameObject("Arc caster").transform;
        blaster.SetParent(player.view.transform,false);
        blaster.localScale=Vector3.one*.36f;
        DressArc(blaster,source,amber);
        flash=Shape(blaster,"Spark",new(0,.05f,.35f),Vector3.one*.095f,amber,PrimitiveType.Sphere).gameObject;
        Hide();
    }

    // The handheld prop uses the same patina atlas technique as the walkers.
    static void DressArc(Transform root,Material source,Material glow)
    {
        var finish=WeatheredMesh.Finish(source,new[]{"343A40","A35938","23232B","936A45",
            "526362","A68D64","16191D","77402A","486361","7C7A68","3F2524","5E4337",
            "736553","373232","968867","515052"},.44f);
        var m=new WeatheredMesh();
        m.rotation=Quaternion.Euler(90,0,0);
        m.Loft(0,Vector3.zero,16,new(-.196f,0,0,0),new(-.19f,.062f,.061f,0),
            new(-.155f,.078f,.074f,0),new(-.092f,.077f,.073f,0),new(-.067f,.064f,.061f,0),
            new(.121f,.066f,.065f,0),new(.18f,.048f,.047f,0),new(.185f,0,0,0));
        void Band(float z,float r,float w,int tile)
        {
            m.Loft(tile,Vector3.zero,20,new(z-w,.82f*r,.82f*r,0),new(z-w*.7f,r,r,0),
                new(z+w*.7f,r,r,0),new(z+w,.82f*r,.82f*r,0));
        }
        Band(-.155f,.079f,.008f,3);
        Band(-.087f,.077f,.005f,2);
        Band(.074f,.075f,.018f,4);
        Band(.131f,.071f,.007f,5);
        for(int i=0;i<8;i++) Band(.162f+i*.014f,.059f-i*.002f,.004f,1);
        m.Loft(-1,Vector3.zero,16,new(.13f,.043f,.043f,0),new(.278f,.035f,.035f,0),new(.294f,0,0,0));
        Band(.271f,.048f,.012f,2);
        m.rotation=Quaternion.identity;
        for(int i=-1;i<=1;i+=2)
        {
            m.Oval(4,new(i*.05f,.015f,-.016f),.032f,.053f,.136f);
            m.Oval(2,new(i*.071f,.035f,-.02f),.012f,.026f,.087f);
            for(int j=0;j<6;j++)
                m.Oval(3,new(i*.081f,.036f,-.076f+j*.022f),.006f,.02f,.005f,12*i);
            m.Oval(2,new(i*.05f,.02f,.211f),.019f,.027f,.128f);
            m.Oval(3,new(i*.05f,.036f,.203f),.013f,.014f,.098f);
            m.Oval(5,new(i*.046f,.059f,-.123f),.008f,.007f,.008f);
        }
        m.Oval(2,new(0,.067f,-.021f),.034f,.019f,.125f);
        for(int i=0;i<6;i++) m.Oval(-1,new(0,.085f,-.101f+.028f*i),.015f,.003f,.006f);
        // A patched canvas sleeve and fingerless glove under the copper shell.
        m.rotation=Quaternion.Euler(39,0,-36);
        m.pivot=new(-.082f,-.076f,.097f);
        m.Loft(4,Vector3.zero,14,new(-.36f,.071f,.077f,0),new(-.21f,.068f,.063f,0),
            new(-.124f,.05f,.046f,0),new(-.094f,.055f,.054f,0),new(-.086f,0,0,0));
        m.Oval(2,new(0,-.045f,0),.052f,.097f,.047f);
        m.rotation=Quaternion.identity;
        m.Oval(6,new(.014f,.004f,0),.05f,.049f,.073f);
        for(int i=0;i<4;i++)
        {
            m.Oval(2,new(.017f,.018f,.053f-i*.026f),.021f,.037f,.014f,-14);
            m.Oval(3,new(.021f,.047f,.053f-i*.026f),.017f,.024f,.012f,-12);
        }
        m.Oval(2,new(.01f,.018f,-.064f),.021f,.05f,.023f,23);
        root.gameObject.AddComponent<MeshFilter>().sharedMesh=m.FinishMesh("Arc • enamel and copper");
        var renderer=root.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterials=new[]{finish,glow};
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
        shots=0;
        foreach(var f in cast) f.body.gameObject.SetActive(false);
        previousHurt=0;
    }

    public void Draw(NightWatch state,float aim=0)
    {
        root.gameObject.SetActive(true);
        var door=new Vector3(9.16f,0,-19.51f);
        DoorVisitor=Vector3.zero;
        for(int i=0;i<state.Enemies.Count;i++)
        {
            if(cast.Count==i) cast.Add(new Hollow(root,wardrobe));
            var e=state.Enemies[i];
            cast[i].Pose(e,state.Round,Vector3.Distance(actor.position,e.position));
            if((e.position-door).sqrMagnitude<8) DoorVisitor=e.position;
        }
        for(int i=state.Enemies.Count;i<cast.Count;i++) cast[i].body.gameObject.SetActive(false);
        blaster.gameObject.SetActive(true);
        if(state.Shots!=shots) sound.PlayOneShot(zap,.66f);
        shots=state.Shots;
        float kick=state.Cooldown/NightWatch.Delay;
        float dip=Mathf.Sin(Mathf.PI*state.Reload/1.35f);
        var resting=Vector3.Lerp(new(.21f,-.205f,.47f),new(0,-.116f,.525f),aim);
        blaster.localPosition=(resting+new Vector3(0,-.16f*dip,-.04f*kick))*.36f;
        blaster.localRotation=Quaternion.Euler(-6*kick+26*dip,-10*(1-aim),32*dip);
        flash.SetActive(kick>.7f);
        if(state.Hurt>previousHurt) sound.PlayOneShot(impact,.85f);
        previousHurt=state.Hurt;
    }
}
