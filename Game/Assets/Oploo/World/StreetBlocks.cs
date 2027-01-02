using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Every shop and house of the Vloetweg used to draw each of its materials on its own, more than a thousand
// draws in one view. Here whatever never moves is joined into square blocks. Finishes that differ only in
// colour share one material, and every corner of the mesh carries its own colour.
internal sealed class StreetBlocks
{
    const float Side=28;
    sealed class Part
    {
        public readonly List<Vector3> points=new();
        public readonly List<Vector2> uv=new();
        // Colour and light of its own, for the finishes.
        public readonly List<Vector4> coats=new();
        public readonly List<int> triangles=new();
    }
    // Without a graphics card whatever is too narrow to see from afar lies apart. See Thin.
    readonly Dictionary<(Vector2Int cell,Material look,bool slim),Part> parts=new();
    readonly Dictionary<(Texture grain,float grit),Material> shared=new();
    readonly HashSet<Material> apart=new();
    static readonly int tint=Shader.PropertyToID("_Tint"),glow=Shader.PropertyToID("_Glow"),grit=Shader.PropertyToID("_Grit"),
        grain=Shader.PropertyToID("_Grain"),joined=Shader.PropertyToID("_Joined");

    // These change while the game runs.
    internal void Keep(params Material[] materials)=>apart.UnionWith(materials);

    // False if this has to stay an object of its own.
    internal bool Add(Matrix4x4 place,Material look,List<Vector3> points,List<Vector2> uv,List<int> triangles)
    {
        if(apart.Contains(look) || look.renderQueue>(int)RenderQueue.GeometryLast) return false;
        var coat=Vector4.zero;
        if(look.shader.name=="Oploo/Defence")
        {
            if(look.GetFloat("_Printed")>0 || look.GetFloat("_Approach")>0 || look.GetFloat("_TruckCoat")>0 || look.GetFloat("_Cabin")>0) return false;
            var colour=look.GetColor(tint);
            if(QualitySettings.activeColorSpace==ColorSpace.Linear) colour=colour.linear;
            coat=new(colour.r,colour.g,colour.b,look.GetFloat(glow));
            var kind=(look.GetTexture(grain),look.GetFloat(grit));
            if(!shared.TryGetValue(kind,out var one))
            {
                shared[kind]=one=new Material(look){name="Joined finish"};
                one.SetFloat(joined,1);
            }
            look=one;
        }
        var known=new Dictionary<(Part,int),int>();
        for(int i=0;i+2<triangles.Count;i+=3)
        {
            Vector3 a=points[triangles[i]],b=points[triangles[i+1]],c=points[triangles[i+2]];
            var centre=place.MultiplyPoint3x4((a+b+c)/3);
            bool slim=Thin.On && Thin.Slim(place.MultiplyPoint3x4(a),place.MultiplyPoint3x4(b),place.MultiplyPoint3x4(c));
            var key=(new Vector2Int(Mathf.FloorToInt(centre.x/Side),Mathf.FloorToInt(centre.z/Side)),look,slim);
            if(!parts.TryGetValue(key,out var part)) parts[key]=part=new Part();
            for(int j=0;j<3;j++)
            {
                int from=triangles[i+j];
                if(!known.TryGetValue((part,from),out int at))
                {
                    known[(part,from)]=at=part.points.Count;
                    part.points.Add(place.MultiplyPoint3x4(points[from]));
                    part.uv.Add(uv[from]);
                    part.coats.Add(coat);
                }
                part.triangles.Add(at);
            }
        }
        return true;
    }

    internal void Finish(Transform parent)
    {
        var root=new GameObject("Street blocks").transform;
        root.SetParent(parent,false);
        int count=0;
        foreach(var pair in parts)
        {
            var part=pair.Value;
            var mesh=new Mesh{name="Block "+pair.Key.cell,indexFormat=part.points.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(part.points);
            mesh.SetUVs(0,part.uv);
            bool coated=pair.Key.look.HasProperty(joined);
            if(coated) mesh.SetUVs(1,part.coats);
            mesh.SetTriangles(part.triangles,0);
            mesh.RecalculateNormals();
            if(!coated) mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            count+=part.triangles.Count/3;
            var node=new GameObject(mesh.name);
            node.transform.SetParent(root,false);
            if(pair.Key.slim) node.layer=Smalls.First;
            node.AddComponent<MeshFilter>().sharedMesh=mesh;
            node.AddComponent<MeshRenderer>().sharedMaterial=pair.Key.look;
        }
        Debug.Log($"Street blocks={parts.Count} triangles={count}");
        parts.Clear();
    }
}

public sealed partial class WatchView
{
    sealed partial class HouseMesh
    {
        internal bool Join(StreetBlocks blocks,Matrix4x4 place,Material look)=>vertices.Count>0 && blocks.Add(place,look,vertices,uv,triangles);
    }
}
