using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

// The outside of Sint Matthias and the Sacred Heart statue, built by tools/church. The baked
// scene still holds the rooms, the nave and the collision. Its old tower dressing is removed here.
internal static class ChurchExterior
{
    const string Nave="BAG 1702100000004500";
    // Middle of the statue and the direction it looks, seen from the church: u along the nave, w to the left.
    internal static readonly Vector3 Statue=new(5,0,18.5f);
    static readonly Vector3 Look=new Vector3(-Mathf.Cos(28*Mathf.Deg2Rad),0,-Mathf.Sin(28*Mathf.Deg2Rad));

    static Vector3 Local(Vector3 p)
    {
        p-=NightWatch.SurveyChurch;
        return new(Vector3.Dot(p,NightWatch.Nave),p.y,Vector3.Dot(p,NightWatch.Aisle));
    }
    static Vector3 World(Vector3 p)=>NightWatch.SurveyChurch+p.x*NightWatch.Nave+p.y*Vector3.up+p.z*NightWatch.Aisle;

    // Does the new exterior take the place of this baked triangle?
    static bool Replaced(string batch,Vector3 a,Vector3 b,Vector3 c)
    {
        var q=(a+b+c)/3;
        float side=Mathf.Abs(q.z),reach=Mathf.Max(Mathf.Abs(q.x),side);
        // The rail of the choir loft, which has a gap now: see BuildLoft.
        if(batch=="Oak" && Mathf.Abs(q.x-1)<.09f && q.y>5.4f && q.y<6.6f && q.z> -1.02f && q.z<2.62f) return true;
        if(q.x>3 && q.x<33)
        {
            // The coloured blocks inside the nave, see BuildChurchGlass.
            if(side>4.94f && side<5.25f && q.y>1.95f && q.y<7.8f && batch is "Gold" or "MillRed" or "Pane" or "Ink") return true;
            // Outside, a second sheet hid the lower half of each window, so it had another colour than its arch.
            if(batch=="Pane" && side>3.3f && Mathf.Max(a.y,b.y,c.y)-Mathf.Min(a.y,b.y,c.y)>1.45f) return true;
        }
        if(q.x*q.x+q.z*q.z>196 && batch!="Timber") return false;
        bool Around(float u,float w,float r)=>(q.x-u)*(q.x-u)+(q.z-w)*(q.z-w)<r*r;
        switch(batch)
        {
            case "Copper": return q.y>2;
            case "Door": return q.y>30;
            case "SlateTrim": return q.y>6;
            case "Timber":
                // The nave ceiling ran on past both sides of the tower.
                if(Mathf.Abs(a.y-9.3f)<.14f && Mathf.Abs(b.y-9.3f)<.14f && Mathf.Abs(c.y-9.3f)<.14f &&
                    Mathf.Max(a.x,b.x,c.x)<32.76f && Mathf.Min(a.x,b.x,c.x)>-4 && side<6) return true;
                break;
            case "Glass": case "Frame": case "Pane": case "Gold": case "MillRed": case "Ink":
            case "Limestone": case "Sill": case "Plinth": case "MillBase": break;
            default: return false;
        }
        if(q.y<.06f) return false;
        bool chapel=q.z>3.07f && Around(2.5f,4.82f,2.95f) && (q.x<2.9f || q.z>5.35f && q.x<4.95f);
        bool turret=q.z< -3.07f && Around(1.08f,-4,1.75f) && q.x<2.9f;
        if(chapel || turret) return true;
        // The west wall and the first pillars of the nave stay.
        if(batch=="Timber" || reach>4.7f || q.x>2.9f && side>2.6f && side<5.3f && q.y<9.4f) return false;
        if(batch=="MillBase") return reach>3.34f && (q.x<3.2f || q.y>9.4f) || q.y>20.25f;
        return reach>3.07f;
    }

