using System.Collections;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed partial class NightWatch
{
    // Keep the full group alive while pathfinding, firing and attacks run normally.
    internal void HoldHorde()
    {
        Health=MaxHealth;
        foreach(var enemy in active) enemy.hp=100000;
    }
}

public partial class VillageWalk
{
    // Exercise overrides without writing to the player's preferences.
    void CheckGraphics()
    {
        var before=(int[])values.Clone();
        var original=GraphicsLevel.Current;
        try
        {
            int quality=(int)Pref.Quality,count=options[quality].labels.Length;
            for(int i=0;i<count;i++)
            {
                values[quality]=i;
                int left=(i+count-1)%count,right=(i+1)%count;
                if(NextOption(quality,-1)!=left || NextOption(quality,1)!=right ||
                    NextOption(quality,OptionDirection(-8))!=left || NextOption(quality,OptionDirection(10))!=left ||
                    NextOption(quality,OptionDirection(OptionWidth*.5f-1))!=left ||
                    NextOption(quality,OptionDirection(OptionWidth*.5f+1))!=right ||
                    NextOption(quality,OptionDirection(OptionWidth-10))!=right)
                    throw new System.InvalidOperationException("Graphics quality arrows at "+i);
            }
            values[quality]=before[quality];
            Debug.Log($"Graphics quality arrows choices={count} passed=True");
            values[(int)Pref.Base]=0;
            values[(int)Pref.Resolution]=9;
            values[(int)Pref.Filter]=1;
            values[(int)Pref.Dynamic]=3;
            values[(int)Pref.Grass]=3;
            var custom=CustomGraphics();
            if(custom.Scale!=1 || custom.Lines!=int.MaxValue || custom.Grass!=16 || !custom.FSR ||
                custom.TargetFPS!=60 || !custom.Plain || GraphicsLevel.All[0].Grass!=0 ||
                GraphicsLevel.All[0].Lines!=720 || GraphicsLevel.All[0].Scale!=.75f)
                throw new System.InvalidOperationException("Custom preset isolation");
            float drop=0;
            for(int i=0;i<30;i++) drop=GraphicsLevel.NextReduction(1.2,drop,1,540,1080);
            if(!Mathf.Approximately(drop,.5f) || GraphicsLevel.NextReduction(.6,drop,1,540,1080)>=drop ||
                GraphicsLevel.NextReduction(1,drop,1,540,1080)!=drop || GraphicsLevel.NextReduction(2,0,.5f,720,1080)!=0)
                throw new System.InvalidOperationException("Dynamic resolution limits");
            values[(int)Pref.Resolution]=2;
            values[(int)Pref.Base]=2;
            GraphicsLevel.Use(CustomGraphics(),view);
            if(!Capture("CustomFSR.png",1600,900)) throw new System.InvalidOperationException("Custom graphics capture");
            var active=UnityEngine.Rendering.RenderPipelineManager.currentPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipeline;
            Debug.Log($"Custom graphics passed=True upscaler={active?.activeUpscalerName}");
        }
        finally
        {
            System.Array.Copy(before,values,values.Length);
            GraphicsLevel.Use(original,view);
            ApplySparrowAtmosphere();
        }
    }

