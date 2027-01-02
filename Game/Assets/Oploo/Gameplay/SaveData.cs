using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Persistent records, stored as JSON in %APPDATA%\CallOfOplooZombies\save.json.
// Reads and writes never throw into gameplay: a missing, partial or corrupt file
// falls back to defaults, and writes go to a temp file first so a crash mid-save
// leaves the previous file intact. Scripted test runs are redirected to a temp
// folder and never touch the player's real save.
[Serializable]
public sealed partial class SaveData
{
    public const int CurrentVersion=2;
    public int version=CurrentVersion;
    public int highestRound;
    public long coopKills,coopHeads,coopRevives;
    public int coopRound;
    public string coopMatch;
    public string lastVersusMatch;
    public int versusMatches,versusWins;
    public long versusKills,versusHeadshots,versusDeaths,versusAssists,kdaKills;
    public long ZombieKills=>totalKills+coopKills;
    public int BestRound=>Mathf.Max(highestRound,coopRound);

    public bool AddVersus(string match,bool won,int kills,int heads,int deaths=0,int assists=0)
    {
        if(string.IsNullOrEmpty(match) || match==lastVersusMatch) return false;
        lastVersusMatch=match;
        Challenges(kills,heads);
        versusMatches++;
        if(won) versusWins++;
        versusKills+=Mathf.Max(0,kills);
        // Old saves only recorded kills. Start the ratio with the first complete K/D/A sample.
        kdaKills+=Mathf.Max(0,kills);
        versusDeaths+=Mathf.Max(0,deaths);
        versusAssists+=Mathf.Max(0,assists);
        versusHeadshots+=Mathf.Max(0,heads);
        return true;
    }
    public int creditedKills,creditedHeads,creditedRevives;

    public bool AddSquad(string match,int round,int kills,int heads,int rescues)
    {
        if(string.IsNullOrEmpty(match)) return false;
        bool fresh=match!=coopMatch;
        if(fresh)
        {
            coopMatch=match;
            creditedKills=creditedHeads=creditedRevives=0;
        }
        if(!fresh && round<=coopRound && kills<=creditedKills && heads<=creditedHeads && rescues<=creditedRevives) return false;
        coopRound=Mathf.Max(coopRound,round);
        Challenges(kills-creditedKills,heads-creditedHeads);
        coopKills+=Mathf.Max(0,kills-creditedKills);
        coopHeads+=Mathf.Max(0,heads-creditedHeads);
        coopRevives+=Mathf.Max(0,rescues-creditedRevives);
        creditedKills=Mathf.Max(kills,creditedKills);
        creditedHeads=Mathf.Max(heads,creditedHeads);
        creditedRevives=Mathf.Max(rescues,creditedRevives);
        return true;
    }
    public int bestScore;
    // Older versions could store a run with endless money as the best score, and kept the best
    // score that was earned here. It takes its place back.
    public int bestEarned;
    public long totalKills;
    public int totalRuns;
    public long headshots;
    public float totalPlaySeconds;
    public string favouriteWeapon="";
    // Per-weapon kill tallies; parallel arrays because JsonUtility has no dictionaries.
    public string[] weaponKeys=new string[0];
    public string[] weaponNames=new string[0];
    public long[] weaponKills=new long[0];

    public void Sanitize()
    {
        version=CurrentVersion;
        RepairCareer();
        if(highestRound<0) highestRound=0;
        if(bestScore<0) bestScore=0;
        if(bestEarned<0) bestEarned=0;
        if(bestScore>=NightWatch.UnlimitedPoints) bestScore=bestEarned;
        bestEarned=Mathf.Max(bestEarned,bestScore);
        if(totalKills<0) totalKills=0;
        if(totalRuns<0) totalRuns=0;
        if(headshots<0) headshots=0;
        if(float.IsNaN(totalPlaySeconds) || float.IsInfinity(totalPlaySeconds) || totalPlaySeconds<0) totalPlaySeconds=0;
        favouriteWeapon??="";
        weaponKeys??=new string[0];
        weaponNames??=new string[0];
        weaponKills??=new long[0];
        int count=Mathf.Min(weaponKeys.Length,Mathf.Min(weaponNames.Length,weaponKills.Length));
        if(count!=weaponKeys.Length || count!=weaponNames.Length || count!=weaponKills.Length)
        {
            weaponKeys=Trim(weaponKeys,count);
            weaponNames=Trim(weaponNames,count);
            weaponKills=Trim(weaponKills,count);
        }
        for(int i=0;i<weaponKills.Length;i++)
        {
            if(weaponKills[i]<0) weaponKills[i]=0;
            weaponKeys[i]??="";
            weaponNames[i]??=weaponKeys[i];
        }
    }
    static T[] Trim<T>(T[] source,int count)
    {
        if(count<=0) return new T[0];
        var result=new T[count];
        Array.Copy(source,result,count);
        return result;
    }