    // Collapses replaced triangles in place, because the facade batches are read in blocks of six.
    internal static bool Strip(string batch,Vector3[] points,int[] triangles,int count)
    {
        bool any=false;
        for(int i=0;i<count;i+=3)
        {
            var a=points[triangles[i]];
            if(a.z<120 || a.z>175) continue;
            if(!Replaced(batch,Local(a),Local(points[triangles[i+1]]),Local(points[triangles[i+2]]))) continue;
            triangles[i+1]=triangles[i+2]=triangles[i];
            any=true;
        }
        return any;
    }

    // The surveyed porch, turret and flat tower roof are only needed for collision.
    static void TrimNave()
    {
        var filter=GameObject.Find(Nave).GetComponent<MeshFilter>();
        var mesh=Object.Instantiate(filter.sharedMesh);
        mesh.name=Nave+" trimmed";
        var points=mesh.vertices;
        List<Vector3> spots=new(points),facing=new(mesh.normals);
        var grain=new List<Vector2>(mesh.uv);
        var tangents=new List<Vector4>(mesh.tangents);
        var parts=new List<int>[mesh.subMeshCount];
        for(int part=0;part<mesh.subMeshCount;part++)
        {
            var kept=new List<int>();
            var all=mesh.GetTriangles(part);
            for(int i=0;i<all.Length;i+=3)
            {
                var q=Local((points[all[i]]+points[all[i+1]]+points[all[i+2]])/3);
                if(q.x<2.95f && (part==1 || Mathf.Abs(q.z)>2.5f)) continue;
                // BuildChurchRoof covers the walls with tiles of its own. Only the low flat roofs stay.
                if(q.x>=2.95f && q.y>(part==1?5.2f:9.5f)) continue;
                for(int j=0;j<3;j++) kept.Add(all[i+j]);
            }
            parts[part]=ChurchHole.Cut(kept,spots,facing,grain,tangents,Local,8.9f);
        }
        mesh.SetVertices(spots);
        if(facing.Count>0) mesh.SetNormals(facing);
        if(grain.Count>0) mesh.SetUVs(0,grain);
        if(tangents.Count>0) mesh.SetTangents(tangents);
        for(int part=0;part<parts.Length;part++) mesh.SetTriangles(parts[part],part);
        mesh.UploadMeshData(true);
        filter.sharedMesh=mesh;
        // The laser survey has no colours. Duller brick, so that nave and tower are one church.
        var wall=new Material(filter.GetComponent<MeshRenderer>().sharedMaterials[0]){name="Nave brick"};
        wall.color*=new Color(.78f,.74f,.68f);
        var looks=filter.GetComponent<MeshRenderer>().sharedMaterials;
        looks[0]=wall;
        filter.GetComponent<MeshRenderer>().sharedMaterials=looks;
    }

    static Material Finish(Transform detail,string name)
    {
        (string source,Color tint,float smoothness) look=name switch {
            "TowerBrick"=>("MillBase",new(.74f,.72f,.66f),-1),
            "DarkBrick"=>("MillBase",new(.48f,.44f,.42f),-1),
            "WarmBrick"=>("MillBase",new(.92f,.84f,.70f),-1),
            // The plaster and oak textures are dark, so these tints go above one.
            "TowerStone"=>("Render",new(1.19f,1.16f,1.12f),-1),
            "Lead"=>("Render",new(.55f,.56f,.55f),-1),
            "Gravel"=>("Render",new(1.52f,1.58f,1.71f),-1),
            "ChapelTile"=>("Slate",new(.50f,.44f,.40f),-1),
            "SpireSlate"=>("Slate",new(.30f,.32f,.37f),-1),
            "PortalOak"=>("Oak",new(1.25f,1.06f,.80f),-1),
            "LeadGlass"=>("Glass",new(.13f,.17f,.20f),.7f),
            "StatueStone"=>("Render",new(1.46f,1.31f,1.02f),.16f),
            _=>(name,Color.clear,-1)
        };
        var source=detail.Find(look.source).GetComponent<MeshRenderer>().sharedMaterial;
        if(look.tint==Color.clear) return source;
        var finish=new Material(source){name=name,color=look.tint};
        if(look.smoothness>=0) finish.SetFloat("_Smoothness",look.smoothness);
        return finish;
    }

    static readonly Dictionary<string,Material> finishes=new();
    internal static Material Finished(string name)=>finishes[name];

