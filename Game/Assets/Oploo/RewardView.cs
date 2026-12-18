using UnityEngine;

public sealed partial class WatchView
{
    readonly Transform[] tokens=new Transform[5];
    readonly TextMesh[] captions=new TextMesh[5];
    readonly GameObject[] sold=new GameObject[NightWatch.Brands.Length];
    GameObject punchArch,punchLive;
    Material archGlow,liveGlow;
    Color archBase,liveBase;
    Transform pillar;
    // TextMesh defaults to the GUI shader, which draws through walls. Dress every
    // world-space label with a depth-tested font shader so text is hidden by walls.
    static Material signFace;
    static void Drape(TextMesh label)
    {
        if(label==null) return;
        if(signFace==null)
        {
            var shader=Resources.Load<Shader>("OplooSign");
            if(shader==null) return;
            signFace=new Material(shader);
            signFace.mainTexture=label.font.material.mainTexture;
        }
        var painter=label.GetComponent<MeshRenderer>();
        if(painter!=null) painter.sharedMaterial=signFace;
    }
    static TextMesh Sign(Transform parent,Vector3 position,string text,float size,Color color)
    {
        var label=Group(parent,"Decal",position).gameObject.AddComponent<TextMesh>();
        label.anchor=TextAnchor.MiddleCenter;
        label.alignment=TextAlignment.Center;
        label.fontSize=64;
        label.characterSize=size;
        label.color=color;
        label.text=text;
        Drape(label);
        return label;
    }
    Transform MountProp(Transform parent,string path,Material[] palette,float scale,float y=0,float z=0)
    {
        var root=Group(parent,path.Substring(path.LastIndexOf('/')+1),Vector3.zero);
        var asset=Resources.Load<GameObject>(path);
        if(asset==null) return root;
        var model=Object.Instantiate(asset,root,false);
        model.transform.localPosition=new Vector3(0,y,z);
        model.transform.localRotation=PropMount;
        model.transform.localScale=Vector3.one*scale;
        foreach(var filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            var painter=filter.GetComponent<MeshRenderer>();
            if(painter==null) continue;
            painter.sharedMaterials=palette;
            painter.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            painter.receiveShadows=false;
        }
        return root;
    }
    Material Tint(Material source,Color colour)=>new Material(source){color=colour};
    // Props are authored front +Z like the guns, but the machines face local -z (labels at
    // negative z), so props keep the half turn.
    static readonly Quaternion PropMount=Quaternion.Euler(0,180,0);
    void BuildRewards(Material iron,Material white,Material brass,Material[] tints)
    {
        for(int i=0;i<NightWatch.Brands.Length;i++)
        {
            var p=NightWatch.Sites[(int)NightWatch.Site.Oranje+i];
            var machine=Group(root,NightWatch.Brands[i],p);
            machine.rotation=Quaternion.LookRotation(NightWatch.MachineBack(NightWatch.Site.Oranje+i));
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
            Sign(machine,new(.32f,.02f,-.1f),NightWatch.Prices[i].ToString(),.012f,Color.white);
        }
        // Juggernog: a real vending machine on the House front wall facing Grotestraat.
        var jug=Group(root,"Juggernog",NightWatch.Sites[(int)NightWatch.Site.Cabinet]);
        jug.rotation=Quaternion.LookRotation(NightWatch.MachineBack(NightWatch.Site.Cabinet));
        var jugCol=jug.gameObject.AddComponent<BoxCollider>();
        jugCol.center=new(0,-.17f,.34f);
        jugCol.size=new(1.09f,2.1f,.66f);
        var jugRed=Tint(white,new Color(.72f,.11f,.10f,1));
        var jugCream=Tint(white,new Color(.87f,.82f,.68f,1));
        var jugGlow=Tint(white,new Color(.55f,.92f,1f,1));
        MountProp(jug,"Props/juggernog",new[]{jugRed,jugCream,brass,jugGlow},1.69f,-.865f,.62f);
        Sign(jug,new(0,.70f,-.012f),"JUGGERNOG",.018f,new Color(1,.93f,.82f));
        var dropPalettes=new[]{
            new[]{Tint(white,new Color(.86f,.83f,.72f,1)),Tint(white,new Color(.78f,.74f,.62f,1)),Tint(white,new Color(.86f,.83f,.72f,1)),Tint(white,new Color(.45f,.95f,1f,1))},
            new[]{Tint(brass,new Color(1f,.85f,.35f,1)),Tint(brass,new Color(1f,.85f,.35f,1)),Tint(brass,new Color(.92f,.74f,.28f,1)),Tint(white,new Color(1f,.92f,.45f,1))},
            new[]{iron,Tint(iron,new Color(.32f,.36f,.26f,1)),Tint(white,new Color(.62f,.64f,.34f,1)),Tint(white,new Color(1f,.55f,.2f,1))},
            new[]{iron,Tint(white,new Color(.45f,.3f,.18f,1)),brass,Tint(white,new Color(.6f,1f,.7f,1))}
        };
        string[] dropProps={"Items/instakill","Items/doublepoints","Items/nuke","Items/maxammo"};
        // Pack-a-Punch: a gantry in the mill harnesses the restored power.
        var gantry=Group(root,"Pack-a-Punch",NightWatch.Sites[(int)NightWatch.Site.Pack]);
        gantry.rotation=NightWatch.MillRotation;
        foreach(float side in new[]{-1f,1f})
        {
            Shape(gantry,"Post",new(side*1.12f,-.03f,.12f),new(.33f,2.64f,.44f),iron);
            Shape(gantry,"Cap",new(side*1.12f,1.37f,.12f),new(.42f,.2f,.52f),brass);
            Shape(gantry,"Foot",new(side*1.12f,-1.27f,.12f),new(.55f,.16f,.82f),iron);
        }
        Shape(gantry,"Lintel",new(0,1.12f,.12f),new(2.68f,.34f,.54f),iron);
        Shape(gantry,"Rail",new(0,.9f,.12f),new(2.24f,.11f,.48f),brass);
        Shape(gantry,"Chamber",new(0,-.16f,.04f),new(1.78f,2.06f,.74f),iron);
        Shape(gantry,"Hatch",new(0,-.16f,-.36f),new(1.5f,1.8f,.06f),brass);
        Shape(gantry,"Seam",new(0,-1.2f,.04f),new(1.78f,.11f,.77f),brass);
        Shape(gantry,"Base",new(0,-1.26f,.08f),new(2.12f,.19f,.9f),iron);
        archGlow=new Material(tints[3]);
        liveGlow=new Material(tints[4]);
        archBase=archGlow.color;
        liveBase=liveGlow.color;
        punchArch=Shape(gantry,"Arch",new(0,.72f,-.37f),new(1.96f,.14f,.2f),archGlow).gameObject;
        punchLive=Shape(gantry,"Live",new(0,.72f,-.41f),new(1.7f,.06f,.15f),liveGlow).gameObject;
        for(int s=-1;s<=1;s+=2)
            Shape(gantry,"Lamp",new(s*.86f,1.5f,-.16f),Vector3.one*.17f,tints[0],PrimitiveType.Sphere);
        Sign(gantry,new(0,.42f,-.41f),"PACK-A-PUNCH",.026f,new Color(1,.78f,.4f));
        pillar=Shape(root,"Weapon box • sky beam",Vector3.zero,Vector3.one,
            new Material(Resources.Load<Shader>("OplooBeacon")),PrimitiveType.Quad);
        var filter=pillar.GetComponent<MeshFilter>();
        filter.mesh.bounds=new Bounds(new(0,52,0),new(12,110,12));
        pillar.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        for(int i=0;i<tokens.Length;i++)
        {
            var token=tokens[i]=Group(root,"Round drop",Vector3.zero);
            for(int k=0;k<4;k++)
                MountProp(token,dropProps[k],dropPalettes[k],.64f).gameObject.SetActive(false);
            captions[i]=Sign(token,new(0,.30f,0),"",.021f,new Color(.53f,1,.65f));
        }
    }

