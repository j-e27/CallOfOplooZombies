using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Opening = System.ValueTuple<UnityEngine.Vector3,UnityEngine.Vector3,float,float,int>;

public sealed partial class WatchView
{
    // Puts the Watermolen, its bridges and Tôntje d'n Dwerg in place of the surveyed box.
    void BuildWatermill(Transform detail,Transform south,Material glass)
    {
        var survey=GameObject.Find(Watermill.Survey);
        if(survey==null) return;
        // The surveyed walls stay as the collider, because the new ones stand on the same outline.
        survey.GetComponent<MeshRenderer>().enabled=false;
        foreach(var old in Object.FindObjectsByType<BoxCollider>())
            if(old.name is "Wheel" or "Handrail" && Watermill.Replaces(old.transform.position))
                old.gameObject.SetActive(false);

        Material Surface(string name)=>detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
        // The street detail has no batch of roof tiles, so they come from the surveyed houses.
        Material RoofTiles()
        {
            foreach(var building in Object.FindObjectsByType<MeshRenderer>())
                foreach(var finish in building.sharedMaterials)
                    if(finish!=null && finish.name=="Tile") return finish;
            return Surface("House");
        }
        Material Paint(string surface,float r,float g,float b,float smoothness=-1,float metal=-1)
        {
            var paint=Tint(surface=="Tile"?RoofTiles():Surface(surface),new Color(r,g,b));
            if(smoothness>=0) paint.SetFloat("_Smoothness",smoothness);
            if(metal>=0) paint.SetFloat("_Metallic",metal);
            return paint;
        }
        Material Finish(string part)=>part switch
        {
            "Brick"=>Paint("House",.80f,.70f,.66f),
            "Gable"=>Paint("House",.93f,.76f,.70f),
            "Base"=>Paint("House",.56f,.52f,.50f),
            "Header"=>Paint("House",.74f,.60f,.56f),
            "Stone"=>Paint("Limestone",.42f,.38f,.36f),
            "White"=>Paint("Ivory",.93f,.92f,.88f),
            "Red"=>Paint("MillRed",.54f,.13f,.10f),
            "Trim"=>Paint("MillRed",.60f,.21f,.21f),
            "Tiles"=>Paint("Tile",.80f,.69f,.62f),
            "Paddle"=>Paint("Timber",.46f,.27f,.19f),
            // The red-brown of old iron comes from the paint, so it has no metal shine.
            "Rust"=>Paint("MillRed",.42f,.215f,.11f,.18f),
            "Timber"=>Surface("Timber"),
            "Bridge"=>Paint("Timber",.70f,.64f,.58f),
            // Painted steel, because bare metal turns black in the shade.
            "Steel"=>Paint("MillRed",.30f,.31f,.33f,.4f),
            "BenchSteel"=>Paint("MillRed",.30f,.31f,.33f,.4f),
            "BenchTimber"=>Paint("Timber",.70f,.64f,.58f),
            "Dark"=>Surface("Ink"),
            "Glass"=>glass,
            _=>Surface("Graphite")
        };
        var root=Group(south,"Watermolen",Vector3.zero);
        void Attach(Mesh mesh,Material finish)
        {
            var node=Group(root,mesh.name,Vector3.zero);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            node.gameObject.AddComponent<MeshRenderer>().sharedMaterial=finish;
        }
        var mill=new Watermill();
        int triangles=0;
        foreach(var (name,part) in mill.Parts)
        {
            var mesh=new Mesh{name="Watermolen "+name.ToLowerInvariant()};
            mesh.SetVertices(part.vertices);
            mesh.SetUVs(0,part.uv);
            mesh.SetTriangles(part.triangles,0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            Attach(mesh,Finish(name));
            if(name=="Glass") Glazing.Add(root,part.vertices,part.triangles);
            // His bench, which he tears loose when he wakes.
            if(name.StartsWith("Bench")) statue.Add(root.GetChild(root.childCount-1).gameObject);
            triangles+=part.triangles.Count/3;
        }
        var scorched=new Ruins(new List<Opening>(),VillageSurface("Rose"));
        for(int i=0;i<mill.Burnt.Count;i++) scorched.Soot(root,mill.Burnt[i].at,mill.Burnt[i].normal,mill.Burnt[i].half,11+i*7);
        scorched.Finish("watermill");
        foreach(var (name,centre,size,forward) in mill.Solids)
        {
            var solid=Group(root,name,centre);
            solid.localRotation=Quaternion.LookRotation(forward);
            solid.gameObject.AddComponent<BoxCollider>().size=size;
            if(name=="Dwarf bench")
            {
                // Keep players off the statue without intercepting bullets above the seat.
                solid.gameObject.layer=3;
                statue.Add(solid.gameObject);
            }
        }

        // Sculpted by tools/make_dwarf.py: X along the bench, Y up from the seat, Z to the front edge.
        var file=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Dwarf/dwarf").bytes));
        var points=new Vector3[file.ReadInt32()];
        var normals=new Vector3[points.Length];
        var uv=new Vector2[points.Length];
        var index=new int[file.ReadInt32()];
        Vector3 V()=>new(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());
        for(int i=0;i<points.Length;i++) { points[i]=V(); normals[i]=V(); uv[i]=new(file.ReadSingle(),file.ReadSingle()); }
        for(int i=0;i<index.Length;i++) index[i]=file.ReadUInt16();
        var figure=new Mesh{name="Tôntje d'n Dwerg"};
        figure.SetVertices(points);
        figure.SetNormals(normals);
        figure.SetUVs(0,uv);
        figure.SetTriangles(index,0);
        figure.RecalculateTangents();
        figure.UploadMeshData(true);
        var bronze=Tint(Surface("Bronze"),Color.white);
        bronze.mainTexture=Resources.Load<Texture2D>("Dwarf/dwarf_albedo");
        bronze.mainTextureScale=Vector2.one;
        bronze.SetTexture("_BumpMap",Resources.Load<Texture2D>("Dwarf/dwarf_normal"));
        bronze.SetFloat("_BumpScale",1);
        bronze.SetFloat("_Metallic",.35f);
        bronze.SetFloat("_Smoothness",.42f);
        Attach(figure,bronze);
        var seat=root.GetChild(root.childCount-1);
        var along=(Watermill.BenchFoot-Watermill.BenchEnd).normalized;
        seat.localPosition=Watermill.BenchEnd+Vector3.up*Watermill.BenchTop;
        seat.localRotation=Quaternion.LookRotation(Vector3.Cross(along,Vector3.up));
        statue.Add(seat.gameObject);
        Debug.Log($"Watermolen triangles={triangles+index.Length/3} parts={mill.Parts.Count} solids={mill.Solids.Count}");
    }
}

internal sealed partial class HouseVerge
{
    // Keep the wheel gable, mill path and Grotestraat footway clear.
    // Call after the baked crowns were surveyed, so those still disappear.
    internal static void MoveTrees()
    {
        foreach(var trunk in Object.FindObjectsByType<CapsuleCollider>())
        {
            if(trunk.name!="Trunk") continue;
            var p=trunk.transform.position;
            if(p.x< -24 && p.x> -39 && p.z< -73 && p.z> -77)
                trunk.transform.position=new(-28,p.y,-69);
            else if(Near(p,34.39f,-125.7f)) trunk.transform.position=new(22.4f,p.y,-131f);
            else if(Near(p,11.46f,-94.18f)) trunk.transform.position=new(8.5f,p.y,-88.2f);
        }
    }
    static bool Near(Vector3 p,float x,float z)=>Mathf.Abs(p.x-x)<.5f && Mathf.Abs(p.z-z)<.5f;