    static List<Renderer> Load(string file,Transform parent,Transform detail)
    {
        var made=new List<Renderer>();
        using var data=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Church/"+file).bytes));
        if(new string(data.ReadChars(4))!="OPCH") throw new InvalidDataException(file);
        for(int parts=data.ReadInt32();parts>0;parts--)
        {
            string name=data.ReadString();
            int points=data.ReadInt32(),corners=data.ReadInt32();
            Vector3 Three()=>new(data.ReadSingle(),data.ReadSingle(),data.ReadSingle());
            var at=new Vector3[points];
            var normals=new Vector3[points];
            var uv=new Vector2[points];
            var triangles=new int[corners];
            // Positions are survey metres. Keep the mesh around the church so its bounds and shadows stay precise.
            for(int i=0;i<points;i++) at[i]=Three()-NightWatch.SurveyChurch;
            for(int i=0;i<points;i++) normals[i]=Three();
            for(int i=0;i<points;i++) uv[i]=new(data.ReadSingle(),data.ReadSingle());
            for(int i=0;i<corners;i++) triangles[i]=data.ReadInt32();
            // The ceiling of the nave.
            if(file=="church" && name=="Timber")
            {
                List<Vector3> spots=new(at),facing=new(normals);
                var grain=new List<Vector2>(uv);
                triangles=ChurchHole.Cut(new(triangles),spots,facing,grain,new(),p=>Local(p+NightWatch.SurveyChurch),8.9f).ToArray();
                at=spots.ToArray();normals=facing.ToArray();uv=grain.ToArray();points=at.Length;
            }
            // The root around the tower broke a corner off the parapet, see BuildBrokenParapet.
            if(file=="church" && name is "TowerBrick" or "TowerStone" or "DarkBrick" or "WarmBrick")
            {
                List<Vector3> spots=new(at),facing=new(normals);
                var grain=new List<Vector2>(uv);
                triangles=ChurchParapet.Cut(triangles,spots,facing,grain,p=>Local(p+NightWatch.SurveyChurch));
                at=spots.ToArray();normals=facing.ToArray();uv=grain.ToArray();points=at.Length;
            }
            var mesh=new Mesh{name=file+" "+name,indexFormat=points>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(at);
            mesh.SetNormals(normals);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            var node=new GameObject(mesh.name);
            node.transform.SetParent(parent,false);
            node.AddComponent<MeshFilter>().sharedMesh=mesh;
            if(name=="LeadGlass") Glazing.Add(node.transform,at,triangles);
            var renderer=node.AddComponent<MeshRenderer>();
            if(!finishes.TryGetValue(name,out var finish) || !finish) finishes[name]=finish=Finish(detail,name);
            renderer.sharedMaterial=finish;
            made.Add(renderer);
        }
        return made;
    }

    static GameObject Solid(Transform parent,string name,Vector3 centre,Vector3 size,Vector3 along)
    {
        var node=new GameObject(name);
        node.transform.SetParent(parent,false);
        node.transform.SetPositionAndRotation(World(centre),Quaternion.LookRotation(along));
        node.AddComponent<BoxCollider>().size=size;
        return node;
    }

    // The surveyed west wall runs through the choir loft, just in front of the brickwork that shows. It
    // only collides from outside, so a player could step through it and not get back. This wall fills the gap.
    static void LoftWall(Transform walls,Material brick)
    {
        var centre=new Vector3(-2.29f,7.33f,0);
        var size=new Vector3(.58f,3.94f,5.28f);
        var node=Solid(walls,"Church loft wall",centre,size,NightWatch.Aisle);
        var half=size*.5f;
        var points=new Vector3[]{new(half.x,-half.y,half.z),new(half.x,-half.y,-half.z),new(half.x,half.y,-half.z),new(half.x,half.y,half.z)};
        // Same brick size as the baked walls around it, see OplooBuild.ProjectUV.
        var uv=System.Array.ConvertAll(points,p=>{var q=World(centre+p);return new Vector2(q.z,q.y)*.5f;});
        var mesh=new Mesh{name="Church loft wall",vertices=points,uv=uv,triangles=new[]{0,1,2,0,2,3}};
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.UploadMeshData(true);
        node.AddComponent<MeshFilter>().sharedMesh=mesh;
        node.AddComponent<MeshRenderer>().sharedMaterial=brick;
    }

    // Call before CompactVillage reads the scene. It shifts everything with a collider.
    internal static void Build()
    {
        // The first glass of the village is that of the church.
        Glazing.Begin();
        var detail=GameObject.Find("Village street detail").transform;
        TrimNave();
        // This collider sits inside the tower wall. It makes the compact layout move the whole group.
        var root=new GameObject("Sint Matthias exterior").transform;
        root.position=NightWatch.SurveyChurch;
        var anchor=root.gameObject.AddComponent<BoxCollider>();
        anchor.center=Vector3.up*21.2f;
        anchor.size=new(4,1,4);
        Load("church",root,detail);
        Load("memorial",root,detail);
        var figure=new GameObject("Sacred Heart statue").transform;
        figure.SetParent(root,false);
        var near=Load("statue",figure,detail);
        var far=Load("statue_far",figure,detail);
        var levels=figure.gameObject.AddComponent<LODGroup>();
        levels.SetLODs(new[]{new LOD(.10f,near.ToArray()),new LOD(.006f,far.ToArray())});
        levels.RecalculateBounds();

        // Boxes that move on their own, so none of them may hang under the anchored group.
        var walls=new GameObject("Sint Matthias walls").transform;
        var aisle=NightWatch.Aisle;
        foreach(float side in new[]{-1f,1f})
        {
            // Both sides of the portal, the corner piers and the thicker side walls.
            Solid(walls,"Church portal",new(-3.45f,3.2f,side*2.13f),new(.42f,6.4f,1.06f),aisle);
            Solid(walls,"Church pier",new(-3.6f,3.2f,side*3.14f),new(.64f,6.4f,1.08f),aisle);
            Solid(walls,"Church pier",new(-3.13f,3.2f,side*3.46f),new(1.08f,6.4f,.92f),aisle);
            float end=side>0?.3f:-.2f;
            Solid(walls,"Church side wall",new((end-3.2f)*.5f,3.2f,side*3.28f),new(end+3.2f,6.4f,.56f),aisle);
        }
        LoftWall(walls,detail.Find("MillBase").GetComponent<MeshRenderer>().sharedMaterial);
        // One solid block covers the pedestal, the fence and the shrubs. It is too tall to climb,
        // and it leaves no corner that a player can enter and the infected cannot.
        var look=NightWatch.Nave*Look.x+aisle*Look.z;
        Solid(walls,"Sacred Heart statue",Statue+new Vector3(0,1.6f,0)-Look*.80f,new(2.9f,3.2f,2.95f),look);
        Inscribe(root,look);
        Physics.SyncTransforms();
    }

    // The marble plaques, as on the real pedestal.
    static void Inscribe(Transform root,Vector3 look)
    {
        var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if(!font) return;
        void Plaque(float turn,string text,float size)
        {
            var n=Quaternion.AngleAxis(turn,Vector3.up)*look;
            var label=new GameObject("Statue inscription").AddComponent<TextMesh>();
            label.transform.SetParent(root,false);
            label.transform.SetPositionAndRotation(World(Statue)+Vector3.up*.43f+n*.596f,Quaternion.LookRotation(-n));
            label.font=font;
            label.fontSize=64;
            label.characterSize=size;
            label.anchor=TextAnchor.MiddleCenter;
            label.alignment=TextAlignment.Center;
            label.lineSpacing=1.25f;
            label.color=new Color(.13f,.12f,.11f);
            label.text=text;
            // RewardView.DrapeAll gives every world label its depth-tested face.
            label.GetComponent<MeshRenderer>().sharedMaterial=font.material;
        }
        Plaque(0,"TER\nHERINNERING\nAAN HET\nZILVEREN\nPRIESTERFEEST\n17 JUNI 1930",.0060f);
        Plaque(60,"KOMT\nALLEN\nTOT\nMIJ",.0088f);
    }
}
