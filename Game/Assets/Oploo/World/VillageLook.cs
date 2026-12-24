using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Runtime dressing for the abandoned convoy, the millrace and the sandbag cover.
// Nothing here edits scene assets: the car shells and sandbag piles are extra renderers
// built from copies of the baked "Village street detail" triangles and drawn with the new
// shaders in Resources/ (OplooWreck, OplooFlood, OplooBurlap). Shared .mat files stay as they are.
public sealed partial class WatchView
{
    static readonly (Vector3 p,float yaw,string paint)[] Wrecks =
    {
        (new Vector3(-1.6f,.04f,-22.3f),-12,"SlateTrim"),
        (new Vector3(14,.05f,-32.2f),78,"MillRed"),
        (new Vector3(9,.03f,54),-7,"Sill"),
        (new Vector3(7,.03f,94),14,"SlateTrim"),
        (new Vector3(20,.03f,124),-22,"MillRed"),
        (new Vector3(-9,.04f,-47),-17,"MillGreen"),
        (new Vector3(16.45f,.04f,121),-14,"MillGreen"),
        (new Vector3(19,.04f,132),19,"SlateTrim"),
        (new Vector3(-31,.04f,-69),-48,"MillRed"),
        (new Vector3(32,.04f,-29.65f),76,"SlateTrim")
    };
    const int PaintSlot=0,GlassSlot=1,TrimSlot=2,RubberSlot=3,ChromeSlot=4,LampSlot=5,TailSlot=6,Slots=7;
    static readonly string[] WreckBatches={"Graphite","Ink","SlateTrim","MillRed","MillGreen","Sill","Ivory","Gold"};
    // Sandbag cover in car-local metres: side (x), along (z), turn added to the car heading,
    // and brick courses counted from the ground up.
    static readonly (int car,float side,float along,float turn,int[] courses)[] WreckSacks =
    {
        (0,1.25f,.10f,90,new[]{4,3}),
        (0,.30f,2.66f,4,new[]{2,1}),
        (1,-1.25f,-.35f,90,new[]{3,2}),
        (1,-.20f,2.66f,-4,new[]{3,2,1}),
        (2,1.25f,.10f,90,new[]{3,2}),
        (2,-.25f,2.66f,4,new[]{3,2,1}),
        (3,-1.25f,-.10f,90,new[]{4,3}),
        (3,.20f,2.66f,-4,new[]{2,1}),
        (4,1.25f,.05f,90,new[]{3,2}),
        (4,.20f,-2.66f,0,new[]{2,1}),
        (5,1.25f,0,90,new[]{3,2})
    };
    // Fixed piles: a cordon emplacement on the street edge and floodline sacks by the mill.
    // None of them carries a collider, so walking routes and pathing grids are unchanged.
    static readonly (Vector3 p,float yaw,int[] courses,bool wet)[] StreetSacks =
    {
        (new Vector3(11.2f,0,-36.35f),0,new[]{4,3},false),
        (new Vector3(27.4f,0,-36.35f),0,new[]{3,2,1},false),
        (new Vector3(-11.7f,0,-39.2f),90,new[]{4,3},true),
        (new Vector3(-11.5f,0,-42.4f),90,new[]{3,2,1},true),
        (new Vector3(-11.8f,0,-45.9f),90,new[]{4,3},true)
    };

    Transform lookRoot;
    Material streamLook;
    Lawn lawn;
    MeshFilter lookProbe;
    Mesh lookProbeMesh;
    bool lookCompact;
    float lookGust=1f;
    readonly List<Transform> wreckRoots=new();
    readonly List<Vector3> wreckOffsets=new();
    readonly List<bool> wreckDropped=new();

