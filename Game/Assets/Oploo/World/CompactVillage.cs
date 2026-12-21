using System.Collections.Generic;
using UnityEngine;

// The surveyed scene is also the exploration map. Cache a second version of
// the shared detail batches and move intact northern buildings as a group.
internal sealed class CompactVillage
{
    internal static readonly Vector3 Shift=new(-11,0,-110);
    readonly List<(MeshFilter filter,Mesh full,Mesh shortMap)> batches=new();
    readonly Dictionary<Transform,Vector3> moved=new();
    readonly HashSet<GameObject> omitted=new();
    bool compact;
    public CompactVillage()
    {
        foreach(var f in GameObject.Find("Village street detail").GetComponentsInChildren<MeshFilter>())
        {
            var original=f.sharedMesh;
            var copy=Object.Instantiate(original);
            var vertices=copy.vertices;
            var triangles=copy.triangles;
            // House is outside the compacted strip. Remove its old tree visuals
            // from both layouts while the readable triangle buffers are available.
            int count=HouseVerge.PruneTrees(f.name,vertices,triangles);
            if(count!=triangles.Length)
            {
                original=f.mesh;
                original.SetTriangles(triangles,0,count,0,false);
                original.UploadMeshData(true);
            }
            var kept=new List<int>(count);
            for(int i=0;i<count;i+=3)
            {
                float a=vertices[triangles[i]].z,b=vertices[triangles[i+1]].z,c=vertices[triangles[i+2]].z;
                if(Mathf.Min(a,b,c)>-3 && Mathf.Max(a,b,c)<107) continue;
                for(int j=0;j<3;j++) kept.Add(triangles[i+j]);
            }
            for(int i=0;i<vertices.Length;i++)
                vertices[i]+=Shift*Mathf.Clamp01((vertices[i].z+3)/110);
            copy.vertices=vertices;
            copy.SetTriangles(kept,0);
            copy.RecalculateBounds();
            if(count!=triangles.Length) copy.UploadMeshData(true);
            batches.Add((f,original,copy));
        }
        foreach(var collider in Object.FindObjectsByType<Collider>())
        {
            if(collider is CharacterController || !collider.enabled || collider.bounds.size.z>200) continue;
            float z=collider.bounds.center.z;
            if(z>=107) moved[collider.transform]=collider.transform.position;
            else if(z> -3) omitted.Add(collider.gameObject);
        }
    }

    public void Set(bool enabled)
    {
        if(compact==enabled) return;
        compact=enabled;
        foreach(var b in batches)
        {
            var mesh=compact?b.shortMap:b.full;
            b.filter.sharedMesh=mesh;
            // Keep frustum culling aligned with the shifted village even on the first frame.
            b.filter.GetComponent<MeshRenderer>().localBounds=mesh.bounds;
        }
        foreach(var t in moved) t.Key.position=t.Value+(compact?Shift:Vector3.zero);
        foreach(var obj in omitted) obj.SetActive(!compact);
        Physics.SyncTransforms();
    }
}
