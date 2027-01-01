using UnityEngine;

// Dead lindens, oaks and birches. Each grows its own limbs. On one in three some brown leaves still hang where the twigs end.
internal sealed partial class HouseVerge
{
    // Heights and widths of a tree 6.3 metres tall. The trunk colliders set the real size.
    readonly struct Species
    {
        public readonly string name;
        // Tile of TreeCards.png, counted from the bottom left.
        public readonly int tile;
        // Where the crown starts and ends, its widest radius, and how far up that is (1 is the middle).
        public readonly float low,high,wide,belly;
        public readonly int limbs;
        // Girth of the trunk, how steeply limbs rise, and how far twigs hang down.
        public readonly float girth,rise,hang,leaf;
        public readonly Color bark,green;
        public Species(string name,int tile,float low,float high,float wide,float belly,int limbs,float girth,float rise,float hang,float leaf,Color bark,Color green)
        {
            this.name=name;this.tile=tile;this.low=low;this.high=high;this.wide=wide;this.belly=belly;this.limbs=limbs;
            this.girth=girth;this.rise=rise;this.hang=hang;this.leaf=leaf;this.bark=bark;this.green=green;
        }
        public float Radius(float y)
        {
            float t=Mathf.Clamp01((y-low)/(high-low));
            return wide*Mathf.Pow(Mathf.Sin(Mathf.PI*Mathf.Pow(t,belly)),.62f);
        }
    }

    static readonly Species[] kinds=
    {
        new("Linden",0,2.15f,6.35f,1.78f,.72f,22,.19f,.85f,0,.36f,new(1,1,1),new(.98f,1,.92f)),
        new("Oak",1,2.05f,6.05f,2.2f,.8f,20,.23f,.5f,0,.40f,new(.78f,.76f,.74f),new(1,1,.94f)),
        new("Birch",2,1.95f,6.6f,1.32f,.66f,24,.125f,1.15f,.75f,.36f,new(2.3f,2.35f,2.35f),new(1.02f,1,.92f))
    };

    static Texture2D cards,cardNormals;
    // Leaves from TreeCards.png in a given green. Tile 3 is a clipped hedge.
    internal static Material LeafMaterial(Material like,int tile,Color green)
    {
        if(!cards)
        {
            cards=Resources.Load<Texture2D>("TreeCards");
            cardNormals=Resources.Load<Texture2D>("TreeCards_nor");
        }
        var m=new Material(like);
        m.SetTexture("_MainTex",cards);
        m.SetTextureOffset("_MainTex",new Vector2(tile%2,tile/2)*.5f);
        m.SetTexture("_LeafNormals",cardNormals);
        m.SetColor("_BaseColor",green);
        m.SetFloat("_Relief",.75f);
        m.SetFloat("_Cutoff",.4f);
        m.SetFloat("_Translucency",tile==3?.35f:.75f);
        m.SetFloat("_Ambient",1.1f);
        m.SetFloat("_Vary",tile==3?0:.8f);
        return m;
    }

    sealed class Tree
    {
        public readonly Batch bark=new(),twigs=new(),near=new(),far=new(),wide=new(),pole=new();
    }

