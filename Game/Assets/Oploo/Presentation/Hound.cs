using UnityEngine;

// A village hound built from primitives and posed from the simulation's Walker every
// frame: four legs swing from the distance travelled, the body springs into the lunge,
// the jaw opens on a bite, and a fallen hound rolls onto its side.
internal sealed class Hound
{
    readonly Transform root,torso,head,jaw,tail;
    readonly Transform[] leg=new Transform[4],shin=new Transform[4];
    int slot=-1;

    public Hound(Transform parent,Material fur,Material dark,Material bone,Material eye)
    {
        root=new GameObject("Hound").transform;
        root.SetParent(parent,false);
        torso=new GameObject("Torso").transform;
        torso.SetParent(root,false);
        torso.localPosition=new Vector3(0,.54f,0);
        Part(torso,"Barrel",new Vector3(0,0,0),new Vector3(.30f,.30f,.74f),fur);
        Part(torso,"Chest",new Vector3(0,.02f,.28f),new Vector3(.34f,.35f,.36f),fur);
        Part(torso,"Haunch",new Vector3(0,-.01f,-.28f),new Vector3(.32f,.32f,.36f),fur);
        Part(torso,"Neck",new Vector3(0,.13f,.45f),new Vector3(.22f,.25f,.26f),fur);
        head=new GameObject("Head").transform;
        head.SetParent(torso,false);
        head.localPosition=new Vector3(0,.19f,.55f);
        Part(head,"Skull",new Vector3(0,.02f,.05f),new Vector3(.21f,.19f,.24f),fur);
        Part(head,"Brow",new Vector3(0,.075f,.115f),new Vector3(.22f,.07f,.14f),dark);
        Part(head,"Snout",new Vector3(0,-.03f,.19f),new Vector3(.13f,.11f,.24f),fur);
        Part(head,"Nose",new Vector3(0,-.02f,.305f),new Vector3(.07f,.06f,.06f),dark);
        Part(head,"EarL",new Vector3(-.085f,.10f,0),new Vector3(.07f,.13f,.06f),fur).localRotation=Quaternion.Euler(-12,0,14);
        Part(head,"EarR",new Vector3(.085f,.10f,0),new Vector3(.07f,.13f,.06f),fur).localRotation=Quaternion.Euler(-12,0,-14);
        Part(head,"EyeL",new Vector3(-.062f,.03f,.148f),new Vector3(.036f,.028f,.02f),eye);
        Part(head,"EyeR",new Vector3(.062f,.03f,.148f),new Vector3(.036f,.028f,.02f),eye);
        jaw=new GameObject("Jaw").transform;
        jaw.SetParent(head,false);
        jaw.localPosition=new Vector3(0,-.075f,.07f);
        Part(jaw,"Chin",new Vector3(0,-.015f,.09f),new Vector3(.115f,.055f,.21f),fur);
        Part(jaw,"FangL",new Vector3(-.045f,.015f,.16f),new Vector3(.018f,.04f,.02f),bone);
        Part(jaw,"FangR",new Vector3(.045f,.015f,.16f),new Vector3(.018f,.04f,.02f),bone);
        tail=new GameObject("Tail").transform;
        tail.SetParent(torso,false);
        tail.localPosition=new Vector3(0,.06f,-.45f);
        Part(tail,"Brush",new Vector3(0,.08f,-.10f),new Vector3(.085f,.15f,.10f),fur,PrimitiveType.Capsule).localRotation=Quaternion.Euler(-38,0,0);
        // Front pair 0/1, rear pair 2/3. Diagonal pairs swing together.
        float[] x={-.15f,.15f,-.16f,.16f},z={.30f,.30f,-.28f,-.28f};
        for(int i=0;i<4;i++)
        {
            leg[i]=new GameObject("Leg"+i).transform;
            leg[i].SetParent(torso,false);
            leg[i].localPosition=new Vector3(x[i],-.07f,z[i]);
            Part(leg[i],"Thigh",new Vector3(0,-.11f,0),new Vector3(.10f,.26f,.13f),fur);
            shin[i]=new GameObject("Shin"+i).transform;
            shin[i].SetParent(leg[i],false);
            shin[i].localPosition=new Vector3(0,-.22f,0);
            Part(shin[i],"Shank",new Vector3(0,-.09f,0),new Vector3(.075f,.125f,.085f),dark,PrimitiveType.Capsule);
            Part(shin[i],"Paw",new Vector3(0,-.205f,.025f),new Vector3(.10f,.07f,.15f),dark);
        }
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

    public void Deactivate()=>root.gameObject.SetActive(false);

    public void Pose(NightWatch.Walker e,float distance)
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
        float bob=Mathf.Sin(phase*2)*.022f*gait;
        // The lunge: 0 as the swing starts, 1 at the bite. The body springs and the front
        // legs reach out; a stagger rocks the frame sideways.
        float reach=!dead && e.swing>0?Mathf.Clamp01((.84f-e.swing)/.39f):0;
        float spring=Mathf.Sin(Mathf.Clamp01(reach*1.25f)*Mathf.PI);
        float pitch=14f*spring;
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
        torso.localPosition=new Vector3(0,.54f+bob,0);
        torso.localRotation=Quaternion.Euler(pitch+(dead?6f:0),0,0);
        for(int i=0;i<4;i++)
        {
            if(dead)
            {
                leg[i].localRotation=Quaternion.Euler(i<2?-24f:20f,0,0);
                shin[i].localRotation=Quaternion.Euler(i<2?46f:-30f,0,0);
                continue;
            }
            float a=((i==0||i==3)?1f:-1f)*Mathf.Sin(phase)*gait;
            float air=spring*(i<2?-70f:46f);
            leg[i].localRotation=Quaternion.Euler(a*38f+air,0,0);
            shin[i].localRotation=Quaternion.Euler(Mathf.Max(0,-a)*34f*gait-(i<2?spring*30f:spring*18f),0,0);
        }
        float bite=!dead && e.swing>0?Mathf.Clamp01((.84f-e.swing)/.22f):0;
        float pant=dead?0:.06f+.055f*Mathf.Sin(phase*2+1)*gait;
        jaw.localRotation=Quaternion.Euler(Mathf.Max(bite,pant)*30f,0,0);
        head.localRotation=Quaternion.Euler(-5f*gait*Mathf.Sin(phase*2+1)-10f*bite+8f*spring,0,0);
        tail.localRotation=Quaternion.Euler(-6f+11f*Mathf.Sin(phase*2.2f)*gait+spring*14f,0,0);
    }
}
