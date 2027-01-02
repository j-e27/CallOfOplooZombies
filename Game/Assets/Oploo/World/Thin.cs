using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// A graphics card hardly notices a triangle, but without one each costs about as much as two pixels. So when the
// game starts at the lowest level, the meshes that span the whole village are cut into square blocks. What is behind
// the player or lost in the fog is then left out, and so are the strips too narrow to see from a distance.
internal static class Thin
{
    const float Side=24,Narrow=.08f;
    internal const float Reach=32;
    // Set for the whole run, because most of the village is built only once.
    internal static readonly bool On=Wanted();
    static bool Wanted()
    {
        if(Application.isEditor || GraphicsLevel.Without("thin")) return false;
        if(GraphicsLevel.Asked>=0) return GraphicsLevel.Asked==0;
        if(Application.isBatchMode) return false;
        int chosen=PlayerPrefs.GetInt("Oploo.UI.Quality",-1);
        return chosen==0 || chosen>GraphicsLevel.Highest && PlayerPrefs.GetInt("Oploo.UI.Base",-1)==0 || chosen<0 && GraphicsLevel.Software;
    }

    // Less than a pixel wide beyond Reach, in the few lines that are drawn here.
    internal static bool Slim(Vector3 a,Vector3 b,Vector3 c)
    {
        Vector3 ab=b-a,bc=c-b,ca=a-c;
        float longest=Mathf.Max(ab.sqrMagnitude,bc.sqrMagnitude,ca.sqrMagnitude);
        return Vector3.Cross(ab,ca).sqrMagnitude<longest*Narrow*Narrow;
    }

    static readonly Dictionary<(MeshFilter filter,Mesh mesh),GameObject> cuts=new();
    static readonly Dictionary<MeshFilter,GameObject> shown=new();
    static long total;

    // Draws this mesh in pieces instead of in one go. Call it again after the filter got another mesh.
    internal static void Show(MeshFilter filter,Mesh mesh,bool any=false)
    {
        if(!filter.TryGetComponent<MeshRenderer>(out var painter)) return;
        if(shown.TryGetValue(filter,out var old) && old) old.SetActive(false);
        shown.Remove(filter);
        painter.forceRenderingOff=false;
        var looks=painter.sharedMaterials;
        if(!painter.enabled || !mesh || !mesh.isReadable || mesh.subMeshCount>looks.Length) return;
        long count=0;
        for(int i=0;i<mesh.subMeshCount;i++)
        {
            if(!looks[i] || !any && looks[i].renderQueue>(int)RenderQueue.GeometryLast) return;
            count+=mesh.GetIndexCount(i)/3;
        }
        if(count<400) return;
        if(!cuts.TryGetValue((filter,mesh),out var root) || !root)
        {
            cuts[(filter,mesh)]=root=new GameObject(filter.name+" in pieces");
            root.transform.SetParent(filter.transform,false);
            Cut(mesh,root.transform);
            total+=count;
            Debug.Log($"Cut {filter.name} triangles={count} pieces={root.transform.childCount} total={total}");
        }
        foreach(var piece in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            piece.shadowCastingMode=painter.shadowCastingMode;
            piece.receiveShadows=painter.receiveShadows;
            piece.lightProbeUsage=painter.lightProbeUsage;
            piece.reflectionProbeUsage=painter.reflectionProbeUsage;
        }
        Dress(painter,root);
        root.SetActive(true);
        shown[filter]=root;
        painter.forceRenderingOff=true;
    }

    // The whole got another material, so its pieces do too.
    internal static void Dress(Renderer painter)
    {
        if(painter.TryGetComponent<MeshFilter>(out var filter) && shown.TryGetValue(filter,out var root) && root) Dress(painter,root);
    }
    static void Dress(Renderer painter,GameObject root)
    {
        var looks=painter.sharedMaterials;
        foreach(var piece in root.GetComponentsInChildren<MeshRenderer>(true)) piece.sharedMaterial=looks[int.Parse(piece.name)];
    }

    sealed class Piece
    {
        public readonly Dictionary<int,int> known=new();
        public readonly List<int> corners=new(),triangles=new();
    }

    static void Cut(Mesh mesh,Transform root)
    {
        var points=mesh.vertices;
        var normals=mesh.normals;
        var tangents=mesh.tangents;
        var colours=mesh.colors32;
        var uv=new List<Vector4>();
        mesh.GetUVs(0,uv);
        var place=root.localToWorldMatrix;
        for(int sub=0;sub<mesh.subMeshCount;sub++)
        {
            var triangles=mesh.GetTriangles(sub);
            var pieces=new Dictionary<(int,int,bool),Piece>();
            for(int i=0;i+2<triangles.Length;i+=3)
            {
                Vector3 a=place.MultiplyPoint3x4(points[triangles[i]]),b=place.MultiplyPoint3x4(points[triangles[i+1]]),c=place.MultiplyPoint3x4(points[triangles[i+2]]);
                var middle=(a+b+c)/3;
                var key=(Mathf.FloorToInt(middle.x/Side),Mathf.FloorToInt(middle.z/Side),Slim(a,b,c));
                if(!pieces.TryGetValue(key,out var piece)) pieces[key]=piece=new Piece();
                for(int j=0;j<3;j++)
                {
                    int from=triangles[i+j];
                    if(!piece.known.TryGetValue(from,out int at))
                    {
                        piece.known[from]=at=piece.corners.Count;
                        piece.corners.Add(from);
                    }
                    piece.triangles.Add(at);
                }
            }
            foreach(var pair in pieces)
            {
                var piece=pair.Value;
                T[] Some<T>(IReadOnlyList<T> all)
                {
                    if(all.Count!=points.Length) return null;
                    var some=new T[piece.corners.Count];
                    for(int i=0;i<some.Length;i++) some[i]=all[piece.corners[i]];
                    return some;
                }
                var part=new Mesh{name=mesh.name+" piece",indexFormat=piece.corners.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
                part.SetVertices(Some(points));
                if(Some(normals) is {} n) part.SetNormals(n);
                if(Some(tangents) is {} t) part.SetTangents(t);
                if(Some(colours) is {} colour) part.SetColors(colour);
                if(Some(uv) is {} u) part.SetUVs(0,u);
                part.SetTriangles(piece.triangles,0);
                part.UploadMeshData(true);
                // The name says which material it takes.
                var node=new GameObject(sub.ToString());
                node.transform.SetParent(root,false);
                if(pair.Key.Item3) node.layer=Smalls.First;
                node.AddComponent<MeshFilter>().sharedMesh=part;
                node.AddComponent<MeshRenderer>();
            }
        }
    }
}
