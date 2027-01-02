using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

// What the scripted tests share: which parts to run, how long each took, which one failed first,
// and pictures that are written in the background.
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
static class Trial
{
    static readonly string[] args=Environment.GetCommandLineArgs();
    static readonly HashSet<string> only=List("-oplooOnly"),skip=List("-oplooSkip");
    static readonly List<string> failed=new();
    static readonly List<Task> writing=new();
    // A picture waits in memory until it is packed, so hold back when too many are waiting.
    static readonly SemaphoreSlim room=new(12);
    static readonly System.Diagnostics.Stopwatch clock=new();
    static string broken;

    internal static bool Partial=>only.Count>0;
    internal static string Failures=>failed.Count==0?"none":string.Join(",",failed);

    static HashSet<string> List(string flag)
    {
        int at=Array.IndexOf(args,flag);
        return at<0 || at+1>=args.Length?new():new(args[at+1].Split(','));
    }

    // Without this an exception ends the test's coroutine and the game stays open forever.
    internal static void Begin()
    {
        clock.Restart();
        Application.logMessageReceived+=(text,_,type)=>{
            if(type!=LogType.Exception || broken!=null) return;
            broken=text;
            Application.Quit(1);
        };
    }

    // One independent check. A part that was left out counts as passed.
    internal static bool Check(string name,Func<bool> check)
    {
        if(skip.Contains(name) || Partial && !only.Contains(name)) return true;
        var timer=System.Diagnostics.Stopwatch.StartNew();
        bool ok=check();
        if(!ok) failed.Add(name);
        Debug.Log($"OPLOO check {name} passed={ok} seconds={timer.Elapsed.TotalSeconds:F1}");
        return ok;
    }

    // The result so far: the first part with passed=False is where it went wrong.
    internal static void Mark(string name,bool ok)
    {
        if(!ok && failed.Count==0) failed.Add(name);
        Debug.Log($"OPLOO part {name} passed={ok} seconds={clock.Elapsed.TotalSeconds:F1}");
        clock.Restart();
    }

    internal static void Unknown(IEnumerable<string> known)
    {
        foreach(string name in only.Concat(skip).Except(known))
        {
            failed.Add(name);
            Debug.LogError("No check is called "+name);
        }
    }

    internal static void Write(string path,Texture2D picture)
    {
        var pixels=picture.GetRawTextureData();
        var format=picture.graphicsFormat;
        uint width=(uint)picture.width,height=(uint)picture.height;
        if(writing.Count==0) Application.quitting+=Finish;
        writing.RemoveAll(t=>t.IsCompletedSuccessfully);
        room.Wait();
        writing.Add(Task.Run(()=>{
            try{File.WriteAllBytes(path,ImageConversion.EncodeArrayToPNG(pixels,format,width,height));}
            finally{room.Release();}
        }));
    }

    static void Finish()
    {
        try{Task.WaitAll(writing.ToArray());}
        catch(AggregateException error){Debug.LogError("Picture not written: "+error.Flatten().InnerException);}
    }
}

public partial class VillageWalk
{
    // The checks of the Survival test that stand on their own. `-oplooOnly bus,giant` runs just those,
    // `-oplooSkip bus,giant` runs the whole test without them.
    (string name,System.Func<bool> run)[] Parts=>new (string,System.Func<bool>)[]
    {
        ("tally",()=>new NightWatch(new HousePaths()).VerifyTally(start)),
        ("feed",()=>new NightWatch(new HousePaths()).VerifyFeed(start)),
        ("spread",()=>new NightWatch(new HousePaths()).VerifySpread(start)),
        ("sparrows",NightWatch.VerifySparrows),
        ("farmer",NightWatch.VerifyFarmer),
        ("timing",NightWatch.VerifySquadTiming),
        ("foresight",NightWatch.VerifyForesight),
        ("footwork",VerifyFootwork),
        ("versus",NightWatch.VerifyVersus),
        ("bots",()=>NightWatch.VerifyBots(start)),
        ("upstairs",()=>NightWatch.VerifyUpstairs(watchView,watch)),
        ("scaling",NightWatch.VerifyScaling),
        ("paces",NightWatch.VerifyPaces),
        ("swings",NightWatch.VerifySwings),
        ("custom",NightWatch.VerifyCustomStart),
        ("rules",NightWatch.VerifyRules),
        ("spawns",NightWatch.VerifySpawnView),
        ("supplies",VerifySupplies),
        ("bus",VerifyBus),
        ("giant",VerifyGiant),
        ("acoustics",()=>watchView.VerifyAcoustics()),
        ("stats",()=>new NightWatch(new HousePaths()).VerifyStats(start)),
        ("history",SaveData.VerifyHistory),
        ("quests",VerifyQuests),
    };

    // The quests themselves, and what they look like: a gnome, the siren, a part and a page of the diary.
    bool VerifyQuests()
    {
        bool ok=NightWatch.VerifyQuests();
        if(!menuPreview) return ok;
        var save=OplooSave.Current;
        int pages=save.pages;
        save.pages=0;
        Switch(Mode.Survive);
        watch.TickQuests(0);
        void Look(Vector3 at,Vector3 side,string name)
        {
            body.enabled=false;
            transform.position=at+side;
            body.enabled=true;
            yaw=Mathf.Atan2(-side.x,-side.z)*Mathf.Rad2Deg;
            pitch=name=="QuestSiren"?-8:38;
            watchView.DiaryShown=(1<<Diary.Count)-1;
            watchView.Draw(watch);
            LateUpdate();
            watchView.Draw(watch);
            LateUpdate();
            ok&=Capture(name+".png",1600,900);
        }
        void Hidden(NightWatch.Hideout place,string name)=>Look(place.at,Quaternion.Euler(0,place.yaw,0)*new Vector3(.5f,.05f,1.7f),name);
        for(int i=0;i<NightWatch.GnomeCount;i+=3) Hidden(watch.quests.gnomes[i],"QuestGnome"+i);
        for(int i=0;i<NightWatch.PartCount;i++) Hidden(watch.quests.parts[i],"QuestPart"+i);
        Hidden(WatchView.PageSpots[0],"QuestPage0");
        Hidden(WatchView.PageSpots[8],"QuestPage8");
        Look(NightWatch.Siren,new Vector3(4,.08f,-5),"QuestSiren");
        save.pages=pages;
        Switch(Mode.Survive);
        return ok;
    }

    // Runs every named part, also after one has failed.
    bool RunParts(params string[] names)
    {
        bool ok=true;
        foreach(var (name,run) in Parts)
            if(System.Array.IndexOf(names,name)>=0) ok&=Trial.Check(name,run);
        return ok;
    }

    System.Collections.IEnumerator VerifyParts()
    {
        yield return null;
        menuPreview=SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null;
        bool ok=true;
        foreach(var (name,run) in Parts)
        {
            Switch(Mode.Survive);
            ok&=Trial.Check(name,run);
            yield return null;
        }
        Debug.Log($"Survival parts passed={ok && Trial.Failures=="none"} failed={Trial.Failures}");
        Application.Quit(ok && Trial.Failures=="none"?0:1);
    }
}
