using UnityEngine;

// A hell hound built from primitives and posed from the simulation's Walker every
// frame: a lean, deep-chested body with a charcoal hackle ridge and glowing ember seams
// along the ribs, a long jawed muzzle with a lit maw, a bounding gallop, the springing
// lunge and a fallen hound rolling onto its side. Each hound carries a small ember point
// light (no shadows) under its chest; WatchView switches on only the nearest few.
internal sealed class Hound
{
    readonly Transform root,torso,head,jaw,tail;
    readonly Transform[] leg=new Transform[4],shin=new Transform[4];
    readonly Light glow;
    readonly float glowSeed;
    int slot=-1;

    public Hound(Transform parent,Material fur,Material dark,Material bone,Material eye,Material ember,int seed)
    {
        glowSeed=seed*.731f+1.37f;
        root=new GameObject("Hound").transform;
        root.SetParent(parent,false);
        torso=new GameObject("Torso").transform;
        torso.SetParent(root,false);
        torso.localPosition=new Vector3(0,.50f,0);
        // Lean barrel, deep chest, tucked waist.
        Part(torso,"Barrel",new Vector3(0,0,0),new Vector3(.26f,.27f,.62f),fur);
        Part(torso,"Chest",new Vector3(0,.03f,.24f),new Vector3(.33f,.35f,.34f),fur);
        Part(torso,"Keel",new Vector3(0,-.08f,.29f),new Vector3(.19f,.19f,.24f),fur);
        Part(torso,"Haunch",new Vector3(0,-.01f,-.29f),new Vector3(.27f,.30f,.34f),fur);
        Part(torso,"Neck",new Vector3(0,.14f,.44f),new Vector3(.20f,.24f,.24f),fur);
        Part(torso,"Ruff",new Vector3(0,.10f,.40f),new Vector3(.29f,.27f,.15f),dark);
        // Hackles: a charcoal ridge of raised fur along the spine.
        Part(torso,"Hackle0",new Vector3(0,.17f,.28f),new Vector3(.075f,.12f,.10f),dark,PrimitiveType.Capsule).localRotation=Quaternion.Euler(34,0,0);
        Part(torso,"Hackle1",new Vector3(0,.175f,.13f),new Vector3(.08f,.14f,.10f),dark,PrimitiveType.Capsule).localRotation=Quaternion.Euler(22,0,0);
        Part(torso,"Hackle2",new Vector3(0,.16f,-.03f),new Vector3(.085f,.15f,.10f),dark,PrimitiveType.Capsule).localRotation=Quaternion.Euler(8,0,0);
        Part(torso,"Hackle3",new Vector3(0,.145f,-.19f),new Vector3(.08f,.13f,.10f),dark,PrimitiveType.Capsule).localRotation=Quaternion.Euler(-8,0,0);
        // Ember seams along the ribs, either side of the barrel.
        for(int s=-1;s<=1;s+=2)
            for(int i=0;i<3;i++)
                Part(torso,"Rib"+i+(s<0?"L":"R"),new Vector3(s*(.134f-.005f*i),-.01f,.14f-i*.13f),
                    new Vector3(.028f,.17f-.012f*i,.038f),ember).localRotation=Quaternion.Euler(-9-i*3,0,s*4);
        Part(torso,"ShoulderL",new Vector3(-.135f,-.02f,.28f),new Vector3(.145f,.20f,.19f),fur);
        Part(torso,"ShoulderR",new Vector3(.135f,-.02f,.28f),new Vector3(.145f,.20f,.19f),fur);
        Part(torso,"HipL",new Vector3(-.10f,.02f,-.29f),new Vector3(.12f,.18f,.18f),fur);
        Part(torso,"HipR",new Vector3(.10f,.02f,-.29f),new Vector3(.12f,.18f,.18f),fur);
        // Head carried low and forward, long muzzle, upright ears, fangs above and below.
        head=new GameObject("Head").transform;
        head.SetParent(torso,false);
        head.localPosition=new Vector3(0,.20f,.58f);
        Part(head,"Skull",new Vector3(0,.02f,.04f),new Vector3(.195f,.175f,.23f),fur);
        Part(head,"Brow",new Vector3(0,.078f,.115f),new Vector3(.205f,.065f,.135f),dark);
        Part(head,"Muzzle",new Vector3(0,-.025f,.195f),new Vector3(.115f,.10f,.25f),fur);
        Part(head,"Nose",new Vector3(0,-.02f,.325f),new Vector3(.062f,.055f,.055f),dark);
        Part(head,"EarL",new Vector3(-.088f,.105f,-.005f),new Vector3(.06f,.17f,.05f),fur,PrimitiveType.Capsule).localRotation=Quaternion.Euler(-10,0,20);
        Part(head,"EarR",new Vector3(.088f,.105f,-.005f),new Vector3(.06f,.17f,.05f),fur,PrimitiveType.Capsule).localRotation=Quaternion.Euler(-10,0,-20);
        Part(head,"EarTipL",new Vector3(-.108f,.172f,-.014f),new Vector3(.03f,.055f,.03f),dark,PrimitiveType.Capsule).localRotation=Quaternion.Euler(-10,0,20);
        Part(head,"EarTipR",new Vector3(.108f,.172f,-.014f),new Vector3(.03f,.055f,.03f),dark,PrimitiveType.Capsule).localRotation=Quaternion.Euler(-10,0,-20);
        Part(head,"EyeL",new Vector3(-.060f,.038f,.148f),new Vector3(.042f,.028f,.022f),eye).localRotation=Quaternion.Euler(0,14,0);
        Part(head,"EyeR",new Vector3(.060f,.038f,.148f),new Vector3(.042f,.028f,.022f),eye).localRotation=Quaternion.Euler(0,-14,0);
        Part(head,"FangL",new Vector3(-.040f,-.070f,.245f),new Vector3(.017f,.055f,.02f),bone,PrimitiveType.Capsule);
        Part(head,"FangR",new Vector3(.040f,-.070f,.245f),new Vector3(.017f,.055f,.02f),bone,PrimitiveType.Capsule);
        jaw=new GameObject("Jaw").transform;
        jaw.SetParent(head,false);
        jaw.localPosition=new Vector3(0,-.075f,.07f);
        Part(jaw,"Chin",new Vector3(0,-.018f,.105f),new Vector3(.105f,.05f,.21f),fur);
        Part(jaw,"Maw",new Vector3(0,.012f,.085f),new Vector3(.08f,.035f,.13f),ember);
        Part(jaw,"FangL",new Vector3(-.040f,.014f,.165f),new Vector3(.016f,.045f,.018f),bone,PrimitiveType.Capsule);
        Part(jaw,"FangR",new Vector3(.040f,.014f,.165f),new Vector3(.016f,.045f,.018f),bone,PrimitiveType.Capsule);
        // Tail with a smouldering tip.
        tail=new GameObject("Tail").transform;
        tail.SetParent(torso,false);
        tail.localPosition=new Vector3(0,.055f,-.44f);
        Part(tail,"Brush",new Vector3(0,.085f,-.10f),new Vector3(.075f,.19f,.075f),fur,PrimitiveType.Capsule).localRotation=Quaternion.Euler(-52,0,0);
        Part(tail,"Ember",new Vector3(0,.155f,-.175f),new Vector3(.055f,.065f,.055f),ember);
        // Front pair 0/1, rear pair 2/3: a bounding gallop, the front pair leading and
        // the rear pair driving.
        float[] x={-.135f,.135f,-.15f,.15f},z={.29f,.29f,-.29f,-.29f};
        for(int i=0;i<4;i++)
        {
            leg[i]=new GameObject("Leg"+i).transform;
            leg[i].SetParent(torso,false);
            leg[i].localPosition=new Vector3(x[i],-.045f,z[i]);
            Part(leg[i],"Thigh",new Vector3(0,-.125f,0),new Vector3(i<2?.098f:.108f,.27f,.14f),fur,PrimitiveType.Capsule);
            shin[i]=new GameObject("Shin"+i).transform;
            shin[i].SetParent(leg[i],false);
            shin[i].localPosition=new Vector3(0,-.24f,0);
            Part(shin[i],"Shank",new Vector3(0,-.095f,0),new Vector3(.07f,.15f,.085f),dark,PrimitiveType.Capsule);
            Part(shin[i],"Paw",new Vector3(0,-.18f,.025f),new Vector3(.11f,.07f,.18f),dark);
            Part(shin[i],"Claw",new Vector3(0,-.188f,.088f),new Vector3(.092f,.044f,.075f),bone);
        }
        var lampl=new GameObject("Hound light");
        lampl.transform.SetParent(root,false);
        lampl.transform.localPosition=new Vector3(0,.40f,.34f);
        glow=lampl.AddComponent<Light>();
        glow.type=LightType.Point;
        glow.range=4.4f;
        glow.shadows=LightShadows.None;
        glow.color=new Color(1f,.42f,.16f);
        glow.intensity=0f;
        glow.enabled=false;
    }

