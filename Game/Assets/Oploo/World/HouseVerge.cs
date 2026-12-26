using System.Collections.Generic;
using UnityEngine;

// The two surveyed planting pits beside House remain fixed in both map layouts.
internal sealed partial class HouseVerge
{
    static readonly Vector3 south=new(7.121f,0,-31.423f), north=new(2.6135f,0,-15.256f);

    const float Cell=8;
    static readonly Dictionary<(int,int),List<Vector4>> stands=new();
    static readonly List<(Vector3 a,Vector3 b,Vector3 c,bool hedge)> shrubs=new();

    // Shrubs are balls of small triangles. Clipped hedges are boxes with large ones.
    const float Clipped=.12f;
    static float Area(Vector3 a,Vector3 b,Vector3 c)=>Vector3.Cross(b-a,c-a).magnitude*.5f;

    // The gardens and the churchyard around Sint Matthias, as far as anyone can walk.
    static bool North(Vector3 p)=>p.z>=107 && p.z<185 && p.x>-25 && p.x<100;

    // Small boxes are the land in a framed picture and the stems of flowers, not shrubs.
    static bool Boxed(Vector3 a,Vector3 b,Vector3 c)
    {
        static bool Square(Vector3 u,Vector3 v)=>Mathf.Abs(Vector3.Dot(u,v))<.002f*u.magnitude*v.magnitude;
        return Area(a,b,c)<Clipped && (Square(b-a,c-a) || Square(c-b,a-b) || Square(a-c,b-c));
    }

    // Every tree has a trunk collider of .6 times its height. Call before the first PruneTrees.
    public static void Survey()
    {
        stands.Clear();
        shrubs.Clear();
        foreach(var trunk in Object.FindObjectsByType<CapsuleCollider>())
        {
            if(trunk.name!="Trunk") continue;
            float h=trunk.height/.6f,r=.44f*h;
            var p=trunk.transform.position;
            for(int x=Mathf.FloorToInt((p.x-r)/Cell);x<=Mathf.FloorToInt((p.x+r)/Cell);x++)
            for(int z=Mathf.FloorToInt((p.z-r)/Cell);z<=Mathf.FloorToInt((p.z+r)/Cell);z++)
            {
                if(!stands.TryGetValue((x,z),out var list)) stands[(x,z)]=list=new();
                list.Add(new(p.x,h,p.z,r));
            }
        }
    }

    // Surveyed shrubs in the lane of the bus, which would grow through its floor. The third value is the radius.
    static readonly Vector3[] laneShrubs={new(-.27f,-45.94f,.61f),new(.71f,-47.29f,.57f),new(-2,-46.9f,.73f),new(1.22f,-43.58f,.52f)};
    static bool InBusLane(Vector3 p)
    {
        if(p.z>-42 || p.z<-49 || p.y>1.6f) return false;
        foreach(var s in laneShrubs)
            if((new Vector2(p.x-s.x,p.z-s.y)).magnitude<s.z+.12f) return true;
        return false;
    }

    // The baked trees are a pole with round crowns. Remove them, because every trunk grows
    // limbs and leaves here. Shrubs go too and hedges stay as a core. Shrubs() covers both in leaves.
    public static int PruneTrees(string batch,Vector3[] points,int[] indices)
    {
        bool solid=batch=="Leaf" || batch=="Hedge",bark=batch=="Bark";
        if(!solid && !bark && batch!="OplooFoliage" && batch!="OplooFoliageHedge") return indices.Length;
        bool Tree(Vector3 p)
        {
            if(!stands.TryGetValue((Mathf.FloorToInt(p.x/Cell),Mathf.FloorToInt(p.z/Cell)),out var list)) return false;
            foreach(var t in list)
            {
                float x=p.x-t.x,z=p.z-t.z;
                if(x*x+z*z<t.w*t.w && (bark || p.y>.38f*t.y)) return true;
            }
            return false;
        }
        // Compact the caller's temporary index buffer. Keep the baked assets untouched.
        int kept=0;
        for(int i=0;i<indices.Length;i+=3)
        {
            Vector3 a=points[indices[i]],b=points[indices[i+1]],c=points[indices[i+2]];
            if(Tree((a+b+c)/3) || InBusLane((a+b+c)/3)) continue;
            // The short map leaves out the middle of the street and moves what lies north of it.
            bool planted=a.z< -3 && b.z< -3 && c.z< -3 || North(a) && North(b) && North(c);
            if(solid && planted && !Boxed(a,b,c))
            {
                shrubs.Add((a,b,c,batch=="Hedge"));
                if(Area(a,b,c)<Clipped) continue;
            }
            if(kept!=i)
                for(int j=0;j<3;j++) indices[kept+j]=indices[i+j];
            kept+=3;
        }
        return kept;
    }