    // Call once from the WatchView constructor (after the fields exist) and tick
    // DrawVillageLook(Time.time) from VillageWalk.LateUpdate every frame.
    void BuildVillageLook(CompactVillage village)
    {
        if(lookRoot!=null) return;
        var detail=GameObject.Find("Village street detail");
        if(detail==null) return;
        lookRoot=Group(null,"Village look",Vector3.zero);
        var probe=detail.transform.Find("Graphite")??detail.transform.Find("Water");
        if(probe!=null)
        {
            lookProbe=probe.GetComponent<MeshFilter>();
            lookProbeMesh=lookProbe!=null?lookProbe.sharedMesh:null;
        }
        BuildWreckLook(detail.transform);
        BuildWindows(detail.transform,village);
        BuildEntrance(detail.transform);
        BuildInterior(detail.transform);
        HouseVerge.Build(lookRoot,detail.transform);
        DressStreets(detail.transform);
        BuildStreamLook(detail.transform);
        BuildSandbagLook();
        lawn=new Lawn(lookRoot,detail.transform);
        DrawVillageLook(Time.time);
    }

    // CompactVillage swaps the batch meshes when Survival starts; the shells follow the
    // same rule (cars inside the omitted strip vanish, northern cars take the same shift).
    public void DrawVillageLook(float time)
    {
        if(lookRoot==null) return;
        bool compact=lookProbe!=null&&lookProbeMesh!=null&&lookProbe.sharedMesh!=lookProbeMesh;
        if(compact!=lookCompact)
        {
            lookCompact=compact;
            lawn.Reset();
            if(middleWindows) middleWindows.gameObject.SetActive(!compact);
            if(northWindows) northWindows.localPosition=compact?CompactVillage.Shift:Vector3.zero;
            for(int i=0;i<wreckRoots.Count;i++)
            {
                var shell=wreckRoots[i];
                if(shell==null) continue;
                bool show=!(compact&&wreckDropped[i]);
                if(shell.gameObject.activeSelf!=show) shell.gameObject.SetActive(show);
                shell.localPosition=compact?wreckOffsets[i]:Vector3.zero;
            }
        }
        if(lens) lawn.Tick(lens.transform.position);
        if(streamLook!=null)
        {
            float gust=1f+.16f*Mathf.Sin(time*.43f)+.09f*Mathf.Sin(time*1.07f+1.3f);
            if(Mathf.Abs(gust-lookGust)>.008f){lookGust=gust;streamLook.SetFloat("_Chop",gust);}
        }
    }

    static void FloodLook(Material water)
    {
        water.shader=Resources.Load<Shader>("OplooFlood");
        water.SetTexture("_Clouds",LookClouds());
        water.SetTexture("_Ripples",Resources.Load<Texture2D>("WaterRipples"));
    }

    static Texture LookClouds()
    {
        var sky=RenderSettings.skybox;
        return sky!=null?sky.GetTexture("_Clouds"):null;
    }

    // Which finish a baked triangle receives. Rel is the triangle centre in car-local metres.
    static int WreckSlot(string batch,Vector3 rel)
    {
        switch(batch)
        {
            case "Gold": return ChromeSlot;
            case "Ivory": return LampSlot;
            case "MillRed": return rel.z<-2.15f&&Mathf.Abs(rel.x)>.4f&&rel.y>.7f&&rel.y<1.02f?TailSlot:PaintSlot;
            case "Graphite": return TrimSlot;
            case "Sill": return rel.y<.72f&&Mathf.Abs(rel.z)>1f&&Mathf.Abs(rel.x)>.72f?ChromeSlot:PaintSlot;
            case "Ink":
                if(rel.y<.85f&&Mathf.Abs(rel.z)>1f&&Mathf.Abs(rel.x)>.72f) return RubberSlot;   // tyre rubber and wheel vents
                if(rel.z>2.02f) return RubberSlot;                                               // grille
                if(rel.y>.96f&&Mathf.Abs(rel.x)<.92f&&rel.z<1.06f&&rel.z>-1.95f) return GlassSlot; // cabin box
                return TrimSlot;
            default: return PaintSlot;
        }
    }

