using System.Collections.Generic;
using UnityEngine;

// The survey gives every house a roof without thickness that stops exactly at the walls. This adds what
// makes the outline of a Dutch house: eaves with gutters and downpipes, bargeboards, ridge tiles and chimneys.
public sealed partial class WatchView
{
    sealed partial class HouseMesh
    {
        // Lies flat on the roof plane and carries on the pattern of the survey roof next to it.
        public void RoofFace(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n)
        {
            int start=vertices.Count;
            Face(a,b,c,d,n);
            for(int i=start;i<vertices.Count;i++)
            {
                var p=vertices[i];
                uv[i]=.5f*(Mathf.Abs(n.x)>Mathf.Abs(n.z)?new Vector2(p.z,p.x):new Vector2(p.x,p.z));
            }
        }
    }

    const string SurveyMill="BAG 1702100000003679",SurveyChurch="BAG 1702100000004500";

    sealed class RoofBatch
    {
        internal HouseMesh roof,paint,zinc,stack,stone;
    }

    void BuildRoofs(CompactVillage village)
    {
        var f=EdgeFinishes();
        var white=VillageSurface("Ivory");
        int houses=0,gutters=0,chimneys=0;
        // Every combination of brick and tiles in a block shares the boards, gutters and chimney caps.
        var batches=new Dictionary<(Transform parent,int x,int z),Dictionary<(string name,Material look),HouseMesh>>();
        foreach(var survey in Object.FindObjectsByType<MeshRenderer>())
        {
            string name=survey.name;
            if(!survey.enabled || !name.StartsWith("BAG ") || name==SurveyMill || name==SurveyChurch || name==Watermill.Survey) continue;
            var mesh=survey.GetComponent<MeshFilter>().sharedMesh;
            var skin=survey.sharedMaterials;
            if(!mesh || mesh.subMeshCount<2 || skin.Length<2) continue;
            // Only group survey meshes in world coordinates with the same map movement.
            var p=survey.bounds.center;
            var parent=survey.transform;
            if(parent.localToWorldMatrix==Matrix4x4.identity && village!=null)
                parent=village.RoofParent(parent,lookRoot,middleWindows,northWindows);
            var key=(parent,Mathf.FloorToInt(p.x/32),Mathf.FloorToInt(p.z/32));
            if(!batches.TryGetValue(key,out var block)) batches[key]=block=new();
            HouseMesh Part(string part,Material look)
            {
                if(!block.TryGetValue((part,look),out var mine)) block[(part,look)]=mine=new HouseMesh();
                return mine;
            }
            var (rows,stacks)=Roof(mesh,new RoofBatch{roof=Part("Roof tiles",skin[1]),paint=Part("Painted boards",white),
                zinc=Part("Gutters",f.zinc),stack=Part("Chimneys",skin[0]),stone=Part("Roof metal",f.iron)});
            gutters+=rows;
            chimneys+=stacks;
            houses++;
        }
        foreach(var (key,block) in batches)
        {
            var node=Group(key.parent,"Roof edges",Vector3.zero);
            foreach(var ((name,look),part) in block) part.Attach(node,name,look,name is "Roof tiles" or "Chimneys");
            FadeOut(node,.02f);
        }
        Debug.Log($"Roof edges houses={houses} gutters={gutters} chimneys={chimneys} batches={batches.Count}");
    }

