using System.Collections.Generic;
using UnityEngine;

// The water on the mill road and the banks that hold the water in.
public sealed partial class WatchView
{
    Material crossing;
    float drained;
    // Height of the water on the road, and how far it reaches past the outline of the deep part.
    const float CrossingLevel=.15f,DeepReach=.8f;

    // One sheet for the shallow and the deep part. It thins out towards its edge, so that it ends on the
    // road like a puddle. UV: how far from the edge, and how much of the deep part.
    void FloodCrossing(Material flood)
    {
        crossing=new Material(flood){name="Oploo crossing water"};
        crossing.SetFloat("_Shore",1);
        const float cell=.4f,west=-33,south=-75.2f,soft=.8f;
        const int wide=62,deep=60;
        var points=new List<Vector3>();
        var shore=new List<Vector2>();
        var reach=new float[wide*deep];
        for(int z=0;z<deep;z++)
        for(int x=0;x<wide;x++)
        {
            float px=west+x*cell,pz=south+z*cell;
            float shallow=Wading.Inward(VillageBoundary.Shallows,px,pz),cut=Wading.Inward(VillageBoundary.Deep,px,pz)+DeepReach;
            // The two parts flow into each other, and the edge wanders a little.
            float blend=Mathf.Clamp01(.5f+(shallow-cut)*.5f/soft);
            float d=Mathf.Lerp(cut,shallow,blend)+soft*blend*(1-blend)
                +.5f*(Mathf.PerlinNoise(px*.55f+40,pz*.55f+90)-.5f)+.22f*(Mathf.PerlinNoise(px*1.7f+40,pz*1.7f+90)-.5f);
            reach[z*wide+x]=d;
            points.Add(new(px,Mathf.Lerp(.012f,CrossingLevel,Mathf.SmoothStep(0,1,d/1.5f)),pz));
            shore.Add(new(Mathf.Clamp01(d/1.5f),Mathf.SmoothStep(0,1,(cut-.2f)/1.4f)));
        }
        var faces=new List<int>();
        for(int z=1;z<deep;z++)
        for(int x=1;x<wide;x++)
        {
            int c=z*wide+x,a=c-wide-1,b=c-wide,d=c-1;
            if(Mathf.Max(Mathf.Max(reach[a],reach[b]),Mathf.Max(reach[c],reach[d]))<=0) continue;
            faces.AddRange(new[]{a,d,c,a,c,b});
        }
        var mesh=new Mesh{name="Crossing water"};
        mesh.SetVertices(points);
        mesh.SetUVs(0,shore);
        mesh.SetTriangles(faces,0);
        mesh.RecalculateBounds();
        var sheet=Group(district,"Crossing water",Vector3.zero).gameObject;
        sheet.AddComponent<MeshFilter>().sharedMesh=mesh;
        var painter=sheet.AddComponent<MeshRenderer>();
        painter.sharedMaterial=crossing;
        painter.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // A rope with floats around the part that is too deep.
    void BuoyLine(Transform parent,Vector2[] outline,Material rope,Material floats)
    {
        HouseMesh line=new(),beads=new();
        for(int i=0;i<outline.Length;i++)
        {
            Vector2 a=outline[i],b=outline[(i+1)%outline.Length];
            int parts=Mathf.Max(1,Mathf.RoundToInt((b-a).magnitude/.9f));
            Vector3 At(float t){var p=Vector2.Lerp(a,b,t);return new(p.x,CrossingLevel+.03f,p.y);}
            for(int k=0;k<parts;k++)
            {
                Vector3 from=At(k/(float)parts),to=At((k+1f)/parts),way=(to-from).normalized;
                line.Tube(from,to,.014f,.014f,5);
                beads.Tube(from-way*.15f,from-way*.06f,.045f,.085f,10);
                beads.Tube(from-way*.06f,from+way*.06f,.085f,.085f,10);
                beads.Tube(from+way*.06f,from+way*.15f,.085f,.045f,10);
            }
        }
        line.Attach(parent,"Buoy rope",rope,false);
        beads.Attach(parent,"Buoys",floats,false);
    }

    void DrawCrossing(bool pumping,float dt)
    {
        // The pump needs a few seconds for it.
        drained=pumping?Mathf.MoveTowards(drained,1,dt/6):0;
        crossing.SetFloat("_Drop",Mathf.SmoothStep(0,1,drained));
    }

    // Versus and still captures start with the pump cycle complete.
    internal void SettleCrossing(){drained=1;DrawCrossing(true,0);}

    sealed partial class HouseMesh
    {
        internal void Corners(List<Vector3> list){foreach(int i in triangles) list.Add(vertices[i]);}
        // Share vertices along and across the slope for continuous lighting.
        public void Slope(Vector3[][] rows)
        {
            int width=rows[0].Length;
            foreach(var row in rows)
                foreach(var p in row)
                {
                    vertices.Add(p);
                    uv.Add(new Vector2(p.x,p.z)*.5f);
                }
            for(int i=1;i<rows.Length;i++)
                for(int k=1;k<width;k++)
                {
                    int a=(i-1)*width+k-1,b=a+1,c=b+width,d=a+width;
                    if(Vector3.Cross(vertices[b]-vertices[a],vertices[d]-vertices[a]).y<0) (b,d)=(d,b);
                    triangles.Add(a);triangles.Add(b);triangles.Add(c);
                    triangles.Add(a);triangles.Add(c);triangles.Add(d);
                }
        }
    }

    // A ridge of earth along a line, from the water on the left to dry ground on the right.
    // The profile gives metres to the right of the line and metres above the ground.
    static void Ridge(HouseMesh earth,IReadOnlyList<Vector2> line,bool ring,(float side,float high)[] profile,float step,float wander,System.Func<Vector2,float> size,bool smooth=false)
    {
        var path=new List<Vector2>();
        int spans=ring?line.Count:line.Count-1;
        for(int i=0;i<spans;i++)
        {
            Vector2 a=line[i],b=line[(i+1)%line.Count];
            int parts=Mathf.Max(1,Mathf.RoundToInt((b-a).magnitude/step));
            for(int k=0;k<parts;k++) path.Add(Vector2.Lerp(a,b,k/(float)parts));
        }
        if(!ring) path.Add(line[^1]);
        int count=path.Count;
        Vector2 Turned(int i)
        {
            Vector2 a=path[ring?(i+count-1)%count:Mathf.Max(0,i-1)],b=path[ring?(i+1)%count:Mathf.Min(count-1,i+1)];
            var way=(b-a).normalized;
            return new(way.y,-way.x);
        }
        var rows=new Vector3[count][];
        for(int i=0;i<count;i++)
        {
            var p=path[i];
            var side=Turned(i);
            float scale=size(p);
            // The whole cross-section meanders together, including the mud/turf seam.
            float bend=smooth?wander*(Mathf.PerlinNoise(p.x*.17f+17,p.y*.17f+63)-.5f):0;
            if(smooth) scale*=.96f+.08f*Mathf.PerlinNoise(p.x*.21f+7,p.y*.21f+31);
            rows[i]=new Vector3[profile.Length];
            for(int k=0;k<profile.Length;k++)
            {
                var (off,high)=profile[k];
                float drift=smooth?bend:wander*(Mathf.PerlinNoise(p.x*.43f+17+k*3.1f,p.y*.43f+63)-.5f);
                var q=p+side*(off+drift);
                float lump=smooth?high*scale:high>0?high*scale*(.82f+.36f*Mathf.PerlinNoise(q.x*.71f+7,q.y*.71f+31)):high;
                rows[i][k]=new(q.x,lump,q.y);
            }
        }
        if(smooth){earth.Slope(rows);return;}
        for(int i=0;i<(ring?count:count-1);i++)
        for(int k=1;k<profile.Length;k++)
        {
            var near=rows[i];var far=rows[(i+1)%count];
            earth.Face(near[k-1],near[k],far[k],far[k-1],Vector3.up);
        }
    }

    // Cuts the corners off a ring.
    static List<Vector2> Rounded(IReadOnlyList<Vector2> ring)
    {
        var smooth=new List<Vector2>();
        for(int i=0;i<ring.Count;i++)
        {
            Vector2 a=ring[i],b=ring[(i+1)%ring.Count];
            // Only near the corners, so that long shores stay where they are.
            float cut=Mathf.Min(.25f,.7f/Mathf.Max(.01f,(b-a).magnitude));
            smooth.Add(Vector2.Lerp(a,b,cut));smooth.Add(Vector2.Lerp(b,a,cut));
        }
        return smooth;
    }

    // The soil of the gardens, but grey and dark from the water.
    Material wetMud;
    Material WetMud()=>wetMud??=Tint(VillageSurface("Soil"),new Color(.50f,.51f,.54f));

    // The flood around the sandbags stands .105 m high. Where it stops, it stops against a dike.
    void Dike(Transform parent)
    {
        var detail=GameObject.Find("Village street detail").transform;
        Material Surface(string name)=>detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
        HouseMesh mud=new(),turf=new();
        // From the mill gate past the viskraam and all the way round to the other side of the gate.
        var edge=new Vector2[]{new(4.6f,-38.5f),new(6,-40),new(8,-53),new(51,-57),new(51,-175),new(-26,-175),VillageBoundary.East[2],VillageBoundary.West[1],new(-79,-78.5f),new(-79,-38),new(-12,-38),new(-6.2f,-37.75f)};
        System.Array.Reverse(edge);
        float Taper(Vector2 p)
        {
            if(p.x>=-47 && p.x<=-26 && p.y>=-85 && p.y<=-78.5f) return 0;
            return .375f*Mathf.SmoothStep(.05f,1,Mathf.Min((p-edge[0]).magnitude,(p-edge[^1]).magnitude)/4.5f);
        }
        // Keep the shoreline above the .105 m water and ease the dry side into
        // the village over five metres. Both strips use the same boundary row.
        Ridge(mud,edge,false,new[]{(-1.65f,-.03f),(-1.2f,.04f),(-.8f,.14f),(-.4f,.255f),
            (0f,.345f),(.28f,.373f)},.85f,.18f,Taper,true);
        Ridge(turf,edge,false,new[]{(.28f,.373f),(.6f,.389f),(.95f,.39f),(1.35f,.38f),
            (1.85f,.356f),(2.4f,.316f),(3f,.266f),(3.6f,.208f),(4.2f,.151f),
            (4.8f,.105f),(5.4f,.066f),(6f,.035f),(6.6f,.014f),(7.2f,.004f),(7.8f,-.006f)},.85f,.18f,Taper,true);
        mud.Attach(parent,"Dike mud",WetMud());
        turf.Attach(parent,"Dike turf",Surface("Grass"));
        Lawn.Dike.Clear();
        turf.Corners(Lawn.Dike);
        Lawn.DikeRoot=parent.gameObject;
        StreamBank(parent);
    }

    // Explore and matches between players get it as well.
    void StreamBank(Transform parent)
    {
        // A low bank along the stream, so that its water lies in a bed and not on the lawn.
        var bank=new HouseMesh();
        var shore=Rounded(Rounded(Wading.Stream));
        shore.Reverse();
        Ridge(bank,shore,true,new[]{(-.4f,-.02f),(-.12f,.045f),(.08f,.075f),(.3f,.06f),(.62f,-.005f)},.5f,.16f,
            p=>Mathf.Clamp01(1.9f*Mathf.PerlinNoise(p.x*.31f+50,p.y*.31f+20)));
        bank.Attach(parent,"Stream bank",WetMud());
    }
}