    static Material WreckMaterial(Shader shader,Texture noise,int slot,Color paint,int car,System.Random rng)
    {
        var m=new Material(shader){name="Oploo wreck "+slot};
        Color colour;
        float sheen=.7f,metal=0,glass=0,dirt=.55f,rust=.5f;
        switch(slot)
        {
            case PaintSlot: colour=paint;sheen=.82f;dirt=.62f;rust=.70f+.07f*(car%4);break;
            case GlassSlot: colour=new Color(.02f,.026f,.033f);sheen=1;glass=1;dirt=.55f;rust=0;break;
            case TrimSlot: colour=new Color(.05f,.052f,.056f);sheen=.32f;dirt=.5f;rust=.25f;break;
            case RubberSlot: colour=new Color(.022f,.022f,.024f);sheen=.1f;dirt=.5f;rust=0;break;
            case ChromeSlot: colour=new Color(.62f,.63f,.64f);sheen=.9f;metal=1;dirt=.35f;rust=.2f;break;
            case LampSlot: colour=new Color(.56f,.55f,.47f);sheen=.9f;dirt=.6f;rust=.15f;break;
            default: colour=new Color(.34f,.035f,.025f);sheen=.85f;glass=.8f;dirt=.5f;rust=0;break;
        }
        m.SetColor("_Colour",colour);
        m.SetFloat("_Sheen",sheen);
        m.SetFloat("_Metal",metal);
        m.SetFloat("_Glass",glass);
        m.SetFloat("_Dirt",dirt);
        m.SetFloat("_Rust",rust);
        m.SetFloat("_Seed",car*3.17f+(float)rng.NextDouble()*4f);
        if(noise!=null) m.SetTexture("_Clouds",noise);
        return m;
    }

