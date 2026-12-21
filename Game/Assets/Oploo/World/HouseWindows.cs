using System.Collections.Generic;
using UnityEngine;
using Opening = System.ValueTuple<UnityEngine.Vector3,UnityEngine.Vector3,float,float,int>;

// Only sealed street windows. The garden openings are used for combat and vaulting.
public static class HouseWindows
{
    public static IEnumerable<(Vector3 centre,Vector3 normal,float width,float height,int panes)> Layout()
    {
        foreach(float z in new[]{-17.15f,-21.65f,-25.15f})
            yield return (new(9.01f,4.96f,z),Vector3.left,1.04f,1.65f,2);
        foreach(float x in new[]{14.4f,17.42f})
            yield return (new(x,4.9f,-27.68f),Vector3.back,1.08f,1.72f,2);
        foreach(float x in new[]{10.83f,14.4f,17.38f})
            yield return (new(x,1.78f,-27.72f),Vector3.back,1.17f,1.93f,2);
        yield return (new(8.95f,1.82f,-16.53f),Vector3.left,1.98f,1.96f,3);
        yield return (new(8.95f,1.82f,-25.15f),Vector3.left,1.09f,1.96f,2);
        yield return (new(8.34f,1.83f,-21.66f),Vector3.left,1.23f,2.02f,2);
        foreach(float side in new[]{-1f,1f})
        {
            var n=new Vector3(-.69f,0,side*.73f);
            yield return (new Vector3(8.765f,1.83f,-21.66f+side*1.255f)+n*.125f,n,.64f,2.02f,1);
        }
    }
}

// Shared with OplooBuild.Facade. Read the actual surveyed panel positions
// from the baked Glass batch, so regeneration needs no second address list.
public static class StreetWindows
{
    public const float Width=1.34f,Height=1.55f,Depth=.05f,WidthTrim=.14f,HeightTrim=.15f;

    internal static IEnumerable<Opening> Grotestraat(Vector3[] vertices)
    {
        // Panel writes two triangles in order: lower left, lower right, upper right.
        for(int i=0;i+5<vertices.Length;i+=6)
        {
            Vector3 a=vertices[i],b=vertices[i+1],c=vertices[i+2];
            if(Mathf.Abs((b-a).magnitude-(Width-WidthTrim))>.001f ||
                Vector3.Distance(c-b,Vector3.up*(Height-HeightTrim))>.001f ||
                vertices[i+3]!=a || vertices[i+4]!=c) continue;
            Vector3 normal=Vector3.Cross(b-a,c-b).normalized;
            Vector3 centre=(a+c)*.5f-normal*Depth;
            // Grotestraat bends east on the approach to the church.
            float across=centre.x-Mathf.Clamp(centre.z*.1f,0,12);
            if(centre.z< -55 || centre.z>125 || Mathf.Abs(across)>15 ||
                Mathf.Abs(normal.x)<.85f || normal.x*across>=0) continue;
            yield return (centre,normal,Width,Height,2);
        }
    }
}

public sealed partial class WatchView
{
    Transform middleWindows,northWindows;

