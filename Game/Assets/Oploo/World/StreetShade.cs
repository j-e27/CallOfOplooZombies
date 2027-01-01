using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The batches of "Village street detail" each span the whole village, so the sun and every side of a lamp
// used to draw all of them for every shadow. Here their triangles throw shadows from square blocks instead,
// with all materials together. Only the blocks near the light are drawn.
internal sealed class StreetShade
{
    const float Side=24;
    sealed class Block { public readonly List<Vector3> points=new(),normals=new(); }
    readonly Dictionary<Vector2Int,Block> blocks=new();
    readonly string name;
    GameObject root;

    internal StreetShade(string name)=>this.name=name;

    // Solid things only. Leaves need their picture to throw a shadow, and keep doing that themselves.
    internal static bool Takes(MeshRenderer renderer)
    {
        var material=renderer.sharedMaterial;
        return renderer.shadowCastingMode==ShadowCastingMode.On && material && material.shader.name=="Universal Render Pipeline/Lit" &&
            material.GetFloat("_Surface")<.5f && material.GetFloat("_AlphaClip")<.5f;
    }

    internal void Add(Vector3[] points,Vector3[] normals,List<int> triangles)
    {
        for(int i=0;i+2<triangles.Count;i+=3)
        {
            Vector3 a=points[triangles[i]],b=points[triangles[i+1]],c=points[triangles[i+2]];
            var across=Vector3.Cross(b-a,c-a);
            if(across.sqrMagnitude<1e-12f) continue;
            // Streets and lawns lie too low to shade anything. The sides of kerbs and loose stones do stay.
            float top=Mathf.Max(a.y,b.y,c.y);
            if(top<.03f || top<.11f && Mathf.Abs(across.normalized.y)>.9f) continue;
            var centre=(a+b+c)/3;
            var key=new Vector2Int(Mathf.FloorToInt(centre.x/Side),Mathf.FloorToInt(centre.z/Side));
            if(!blocks.TryGetValue(key,out var block)) blocks[key]=block=new Block();
            for(int j=0;j<3;j++)
            {
                block.points.Add(points[triangles[i+j]]);
                block.normals.Add(normals[triangles[i+j]]);
            }
        }
    }

    internal void Finish(Material material)
    {
        root=new GameObject(name);
        int count=0;
        foreach(var pair in blocks)
        {
            var block=pair.Value;
            // The corners that triangles of one wall share are stored once.
            var known=new Dictionary<(Vector3,Vector3),int>();
            var points=new List<Vector3>();
            var normals=new List<Vector3>();
            var indices=new int[block.points.Count];
            for(int i=0;i<indices.Length;i++)
            {
                var key=(block.points[i],block.normals[i]);
                if(!known.TryGetValue(key,out int at))
                {
                    known[key]=at=points.Count;
                    points.Add(key.Item1);
                    normals.Add(key.Item2);
                }
                indices[i]=at;
            }
            var mesh=new Mesh{name="Shade "+pair.Key,indexFormat=points.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetTriangles(indices,0);
            mesh.UploadMeshData(true);
            count+=indices.Length/3;
            var node=new GameObject(mesh.name);
            node.transform.SetParent(root.transform,false);
            node.AddComponent<MeshFilter>().sharedMesh=mesh;
            var painter=node.AddComponent<MeshRenderer>();
            painter.sharedMaterial=material;
            painter.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
            painter.lightProbeUsage=LightProbeUsage.Off;
            painter.reflectionProbeUsage=ReflectionProbeUsage.Off;
        }
        Debug.Log($"{name} blocks={blocks.Count} triangles={count}");
        blocks.Clear();
    }

    internal void Show(bool on)=>root.SetActive(on);
}
