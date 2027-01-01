using System.Collections.Generic;
using UnityEngine;
using Opening = System.ValueTuple<UnityEngine.Vector3,UnityEngine.Vector3,float,float,int>;

// Only sealed street windows. The garden openings are used for combat and vaulting.
public static class HouseWindows
{
    public static IEnumerable<(Vector3 centre,Vector3 normal,float width,float height,int panes)> Layout()
    {
        foreach(float z in new[]{-17.15f,-21.65f})
            yield return (new(9.01f,4.96f,z),Vector3.left,1.04f,1.65f,2);
        // One more hung in the corner that collapsed.
        foreach(float x in new[]{14.4f,17.42f})
            yield return (new(x,4.9f,-27.68f),Vector3.back,1.08f,1.72f,2);
        yield return (new(19.29f,4.9f,-24.9f),Vector3.right,1.08f,1.72f,2);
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

    public const float DoorWidth=1.04f,DoorHeight=2.23f,PlinthHeight=.34f,PlinthDepth=.012f;

    internal static bool CrossStreet(Vector3 p,Vector3 n)
    {
        float offset=p.z+35;
        // Carry the trim a little farther around the side walls.
        return p.x>=-72 && p.x<=90 && (Mathf.Abs(n.x)>.85f
            ? Mathf.Abs(offset)<=23 : Mathf.Abs(offset)<=20 && n.z*offset<0);
    }

    internal static IEnumerable<Opening> Panels(Vector3[] vertices,float width,float height,bool plinth=false)
    {
        // Panel writes two triangles in order: lower left, lower right, upper right.
        for(int i=0;i+5<vertices.Length;i+=6)
        {
            Vector3 a=vertices[i],b=vertices[i+1],c=vertices[i+2];
            float span=(b-a).magnitude;
            if(plinth ? span<2.6f || Mathf.Abs(a.y)>.001f : Mathf.Abs(span-(width-WidthTrim))>.001f) continue;
            if(Vector3.Distance(c-b,Vector3.up*(plinth?height:height-HeightTrim))>.001f ||
                vertices[i+3]!=a || vertices[i+4]!=c) continue;
            Vector3 normal=Vector3.Cross(b-a,c-b).normalized;
            Vector3 centre=(a+c)*.5f-normal*(plinth?PlinthDepth:Depth);
            yield return (centre,normal,plinth?span:width,height,2);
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
        var enamel=Tint(detail.Find("Ivory").GetComponent<MeshRenderer>().sharedMaterial,new Color(.93f,.93f,.91f));
        enamel.SetFloat("_Smoothness",.42f);
        var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.SetActive(false);
        var unit=cube.GetComponent<MeshFilter>().sharedMesh;
        Object.Destroy(cube);
        // Beige blinds hang in the front rooms downstairs.
        var blinds=new Material(glass);
        blinds.SetFloat("_Blinds",1);
        var street=new List<Opening>();
        var other=new List<Opening>();
        foreach(var w in HouseWindows.Layout())
            (w.normal.x<-.5f && w.centre.y<3?street:other).Add(w);
        BuildWindowBatch(lookRoot,street,unit,enamel,blinds);
        BuildWindowBatch(lookRoot,other,unit,enamel,glass);

        var south=Group(lookRoot,"Grotestraat south",Vector3.zero);
        middleWindows=Group(lookRoot,"Grotestraat middle",Vector3.zero);
        northWindows=Group(lookRoot,"Grotestraat north",Vector3.zero);
        var cross=Group(lookRoot,"Residential cross street",Vector3.zero);
        var blocks=new Dictionary<(Transform parent,int index),StreetBlock>();
        var walls=new List<Opening>(StreetWindows.Panels(detail.Find("Plinth").GetComponent<MeshFilter>().sharedMesh.vertices,
            0,StreetWindows.PlinthHeight,true));
        walls.RemoveAll(w=>Watermill.Replaces(w.Item1) || CompactVillage.Replaced(w.Item1));
        var doors=StreetWindows.Panels(detail.Find("Door").GetComponent<MeshFilter>().sharedMesh.vertices,
            StreetWindows.DoorWidth,StreetWindows.DoorHeight);

        // Trim stops at a party wall. Opposing survey faces may be separated
        // by a few centimetres even when both buildings share the same wall.
        bool Shared(Vector3 p,Vector3 n)
        {
            foreach(var (other,facing,span,_,_) in walls)
            {
                if(Vector3.Dot(n,facing)>-.98f) continue;
                var delta=other-p;
                if(Mathf.Abs(Vector3.Dot(delta,n))<.32f &&
                    Mathf.Abs(Vector3.Dot(delta,Vector3.Cross(Vector3.up,n)))<span/2) return true;
            }
            return false;
        }

        StreetBlock Block(Vector3 p,Vector3 n)
        {
            float across=p.x-Mathf.Clamp(p.z*.1f,0,12);
            bool main=p.z>=-55 && p.z<=125 && Mathf.Abs(across)<=15 &&
                Mathf.Abs(n.x)>=.85f && n.x*across<0;
            // Include the ends of the Grotestraat rows and the street past House.
            bool corner=p.z>=-12 && p.z<=125 && Mathf.Abs(across)<=15 && Mathf.Abs(n.z)>.85f;
            float offset=p.z+35;
            bool residential=StreetWindows.CrossStreet(p,n);
            bool outer=!main && !corner && !residential;
            if(!main && Shared(p,n)) return null;

            // Five 22 m blocks fit between the two edges of the Survival cut.
            int index=Mathf.FloorToInt((p.z+3)/22);
            if((index<0 || index>=5) && village.OnCutBuilding(p)) index=index<0?0:4;
            var parent=index<0?south:index<5?middleWindows:northWindows;
            if(residential && !main)
            {
                parent=cross;
                // Keep the opposite verges separate even at the same longitude.
                index=2*Mathf.FloorToInt(p.x/22)+(offset>0?1:0);
            }
            if(outer) index=10000+Mathf.FloorToInt(p.x/24)+64*Mathf.FloorToInt(p.z/24);
            var key=(parent,index);
            if(!blocks.TryGetValue(key,out var batch)) blocks.Add(key,batch=new());
            return batch;
        }
        foreach(var w in village.SurveyWindows) Block(w.Item1,w.Item2)?.windows.Add(w);
        foreach(var d in doors) if(!Watermill.Replaces(d.Item1) && !CompactVillage.Replaced(d.Item1)) Block(d.Item1,d.Item2)?.doors.Add(d);
        foreach(var wall in walls) Block(wall.Item1,wall.Item2)?.plinths.Add(wall);
        var paint=Tint(detail.Find("Oak").GetComponent<MeshRenderer>().sharedMaterial,new Color(.36f,.69f,.62f));
        paint.SetFloat("_Smoothness",.48f);
        var blue=Tint(detail.Find("Oak").GetComponent<MeshRenderer>().sharedMaterial,new Color(.31f,.55f,.81f));
        blue.SetFloat("_Smoothness",.46f);
        var bark=detail.Find("Bark").GetComponent<Renderer>().sharedMaterial;
        var leaves=HouseVerge.LeafMaterial(detail.Find("OplooFoliageHedge").GetComponent<Renderer>().sharedMaterial,
            0,new(.83f,.96f,.63f));
        int lintels=0,windowCount=0,doorCount=0,bases=0;
        foreach(var pair in blocks)
        {
            var (parent,index)=pair.Key;
            var root=Group(parent,"Facade block "+index,Vector3.zero);
            var batch=pair.Value;
            windowCount+=batch.windows.Count;
            doorCount+=batch.doors.Count;
            bases+=batch.plinths.Count;
            bool outer=index>1000;
            lintels+=batch.Build(root,detail,(outer || parent==cross) && index%3!=0?blue:paint,outer);
            Creepers growth=null;
            foreach(var (centre,n,w,_,_) in batch.plinths)
            {
                if(w<5 || Mathf.Sin(centre.x*7+centre.z*3)<.18f) continue;
                var foot=centre+Vector3.Cross(Vector3.up,n)*(w*.5f-1.15f);
                foot.y=0;
                // Only grow up solid masonry, away from doorways and low garden walls.
                if(!Physics.Raycast(foot+Vector3.up*3+n*.5f,-n,.85f)) continue;
                growth??=new Creepers();
                growth.Climb(foot,n,3.2f+.8f*Mathf.Abs(Mathf.Sin(centre.z)));
            }
            growth?.Attach(root,bark,leaves);
            if(outer || batch.windows.Count==0)
            {
                if(batch.windows.Count>0) BuildWindowBatch(root,batch.windows,unit,enamel,glass,true,StreetRoom);
                // The original opaque walls cast shadows behind the overlay.
                // Include blocks containing only plinths in the distance cull.
                var renderers=root.GetComponentsInChildren<Renderer>();
                foreach(var renderer in renderers)
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                var lod=root.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[]{new LOD(.44f,renderers)});
                lod.RecalculateBounds();
                lod.size=10;
                continue;
            }
            BuildWindowBatch(root,batch.windows,unit,enamel,glass,false,StreetRoom);
            // The pale door outlines are visible long after the panels disappear.
            var parts=root.GetComponentsInChildren<Renderer>();
            foreach(var renderer in parts)
                if(renderer.name is "Painted jambs" or "Levers and mail slots" or "Plinths and thresholds")
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var close=System.Array.FindAll(parts,r=>r.name!="Painted jambs");
            // At distance keep one reflective quad per opening behind the baked bars.
            var far=Group(root,"Distant panes",Vector3.zero);
            BuildWindowBatch(far,batch.windows,unit,enamel,glass,true,StreetRoom,false);
            var group=root.gameObject.AddComponent<LODGroup>();
            // The cross street spans both sides of House. Keep its relief close
            // to the pavement and use the reflective panes across the district.
            float threshold=parent==cross?.40f:.28f;
            group.SetLODs(new[]{new LOD(threshold,close),new LOD(0,far.GetComponentsInChildren<Renderer>())});
            group.RecalculateBounds();
            group.size=10;
        }
        LandmarkDetails(detail,northWindows,unit,enamel,glass);
        BuildWatermill(detail,south,glass);
        Debug.Log($"Street facades windows={windowCount} blocks={blocks.Count} doors={doorCount} plinths={bases} lintels={lintels}");
    }

    // What OplooWindow draws behind the pane: number of the room, middle of the pane from its left wall
    // and from its floor, and the room's width. Near and distant panes get the same room.
    static Vector4 StreetRoom(Opening window)
    {
        var p=window.Item1;
        float number=Mathf.Repeat(Mathf.Sin(p.x*12.9898f+p.y*37.719f+p.z*78.233f)*437.585f,1)*.98f+.01f;
        float width=3.3f+.9f*Mathf.Repeat(number*7,1);
        return new(number,width*Mathf.Lerp(.38f,.62f,Mathf.Repeat(number*13,1)),1.5f,width);
    }

    static void BuildWindowBatch(Transform root,IEnumerable<Opening> layout,Mesh unit,Material enamel,Material glass,
        bool distant=false,System.Func<Opening,Vector4> room=null,bool breaks=true)
    {
        var vertices=new List<Vector3>();
        var uv=new List<Vector4>();
        var rooms=new List<Vector4>();
        var indices=new List<int>();
        // The glass between the bars. Every part of it breaks on its own.
        var lights=new List<Vector3>();
        var behindLights=new List<Vector4>();
        var lightIndices=new List<int>();
        var rails=new List<CombineInstance>();
        foreach(var opening in layout)
        {
            var (centre,normal,w,h,panes)=opening;
            var behind=room==null?Vector4.zero:room(opening);
            var rotation=Quaternion.LookRotation(normal);
            Vector3 Point(float x,float y,float depth) => centre+rotation*new Vector3(x,y,depth);
            void Rail(float x,float y,float width,float height,float back,float front)
            {
                rails.Add(new CombineInstance{mesh=unit,transform=Matrix4x4.TRS(
                    Point(x,y,(back+front)*.5f),rotation,new Vector3(width,height,front-back))});
            }
            if(!distant && panes>0)
            {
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
            }
            // From afar the baked bars do, but their stone sills are far darker than these painted ones.
            else if(panes>0) Rail(0,-h/2-.012f,w+.18f,.09f,0,.214f);

            float glassWidth=distant && panes>0?w-StreetWindows.WidthTrim:w;
            float glassHeight=distant && panes>0?h-StreetWindows.HeightTrim:h;
            int start=vertices.Count;
            void Corner(float x,float y)
            {
                vertices.Add(Point(x*glassWidth,y*glassHeight,distant?.058f:.088f));
                uv.Add(new Vector4(x+.5f,y+.5f,glassWidth,glassHeight));
                rooms.Add(behind);
            }
            Corner(-.5f,-.5f); Corner(.5f,-.5f); Corner(.5f,.5f); Corner(-.5f,.5f);
            indices.AddRange(new[]{start,start+1,start+2,start,start+2,start+3});
            if(!breaks) continue;
            void Light(float left,float right,float low,float high)
            {
                int first=lights.Count;
                foreach(var (x,y) in new[]{(left,low),(right,low),(right,high),(left,high)}) lights.Add(Point(x,y,distant?.058f:.088f));
                // The room is measured from the middle of the glass.
                var place=Glazing.Room(opening.Item1,behind,glassHeight);
                place.y+=(left+right)*.5f;place.z+=(low+high)*.5f;
                for(int k=0;k<4;k++) behindLights.Add(place);
                lightIndices.AddRange(new[]{first,first+1,first+2,first,first+2,first+3});
            }
            float halfWide=glassWidth*.5f,halfHigh=glassHeight*.5f;
            if(!distant){halfWide=Mathf.Min(halfWide,w*.5f-.089f);halfHigh=Mathf.Min(halfHigh,h*.5f-.089f);}
            if(panes<=0){Light(-halfWide,halfWide,-halfHigh,halfHigh);continue;}
            float bar=h*.235f;
            Light(-halfWide,halfWide,bar+.032f,halfHigh);
            for(int j=0;j<panes;j++)
                Light(j==0?-halfWide:w*((float)j/panes-.5f)+.024f,j==panes-1?halfWide:w*((float)(j+1)/panes-.5f)-.024f,-halfHigh,bar-.032f);
        }
        void Attach(Mesh mesh,Material material)
        {
            var node=Group(root,mesh.name,Vector3.zero);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var painter=node.gameObject.AddComponent<MeshRenderer>();
            painter.sharedMaterial=material;
            if(distant) painter.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            mesh.UploadMeshData(true);
        }
        if(rails.Count>0)
        {
            var frames=new Mesh{name="Painted window casings"};
            frames.CombineMeshes(rails.ToArray());
            Attach(frames,enamel);
        }
        var windows=new Mesh{name="Street glazing"};
        windows.SetVertices(vertices);
        windows.SetUVs(0,uv);
        // Panes without a room keep the plain dark behind their curtains.
        windows.SetUVs(1,rooms);
        windows.SetTriangles(indices,0);
        windows.RecalculateNormals();
        Attach(windows,glass);
        if(breaks) Glazing.Add(root,lights,lightIndices,i=>behindLights[i],blind:glass.GetFloat("_Blinds")>.5f);
    }
}