    void BuildWindows(Transform detail,CompactVillage village)
    {
        var shader=Resources.Load<Shader>("OplooWindow");
        if(shader==null || !shader.isSupported) return; // Baked panes remain as fallback.
        var glass=new Material(shader);
        var clouds=LookClouds();
        if(clouds!=null) glass.SetTexture("_Clouds",clouds);
        var enamel=Tint(boots,new Color(.89f,.855f,.755f));
        enamel.SetFloat("_Smoothness",.42f);
        var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.SetActive(false);
        var unit=cube.GetComponent<MeshFilter>().sharedMesh;
        Object.Destroy(cube);
        BuildWindowBatch(lookRoot,HouseWindows.Layout(),unit,enamel,glass);

        var source=detail.Find("Glass")?.GetComponent<MeshFilter>();
        if(!source || !source.sharedMesh.isReadable) return;
        var south=Group(lookRoot,"Grotestraat south",Vector3.zero);
        middleWindows=Group(lookRoot,"Grotestraat middle",Vector3.zero);
        northWindows=Group(lookRoot,"Grotestraat north",Vector3.zero);
        var blocks=new Dictionary<int,List<Opening>>();
        int count=0;
        foreach(var opening in StreetWindows.Grotestraat(source.sharedMesh.vertices))
        {
            // Split exactly at the two edges of the Survival cut.
            int block=Mathf.FloorToInt((opening.Item1.z+3)/22);
            if((block<0 || block>=5) && village.OnCutBuilding(opening.Item1)) block=block<0?0:4;
            if(!blocks.TryGetValue(block,out var list)) blocks.Add(block,list=new());
            list.Add(opening);
            count++;
        }
        foreach(var pair in blocks)
        {
            var parent=pair.Key<0?south:pair.Key<5?middleWindows:northWindows;
            var root=Group(parent,"Window block "+pair.Key,Vector3.zero);
            BuildWindowBatch(root,pair.Value,unit,enamel,glass);
            // The original panels remain visible beyond the detailed casings.
            var group=root.gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[]{new LOD(.12f,root.GetComponentsInChildren<Renderer>())});
            group.RecalculateBounds();
            group.size=10;
        }
        Debug.Log($"Grotestraat windows={count} blocks={blocks.Count}");
    }

    static void BuildWindowBatch(Transform root,IEnumerable<Opening> layout,Mesh unit,Material enamel,Material glass)
    {
        var vertices=new List<Vector3>();
        var uv=new List<Vector4>();
        var indices=new List<int>();
        var rails=new List<CombineInstance>();
        foreach(var (centre,normal,w,h,panes) in layout)
        {
            var rotation=Quaternion.LookRotation(normal);
            Vector3 Point(float x,float y,float depth) => centre+rotation*new Vector3(x,y,depth);
            void Rail(float x,float y,float width,float height,float back,float front)
            {
                rails.Add(new CombineInstance{mesh=unit,transform=Matrix4x4.TRS(
                    Point(x,y,(back+front)*.5f),rotation,new Vector3(width,height,front-back))});
            }
            // Step the sash back from the casing. The old blind and bars end at 80 mm.
            foreach(float sign in new[]{-1f,1f})
            {
                Rail(sign*(w-.065f)/2,0,.065f,h,.035f,.156f);
                Rail(0,sign*(h-.065f)/2,w-.13f,.065f,.035f,.156f);
                Rail(sign*(w-.154f)/2,0,.024f,h-.13f,.082f,.122f);
                Rail(0,sign*(h-.154f)/2,w-.178f,.024f,.082f,.122f);
            }
            float split=h*.235f;
            Rail(0,split,w-.178f,.064f,.081f,.14f);
            for(int j=1;j<panes;j++)
                Rail(w*((float)j/panes-.5f),-h*.1325f+.0285f,.048f,h*.735f-.121f,.081f,.134f);
            Rail(0,-h/2-.012f,w+.07f,.065f,.12f,.214f);

            int start=vertices.Count;
            void Corner(float x,float y)
            {
                vertices.Add(Point(x*w,y*h,.088f));
                uv.Add(new Vector4(x+.5f,y+.5f,w,h));
            }
            Corner(-.5f,-.5f); Corner(.5f,-.5f); Corner(.5f,.5f); Corner(-.5f,.5f);
            indices.AddRange(new[]{start,start+1,start+2,start,start+2,start+3});
        }
        void Attach(Mesh mesh,Material material)
        {
            var node=Group(root,mesh.name,Vector3.zero);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            node.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
            mesh.UploadMeshData(true);
        }
        var frames=new Mesh{name="Painted window casings"};
        frames.CombineMeshes(rails.ToArray());
        Attach(frames,enamel);
        var windows=new Mesh{name="Street glazing"};
        windows.SetVertices(vertices);
        windows.SetUVs(0,uv);
        windows.SetTriangles(indices,0);
        windows.RecalculateNormals();
        Attach(windows,glass);
    }
}
