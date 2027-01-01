using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Start with -oplooBenchmark and one of these:
// -oplooSharp saves pictures of four viewpoints at 2560x1440, each also from two places very close by,
// to judge how sharp the picture is and whether it shimmers.
// -oplooTwilight goes from night to day and back twice, as in a match, and logs the slowest frames.
public partial class VillageWalk
{
    static bool Asks(string flag)=>System.Array.IndexOf(System.Environment.GetCommandLineArgs(),flag)>=0;
    internal static readonly bool AskSharp=Asks("-oplooSharp"),AskTwilight=Asks("-oplooTwilight");

    // Equal steps of time from the start, so that two versions show the same rain and wind.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void SteadyClock()
    {
        if(!AskSharp) return;
        Time.captureDeltaTime=1f/60;
        Random.InitState(7);
    }

    RenderTexture Easel()
    {
        Application.targetFrameRate=-1;
        QualitySettings.vSyncCount=0;
        Application.runInBackground=true;
        var canvas=RenderTexture.GetTemporary(2560,1440,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,GraphicsLevel.Current.Samples);
        view.enabled=false;
        view.targetTexture=canvas;
        return canvas;
    }

    string Drawing()
    {
        var urp=RenderPipelineManager.currentPipeline as UniversalRenderPipeline;
        var renderer=view.GetUniversalAdditionalCameraData().scriptableRenderer;
        int place=-1;
        for(int i=0;i<UniversalRenderPipeline.asset.rendererDataList.Length;i++)
            if(UniversalRenderPipeline.asset.GetRenderer(i)==renderer) place=i;
        return $"{GraphicsLevel.Current.Name} | scale {UniversalRenderPipeline.asset.renderScale:F3} | upscaler {urp?.activeUpscalerName} | renderer {place}";
    }

    void Stand(Vector3 at)
    {
        body.enabled=false;
        transform.position=at;
        body.enabled=true;
    }

    IEnumerator Sharpness()
    {
        yield return null;
        Stroll();
        yield return null;
        var canvas=Easel();
        var street=SchoolStreet();
        foreach(var (name,at,yaw,pitch,night) in new (string,Vector3,float,float,bool)[]
        {
            ("street",new(1.5f,.15f,-30),4,0,false),
            ("street at night",new(1.5f,.15f,-30),4,0,true),
            ("Vloetweg back",street(100),53.13f,0,false),
            ("garden",new(14,.15f,-18.5f),90,6,false)
        })
        {
            Random.InitState(7);
            SetLight(night);
            Stand(at);
            for(int i=0;i<90;i++)
            {
                FollowRoute(at,yaw,pitch,1f/60);
                view.Render();
                yield return null;
            }
            FollowRoute(at,yaw,pitch,1f/60);
            GraphicsLevel.Fit(view);
            view.Render();
            Debug.Log($"Sharp | {name} | {Drawing()} | {canvas.width}x{canvas.height}");
            for(int i=1;i<=3;i++)
            {
                if(i>1)
                {
                    view.transform.position+=view.transform.right*.02f;
                    view.transform.Rotate(0,.2f,0,Space.World);
                    view.Render();
                }
                Picture($"Sharp {GraphicsLevel.Current.Name} {name} {i}",canvas);
            }
            yield return null;
        }
        view.targetTexture=null;
        RenderTexture.ReleaseTemporary(canvas);
        Debug.Log("Sharp completed");
        Application.Quit(0);
    }

    IEnumerator Twilight()
    {
        yield return null;
        // Straight back to night, so that no frame has been drawn by day before the first change.
        Stroll();
        SetLight(true);
        var canvas=Easel();
        var at=new Vector3(1.5f,.15f,-30);
        Stand(at);
        var frames=new List<(double at,double ms)>();
        var timer=System.Diagnostics.Stopwatch.StartNew();
        double last=0;
        void Draw()
        {
            FollowRoute(at,4,0,1f/60);
            view.Render();
        }
        void Count()
        {
            double now=timer.Elapsed.TotalSeconds;
            frames.Add((now,(now-last)*1000));
            last=now;
        }
        while(last<5){Draw();yield return null;Count();}
        for(int change=1;change<=4;change++)
        {
            bool evening=change%2==0;
            frames.Clear();
            double start=last,crossed=-1,ended=-1;
            while(ended<0 || last<ended+1.5)
            {
                float next=Mathf.MoveTowards(nightProgress,evening?1:0,(float)(frames.Count>0?frames[^1].ms/1000:0)/(evening?DuskSeconds:DawnSeconds));
                if(next!=nightProgress)
                {
                    nightProgress=next;
                    float dusk=Mathf.SmoothStep(0,1,next);
                    ApplyLight(dusk);
                    if(crossed<0 && dusk>.04f==evening) crossed=last;
                }
                else if(ended<0 && frames.Count>0) ended=last;
                Draw();
                yield return null;
                Count();
            }
            var near=frames.Where(f=>f.at>crossed && f.at<crossed+1).ToArray();
            var before=frames.Where(f=>f.at<=crossed && f.at>crossed-1).Select(f=>f.ms).DefaultIfEmpty(0).Max();
            var slowest=near.OrderByDescending(f=>f.ms).First();
            var all=frames.Select(f=>f.ms).OrderBy(ms=>ms).ToArray();
            Debug.Log($"Twilight | change {change} to {(evening?"night":"day")} | {Drawing()} | slowest before {before:F2} ms | at the switch {near[0].ms:F2} | slowest in the second after {slowest.ms:F2} at +{slowest.at-crossed:F3} s | median {all[all.Length/2]:F2} | worst of all {all[^1]:F2} | frames {all.Length} in {last-start:F1} s");
            for(double wait=last+2;last<wait;){Draw();yield return null;Count();}
        }
        view.targetTexture=null;
        RenderTexture.ReleaseTemporary(canvas);
        Debug.Log("Twilight completed");
        Application.Quit(0);
    }
}
