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

    // The quests themselves, and whether you can see each thing from the spot where you walk. Leaves have no
    // collider, so only a picture with and one without it can tell. All places are together in QuestSpots.png.
    // `-oplooSpots "18.4,-30;25,31"` tries a gnome in other places as well, without a new build.
    const int SeenPixels=100;
    bool VerifyQuests()
    {
        bool ok=NightWatch.VerifyQuests();
        if(!menuPreview) return ok;
        const int Wide=640,High=360,Columns=7;
        var save=OplooSave.Current;
        int pages=save.pages;
        save.pages=0;
        Switch(Mode.Survive);
        watch.TickQuests(0);
        // Nothing of the match itself may stand in the picture.
        for(int i=0;i<NightWatch.GnomeCount;i++) watch.quests.gnomes[i].at=Vector3.down*50;
        for(int i=0;i<NightWatch.PartCount;i++) watch.quests.parts[i].at=Vector3.down*50;

        var places=new System.Collections.Generic.List<(string name,int kind,int thing,Vector2 spot,float clear)>();
        for(int k=0;k<NightWatch.GnomeSpots.Length;k++)
            foreach(var spot in NightWatch.GnomeSpots[k]) places.Add(("gnome",0,0,spot,NightWatch.GnomeClear));
        for(int k=0;k<NightWatch.PartSpots.Length;k++)
            foreach(var spot in NightWatch.PartSpots[k]) places.Add(("part",1,k,spot,NightWatch.PartClear));
        for(int i=0;i<Diary.Count;i++) places.Add(("page",2,i,NightWatch.PageSpots[i],NightWatch.PageClear));
        var args=System.Environment.GetCommandLineArgs();
        int given=System.Array.IndexOf(args,"-oplooSpots");
        if(given>=0 && given+1<args.Length)
            foreach(string pair in args[given+1].Split(';'))
            {
                var xz=System.Array.ConvertAll(pair.Split(','),t=>float.Parse(t,System.Globalization.CultureInfo.InvariantCulture));
                places.Add(("extra",0,0,new(xz[0],xz[1]),NightWatch.GnomeClear));
            }

        void Stand(Vector3 feet,Vector3 target)
        {
            body.enabled=false;
            transform.position=feet+Vector3.up*.05f;
            body.enabled=true;
            watchView.DiaryShown=(1<<Diary.Count)-1;
            watchView.Draw(watch);
            LateUpdate();
            var way=target-view.transform.position;
            yaw=Mathf.Atan2(way.x,way.z)*Mathf.Rad2Deg;
            pitch=-Mathf.Atan2(way.y,new Vector2(way.x,way.z).magnitude)*Mathf.Rad2Deg;
            watchView.Draw(watch);
            LateUpdate();
        }
        // The village without the text on the screen.
        RenderTexture Shot(int wide,int high)
        {
            var target=RenderTexture.GetTemporary(wide,high,24);
            view.targetTexture=target;
            GraphicsLevel.Fit(view);
            view.Render();
            view.targetTexture=null;
            return target;
        }
        int rows=(places.Count+Columns-1)/Columns;
        var sheet=new Texture2D(Columns*Wide/2,rows*High/2,TextureFormat.RGB24,false);
        var frame=new Texture2D(Wide,High,TextureFormat.RGB24,false);
        Color32[] Pixels(int tile)
        {
            var shot=Shot(Wide,High);
            var before=RenderTexture.active;
            RenderTexture.active=shot;
            frame.ReadPixels(new Rect(0,0,Wide,High),0,0);
            if(tile>=0)
            {
                var half=RenderTexture.GetTemporary(Wide/2,High/2,0);
                Graphics.Blit(shot,half);
                RenderTexture.active=half;
                sheet.ReadPixels(new Rect(0,0,Wide/2,High/2),tile%Columns*Wide/2,(rows-1-tile/Columns)*High/2);
                RenderTexture.ReleaseTemporary(half);
            }
            RenderTexture.active=before==shot?null:before;
            RenderTexture.ReleaseTemporary(shot);
            return frame.GetPixels32();
        }
        int Different(Color32[] a,Color32[] b)
        {
            int n=0;
            for(int i=0;i<a.Length;i++)
                if(Mathf.Abs(a[i].r-b[i].r)+Mathf.Abs(a[i].g-b[i].g)+Mathf.Abs(a[i].b-b[i].b)>18) n++;
            return n;
        }
        int unseen=0;
        for(int n=0;n<places.Count;n++)
        {
            var (name,kind,thing,spot,clear)=places[n];
            if(!NightWatch.Hide(spot,clear,out var place)){Debug.Log($"Quest spot {n} {name} {spot} no ground");unseen++;continue;}
            var feet=new Vector3(spot.x,place.at.y,spot.y);
            // Right on top of it you would only see your feet.
            if((feet-place.at).magnitude<.9f) feet=place.at+Quaternion.Euler(0,place.yaw,0)*Vector3.forward*.9f;
            Stand(feet,place.at+Vector3.up*(kind==2?.05f:.2f));
            var shown=watchView.QuestThing(kind,thing,place).gameObject;
            var with=Pixels(n);
            int noise=Different(with,Pixels(-1));
            shown.SetActive(false);
            int seen=Different(with,Pixels(-1))-noise;
            shown.SetActive(true);
            if(seen<SeenPixels && name!="extra") unseen++;
            Debug.Log($"Quest spot {n} {name} {spot} at={place.at} distance={(feet-place.at).magnitude:F1} pixels={seen} noise={noise} seen={seen>=SeenPixels}");
            if(name!="extra" && (n==0 || places[n-1].name!=name)) ok&=SaveCapture("Quest"+char.ToUpperInvariant(name[0])+name.Substring(1)+".png",Shot(1600,900));
            if(kind==2) watchView.QuestThing(2,thing,WatchView.PageSpots[thing]);
        }
        sheet.Apply();
        string file="QuestSpots.png";
        if(System.IO.Directory.Exists("Game/Assets/Oploo"))
        {
            System.IO.Directory.CreateDirectory("Build/Captures");
            file=System.IO.Path.Combine("Build/Captures",file);
        }
        Trial.Write(file,sheet);
        Destroy(sheet);
        Destroy(frame);
        // From the street, where the box and the notice on the mast face.
        Stand(NightWatch.Siren+new Vector3(-5.5f,.03f,1.5f),NightWatch.Siren+Vector3.up*2.6f);
        ok&=SaveCapture("QuestSiren.png",Shot(1600,900));
        save.pages=pages;
        Switch(Mode.Survive);
        Debug.Log($"Quest spots={places.Count} unseen={unseen} passed={unseen==0}");
        return ok && unseen==0;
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
