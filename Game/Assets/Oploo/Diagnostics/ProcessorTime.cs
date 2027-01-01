using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

// What takes the processor's time. Add -oplooMarkers to -oplooHorde or -oplooBenchmark. It needs a player
// built with OPLOO_DEVELOPMENT=1, because Unity leaves most of its own names out of others.
internal static class Spent
{
    internal static readonly bool Ask=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-oplooMarkers")>=0;
    internal static bool Busy;
    internal static readonly ProfilerMarker
        Match=new("Oploo match rules"),Actors=new("Oploo people and things"),Music=new("Oploo music"),
        Weather=new("Oploo weather"),Fall=new("Oploo decline"),Look=new("Oploo grass, glass and haze"),
        Mirrors=new("Oploo reflections"),Grade=new("Oploo grade"),Fires=new("Oploo fires and rain"),Hud=new("Oploo screen texts");

    // Times include everything that runs inside. A few names at a time, so that measuring itself takes little.
    internal static IEnumerator List(string place)
    {
        Busy=true;
        double warm=Time.realtimeSinceStartupAsDouble+4;
        while(Time.realtimeSinceStartupAsDouble<warm) yield return null;
        var handles=new List<ProfilerRecorderHandle>();
        ProfilerRecorderHandle.GetAvailable(handles);
        var found=new List<(string name,double main,double all,double times)>();
        var names=new List<(ProfilerRecorderHandle handle,string name)>();
        foreach(var handle in handles)
        {
            var d=ProfilerRecorderHandle.GetDescription(handle);
            if(d.UnitType==ProfilerMarkerDataUnit.TimeNanoseconds) names.Add((handle,d.Category+" / "+d.Name));
        }
        const int Group=120,Frames=40;
        var main=new ProfilerRecorder[Group];
        var all=new ProfilerRecorder[Group];
        int frames=0;
        double spent=0;
        for(int from=0;from<names.Count;from+=Group)
        {
            int count=Mathf.Min(Group,names.Count-from);
            for(int i=0;i<count;i++)
            {
                main[i]=new ProfilerRecorder(names[from+i].handle,Frames,ProfilerRecorderOptions.Default|ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
                all[i]=new ProfilerRecorder(names[from+i].handle,Frames,ProfilerRecorderOptions.Default);
                main[i].Start();
                all[i].Start();
            }
            double start=Time.realtimeSinceStartupAsDouble;
            for(int i=0;i<=Frames;i++) yield return null;
            spent+=Time.realtimeSinceStartupAsDouble-start;
            frames+=Frames+1;
            for(int i=0;i<count;i++)
            {
                double Mean(ProfilerRecorder r,out double times)
                {
                    double sum=0;
                    times=0;
                    for(int k=0;k<r.Count;k++){var s=r.GetSample(k);sum+=s.Value;times+=s.Count;}
                    times/=Frames;
                    return sum/Frames/1e6;
                }
                double here=Mean(main[i],out _),everywhere=Mean(all[i],out double often);
                if(everywhere>.01) found.Add((names[from+i].name,here,everywhere,often));
                main[i].Dispose();
                all[i].Dispose();
            }
        }
        Debug.Log($"Spent | {place} | {GraphicsLevel.Current.Name} | names {names.Count} | frame {spent/frames*1000:F2} ms");
        foreach(var f in found.OrderByDescending(f=>f.main).Take(90))
            Debug.Log($"Spent | {place} | main thread | {f.name} | {f.main:F3} ms | {f.times:F1} times");
        foreach(var f in found.Where(f=>f.all-f.main>.03).OrderByDescending(f=>f.all-f.main).Take(50))
            Debug.Log($"Spent | {place} | other threads | {f.name} | {f.all-f.main:F3} ms | {f.times:F1} times");
        Busy=false;
    }
}

public partial class VillageWalk
{
    IEnumerator Standing()
    {
        yield return null;
        Stroll();
        yield return null;
        var canvas=Easel();
        var street=SchoolStreet();
        foreach(var (name,at,yaw,night) in new (string,Vector3,float,bool)[]
        {
            ("street at night",new(1.5f,.15f,-30),4,true),
            ("Vloetweg back",street(100),53.13f,false)
        })
        {
            SetLight(night);
            Stand(at);
            StartCoroutine(Spent.List(name));
            while(Spent.Busy)
            {
                FollowRoute(at,yaw,0,1f/60);
                view.Render();
                yield return null;
            }
        }
        view.targetTexture=null;
        RenderTexture.ReleaseTemporary(canvas);
        Debug.Log("Spent completed");
        Application.Quit(0);
    }
}
