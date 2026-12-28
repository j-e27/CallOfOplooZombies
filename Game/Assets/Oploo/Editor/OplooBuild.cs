using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static partial class OplooBuild
{
    // Shows the name of the game while the village loads.
    const string StartupPath = "Assets/Scenes/Startup.unity";
    const string ScenePath = "Assets/Scenes/Oploo.unity";
    const string Folder = "Assets/Oploo/";
    static Material Paint(string name, string color)
    {
        string path = Folder + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m,path);
        }
        ColorUtility.TryParseHtmlString("#"+color,out var tint);
        m.color=tint;
        m.SetFloat("_Smoothness",.08f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Buildings()
    {
        var root = new GameObject("Oploo • 3DBAG").transform;
        var walls = new[]{Paint("Brick","995848"),Paint("Sand","c29b79"),Paint("Clay","a46c53")};
        var tiles = new[]{Paint("Slate","464550"),Paint("Tile","8b4937")};
        var house = Paint("House","9d6957");
        const string asset = Folder+"Buildings.asset";
        var existing = AssetDatabase.LoadAllAssetsAtPath(asset).OfType<Mesh>().ToDictionary(m=>m.name);
        using var r = new BinaryReader(File.OpenRead("../Build/Oploo.bin"));
        int count=r.ReadInt32();
        if(count!=191) throw new InvalidDataException("Unexpected building count");
        for(int i=0;i<count;i++)
        {
            long id=r.ReadInt64();
            string name="BAG "+id;
            if(!existing.TryGetValue(name,out var mesh))
            {
                mesh=new Mesh{name=name};
                if(i==0 && !AssetDatabase.LoadMainAssetAtPath(asset)) AssetDatabase.CreateAsset(mesh,asset);
                else AssetDatabase.AddObjectToAsset(mesh,asset);
            }
            existing.Remove(name);
            mesh.Clear();
            var vertices = new System.Collections.Generic.List<Vector3>();
            int split=0;
            for(int j=0;j<2;j++)
            {
                int n=r.ReadInt32();
                if(n<=0 || n%3!=0) throw new InvalidDataException(name);
                for(int k=0;k<n;k++) vertices.Add(new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()));
                if(j==0) split=n;
            }
            bool isHouse=id==1702100000003480;
            bool mill=id==1702100000003679;
            if(isHouse)
            {
                OpenGroundFloor(vertices,ref split);
                for(int k=0;k<vertices.Count;k++)
                {
                    var v=vertices[k];
                    // This bay only rises through the first storey. Its scan
                    // pulled two roof vertices down into the western pitch.
                    if(v.x<9.21f) vertices[k]=new Vector3(9.27f,v.y>5?6.13f:v.y,v.z);
                }
            }
            if(id==1702100000004500)
            {
                // Cut the scanned spire off inside the replacement tower. The
                // adjacent porch has spurious high points from the same scan.
                for(int k=0;k<vertices.Count;k++)
                {
                    var v=vertices[k];
                    float side=(v.z-143.02f)*.936f-(v.x-29.9f)*.352f;
                    float cap=side>2.42f && v.x<31.6f?6.7f:v.x<33.2f?11.2f:20.2f;
                    if(v.y>cap) vertices[k]=new Vector3(v.x,cap,v.z);
                }
            }
            if(id==1702100000004500) OpenChurch(vertices,ref split);
            mesh.SetVertices(vertices);
            mesh.subMeshCount=2;
            mesh.SetTriangles(Enumerable.Range(0,split).ToArray(),0);
            mesh.SetTriangles(Enumerable.Range(split,vertices.Count-split).ToArray(),1);
            mesh.RecalculateNormals();
            PhysicsEditorMeshExtensions.SetPreBakeCollisionMesh(mesh,false,true);
            if(!isHouse && Mathf.Abs(mesh.bounds.min.y)>.001f) throw new InvalidDataException(name);
            ProjectUV(mesh);
            if(!isHouse && !mill) Facade(id, vertices, split);
            EditorUtility.SetDirty(mesh);
            var go=new GameObject(isHouse?"House":name);
            go.transform.SetParent(root);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials=new[]{isHouse?house:walls[id%3],tiles[isHouse?0:id%2]};
            go.AddComponent<MeshCollider>().sharedMesh=mesh;
            if(mill)
            {
                go.GetComponent<MeshRenderer>().enabled=false;
                go.GetComponent<MeshCollider>().enabled=false;
                // The segmented base and doorway are built in MillGreen.
            }
        }
        // Discard cached survey submeshes that fell outside the revised boundary.
        foreach(var old in existing.Values)
            if(old.name.StartsWith("BAG ") && AssetDatabase.IsSubAsset(old))
                AssetDatabase.RemoveObjectFromAsset(old);
    }

    static void Player(Light sun)
    {
        var player=new GameObject("Walker");
        player.layer=2;
        player.transform.position=new Vector3(14,.14f,-18.5f);
        var body=player.AddComponent<CharacterController>();
        body.height=1.84f;
        body.center=Vector3.up*.92f;
        body.radius=.32f;
        body.slopeLimit=48;
        var walk=player.AddComponent<VillageWalk>();
        walk.sun=sun;
        var camera=new GameObject("Main Camera"){tag="MainCamera"};
        walk.view=camera.AddComponent<Camera>();
        walk.view.nearClipPlane=.04f;
        walk.view.farClipPlane=500;
        walk.view.clearFlags=CameraClearFlags.Skybox;
        var plan=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"ZonePlan.json");
        walk.map=player.AddComponent<VillageMap>();
        walk.map.view=walk.view;
        walk.map.aerial=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Ground.jpg");
        walk.map.zones=JsonUtility.FromJson<VillageMap.Plan>(plan.text).zones;
        if(walk.map.zones.Length!=6) throw new InvalidDataException("Unexpected zone count");
        camera.AddComponent<AudioListener>();
        camera.transform.SetPositionAndRotation(new Vector3(10.8f,2.12f,-18.5f), Quaternion.Euler(9,90,0));
        var coat=Paint("Coat","238380");
        var dark=Paint("Charcoal","343b45");
        void Part(Transform parent,string name,Vector3 position,Vector3 scale,Material material)
        {
            var part=GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.name=name;
            part.transform.SetParent(parent,false);
            part.transform.localPosition=position;
            part.transform.localScale=scale;
            part.GetComponent<Renderer>().sharedMaterial=material;
        }
        Part(player.transform,"Jacket",Vector3.up*1.14f,new Vector3(.49f,.41f,.34f),coat);
        Part(player.transform,"Hood",Vector3.up*1.62f,new Vector3(.34f,.19f,.34f),dark);
        walk.limbs=new Transform[4];
        for(int i=0;i<4;i++)
        {
            bool leg=i<2;
            var joint=new GameObject(leg?"Hip":"Shoulder").transform;
            joint.SetParent(player.transform,false);
            joint.localPosition=new Vector3((i%2==0?1:-1)*(leg?.125f:.3f),leg?.85f:1.36f,0);
            walk.limbs[i]=joint;
            Part(joint,leg?"Leg":"Arm",Vector3.down*(leg?.37f:.25f),leg?new Vector3(.205f,.47f,.22f):new Vector3(.16f,.34f,.17f),leg?dark:coat);
        }
    }

    [MenuItem("Oploo/Rebuild survey scene")]
    public static void Generate()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name="PDOK aerial • temporary ground";
        floor.transform.position=new Vector3(0,-.5f,0);
        floor.transform.localScale=new Vector3(240,1,400);
        floor.GetComponent<Renderer>().enabled=false;
        var ground=GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(ground.GetComponent<Collider>());
        ground.transform.SetPositionAndRotation(new Vector3(15,0,0),Quaternion.Euler(90,0,0));
        ground.transform.localScale=new Vector3(600,600,1);
        var map=Paint("Survey","ffffff");
        map.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Ground.jpg");
        ground.GetComponent<Renderer>().sharedMaterial=map;
        foreach(int sign in new[]{-1,1})
        {
            var side=new GameObject("Edge").AddComponent<BoxCollider>();
            side.size=new Vector3(1,6,402);
            side.transform.position=new Vector3(sign*120,0,0);
            var end=new GameObject("Edge").AddComponent<BoxCollider>();
            end.size=new Vector3(242,6,1);
            end.transform.position=new Vector3(0,0,sign*200);
        }
        var light=new GameObject("Sun").AddComponent<Light>();
        light.type=LightType.Directional;
        light.shadows=LightShadows.Soft;
        light.color=new Color(1,.93f,.82f);
        light.intensity=2.15f;
        light.transform.rotation=Quaternion.Euler(52,-40,0);
        var sky=AssetDatabase.LoadAssetAtPath<Material>(Folder+"OplooSky.mat");
        if(!sky)
        {
            sky=new Material(Shader.Find("Oploo/Village sky"));
            AssetDatabase.CreateAsset(sky,Folder+"OplooSky.mat");
        }
        sky.SetTexture("_Clouds",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Clouds.png"));
        EditorUtility.SetDirty(sky);
        RenderSettings.skybox=sky;
        RenderSettings.sun=light;
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=new Color(.60f,.66f,.78f);
        RenderSettings.ambientEquatorColor=new Color(.60f,.58f,.54f);
        RenderSettings.ambientGroundColor=new Color(.46f,.39f,.32f);
        RenderSettings.fogColor=new Color(.78f,.86f,.94f);
        RenderSettings.fog=true;
        RenderSettings.fogMode=FogMode.Linear;
        RenderSettings.fogStartDistance=100;
        RenderSettings.fogEndDistance=270;
        details.Clear();
        Buildings();
        DressVillage();
        Player(light);
        Physics.SyncTransforms();
        if(Physics.CheckSphere(new Vector3(14,1,-18.5f),.4f,1)) throw new Exception("Spawn obstructed");
        PlayerSettings.productName="Call of Oploo Zombies";
        PlayerSettings.defaultScreenWidth=2560;
        PlayerSettings.defaultScreenHeight=1440;
        if(!EditorSceneManager.SaveScene(scene,ScenePath)) throw new Exception("Save failed");
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(StartupPath,true),new EditorBuildSettingsScene(ScenePath,true)};
        AssetDatabase.SaveAssets();
        Debug.Log("OPLOO survey saved");
    }

    public static void RefreshAndBuild()
    {
        Generate();
        Build();
    }

    // Include the GPU-driven shader variants only in the comparison player.
    public static void BuildOcclusionTest()
    {
        var pc=AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
        var mode=pc.gpuResidentDrawerMode;
        var settings=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
        var brg=settings.FindProperty("m_BrgStripping");
        int stripping=brg.intValue;
        bool cull=pc.gpuResidentDrawerEnableOcclusionCullingInCameras;
        try
        {
            brg.intValue=(int)BatchRendererGroupStrippingMode.KeepAll;
            settings.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"GPU test BRG variants {EditorGraphicsSettings.batchRendererGroupShaderStrippingMode}");
            if(EditorGraphicsSettings.batchRendererGroupShaderStrippingMode!=BatchRendererGroupStrippingMode.KeepAll)
                throw new InvalidOperationException("GPU test requires BRG variants");
            pc.gpuResidentDrawerMode=GPUResidentDrawerMode.InstancedDrawing;
            pc.gpuResidentDrawerEnableOcclusionCullingInCameras=true;
            EditorUtility.SetDirty(pc);
            AssetDatabase.SaveAssetIfDirty(pc);
            Build();
        }
        finally
        {
            settings.Update();
            settings.FindProperty("m_BrgStripping").intValue=stripping;
            settings.ApplyModifiedPropertiesWithoutUndo();
            pc.gpuResidentDrawerMode=mode;
            pc.gpuResidentDrawerEnableOcclusionCullingInCameras=cull;
            EditorUtility.SetDirty(pc);
            AssetDatabase.SaveAssetIfDirty(pc);
        }
    }

    public static void Build()
    {
        string output=System.Environment.GetEnvironmentVariable("OPLOO_BUILD_DIR") ?? "../Build/Windows";
        bool timing=PlayerSettings.enableFrameTimingStats;
        try
        {
            // Custom resolution uses GPU timings during matches.
            PlayerSettings.enableFrameTimingStats=true;
            var report=BuildPipeline.BuildPlayer(new[]{StartupPath,ScenePath},Path.Combine(output,"Call of Oploo Zombies.exe"),BuildTarget.StandaloneWindows64,BuildOptions.None);
            if(report.summary.result!=BuildResult.Succeeded) throw new Exception("Build failed");
        }
        finally { PlayerSettings.enableFrameTimingStats=timing; }
    }
}
