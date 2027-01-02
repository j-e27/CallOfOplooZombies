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
    // A survey building can straddle the cut while its centre is omitted.
    // Test against the wall itself because neighbouring footprints overlap.
    readonly List<(Bounds bounds,Collider wall)> cutBuildings=new();
    static readonly Vector3[] axes={Vector3.left,Vector3.right,Vector3.back,Vector3.forward};
    internal bool OnCutBuilding(Vector3 centre)
    {
        foreach(var (bounds,wall) in cutBuildings)
        {
            if(!bounds.Contains(centre)) continue;
            foreach(var axis in axes)
                if(wall.Raycast(new Ray(centre+axis*.3f,-axis),out var hit,.52f) &&
                    hit.distance>=.08f) return true;
        }
        return false;
    }

    internal readonly List<(Vector3 centre,Vector3 normal,float width,float height,int panes)> SurveyWindows=new();
    // What the baked scene still has of glass, for WatchView.GlazeVillage.
    internal readonly List<(Vector3[] points,int[] triangles)> Glass=new();
    internal Transform RoofParent(Transform owner,Transform south,Transform middle,Transform north)
        =>moved.ContainsKey(owner)?north:omitted.Contains(owner.gameObject)?middle:south;

    // Retire the southwest survey blocks occupied by the shortened district.
    internal static bool Replaced(Vector3 p)=>p.x< -22 && p.z< -76 || p.x< -55 && p.z< -74;

    // What the streets are paved with, in the whole village and in the shortened one. Free them after use.
    internal PavingMap FullPaving=new(),ShortPaving=new(),Turf=new();
    readonly StreetShade fullShade=new("Street shade"),shortShade=new("Street shade, short map");
    bool compact;
    public CompactVillage()
    {
        WatchView.OpenHall();
        WatchView.OpenKitchen();
        // The names on the graves have no collider, so they need their own way north.
        var names=GameObject.Find("Churchyard \u2022 inscriptions");
        if(names)
        {
            moved[names.transform]=names.transform.position;
            WatchView.FitNames(names.transform);
        }
        foreach(var collider in Object.FindObjectsByType<Collider>())
        {
            if(collider is CharacterController || !collider.enabled || collider.bounds.size.z>200) continue;
            if(Replaced(collider.bounds.center) && (collider.name.StartsWith("BAG ") || collider.name=="Trunk"))
            {
                collider.gameObject.SetActive(false);
                continue;
            }
            float z=collider.bounds.center.z;
            if(z>=107) moved[collider.transform]=collider.transform.position;
            else if(z> -3)
            {
                omitted.Add(collider.gameObject);
                var bounds=collider.bounds;
                if(collider is MeshCollider && collider.name.StartsWith("BAG ") &&
                    (bounds.min.z< -3 || bounds.max.z>107))
                {
                    bounds.Expand(.5f);
                    cutBuildings.Add((bounds,collider));
                }
            }
        }
        var detail=GameObject.Find("Village street detail");
        var roofs=new StreetRoofFit();
        Material shadeSurface=null;
        var glass=detail.transform.Find("Glass").GetComponent<MeshFilter>().sharedMesh;
        foreach(var (centre,n,w,h,panes) in StreetWindows.Panels(glass.vertices,StreetWindows.Width,StreetWindows.Height))
        {
            if(Replaced(centre) || Watermill.Replaces(centre)) continue;
            float height=roofs.Fit(centre,n,w,h);
            if(height>0) SurveyWindows.Add((centre-Vector3.up*((h-height)/2),n,w,height,panes));
        }
        Debug.Log($"Street roof fit shortened={roofs.Shortened} omitted={roofs.Omitted}");
        HouseVerge.Survey();
        HouseVerge.MoveTrees();
        foreach(var f in detail.GetComponentsInChildren<MeshFilter>())
        {
            var original=f.sharedMesh;
            var copy=Object.Instantiate(original);
            var vertices=copy.vertices;
            var triangles=copy.triangles;
            // Remove the baked tree crowns from both layouts while the triangle buffers are readable.
            int count=HouseVerge.PruneTrees(f.name,vertices,triangles);
            bool fitted=f.name is "Frame" or "Glass" or "Sill";
            if(fitted) count=roofs.Apply(vertices,triangles,count);
            // Fit the survey kerb under the approach in both village layouts.
            bool graded=f.name is "Footway" or "Kerb";
            if(graded) WatchView.SchoolRoute.GradeApproach(vertices);
            graded|=WatchView.WidenPlaques(f.name,vertices,triangles);
            graded|=WatchView.BendStones(f.name,vertices);
            int pruned=count;
            count=WatchView.PruneMill(f.name,vertices,triangles,count);
            count=WatchView.StripHouse(f.name,vertices,triangles,count);
            count=WatchView.StripHall(f.name,vertices,triangles,count);
            count=Watermill.Prune(f.name,vertices,triangles,count);
            bool replaced=ChurchExterior.Strip(f.name,vertices,triangles,count);
            replaced|=WatchView.StripGraves(f.name,vertices,triangles,count);
            // The box cars, roadblocks and grave fences go too: VillageLook puts models in their place. The indices keep their
            // places here, because the facades below are read six at a time.
            var stays=new List<int>(count);
            for(int i=0;i<count;i+=3)
            {
                Vector3 a=vertices[triangles[i]],b=vertices[triangles[i+1]],c=vertices[triangles[i+2]];
                var centre=(a+b+c)/3;
                if(Replaced(centre) && f.name!="Grass" &&
                    !(centre.z> -81 && f.name is "Pavers" or "Footway" or "Kerb" or "Asphalt")) continue;
                if(!WatchView.BoxCar(f.name,(a+b+c)/3) && !WatchView.OldBarrier(f.name,(a+b+c)/3)) stays.Add(i);
            }
            bool paved=PavingMap.Covers(f.name);
            if(f.name=="Grass") foreach(int i in stays) Turf.Add(f.name,vertices[triangles[i]],vertices[triangles[i+1]],vertices[triangles[i+2]]);
            if(paved) foreach(int i in stays) FullPaving.Add(f.name,vertices[triangles[i]],vertices[triangles[i+1]],vertices[triangles[i+2]]);
            if(f.name is "Glass" or "Pane")
            {
                var panes=new List<int>();
                foreach(int i in stays)
                {
                    // New panes stand in front of the ones along the streets.
                    float span=(vertices[triangles[i]]-vertices[triangles[i+1]]).magnitude,other=(vertices[triangles[i+1]]-vertices[triangles[i+2]]).magnitude;
                    const float street=StreetWindows.Width-StreetWindows.WidthTrim;
                    if(f.name=="Glass" && (Mathf.Abs(span-street)<.001f || Mathf.Abs(other-street)<.001f)) continue;
                    for(int j=0;j<3;j++) panes.Add(triangles[i+j]);
                }
                Glass.Add(((Vector3[])vertices.Clone(),panes.ToArray()));
            }
            // VillageLook still reads the Sill batch and those that only lost cars or parts of a rebuilt landmark.
            // The windows read Plinth and Door, which lost parts of the church.
            bool closed=fitted || pruned!=triangles.Length;
            if(graded || fitted || replaced || stays.Count*3!=triangles.Length)
            {
                original=f.mesh;
                if(graded || fitted) original.vertices=vertices;
                var full=new int[stays.Count*3];
                for(int i=0;i<full.Length;i++) full[i]=triangles[stays[i/3]+i%3];
                original.SetTriangles(full,0,false);
                if(closed && !replaced && f.name!="Sill") original.UploadMeshData(true);
            }
            var renderer=f.GetComponent<MeshRenderer>();
            bool shades=f.name is not ("Glass" or "Pane") && StreetShade.Takes(renderer);
            var normals=copy.normals;
            shades&=normals.Length==vertices.Length && f.transform.localToWorldMatrix.isIdentity;
            if(shades)
            {
                var solid=new List<int>(stays.Count*3);
                foreach(int i in stays) for(int j=0;j<3;j++) solid.Add(triangles[i+j]);
                fullShade.Add(vertices,normals,solid);
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                shadeSurface??=renderer.sharedMaterial;
            }
            var kept=new List<int>(count);
            bool facade=f.name is "Glass" or "Frame" or "Door" or "Plinth" or "Sill";
            foreach(int i in stays)
            {
                float a=vertices[triangles[i]].z,b=vertices[triangles[i+1]].z,c=vertices[triangles[i+2]].z;
                if(Mathf.Min(a,b,c)>-3 && Mathf.Max(a,b,c)<107) continue;
                if(facade)
                {
                    // Panel writes six consecutive vertices, with opposite corners at 0 and 2.
                    int start=i-i%6;
                    if(OnCutBuilding((vertices[triangles[start]]+vertices[triangles[start+2]])*.5f)) continue;
                }
                for(int j=0;j<3;j++) kept.Add(triangles[i+j]);
            }
            var survey=facade?null:(Vector3[])vertices.Clone();
            for(int i=0;i<vertices.Length;i++)
                vertices[i]+=Shift*Mathf.Clamp01((vertices[i].z+3)/110);
            if(paved) for(int i=0;i<kept.Count;i+=3) ShortPaving.Add(f.name,vertices[kept[i]],vertices[kept[i+1]],vertices[kept[i+2]]);
            // Before the new paving, which adds corners that only the picture needs.
            if(shades) shortShade.Add(vertices,normals,kept);
            if(facade || !Repave(copy,survey,vertices,kept))
            {
                copy.vertices=vertices;
                copy.SetTriangles(kept,0);
            }
            copy.RecalculateBounds();
            if(closed && !(f.name=="Sill" && VillageBenchmark.CompareSill)) copy.UploadMeshData(true);
            batches.Add((f,original,copy));
        }
        fullShade.Finish(shadeSurface);
        shortShade.Finish(shadeSurface);
        shortShade.Show(false);
    }

    // A stretch of paving across the cut is far shorter now. Lay its texture again in metres, from a corner that kept its place.
    static bool Repave(Mesh mesh,Vector3[] survey,Vector3[] moved,List<int> triangles)
    {
        var uv=new List<Vector2>(mesh.uv);
        if(uv.Count!=survey.Length) return false;
        var points=new List<Vector3>(moved);
        var from=new List<int>();
        for(int i=0;i<triangles.Count;i+=3)
        {
            Vector3 A(int j)=>survey[triangles[i+j]];
            float low=Mathf.Min(A(0).z,A(1).z,A(2).z),high=Mathf.Max(A(0).z,A(1).z,A(2).z);
            if(!(low< -3 && high> -3 || low<107 && high>107)) continue;
            if(Mathf.Abs(Vector3.Cross(A(1)-A(0),A(2)-A(0)).normalized.y)<.45f) continue;
            int anchor=0;
            for(int j=1;j<3;j++) if(low< -3?A(j).z<A(anchor).z:A(j).z>A(anchor).z) anchor=j;
            Vector2 start=uv[triangles[i+anchor]];
            Vector3 old=A(anchor),here=moved[triangles[i+anchor]];
            // Steep faces were projected with both axes swapped.
            float straight=0,swapped=0;
            for(int j=0;j<3;j++)
            {
                Vector3 d=(A(j)-old)*.5f;
                Vector2 step=uv[triangles[i+j]]-start;
                straight+=(step-new Vector2(d.x,d.z)).sqrMagnitude;
                swapped+=(step-new Vector2(d.z,d.x)).sqrMagnitude;
            }
            // Leave surfaces with their own layout alone.
            if(Mathf.Min(straight,swapped)>.01f) continue;
            for(int j=0;j<3;j++)
            {
                int k=triangles[i+j];
                Vector3 d=(moved[k]-here)*.5f;
                from.Add(k);
                triangles[i+j]=points.Count;
                points.Add(moved[k]);
                uv.Add(start+(straight<=swapped?new Vector2(d.x,d.z):new Vector2(d.z,d.x)));
            }
        }
        if(from.Count==0) return false;
        List<T> More<T>(T[] old)
        {
            var list=new List<T>(old);
            if(old.Length==survey.Length) foreach(int k in from) list.Add(old[k]);
            return list;
        }
        var normals=More(mesh.normals);
        var tangents=More(mesh.tangents);
        var colours=More(mesh.colors32);
        if(points.Count>65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(points);
        if(normals.Count==points.Count) mesh.SetNormals(normals);
        if(tangents.Count==points.Count) mesh.SetTangents(tangents);
        if(colours.Count==points.Count) mesh.SetColors(colours);
        mesh.SetUVs(0,uv);
        mesh.SetTriangles(triangles,0);
        Debug.Log($"Repaved {mesh.name} triangles={from.Count/3}");
        return true;
    }

    internal static bool Active {get;private set;}
    public void Set(bool enabled)
    {
        Active=enabled;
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
        fullShade.Show(!compact);
        shortShade.Show(compact);
        Physics.SyncTransforms();
        // The short map has other empty batches.
        GraphicsLevel.Paint();
    }
}
