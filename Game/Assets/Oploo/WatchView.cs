using UnityEngine;
using System.Collections.Generic;

// Shared materials and a reusable cast. No navigation or health rules here.
public sealed class WatchView
{
    readonly Transform root;
    readonly Material skin,cloth,boots,fire,trim;
    readonly List<Figure> cast=new();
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

    class Figure
    {
        public readonly Transform body,head;
        readonly Transform[] legs=new Transform[2],arms=new Transform[2];
        public Figure(WatchView view)
        {
            body=new GameObject("The Hollow").transform;
            body.SetParent(view.root,false);
            var torso=Shape(body,"Raincoat",new(0,1.1f,.04f),new(.52f,.68f,.36f),view.cloth);
            torso.localRotation=Quaternion.Euler(12,0,0);
            Shape(body,"Collar",new(0,1.41f,.09f),new(.46f,.13f,.39f),view.boots);
            Shape(body,"Torn hem",new(-.13f,.75f,-.04f),new(.26f,.18f,.31f),view.cloth);
            head=new GameObject("Head").transform;
            head.SetParent(body,false);
            head.localPosition=new(0,1.59f,.16f);
            Shape(head,"Skull",Vector3.zero,new(.34f,.38f,.34f),view.skin,PrimitiveType.Sphere);
            Shape(head,"Jaw",new(0,-.116f,.07f),new(.23f,.16f,.21f),view.skin);
            Shape(head,"Mouth",new(0,-.095f,.18f),new(.146f,.044f,.017f),view.boots);
            for(int i=0;i<2;i++)
            {
                float s=i==0?-1:1;
                Shape(head,"Socket",new(s*.068f,.013f,.154f),new(.118f,.082f,.039f),view.boots);
                Shape(head,"Ember",new(s*.068f,.013f,.178f),new(.067f,.037f,.022f),view.fire);
                var hip=legs[i]=new GameObject("Hip").transform;
                hip.SetParent(body,false);
                hip.localPosition=new(s*.125f,.87f,0);
                Shape(hip,"Trouser",new(0,-.39f,0),new(.19f,.75f,.21f),view.boots);
                Shape(hip,"Boot",new(0,-.78f,.05f),new(.21f,.16f,.34f),view.boots);
                var arm=arms[i]=new GameObject("Shoulder").transform;
                arm.SetParent(body,false);
                arm.localPosition=new(s*.304f,1.32f,.06f);
                Shape(arm,"Sleeve",new(0,-.22f,0),new(.18f,.45f,.22f),view.cloth);
                Shape(arm,"Wrist",new(0,-.55f,.045f),new(.128f,.27f,.14f),view.skin);
                Shape(arm,"Hand",new(0,-.715f,.067f),new(.14f,.15f,.168f),view.skin);
            }
        }

