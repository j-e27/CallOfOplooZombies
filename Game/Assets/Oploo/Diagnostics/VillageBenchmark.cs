using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Profiling;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;

// Explicit opt-in. The normal player never allocates a benchmark target.
public static class VillageBenchmark
{
    static readonly string[] Args=System.Environment.GetCommandLineArgs();
    internal static readonly bool CompareGPU=System.Array.IndexOf(Args,"-oplooGpuTest")>=0;
    static readonly bool Occlusion=System.Array.IndexOf(Args,"-oplooOcclusion")>=0;
    static readonly bool Drawer=Occlusion || System.Array.IndexOf(Args,"-oplooDrawer")>=0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ConfigureGPU()
    {
        if((CompareTrees && (CompareGPU || CompareSill)) || (PreviewTrees && (CompareTrees || CompareGPU || CompareSill)))
        {
            Debug.LogError("Run the tree preview and tree comparison separately from other rendering trials.");
            Application.Quit(2);
            return;
        }
        if(!CompareGPU) return;
        var pc=(UniversalRenderPipelineAsset)QualitySettings.renderPipeline;
        if(!pc || pc.gpuResidentDrawerMode==GPUResidentDrawerMode.Disabled || CompareSill)
        {
            Debug.LogError("GPU test requires OplooBuild.BuildOcclusionTest without -oplooSillTest");
            Application.Quit(2);
            return;
        }
        pc.gpuResidentDrawerEnableOcclusionCullingInCameras=Occlusion;
        pc.gpuResidentDrawerMode=Drawer?GPUResidentDrawerMode.InstancedDrawing:GPUResidentDrawerMode.Disabled;
    }

    internal static readonly bool CompareSill=System.Array.IndexOf(Args,"-oplooSillTest")>=0;
    internal static readonly bool CompareTrees=System.Array.IndexOf(Args,"-oplooTreeTest")>=0;
    internal static readonly bool PreviewTrees=System.Array.IndexOf(Args,"-oplooTreeCards")>=0;

    // Build the trial from the final mesh after the village has extracted its facades.
    // Preserve the original renderer and swap visibility outside the timed interval.
    internal sealed class SillTrial
    {
        readonly MeshRenderer source;
        readonly GameObject root;
        internal SillTrial()
        {
            var t=GameObject.Find("Village street detail").transform.Find("Sill");
            source=t.GetComponent<MeshRenderer>();
            var mesh=t.GetComponent<MeshFilter>().sharedMesh;
            var v=mesh.vertices;
            var indices=mesh.triangles;
            var cells=new Dictionary<Vector2Int,List<int>>();
            for(int i=0;i<indices.Length;i+=3)
            {
                var centre=(v[indices[i]]+v[indices[i+1]]+v[indices[i+2]])/3;
                var cell=new Vector2Int(Mathf.FloorToInt(centre.x/128),Mathf.FloorToInt(centre.z/128));
                if(!cells.TryGetValue(cell,out var list)) cells.Add(cell,list=new List<int>());
                list.Add(indices[i]);list.Add(indices[i+1]);list.Add(indices[i+2]);
            }
            root=new GameObject("Sill trial");
            root.transform.SetParent(t,false);
            var normals=mesh.normals;
            var tangents=mesh.tangents;
            var uv=mesh.uv;
            int total=0;
            foreach(var pair in cells)
            {
                var ids=pair.Value;
                var part=new Mesh{name="Sill "+pair.Key};
                if(ids.Count>65535) part.indexFormat=IndexFormat.UInt32;
                part.SetVertices(ids.ConvertAll(i=>v[i]));
                if(normals.Length>0) part.SetNormals(ids.ConvertAll(i=>normals[i]));
                if(tangents.Length>0) part.SetTangents(ids.ConvertAll(i=>tangents[i]));
                if(uv.Length>0) part.SetUVs(0,ids.ConvertAll(i=>uv[i]));
                for(int i=0;i<ids.Count;i++) ids[i]=i;
                part.SetTriangles(ids,0);
                total+=(int)part.GetIndexCount(0);
                part.UploadMeshData(true);
                var node=new GameObject(part.name){layer=t.gameObject.layer};
                node.transform.SetParent(root.transform,false);
                node.AddComponent<MeshFilter>().sharedMesh=part;
                var r=node.AddComponent<MeshRenderer>();
                r.sharedMaterials=source.sharedMaterials;
                r.shadowCastingMode=source.shadowCastingMode;
                r.receiveShadows=source.receiveShadows;
                r.lightProbeUsage=source.lightProbeUsage;
                r.reflectionProbeUsage=source.reflectionProbeUsage;
                r.renderingLayerMask=source.renderingLayerMask;
            }
            if(!source.enabled || total!=indices.Length || cells.Count<2) throw new System.InvalidOperationException("Sill trial mesh");
            Debug.Log($"Sill trial triangles={total/3} cells={cells.Count} bounds={mesh.bounds}");
            Split(false);
        }
        internal void Split(bool split)
        {
            source.forceRenderingOff=split;
            root.SetActive(split);
        }
    }