    // Copies every baked triangle that sits inside a wreck's box into a per-car mesh, split
    // into finish slots, pushed 12 mm along its face normal so it always wins the depth test
    // against the original panel. The baked batch keeps drawing underneath (shadows included).
    void BuildWreckLook(Transform detail)
    {
        var shader=Resources.Load<Shader>("OplooWreck");
        if(shader==null) return;
        var noise=LookClouds();
        int cars=Wrecks.Length;
        var rot=new Quaternion[cars];
        var verts=new List<Vector3>[cars];
        var normals=new List<Vector3>[cars];
        var local=new List<Vector3>[cars];
        var tris=new List<int>[cars][];
        for(int i=0;i<cars;i++)
        {
            rot[i]=Quaternion.Euler(0,Wrecks[i].yaw,0);
            verts[i]=new(); normals[i]=new(); local[i]=new();
            tris[i]=new List<int>[Slots];
            for(int s=0;s<Slots;s++) tris[i][s]=new();
        }
        var colours=new Dictionary<string,Color>();
        foreach(string name in WreckBatches)
        {
            var child=detail.Find(name);
            if(child==null) continue;
            var filter=child.GetComponent<MeshFilter>();
            var painter=child.GetComponent<MeshRenderer>();
            if(filter==null||filter.sharedMesh==null) continue;
            if(painter!=null&&painter.sharedMaterial!=null) colours[name]=painter.sharedMaterial.color;
            var mesh=filter.sharedMesh;
            var v=mesh.vertices;
            var n=mesh.normals;
            var t=mesh.triangles;
            if(n.Length!=v.Length) continue;
            for(int k=0;k+2<t.Length;k+=3)
            {
                Vector3 centre=(v[t[k]]+v[t[k+1]]+v[t[k+2]])/3f;
                for(int car=0;car<cars;car++)
                {
                    var inverse=Quaternion.Inverse(rot[car]);
                    Vector3 rel=inverse*(centre-Wrecks[car].p);
                    if(Mathf.Abs(rel.x)>1.12f||Mathf.Abs(rel.z)>2.36f||rel.y<-.12f||rel.y>2.34f) continue;
                    int slot=WreckSlot(name,rel);
                    var tv=verts[car];
                    var tn=normals[car];
                    var tl=local[car];
                    var tt=tris[car][slot];
                    int start=tv.Count;
                    for(int j=0;j<3;j++)
                    {
                        int index=t[k+j];
                        var point=v[index];
                        var normal=n[index];
                        tv.Add(point+normal*.012f);
                        tn.Add(normal);
                        tl.Add(inverse*(point-Wrecks[car].p));
                    }
                    tt.Add(start); tt.Add(start+1); tt.Add(start+2);
                    break;
                }
            }
        }
        var rng=new System.Random(7411);
        for(int car=0;car<cars;car++)
        {
            string label=Wrecks[car].paint;
            if(!colours.TryGetValue(label,out var baseColour)) baseColour=new Color(.3f,.32f,.35f);
            var shell=new GameObject("Wreck • "+label);
            shell.transform.SetParent(lookRoot,false);
            var sv=verts[car];
            if(sv.Count>0)
            {
                var mesh=new Mesh{name="Oploo wreck "+car};
                mesh.indexFormat=IndexFormat.UInt32;
                mesh.SetVertices(sv);
                mesh.SetNormals(normals[car]);
                mesh.SetUVs(0,local[car]);
                int used=0;
                for(int s=0;s<Slots;s++) if(tris[car][s].Count>0) used++;
                mesh.subMeshCount=used;
                var palette=new Material[used];
                int sub=0;
                for(int s=0;s<Slots;s++)
                {
                    if(tris[car][s].Count==0) continue;
                    mesh.SetTriangles(tris[car][s],sub);
                    palette[sub]=WreckMaterial(shader,noise,s,baseColour,car,rng);
                    sub++;
                }
                mesh.RecalculateBounds();
                shell.AddComponent<MeshFilter>().sharedMesh=mesh;
                var painter=shell.AddComponent<MeshRenderer>();
                painter.sharedMaterials=palette;
                painter.shadowCastingMode=ShadowCastingMode.Off;
                painter.receiveShadows=false;
            }
            wreckRoots.Add(shell.transform);
            float z=Wrecks[car].p.z;
            wreckDropped.Add(z>-3f&&z<107f);
            wreckOffsets.Add(z>=107f?CompactVillage.Shift:Vector3.zero);
        }
    }

    // The 'Water' batch is the stream and millrace only, so its renderer gets an instance of
    // the animated water shader. Water.mat itself is left alone.
    void BuildStreamLook(Transform detail)
    {
        var child=detail.Find("Water");
        if(child==null) return;
        var painter=child.GetComponent<MeshRenderer>();
        var shader=Resources.Load<Shader>("OplooFlood");
        if(painter==null||painter.sharedMaterial==null||shader==null) return;
        streamLook=new Material(shader){name="Oploo stream water"};
        FloodLook(streamLook);
        streamLook.SetVector("_Flow",new(.06f,-.34f,.34f));
        // The stream has no modelled bed, only lawn just below its surface.
        streamLook.SetFloat("_Murk",1);
        painter.sharedMaterial=streamLook;
        painter.shadowCastingMode=ShadowCastingMode.Off;
        painter.receiveShadows=false;
    }