    static (int gutters,int chimneys) Roof(Mesh mesh,RoofBatch batch)
    {
        var up=Vector3.up;
        var points=mesh.vertices;
        var indices=mesh.GetTriangles(1);
        // The survey is a loose heap of triangles. Edges belong together when their ends are in the same place.
        var edges=new Dictionary<(Vector3Int,Vector3Int),List<(Vector3 a,Vector3 b,Vector3 n,Vector3 rest)>>();
        static Vector3Int Key(Vector3 p)=>Vector3Int.RoundToInt(p*40);
        for(int i=0;i+2<indices.Length;i+=3)
        {
            for(int j=0;j<3;j++)
            {
                Vector3 a=points[indices[i+j]],b=points[indices[i+(j+1)%3]],c=points[indices[i+(j+2)%3]];
                var n=Vector3.Cross(b-a,c-a).normalized;
                if(n.y<0) n=-n;
                if(n.y<.15f) continue;
                Vector3Int p=Key(a),q=Key(b);
                if(p==q) continue;
                var key=p.x!=q.x?p.x<q.x:p.y!=q.y?p.y<q.y:p.z<q.z;
                var edge=key?(p,q):(q,p);
                if(!edges.TryGetValue(edge,out var list)) edges[edge]=list=new();
                list.Add((a,b,n,c));
            }
        }
        HouseMesh roof=batch.roof,paint=batch.paint,zinc=batch.zinc,stack=batch.stack,stone=batch.stone;
        int gutters=0,chimneys=0;
        float bestRidge=3.2f;
        (Vector3 a,Vector3 b) ridge=default;
        // The loose edges, and at every corner the ones that meet there: a corner has to close.
        var rims=new List<(Vector3 a,Vector3 b,Vector3 n,Vector3 outwards,Vector3 flat)>();
        var corners=new Dictionary<Vector3Int,List<int>>();
        static bool Eaves(Vector3 a,Vector3 b)=>Mathf.Abs((b-a).normalized.y)<.12f;
        foreach(var shared in edges.Values)
        {
            var (a,b,n,rest)=shared[0];
            float length=(b-a).magnitude;
            if(length<.45f) continue;
            var along=(b-a)/length;
            if(shared.Count>1)
            {
                // Ridges and hips: both sides fall away from the edge.
                var other=shared[1];
                if(Vector3.Dot(n,other.n)>.965f || Vector3.Dot(rest-a,other.n)>-.01f || Vector3.Dot(other.rest-a,n)>-.01f) continue;
                int count=Mathf.Max(1,Mathf.RoundToInt(length/.38f));
                var top=(n+other.n).normalized;
                for(int i=0;i<count;i++)
                {
                    // Each tile lies over the end of the next.
                    Vector3 p=Vector3.Lerp(a,b,(float)i/count)-top*.055f,q=Vector3.Lerp(a,b,(i+1.12f)/count)-top*.065f;
                    roof.Bar(p,q,.125f,6);
                }
                if(Mathf.Abs(along.y)<.05f && length>bestRidge && a.y<15){bestRidge=length;ridge=(a,b);}
                continue;
            }
            // Out from the roof, within its own plane.
            var outwards=Vector3.Cross(along,n).normalized;
            if(Vector3.Dot(outwards,rest-a)>0) outwards=-outwards;
            var flat=new Vector3(outwards.x,0,outwards.z);
            if(flat.sqrMagnitude<.04f) continue;
            flat.Normalize();
            var middle=(a+b)*.5f;
            // Not against a higher wall, and not where the neighbours' roof goes on.
            if(Physics.Raycast(middle-flat*.35f+up*.35f,flat,.75f,1)) continue;
            if(Physics.Raycast(middle+flat*.32f+up*.8f,Vector3.down,1.25f,1)) continue;
            // Nor where the wall below carries on above the edge.
            if(!Eaves(a,b) && Physics.Raycast(middle+flat*.4f+up*.5f,-flat,.6f,1)) continue;
            foreach(var end in new[]{a,b})
            {
                if(!corners.TryGetValue(Key(end),out var there)) corners[Key(end)]=there=new();
                there.Add(rims.Count);
            }
            rims.Add((a,b,n,outwards,flat));
        }
        for(int rim=0;rim<rims.Count;rim++)
        {
            var (a,b,n,outwards,flat)=rims[rim];
            float length=(b-a).magnitude;
            var along=(b-a)/length;
            var middle=(a+b)*.5f;
            // The neighbour at a corner: another eave, or a sloping edge.
            bool Meets(Vector3 end,bool eaves,out Vector3 way)
            {
                foreach(int i in corners[Key(end)])
                {
                    var next=rims[i];
                    way=next.flat;
                    if(i!=rim && next.n.y<=.975f && Eaves(next.a,next.b)==eaves) return true;
                }
                way=default;
                return false;
            }
            if(n.y>.975f)
            {
                // A flat roof ends in a low metal rim.
                stone.Box(middle+flat*.03f+up*.02f,along*(length+.06f),Vector3.Cross(along,flat).normalized*.16f,flat*.09f);
                continue;
            }
            if(Eaves(a,b))
            {
                const float Over=.26f;
                Vector3 c=a+outwards*Over,d=b+outwards*Over,under=-up*.13f;
                // Two eaves share a mitred corner. A gable board closes the other corners.
                float Mitre(Vector3 end)
                {
                    if(!Meets(end,true,out var way)) return 0;
                    float dot=Vector3.Dot(flat,way);
                    return dot is >.95f or <-.6f?0:Vector3.Dot(flat+way,along)/(1+dot)*Vector3.Dot(outwards,flat)*Over;
                }
                c+=along*Mitre(a);
                d+=along*Mitre(b);
                roof.RoofFace(a,b,d,c,n);
                paint.Face(a+flat*.01f+under,b+flat*.01f+under,d+under,c+under,Vector3.down);
                paint.Face(c,d,d+under,c+under,flat);
                foreach(var (end,edge,way) in new[]{(c,a,-along),(d,b,along)}) paint.Face(end,end+under,edge+under,edge,way);
                // A half-round gutter hangs just below the lowest tiles.
                Vector3 hang=flat*.075f-up*.055f;
                zinc.Tube(c+hang,d+hang,.07f,.07f,8);
                zinc.Tube(d+hang,c+hang,.07f,.07f,8);
                gutters++;
                if(length<3 || a.y<2.2f) continue;
                // The downpipe bends back to the wall and ends at the pavement.
                bool left=Mathf.Repeat(middle.x*3.7f+middle.z*1.9f,1)<.5f;
                var top=(left?c+along*.2f:d-along*.2f)+hang;
                var wall=(left?a+along*.2f:b-along*.2f)+flat*.065f;
                if(!Physics.Raycast(wall+flat*.4f-up*1.2f,-flat,.7f,1)) continue;
                Vector3 bend=new(wall.x,top.y-.42f,wall.z);
                zinc.Bar(top,top-up*.12f,.042f,8);
                zinc.Bar(top-up*.12f,bend,.042f,8);
                zinc.Bar(bend,new(wall.x,.05f,wall.z),.042f,8);
                for(float y=.9f;y<bend.y;y+=1.6f) zinc.Bar(new(wall.x,y,wall.z),new(wall.x,y+.05f,wall.z),.055f,8);
            }
            else
            {
                // Tiles stick out a little over the gable, above a painted board.
                const float Over=.11f;
                // Down to the lowest tiles of the eave beside it.
                bool falls=along.y<0;
                if(Meets(falls?b:a,true,out _))
                {
                    if(falls) b+=along*.26f;
                    else a-=along*.26f;
                    length+=.26f;
                    middle=(a+b)*.5f;
                }
                Vector3 c=a+outwards*Over,d=b+outwards*Over,down=-n*.05f;
                roof.RoofFace(a,b,d,c,n);
                roof.Face(c,d,d+down,c+down,flat);
                paint.Box(middle+outwards*.045f-n*.14f,along*length,n*.2f,outwards*.05f);
            }
        }
        if(ridge.a!=ridge.b)
        {
            var along=(ridge.b-ridge.a).normalized;
            float seed=Mathf.Repeat(ridge.a.x*1.31f+ridge.a.z*.77f,1);
            var turn=Quaternion.LookRotation(along);
            Vector3 x=turn*Vector3.right,z=turn*Vector3.forward;
            void Chimney(float t,float width)
            {
                var foot=Vector3.Lerp(ridge.a,ridge.b,t);
                float high=.85f+.35f*seed;
                stack.Box(foot+up*(high*.5f-.35f),x*.5f,up*(high+.7f),z*width);
                stack.Box(foot+up*(high-.09f),x*.58f,up*.13f,z*(width+.08f));
                stone.Box(foot+up*(high+.04f),x*.66f,up*.07f,z*(width+.16f));
                int pots=width>.7f?2:1;
                for(int i=0;i<pots;i++)
                {
                    var p=foot+up*(high+.07f)+z*((i-(pots-1)*.5f)*.4f);
                    roof.Tube(p,p+up*.3f,.115f,.09f,9);
                }
                chimneys++;
            }
            Chimney(seed<.5f?.14f:.86f,.55f+.4f*seed);
            if(bestRidge>9) Chimney(seed<.5f?.88f:.12f,.55f);
        }
        return (gutters,chimneys);
    }
}
