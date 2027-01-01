using System.Collections.Generic;
using UnityEngine;

// The graves beside the church. The baked scene has a flat stone block for each grave with a lump
// of soil on top. Here every bed gets a stone edge with a slab, soil or flowers inside, and the
// five large crosses are cut from bevelled stone. Collision stays as it was.
public sealed partial class WatchView
{
    static readonly Color[] graveStone={new(.60f,.58f,.53f),new(.42f,.43f,.44f),new(.66f,.60f,.52f)};
    const float BedTop=.46f,PlinthTop=.38f,CrossRow=164;
    static float CrossAt(int i)=>69+i*3.1f;

    // Collapses the soil, tufts and crosses in place, like ChurchExterior.Strip.
    internal static bool StripGraves(string batch,Vector3[] points,int[] triangles,int count)
    {
        if(batch is not ("Soil" or "Limestone" or "OplooFoliageGrass")) return false;
        bool any=false;
        for(int i=0;i<count;i+=3)
        {
            Vector3 a=points[triangles[i]],b=points[triangles[i+1]],c=points[triangles[i+2]],q=(a+b+c)/3;
            if(q.x<66 || q.x>84 || q.z<145 || q.z>166 || q.y<.17f || q.y>1.7f) continue;
            // Tufts that grow from the lawn between the graves stay.
            if(batch=="OplooFoliageGrass" && Mathf.Min(a.y,b.y,c.y)<.2f) continue;
            if(batch=="Limestone")
            {
                int near=Mathf.Clamp(Mathf.RoundToInt((q.x-CrossAt(0))/3.1f),0,4);
                if(Mathf.Abs(q.x-CrossAt(near))>.12f || Mathf.Abs(q.z-CrossRow)>.45f) continue;
            }
            triangles[i+1]=triangles[i+2]=triangles[i];
            any=true;
        }
        return any;
    }

    // The uprights around each plaque were set by its height, so they stood across the name.
    internal static bool WidenPlaques(string batch,Vector3[] points,int[] triangles)
    {
        if(batch!="Limestone") return false;
        var done=new HashSet<int>();
        for(int i=0;i<triangles.Length;i+=3)
        {
            Vector3 a=points[triangles[i]],b=points[triangles[i+1]],c=points[triangles[i+2]],q=(a+b+c)/3;
            if(q.x<68.5f || q.x>81.5f || q.y<.68f || q.y>1.14f || done.Contains(triangles[i])) continue;
            int row=Mathf.RoundToInt((q.x-69.68f)/2.62f);
            if(row<0 || row>4 || Mathf.Abs(q.x-69.68f-row*2.62f)>.12f) continue;
            float along=(q.z-147+row*.15f)/1.7f;
            int stone=Mathf.RoundToInt(along);
            float side=(along-stone)*1.7f;
            if(stone<0 || stone>6 || Mathf.Abs(side)<.13f || Mathf.Abs(side)>.215f) continue;
            if(Mathf.Max(a.z,b.z,c.z)-Mathf.Min(a.z,b.z,c.z)>.06f || Mathf.Max(a.x,b.x,c.x)-Mathf.Min(a.x,b.x,c.x)>.07f) continue;
            for(int j=0;j<3;j++)
                if(done.Add(triangles[i+j])) points[triangles[i+j]].z+=.095f*Mathf.Sign(side);
        }
        return done.Count>0;
    }
    // The longest names ran past the edge of their plaque.
    internal static void FitNames(Transform names)
    {
        foreach(var label in names.GetComponentsInChildren<TextMesh>(true))
        {
            var lines=label.text.Split('\n');
            int gap=lines[0].IndexOf(' ');
            if(lines.Length!=2 || lines[0].Length<13 || gap<0) continue;
            label.text=lines[0].Substring(0,gap)+"\n"+lines[0].Substring(gap+1)+"\n"+lines[1];
            label.characterSize*=.86f;
        }
    }

