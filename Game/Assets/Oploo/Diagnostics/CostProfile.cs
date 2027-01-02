using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Start with -oplooBenchmark -oplooCosts. From fixed viewpoints it leaves out one kind of thing at a
// time, and logs how much time of the graphics card and of the main thread that saves.
public partial class VillageWalk
{
    internal static readonly bool AskCosts=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-oplooCosts")>=0;

    static string Kind(Renderer r)
    {
        var t=r.transform;
        string name=t.name;
        while(t.parent)
        {
            if(!t.parent.parent) return t.parent.name+"/"+t.name;
            t=t.parent;
        }
        return name;
    }

    static long Triangles(Renderer r)
    {
        var mesh=r is SkinnedMeshRenderer skin?skin.sharedMesh:r.TryGetComponent(out MeshFilter filter)?filter.sharedMesh:null;
        if(!mesh) return 0;
        long indices=0;
        for(int i=0;i<mesh.subMeshCount;i++) indices+=mesh.GetIndexCount(i);
        return indices/3;
    }

    IEnumerator Costs()
    {
        yield return null;
        // The Vloetweg is only built when someone leaves the menu.
        Stroll();
        yield return null;
        Application.targetFrameRate=-1;
        Application.runInBackground=true;
        // The camera smooths edges only as far as its target does.
        int samples=GraphicsLevel.Current.Samples;
        var target=RenderTexture.GetTemporary(1920,1080,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,samples);
        var rough=RenderTexture.GetTemporary(1920,1080,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,1);
        var middling=RenderTexture.GetTemporary(1920,1080,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,2);
        view.enabled=false;
        view.targetTexture=target;
        var data=view.GetUniversalAdditionalCameraData();
        var pipeline=UniversalRenderPipeline.asset;
        var timing=new FrameTiming[1];
        var gpu=new List<double>();
        var cpu=new List<double>();
        var wall=new List<double>();
        using var calls=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count");
        using var triangles=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count");
        static double Middle(List<double> list){if(list.Count==0) return 0;list.Sort();return list[list.Count/2];}
        (double gpu,double cpu,double wall,long draws,long triangles) result=default;
        IEnumerator Measure()
        {
            gpu.Clear();cpu.Clear();wall.Clear();
            var timer=System.Diagnostics.Stopwatch.StartNew();
            double last=0;
            for(int i=0;i<14 || (i<70 && last<.5);i++)
            {
                view.Render();
                yield return null;
                double now=timer.Elapsed.TotalSeconds;
                FrameTimingManager.CaptureFrameTimings();
                // Timings arrive a few frames late.
                if(i>=8 && FrameTimingManager.GetLatestTimings(1,timing)>0)
                {
                    if(timing[0].gpuFrameTime>0) gpu.Add(timing[0].gpuFrameTime);
                    if(timing[0].cpuMainThreadFrameTime>0) cpu.Add(timing[0].cpuMainThreadFrameTime);
                    wall.Add((now-last)*1000);
                }
                last=now;
            }
            result=(Middle(gpu),Middle(cpu),Middle(wall),calls.LastValue,triangles.LastValue);
        }
        var street=SchoolStreet();
        var views=new (string name,Vector3 at,float yaw,float pitch,bool night)[]
        {
            ("garden",new(14,.15f,-18.5f),90,6,false),
            ("street",new(1.5f,.15f,-30),4,0,false),
            ("street at night",new(1.5f,.15f,-30),4,0,true),
            ("church",new(13.2f,.15f,122),10,-3,false),
            ("Vloetweg",street(8),233.13f,0,false),
            ("Vloetweg back",street(100),53.13f,0,false),
            ("Vloetweg back at night",street(100),53.13f,0,true)
        };
        Debug.Log($"Costs {GraphicsLevel.Current.Name} on {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType}), {target.width}x{target.height}");
        foreach(var v in views)
        {
            SetLight(v.night);
            body.enabled=false;
            transform.position=v.at;
            body.enabled=true;
            for(int i=0;i<90;i++)
            {
                FollowRoute(v.at,v.yaw,v.pitch,1f/60);
                view.Render();
                yield return null;
            }
            // Lamps, fires and smoke stop here, so that every measurement sees the same picture.
            var shown=Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude).Where(r=>r.enabled && r.isVisible && !r.forceRenderingOff).ToArray();
            var lamps=Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude).Where(l=>l.enabled && l.type!=LightType.Directional).ToArray();
            yield return Measure();
            var whole=result;
            Debug.Log($"Costs | {v.name} | everything | gpu {whole.gpu:F3} | main {whole.cpu:F3} | frame {whole.wall:F3} | draws {whole.draws} | triangles {whole.triangles} | renderers {shown.Length} | lamps {lamps.Length}");
            string Tell()=>$"gpu {whole.gpu-result.gpu:F3} | main {whole.cpu-result.cpu:F3} | frame {whole.wall-result.wall:F3} | draws {whole.draws-result.draws} | triangles {whole.triangles-result.triangles}";
            var trials=new List<(string name,System.Action off,System.Action on)>();
            void Leave(string name,Renderer[] these)=>trials.Add((name,()=>{foreach(var r in these) if(r) r.forceRenderingOff=true;},()=>{foreach(var r in these) if(r) r.forceRenderingOff=false;}));
            float scale=pipeline.renderScale,far=view.farClipPlane;
            trials.Add(("a third fewer lines",()=>pipeline.renderScale=scale*.667f,()=>pipeline.renderScale=scale));
            if(samples>1) trials.Add(("smooth edges",()=>{pipeline.msaaSampleCount=1;view.targetTexture=rough;},()=>{pipeline.msaaSampleCount=samples;view.targetTexture=target;}));
            if(samples>2) trials.Add(("half of the smooth edges",()=>{pipeline.msaaSampleCount=2;view.targetTexture=middling;},()=>{pipeline.msaaSampleCount=samples;view.targetTexture=target;}));
            bool shadows=data.renderShadows,post=data.renderPostProcessing;
            trials.Add(("all shadows",()=>data.renderShadows=false,()=>data.renderShadows=shadows));
            trials.Add(("all afterwork",()=>data.renderPostProcessing=false,()=>data.renderPostProcessing=post));
            int table=pipeline.colorGradingLutSize;
            trials.Add(("large table of colours",()=>pipeline.colorGradingLutSize=16,()=>pipeline.colorGradingLutSize=table));
            var smooth=data.antialiasing;
            trials.Add(("smoothed picture",()=>data.antialiasing=AntialiasingMode.None,()=>data.antialiasing=smooth));
            trials.Add(("shade in corners and mirrors",()=>data.SetRenderer(2),()=>data.SetRenderer(GraphicsLevel.Drawn)));
            trials.Add(("lamps",()=>{foreach(var l in lamps) l.enabled=false;},()=>{foreach(var l in lamps) l.enabled=true;}));
            var eye=view.transform.position;
            var distant=lamps.OrderBy(l=>(l.transform.position-eye).sqrMagnitude/(l.range*l.range)).Skip(8).ToArray();
            trials.Add(("all but the 8 nearest lamps",()=>{foreach(var l in distant) l.enabled=false;},()=>{foreach(var l in distant) l.enabled=true;}));
            var clear=view.clearFlags;
            trials.Add(("sky",()=>view.clearFlags=CameraClearFlags.SolidColor,()=>view.clearFlags=clear));
            var screens=Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude).Where(c=>c.enabled && c.isRootCanvas).ToArray();
            trials.Add(("interface",()=>{foreach(var c in screens) c.enabled=false;},()=>{foreach(var c in screens) c.enabled=true;}));
            trials.Add(("far half",()=>view.farClipPlane=far*.5f,()=>view.farClipPlane=far));
            int mask=view.cullingMask;
            trials.Add(("every object",()=>view.cullingMask=0,()=>view.cullingMask=mask));
            foreach(var group in shown.GroupBy(r=>r.sharedMaterial?r.sharedMaterial.shader.name:"none")) Leave("shader "+group.Key,group.ToArray());
            foreach(var group in shown.GroupBy(Kind).OrderByDescending(g=>g.Sum(Triangles)).Take(22)) Leave("group "+group.Key,group.ToArray());
            foreach(var (name,off,on) in trials)
            {
                off();
                yield return Measure();
                on();
                Debug.Log($"Costs | {v.name} | {name} | "+Tell());
            }
            yield return Measure();
            Debug.Log($"Costs | {v.name} | nothing (drift) | "+Tell());
            // What the largest groups are made of, by name.
            foreach(var group in shown.GroupBy(r=>Kind(r)+" > "+r.name).OrderByDescending(g=>g.Sum(Triangles)).Take(25))
                Debug.Log($"Parts | {v.name} | {group.Key} | renderers {group.Count()} | triangles {group.Sum(Triangles)}");
            Picture("Costs "+GraphicsLevel.Current.Name+" "+v.name,target);
        }
        view.targetTexture=null;
        RenderTexture.ReleaseTemporary(target);
        RenderTexture.ReleaseTemporary(rough);
        RenderTexture.ReleaseTemporary(middling);
        Debug.Log("Costs completed");
        Application.Quit(0);
    }

    // With -oplooHorde -oplooCosts: what each part of a full fight costs, on the real screen and with everybody standing still.
    IEnumerator HordeCosts()
    {
        var shown=Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude).Where(r=>r.enabled && r.isVisible && !r.forceRenderingOff).ToArray();
        var screens=Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude).Where(c=>c.enabled && c.isRootCanvas).ToArray();
        var data=view.GetUniversalAdditionalCameraData();
        var pipeline=UniversalRenderPipeline.asset;
        double frame=0;
        IEnumerator Measure()
        {
            for(int i=0;i<4;i++) yield return null;
            var timer=System.Diagnostics.Stopwatch.StartNew();
            int count=0;
            while(count<8 || timer.Elapsed.TotalSeconds<1 && count<200){yield return null;count++;}
            frame=timer.Elapsed.TotalMilliseconds/count;
        }
        yield return Measure();
        double whole=frame;
        Debug.Log($"Horde costs | everything | frame {whole:F2} | triangles {shown.Sum(Triangles)} | renderers {shown.Length} | scale {pipeline.renderScale:F3}");
        var trials=new List<(string name,System.Action off,System.Action on)>();
        void Leave(string name,Renderer[] these)=>trials.Add(($"{name} ({these.Length}, {these.Sum(Triangles)} triangles)",()=>{foreach(var r in these) if(r) r.forceRenderingOff=true;},()=>{foreach(var r in these) if(r) r.forceRenderingOff=false;}));
        float scale=pipeline.renderScale;
        int mask=view.cullingMask;
        bool post=data.renderPostProcessing;
        var clear=view.clearFlags;
        trials.Add(("a third fewer lines",()=>pipeline.renderScale=scale*.667f,()=>pipeline.renderScale=scale));
        trials.Add(("every object",()=>view.cullingMask=0,()=>view.cullingMask=mask));
        trials.Add(("the whole camera",()=>view.enabled=false,()=>view.enabled=true));
        trials.Add(("all afterwork",()=>data.renderPostProcessing=false,()=>data.renderPostProcessing=post));
        trials.Add(("sky",()=>view.clearFlags=CameraClearFlags.SolidColor,()=>view.clearFlags=clear));
        trials.Add(("interface",()=>{foreach(var c in screens) c.enabled=false;},()=>{foreach(var c in screens) c.enabled=true;}));
        Leave("moving bodies",shown.Where(r=>r is SkinnedMeshRenderer).ToArray());
        foreach(var group in shown.GroupBy(r=>r.sharedMaterial?r.sharedMaterial.shader.name:"none")) Leave("shader "+group.Key,group.ToArray());
        foreach(var group in shown.GroupBy(Kind).OrderByDescending(g=>g.Sum(Triangles)).Take(15)) Leave("group "+group.Key,group.ToArray());
        foreach(var (name,off,on) in trials)
        {
            off();
            yield return Measure();
            on();
            Debug.Log($"Horde costs | {name} | frame {whole-frame:F2}");
        }
        yield return Measure();
        Debug.Log($"Horde costs | nothing (drift) | frame {whole-frame:F2}");
    }

    static System.Func<float,Vector3> SchoolStreet()=>along=>
    {
        var p=WatchView.SchoolRoute.Along(along);
        return new(p.x,.15f,p.z);
    };

    static void Picture(string name,RenderTexture from)
    {
        var old=RenderTexture.active;
        RenderTexture.active=from;
        var shot=new Texture2D(from.width,from.height,TextureFormat.RGB24,false);
        shot.ReadPixels(new Rect(0,0,from.width,from.height),0,0);
        RenderTexture.active=old;
        System.IO.Directory.CreateDirectory("Build/Captures");
        System.IO.File.WriteAllBytes($"Build/Captures/{name.Replace(' ','-')}.png",shot.EncodeToPNG());
        Destroy(shot);
    }
}