    // Dress existing collision boundaries. Each batch follows its own fence or
    // vehicle when the northern half of the village shifts for survival.
    void DressStreets(Transform detail)
    {
        var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.SetActive(false);
        var unit=cube.GetComponent<MeshFilter>().sharedMesh;
        Object.Destroy(cube);
        var parts=new List<CombineInstance>();
        void Block(Vector3 p,Vector3 size,float roll=0,float yaw=0,float pitch=0)
        {
            parts.Add(new CombineInstance{mesh=unit,transform=Matrix4x4.TRS(p,Quaternion.Euler(pitch,yaw,roll),size)});
        }
        void Batch(Transform parent,string name,Material material)
        {
            var mesh=new Mesh{name=name};
            mesh.CombineMeshes(parts.ToArray());
            parts.Clear();
            var node=Group(parent,name,Vector3.zero);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            node.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
        }
        var rust=Tint(boots,new Color(.42f,.245f,.136f));
        var timber=Tint(boots,new Color(.49f,.41f,.275f));
        var hedge=detail.Find("OplooFoliageHedge").GetComponent<MeshRenderer>().sharedMaterial;
        var grass=detail.Find("OplooFoliageGrass").GetComponent<MeshRenderer>().sharedMaterial;
        var ivy=new HouseVerge.Batch();
        var enamel=Tint(boots,new Color(.15f,.23f,.25f));
        foreach(var fence in Object.FindObjectsByType<BoxCollider>())
        {
            if(fence.name=="Picket fence")
            {
                // Infill the original posts, leaving occasional broken slats.
                int seed=Mathf.RoundToInt(fence.transform.position.x*17+fence.transform.position.z*31);
                for(int j=-1;j<=1;j++)
                {
                    bool broken=(seed+j)%5==0;
                    float h=broken?.49f:.82f;
                    Block(new(j*.224f,h*.5f-.42f,.047f),new(.148f,h,.04f),broken?j*9:0);
                    Block(new(j*.224f,h-.42f,.047f),new(.104f,.104f,.04f),45);
                }
                Batch(fence.transform,"Split palings",timber);
            }
            if(fence.name!="Iron fence") continue;
            float width=fence.size.x;
            int bays=Mathf.Max(1,Mathf.RoundToInt(width/2.1f));
            float span=width/bays;
            for(int j=0;j<bays;j++)
            {
                float x=-width*.5f+(j+.5f)*span;
                Block(new(x,.48f,.085f),new(span,.05f,.04f));
                Block(new(x,-.45f,.085f),new(span,.05f,.04f));
                if(j%3==1)
                {
                    Block(new(x,.02f,.124f),new(span,.115f,.047f),13);
                    Block(new(x,-.13f,.176f),new(span,.135f,.047f),-10);
                    continue;
                }
                for(int k=-4;k<=4;k++)
                    Block(new(x+k*span/10,.017f,.085f),new(.025f,1.26f,.025f),k==3?8:0);
            }
            Batch(fence.transform,"Oxidised fence repairs",rust);
        }
        var rng=new System.Random(179);
        for(int i=0;i<wreckRoots.Count;i++)
        {
            var car=Wrecks[i];
            var frame=Group(wreckRoots[i],"Reclaimed by ivy",car.p);
            frame.localRotation=Quaternion.Euler(0,car.yaw,0);
            float roof=i==0 || i==2 || i==7?2.23f:1.62f;
            for(int side=-1;side<=1;side+=2)
            {
                for(int vine=0;vine<7;vine++)
                {
                    float z=-1.72f+(float)rng.NextDouble()*2.38f;
                    float drop=.32f+(float)rng.NextDouble()*1.23f;
                    for(float d=0;d<drop;d+=.081f)
                    {
                        float x=side*(roof-d>1.08f?.953f:1.006f);
                        float offset=.064f*Mathf.Sin(10*d+vine);
                        float spread=.056f*Mathf.Cos(39*d);
                        Block(new(x,roof-d,z+offset),new(.012f,.113f,.012f),0,0,-29*Mathf.Cos(10*d+vine));
                        // Leaves hang from the stem and turn to the light.
                        var face=new Vector3(side,.35f+spread*4,.5f*Mathf.Sin(23*d+vine)).normalized;
                        var across=Quaternion.AngleAxis(140*Mathf.Sin(31*d+vine*2),face)*Vector3.Cross(Vector3.up,face).normalized;
                        float size=.105f+.05f*Mathf.Sin(17*d+vine);
                        ivy.Card(new(x+side*.045f,roof-d,z+offset+spread),across*size,Vector3.Cross(face,across)*size,face);
                    }
                    for(int j=0;j<7;j++)
                        ivy.Card(new(side*(.93f-j*.10f),roof+.035f,z+.09f*Mathf.Sin(j*2+vine)),
                            Quaternion.Euler(9*side,j*67+vine*31,8)*Vector3.right*.15f,Quaternion.Euler(9*side,j*67+vine*31,8)*Vector3.forward*.15f,Vector3.up);
                }
                Batch(frame,"Ivy stems",timber);
                ivy.Attach(frame,"Trailing ivy",hedge);
                ivy=new HouseVerge.Batch();
            }
        }
        // Pavement furniture against the existing checkpoints.
        foreach(int i in new[]{0,1,4})
        {
            var pile=StreetSacks[i];
            var kerb=Group(lookRoot,"Street furniture",pile.p);
            kerb.localRotation=Quaternion.Euler(0,pile.yaw,0);
            Block(new(0,.44f,-.41f),new(.47f,.84f,.37f));
            Block(new(0,.88f,-.41f),new(.53f,.07f,.42f),-3);
            Block(new(0,.69f,-.208f),new(.23f,.046f,.06f));
            for(int j=-2;j<=2;j++) Block(new(j*.078f,.49f,-.22f),new(.038f,.31f,.032f));
            Batch(kerb,"Ribbed refuse bin",enamel);
            var weeds=new HouseVerge.Batch();
            for(int j=0;j<14;j++)
            {
                float size=.10f+.05f*Mathf.Sin(j*5);
                var across=new Vector3(Mathf.Cos(j*2.4f),0,Mathf.Sin(j*2.4f))*size;
                weeds.Card(new(.56f*Mathf.Sin(j*7),size*.94f,-.39f+.19f*Mathf.Cos(j)),across,Vector3.up*size,Vector3.up);
            }
            weeds.Attach(kerb,"Kerb weeds",grass);
        }
    }