    // `leafy` is the share of its leaves that a tree still has.
    Tree Grow(Vector3 foot,in Species kind,float leafy)
    {
        var tree=new Tree();
        var s=kind;
        float lean=Range(0,6.28f),girth=s.girth*Range(.92f,1.1f);
        // The trunk bends a little and thins out towards the top.
        Vector3 Trunk(float y)=>foot+up*y+Radial(lean)*(.06f*Mathf.Sin(y*1.1f))+Radial(lean+1.9f)*(.035f*Mathf.Sin(y*2.3f+lean));
        float Thick(float y)=>girth*Mathf.Lerp(1,.07f,Mathf.Pow(Mathf.Clamp01(y/s.high),.85f));
        const int Parts=11;
        static void Sweep(Batch batch,System.Func<float,Vector3> at,System.Func<float,float> thick,int parts,int sides)
        {
            var path=new Vector3[parts+1];
            var radius=new float[parts+1];
            for(int i=0;i<=parts;i++){path[i]=at(i/(float)parts);radius[i]=thick(i/(float)parts);}
            batch.Limb(path,radius,sides);
        }
        Sweep(tree.bark,u=>Trunk(u*s.high*.96f),u=>Thick(u*s.high*.96f),Parts,12);
        Sweep(tree.pole,u=>Trunk(u*s.high*.86f),u=>Thick(u*s.high*.86f),3,4);
        for(int i=0;i<7;i++)
            tree.bark.Branch(foot+up*(girth*1.6f),foot+Radial(i*.898f+lean)*girth*Range(1.6f,2.5f)-up*.025f,girth*.62f,girth*.1f);

        // How much sky a leaf sees: little beside the trunk and under the crown.
        float Open(Vector3 p)
        {
            var q=p-foot;
            float side=new Vector2(q.x,q.z).magnitude/Mathf.Max(.35f,s.Radius(q.y));
            float top=Mathf.Clamp01((q.y-s.low)/(s.high-s.low));
            return Mathf.Lerp(.5f,1,Mathf.Clamp01(Mathf.Pow(Mathf.Max(side,top*top),1.7f)))*Mathf.Lerp(.72f,1,Mathf.Sqrt(top));
        }
        var heart=foot+up*Mathf.Lerp(s.low,s.high,.42f);
        // A card that hangs by the middle of its lower edge.
        void Leaf(Batch batch,Vector3 at,Vector3 along,float size)
        {
            if(leafy<=0 || Range(0,1)>leafy) return;
            along=(along-up*s.hang).normalized;
            var across=Vector3.Cross(along,Radial(Range(0,6.28f))+up*Range(-.4f,.4f)).normalized;
            var middle=at+along*(size*.9f);
            var n=(middle-heart);
            n.y*=.8f;
            batch.Card(middle,across*size,along*size,(n.normalized+up*.25f).normalized,Open(middle),Range(0,1)<.16f?Range(0,.8f):1);
        }
        for(int i=0;i<s.limbs;i++)
        {
            float t=(i+Range(.1f,.9f))/s.limbs;
            // Limbs start below the leaves they carry.
            float target=Mathf.Lerp(s.low+.25f,s.high-.12f,t),reach=s.Radius(target)*Range(.72f,1);
            float start=Mathf.Max(s.low*.88f,target-reach*s.rise);
            float angle=i*2.39996f+lean+Range(-.25f,.25f);
            Vector3 outwards=Radial(angle),side=Vector3.Cross(up,outwards),root=Trunk(start);
            var tip=new Vector3(foot.x,foot.y+target,foot.z)+outwards*reach+side*(reach*Range(-.16f,.16f));
            Vector3 Limb(float u)=>Vector3.Lerp(root,tip,u)+up*(reach*.13f*Mathf.Sin(u*Mathf.PI)*(s.hang>0?1.6f:-1))+side*(reach*.07f*Mathf.Sin(u*5+i));
            float thick=Mathf.Min(Thick(start)*.62f,.028f+.034f*reach);
            Sweep(tree.bark,Limb,u=>Mathf.Lerp(thick,.009f,u),4,7);
            Sweep(tree.pole,Limb,u=>Mathf.Lerp(thick,.02f,u),2,3);
            int twigs=reach>.8f?6:4;
            for(int j=0;j<=twigs;j++)
            {
                float u=j==twigs?1:Mathf.Lerp(.34f,.95f,(j+Range(0,.8f))/twigs);
                var from=Limb(u);
                var fan=j==twigs?(outwards+up*.35f).normalized:(outwards*Range(.35f,.8f)+side*((j%2==0?1:-1)*Range(.55f,1))+up*Range(-.12f,.65f)).normalized;
                float span=(j==twigs?.18f:Range(.4f,.72f))*Mathf.Clamp(reach,.6f,1.6f)/1.3f;
                var end=from+(fan-up*(s.hang*.35f)).normalized*span;
                tree.bark.Branch(from,end,.015f,.006f,4);
                tree.pole.Spike(from,end,.024f);
                // Without leaves the finest twigs draw the crown.
                for(int k=0;k<5;k++)
                {
                    var fork=Vector3.Lerp(from,end,(k+Range(.3f,1))/5);
                    var way=(fan+Random3()*.85f+up*(.3f-s.hang)).normalized;
                    var bend=fork+way*(span*Range(.3f,.5f));
                    tree.twigs.Branch(fork,bend,.007f,.005f,3);
                    tree.twigs.Spike(bend,bend+(way+Random3()*.5f+up*(.25f-s.hang)).normalized*(span*Range(.25f,.5f)),.005f);
                }
                for(int k=0;k<4;k++)
                {
                    var at=Vector3.Lerp(from,end,k<2?1:Range(.15f,1));
                    var along=(fan+Random3()*(k==0?.25f:.95f)).normalized;
                    Leaf(tree.near,at,along,s.leaf*Range(.40f,.66f));
                }
                Leaf(tree.far,end-fan*.1f,fan,s.leaf*.92f);
                if(j%2==0) Leaf(tree.far,Vector3.Lerp(from,end,.4f),(fan+Random3()).normalized,s.leaf*.96f);
                if(j%3==0) Leaf(tree.wide,Vector3.Lerp(from,end,.3f),(fan+Random3()*.6f).normalized,s.leaf*1.45f);
            }
        }
        return tree;
    }
    Vector3 Random3()=>new(Range(-1,1),Range(-1,1),Range(-1,1));