    // Ground that swells towards the middle of a rectangular bed.
    sealed class Mounds
    {
        readonly List<Vector3> points=new(),normals=new();
        readonly List<Vector2> uv=new();
        readonly List<int> indices=new();
        const int Long=14,Wide=8;

        public static float Height(float u,float v,float rise,float seed)
        {
            float swell=(1-u*u*u*u)*(1-v*v*v*v);
            return rise*swell*(.6f+.8f*Mathf.PerlinNoise(seed+u*2.2f,seed*.7f+v*1.6f));
        }
        public void Add(Vector3 centre,float length,float width,float rise,float seed)
        {
            int start=points.Count;
            const float e=.02f;
            for(int i=0;i<=Long;i++)
            for(int j=0;j<=Wide;j++)
            {
                float u=2f*i/Long-1,v=2f*j/Wide-1;
                var p=centre+new Vector3(u*length*.5f,Height(u,v,rise,seed),v*width*.5f);
                float dx=(Height(u+e,v,rise,seed)-Height(u-e,v,rise,seed))/(e*length);
                float dz=(Height(u,v+e,rise,seed)-Height(u,v-e,rise,seed))/(e*width);
                points.Add(p);
                normals.Add(new Vector3(-dx,1,-dz).normalized);
                uv.Add(new(p.x,p.z));
                if(i==Long || j==Wide) continue;
                int a=start+i*(Wide+1)+j,b=a+Wide+1;
                indices.AddRange(new[]{a,a+1,b+1,a,b+1,b});
            }
        }
        public void Attach(Transform parent,string name,Material finish)
        {
            var mesh=new Mesh{name=name};
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            var node=Group(parent,name,Vector3.zero);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            node.gameObject.AddComponent<MeshRenderer>().sharedMaterial=finish;
        }
    }

    // A stone cross in the plane of y and z, with arms that widen towards the ends.
    static void StoneCross(HouseMesh stone,Vector3 foot,Quaternion lean)
    {
        const float cut=.018f,half=.085f,neck=.075f,end=.105f,arm=.41f,centre=.60f,top=.96f;
        var x=lean*Vector3.right;
        // Around the outline, starting right of the foot. The middle of the arms is the origin.
        var outline=new Vector2[]{new(neck*1.25f,-centre),new(neck,-neck),new(arm,-end),new(arm,end),new(neck,neck),new(end,top-centre),
            new(-end,top-centre),new(-neck,neck),new(-arm,end),new(-arm,-end),new(-neck,-neck),new(-neck*1.25f,-centre)};
        Vector3 At(int i,float depth,float inset)
        {
            var q=outline[i%12];
            float z=q.x-Mathf.Sign(q.x)*inset,y=q.y-(q.y>-centre+.01f?Mathf.Sign(q.y)*inset:0);
            return foot+lean*new Vector3(depth,y+centre,z);
        }
        foreach(int s in new[]{-1,1})
        {
            Vector3 P(int i)=>At(i,s*half,cut);
            stone.Face(P(0),P(1),P(10),P(11),x*s);
            stone.Face(P(1),P(2),P(3),P(4),x*s);
            stone.Face(P(4),P(5),P(6),P(7),x*s);
            stone.Face(P(7),P(8),P(9),P(10),x*s);
            stone.Face(P(1),P(4),P(7),P(10),x*s);
        }
        // Every side goes around with the outline, and slopes back to the two faces.
        for(int i=0;i<11;i++)
        {
            var along=outline[i+1]-outline[i];
            var n=lean*new Vector3(0,-along.x,along.y);
            float d=half-cut;
            stone.Face(At(i,-d,0),At(i+1,-d,0),At(i+1,d,0),At(i,d,0),n);
            foreach(int s in new[]{-1,1})
                stone.Face(At(i,s*d,0),At(i+1,s*d,0),At(i+1,s*half,cut),At(i,s*half,cut),n.normalized+x*s);
        }
    }

