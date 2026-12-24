using UnityEngine;

public sealed partial class WatchView
{
    GameObject weir;
    Light[] meadowLamps;
    Material meadowGlow;

    // The gate behind the windmill, and the lamps along the way to the Watermolen.
    void BuildMeadow(Material iron,Material amber,Material warning)
    {
        const float z=VillageBoundary.Weir,x=VillageBoundary.WeirX;
        weir=new GameObject("Watermolen • gate"){layer=3};
        weir.transform.SetParent(root,false);
        var barrier=weir.AddComponent<BoxCollider>();
        barrier.center=new Vector3(x,1.4f,z);
        barrier.size=new Vector3(4,2.8f,.3f);
        void Part(Transform parent,Vector3 centre,Vector3 size,Material paint,float roll=0)
            =>Shape(parent,"Hardware",centre,size,paint).localRotation=Quaternion.Euler(0,0,roll);
        foreach(float side in new[]{-1f,1f})
        {
            var post=new Vector3(x+side*2.02f,1.05f,z);
            Part(root,post,new(.26f,2.1f,.3f),iron);
            Part(root,post+Vector3.up*1.08f,new(.3f,.12f,.34f),amber);
            // Two leaves of a field gate, with a bar across each.
            for(int i=0;i<5;i++) Part(weir.transform,new(x+side*.97f,.28f+i*.27f,z),new(1.8f,.075f,.07f),iron);
            Part(weir.transform,new(x+side*.97f,.82f,z+.05f),new(2.06f,.07f,.05f),iron,side*31);
            Part(weir.transform,new(x+side*.09f,.8f,z),new(.09f,1.35f,.09f),iron);
            for(int i=0;i<4;i++) Part(weir.transform,new(x+side*(.35f+i*.42f),1.36f,z+.045f),new(.15f,.2f,.02f),warning,-32);
        }
        var sign=Sign(root,new(x+3.5f,1.72f,z+.42f),"WATERMOLEN   >",.031f,new Color(1,.81f,.46f));
        sign.transform.localRotation=Quaternion.Euler(0,180,0);
        Part(root,new(x+3.5f,1.72f,z+.36f),new(2.3f,.52f,.09f),iron);
        foreach(float side in new[]{-1f,1f}) Part(root,new(x+3.5f+side*.9f,.86f,z+.36f),new(.08f,1.72f,.08f),iron);

        // Work lamps on tripods. They burn once the windmill makes power.
        var places=new[]{new Vector3(-11.5f,0,-81),new Vector3(-3.6f,0,-95),new Vector3(-14,0,-116),new Vector3(-13.5f,0,-137),
            new Vector3(2,0,-147.5f),new Vector3(16.2f,0,-114.5f),new Vector3(27,0,-125.5f),new Vector3(21,0,-139.4f)};
        var middle=new Vector3(3,0,-126);
        meadowLamps=new Light[places.Length];
        meadowGlow=new Material(amber);
        for(int i=0;i<places.Length;i++)
        {
            var mast=Group(root,"Work lamp",places[i]);
            var to=i<2?new Vector3(0,0,-1):(middle-places[i]).normalized;
            mast.rotation=Quaternion.LookRotation(to);
            Part(mast,new(0,1.75f,0),new(.07f,3.5f,.07f),iron);
            foreach(float s in new[]{-1f,1f})
            {
                Part(mast,new(s*.3f,.45f,0),new(.05f,1.08f,.05f),iron,s*34);
                Part(mast,new(s*.3f,3.5f,.05f),new(.5f,.34f,.12f),iron);
                Part(mast,new(s*.3f,3.5f,.115f),new(.42f,.26f,.02f),meadowGlow);
            }
            Part(mast,new(0,3.38f,0),new(.9f,.05f,.05f),iron);
            var lamp=Group(mast,"Glow",new(0,3.5f,.5f)).gameObject.AddComponent<Light>();
            lamp.type=LightType.Spot;
            lamp.spotAngle=128;lamp.innerSpotAngle=70;
            lamp.transform.localRotation=Quaternion.Euler(24,0,0);
            lamp.range=i<2?17:27;
            lamp.color=new Color(1,.83f,.62f);
            lamp.shadows=LightShadows.None;
            lamp.intensity=0;
            meadowLamps[i]=lamp;
        }
    }

    // Wrapped silage bales, two high: cover against stones, and a wall that a charge breaks on.
    internal static readonly Vector3[] Bales={new(-7.5f,0,-112.5f),new(11.5f,0,-115),new(-9.5f,0,-130),new(1.5f,0,-139),new(-1,0,-122)};
    void BuildBales()
    {
        var wrap=new HouseMesh();
        for(int i=0;i<Bales.Length;i++)
        {
            var turn=Quaternion.Euler(0,i*67+20,0);
            void Bale(float side,float height)
            {
                const float radius=.64f,half=.62f;
                var at=Bales[i]+turn*new Vector3(side,height,0);
                var axis=turn*Vector3.forward;
                wrap.Tube(at-axis*(half-.07f),at+axis*(half-.07f),radius,radius,18);
                foreach(float s in new[]{-1f,1f}) wrap.Tube(at+axis*(s*(half-.07f)),at+axis*(s*half),radius,radius-.09f,18);
            }
            Bale(-.65f,.63f);Bale(.65f,.63f);Bale(0,1.73f);
            var solid=Group(district,"Silage bales",Bales[i]);
            solid.localRotation=turn;
            var box=solid.gameObject.AddComponent<BoxCollider>();
            box.center=new(0,.62f,0);box.size=new(2.56f,1.24f,1.22f);
            box=solid.gameObject.AddComponent<BoxCollider>();
            box.center=new(0,1.75f,0);box.size=new(1.24f,1.2f,1.22f);
            // Nobody climbs on top.
            PlayerBlock(solid,new(0,3.2f,0),new(2.56f,3.9f,1.22f));
        }
        wrap.Attach(district,"Silage bales",Finish(new Color(.50f,.58f,.47f),"Graphite"));
    }

    void DrawMeadow(NightWatch state)
    {
        weir.SetActive(!state.giant.Open);
        bool near=actor.position.z< -45;
        float level=near && state.Powered?powerLevel:0;
        for(int i=0;i<meadowLamps.Length;i++)
        {
            var lamp=meadowLamps[i];
            lamp.enabled=level>.01f;
            if(lamp.enabled) lamp.intensity=(i<2?28:80)*level*(.97f+.03f*Mathf.Sin(Time.time*17+i*2));
        }
        float glow=.12f+1.9f*(state.Powered?powerLevel:0);
        meadowGlow.SetColor("_EmissionColor",new Color(1,.83f,.62f)*glow);
    }
}