    // The copper beech hedge along the road and the growth on the banks of the mill pond.
    void Pond()
    {
        var beech=LeafMaterial(Surface("OplooFoliageHedge"),3,new Color(1.5f,.68f,.55f));
        var core=new Material(Surface("Hedge"));
        core.SetColor("_BaseColor",new Color(.30f,.16f,.11f));
        var inside=new Batch();
        var line=Watermill.Hedge;
        const float width=.62f,height=.88f;
        for(int i=1;i<line.Length;i++)
        {
            Vector3 a=line[i-1],b=line[i],along=(b-a).normalized,across=Vector3.Cross(up,along);
            float length=(b-a).magnitude;
            // A car went through the hedge here, into the pond. Nobody can follow it.
            if(i==5)
            {
                Grow(a,WatchView.PondGap-along*1.45f);
                Grow(WatchView.PondGap+along*1.45f,b);
            }
            else Grow(a,b);
            var wall=new GameObject("Pond hedge").AddComponent<BoxCollider>();
            wall.transform.SetParent(root,false);
            wall.transform.SetPositionAndRotation((a+b)*.5f+up*.6f,Quaternion.LookRotation(along));
            wall.size=new(width,1.2f,length);
        }
        void Grow(Vector3 a,Vector3 b)
        {
            Vector3 along=(b-a).normalized,across=Vector3.Cross(up,along);
            float length=(b-a).magnitude;
            var near=new Batch();
            var far=new Batch();
            void Core(Vector3 n,Vector3 centre,Vector3 right,Vector3 rise)=>
                inside.Quad(centre-right-rise,centre+right-rise,centre+right+rise,centre-right+rise,n,n,length,1);
            var middle=(a+b)*.5f;
            Vector3 run=along*(length*.5f),half=across*(width*.5f-.05f),lift=up*(height*.5f-.03f);
            Core(across,middle+half+lift,-run,lift);
            Core(-across,middle-half+lift,run,lift);
            Core(up,middle+lift*2,run,-half);
            Core(along,b+lift,half,lift);
            Core(-along,a+lift,-half,lift);
            for(float x=.06f;x<length;x+=.15f)
            {
                var p=a+along*x;
                foreach(int side in new[]{-1,1})
                    for(float y=.1f;y<height;y+=.17f)
                        near.Clip(p+across*(side*(width*.5f+Range(-.05f,.03f)))+up*(y+Range(-.05f,.05f)),across*side,Range(.18f,.25f),random);
                for(int j=-1;j<=1;j++)
                    near.Clip(p+up*(height+Range(-.03f,.04f))+across*(j*width*.34f),up,Range(.18f,.25f),random);
            }
            for(float x=.2f;x<length;x+=.42f)
            {
                foreach(int side in new[]{-1,1}) far.Clip(a+along*x+across*(side*width*.5f)+up*.46f,across*side,.42f,random);
                far.Clip(a+along*x+up*height,up,.38f,random);
            }
            foreach(var end in new[]{a,b})
                for(int j=0;j<26;j++) near.Clip(end+across*Range(-width*.5f,width*.5f)+up*Range(.1f,height),(end-middle).normalized,.23f,random);
            Leaves("Pond hedge",near,far,beech);
        }
        inside.Attach(root,"Pond hedge core",core);

        var reed=new Material(Surface("OplooFoliageGrass"));
        reed.SetColor("_BaseColor",new Color(.60f,.63f,.44f));
        void Bank(Vector3[] shore,float step,float low,float high,float deep,float gap=-.72f)
        {
            var near=new Batch();
            var far=new Batch();
            int count=0;
            for(int i=1;i<shore.Length;i++)
            {
                Vector3 a=shore[i-1],b=shore[i],along=(b-a).normalized,across=Vector3.Cross(up,along);
                for(float x=0;x<(b-a).magnitude;x+=step)
                {
                    // Open patches keep the shore from looking planted.
                    if(Mathf.Sin(x*.9f+i*2.1f)<gap) continue;
                    var p=a+along*(x+Range(-.1f,.1f))+across*Range(-deep,deep);
                    float h=Range(low,high)*(.85f+.15f*Mathf.Sin(x*1.7f));
                    float turn=Range(0,3.14f);
                    for(int j=0;j<2;j++) near.Card(p+up*h*.48f,Radial(turn+j*1.57f)*h*.42f,up*h*.52f,up);
                    if(count++%2==0) far.Card(p+up*h*.48f,along*h*.62f,up*h*.52f,up);
                }
            }
            Leaves("Pond reeds",near,far,reed);
        }
        Bank(Watermill.Reeds,.16f,.55f,1.05f,.4f);
        // Dense clumps where you come close to the water.
        Bank(new Vector3[]{new(17.6f,0,-94.4f),new(20.9f,0,-97.2f),new(24.2f,0,-99.4f)},.12f,.6f,1.15f,.5f);
        // On the far side three loose clumps, not a row.
        Bank(Watermill.West,.16f,.3f,.8f,.42f,.34f);
    }
}