    public void AddRun(int round,int score,int kills,int runHeadshots,float seconds,
        string[] keys,string[] names,long[] counts)
    {
        Challenges(kills,runHeadshots);
        if(round>highestRound) highestRound=round;
        if(score>bestScore) bestScore=score;
        if(kills>0) totalKills+=kills;
        if(runHeadshots>0) headshots+=runHeadshots;
        totalRuns++;
        if(seconds>0 && !float.IsNaN(seconds) && !float.IsInfinity(seconds)) totalPlaySeconds+=seconds;
        if(keys!=null && names!=null && counts!=null)
        {
            int n=Mathf.Min(keys.Length,Mathf.Min(names.Length,counts.Length));
            var keyList=new List<string>(weaponKeys);
            var nameList=new List<string>(weaponNames);
            var killList=new List<long>(weaponKills);
            for(int i=0;i<n;i++)
            {
                if(string.IsNullOrEmpty(keys[i]) || counts[i]<=0) continue;
                int at=keyList.IndexOf(keys[i]);
                if(at<0)
                {
                    keyList.Add(keys[i]);
                    nameList.Add(string.IsNullOrEmpty(names[i])?keys[i]:names[i]);
                    killList.Add(counts[i]);
                }
                else
                {
                    killList[at]+=counts[i];
                    if(!string.IsNullOrEmpty(names[i])) nameList[at]=names[i];
                }
            }
            weaponKeys=keyList.ToArray();
            weaponNames=nameList.ToArray();
            weaponKills=killList.ToArray();
        }
        int best=-1;
        for(int i=0;i<weaponKills.Length;i++)
            if(weaponKills[i]>0 && (best<0 || weaponKills[i]>weaponKills[best])) best=i;
        favouriteWeapon=best<0?"":weaponNames[best];
        Sanitize();
    }
}

