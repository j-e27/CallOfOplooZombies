using UnityEngine;
using System.Collections.Generic;

public sealed partial class WatchView
{
    readonly List<Light> signals=new();
    // Well above the pavements, which lie at .10 m. A thinner film of water broke up into specks there.
    const float FloodLevel=.135f;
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
        var halos=new LampHalos();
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
        // A warning lamp: a round lens in a steel collar.
        void Lamp(Vector3 p,float high,bool pole=true)
        {
            var foot=p+Vector3.up*high;
            if(pole) posts.Tube(p,foot-Vector3.up*.08f,.05f,.05f);
            posts.Tube(foot-Vector3.up*.10f,foot-Vector3.up*.05f,.095f,.095f,12);
            lamps.Tube(foot-Vector3.up*.05f,foot+Vector3.up*.06f,.08f,.075f,12);
            lamps.Tube(foot+Vector3.up*.06f,foot+Vector3.up*.11f,.075f,.035f,12);
            var beacon=Group(anchor,"Warning",foot).gameObject.AddComponent<Light>();
            beacon.range=5;
            beacon.color=new Color(1,.17f,.028f);
            beacon.shadows=LightShadows.None;
            halos.Add(foot+Vector3.up*.02f,signals.Count,Blinks(signals.Count));
            signals.Add(beacon);
        }
        // Stops players all the way up, whatever it looks like. Zombies keep their distance by themselves.
        Transform Line(Vector3 a,Vector3 v)
        {
            var wall=Group(anchor,"Cordon",a+v*.5f);
            wall.rotation=Quaternion.LookRotation(Vector3.Cross(v,Vector3.up));
            wall.gameObject.layer=3;
            var block=wall.gameObject.AddComponent<BoxCollider>();
            block.size=new(v.magnitude+.06f,4,.46f);
            block.center=Vector3.up*2;
            return wall;
        }
        var pool=new EdgePool();
        void Boundary(int i)
        {
            Vector2 from=VillageBoundary.Street[i],to=VillageBoundary.Street[i+1];
            var edge=StreetEdges[i];
            if(edge==Edge.Mesh){Fence(from.x,from.y,to.x,to.y);return;}
            Vector3 a=new(from.x,0,from.y),v=new Vector3(to.x,0,to.y)-a;
            float length=v.magnitude;
            var wall=Line(a,v);
            float solid=Solid(edge);
            if(solid>0)
            {
                // Bullets and sight stop here too. Thin enough to leave the walking grid as it is.
                var cover=Group(wall,"Cover",Vector3.up*solid*.5f).gameObject.AddComponent<BoxCollider>();
                cover.size=new(length,solid,.34f);
            }
            // The players walk on the right of the line.
            var frame=Group(wall,"Look",Vector3.zero);
            frame.rotation=Quaternion.LookRotation(Vector3.Cross(Vector3.up,v));
            frame.position=a+v;
            BuildEdge(edge,frame,length,i,i+1==StreetEdges.Length || StreetEdges[i+1]!=edge,pool);
            nextSignal-=length;
            if(nextSignal>0) return;
            nextSignal+=14;
            // On the pillar where this stretch begins, or on a pole behind a hedge or bales.
            bool pole=edge is Edge.Hedge or Edge.Farm;
            Lamp(a+(pole?frame.forward*-.34f+v*.3f:Vector3.zero),LampHeight(edge),pole);
        }
        void Fence(float x,float z,float endX,float endZ,bool flood=false)
        {
            Vector3 a=new(x,0,z),v=new Vector3(endX,0,endZ)-a;
            var q=Quaternion.LookRotation(Vector3.Cross(v,Vector3.up));
            int count=Mathf.CeilToInt(v.magnitude/3.6f);
            float w=v.magnitude/count;
            Line(a,v);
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
                        var at=p+q*new Vector3(((j+.5f)/row-.5f)*w+(k%2)*.28f,.115f+.2f*k,.035f*Mathf.Sin(phase));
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
                Lamp(p,flood?1.32f:2.68f);
            }
        }
        void Trace(Vector2[] outline)
        {
            for(int i=1;i<outline.Length;i++)
            {
                var a=outline[i-1];var b=outline[i];
                // Leave both the Watermolen gate and the through road open.
                if(a.y==VillageBoundary.Weir && b.y==a.y || outline==VillageBoundary.Bank && (a==VillageBoundary.West[0] || a==new Vector2(-35,-71) || b==VillageBoundary.East[0])) continue;
                Fence(a.x,a.y,b.x,b.y,true);
            }
        }
        Trace(VillageBoundary.Bank);
        Trace(VillageBoundary.Meadow);
        foreach(var side in new[]{VillageBoundary.West,VillageBoundary.East})
        for(int i=1;i<side.Length;i++)
        {
            var a=side[i-1];var b=side[i];
            Fence(a.x,a.y,b.x,b.y,side==VillageBoundary.West || i<=2);
        }
        var ivy=EdgeFinishes().hedge[0];
        for(int i=0;i<StreetEdges.Length;i++)
        {
            if(i>0 && i%EdgesTogether==0){pool.Attach(anchor,ivy);pool=new();}
            Boundary(i);
        }
        pool.Attach(anchor,ivy);
        pool=new();
        Fence(-3,-37.4f,-1,-37.4f);
        Fence(3,-37.4f,4,-37.4f);
        // Low walls with spears beside the gate of the north road, up to its brick piers.
        foreach(var (x0,x1,pier) in new[]{(-3f,-1f,-1.5f),(3f,7f,3.5f)})
        {
            var wing=Line(new(x0,0,-12.6f),Vector3.right*(x1-x0));
            var frame=Group(wing,"Look",Vector3.zero);
            frame.SetPositionAndRotation(new(pier,0,-12.6f),Quaternion.Euler(0,x0<0?180:0,0));
            BuildEdge(Edge.Railing,frame,x0<0?pier-x0:x1-pier,3,false,pool);
        }
        pool.Attach(anchor,ivy);
        var kerb=GameObject.Find("Village street detail/Kerb").GetComponent<Renderer>().sharedMaterial;
        void Bake()
        {
            concrete.Attach(anchor,"Concrete barriers",kerb);
            stripes.Attach(anchor,"Barrier stripes",warning);
            posts.Attach(anchor,"Barrier posts",metal);
            lamps.Attach(anchor,"Warning lamps",amber);
            halos.Attach(anchor);
            halos=new();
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
        var west=outside.GetRange(0,outside.IndexOf(VillageBoundary.West[0])+1);
        outside.RemoveRange(0,outside.IndexOf(VillageBoundary.East[0]));
        west.AddRange(new Vector2[]{VillageBoundary.West[1],new(-79,-78.5f),new(-79,-38),new(-12,-38)});
        FloodSurface(anchor,"West floodplain",west.ToArray(),FloodLevel,water);
        outside.AddRange(new Vector2[]{new(6,-40),new(8,-53),new(51,-57),new(51,-175),new(-26,-175),
            VillageBoundary.East[2],VillageBoundary.East[1]});
        foreach(var outline in Wading.SquarePools) FloodSurface(anchor,"Square water",outline,.19f,water);
        FloodSurface(anchor,"Floodplain",outside.ToArray(),FloodLevel,water);
        Dike(anchor);
        foreach(var bag in bags) Object.Destroy(bag);
        // The same barriers close off the areas for matches between players.
        closures=new GameObject[NightWatch.GroundCount];
        for(int k=1;k<closures.Length;k++)
        {
            anchor=Group(root,"Match area "+k,Vector3.zero);
            batches=new();
            concrete=new();stripes=new();posts=new();lamps=new();
            nextSignal=0;
            foreach(var (a,b) in NightWatch.ArenaOf((NightWatch.Battleground)k).Closures) Fence(a.x,a.y,b.x,b.y);
            if(batches.Count>0) Bake();
            int board=0;
            foreach(var (a,b) in NightWatch.ArenaOf((NightWatch.Battleground)k).Boards) Hoarding(anchor,a,b,k+board++,metal);
            closures[k]=anchor.gameObject;
            closures[k].SetActive(false);
        }
    }
    // Boards on a steel frame, just higher than a player.
    void Hoarding(Transform parent,Vector2 from,Vector2 to,int kind,Material metal)
    {
        const float High=2.1f;
        Vector3 a=new(from.x,0,from.y),v=new Vector3(to.x,0,to.y)-a;
        var wall=Group(parent,"Hoarding",a+v*.5f);
        wall.rotation=Quaternion.LookRotation(Vector3.Cross(v,Vector3.up));
        var block=wall.gameObject.AddComponent<BoxCollider>();
        block.size=new(v.magnitude,High,.16f);
        block.center=Vector3.up*High*.5f;
        BuildHoarding(wall,v.magnitude,High,kind,metal);
    }
    GameObject[] closures;
    // Before the ground is measured for places to come back, and off again before the next game.
    internal void ShowClosures(NightWatch.Battleground ground)
    {
        if(closures==null) return;
        for(int k=1;k<closures.Length;k++) closures[k].SetActive((int)ground==k);
    }
}
