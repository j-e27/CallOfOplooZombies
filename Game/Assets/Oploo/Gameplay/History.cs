using System;
using System.Collections.Generic;
using UnityEngine;

// The last matches one by one, and lifetime totals of everything a run counts.
public sealed partial class SaveData
{
    internal const int HistoryCap=40;
    [Serializable]
    internal sealed class MatchRecord
    {
        public string match="";
        // Seconds since 1970, UTC.
        public long when;
        // Zombies, Teams, Everyone or GunGame, as in NightWatch.Contest.
        public int mode,area,level;
        public int players=1,round;
        // One is a win, zero a draw. Only matches between players have a result.
        public int result;
        public int kills,heads,downs,revives,assists,points;
        public float seconds;
        public string gun="";
        public int gunKills;
        public long xp;
        // Side quests finished in this match: bit zero the gnomes, bit one the siren.
        public int quests;
        public NightWatch.RunStats stats=new();

        internal bool Versus=>mode>0;
        internal string ModeName=>Versus?NightWatch.ContestNames[Mathf.Clamp(mode,0,NightWatch.ContestNames.Length-1)]:players>1?"Co-op Zombies":"Solo Zombies";
        internal string Result=>!Versus?$"Round {round}":result>0?"Victory":result<0?"Defeat":"Draw";
        internal DateTime Local=>DateTimeOffset.FromUnixTimeSeconds(when).LocalDateTime;
        internal void Repair()
        {
            match??="";gun??="";stats??=new();
            mode=Mathf.Clamp(mode,0,NightWatch.ContestNames.Length-1);
            area=Mathf.Clamp(area,0,NightWatch.GroundCount-1);
            level=Mathf.Clamp(level,-1,0);
            when=Math.Clamp(when,0,32503680000L);
            if(!(seconds>=0) || float.IsInfinity(seconds)) seconds=0;
            if(!(stats.metres>=0) || float.IsInfinity(stats.metres)) stats.metres=0;
        }
    }
    // Newest first.
    [SerializeField] internal List<MatchRecord> history=new();
    public int matchesRecorded;
    public long shotsFired,shotsLanded,damageDealt,damageTaken;
    public int knifeKills,blastKills,bestStreak;
    public float farthestKill;
    public double metresWalked;
    // The best accuracy in a match with at least a hundred shots.
    public float bestAccuracy;
    internal const int AccuracyShots=100;

    internal bool AddRecord(MatchRecord r)
    {
        r.Repair();
        // A match in a room is saved once, also after a reconnect or a change of host.
        if(r.match!="" && history.Exists(h=>h.match==r.match)) return false;
        history.Insert(0,r);
        if(history.Count>HistoryCap) history.RemoveRange(HistoryCap,history.Count-HistoryCap);
        matchesRecorded++;
        var s=r.stats;
        shotsFired+=s.fired;shotsLanded+=s.landed;damageDealt+=s.dealt;damageTaken+=s.taken;
        knifeKills+=s.knives;blastKills+=s.blasts;
        bestStreak=Math.Max(bestStreak,s.streak);
        farthestKill=Mathf.Max(farthestKill,s.farthest);
        metresWalked+=s.metres;
        if(s.fired>=AccuracyShots) bestAccuracy=Mathf.Max(bestAccuracy,s.Accuracy);
        return true;
    }
    void RepairHistory()
    {
        history??=new();
        history.RemoveAll(h=>h==null);
        foreach(var h in history) h.Repair();
        if(history.Count>HistoryCap) history.RemoveRange(HistoryCap,history.Count-HistoryCap);
        matchesRecorded=Math.Max(history.Count,matchesRecorded);
        shotsFired=Math.Max(0,shotsFired);shotsLanded=Math.Clamp(shotsLanded,0,shotsFired);
        damageDealt=Math.Max(0,damageDealt);damageTaken=Math.Max(0,damageTaken);
        knifeKills=Math.Max(0,knifeKills);blastKills=Math.Max(0,blastKills);bestStreak=Math.Max(0,bestStreak);
        if(!(farthestKill>=0) || float.IsInfinity(farthestKill)) farthestKill=0;
        if(!(metresWalked>=0) || double.IsInfinity(metresWalked)) metresWalked=0;
        bestAccuracy=bestAccuracy>=0?Mathf.Min(1,bestAccuracy):0;
    }

    internal static bool VerifyHistory()
    {
        var d=new SaveData();
        long xp=d.XP;
        bool ok=true;
        for(int i=0;i<HistoryCap+5;i++)
            ok &= d.AddRecord(new MatchRecord{match="m"+i,mode=i%4,round=i,when=1700000000+i,kills=i,
                stats=new NightWatch.RunStats{fired=i==7?100:10,landed=i==7?75:10,dealt=50,streak=i,farthest=i*.5f,metres=10}});
        ok &= !d.AddRecord(new MatchRecord{match="m"+(HistoryCap+4)}) && d.history.Count==HistoryCap && d.history[0].round==HistoryCap+4 &&
            d.matchesRecorded==HistoryCap+5;
        // Solo matches have no room, so two of them never count as the same one.
        ok &= d.AddRecord(new MatchRecord{round=3}) && d.AddRecord(new MatchRecord{round=4});
        ok &= Mathf.Abs(d.bestAccuracy-.75f)<.001f && d.bestStreak==HistoryCap+4 && d.XP==xp;
        var copy=JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(d));
        copy.Sanitize();
        ok &= copy.history.Count==HistoryCap && copy.history[0].round==4 && copy.history[2].stats.streak==HistoryCap+4 &&
            copy.damageDealt==d.damageDealt && copy.metresWalked==d.metresWalked;
        // A save from before this existed has none of it.
        var old=JsonUtility.FromJson<SaveData>("{\"version\":2,\"highestRound\":11}");
        old.Sanitize();
        ok &= old.history.Count==0 && old.prestige==0 && old.Rank==1;
        ok &= VerifyUnlocks();
        Debug.Log($"Match history passed={ok}");
        return ok;
    }
}