    // Seconds, east, north, camera heading and pitch. Follow the measured road
    // bends while using the walker's collision, animation and camera code.
    static readonly (float time,float x,float z,float yaw,float pitch)[] Survey =
    {
        (0,14,-18.5f,90,9), (4,27.8f,-18.5f,90,6), (7.5f,39.46f,-18.5f,90,6),
        (8.5f,39.46f,-18.5f,180,7), (13.5f,39.46f,-35.7f,180,5),
        (15,39.46f,-35.7f,264,3), (24,8,-37,275,2), (27,1.5f,-37,341,1),
        // Pass the abandoned vehicle on its east side, clear of the wheels.
        (31,1.5f,-23,48,-5), (32,1.5f,-20,90,-7), (34,1.5f,-13,4,0),
        // Around the three barriers, which each close half of the road (WatchView.BuildStreetCover).
        (41.1f,3.2f,12,5,0), (42.8f,3.35f,18,6,0), (45,2.8f,26,6,0), (47,2.95f,33,6,0), (48.6f,3.1f,39,6,0),
        (57.6f,9.2f,71,6,0), (59.9f,9.65f,79,6,0), (72,13.2f,122,10,-3),
        (78,16.3f,143,12,-8), (83,19.2f,160,1,-5), (85,18.3f,161,-77,-5),
        (86,18.3f,161,-77,-5), (88,18.3f,154,177,-8), (90,17.4f,147,114,-17)
    };
    // The same pace along the Vloetweg to its far end and back, past the garage and the café terrace.
    static readonly bool Vloetweg=System.Array.IndexOf(Args,"-oplooVloetweg")>=0;
    static (float time,float x,float z,float yaw,float pitch) On(float time,float along,float side,float turn,float pitch)
    {
        var p=WatchView.SchoolRoute.Along(along,side);
        return (time,p.x,p.z,143.13f+turn,pitch);
    }
    static readonly (float time,float x,float z,float yaw,float pitch)[] Route = !Vloetweg?Survey:new[]
    {
        On(0,8,0,90,0), On(40,146,0,90,0), On(42,146,0,180,0), On(44,146,0,270,0),
        On(58,103,0,270,0), On(60,101,0,360,0), On(62,101,0,360,0), On(64,99,0,270,0),
        On(72,73,0,300,0), On(74,71,0,360,0), On(77,71,0,360,0), On(79,69,0,270,0),
        On(88,38,0,270,0), On(90,34,0,200,0)
    };