    IEnumerator HordeProfile()
    {
        Application.runInBackground=true;
        yield return null;
        Switch(Mode.Survive);
        Cursor.lockState=CursorLockMode.None;
        menuPreview=true;
        watch.StageResidents(NightWatch.ActiveCap);
        watch.SimulateLoadout(NightWatch.Catalogue[12],true,false,false);
        body.enabled=false;
        transform.position=new Vector3(27.5f,.11f,-18.5f);
        body.enabled=true;
        yaw=90;
        pitch=6;
        Application.targetFrameRate=Spent.Ask?-1:144;
        if(Spent.Ask) StartCoroutine(Spent.List("horde"));
        QualitySettings.vSyncCount=0;
        var samples=new List<double>(4096);
        var timing=new FrameTiming[1];
        int rendered=0,presents=0,stalls=0,minCount=NightWatch.ActiveCap;
        double cpu=0,gpu=0,draws=0,peakMB=0;
        int cpuCount=0,gpuCount=0,drawCount=0;
        ulong last=0;
        var timer=System.Diagnostics.Stopwatch.StartNew();
        void Count(ScriptableRenderContext context,Camera camera)
        {
            if(camera==view && !camera.targetTexture && camera.pixelWidth==1920 && camera.pixelHeight==1080) rendered++;
        }
        RenderPipelineManager.endCameraRendering+=Count;
        var calls=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count");
        double previous=0;
        float debt=0;
        bool warm=true;
        while(warm || previous<20 || Spent.Busy)
        {
            double now=timer.Elapsed.TotalSeconds;
            float dt=(float)(now-previous);
            previous=now;
            debt+=Mathf.Min(.1f,dt);
            yaw=90+15*Mathf.Sin(Time.time*.78f);
            while(debt>=TickTime)
            {
                watch.HoldHorde();
                var aim=Quaternion.Euler(pitch,yaw,0)*Vector3.forward;
                using(Spent.Match.Auto()) watch.Tick(TickTime,transform.position,aim,true,watch.Ammo==0,false,false,true);
                debt-=TickTime;
            }
            GraphicsLevel.Adapt(view);
            using(Spent.Actors.Auto()) watchView.Draw(watch);
            LateUpdate();
            FrameTimingManager.CaptureFrameTimings();
            if(warm && now>=3)
            {
                warm=false;
                rendered=0;
                previous=0;
                timer.Restart();
            }
            else if(!warm)
            {
                minCount=Mathf.Min(minCount,watch.Enemies.Count);
                samples.Add(dt*1000);
                if(dt>1f/60) stalls++;
                if(calls.Valid && calls.LastValue>0){draws+=calls.LastValue;drawCount++;}
                if(FrameTimingManager.GetLatestTimings(1,timing)>0 && timing[0].frameStartTimestamp!=last)
                {
                    var t=timing[0];
                    last=t.frameStartTimestamp;
                    if(t.cpuTimePresentCalled!=0) presents++;
                    if(t.cpuMainThreadFrameTime>0){cpu+=t.cpuMainThreadFrameTime;cpuCount++;}
                    if(t.gpuFrameTime>0){gpu+=t.gpuFrameTime;gpuCount++;}
                }
                if(samples.Count%60==0)
                    peakMB=System.Math.Max(peakMB,UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576.0);
            }
            yield return null;
        }
        calls.Dispose();
        RenderPipelineManager.endCameraRendering-=Count;
        samples.Sort();
        double p99=samples[(samples.Count-1)*99/100];
        bool ok=!Application.isBatchMode && rendered>=samples.Count-1 && minCount==NightWatch.ActiveCap &&
            presents>0 && gpuCount>0 && cpuCount>0 && drawCount>0 && peakMB>0 &&
            watch.Shots>0 && !watch.Finished && samples.Count/previous>=60 && p99<=1000.0/60;
        string Mean(double total,int count)=>count==0?"unavailable":(total/count).ToString("F2");
        Debug.Log($"Horde hardware={SystemInfo.graphicsDeviceName} cpu={SystemInfo.processorType} preset={GraphicsLevel.Current.Name} scale={UniversalRenderPipeline.asset.renderScale} resolution={Screen.width}x{Screen.height} batch={Application.isBatchMode} renders={rendered} presentTimings={presents}");
        Debug.Log($"Horde seconds={previous:F2} frames={samples.Count} fps={samples.Count/previous:F1} p99ms={p99:F2} maxms={samples[^1]:F2} overBudget={stalls} activeMin={minCount} shots={watch.Shots} mainMs={Mean(cpu,cpuCount)} gpuMs={Mean(gpu,gpuCount)} draws={Mean(draws,drawCount)} peakAllocatedMiB={peakMB:F1} passed={ok}");
        if(AskCosts) yield return HordeCosts();
        Application.Quit(ok?0:1);
    }
}