    readonly Transform root,detail,moving;
    readonly System.Random random=new(2841);
    float Range(float min,float max) => Mathf.Lerp(min,max,(float)random.NextDouble());
    static Vector3 Radial(float angle) => new(Mathf.Cos(angle),0,Mathf.Sin(angle));
    static readonly Vector3 up=Vector3.up;

    HouseVerge(Transform root,Transform detail,Transform moving)
    {
        this.moving=moving;
        this.root=root;
        this.detail=detail;
    }
    // `moving` holds everything that moves along when the village is shortened.
    public static void Build(Transform root,Transform detail,Transform moving)
    {
        var verge=new HouseVerge(root,detail,moving);
        var canopy=new Material(verge.Surface("OplooFoliage"));
        canopy.SetColor("_BaseColor",new Color(.88f,.90f,.86f));
        canopy.SetFloat("_Ambient",1.14f);
        verge.Tree(south,canopy);
        verge.Tree(north,canopy);
        verge.Hedge();
        verge.Kerb();
        verge.Residential(canopy);
        verge.Shrubs();
        verge.Pond();
    }

    internal sealed class Batch
    {
        readonly List<Vector3> vertices=new(), normals=new();
        readonly List<Vector2> uv=new();
        readonly List<int> indices=new();
        public int Count=>indices.Count;

        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,Vector3 next,float w=1,float h=1)
        {
            int i=vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            normals.Add(n); normals.Add(next); normals.Add(next); normals.Add(n);
            uv.Add(new(.01f,.01f)); uv.Add(new(w-.01f,.01f));
            uv.Add(new(w-.01f,h-.01f)); uv.Add(new(.01f,h-.01f));
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i); indices.Add(i+2); indices.Add(i+3);
        }
        public void Card(Vector3 p,Vector3 right,Vector3 vertical,Vector3 n)
            => Quad(p-right-vertical,p+right-vertical,p+right+vertical,p-right+vertical,n,n);

        public void Branch(Vector3 a,Vector3 b,float baseRadius,float tipRadius,int sides=6)
        {
            Vector3 axis=(b-a).normalized;
            Vector3 first=Vector3.Cross(axis,Vector3.forward).normalized;
            Vector3 n=first;
            for(int j=1;j<=sides;j++)
            {
                var next=Quaternion.AngleAxis(j*360f/sides,axis)*first;
                Quad(a+n*baseRadius,a+next*baseRadius,b+next*tipRadius,b+n*tipRadius,
                    n,next,1f/sides,Vector3.Distance(a,b));
                n=next;
            }
        }

        public MeshRenderer Attach(Transform parent,string name,Material material)
        {
            var mesh=new Mesh{name=name};
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateTangents();
            var bounds=mesh.bounds;
            bounds.Expand(.25f); // Allow for wind in the foliage shader.
            mesh.bounds=bounds;
            mesh.UploadMeshData(true);
            var go=new GameObject(name);
            go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            return renderer;
        }
    }

    Material Surface(string name) => detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;

    void Leaves(string name,Batch near,Batch far,Material material,Transform parent=null)
    {
        var group=new GameObject(name).AddComponent<LODGroup>();
        group.transform.SetParent(parent?parent:root,false);
        var dense=near.Attach(group.transform,"Near sprays",material);
        var sparse=far.Attach(group.transform,"Distant sprays",material);
        // Long hedges otherwise stay at maximum detail across the entire district.
        group.SetLODs(new[]{new LOD(.28f,new Renderer[]{dense}),new LOD(.052f,new Renderer[]{sparse})});
        group.RecalculateBounds();
        group.size=Mathf.Min(group.size,9f);
    }

    void Spray(Batch cards,Vector3 centre,Vector3 n,float radius)
    {
        var rotation=Quaternion.Euler(Range(-65,65),Range(0,360),Range(-80,80));
        cards.Card(centre,rotation*Vector3.right*radius,rotation*up*(radius*Range(.77f,1.14f)),n);
    }

    // Leaves in the shape of each baked shrub, and over the flat faces of each hedge.
    void Shrubs()
    {
        var plots=new Dictionary<(int,int,bool),(Batch near,Batch far)>();
        float area=0;
        int leaves=0;
        void Leaf(Vector3 at,Vector3 n,float size,bool hedge)
        {
            var key=(Mathf.FloorToInt(at.x/10),Mathf.FloorToInt(at.z/10),hedge);
            if(!plots.TryGetValue(key,out var plot)) plots[key]=plot=(new Batch(),new Batch());
            var light=(n+up*.3f).normalized;
            Spray(plot.near,at+n*(size*Range(.1f,.6f)),light,size*Range(.9f,1.25f));
            if(leaves++%4==0) Spray(plot.far,at+n*(size*.4f),light,size*2);
        }
        foreach(var (a,b,c,hedge) in shrubs)
        {
            float size=Area(a,b,c);
            if(size<1e-5f) continue;
            var n=Vector3.Cross(b-a,c-a).normalized;
            if(size>=Clipped)
            {
                // A long clipped hedge is a flat box. The one along House has its own sprays.
                if(n.y<-.5f || (a.z<0 && a.x<19.5f && b.x<19.5f && c.x<19.5f)) continue;
                for(int i=Mathf.FloorToInt(size/.022f);i>0;i--)
                {
                    float s=Range(0,1),t=Range(0,1);
                    if(s+t>1){s=1-s;t=1-t;}
                    Leaf(a+(b-a)*s+(c-a)*t,n,.17f,hedge);
                }
                continue;
            }
            float leaf=Mathf.Clamp(Mathf.Sqrt(size)*1.6f,.055f,.2f);
            // An outer skin, and a darker layer inside it that closes the gaps.
            for(area+=2.4f*size/(leaf*leaf);area>=1;area--)
            {
                Leaf((a+b+c)/3-n*(leaf*Range(.2f,.9f)),n,leaf,hedge);
                if(leaves%2==0) Leaf((a+b+c)/3-n*(leaf*2),-up,leaf*1.3f,hedge);
            }
        }
        shrubs.Clear();
        foreach(var plot in plots)
        {
            var (x,z,hedge)=plot.Key;
            bool garden=x>=1 && x<=4 && z>=-3 && z<=-2;
            Leaves("Shrub leaves",plot.Value.near,plot.Value.far,!hedge?Surface("OplooFoliage"):garden?privet:Surface("OplooFoliageHedge"),z>=10?moving:null);
        }
        Debug.Log($"Shrub leaves={leaves} plots={plots.Count}");
    }

    void Tree(Vector3 p,Material canopy)
    {
        var bark=new Batch();
        var near=new Batch();
        var far=new Batch();
        Grow(p,bark,near,far,new Batch());
        bark.Attach(root,"Street tree limbs",Surface("Bark"));
        Leaves("Street canopy",near,far,canopy);
    }

    void Grow(Vector3 p,Batch bark,Batch near,Batch far,Batch wide)
    {
        Vector3 axis=Radial(Range(0,6.28f));
        Vector3 fork=p+up*2.22f+axis*.045f, waist=fork+up*1.41f-axis*.18f;
        Vector3 peak=p+up*5.82f+axis*.25f;
        bark.Branch(p,fork,.184f,.128f,14);
        bark.Branch(fork-up*.08f,waist,.14f,.086f,11);
        bark.Branch(waist-up*.07f,peak,.094f,.026f,9);
        for(int i=0;i<7;i++)
            bark.Branch(p+up*.21f,p+Radial(i*.898f)*Range(.28f,.47f)-up*.025f,.115f,.018f);

        // Spiralling scaffold limbs split into smaller fans. Both levels follow the same tips.
        for(int i=0;i<15;i++)
        {
            float t=i/14f, angle=2.4f*i+axis.x*3;
            Vector3 outwards=Radial(angle),side=Vector3.Cross(up,outwards);
            Vector3 start=t<.4f?Vector3.Lerp(fork,waist,t/.4f):Vector3.Lerp(waist,peak,(t-.4f)/.6f);
            float span=Range(1.42f,2.08f)*(1-.72f*t*t);
            var elbow=start+outwards*span*.49f+up*Range(.43f,.79f)+side*Range(-.21f,.21f);
            bark.Branch(start,elbow,.073f-.04f*t,.043f-.022f*t,8);
            for(int j=-1;j<=1;j++)
            {
                var tip=elbow+outwards*span*Range(.28f,.6f)+side*(j*.49f)+up*Range(.27f,.92f);
                bark.Branch(elbow,tip,.038f-.02f*t,.009f);
                Spray(wide,tip+up*.1f,(tip-p-up*4.15f).normalized,Range(.75f,1.02f));
                for(int k=0;k<4;k++)
                {
                    var end=tip+Radial(k*1.57f+angle)*Range(.22f,.52f)+up*Range(-.18f,.39f);
                    bark.Branch(Vector3.Lerp(elbow,tip,.78f),end,.014f,.004f,4);
                    var n=(end-p-up*4.15f).normalized;
                    Spray(far,end,n,Range(.38f,.55f));
                    for(int l=0;l<7;l++)
                    {
                        var offset=Radial(Range(0,6.28f))*Range(.02f,.32f)+up*Range(-.235f,.235f);
                        // Anchor a crossed pair at the twig before spreading the outer leaves.
                        if(l<2) offset=Vector3.zero;
                        Spray(near,end+offset,(n+offset).normalized,Range(.145f,.272f));
                    }
                }
            }
        }
    }

    void Kerb()
    {
        // Survey edge from Streets.bin. The road is at 28 mm and the kerb top at 114 mm.
        var a=new Vector3(1.8f,0,-31.37f);
        var b=new Vector3(7.517f,0,-35.281f);
        var along=(b-a).normalized;
        var inward=Vector3.Cross(along,up);
        var iron=new Batch();
        var damp=new Batch();
        var grass=new Batch();
        void Tuft(Vector3 p,float height)
        {
            for(int j=0;j<3;j++)
                grass.Card(p+up*(height*.46f),Radial(j*1.05f+p.x)*height*.52f,up*height*.52f,up);
        }
        for(int j=0;j<7;j++)
        {
            Vector3 p=Vector3.Lerp(a,b,(j+.5f)/7);
            float span=Vector3.Distance(a,b)/14;
            damp.Card(p+up*.033f-inward*.048f,inward*.05f,along*span,up);
            damp.Card(p+up*.074f-inward*.004f,-along*span,up*.041f,-inward);
            if(j==6) break;
            Vector3 joint=p+along*span;
            damp.Card(joint+up*.119f+inward*.065f,inward*.067f,along*.009f,up);
            if(j==1 || j==5)
                for(int k=0;k<4;k++)
                    Tuft(joint+up*.031f-inward*.024f+along*Range(-.1f,.1f),Range(.046f,.16f));
        }
        var drain=Vector3.Lerp(a,b,.72f)-inward*.195f;
        damp.Card(drain+up*.038f,inward*.196f,along*.34f,up);
        for(int j=-1;j<=1;j++)
            iron.Card(drain+up*.046f+inward*(.173f*j),inward*.018f,along*.339f,up);
        for(int i=-6;i<=6;i++)
            iron.Card(drain+up*.044f+along*(i*.053f),inward*.18f,along*.019f,up);
        iron.Attach(root,"Gully grate",Surface("Graphite"));
        damp.Attach(root,"Damp kerb joints",Surface("Ink"));
        for(int i=0;i<37;i++)
        {
            float angle=i%4*1.71f+Range(-.3f,.33f);
            var dir=Radial(angle);
            float edge=Range(.33f,.68f)/Mathf.Max(Mathf.Abs(dir.x),Mathf.Abs(dir.z));
            Tuft(south+dir*edge+up*.065f,Range(.057f,.231f));
            Tuft(north+dir*edge+up*.065f,Range(.07f,.174f));
            Tuft(new(9.3f+i%6*1.86f+Range(-.27f,.33f),.038f,-29.07f-Range(0,.14f)),Range(.07f,.25f));
        }
        var weeds=new Material(Surface("OplooFoliageGrass"));
        weeds.SetColor("_BaseColor",new Color(.43f,.44f,.42f));
        grass.Attach(root,"Verge weeds",weeds);
    }

    const float IvyEnd=11.25f;
    // The clipped hedges round the garden of House are a fresher green than the village ones.
    Material privet;

    void Hedge()
    {
        privet=new Material(Surface("OplooFoliageHedge"));
        privet.SetColor("_BaseColor",new Color(.82f,.94f,.58f));
        // Retain the opaque core for sightlines. Vary growth along both faces and the crown.
        var near=new Batch();
        var far=new Batch();
        var ivy=new Batch();
        var ivyFar=new Batch();
        void Row(Vector3 start,Vector3 along,float length,float width)
        {
            Vector3 across=Vector3.Cross(up,along);
            for(int column=0;column*.115f+.04f<length;column++)
            {
                float x=column*.115f+.04f;
                var p=start+along*x;
                // Ivy on a post fence covers the corner by the parking spaces.
                bool climbing=p.x<IvyEnd;
                var dense=climbing?ivy:near;
                var sparse=climbing?ivyFar:far;
                float height=2.15f+.095f*Mathf.Sin(x*2.2f)+Range(0,.085f);
                for(int side=-1;side<=1;side+=2)
                {
                    Vector3 n=side*across;
                    if(x<.08f || x>length-.115f)
                    {
                        for(float y=.1f;y<height;y+=.1f)
                            Spray(dense,p+n*width*.26f+up*y,along*(x<.08f?-1:1),.23f);
                    }
                    for(int row=0;row*.146f+.12f<height;row++)
                    {
                        float y=row*.146f+.12f;
                        float bulge=.05f*Mathf.Sin(x*3+y*4)+Range(.015f,.123f);
                        var c=p+n*(width/2+bulge)+up*(y+Range(-.058f,.058f));
                        var tilt=(n+up*Range(.1f,.68f)+along*Range(-.38f,.38f)).normalized;
                        dense.Card(c,along*Range(.13f,.21f),(up+n*Range(-.6f,.6f))*Range(.12f,.2f),tilt);
                        // Larger, sparse sprays still cover the bright baked faces at distance.
                        if(column%2==0 && row%3==0)
                            sparse.Card(c,along*.32f,up*.43f,tilt);
                    }
                }
                for(int j=-1;j<=1;j++)
                    Spray(dense,p+up*height+across*(j*width*.42f),up,Range(.17f,.26f));
                Spray(sparse,p+up*height,up,.35f);
            }
        }
        Row(new(8.83f,0,-28.69f),Vector3.right,10.54f,.58f);
        Row(new(19.2f,0,-28.725f),Vector3.forward,1.15f,.47f);
        Leaves("House hedge",near,far,privet);
        var climber=new Material(privet);
        climber.SetColor("_BaseColor",new Color(1,.93f,.56f));
        Leaves("Corner ivy",ivy,ivyFar,climber);
        var posts=new Batch();
        foreach(var post in new[]{new Vector3(8.62f,0,-28.36f),new Vector3(8.66f,0,-29.1f),new Vector3(9.95f,0,-29.12f),new Vector3(IvyEnd,0,-29.12f)})
            posts.Branch(post,post+up*2.42f,.06f,.055f,10);
        posts.Attach(root,"Ivy fence posts",Surface("Timber"));
    }
}
