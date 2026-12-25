using UnityEngine;
using System.Collections.Generic;

public sealed partial class WatchView
{
    readonly List<Light> signals=new();
    static void FloodSurface(Transform parent,string name,Vector2[] outline,float height,Material material)
    {
        var surface=Group(parent,name,Vector3.zero).gameObject;
        surface.AddComponent<MeshFilter>().sharedMesh=VillageBoundary.Surface(outline,height);
        surface.AddComponent<MeshRenderer>().sharedMaterial=material;
    }
    void Cordons(Material metal,Material amber,Material warning,Material sack,Material water)
    {
        var anchor=Group(root,"Oploo • evacuation perimeter",Vector3.zero);
        var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);
        var mesh=cube.GetComponent<MeshFilter>().sharedMesh;
        cube.SetActive(false);
        Object.Destroy(cube);
        var batches=new Dictionary<Material,List<CombineInstance>>();
        void Part(Material mat,Vector3 centre,Vector3 size,Quaternion rotation)
        {
            if(!batches.TryGetValue(mat,out var parts)) batches[mat]=parts=new();
            parts.Add(new CombineInstance{mesh=mesh,transform=Matrix4x4.TRS(centre,rotation,size)});
        }
        // Reuse the sculpted sacks and their local UVs throughout the flood wall.
        var bags=new[]{BagMesh(0),BagMesh(1),BagMesh(2)};
        var burlap=Resources.Load<Shader>("OplooBurlap");
        if(burlap!=null)
        {
            sack.shader=burlap;
            sack.SetFloat("_Wet",.8f);
            sack.SetTexture("_Clouds",LookClouds());
        }
        // Concrete traffic barriers with round posts and wire mesh on top.
        HouseMesh concrete=new(),stripes=new(),posts=new(),lamps=new();
        // Half the thickness of a barrier at each height.
        var profile=new (float y,float z)[]{(0,.255f),(.10f,.255f),(.34f,.15f),(.885f,.105f),(.915f,.08f)};
        void Barrier(Vector3 at,Quaternion turn,float length)
        {
            Vector3 along=turn*Vector3.right*(length*.5f),side=turn*Vector3.forward;
            foreach(float s in new[]{-1f,1f})
            {
                for(int k=1;k<profile.Length;k++)
                {
                    Vector3 low=at+Vector3.up*profile[k-1].y+side*(s*profile[k-1].z),high=at+Vector3.up*profile[k].y+side*(s*profile[k].z);
                    concrete.Face(low-along,low+along,high+along,high-along,side*s);
                    Vector3 lowBack=low-side*(2*s*profile[k-1].z),highBack=high-side*(2*s*profile[k].z);
                    concrete.Face(low+along*s,lowBack+along*s,highBack+along*s,high+along*s,along*s);
                }
                // Reflective stripes, painted on the upright part.
                for(int j=-1;j<=1;j++)
                {
                    Vector3 Paint(float x,float y)=>at+along*(2*(x+.16f*(y-.62f)/.4f)/length)+Vector3.up*y
                        +side*(s*(Mathf.Lerp(.15f,.105f,(y-.34f)/.545f)+.003f));
                    stripes.Face(Paint(j*.38f-.07f,.42f),Paint(j*.38f+.07f,.42f),Paint(j*.38f+.07f,.82f),Paint(j*.38f-.07f,.82f),side*s);
                }
            }
            var top=at+Vector3.up*.915f;
            concrete.Face(top-along-side*.08f,top+along-side*.08f,top+along+side*.08f,top-along+side*.08f,Vector3.up);
        }
        var floodBags=new List<CombineInstance>();
        batches[sack]=floodBags;
        float nextSignal=0;
        void Fence(float x,float z,float endX,float endZ,bool flood=false)
        {
            Vector3 a=new(x,0,z),v=new Vector3(endX,0,endZ)-a;
            var q=Quaternion.LookRotation(Vector3.Cross(v,Vector3.up));
            int count=Mathf.CeilToInt(v.magnitude/3.6f);
            float w=v.magnitude/count;
            var wall=Group(anchor,"Cordon",a+v*.5f);
            wall.rotation=q;
            wall.gameObject.layer=3;
            var block=wall.gameObject.AddComponent<BoxCollider>();
            block.size=new(v.magnitude+.06f,4,.46f);
            block.center=Vector3.up*2;
            for(int i=0;i<count;i++)
            {
                var p=a+v*((i+.5f)/count);
                void Piece(Material m,float dx,float h,float width,float height,float depth,float tilt=0)
                    =>Part(m,p+q*new Vector3(dx,h,0),new(width,height,depth),q*Quaternion.Euler(0,0,tilt));
                if(flood)
                {
                    int row=Mathf.Max(1,Mathf.RoundToInt(w/.6f));
                    for(int k=0;k<4;k++)
                    for(int j=0;j<row;j++)
                    {
                        float phase=i*7+j*3+k;
                        var at=p+q*new Vector3(((j+.5f)/row-.5f)*w+(k%2)*.14f,.115f+.2f*k,.035f*Mathf.Sin(phase));
                        var turn=q*Quaternion.Euler(4*Mathf.Sin(phase),8*Mathf.Cos(phase),2*Mathf.Sin(3*phase));
                        floodBags.Add(new CombineInstance{mesh=bags[(i+j+k)%3],
                            transform=Matrix4x4.TRS(at,turn,new Vector3(w/(row*.585f),1,1.35f-.09f*k))});
                    }
                }
                else
                {
                    Barrier(p,q,w-.03f);
                    Vector3 Bar(float dx,float h)=>p+q*new Vector3(dx,h,0);
                    posts.Tube(Bar(-w*.5f,0),Bar(-w*.5f,2.58f),.042f,.042f);
                    posts.Tube(Bar(-w*.5f,2.58f),Bar(-w*.5f,2.64f),.052f,.02f);
                    bool damaged=Mathf.Sin(p.x*3.47f+p.z*1.35f)>.7f;
                    if(damaged)
                    {
                        for(int s=-1;s<=1;s+=2) posts.Tube(Bar(s*w*.5f,2.46f),Bar(0,2.15f),.024f,.024f);
                    }
                    else posts.Tube(Bar(-w*.5f,2.46f),Bar(w*.5f,2.46f),.024f,.024f);
                    posts.Tube(Bar(-w*.5f,.91f),Bar(-w*.5f,.97f),.085f,.06f);
                    float diagonal=Mathf.Sqrt(w*w+1.5f*1.5f);
                    Piece(metal,0,1.69f,diagonal,.044f,.054f,(i%2==0?1:-1)*Mathf.Atan2(1.5f,w)*Mathf.Rad2Deg);
                    for(int j=1;j<=6;j++) Piece(metal,0,.91f+j*.225f,w,.018f,.018f);
                    for(int j=1;j<14;j++)
                    {
                        float bend=damaged?1-Mathf.Abs(j-7)/7f:0;
                        Piece(metal,(j/14f-.5f)*w,1.69f-.155f*bend,.018f,1.55f-.31f*bend,.018f,bend*8);
                    }
                }
                nextSignal-=w;
                if(nextSignal>0) continue;
                nextSignal+=14;

                float high=flood?1.32f:2.68f;
                // A warning lamp: a round lens in a steel collar.
                var foot=p+Vector3.up*high;
                posts.Tube(p,foot-Vector3.up*.08f,.05f,.05f);
                posts.Tube(foot-Vector3.up*.10f,foot-Vector3.up*.05f,.095f,.095f,12);
                lamps.Tube(foot-Vector3.up*.05f,foot+Vector3.up*.06f,.08f,.075f,12);
                lamps.Tube(foot+Vector3.up*.06f,foot+Vector3.up*.11f,.075f,.035f,12);
                var beacon=Group(anchor,"Warning",p+Vector3.up*high).gameObject.AddComponent<Light>();
                beacon.range=5;
                beacon.color=new Color(1,.17f,.028f);
                beacon.shadows=LightShadows.None;
                signals.Add(beacon);
            }
        }
        void Trace(Vector2[] outline,bool flood)
        {
            for(int i=1;i<outline.Length;i++)
            {
                var a=outline[i-1];var b=outline[i];
                // The gate to the Watermolen.
                if(a.y==VillageBoundary.Weir && b.y==a.y) continue;
                Fence(a.x,a.y,b.x,b.y,flood);
            }
        }
        Trace(VillageBoundary.Bank,true);
        Trace(VillageBoundary.Meadow,true);
        Trace(VillageBoundary.Street,false);
        Fence(-3,-37.4f,-1,-37.4f);
        Fence(3,-37.4f,4,-37.4f);
        Fence(-3,-12.6f,-1,-12.6f);
        Fence(3,-12.6f,7,-12.6f);
        var kerb=GameObject.Find("Village street detail/Kerb").GetComponent<Renderer>().sharedMaterial;
        void Bake()
        {
            concrete.Attach(anchor,"Concrete barriers",kerb);
            stripes.Attach(anchor,"Barrier stripes",warning);
            posts.Attach(anchor,"Barrier posts",metal);
            lamps.Attach(anchor,"Warning lamps",amber);
            foreach(var pair in batches)
            {
                if(pair.Value.Count==0) continue;
                var t=Group(anchor,pair.Key.name,Vector3.zero);
                var result=new Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
                result.CombineMeshes(pair.Value.ToArray());
                t.gameObject.AddComponent<MeshFilter>().sharedMesh=result;
                t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=pair.Key;
            }
        }
        Bake();
        FloodLook(water);
        var outside=VillageBoundary.Shore();
        outside.AddRange(new Vector2[]{new(6,-40),new(8,-53),new(51,-57),
            new(51,-175),new(-79,-175),new(-79,-38),new(-12,-38)});
        FloodSurface(anchor,"Floodplain",outside.ToArray(),.29f,water);
        foreach(var bag in bags) Object.Destroy(bag);
        // The same barriers close off the areas for matches between players.
        closures=new GameObject[NightWatch.GroundCount];
        var timber=Finish(new Color(.50f,.40f,.27f),"Timber");
        for(int k=1;k<closures.Length;k++)
        {
            anchor=Group(root,"Match area "+k,Vector3.zero);
            batches=new();
            concrete=new();stripes=new();posts=new();lamps=new();
            nextSignal=0;
            foreach(var (a,b) in NightWatch.ArenaOf((NightWatch.Battleground)k).Closures) Fence(a.x,a.y,b.x,b.y);
            if(batches.Count>0) Bake();
            foreach(var (a,b) in NightWatch.ArenaOf((NightWatch.Battleground)k).Boards) Hoarding(anchor,a,b,timber,metal);
            closures[k]=anchor.gameObject;
            closures[k].SetActive(false);
        }
    }
    // Builders' boards on a steel frame, just higher than a player.
    static void Hoarding(Transform parent,Vector2 from,Vector2 to,Material timber,Material metal)
    {
        const float High=2.1f,Plank=.2f;
        Vector3 a=new(from.x,0,from.y),v=new Vector3(to.x,0,to.y)-a,along=v.normalized,side=Vector3.Cross(along,Vector3.up);
        var wall=Group(parent,"Hoarding",a+v*.5f);
        wall.rotation=Quaternion.LookRotation(side);
        var block=wall.gameObject.AddComponent<BoxCollider>();
        block.size=new(v.magnitude,High,.16f);
        block.center=Vector3.up*High*.5f;
        HouseMesh planks=new(),frame=new();
        int count=Mathf.RoundToInt(v.magnitude/Plank);
        float w=v.magnitude/count;
        for(int i=0;i<count;i++)
        {
            // Hand-cut boards never line up exactly.
            float top=High-.045f*Mathf.Abs(Mathf.Sin(i*2.7f+from.x));
            planks.Box(a+along*((i+.5f)*w)+Vector3.up*top*.5f+side*(.006f*Mathf.Sin(i*4.1f)),along*(w-.012f),Vector3.up*(top-.06f),side*.03f);
        }
        foreach(float s in new[]{-1f,1f})
        foreach(float y in new[]{.35f,1.75f})
            planks.Box(a+v*.5f+Vector3.up*y+side*(s*.036f),along*v.magnitude,Vector3.up*.1f,side*.04f);
        int posts=Mathf.Max(2,Mathf.CeilToInt(v.magnitude/2.2f)+1);
        for(int i=0;i<posts;i++)
        {
            var foot=a+v*Mathf.Lerp(.02f,.98f,i/(posts-1f));
            foreach(float s in new[]{-1f,1f}) frame.Tube(foot+side*(s*.075f),foot+side*(s*.075f)+Vector3.up*(High+.03f),.022f,.022f);
        }
        planks.Attach(parent,"Boards",timber);
        frame.Attach(parent,"Board frame",metal);
    }
    GameObject[] closures;
    // Before the ground is measured for places to come back, and off again before the next game.
    internal void ShowClosures(NightWatch.Battleground ground)
    {
        if(closures==null) return;
        for(int k=1;k<closures.Length;k++) closures[k].SetActive((int)ground==k);
    }
}