    void BuildSandbagLook()
    {
        var shader=Resources.Load<Shader>("OplooBurlap");
        if(shader==null) return;
        var noise=LookClouds();
        var dry=new Material(shader){name="Oploo burlap dry"};
        var flood=new Material(shader){name="Oploo burlap floodline"};
        dry.SetFloat("_Wet",.04f);
        flood.SetFloat("_Wet",.85f);
        if(noise!=null){dry.SetTexture("_Clouds",noise);flood.SetTexture("_Clouds",noise);}
        var bags=new[]{BagMesh(0),BagMesh(1),BagMesh(2)};
        var rng=new System.Random(90210);
        foreach(var pile in StreetSacks)
            AddSandbagPile(lookRoot,pile.p,pile.yaw,pile.courses,pile.wet?flood:dry,bags,rng);
        foreach(var cover in WreckSacks)
        {
            if(cover.car>=wreckRoots.Count) continue;
            var wreck=Wrecks[cover.car];
            Vector3 origin=wreck.p+Quaternion.Euler(0,wreck.yaw,0)*new Vector3(cover.side,0,cover.along);
            origin.y=0;
            // Parented to the car shell so the cover moves with it in the compacted map.
            AddSandbagPile(wreckRoots[cover.car],origin,wreck.yaw+cover.turn,cover.courses,dry,bags,rng);
        }
    }

