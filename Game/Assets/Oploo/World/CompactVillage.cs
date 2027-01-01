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

    readonly StreetShade fullShade=new("Street shade"),shortShade=new("Street shade, short map");
    bool compact;
    public CompactVillage()
    {
        WatchView.OpenHall();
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
            for(int i=0;i<vertices.Length;i++)
                vertices[i]+=Shift*Mathf.Clamp01((vertices[i].z+3)/110);
            copy.vertices=vertices;
            if(shades) shortShade.Add(vertices,normals,kept);
            copy.SetTriangles(kept,0);
            copy.RecalculateBounds();
            if(closed && !(f.name=="Sill" && VillageBenchmark.CompareSill)) copy.UploadMeshData(true);
            batches.Add((f,original,copy));
        }
        fullShade.Finish(shadeSurface);
        shortShade.Finish(shadeSurface);
        shortShade.Show(false);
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