    // One tree, ready to be copied. The distances fade into each other.
    GameObject Plant(in Species kind,Material wood,Material leaves,float leafy)
    {
        var tree=Grow(Vector3.zero,kind,leafy);
        var node=new GameObject("Village tree "+kind.name);
        var limbs=tree.bark.Attach(node.transform,"Limbs",wood);
        var fine=tree.twigs.Attach(node.transform,"Twigs",wood);
        var trunk=tree.pole.Attach(node.transform,"Distant trunk",wood);
        fine.shadowCastingMode=trunk.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        var group=node.AddComponent<LODGroup>();
        group.fadeMode=LODFadeMode.CrossFade;
        LOD Level(float size,params Renderer[] parts)=>new(size,parts){fadeTransitionWidth=.18f};
        if(leafy<=0)
        {
            group.SetLODs(new[]{Level(.13f,limbs,fine),Level(.004f,trunk)});
            group.RecalculateBounds();
            return node;
        }
        var dense=tree.near.Attach(node.transform,"Leaf clusters",leaves);
        var outer=tree.far.Attach(node.transform,"Outer leaves",leaves);
        var distant=tree.wide.Attach(node.transform,"Distant leaves",leaves);
        // Up close the shadow comes from the larger cards, which are a third as many.
        var shade=Object.Instantiate(outer.gameObject,node.transform).GetComponent<MeshRenderer>();
        shade.name="Leaf shadow";
        shade.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        dense.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        distant.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        group.SetLODs(new[]{Level(.36f,limbs,fine,dense,shade),Level(.13f,limbs,fine,outer),Level(.004f,trunk,distant)});
        group.RecalculateBounds();
        return node;
    }

    // Trees stand where the survey found a trunk. Neighbours along a street are mostly the same kind.
    void Trees()
    {
        const int Shapes=3;
        var templates=new GameObject[kinds.Length*Shapes];
        for(int k=0;k<kinds.Length;k++)
        {
            var wood=new Material(Surface("Bark"));
            wood.SetColor("_BaseColor",wood.GetColor("_BaseColor")*kinds[k].bark);
            var leaves=LeafMaterial(Surface("OplooFoliage"),kinds[k].tile,kinds[k].green);
            for(int j=0;j<Shapes;j++) templates[k*Shapes+j]=Plant(kinds[k],wood,leaves,j<2?0:.42f);
        }
        int count=0;
        Transform Stand(int kind,Transform parent,Vector3 p,float size)
        {
            var tree=Object.Instantiate(templates[kind*Shapes+count++%Shapes],parent).transform;
            tree.position=p;
            tree.localScale=Vector3.one*size;
            tree.localRotation=Quaternion.Euler(0,Range(0,360),0);
            return tree;
        }
        Stand(0,root,south,1);
        Stand(0,root,north,1);
        foreach(var (p,kind) in new[]{(new Vector3(27,0,-43.7f),2),(new Vector3(42,0,-42.2f),0),
            (new Vector3(62,0,-40),1),(new Vector3(50,0,-26),2),(new Vector3(-39,0,-28),1)})
            Stand(kind,root,p,1);
        // Unity lists them in any order, while the order decides what every tree looks like.
        var trunks=System.Array.FindAll(Object.FindObjectsByType<CapsuleCollider>(),c=>c.name=="Trunk");
        System.Array.Sort(trunks,(a,b)=>(a.transform.position.x,a.transform.position.z).CompareTo((b.transform.position.x,b.transform.position.z)));
        foreach(var trunk in trunks)
        {
            var p=trunk.transform.position;
            p.y=0;
            if((p-north).sqrMagnitude<1 || (p-south).sqrMagnitude<1) continue;
            float patch=Mathf.PerlinNoise(p.x*.045f+11,p.z*.045f+7)+Range(-.09f,.09f);
            Stand(patch<.42f?1:patch<.6f?0:2,trunk.transform,p,trunk.height/3.78f);
        }
        foreach(var template in templates) Object.Destroy(template);
        Debug.Log($"Village trees={count}");
    }
}