    static float Follow(VillageWalk walk,float seconds,float dt)
    {
        int i=1;
        while(i<Route.Length-1 && Route[i].time<seconds) i++;
        var a=Route[i-1];
        var b=Route[i];
        float u=Mathf.InverseLerp(a.time,b.time,seconds);
        var target=new Vector3(Mathf.Lerp(a.x,b.x,u),0,Mathf.Lerp(a.z,b.z,u));
        if(Vloetweg)
        {
            // The bus and the barricades close this street, so pass through them.
            var body=walk.GetComponent<CharacterController>();
            body.enabled=false;
            walk.transform.position=new Vector3(target.x,.15f,target.z);
            body.enabled=true;
            walk.fallSpeed=0;
            walk.FollowRoute(target,Mathf.LerpAngle(a.yaw,b.yaw,u),Mathf.Lerp(a.pitch,b.pitch,u),dt);
            return 0;
        }
        return walk.FollowRoute(target,Mathf.LerpAngle(a.yaw,b.yaw,u),Mathf.Lerp(a.pitch,b.pitch,u),dt);
    }

    public static IEnumerator Run(VillageWalk walk,CharacterController body)
    {
        yield return null;
        if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            Debug.LogError("The benchmark needs a graphics device.");
            Application.Quit(2);
            yield break;
        }
        // The Vloetweg is only built when someone leaves the menu.
        walk.Stroll();
        yield return null;
        bool quick=System.Array.IndexOf(Args,"-oplooQuick")>=0;
        var trial=CompareSill?new SillTrial():null;
        var trees=CompareTrees?new TreeTrial():null;
        int runs=CompareSill || CompareTrees?(quick?2:6):quick?1:3;
        bool counters=CompareSill || CompareGPU || CompareTrees || System.Array.IndexOf(Args,"-oplooCounts")>=0;
        Application.targetFrameRate=-1;
        Application.runInBackground=true;
        var camera=walk.view;
        var target=RenderTexture.GetTemporary(2560,1440,24,RenderTextureFormat.ARGB32);
        var probe=new Texture2D(16,16,TextureFormat.RGB24,false);
        var samples=new List<double>(100000);
        var initial=Vloetweg?new Vector3(Route[0].x,.15f,Route[0].z):walk.transform.position;
        camera.enabled=false;
        camera.targetTexture=target;
        var timer=new Stopwatch();
        int renders=0;
        float wanted=GraphicsLevel.Fit(camera),scale=UniversalRenderPipeline.asset.renderScale;
        bool ok=Mathf.Approximately(scale,wanted) && (trees==null || trees.Valid);
        void Rendered(ScriptableRenderContext context,Camera rendered)
        {
            if(rendered==camera && rendered.pixelWidth==2560 && rendered.pixelHeight==1440) renders++;
        }
        RenderPipelineManager.endCameraRendering+=Rendered;
        Color32 Flush()
        {
            var old=RenderTexture.active;
            RenderTexture.active=target;
            probe.ReadPixels(new Rect(1272,712,16,16),0,0,false);
            RenderTexture.active=old;
            return probe.GetPixel(8,8);
        }
        Debug.Log($"OPLOO benchmark | {GraphicsLevel.Current.Name} | {SystemInfo.graphicsDeviceName} | {target.width}x{target.height} scale={scale} offscreen, no VSync, daylight, solo, {(Vloetweg?"Vloetweg":"Grotestraat")}");
        for(int run=1;run<=runs;run++)
        {
            bool alternate=run is 2 or 3 or 6;
            trial?.Split(alternate);
            trees?.Set(alternate);
            body.enabled=false;
            walk.transform.position=initial;
            body.enabled=true;
            samples.Clear();
            timer.Restart();
            do
            {
                Follow(walk,0,1f/60);
                camera.Render();
                yield return null;
            }while(timer.Elapsed.TotalSeconds<(quick?1:5));
            var first=Flush();
            if(CompareGPU)
            {
                bool active=GPUResidentDrawer.IsInstanceOcclusionCullingEnabled() && camera.GetUniversalAdditionalCameraData().scriptableRenderer.supportsGPUOcclusion;
                Debug.Log($"GPU test drawerRequested={Drawer} occlusionActive={active}");
                ok &= active==Occlusion;
            }
            using var calls=counters?ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count"):default;
            using var triangles=counters?ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count"):default;
            double draws=0,tris=0;
            int recorded=0;
            renders=0;
            timer.Restart();
            double elapsed=0;
            float worstError=0,worstTime=0;
            Vector3 worstPosition=default;
            do
            {
                double frameStart=timer.Elapsed.TotalSeconds;
                float t=quick?(float)frameStart*9:(float)frameStart;
                // In the short check, step the route at nine times normal speed.
                float dt=samples.Count==0?1f/60:(float)(samples[^1]/1000);
                float error=Follow(walk,t,quick?dt*9:dt);
                if(error>worstError)
                {
                    worstError=error;
                    worstTime=t;
                    worstPosition=walk.transform.position;
                }
                camera.Render();
                yield return null;
                if(counters && calls.Valid && triangles.Valid)
                {
                    long drawCount=calls.LastValue,triangleCount=triangles.LastValue;
                    if(drawCount>0 && triangleCount>0)
                    {
                        draws+=drawCount;
                        tris+=triangleCount;
                        recorded++;
                    }
                }
                var now=timer.Elapsed.TotalSeconds;
                samples.Add((now-elapsed)*1000);
                elapsed=now;
            }while(elapsed<(quick?10:90));
            // Wait for the final GPU submission once, outside the individual frames.
            var last=Flush();
            elapsed=timer.Elapsed.TotalSeconds;
            if(CompareGPU && quick)
            {
                var previous=RenderTexture.active;
                RenderTexture.active=target;
                var shot=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                shot.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                RenderTexture.active=previous;
                string mode=Occlusion?"Cull":Drawer?"Drawer":"Base";
                System.IO.Directory.CreateDirectory("Build/Captures");
                System.IO.File.WriteAllBytes($"Build/Captures/Gpu{mode}.png",shot.EncodeToPNG());
                Object.Destroy(shot);
            }
            samples.Sort();
            int slowCount=Mathf.Max(1,Mathf.CeilToInt(samples.Count*.01f));
            double slowMs=0;
            for(int j=0;j<slowCount;j++) slowMs+=samples[samples.Count-1-j];
            if(counters)
            {
                string label=CompareSill?$"Sill split={alternate}":CompareTrees?$"Tree cards={alternate}":CompareGPU?"GPU test":"Route";
                if(recorded!=samples.Count)
                {
                    Debug.LogError($"Incomplete {label} counters samples={recorded}/{samples.Count} triangles={tris}");
                    ok=false;
                }
                else Debug.Log($"{label} draws={draws/recorded:F1} triangles={tris/recorded:F0} samples={recorded}");
            }
            Debug.Log($"OPLOO run {run}/{runs} frames={samples.Count} seconds={elapsed:F3} avgFPS={samples.Count/elapsed:F1} low1FPS={1000*slowCount/slowMs:F1} p99ms={samples[samples.Count-slowCount]:F2} pathError={worstError:F2}m end={walk.transform.position}");
            Debug.Log($"OPLOO verified renders={renders} centre pixel {first} to {last}");
            if(worstError>=1)
            {
                Debug.Log($"Route deviation at {worstTime:F2}s near {worstPosition}");
                foreach(var obstacle in Physics.OverlapSphere(worstPosition+Vector3.up,.8f))
                    Debug.Log($"Nearby collider {obstacle.name} bounds {obstacle.bounds}");
            }
            ok &= worstError<1 && renders==samples.Count && !first.Equals(last);
        }
        RenderPipelineManager.endCameraRendering-=Rendered;
        camera.targetTexture=null;
        RenderTexture.ReleaseTemporary(target);
        Object.Destroy(probe);
        Debug.Log($"OPLOO route completed={ok}");
        Application.Quit(ok?0:1);
    }
}
