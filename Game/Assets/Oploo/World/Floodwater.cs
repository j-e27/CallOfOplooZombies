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

    // A ridge of earth along a line, from the water on the left to dry ground on the right.
    // The profile gives metres to the right of the line and metres above the ground.
    static void Ridge(HouseMesh earth,IReadOnlyList<Vector2> line,bool ring,(float side,float high)[] profile,float step,float wander,System.Func<Vector2,float> size)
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
            rows[i]=new Vector3[profile.Length];
            for(int k=0;k<profile.Length;k++)
            {
                var (off,high)=profile[k];
                float drift=wander*(Mathf.PerlinNoise(p.x*.43f+17+k*3.1f,p.y*.43f+63)-.5f);
                var q=p+side*(off+drift);
                float lump=high>0?high*scale*(.82f+.36f*Mathf.PerlinNoise(q.x*.71f+7,q.y*.71f+31)):high;
                rows[i][k]=new(q.x,lump,q.y);
            }
        }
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

    // The flood around the sandbags stands .29 m high. Where it stops, it stops against a dike.
    void Dike(Transform parent)
    {
        var detail=GameObject.Find("Village street detail").transform;
        Material Surface(string name)=>detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
        HouseMesh mud=new(),turf=new();
        // From the mill gate past the viskraam and all the way round to the other side of the gate.
        var edge=new Vector2[]{new(4.6f,-38.5f),new(6,-40),new(8,-53),new(51,-57),new(51,-175),new(-79,-175),new(-79,-38),new(-12,-38),new(-6.2f,-37.75f)};
        System.Array.Reverse(edge);
        float Taper(Vector2 p)=>Mathf.Clamp01(.08f+Mathf.Min((p-edge[0]).magnitude,(p-edge[^1]).magnitude)*.36f);
        Ridge(mud,edge,false,new[]{(-1.3f,-.03f),(-.5f,.2f),(.15f,.40f)},1.3f,.3f,Taper);
        Ridge(turf,edge,false,new[]{(.15f,.40f),(.7f,.54f),(1.5f,.52f),(2.4f,.27f),(3.5f,-.03f)},1.3f,.3f,Taper);
        mud.Attach(parent,"Dike mud",WetMud());
        turf.Attach(parent,"Dike turf",Surface("Grass"));
        // A low bank along the stream, so that its water lies in a bed and not on the lawn.
        var bank=new HouseMesh();
        var shore=Rounded(Rounded(Wading.Stream));
        shore.Reverse();
        Ridge(bank,shore,true,new[]{(-.4f,-.02f),(-.12f,.045f),(.08f,.075f),(.3f,.06f),(.62f,-.005f)},.5f,.16f,
            p=>Mathf.Clamp01(1.9f*Mathf.PerlinNoise(p.x*.31f+50,p.y*.31f+20)));
        bank.Attach(parent,"Stream bank",WetMud());
    }
}