    // A block with its upper edges cut off at an angle.
    static void CutBlock(HouseMesh stone,Vector3 bottom,float length,float height,float width,float cut)
    {
        Vector3 At(int i,float y,float inset)=>bottom+new Vector3((i==0||i==3?-1:1)*(length*.5f-inset),y,(i<2?-1:1)*(width*.5f-inset));
        for(int i=0;i<4;i++)
        {
            int j=(i+1)%4;
            var n=i==0?Vector3.back:i==1?Vector3.right:i==2?Vector3.forward:Vector3.left;
            stone.Face(At(i,0,0),At(j,0,0),At(j,height-cut,0),At(i,height-cut,0),n);
            stone.Face(At(i,height-cut,0),At(j,height-cut,0),At(j,height,cut),At(i,height,cut),n+Vector3.up);
        }
        stone.Face(At(0,height,cut),At(1,height,cut),At(2,height,cut),At(3,height,cut),Vector3.up);
    }

    // `yard` moves along with the northern part of the village.
    void BuildChurchyard(Transform detail,Transform yard)
    {
        Material Surface(string name)=>detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
        // The small garden between the baptistery, the statue and the bus platform.
        // Coordinates are in the survey frame. The parent follows the north village.
        var borders=new HouseVerge.Batch();
        var yew=new HouseVerge.Batch();
        var rails=new HouseMesh();
        var gardenRandom=new System.Random(812);
        float Pick()=>(float)gardenRandom.NextDouble();
        void Shrub(float x,float z,float r,float height)
        {
            var batch=height>2?yew:borders;
            for(int i=0;i<180*height;i++)
            {
                float a=Pick()*Mathf.PI*2,t=Pick();
                var n=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var p=new Vector3(x,height*(.14f+.84f*t),z)+n*r*(.84f+.21f*Pick())*(1-t*t*.86f);
                batch.Clip(p,(n+Vector3.up*t).normalized,.19f+.08f*Pick(),gardenRandom);
            }
        }
        for(int i=0;i<12;i++)
            Shrub(23.13f+.27f*Mathf.Sin(i*2),151.25f+i*.86f,.63f,.73f+Pick()*.62f);
        for(int i=0;i<6;i++) Shrub(24.2f+i*.7f,161.4f,.55f,.81f);
        Shrub(32.4f,157.12f,1.14f,4.92f);
        Shrub(33.81f,158.32f,.92f,4.17f);
        Shrub(25.28f,145.78f,.8f,.86f);
        for(int i=0;i<=42;i++)
        {
            var p=new Vector3(22.24f,.1f,151+i*.24f);
            float h=i%7==0?1.12f:.91f;
            rails.Tube(p,p+Vector3.up*h,.019f,.019f,5);
            rails.Tube(p+Vector3.up*h,p+Vector3.up*(h+.105f),.041f,.005f,5);
        }
        foreach(float y in new[]{.21f,.89f}) rails.Box(new(22.24f,y,156.04f),new(.042f,.047f,10.12f));
        rails.Attach(yard,"Church garden railings",Surface("Graphite"));
        var foliage=Surface("OplooFoliageHedge");
        borders.Attach(yard,"Church shrubs",HouseVerge.LeafMaterial(foliage,3,new(.78f,1,.65f)));
        yew.Attach(yard,"Church yews",HouseVerge.LeafMaterial(foliage,3,new(1.09f,1.2f,.64f)));
        var random=new System.Random(1702);
        float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        var stones=new HouseMesh[graveStone.Length];
        for(int i=0;i<stones.Length;i++) stones[i]=new HouseMesh();
        var soil=new Mounds();
        var gravel=new Mounds();
        var grass=new HouseVerge.Batch();
        var flowerNames=new[]{"OplooFlowersIvory","OplooFlowersAmber","OplooFlowersRug"};
        var flowers=new HouseVerge.Batch[flowerNames.Length];
        for(int i=0;i<flowers.Length;i++) flowers[i]=new HouseVerge.Batch();

        void Tuft(HouseVerge.Batch cards,Vector3 p,float size)
        {
            float turn=Range(0,3.14f);
            for(int j=0;j<3;j++)
            {
                float a=turn+j*1.047f;
                cards.Card(p+Vector3.up*(size*.42f),new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(size*.5f),Vector3.up*(size*.5f),Vector3.up);
            }
        }
        // A low stone edge around a bed of the given size, open where `head` says a headstone stands.
        void Edge(HouseMesh stone,Vector3 top,float length,float width,bool head)
        {
            const float w=.09f,h=.075f;
            foreach(int s in new[]{-1,1}) CutBlock(stone,top+Vector3.forward*(s*(width-w)*.5f),length,h,w,.014f);
            CutBlock(stone,top+Vector3.left*((length-w)*.5f),w,h,width-2*w,.014f);
            if(!head) CutBlock(stone,top+Vector3.right*((length-w)*.5f),w,h,width-2*w,.014f);
        }

        for(int row=0;row<5;row++)
        for(int j=0;j<7;j++)
        {
            int index=row*7+j,kind=index*11%7;
            var stone=stones[index*5%stones.Length];
            var bed=new Vector3(69+row*2.62f-.15f,BedTop-.004f,147+j*1.7f-row*.15f);
            Edge(stone,bed,1.56f,.82f,true);
            var inside=bed+new Vector3(.045f,.004f,0);
            if(kind<2)
            {
                // A closed grave with a slab that has sunk a little to one side.
                CutBlock(stones[(index+1)%stones.Length],inside+Vector3.right*Range(-.02f,.02f),1.36f,Range(.085f,.12f),.6f,.022f);
                continue;
            }
            float rise=kind==2?.045f:.1f;
            (kind==2?gravel:soil).Add(inside,1.47f,.64f,rise,index*3.7f+1);
            int plants=kind==2?2:kind<5?9:5;
            for(int k=0;k<plants;k++)
            {
                float u=Range(-.85f,.85f),v=Range(-.75f,.75f);
                var p=inside+new Vector3(u*.735f,Mounds.Height(u,v,rise,index*3.7f+1)-.01f,v*.32f);
                if(kind>=5 || k%3!=0) Tuft(grass,p,Range(.1f,.2f));
                else Tuft(flowers[index%flowers.Length],p,Range(.2f,.28f));
            }
        }
        for(int i=0;i<5;i++)
        {
            var p=new Vector3(CrossAt(i),PlinthTop-.004f,CrossRow);
            var stone=stones[i%stones.Length];
            Edge(stone,p,1.48f,.84f,false);
            soil.Add(p+Vector3.up*.004f,1.32f,.68f,.08f,i*5.3f+40);
            CutBlock(stone,p,.44f,.15f,.5f,.03f);
            CutBlock(stone,p+Vector3.up*.15f,.3f,.1f,.34f,.03f);
            StoneCross(stone,p+Vector3.up*.24f,Quaternion.Euler(Range(-1.6f,1.6f),0,Range(-1.6f,1.6f)));
            for(int k=0;k<10;k++)
            {
                float u=(k%2==0?-1:1)*Range(.4f,.86f),v=Range(-.78f,.78f);
                Tuft(k==0?flowers[i%flowers.Length]:grass,
                    p+new Vector3(u*.66f,Mounds.Height(u,v,.08f,i*5.3f+40),v*.34f),k==0?.26f:Range(.1f,.2f));
            }
        }

        for(int i=0;i<stones.Length;i++) stones[i].Attach(yard,"Grave stone",Tint(Surface("Limestone"),graveStone[i]));
        soil.Attach(yard,"Grave soil",Surface("Soil"));
        gravel.Attach(yard,"Grave gravel",Tint(Surface("Soil"),new Color(.80f,.79f,.75f)));
        grass.Attach(yard,"Grave grass",Surface("OplooFoliageGrass"));
        for(int i=0;i<flowers.Length;i++)
            if(detail.Find(flowerNames[i])) flowers[i].Attach(yard,"Grave flowers",Surface(flowerNames[i]));
    }
}
