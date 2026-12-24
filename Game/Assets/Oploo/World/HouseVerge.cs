using System.Collections.Generic;
using UnityEngine;

// The two surveyed planting pits beside House remain fixed in both map layouts.
internal sealed partial class HouseVerge
{
    static readonly Vector3 south=new(7.121f,0,-31.423f), north=new(2.6135f,0,-15.256f);

    public static int PruneTrees(string batch,Vector3[] points,int[] indices)
    {
        if(batch!="Leaf" && batch!="Hedge" && batch!="Bark" &&
            batch!="OplooFoliage" && batch!="OplooFoliageHedge") return indices.Length;
        // The isolated crowns have a 2.94 m clearance to neighbouring planting.
        // Leave ground cover and the solid hedge below the lowest branch untouched.
        bool Inside(Vector3 p,Vector3 root)
        {
            float x=p.x-root.x,z=p.z-root.z;
            return x*x+z*z<2.94f*2.94f;
        }
        // Compact the caller's temporary index buffer. Keep the baked assets untouched.
        int kept=0;
        for(int i=0;i<indices.Length;i+=3)
        {
            var a=points[indices[i]];
            if(a.x>=-1 && a.x<=10.1f && a.z>=-34.4f && a.z<=-12.3f)
            {
                var centre=(a+points[indices[i+1]]+points[indices[i+2]])/3;
                if((centre.y>=1.8f || batch=="Bark") && (Inside(centre,south) || Inside(centre,north))) continue;
            }
            if(kept!=i)
                for(int j=0;j<3;j++) indices[kept+j]=indices[i+j];
            kept+=3;
        }
        return kept;
    }

    readonly Transform root,detail;
    readonly System.Random random=new(2841);
    float Range(float min,float max) => Mathf.Lerp(min,max,(float)random.NextDouble());
    static Vector3 Radial(float angle) => new(Mathf.Cos(angle),0,Mathf.Sin(angle));
    static readonly Vector3 up=Vector3.up;

    HouseVerge(Transform root,Transform detail)
    {
        this.root=root;
        this.detail=detail;
    }
    public static void Build(Transform root,Transform detail)
    {
        var verge=new HouseVerge(root,detail);
        var canopy=new Material(verge.Surface("OplooFoliage"));
        canopy.SetColor("_BaseColor",new Color(.72f,.73f,.76f));
        canopy.SetFloat("_Ambient",1.14f);
        verge.Tree(south,canopy);
        verge.Tree(north,canopy);
        verge.Hedge();
        verge.Kerb();
        verge.Residential(canopy);
    }

    internal sealed class Batch
    {
        readonly List<Vector3> vertices=new(), normals=new();
        readonly List<Vector2> uv=new();
        readonly List<int> indices=new();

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

    void Leaves(string name,Batch near,Batch far,Material material)
    {
        var group=new GameObject(name).AddComponent<LODGroup>();
        group.transform.SetParent(root,false);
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

    void Tree(Vector3 p,Material canopy)
    {
        var bark=new Batch();
        var near=new Batch();
        var far=new Batch();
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
        bark.Attach(root,"Street tree limbs",Surface("Bark"));
        Leaves("Street canopy",near,far,canopy);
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

    void Hedge()
    {
        // Retain the opaque core for sightlines. Vary growth along both faces and the crown.
        var near=new Batch();
        var far=new Batch();
        void Row(Vector3 start,Vector3 along,float length,float width)
        {
            Vector3 across=Vector3.Cross(up,along);
            for(int column=0;column*.115f+.04f<length;column++)
            {
                float x=column*.115f+.04f;
                var p=start+along*x;
                float height=2.15f+.095f*Mathf.Sin(x*2.2f)+Range(0,.085f);
                for(int side=-1;side<=1;side+=2)
                {
                    Vector3 n=side*across;
                    if(x<.08f || x>length-.115f)
                    {
                        for(float y=.1f;y<height;y+=.1f)
                            Spray(near,p+n*width*.26f+up*y,along*(x<.08f?-1:1),.23f);
                    }
                    for(int row=0;row*.146f+.12f<height;row++)
                    {
                        float y=row*.146f+.12f;
                        float bulge=.05f*Mathf.Sin(x*3+y*4)+Range(.015f,.123f);
                        var c=p+n*(width/2+bulge)+up*(y+Range(-.058f,.058f));
                        var tilt=(n+up*Range(.1f,.68f)+along*Range(-.38f,.38f)).normalized;
                        near.Card(c,along*Range(.13f,.21f),(up+n*Range(-.6f,.6f))*Range(.12f,.2f),tilt);
                        // Larger, sparse sprays still cover the bright baked faces at distance.
                        if(column%2==0 && row%3==0)
                            far.Card(c,along*.32f,up*.43f,tilt);
                    }
                }
                for(int j=-1;j<=1;j++)
                    Spray(near,p+up*height+across*(j*width*.42f),up,Range(.17f,.26f));
                Spray(far,p+up*height,up,.35f);
            }
        }
        Row(new(8.83f,0,-28.69f),Vector3.right,10.54f,.58f);
        Row(new(19.2f,0,-28.725f),Vector3.forward,1.15f,.47f);
        Leaves("House hedge",near,far,Surface("OplooFoliageHedge"));
    }
}
