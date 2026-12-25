using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;

// Explicit opt-in. The normal player never allocates a benchmark target.
public static class VillageBenchmark
{
    // Seconds, east, north, camera heading and pitch. Follow the measured road
    // bends while using the walker's collision, animation and camera code.
    static readonly (float time,float x,float z,float yaw,float pitch)[] Route =
    {
        (0,14,-18.5f,90,9), (4,27.8f,-18.5f,90,6), (7.5f,39.46f,-18.5f,90,6),
        (8.5f,39.46f,-18.5f,180,7), (13.5f,39.46f,-35.7f,180,5),
        (15,39.46f,-35.7f,264,3), (24,8,-37,275,2), (27,1.5f,-37,341,1),
        // Pass the abandoned vehicle on its east side, clear of the wheels.
        (31,1.5f,-23,48,-5), (32,1.5f,-20,90,-7), (34,1.5f,-13,4,0),
        (45,2.77f,26,6,0), (59,8.05f,76,6,0), (72,13.2f,122,10,-3),
        (78,16.3f,143,12,-8), (83,19.2f,160,1,-5), (85,18.3f,161,-77,-5),
        (86,18.3f,161,-77,-5), (88,18.3f,154,177,-8), (90,17.4f,147,114,-17)
    };

    static float Follow(VillageWalk walk,float seconds,float dt)
    {
        int i=1;
        while(i<Route.Length-1 && Route[i].time<seconds) i++;
        var a=Route[i-1];
        var b=Route[i];
        float u=Mathf.InverseLerp(a.time,b.time,seconds);
        var target=new Vector3(Mathf.Lerp(a.x,b.x,u),0,Mathf.Lerp(a.z,b.z,u));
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
        bool quick=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-oplooQuick")>=0;
        int runs=quick?1:3;
        Application.targetFrameRate=-1;
        Application.runInBackground=true;
        var camera=walk.view;
        var target=RenderTexture.GetTemporary(2560,1440,24,RenderTextureFormat.ARGB32);
        var probe=new Texture2D(16,16,TextureFormat.RGB24,false);
        var samples=new List<double>(100000);
        var initial=walk.transform.position;
        camera.enabled=false;
        camera.targetTexture=target;
        var timer=new Stopwatch();
        int renders=0;
        float wanted=GraphicsLevel.Fit(camera),scale=UniversalRenderPipeline.asset.renderScale;
        bool ok=Mathf.Approximately(scale,wanted);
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
        Debug.Log($"OPLOO benchmark | {GraphicsLevel.Current.Name} | {SystemInfo.graphicsDeviceName} | {target.width}x{target.height} scale={scale} offscreen, no VSync, daylight, solo");
        for(int run=1;run<=runs;run++)
        {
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
                var now=timer.Elapsed.TotalSeconds;
                samples.Add((now-elapsed)*1000);
                elapsed=now;
            }while(elapsed<(quick?10:90));
            // Wait for the final GPU submission once, outside the individual frames.
            var last=Flush();
            elapsed=timer.Elapsed.TotalSeconds;
            samples.Sort();
            int slowCount=Mathf.Max(1,Mathf.CeilToInt(samples.Count*.01f));
            double slowMs=0;
            for(int j=0;j<slowCount;j++) slowMs+=samples[samples.Count-1-j];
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