    static Transform Part(Transform parent,string name,Vector3 position,Vector3 size,Material mat,PrimitiveType type=PrimitiveType.Sphere)
    {
        var item=GameObject.CreatePrimitive(type);
        item.name=name;
        var collider=item.GetComponent<Collider>();
        if(collider!=null) Object.Destroy(collider);
        item.transform.SetParent(parent,false);
        item.transform.localPosition=position;
        item.transform.localScale=size;
        item.GetComponent<Renderer>().sharedMaterial=mat;
        return item.transform;
    }

    public void Deactivate()
    {
        if(glow.enabled) glow.enabled=false;
        root.gameObject.SetActive(false);
    }

    public void Pose(NightWatch.Walker e,float distance,bool lit)
    {
        if(!root.gameObject.activeSelf) root.gameObject.SetActive(true);
        if(slot!=e.slot)
        {
            slot=e.slot;
            float width=.94f+.06f*(slot%4);
            root.localScale=new Vector3(width,.97f+.03f*(slot%3),width);
        }
        var flat=e.Flat;
        float phase=e.travel*3.1f+slot*1.7f;
        bool dead=e.hp<=0;
        float gait=dead?0:Mathf.Clamp01(e.gait);
        float bob=Mathf.Sin(phase*2+.6f)*.028f*gait;
        // The lunge: 0 as the swing starts, 1 at the bite. The body springs and the front
        // legs reach out; a stagger rocks the frame sideways.
        float reach=!dead && e.swing>0?Mathf.Clamp01((.84f-e.swing)/.39f):0;
        float spring=Mathf.Sin(Mathf.Clamp01(reach*1.25f)*Mathf.PI);
        float pitch=14f*spring+gait*3f*Mathf.Sin(phase*2+1f);
        float roll=dead?0:Mathf.Clamp01(e.stagger/.19f)*Mathf.Sin(e.stagger*70f)*9f;
        float lift=.065f*spring;
        float drop=0,sink=0;
        if(dead)
        {
            float f=Mathf.Clamp01(e.fall/.32f);
            drop=.26f*f;
            sink=Mathf.Max(0,e.fall-1.2f)*.28f;
            roll=78f*f;
        }
        var look=Quaternion.LookRotation(flat,Vector3.up);
        root.localPosition=e.PoseOrigin+Vector3.up*(lift-drop-sink);
        root.localRotation=look*Quaternion.Euler(0,0,roll);
        torso.localPosition=new Vector3(0,.50f+bob,0);
        torso.localRotation=Quaternion.Euler(pitch+(dead?6f:0),0,0);
        for(int i=0;i<4;i++)
        {
            if(dead)
            {
                leg[i].localRotation=Quaternion.Euler(i<2?-24f:20f,0,0);
                shin[i].localRotation=Quaternion.Euler(i<2?46f:-30f,0,0);
                continue;
            }
            float a=(i<2?Mathf.Sin(phase+(i==0?.16f:0f)):Mathf.Sin(phase+2.35f+(i==2?.2f:0f)))*gait;
            float air=spring*(i<2?-70f:46f);
            leg[i].localRotation=Quaternion.Euler(a*42f+air+(i<2?0f:4f),0,0);
            shin[i].localRotation=Quaternion.Euler(Mathf.Max(0,-a)*38f*gait-(i<2?spring*30f:spring*18f),0,0);
        }
        float bite=!dead && e.swing>0?Mathf.Clamp01((.84f-e.swing)/.22f):0;
        float pant=dead?0:.06f+.055f*Mathf.Sin(phase*2+1)*gait;
        jaw.localRotation=Quaternion.Euler(Mathf.Max(bite,pant)*32f,0,0);
        head.localRotation=Quaternion.Euler(-5f*gait*Mathf.Sin(phase*2+1)-10f*bite+8f*spring,0,0);
        tail.localRotation=Quaternion.Euler(-6f+11f*Mathf.Sin(phase*2.2f)*gait+spring*14f,0,0);
        // Ember glow under the chest: on only when WatchView marks this hound as one of
        // the nearest few, flickering like a coal, fading out as the body falls.
        bool on=lit && !dead && distance<34f;
        if(glow.enabled!=on) glow.enabled=on;
        if(on)
            glow.intensity=(1.5f+.5f*Mathf.PerlinNoise(glowSeed,Time.time*5.5f))*(1f-.35f*Mathf.Clamp01(distance/34f));
    }
}
