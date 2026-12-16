using UnityEngine;

public sealed partial class WatchView
{
    readonly Transform[] tokens=new Transform[5];
    readonly TextMesh[] captions=new TextMesh[5];
    readonly GameObject[] sold=new GameObject[3];
    Transform pillar;
    static TextMesh Sign(Transform parent,Vector3 position,string text,float size,Color color)
    {
        var label=Group(parent,"Decal",position).gameObject.AddComponent<TextMesh>();
        label.anchor=TextAnchor.MiddleCenter;
        label.alignment=TextAlignment.Center;
        label.fontSize=64;
        label.characterSize=size;
        label.color=color;
        label.text=text;
        return label;
    }
    void BuildRewards(Material iron,Material white,Material[] tints)
    {
        for(int i=0;i<3;i++)
        {
            var p=NightWatch.Sites[(int)NightWatch.Site.Oranje+i];
            var machine=Group(root,NightWatch.Brands[i],p);
            var col=machine.gameObject.AddComponent<BoxCollider>();
            col.center=new(0,-.17f,.39f);
            col.size=new(1.09f,2.1f,.68f);
            Shape(machine,"Enamel",col.center,col.size,tints[i]);
            Shape(machine,"Plinth",new(0,-1.13f,.39f),new(1.16f,.19f,.8f),iron);
            Shape(machine,"Marquee",new(0,.57f,0),new(1.16f,.44f,.13f),white);
            Shape(machine,"Stripe",new(0,.25f,.022f),new(1.1f,.046f,.075f),white);
            Sign(machine,new(0,.58f,-.074f),NightWatch.Brands[i],.016f,Color.black);
            Shape(machine,"Dispense",new(0,-.8f,0),new(.74f,.25f,.12f),iron);
            for(int j=0;j<4;j++)
                Shape(machine,"Bottle",new(-.32f+j*.14f,-.21f,-.025f),new(.068f,.32f,.068f),white,PrimitiveType.Cylinder);
            Shape(machine,"Panel",new(.32f,-.18f,-.021f),new(.29f,.72f,.13f),iron);
            sold[i]=Shape(machine,"Ready",new(.32f,-.25f,-.102f),new(.14f,.11f,.04f),white).gameObject;
            Sign(machine,new(.32f,.02f,-.1f),new[]{"500","750","1100"}[i],.012f,Color.white);
        }
        pillar=Shape(root,"Weapon box • sky beam",Vector3.zero,Vector3.one,
            new Material(Resources.Load<Shader>("OplooBeacon")),PrimitiveType.Quad);
        var filter=pillar.GetComponent<MeshFilter>();
        filter.mesh.bounds=new Bounds(new(0,52,0),new(12,110,12));
        pillar.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        for(int i=0;i<tokens.Length;i++)
        {
            var token=tokens[i]=Group(root,"Round drop",Vector3.zero);
            Shape(token,"Crystal",Vector3.zero,Vector3.one*.32f,white).localRotation=Quaternion.Euler(38,45,20);
            captions[i]=Sign(token,new(0,.43f,0),"",.021f,new Color(.53f,1,.65f));
        }
    }

    void DrawRewards(NightWatch state)
    {
        for(int i=0;i<3;i++) sold[i].SetActive(!state.Has(i));
        pillar.position=NightWatch.Sites[(int)state.ActiveBox]+Vector3.up*.92f;
        for(int i=0;i<tokens.Length;i++)
        {
            var token=tokens[i];
            token.gameObject.SetActive(i<state.Pickups.Count);
            if(i>=state.Pickups.Count) continue;
            var pickup=state.Pickups[i];
            token.position=pickup.point+Vector3.up*(.73f+.1f*Mathf.Sin(pickup.life*4));
            var sight=Vector3.ProjectOnPlane(token.position-actor.position,Vector3.up);
            if(sight.sqrMagnitude>.001f) token.rotation=Quaternion.LookRotation(sight);
            token.GetChild(0).localRotation=Quaternion.Euler(38,90*pickup.life,20);
            captions[i].text=NightWatch.PrizeNames[(int)pickup.kind];
            token.localScale=Vector3.one*(pickup.life<4?.85f+.15f*Mathf.Sin(pickup.life*16):1);
        }
    }
}
