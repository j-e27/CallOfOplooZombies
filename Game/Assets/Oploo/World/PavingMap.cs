using System.Collections.Generic;
using UnityEngine;

// What the ground is paved with. Meshes lose their readable copy, so this keeps the triangles until the village is dressed.
internal sealed class PavingMap
{
    const float Cell=8;
    readonly Dictionary<(int x,int z),List<(string name,Vector3 a,Vector3 b,Vector3 c)>> cells=new();
    internal static bool Covers(string name)=>name is "Pavers" or "Footway" or "Asphalt" or "Drive" or "Parking" or "Cycle" or "Cobble";

    internal void Add(string name,Vector3 a,Vector3 b,Vector3 c)
    {
        // Only what lies on the ground.
        if(Mathf.Max(a.y,b.y,c.y)>.3f) return;
        int x1=Mathf.FloorToInt(Mathf.Max(a.x,b.x,c.x)/Cell),z1=Mathf.FloorToInt(Mathf.Max(a.z,b.z,c.z)/Cell);
        for(int x=Mathf.FloorToInt(Mathf.Min(a.x,b.x,c.x)/Cell);x<=x1;x++)
        for(int z=Mathf.FloorToInt(Mathf.Min(a.z,b.z,c.z)/Cell);z<=z1;z++)
        {
            if(!cells.TryGetValue((x,z),out var list)) cells[(x,z)]=list=new();
            list.Add((name,a,b,c));
        }
    }
    // The highest surface under this point, or null where nothing is paved.
    internal string At(Vector3 p)=>At(p,out _);
    // `top` is how high it is drawn. The ground that things stand on lies lower.
    internal string At(Vector3 p,out float top)
    {
        top=float.MinValue;
        if(!cells.TryGetValue((Mathf.FloorToInt(p.x/Cell),Mathf.FloorToInt(p.z/Cell)),out var list)) return null;
        string found=null;
        foreach(var (name,a,b,c) in list)
        {
            float y=(a.y+b.y+c.y)/3;
            if(y<=top || !Inside(p,a,b,c)) continue;
            top=y;
            found=name;
        }
        return found;
    }
    // Seen from above, for either winding.
    internal static bool Inside(Vector3 p,Vector3 a,Vector3 b,Vector3 c)
    {
        static float Side(Vector3 p,Vector3 a,Vector3 b)=>(b.x-a.x)*(p.z-a.z)-(b.z-a.z)*(p.x-a.x);
        float i=Side(p,a,b),j=Side(p,b,c),k=Side(p,c,a);
        return i>=0 && j>=0 && k>=0 && i+j+k>0 || i<=0 && j<=0 && k<=0 && i+j+k<0;
    }
}