    // One soft sack: superellipse girth, pinched ends, flattened underside, slightly lumpy.
    static Mesh BagMesh(int variant)
    {
        const int Around=14,Along=9;
        const float half=.33f,halfHigh=.13f,halfWide=.20f;
        float lump=variant*2.1f;
        var verts=new List<Vector3>();
        var uv=new List<Vector2>();
        var tris=new List<int>();
        for(int i=0;i<=Along;i++)
        {
            float t=-Mathf.Cos(Mathf.PI*i/Along);
            float radial=Mathf.Pow(Mathf.Max(1-Mathf.Pow(Mathf.Abs(t),3f),0),.42f);
            for(int j=0;j<Around;j++)
            {
                float a=j*2*Mathf.PI/Around;
                float sa=Mathf.Sin(a),ca=Mathf.Cos(a);
                float bulge=1+.07f*Mathf.Sin(3*a+lump+t*5)+.04f*Mathf.Sin(2*a-t*8+lump);
                float y=Mathf.Sign(sa)*Mathf.Pow(Mathf.Abs(sa),.72f)*halfHigh*radial*bulge;
                float z=Mathf.Sign(ca)*Mathf.Pow(Mathf.Abs(ca),.72f)*halfWide*radial*bulge;
                // Pinch the stitched ends and flatten the loaded underside.
                y*=1-.32f*Mathf.Pow(Mathf.Abs(t),6);
                if(y<0) y*=.84f;
                z*=1+.065f*Mathf.Pow(Mathf.Abs(ca),16);
                verts.Add(new Vector3(half*t,y,z));
                uv.Add(new Vector2((t*.5f+.5f)*.64f,j/(float)Around));
            }
        }
        for(int i=0;i<Along;i++)
        for(int j=0;j<Around;j++)
        {
            int a=i*Around+j,b=i*Around+(j+1)%Around,c=(i+1)*Around+j,d=(i+1)*Around+(j+1)%Around;
            tris.Add(a); tris.Add(c); tris.Add(b);
            tris.Add(b); tris.Add(c); tris.Add(d);
        }
        var mesh=new Mesh{name="Oploo sack "+variant};
        mesh.SetVertices(verts);
        mesh.SetUVs(0,uv);
        mesh.SetUVs(1,verts);
        mesh.SetTriangles(tris,0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static void AddSandbagPile(Transform parent,Vector3 origin,float yaw,int[] courses,Material material,Mesh[] bags,System.Random rng)
    {
        var verts=new List<Vector3>();
        var normals=new List<Vector3>();
        var uv=new List<Vector2>();
        var local=new List<Vector3>();
        var tris=new List<int>();
        var basis=Quaternion.Euler(0,yaw,0);
        for(int g=0;g<courses.Length;g++)
        {
            int count=courses[g];
            for(int j=0;j<count;j++)
            {
                var bag=bags[rng.Next(bags.Length)];
                float sway=(float)rng.NextDouble()-.5f;
                Vector3 at=new((j-(count-1)*.5f)*.585f+sway*.05f,.105f+g*.205f+Mathf.Abs(sway)*.012f,sway*.05f);
                var turn=basis*Quaternion.Euler(sway*9f,((float)rng.NextDouble()-.5f)*18f,((float)rng.NextDouble()-.5f)*10f);
                float scale=.95f+(float)rng.NextDouble()*.10f;
                var matrix=Matrix4x4.TRS(origin+basis*at,turn,Vector3.one*scale);
                var bv=bag.vertices;
                var bn=bag.normals;
                var bu=bag.uv;
                var bt=bag.triangles;
                int start=verts.Count;
                for(int k=0;k<bv.Length;k++)
                {
                    verts.Add(matrix.MultiplyPoint3x4(bv[k]));
                    normals.Add(turn*bn[k]);
                    uv.Add(bu[k]*scale);
                    local.Add(bv[k]*scale);
                }
                for(int k=0;k<bt.Length;k++) tris.Add(start+bt[k]);
            }
        }
        if(verts.Count==0) return;
        var mesh=new Mesh{name="Oploo sandbags"};
        mesh.indexFormat=IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0,uv);
        mesh.SetUVs(1,local);
        mesh.SetTriangles(tris,0);
        mesh.RecalculateBounds();
        var go=new GameObject("Sandbags");
        go.transform.SetParent(parent,false);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        var painter=go.AddComponent<MeshRenderer>();
        painter.sharedMaterial=material;
        painter.receiveShadows=false;
    }
}