        public void Pose(NightWatch.Walker e,int round)
        {
            body.gameObject.SetActive(true);
            float cycle=e.age*(5.6f+round)+e.slot*2.7f;
            float bob=Mathf.Sin(cycle);
            float rise=1-Mathf.SmoothStep(0,1,e.age/.65f);
            body.position=e.position+Vector3.up*(.035f*Mathf.Abs(bob)-rise*1.65f);
            body.rotation=Quaternion.LookRotation(e.heading)*Quaternion.Euler(e.stagger>0?-23:0,0,4*bob);
            head.localRotation=Quaternion.Euler(6,5*bob,13+7*bob);
            for(int i=0;i<2;i++)
            {
                float s=i==0?-1:1;
                legs[i].localRotation=Quaternion.Euler(s*bob*28,0,0);
                arms[i].localRotation=Quaternion.Euler(-64+s*14+s*14*bob,0,5*s);
            }
        }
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
            if(lit){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",colour*2);}
            return m;
        }
        skin=Paint("83986E");
        boots=Paint("252633");
        cloth=Paint("833734");
        trim=Paint("E5A94A");
        fire=Paint("FF9031",true);
        var aqua=Paint("51F5D6",true);
        root=new GameObject("Night watch").transform;
        sound=root.gameObject.AddComponent<AudioSource>();
        sound.spatialBlend=0;
        zap=Tone("Arc",144,.14f);
        impact=Tone("Heartbeat",76,.37f);
        var rig=player.transform;
        Shape(rig,"Satchel",new(0,1.16f,-.226f),new(.39f,.46f,.15f),boots);
        Shape(rig,"Pocket",new(0,1.08f,-.319f),new(.31f,.2f,.078f),trim);
        Shape(rig,"Reflector",new(0,1.30f,-.306f),new(.31f,.045f,.021f),aqua);
        for(int i=0;i<2;i++)
        {
            Shape(player.limbs[i],"Shoe",new(0,-.755f,.05f),new(.215f,.16f,.34f),boots);
            Shape(player.limbs[i+2],"Glove",new(0,-.54f,0),new(.168f,.187f,.18f),boots);
        }
        // Thin boundary lines leave the village visible beyond the two entrances.
        void Edge(Vector3 pos,Vector3 size)
        {
            var edge=Shape(root,"Ward",pos,size,aqua);
            edge.gameObject.layer=3;
            var wall=edge.gameObject.AddComponent<BoxCollider>();
            wall.size=new(1,120,1);
        }
        Edge(new(8.64f,.17f,-18.77f),new(.08f,.04f,1.54f));
        Edge(new(39.47f,.15f,-28.1f),new(2.35f,.04f,.09f));
        blaster=new GameObject("Arc caster").transform;
        blaster.SetParent(player.view.transform,false);
        blaster.localScale=Vector3.one*.36f;
        Shape(blaster,"Casing",Vector3.zero,new(.135f,.14f,.39f),boots);
        Shape(blaster,"Heat shield",new(0,.034f,.12f),new(.153f,.092f,.16f),cloth);
        Shape(blaster,"Core",new(0,.076f,-.044f),new(.052f,.015f,.22f),aqua);
        for(int i=-1;i<=1;i+=2)
        {
            Shape(blaster,"Prong",new(i*.048f,.03f,.25f),new(.037f,.052f,.18f),boots);
            Shape(blaster,"Conduit",new(i*.048f,.059f,.25f),new(.02f,.009f,.16f),aqua);
            Shape(blaster,"Trim",new(i*.064f,.015f,-.09f),new(.018f,.086f,.15f),trim);
        }
        flash=Shape(blaster,"Spark",new(0,.05f,.35f),Vector3.one*.095f,aqua,PrimitiveType.Sphere).gameObject;
        Hide();
    }

    public void Hide()
    {
        root.gameObject.SetActive(false);
        blaster.gameObject.SetActive(false);
        shots=0;
        foreach(var f in cast) f.body.gameObject.SetActive(false);
        previousHurt=0;
    }

    public void Draw(NightWatch state)
    {
        root.gameObject.SetActive(true);
        var door=new Vector3(9.16f,0,-19.51f);
        DoorVisitor=Vector3.zero;
        for(int i=0;i<state.Enemies.Count;i++)
        {
            if(cast.Count==i) cast.Add(new Figure(this));
            var e=state.Enemies[i];
            cast[i].Pose(e,state.Round);
            if((e.position-door).sqrMagnitude<8) DoorVisitor=e.position;
        }
        for(int i=state.Enemies.Count;i<cast.Count;i++) cast[i].body.gameObject.SetActive(false);
        blaster.gameObject.SetActive(true);
        if(state.Shots!=shots) sound.PlayOneShot(zap,.66f);
        shots=state.Shots;
        float kick=state.Cooldown/NightWatch.Delay;
        float dip=Mathf.Sin(Mathf.PI*state.Reload/1.35f);
        blaster.localPosition=new Vector3(.21f,-.205f-.16f*dip,.47f-.04f*kick)*.36f;
        blaster.localRotation=Quaternion.Euler(-6*kick+26*dip,-10,32*dip);
        flash.SetActive(kick>.7f);
        if(state.Hurt>previousHurt) sound.PlayOneShot(impact,.85f);
        previousHurt=state.Hurt;
    }
}