[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class OplooSave
{
    // Any of these turns the game into a scripted probe: never touch the real save.
    static readonly string[] ScriptedFlags={"-oplooPresence","-oplooHorde","-oplooSquadTest","-oplooSurvivalTest","-oplooBenchmark","-oplooCombatPerf","-oplooTest","-oplooGround","-oplooRuins","-oplooClimb","-oplooGlass","-oplooMap"};
    static readonly Lazy<bool> scripted=new(() =>
    {
        var args=Environment.GetCommandLineArgs();
        foreach(string flag in ScriptedFlags)
            if(Array.Exists(args,arg=>string.Equals(arg,flag,StringComparison.OrdinalIgnoreCase))) return true;
        return false;
    });
    public static bool Scripted=>scripted.Value;
    // Test runs play every sound at zero volume, so the audio code still runs but nobody
    // hears it. The audio pass stays audible because it records and measures the mix.
    static readonly Lazy<bool> silent=new(() =>
    {
        var args=Environment.GetCommandLineArgs();
        bool Has(string flag)=>Array.Exists(args,arg=>string.Equals(arg,flag,StringComparison.OrdinalIgnoreCase));
        return (Scripted || Has("-oplooFuzz")) && !Has("-oplooAudioPass");
    });
    public static bool Silent=>silent.Value;

    static SaveData current;
    static string overridePath;

    public static SaveData Current
    {
        get
        {
            if(current==null) Load();
            return current;
        }
    }

    public static string RealFolder=>Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"CallOfOplooZombies");
    public static string RealPath=>Path.Combine(RealFolder,"save.json");

    // The real save for normal play; a per-process temp file for scripted runs.
    public static string SavePath
    {
        get
        {
            if(!string.IsNullOrEmpty(overridePath)) return overridePath;
            if(!Scripted) return RealPath;
            try
            {
                string folder=Path.Combine(Path.Combine(Path.GetTempPath(),"CallOfOplooZombies-scripted"),
                    System.Diagnostics.Process.GetCurrentProcess().Id.ToString());
                return Path.Combine(folder,"save.json");
            }
            catch
            {
                return Path.Combine(Path.GetTempPath(),"CallOfOplooZombies-scripted-save.json");
            }
        }
    }

    [Serializable]
    sealed class LegacyCareer
    {
        public int version=0,paint=0;
        public int[] mastery=null;
    }

    public static void Load()
    {
        current=new SaveData();
        try
        {
            string path=SavePath;
            if(!File.Exists(path)) return;
            string json=File.ReadAllText(path);
            if(string.IsNullOrWhiteSpace(json)) return;
            var parsed=JsonUtility.FromJson<SaveData>(json);
            if(parsed==null) return;
            parsed.Sanitize();
            var legacy=JsonUtility.FromJson<LegacyCareer>(json);
            if(legacy.version<2)
            {
                for(int i=0;i<parsed.progress.Length;i++)
                {
                    int n=Array.IndexOf(parsed.weaponKeys,NightWatch.Catalogue[i].Key);
                    if(n>=0) parsed.progress[i].kills=(int)Math.Min(int.MaxValue,parsed.weaponKills[n]);
                    // Older multiplayer totals combined co-op and versus. Retain mastery
                    // without giving either mode credit for the other's kills.
                    if(legacy.mastery!=null && i<legacy.mastery.Length) parsed.progress[i].legacy=Math.Max(0,legacy.mastery[i]);
                    parsed.progress[i].paint=Mathf.Clamp(legacy.paint,0,Math.Min(3,SaveData.Tier(parsed.WeaponKills(i))));
                }
            }
            current=parsed;
        }
        catch(Exception error)
        {
            current=new SaveData();
            Debug.LogWarning($"Oploo save unreadable, using defaults: {error.Message}");
        }
    }

    // Atomic replace: write the full JSON to a sibling temp file, then swap it in.
    // A crash during the write leaves the old save.json untouched.
    public static bool Save()
    {
        string temp=null;
        try
        {
            string path=SavePath;
            string folder=Path.GetDirectoryName(path);
            if(!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllText(temp,JsonUtility.ToJson(current ?? new SaveData(),true));
            if(File.Exists(path))
            {
                try { File.Replace(temp,path,null); }
                catch
                {
                    File.Delete(path);
                    File.Move(temp,path);
                }
            }
            else File.Move(temp,path);
            temp=null;
            return true;
        }
        catch(Exception error)
        {
            Debug.LogWarning($"Oploo save write failed: {error.Message}");
            return false;
        }
        finally
        {
            if(temp!=null)
            {
                try { if(File.Exists(temp)) File.Delete(temp); } catch { }
            }
        }
    }

    public static void RecordRun(int round,int score,int kills,int runHeadshots,float seconds,
        string[] keys,string[] names,long[] counts)
    {
        try
        {
            var data=Current;
            data.AddRun(round,score,kills,runHeadshots,seconds,keys,names,counts);
            current=data;
            Save();
        }
        catch(Exception error)
        {
            Debug.LogWarning($"Oploo save record failed: {error.Message}");
        }
    }

    public static void Reset()
    {
        try
        {
            current=new SaveData();
            Save();
        }
        catch(Exception error)
        {
            Debug.LogWarning($"Oploo save reset failed: {error.Message}");
        }
    }

    // Scripted self-check. Always uses its own folder under the temp dir.
    public static bool Verify()
    {
        string previous=overridePath;
        string folder=Path.Combine(Path.GetTempPath(),"CallOfOplooZombies-verify-"+Guid.NewGuid().ToString("N"));
        string path=Path.Combine(folder,"save.json");
        bool ok=SaveData.VerifyCareer();
        try
        {
            overridePath=path;
            // Missing file -> defaults, never throws.
            Load();
            ok &= current.highestRound==0 && current.bestScore==0 && current.totalKills==0 && current.totalRuns==0 &&
                current.headshots==0 && current.totalPlaySeconds==0 && string.IsNullOrEmpty(current.favouriteWeapon);
            Directory.CreateDirectory(folder);
            File.WriteAllText(path,"{\"version\":1,\"totalKills\":4000,\"highestRound\":45,\"versusWins\":12,\"mastery\":[110],\"paint\":2}");
            Load();
            ok &= current.XP==41200 && current.highestRound==45 && current.versusWins==12 && current.FinishFor(0)==0;
            Save();Load();
            ok &= current.WeaponKills(0)==110 && current.XP==41200;
            Reset();
            ok &= current.AddVersus("v1",true,12,4,3,7);
            current.AddSquad("one",6,10,3,2);
            Save();Load();
            ok &= !current.AddVersus("v1",true,12,4) && current.AddVersus("v2",false,5,1);
            ok &= current.versusMatches==2 && current.versusWins==1 && current.versusKills==17 && current.versusHeadshots==5 && current.kdaKills==17 && current.versusDeaths==3 && current.versusAssists==7;
            ok &= !current.AddSquad("one",6,10,3,2);
            current.AddSquad("one",7,11,4,2);
            current.AddSquad("two",2,3,1,1);
            ok &= current.coopRound==7 && current.coopKills==14 && current.coopHeads==5 && current.coopRevives==3 && current.totalKills==0;
            // Record a run, persist, reload from disk.
            RecordRun(7,1234,10,3,90.5f,new[]{"spark","op12"},new[]{"MP5 TACTICAL","M1911 CLASSIC"},new long[]{6,4});
            ok &= File.Exists(path) && current.highestRound==7 && current.bestScore==1234 && current.totalKills==10 &&
                current.totalRuns==1 && current.headshots==3 && Mathf.Abs(current.totalPlaySeconds-90.5f)<.01f &&
                current.favouriteWeapon=="MP5 TACTICAL";
            current=null;
            Load();
            ok &= current.highestRound==7 && current.bestScore==1234 && current.totalKills==10 && current.totalRuns==1 &&
                current.headshots==3 && current.favouriteWeapon=="MP5 TACTICAL";
            // Lower round/score still counts as a run and merges weapon tallies.
            RecordRun(4,2000,2,1,9.5f,new[]{"op12"},new[]{"M1911 CLASSIC"},new long[]{2});
            ok &= current.highestRound==7 && current.bestScore==2000 && current.totalKills==12 && current.totalRuns==2 &&
                current.headshots==4 && current.favouriteWeapon=="MP5 TACTICAL" &&
                Mathf.Abs(current.totalPlaySeconds-100f)<.01f;
            // No temp files left behind, and the JSON is readable by a plain parser.
            ok &= Directory.GetFiles(folder,"*.tmp").Length==0;
            string json=File.ReadAllText(path);
            ok &= json.Contains("\"highestRound\": 7") || json.Contains("\"highestRound\":7");
            // Truncated / partial JSON -> defaults.
            File.WriteAllText(path,"{\"version\":2,\"highestRound\": 9, \"bestSco");
            Load();
            ok &= current.highestRound==0 && current.totalRuns==0;
            // Garbage and wrong types -> defaults.
            File.WriteAllText(path,"not json at all");
            Load();
            ok &= current.highestRound==0 && current.totalRuns==0;
            File.WriteAllText(path,"{\"version\":2,\"highestRound\":\"round\",\"weaponKeys\":123}");
            Load();
            ok &= current.highestRound==0 && current.totalRuns==0;
            // Empty object / partial valid JSON -> defaults, null arrays tolerated.
            File.WriteAllText(path,"{}");
            Load();
            ok &= current.highestRound==0 && current.totalRuns==0 && current.weaponKills!=null && current.weaponKeys!=null;
            File.WriteAllText(path,"{\"version\":2,\"highestRound\":11,\"totalKills\":-4,\"weaponKeys\":[\"op12\"],\"weaponKills\":[5]}");
            Load();
            ok &= current.highestRound==11 && current.totalKills==0 && current.weaponKeys.Length==0;
            // An endless best score from an older version gives way to the best earned one.
            File.WriteAllText(path,"{\"version\":2,\"bestScore\":999999}");
            Load();
            ok &= current.bestScore==0;
            File.WriteAllText(path,"{\"version\":2,\"bestScore\":999999,\"bestEarned\":2500}");
            Load();
            ok &= current.bestScore==2500;
            // Reset clears everything and persists the cleared state.
            Reset();
            current=null;
            Load();
            ok &= current.highestRound==0 && current.bestScore==0 && current.totalKills==0 && current.totalRuns==0 &&
                current.headshots==0 && current.totalPlaySeconds==0 && string.IsNullOrEmpty(current.favouriteWeapon);
            // Scripted runs must not resolve to the player's real save.
            overridePath=null;
            ok &= Scripted ? !string.Equals(SavePath,RealPath,StringComparison.OrdinalIgnoreCase) : true;
        }
        catch(Exception error)
        {
            Debug.LogWarning($"Oploo save verification threw: {error}");
            ok=false;
        }
        finally
        {
            overridePath=previous;
            try { if(Directory.Exists(folder)) Directory.Delete(folder,true); } catch { }
            current=null;
        }
        Debug.Log($"Save records={ok} path={SavePath}");
        return ok;
    }
}
