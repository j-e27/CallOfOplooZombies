using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Runtime dressing for the abandoned convoy, the millrace and the sandbag cover.
// Nothing here edits scene assets. The cars are models from tools/vehicles and take the place of
// the baked boxes, which CompactVillage leaves out. They and the sandbag piles use the shaders in
// Resources/ (OplooWreck, OplooFlood, OplooBurlap). Shared .mat files stay as they are.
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
        (new Vector3(32,.04f,-29.65f),76,"SlateTrim"),
        (new Vector3(11.5f,.11f,156),-11,"MillGreen"),
        (new Vector3(10.3f,.11f,166.4f),169,"Sill")
    };
    // Give the narrow end of the gap along the garden hedge room for a full capsule.
    static Vector3 GardenOffset(int i)=>i==9?Vector3.back*1.2f:Vector3.zero;
    // The materials of a car, in the order of tools/vehicles and the tables in OplooWreck.
    const int Slots=8;
    static readonly string[] WreckBatches={"Graphite","Ink","SlateTrim","MillRed","MillGreen","Sill","Ivory","Gold","Amber"};
    const int FirstParked=10;
    static bool Van(int car)=>car is 0 or 2 or 7;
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
    // Only shots collide with them, so walking routes and pathing grids are unchanged.
    static readonly (Vector3 p,float yaw,int[] courses,bool wet)[] StreetSacks =
    {
        (new Vector3(11.2f,0,-36.35f),0,new[]{4,3},false),
        (new Vector3(27.4f,0,-36.35f),0,new[]{3,2,1},false),
        (new Vector3(-12,0,-39.2f),90,new[]{4,3},true),
        (new Vector3(-12.7f,0,-42.4f),90,new[]{3,2,1},true),
        (new Vector3(-14.3f,0,-45.9f),90,new[]{4,3},true),
        // Where the footpath disappears under the dike.
        (new Vector3(12.1f,.06f,-42.5f),84,new[]{3,2},false),
        (new Vector3(11.7f,.06f,-45.1f),72,new[]{2,1},false)
    };

    Transform lookRoot;
    internal readonly List<Renderer> LiftedStones=new();
    Material streamLook;
    Lawn lawn;
    Haze haze;
    Bounce bounce;
    MeshFilter lookProbe;
    Mesh lookProbeMesh;
    bool lookCompact;
    float lookGust=1f;
    readonly List<Transform> wreckRoots=new();
    readonly List<Vector3> wreckOffsets=new();
    readonly List<bool> wreckDropped=new();

    internal static void ShotSurface(GameObject node,Mesh mesh)
    {
        node.layer=NightWatch.CoverLayer;
        var surface=node.AddComponent<MeshCollider>();
        surface.excludeLayers=~0;
        surface.sharedMesh=mesh;
    }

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
        NightWatch.WalkingCover.Clear();
        Lawn.Trampled.Clear();
        BuildWreckLook(detail.transform);
        WeatherStreets(detail.transform);
        BuildWindows(detail.transform,village);
        if(!northWindows) northWindows=Group(lookRoot,"Grotestraat north",Vector3.zero);
        HallInterior(detail.transform,northWindows);
        BuildEntrance(detail.transform);
        BuildFacade(detail.transform);
        BuildKitchenBreach(detail.transform);
        BuildStreetPoles(detail.transform);
        BuildStreetCover();
        StreamBank(middleWindows);
        BuildSurroundings(detail.transform);
        WearLawns(detail.transform);
        BuildUpstairs(detail.transform);
        BuildInterior(detail.transform);
        BuildRooms(detail.transform);
        HouseVerge.Build(lookRoot,detail.transform,northWindows);
        BuildChurchyard(detail.transform,northWindows);
        DressStreets(detail.transform);
        BuildKorenbloem(detail.transform);
        BuildStreamLook(detail.transform);
        BuildSandbagLook();
        BuildRoofs(village);
        BuildRuins(village,detail.transform);
        GlazeVillage(village,detail.transform);
        // Needs the windows, because some of them start broken.
        BuildChurchBreach();
        BuildBrokenParapet();
        // The front of the starting house: the last window, and the side of the bay nearest to it.
        Glazing.Preset(new(8.95f,1.5f,-25.2f),.42f);
        Glazing.Preset(new(8.68f,1.9f,-22.95f),.3f);
        BuildCracks(village.ShortPaving);
        FallenLeaves(village.FullPaving,village.Turf);
        village.FullPaving=village.ShortPaving=village.Turf=null;
        BuildHorizon(lookRoot);
        LeaveBelongings();
        BuildFarmLife();
        Glazing.Broke=GlassBroke;
        lawn=new Lawn(lookRoot,detail.transform);
        haze=new Haze(lookRoot,northWindows);
        bounce=new Bounce(lookRoot);
        DrawVillageLook(Time.time);
    }

    // CompactVillage swaps the batch meshes when Survival starts; the shells follow the
    // same rule (cars inside the omitted strip vanish, northern cars take the same shift).
    public void DrawVillageLook(float time,bool allGrass=false)
    {
        if(lookRoot==null) return;
        Glazing.Draw(Time.deltaTime);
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
                shell.localPosition=GardenOffset(i)+(compact?wreckOffsets[i]:Vector3.zero);
            }
            UpdateWeathering();
            Physics.SyncTransforms();
            bounce.Restart();
        }
        if(lens)
        {
            lawn.Tick(lens.transform.position,allGrass);
            haze.Draw(lens.transform.position);
            bounce.Draw(lens);
        }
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

    // The baked cars are boxes. True for a triangle that belongs to one of them.
    internal static bool BoxCar(string batch,Vector3 centre)
    {
        if(System.Array.IndexOf(WreckBatches,batch)<0) return false;
        foreach(var (p,yaw,_) in Wrecks)
        {
            float x=centre.x-p.x,z=centre.z-p.z;
            if(x*x+z*z>7f || centre.y<p.y-.12f || centre.y>p.y+2.34f) continue;
            var rel=Quaternion.Euler(0,-yaw,0)*new Vector3(x,0,z);
            if(Mathf.Abs(rel.x)<=1.12f && Mathf.Abs(rel.z)<=2.36f) return true;
        }
        return false;
    }

    // Height of the roof and half the width of the body, so that ivy can lie on it.
    static float WreckRoof(bool van,float z)=>van
        ?z>.35f?Mathf.Lerp(2.08f,1.13f,(z-.35f)/1.07f):2.12f
        :z>.2f?Mathf.Lerp(1.41f,.955f,(z-.2f)/.82f):z<-1.05f?Mathf.Lerp(1.455f,1.34f,(-1.05f-z)/.6f):1.465f;
    static float WreckSide(bool van,float y)=>van
        ?Mathf.Lerp(.94f,.75f,(y-1.09f)/.95f)
        :Mathf.Lerp(.915f,.57f,(y-.93f)/.48f);

    // The whole car is one mesh. Every corner knows which material it belongs to.
    // Keep wheels and contact patches fixed. Shape both LODs from the same
    // local coordinates so the creased panels stay put as the viewer moves.
    static Vector3 CarPanel(Vector3 p,bool van,int seed)
    {
        if(!van)
        {
            float roof=Mathf.SmoothStep(0,1,(p.y-.89f)/.56f);
            p.z-=.24f*roof;
            // Fastback roof, high shoulders and a more upright, flush nose.
            p.y-=.084f*roof;
            p.y+=.052f*Mathf.SmoothStep(0,1,(p.z-.68f)/1.1f)*Mathf.SmoothStep(0,1,(p.y-.45f)/.22f);
            p.x*=1+.035f*Mathf.SmoothStep(0,1,(p.y-.29f)/.32f)*(1-roof);
            p.x*=1+.044f*Mathf.SmoothStep(0,1,(p.y-.55f)/.38f);
        }
        float side=seed%2==0?1:-1;
        float z=p.z+.48f-.23f*(seed%5);
        float y=p.y-.73f+.12f*z;
        float dent=Mathf.Max(0,1-z*z*1.7f-y*y*8);
        p.x-=side*Mathf.SmoothStep(0,1,(side*p.x-.52f)/.26f)*dent*dent*(.07f+.065f*Mathf.Exp(-90*y*y));
        float corner=Mathf.Clamp01((p.z-1.42f)*1.7f)*Mathf.Clamp01(-side*p.x*1.45f);
        p.z-=.16f*corner*corner;
        p.y+=corner*.046f*Mathf.Sin(21*p.z);
        return p;
    }

    static Mesh WreckModel(string name,int damageSeed=-1)
    {
        using var file=new System.IO.BinaryReader(new System.IO.MemoryStream(Resources.Load<TextAsset>("Vehicles/"+name).bytes));
        if(file.ReadInt32()!=1) throw new System.IO.InvalidDataException(name);
        var points=new Vector3[file.ReadInt32()];
        var normals=new Vector3[points.Length];
        var index=new int[file.ReadInt32()];
        var counts=new int[Slots];
        for(int i=0;i<Slots;i++) counts[i]=file.ReadInt32();
        for(int i=0;i<points.Length;i++) points[i]=new Vector3(file.ReadInt16(),file.ReadInt16(),file.ReadInt16())/8000f;
        for(int i=0;i<points.Length;i++) normals[i]=new Vector3(file.ReadSByte(),file.ReadSByte(),file.ReadSByte())/127f;
        for(int i=0;i<index.Length;i++) index[i]=file.ReadUInt16();
        if(damageSeed>=0)
        {
            bool van=name.StartsWith("van");
            for(int i=0;i<points.Length;i++) points[i]=CarPanel(points[i],van,damageSeed);
        }
        // Corners on the border between two materials are split.
        var at=new List<Vector3>();
        var facing=new List<Vector3>();
        var part=new List<Vector2>();
        var moved=new int[points.Length];
        for(int s=0,i=0;s<Slots;s++)
        {
            System.Array.Fill(moved,-1);
            for(int end=i+counts[s];i<end;i++)
            {
                int k=index[i];
                if(moved[k]<0)
                {
                    moved[k]=at.Count;
                    at.Add(points[k]);
                    facing.Add(normals[k]);
                    part.Add(new(s,0));
                }
                index[i]=moved[k];
            }
        }
        var mesh=new Mesh{name="Oploo "+name,indexFormat=at.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
        mesh.SetVertices(at);
        mesh.SetNormals(facing);
        mesh.SetUVs(0,part);
        mesh.SetTriangles(index,0);
        if(damageSeed>=0) mesh.RecalculateNormals();
        return mesh;
    }

    void BuildWreckLook(Transform detail)
    {
        var shader=Resources.Load<Shader>("OplooWreck");
        var noise=LookClouds();
        Mesh car=WreckModel("car",1),van=WreckModel("van",2),carFar=WreckModel("car_far",1),vanFar=WreckModel("van_far",2);
        var rng=new System.Random(7411);
        for(int i=0;i<Wrecks.Length;i++)
        {
            var wreck=Wrecks[i];
            Color paint=(i%5) switch {
                0=>new(.78f,.79f,.77f),1=>new(.23f,.25f,.27f),2=>new(.55f,.58f,.61f),
                3=>new(.14f,.18f,.24f),_=>new(.12f,.13f,.14f)
            };
            var shell=Group(lookRoot,"Wreck • "+wreck.paint,GardenOffset(i));
            foreach(var collider in Physics.OverlapSphere(wreck.p+Vector3.up*.82f,.15f,1))
                if(collider.name=="Abandoned vehicle")
                {
                    NightWatch.WalkingCover.Add(collider);
                    collider.transform.position+=GardenOffset(i);
                }
            var body=Group(shell,Van(i)?"Van":"Hatchback",wreck.p);
            body.localRotation=Quaternion.Euler(0,wreck.yaw,0);
            var finish=new Material(shader){name="Oploo wreck"};
            finish.SetColor("_Colour",paint);
            finish.SetFloat("_Rust",i>=FirstParked?.61f:.81f+.06f*(i%4));
            finish.SetFloat("_Burnt",System.Array.IndexOf(BurningCars,i)>=0?1:0);
            finish.SetFloat("_Seed",i*3.17f+(float)rng.NextDouble()*4f);
            if(noise!=null) finish.SetTexture("_Clouds",noise);
            Renderer Model(string name,Mesh mesh,ShadowCastingMode shadows)
            {
                var node=Group(body,name,Vector3.zero).gameObject;
                node.AddComponent<MeshFilter>().sharedMesh=mesh;
                var painter=node.AddComponent<MeshRenderer>();
                painter.sharedMaterial=finish;
                painter.shadowCastingMode=shadows;
                return painter;
            }
            // The simple model also casts the shadow of the full one.
            ShotSurface(body.gameObject,Van(i)?van:car);
            GlazeCar(body,Van(i)?van:car);
            var full=Model("Near",Van(i)?van:car,ShadowCastingMode.Off);
            var simple=Model("Far",Van(i)?vanFar:carFar,ShadowCastingMode.Off);
            Model("Shadow",Van(i)?vanFar:carFar,ShadowCastingMode.ShadowsOnly);
            var levels=body.gameObject.AddComponent<LODGroup>();
            levels.SetLODs(new[]{new LOD(.4f,new[]{full}),new LOD(.012f,new[]{simple})});
            levels.RecalculateBounds();
            wreckRoots.Add(shell);
            float z=wreck.p.z;
            wreckDropped.Add(z>-3f&&z<107f);
            wreckOffsets.Add(z>=107f?CompactVillage.Shift:Vector3.zero);
        }
        DrownedCar(shader,noise,car,carFar);
        carFar.UploadMeshData(true);
        vanFar.UploadMeshData(true);
        car.UploadMeshData(true);
        van.UploadMeshData(true);
    }

    // The gap in the hedge along the mill pond, in the middle of its fifth stretch.
    internal static readonly Vector3 PondGap=new(33.3f,0,-108.5f);
    // Someone missed the bend: nose down in the pond, with the roof and the tail above the water.
    void DrownedCar(Shader shader,Texture noise,Mesh car,Mesh far)
    {
        var way=new Vector3(-.75f,0,-.66f).normalized;
        var body=Group(lookRoot,"Car in the pond",PondGap+way*3.3f+Vector3.down*.62f);
        body.localRotation=Quaternion.LookRotation(way)*Quaternion.Euler(17,0,-9);
        var finish=new Material(shader){name="Drowned car"};
        finish.SetColor("_Colour",new Color(.34f,.09f,.07f));
        finish.SetFloat("_Rust",.72f);
        finish.SetFloat("_Burnt",0);
        finish.SetFloat("_Seed",61.3f);
        if(noise) finish.SetTexture("_Clouds",noise);
        Renderer Model(string name,Mesh mesh)
        {
            var node=Group(body,name,Vector3.zero).gameObject;
            node.AddComponent<MeshFilter>().sharedMesh=mesh;
            var painter=node.AddComponent<MeshRenderer>();
            painter.sharedMaterial=finish;
            painter.shadowCastingMode=ShadowCastingMode.Off;
            return painter;
        }
        ShotSurface(body.gameObject,car);
        var levels=body.gameObject.AddComponent<LODGroup>();
        levels.SetLODs(new[]{new LOD(.4f,new[]{Model("Near",car)}),new LOD(.012f,new[]{Model("Far",far)})});
        levels.RecalculateBounds();
        // Its tracks, from the road through the hedge to the water.
        var mud=new HouseMesh();
        var side=Vector3.Cross(Vector3.up,way);
        foreach(float s in new[]{-.72f,.72f})
            for(int i=0;i<9;i++)
            {
                float t=-5.4f+i*.72f,next=t+.72f;
                Vector3 Bend(float u,float off)=>PondGap+way*u+side*(s+off+.05f*Mathf.Pow(Mathf.Max(0,-u),1.7f))+Vector3.up*.028f;
                float a=.11f+.03f*Mathf.Sin(i*2.3f),b=.11f+.03f*Mathf.Sin((i+1)*2.3f);
                Vector3 p=Bend(t,-a),q=Bend(t,a),r=Bend(next,b),v=Bend(next,-b);
                mud.Face(p,q,r,v,Vector3.up);
                foreach(var corner in new[]{p,q,r,p,r,v}) Lawn.Trampled.Add(corner);
            }
        mud.Attach(lookRoot,"Tracks to the pond",WetMud(),false);
    }

    internal bool CheckCover()
    {
        Physics.SyncTransforms();
        bool passed=wreckRoots.Count==Wrecks.Length;
        int checkedCars=0;
        for(int i=0;i<wreckRoots.Count;i++)
        {
            var shell=wreckRoots[i];
            if(!shell.gameObject.activeInHierarchy) continue;
            checkedCars++;
            var body=shell.Find(Van(i)?"Van":"Hatchback");
            var surface=body.GetComponent<MeshCollider>();
            void Across(float height,float z,bool solid)
            {
                var from=body.TransformPoint(-1.18f,height,z);
                bool blocked=NightWatch.ShotCast(from,body.right,out var hit,2.36f);
                if(blocked==solid && (!blocked || hit.collider==surface)) return;
                Debug.LogError($"Cover {i} y={height} z={z} solid={solid} hit={hit.collider}");
                passed=false;
            }
            Across(.62f,1.55f,true);
            Across(1.38f,1.55f,false);
            Across(Van(i)?1.88f:1.28f,-.6f,true);
            Across(Van(i)?2.23f:1.54f,-.6f,false);
        }
        Debug.Log($"OPLOO cover vehicles={checkedCars} walking obstacles={NightWatch.WalkingCover.Count} passed={passed}");
        return passed && checkedCars==(lookCompact?10:12) && NightWatch.WalkingCover.Count==16+Glazing.Covers;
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
        var timber=Tint(boots,new Color(.49f,.41f,.275f));
        var hedge=detail.Find("OplooFoliageHedge").GetComponent<MeshRenderer>().sharedMaterial;
        var trailing=HouseVerge.LeafMaterial(hedge,0,new Color(.74f,.8f,.56f));
        trailing.SetFloat("_Vary",0);
        var ivy=new HouseVerge.Batch();
        foreach(var fence in Object.FindObjectsByType<BoxCollider>())
        {
            if(fence.name=="Picket fence")
            {
                // The carousel and the stalls of the fair stand here now. PruneMill takes the posts away.
                if(FairSide(fence.transform.position)) {fence.enabled=false;continue;}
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
            if(fence.name=="Iron fence") BuildGraveFence(Group(fence.transform,"Fence",Vector3.down*.7f),fence.size.x,Mathf.RoundToInt(fence.size.x*10));
            if(fence.name!="Roadblock") continue;
            // The two dry mill-side barriers are now rows of beech in both modes.
            if(fence.transform.position.x< -20 && fence.transform.position.z< -50)
            {
                fence.enabled=false;
                continue;
            }
            survivalCover.Add(fence.gameObject);
            NightWatch.WalkingCover.Add(fence);
            BuildRoadblock(Group(fence.transform,"Barrier",Vector3.down*.58f),fence.transform.eulerAngles.y);
        }
        var rng=new System.Random(179);
        for(int i=0;i<Mathf.Min(FirstParked,wreckRoots.Count);i++)
        {
            // Nothing grows on a car that still burns.
            if(System.Array.IndexOf(BurningCars,i)>=0) continue;
            var car=Wrecks[i];
            var frame=Group(wreckRoots[i],"Reclaimed by ivy",car.p);
            frame.localRotation=Quaternion.Euler(0,car.yaw,0);
            bool van=Van(i);
            for(int side=-1;side<=1;side+=2)
            {
                for(int vine=0;vine<4;vine++)
                {
                    float z=-1.72f+(float)rng.NextDouble()*2.38f;
                    float roof=WreckRoof(van,z);
                    float drop=.32f+(float)rng.NextDouble()*1.23f;
                    for(float d=0;d<drop;d+=.081f)
                    {
                        float x=side*(WreckSide(van,roof-d)+.012f);
                        float offset=.064f*Mathf.Sin(10*d+vine);
                        float spread=.056f*Mathf.Cos(39*d);
                        Block(new(x,roof-d,z+offset),new(.012f,.113f,.012f),0,0,-29*Mathf.Cos(10*d+vine));
                        // Leaves hang from the stem and turn to the light.
                        var face=new Vector3(side,.35f+spread*4,.5f*Mathf.Sin(23*d+vine)).normalized;
                        var across=Quaternion.AngleAxis(140*Mathf.Sin(31*d+vine*2),face)*Vector3.Cross(Vector3.up,face).normalized;
                        float size=.15f+.06f*Mathf.Sin(17*d+vine);
                        ivy.Card(new(x+side*.045f,roof-d,z+offset+spread),across*size,Vector3.Cross(face,across)*size,face);
                    }
                    for(int j=0;j<7;j++)
                        ivy.Card(new(side*(WreckSide(van,roof)-j*.08f),roof+.03f,z+.09f*Mathf.Sin(j*2+vine)),
                            Quaternion.Euler(9*side,j*67+vine*31,8)*Vector3.right*.15f,Quaternion.Euler(9*side,j*67+vine*31,8)*Vector3.forward*.15f,Vector3.up);
                }
                Batch(frame,"Ivy stems",timber);
                ivy.Attach(frame,"Trailing ivy",trailing);
                ivy=new HouseVerge.Batch();
            }
        }
    }

    readonly List<GameObject> survivalCover=new();
    internal void ShowCover(bool show)
    {
        foreach(var part in survivalCover) part.SetActive(show);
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
        var bags=new[]{BagGeometry(0),BagGeometry(1),BagGeometry(2)};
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

    // A filled burlap sack flattens into a wide sewn lip at either end.
    static Mesh BagMesh(int variant)
    {
        const int Around=16,Along=12;
        float phase=variant*2.1f;
        var verts=new List<Vector3>();
        var uv=new List<Vector2>();
        var tris=new List<int>();
        for(int i=0;i<=Along;i++)
        {
            float t=-Mathf.Cos(Mathf.PI*i/Along);
            float end=Mathf.Abs(t),pinch=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.69f,.975f,end));
            float height=.128f*(1-.89f*pinch)*(1-.095f*t*t);
            if(i==0 || i==Along) height=0;
            for(int j=0;j<Around;j++)
            {
                float a=j*2*Mathf.PI/Around-Mathf.PI*.5f;
                float sa=Mathf.Sin(a),ca=Mathf.Cos(a);
                float fold=Mathf.Sin(3*a+phase+t*8)*.04f+Mathf.Sin(6*a-phase+t*13)*.026f;
                float y=Mathf.Sign(sa)*Mathf.Pow(Mathf.Abs(sa),.68f)*height*(1+fold);
                if(y<0) y*=.91f;
                float across=Mathf.Sign(ca)*Mathf.Pow(Mathf.Abs(ca),.67f);
                float z=across*.208f*(1-.19f*pinch+fold*(1-end));
                // A rolled seam along the two long sides.
                z+=.011f*across*Mathf.Pow(Mathf.Abs(ca),20);
                // Paired top and bottom vertices meet along the same wavy hem.
                float ripple=Mathf.Sin(across*7+phase+t*2);
                y+=.012f*pinch*ripple+.008f*Mathf.Sin(phase+t*4);
                float x=t*(.336f+.012f*pinch*ripple);
                verts.Add(new Vector3(x,y,z));
                uv.Add(new Vector2(x+.34f,j/(float)Around));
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
        return mesh;
    }

    // Unity copies each array on access. Read once per variant, not once per sack.
    static (Vector3[],Vector3[],Vector2[],int[]) BagGeometry(int variant)
    {
        var mesh=BagMesh(variant);
        var geometry=(mesh.vertices,mesh.normals,mesh.uv,mesh.triangles);
        Object.Destroy(mesh);
        return geometry;
    }

    void AddSandbagPile(Transform parent,Vector3 origin,float yaw,int[] courses,Material material,
        (Vector3[],Vector3[],Vector2[],int[])[] bags,System.Random rng)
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
                var (bv,bn,bu,bt)=bags[rng.Next(bags.Length)];
                float sway=(float)rng.NextDouble()-.5f;
                Vector3 at=new((j-(count-1)*.5f)*.585f+sway*.05f,.096f+g*.195f+Mathf.Abs(sway)*.009f,sway*.05f);
                var turn=basis*Quaternion.Euler(sway*9f,((float)rng.NextDouble()-.5f)*18f,((float)rng.NextDouble()-.5f)*10f);
                float scale=.95f+(float)rng.NextDouble()*.10f;
                var matrix=Matrix4x4.TRS(origin+basis*at,turn,Vector3.one*scale);
                int start=verts.Count;
                for(int k=0;k<bv.Length;k++)
                {
                    verts.Add(matrix.MultiplyPoint3x4(bv[k]));
                    normals.Add(turn*bn[k]);
                    uv.Add(bu[k]);
                    local.Add(bv[k]);
                }
                for(int k=0;k<bt.Length;k++) tris.Add(start+bt[k]);
            }
        }
        if(verts.Count==0) return;
        var mesh=new Mesh{name="Oploo sandbags"};
        if(verts.Count>65535) mesh.indexFormat=IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0,uv);
        mesh.SetUVs(1,local);
        mesh.SetTriangles(tris,0);
        var go=new GameObject("Sandbags");
        survivalCover.Add(go);
        ShotSurface(go,mesh);
        mesh.UploadMeshData(true);
        go.transform.SetParent(parent,false);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        var painter=go.AddComponent<MeshRenderer>();
        painter.sharedMaterial=material;
        painter.receiveShadows=true;
    }
}