    void DrawRewards(NightWatch state)
    {
        for(int i=0;i<sold.Length;i++) sold[i].SetActive(!state.Has(i));
        // The arch energises with the generator ramp (see MillPower.DrawMill) and turns gold once packed.
        float glow=powerLevel;
        float arc=.82f+.18f*Mathf.Sin(Time.time*7.3f)*Mathf.Sin(Time.time*2.1f+1.3f);
        void Drive(Material m,Color tint,float level)
        {
            m.color=tint*Mathf.Lerp(.14f,3.1f,level);
            m.SetColor("_EmissionColor",tint*Mathf.Lerp(.06f,2.1f,level));
        }
        punchArch.SetActive(true);
        Drive(archGlow,archBase,glow*arc);
        punchLive.SetActive(state.Packed || glow>.03f);
        Drive(liveGlow,state.Packed?liveBase:archBase,glow*arc);
        // The chest hangs .24 below its site and its lid tops out near -.11, so the
        // beam has to start at the lid instead of floating a metre above the box.
        pillar.position=NightWatch.Sites[(int)state.ActiveBox]-Vector3.up*.10f;
        for(int i=0;i<tokens.Length;i++)
        {
            var token=tokens[i];
            token.gameObject.SetActive(i<state.Pickups.Count);
            if(i>=state.Pickups.Count) continue;
            var pickup=state.Pickups[i];
            token.position=pickup.point+Vector3.up*(.55f+.06f*Mathf.Sin(pickup.life*4));
            var sight=Vector3.ProjectOnPlane(token.position-actor.position,Vector3.up);
            if(sight.sqrMagnitude>.001f) token.rotation=Quaternion.LookRotation(sight);
            for(int k=0;k<4;k++)
            {
                var child=token.GetChild(k);
                child.gameObject.SetActive(k==(int)pickup.kind);
                if(k==(int)pickup.kind) child.localRotation=Quaternion.Euler(0,90*pickup.life,0);
            }
            captions[i].text=NightWatch.PrizeNames[(int)pickup.kind];
            token.localScale=Vector3.one*(pickup.life<11.5f?.85f+.15f*Mathf.Sin(pickup.life*16):1);
        }
    }
}